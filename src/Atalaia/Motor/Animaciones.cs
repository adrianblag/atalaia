using Atalaia.Ajustes;

namespace Atalaia.Motor;

/// <summary>
/// La opción de animaciones que usa el motor. En la app es el ajuste guardado (App.Cableado.cs, <c>OpcionDeAjustes</c>).
/// El aviso <see cref="Cambio"/> llega en el hilo de la interfaz.
/// </summary>
public interface IOpcionDeAnimaciones
{
    ModoAnimaciones Modo { get; }

    event EventHandler? Cambio;
}

/// <summary>Una opción que se cambia a mano: la de las pruebas.</summary>
public sealed class OpcionDeAnimaciones(ModoAnimaciones modo = ModoAnimaciones.ComoWindows) : IOpcionDeAnimaciones
{
    private ModoAnimaciones _modo = modo;

    public ModoAnimaciones Modo
    {
        get => _modo;
        set
        {
            if (_modo == value) return;
            _modo = value;
            Cambio?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? Cambio;
}

/// <summary>
/// Lo que el reloj necesita saber de Windows, en caliente: si las animaciones están encendidas
/// (<c>SPI_GETCLIENTAREAANIMATION</c>) y si ha cambiado la hora o la zona del sistema (para el cielo). Los avisos llegan
/// en el hilo de la interfaz. En la app sale de Apariencia, la única ventana que oye los ajustes de Windows
/// (App.Cableado.cs, <c>WindowsDeApariencia</c>).
/// </summary>
public interface IAjustesDeWindows
{
    bool AnimacionesEncendidas { get; }

    event EventHandler? AnimacionesCambiadas;

    event EventHandler? HoraCambiada;
}
