using Atalaia.Comun;

namespace Atalaia.Instalacion;

/// <summary>En qué están las actualizaciones (la fila de la versión de Ajustes; ESQUEMA §16).</summary>
public enum FaseDeActualizacion
{
    /// <summary>Esta copia no está instalada (una compilación): no se actualiza y Ajustes enseña solo la versión.</summary>
    NoAplica,

    /// <summary>Todavía no se ha mirado.</summary>
    SinMirar,

    Buscando,
    AlDia,

    /// <summary>Hay una versión nueva (<see cref="SituacionDeActualizacion.Nueva"/>).</summary>
    Nueva,

    /// <summary>Se está descargando; al acabar, Atalaia se reinicia en ella.</summary>
    Descargando,

    /// <summary>No se ha podido mirar o descargar (la red, GitHub).</summary>
    Fallo,
}

/// <param name="Nueva">La versión nueva («1.0.1»), en <c>Nueva</c>, <c>Descargando</c> y en un <c>Fallo</c> al descargarla.</param>
public sealed record SituacionDeActualizacion(FaseDeActualizacion Fase, string? Nueva = null, int Progreso = 0);

/// <summary>De dónde salen las versiones (Velopack; en las pruebas, un doble).</summary>
public interface IFuenteDeVersiones
{
    /// <summary>Si esta copia está instalada y se puede actualizar.</summary>
    bool Instalada { get; }

    /// <summary>La versión nueva, o null si no hay.</summary>
    Task<string?> BuscarAsync(CancellationToken cancelar);

    /// <summary>Descarga la que encontró <see cref="BuscarAsync"/>.</summary>
    Task DescargarAsync(Action<int> progreso, CancellationToken cancelar);

    /// <summary>Deja preparado que se aplique en cuanto este proceso salga y que la app vuelva a abrirse.</summary>
    void AplicarAlSalir();
}

/// <summary>
/// Busca versiones nuevas: al minuto de arrancar y cada 12 h, y cuando se pide en Ajustes. No descarga nada hasta que el
/// usuario pulsa «Actualizar»; entonces la descarga, deja a Velopack preparado y pide a la app que salga en orden. Un
/// fallo se dice en Ajustes y se vuelve a probar en una hora. En el registro, solo el tipo del fallo.
/// </summary>
public sealed class Actualizador : IDisposable
{
    public static readonly TimeSpan AlArrancar = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan Cada = TimeSpan.FromHours(12);
    public static readonly TimeSpan TrasUnFallo = TimeSpan.FromHours(1);

    private readonly IFuenteDeVersiones _fuente;
    private readonly Action _salir;
    private readonly ITimer _timer;
    private readonly CancellationTokenSource _parar = new();
    private readonly Lock _cerrojo = new();
    private bool _ocupado;
    private SituacionDeActualizacion _situacion;

    /// <param name="salir">Salir de la app en orden, con la versión nueva ya preparada.</param>
    public Actualizador(IFuenteDeVersiones fuente, Action salir, TimeProvider? reloj = null)
    {
        _fuente = fuente;
        _salir = salir;
        _situacion = new(fuente.Instalada ? FaseDeActualizacion.SinMirar : FaseDeActualizacion.NoAplica);
        _timer = (reloj ?? TimeProvider.System).CreateTimer(_ => _ = BuscarAsync(), null, fuente.Instalada ? AlArrancar : Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public SituacionDeActualizacion Situacion
    {
        get { lock (_cerrojo) return _situacion; }
    }

    /// <summary>Ha cambiado <see cref="Situacion"/>. Llega en un hilo cualquiera.</summary>
    public event EventHandler<SituacionDeActualizacion>? Cambio;

    /// <summary>Mira ahora si hay una versión nueva. Si ya está en ello, no hace nada.</summary>
    public async Task BuscarAsync()
    {
        if (!Ocupar()) return;
        var antes = Situacion;
        var siguiente = Cada;
        try
        {
            // Con una versión nueva ya a la vista, la búsqueda de fondo no quita su botón.
            if (antes.Fase != FaseDeActualizacion.Nueva) Poner(new(FaseDeActualizacion.Buscando));
            var nueva = await _fuente.BuscarAsync(_parar.Token).ConfigureAwait(false);
            if (nueva is not null && nueva != antes.Nueva) Registro.Info("Versiones", "Hay una versión nueva: " + nueva);
            Poner(nueva is null ? new(FaseDeActualizacion.AlDia) : new(FaseDeActualizacion.Nueva, nueva));
        }
        catch (Exception ex)
        {
            if (_parar.IsCancellationRequested) return;
            siguiente = TrasUnFallo;
            // Solo el tipo: el mensaje podría llevar la dirección o la cabecera de la petición.
            Registro.Aviso("Versiones", "No se ha podido buscar: " + ex.GetType().Name);
            Poner(antes.Fase == FaseDeActualizacion.Nueva ? antes : new(FaseDeActualizacion.Fallo));
        }
        finally
        {
            Soltar();
            Programar(siguiente);
        }
    }

    /// <summary>Descarga la versión nueva y sale para que se aplique. Si falla, lo dice y se puede repetir.</summary>
    public async Task ActualizarAsync()
    {
        if (Situacion.Nueva is not { } nueva || !Ocupar()) return;
        try
        {
            Poner(new(FaseDeActualizacion.Descargando, nueva));
            await _fuente.DescargarAsync(p => Poner(new(FaseDeActualizacion.Descargando, nueva, Math.Clamp(p, 0, 100))), _parar.Token).ConfigureAwait(false);
            _fuente.AplicarAlSalir();
            Registro.Info("Versiones", $"Versión {nueva} descargada: se sale para aplicarla");
            _salir();
        }
        catch (Exception ex)
        {
            if (_parar.IsCancellationRequested) return;
            Registro.Aviso("Versiones", $"No se ha podido actualizar a la {nueva}: {ex.GetType().Name}");
            Poner(new(FaseDeActualizacion.Fallo, nueva));
        }
        finally
        {
            Soltar();
        }
    }

    public void Dispose()
    {
        _parar.Cancel();
        _timer.Dispose();
    }

    private void Programar(TimeSpan cuando)
    {
        if (_parar.IsCancellationRequested) return;
        try { _timer.Change(cuando, Timeout.InfiniteTimeSpan); }
        catch (ObjectDisposedException) { }
    }

    private bool Ocupar()
    {
        lock (_cerrojo)
        {
            if (_ocupado || _parar.IsCancellationRequested || _situacion.Fase == FaseDeActualizacion.NoAplica) return false;
            return _ocupado = true;
        }
    }

    private void Soltar()
    {
        lock (_cerrojo) _ocupado = false;
    }

    private void Poner(SituacionDeActualizacion s)
    {
        lock (_cerrojo)
        {
            if (_situacion == s) return;
            _situacion = s;
        }
        Cambio?.Invoke(this, s);
    }
}
