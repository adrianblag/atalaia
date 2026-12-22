namespace Atalaia.Estado;

/// <summary>
/// De dónde sale el estado de la app: la fuente de demo (<c>--demo</c>) o la real (Cuentas/). Quien lo enseña
/// (panel, bandeja) lee <see cref="Instantanea"/> y se suscribe a <see cref="Cambio"/>.
/// </summary>
public interface IFuenteDeEstado : IDisposable
{
    /// <summary>La última instantánea publicada. Se lee en el hilo de la interfaz, que es donde cambia.</summary>
    Instantanea Instantanea { get; }

    /// <summary>Hay una instantánea nueva (ya en <see cref="Instantanea"/>). Siempre llega en el hilo de la interfaz.</summary>
    event EventHandler<Instantanea>? Cambio;
}

/// <summary>
/// Base de las fuentes: <see cref="Publicar"/> se puede llamar desde cualquier hilo, y la instantánea pasa al hilo
/// de la interfaz (el <see cref="SynchronizationContext"/> que recibe; en la app, el del Dispatcher), donde cambia
/// <see cref="Instantanea"/> y se avisa. Así nadie tiene que saltar de hilo para tocar la interfaz.
/// </summary>
public abstract class FuenteDeEstado : IFuenteDeEstado
{
    private readonly SynchronizationContext _interfaz;
    private Instantanea _instantanea;
    private volatile bool _cerrada;

    protected FuenteDeEstado(Instantanea inicial, SynchronizationContext hiloInterfaz)
    {
        ArgumentNullException.ThrowIfNull(inicial);
        ArgumentNullException.ThrowIfNull(hiloInterfaz);
        _instantanea = inicial;
        _interfaz = hiloInterfaz;
    }

    public Instantanea Instantanea => Volatile.Read(ref _instantanea);

    public event EventHandler<Instantanea>? Cambio;

    /// <summary>
    /// Publica una instantánea nueva: se encola en el hilo de la interfaz, en orden, y allí se aplica y se avisa.
    /// Después de <see cref="Dispose"/> no hace nada.
    /// </summary>
    protected void Publicar(Instantanea nueva)
    {
        ArgumentNullException.ThrowIfNull(nueva);
        if (_cerrada) return;
        _interfaz.Post(static estado =>
        {
            var (fuente, instantanea) = ((FuenteDeEstado, Instantanea))estado!;
            fuente.Aplicar(instantanea);
        }, (this, nueva));
    }

    private void Aplicar(Instantanea nueva)
    {
        if (_cerrada) return;
        Volatile.Write(ref _instantanea, nueva);
        Cambio?.Invoke(this, nueva);
    }

    public void Dispose()
    {
        if (_cerrada) return;
        _cerrada = true;
        Cerrar();
        GC.SuppressFinalize(this);
    }

    /// <summary>Para lo que la fuente tenga en marcha (vigilancias, temporizadores). Se llama una vez.</summary>
    protected virtual void Cerrar()
    {
    }
}

/// <summary>
/// Una fuente que solo cambia cuando se le pide: la de antes de que haya fuente real, y la de las pruebas de quien
/// enseña el estado.
/// </summary>
public sealed class FuenteFija(Instantanea inicial, SynchronizationContext hiloInterfaz) : FuenteDeEstado(inicial, hiloInterfaz)
{
    public void Cambiar(Instantanea nueva) => Publicar(nueva);
}
