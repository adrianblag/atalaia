using System.IO;
using System.IO.Pipes;
using Atalaia.Comun;
using Atalaia.Tuberia;
using Windows.Win32;

namespace Atalaia.Arranque;

/// <summary>
/// Una sola instancia por usuario: un mutex con nombre dice quién es la primera, y la segunda avisa a la primera
/// por la tubería de la app («mostrar-panel») y sale.
/// </summary>
internal sealed class InstanciaUnica : IDisposable
{
    private readonly Mutex? _mutex;
    private readonly string _tuberia;
    private int _cerrada;

    private InstanciaUnica(Mutex? mutex, bool primera, string tuberia, ServidorTuberia? servidor)
    {
        _mutex = mutex;
        _tuberia = tuberia;
        EsLaPrimera = primera;
        Servidor = servidor;
        if (servidor is not null) servidor.MensajeRecibido += AlRecibir;
    }

    /// <summary>
    /// <c>Local\Atalaia.&lt;SID&gt;</c>: Local, porque cada sesión de Windows tiene su barra de tareas;
    /// el SID, para que otro usuario en la misma sesión (un «runas») no choque.
    /// </summary>
    public static string NombreMutex(string sid) => $@"Local\{Identidad.Prefijo}{sid}";

    public bool EsLaPrimera { get; }

    /// <summary>El servidor de la tubería, solo en la primera instancia y si se pudo abrir.</summary>
    public ServidorTuberia? Servidor { get; }

    /// <summary>La segunda instancia ha pedido el panel. Llega en un hilo de la tubería, nunca en el de la interfaz.</summary>
    public event EventHandler? MostrarPanelPedido;

    /// <summary>El desinstalador pide salir en orden. Llega en un hilo de la tubería.</summary>
    public event EventHandler? SalirPedido;

    public static InstanciaUnica Reclamar()
    {
        return Reclamar(NombreMutex(NombreTuberia.SidDelUsuarioActual()), NombreTuberia.DelUsuarioActual());
    }

    public static InstanciaUnica Reclamar(string nombreMutex, string nombreTuberia)
    {
        // Basta con que el mutex exista: nadie lo espera, así que no se posee (y no queda atado a un hilo).
        Mutex mutex;
        bool creado;
        try
        {
            mutex = new Mutex(initiallyOwned: false, nombreMutex, out creado);
        }
        catch (UnauthorizedAccessException)
        {
            // Lo tiene una instancia abierta como administrador y no deja ni tocarlo: ya hay otra.
            return new InstanciaUnica(null, primera: false, nombreTuberia, servidor: null);
        }
        if (!creado) return new InstanciaUnica(mutex, primera: false, nombreTuberia, servidor: null);

        ServidorTuberia? servidor = null;
        try
        {
            servidor = ServidorTuberia.Iniciar(nombreTuberia);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Otro proceso tiene ya la tubería: la app sigue, pero sin ella (FirstPipeInstance evita la suplantación).
            Registro.Aviso("Instancia", $"No se ha podido abrir la tubería: {ex.Message}");
        }
        return new InstanciaUnica(mutex, primera: true, nombreTuberia, servidor);
    }

    /// <summary>Desde la segunda instancia: pide a la primera que enseñe el panel. Devuelve si llegó.</summary>
    public bool AvisarALaPrimera(TimeSpan espera)
    {
        if (EsLaPrimera) throw new InvalidOperationException("La primera instancia no se avisa a sí misma");
        var mensaje = FormatoMensaje.Escribir(TiposDeMensaje.MostrarPanel, []);
        if (ClienteTuberia.Enviar(_tuberia, mensaje, espera, out var motivo, PermitirPrimerPlano)) return true;
        Registro.Aviso("Instancia", $"No se ha podido avisar a la primera instancia: {motivo}");
        return false;
    }

    // Quien abre la app tiene permiso para pasar al frente; se lo cede a la primera para que su panel pueda tomar el foco.
    private static void PermitirPrimerPlano(NamedPipeClientStream cliente)
    {
        if (PInvoke.GetNamedPipeServerProcessId(cliente.SafePipeHandle, out var pid))
            PInvoke.AllowSetForegroundWindow(pid);
    }

    private void AlRecibir(MensajeTuberia mensaje)
    {
        if (mensaje.Tipo == TiposDeMensaje.MostrarPanel) MostrarPanelPedido?.Invoke(this, EventArgs.Empty);
        else if (mensaje.Tipo == TiposDeMensaje.Salir) SalirPedido?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Espera a que nadie tenga ese mutex. False si se acaba el tiempo.</summary>
    internal static bool Esperar(string mutex, TimeSpan espera)
    {
        var hasta = DateTime.UtcNow + espera;
        while (EstaVivo(mutex))
        {
            if (DateTime.UtcNow > hasta) return false;
            Thread.Sleep(50);
        }
        return true;
    }

    /// <summary>Si alguien tiene ese mutex (también si es de otro y no se deja abrir).</summary>
    internal static bool EstaVivo(string mutex)
    {
        try
        {
            if (!Mutex.TryOpenExisting(mutex, out var m)) return false;
            m.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _cerrada, 1) == 1) return;
        Servidor?.Dispose();
        _mutex?.Dispose();
    }
}
