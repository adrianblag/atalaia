using System.IO;
using System.Buffers;
using System.IO.Pipes;
using Atalaia.Comun;

namespace Atalaia.Tuberia;

/// <summary>
/// Servidor genérico de la tubería con nombre de la app. Una conexión, un mensaje: el cliente conecta, escribe
/// un mensaje (<see cref="FormatoMensaje"/>), lee la respuesta de un byte y cierra. Todo corre en el grupo de hilos:
/// nunca bloquea la interfaz. Lo malformado, lo que pasa del tamaño máximo y lo que no llega a tiempo se ignora y se anota.
/// </summary>
internal sealed class ServidorTuberia : IDisposable
{
    /// <summary>Instancias de la tubería a la vez: una escuchando y hasta tres atendiendo.</summary>
    public const int Instancias = 4;

    private static readonly TimeSpan EsperaPorMensaje = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PausaSiOcupada = TimeSpan.FromMilliseconds(100);

    private readonly string _nombre;
    private readonly CancellationTokenSource _parar = new();
    private readonly SemaphoreSlim _cupos = new(Instancias - 1, Instancias - 1);
    private readonly Task _bucle;
    private int _ignorados;
    private int _entregados;

    private ServidorTuberia(string nombre, NamedPipeServerStream primera)
    {
        _nombre = nombre;
        _bucle = Task.Run(() => EscucharAsync(primera));
    }

    /// <summary>
    /// Abre la tubería y empieza a escuchar. Lanza IOException o UnauthorizedAccessException si ya existe:
    /// la primera instancia se crea con FirstPipeInstance para que nadie la suplante.
    /// </summary>
    public static ServidorTuberia Iniciar(string nombre) => new(nombre, Crear(nombre, primera: true));

    /// <summary>Un mensaje válido. Llega en un hilo del grupo: quien toque la interfaz, que lo encole en su Dispatcher.</summary>
    public event Action<MensajeTuberia>? MensajeRecibido;

    public string Nombre => _nombre;

    /// <summary>Mensajes ignorados por malformados, grandes o lentos.</summary>
    public int Ignorados => Volatile.Read(ref _ignorados);

    /// <summary>Mensajes válidos entregados.</summary>
    public int Entregados => Volatile.Read(ref _entregados);

    private static NamedPipeServerStream Crear(string nombre, bool primera) =>
        new(nombre, PipeDirection.InOut, Instancias, PipeTransmissionMode.Message,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | (primera ? PipeOptions.FirstPipeInstance : PipeOptions.None),
            inBufferSize: 4096, outBufferSize: 16);

    private async Task EscucharAsync(NamedPipeServerStream primera)
    {
        NamedPipeServerStream? escuchando = primera;
        try
        {
            while (true)
            {
                try
                {
                    await escuchando.WaitForConnectionAsync(_parar.Token).ConfigureAwait(false);
                }
                catch (IOException ex)
                {
                    // Un cliente que conecta y se va al instante: se tira esta instancia y se abre otra.
                    Registro.Aviso("Tuberia", $"Conexión fallida: {ex.Message}");
                    escuchando.Dispose();
                    escuchando = null;
                    escuchando = await CrearOtraAsync().ConfigureAwait(false);
                    continue;
                }
                var conectada = escuchando;
                escuchando = null;
                await _cupos.WaitAsync(_parar.Token).ConfigureAwait(false);
                _ = AtenderAsync(conectada);
                escuchando = await CrearOtraAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Se está cerrando.
        }
        catch (Exception ex)
        {
            Registro.Error("Tuberia", "El servidor de la tubería se ha parado", ex);
        }
        finally
        {
            escuchando?.Dispose();
        }
    }

    private async Task<NamedPipeServerStream> CrearOtraAsync()
    {
        while (true)
        {
            try
            {
                return Crear(_nombre, primera: false);
            }
            catch (IOException)
            {
                // Todas las instancias ocupadas (no debería pasar con los cupos): se reintenta en un momento.
                await Task.Delay(PausaSiOcupada, _parar.Token).ConfigureAwait(false);
            }
        }
    }

    private async Task AtenderAsync(NamedPipeServerStream tuberia)
    {
        try
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(_parar.Token);
            limite.CancelAfter(EsperaPorMensaje);
            MensajeTuberia? mensaje;
            try
            {
                mensaje = await LeerAsync(tuberia, limite.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!_parar.IsCancellationRequested)
            {
                Ignorar("el cliente no terminó el mensaje a tiempo");
                return;
            }
            catch (IOException ex)
            {
                Ignorar($"error al leer: {ex.Message}");
                return;
            }
            if (mensaje is not null) Entregar(mensaje);
            await ResponderAsync(tuberia, mensaje is null ? FormatoMensaje.Rechazado : FormatoMensaje.Aceptado, limite.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Se está cerrando, o el cliente no ha recogido la respuesta a tiempo: el mensaje ya está contado.
        }
        catch (IOException)
        {
            // El cliente se ha ido sin leer la respuesta.
        }
        finally
        {
            tuberia.Dispose();
            _cupos.Release();
        }
    }

    // Contesta y espera a que el cliente cierre (o se acabe el tiempo): así ninguno de los dos cierra con datos sin leer.
    // Que el cliente espere la respuesta evita además perder mensajes: si cerrase nada más escribir, antes de que el
    // servidor llegue a ConnectNamedPipe, este fallaría con ERROR_NO_DATA y el mensaje se perdería.
    private static async Task ResponderAsync(NamedPipeServerStream tuberia, byte respuesta, CancellationToken ct)
    {
        await tuberia.WriteAsync(new[] { respuesta }, ct).ConfigureAwait(false);
        var resto = new byte[256];
        while (await tuberia.ReadAsync(resto, ct).ConfigureAwait(false) > 0)
        {
            // Lo que sobre de un mensaje demasiado grande: se descarta hasta que el cliente cierre.
        }
    }

    private async Task<MensajeTuberia?> LeerAsync(NamedPipeServerStream tuberia, CancellationToken ct)
    {
        // Uno más que el máximo: si se llena, el mensaje es demasiado grande.
        var capacidad = FormatoMensaje.TamanoMaximo + 1;
        var bufer = ArrayPool<byte>.Shared.Rent(capacidad);
        try
        {
            var total = 0;
            while (total < capacidad)
            {
                var leidos = await tuberia.ReadAsync(bufer.AsMemory(total, capacidad - total), ct).ConfigureAwait(false);
                if (leidos == 0) break;
                total += leidos;
                if (tuberia.IsMessageComplete) break;
            }
            if (!FormatoMensaje.TryLeer(bufer.AsSpan(0, total), out var mensaje, out var motivo))
            {
                Ignorar(motivo);
                return null;
            }
            return mensaje;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(bufer);
        }
    }

    private void Entregar(MensajeTuberia mensaje)
    {
        Interlocked.Increment(ref _entregados);
        var manejadores = MensajeRecibido;
        if (manejadores is null)
        {
            Registro.Info("Tuberia", $"Mensaje «{mensaje.Tipo}» sin nadie que lo escuche");
            return;
        }
        // Un manejador que falla no tumba el servidor ni deja sin mensaje a los demás.
        foreach (var manejador in manejadores.GetInvocationList())
        {
            try
            {
                ((Action<MensajeTuberia>)manejador)(mensaje);
            }
            catch (Exception ex)
            {
                Registro.Error("Tuberia", $"Ha fallado un manejador de «{mensaje.Tipo}»", ex);
            }
        }
    }

    private void Ignorar(string motivo)
    {
        Interlocked.Increment(ref _ignorados);
        Registro.Aviso("Tuberia", $"Mensaje ignorado: {motivo}");
    }

    public void Dispose()
    {
        if (_parar.IsCancellationRequested) return;
        _parar.Cancel();
        // Solo espera al bucle de escucha, que sale enseguida al cancelar; los mensajes en curso acaban solos.
        try { _bucle.Wait(TimeSpan.FromSeconds(2)); }
        catch (AggregateException) { }
    }
}
