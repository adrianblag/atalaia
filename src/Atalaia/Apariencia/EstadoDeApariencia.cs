using Atalaia.Diorama;

namespace Atalaia.Apariencia;

/// <summary>
/// Lo que dice Windows del aspecto: el color de la barra, el contraste alto, si anima y el tamaño del texto.
/// Comparar dos estados dice si hay que repintar: con contraste alto entran también los colores del sistema.
/// </summary>
/// <param name="Barra">El de la barra de tareas (<c>SystemUsesLightTheme</c>), no el de las apps: el panel y el icono lo siguen, como los paneles del sistema.</param>
/// <param name="ContrasteAlto">Contraste alto activado (<c>SPI_GETHIGHCONTRAST</c>, <c>HCF_HIGHCONTRASTON</c>).</param>
/// <param name="AnimacionesDeWindows">«Efectos de animación» de Windows (<c>SPI_GETCLIENTAREAANIMATION</c>): lo que vale la opción «Como Windows».</param>
/// <param name="ColoresDelSistema">Con contraste alto, los colores del tema de contraste; si no, null.</param>
/// <param name="EscalaDeTexto">«Tamaño del texto» de Accesibilidad: de 1 a 2,25.</param>
public readonly record struct EstadoDeApariencia(Barra Barra, bool ContrasteAlto, bool AnimacionesDeWindows, ColoresDelSistema? ColoresDelSistema = null, double EscalaDeTexto = 1)
{
    /// <summary>Un estado sin sistema detrás (pruebas y arranque): barra oscura, la de Windows 11 por defecto.</summary>
    public static EstadoDeApariencia PorDefecto { get; } = new(Barra.Oscuro, ContrasteAlto: false, AnimacionesDeWindows: true);

    /// <summary>El tema del panel: el de la barra (ESQUEMA §13).</summary>
    public Tema Tema => Barra == Barra.Claro ? Tema.Claro : Tema.Oscuro;
}

/// <summary>
/// Los colores del sistema que usa la paleta de contraste alto (<c>GetSysColor</c>): fondo y texto de ventana,
/// resaltado y su texto, y texto desactivado. Los temas de contraste de Windows los eligen para que contrasten en esos pares.
/// </summary>
public readonly record struct ColoresDelSistema(Rgb Ventana, Rgb TextoVentana, Rgb Resaltado, Rgb TextoResaltado, Rgb TextoGris);

/// <summary>Un cambio de apariencia: el estado de antes y el de ahora.</summary>
public sealed class CambioDeApariencia(EstadoDeApariencia anterior, EstadoDeApariencia actual) : EventArgs
{
    public EstadoDeApariencia Anterior { get; } = anterior;

    public EstadoDeApariencia Actual { get; } = actual;

    /// <summary>Cambian los colores del panel: otro tema, contraste alto o sus colores.</summary>
    public bool CambianLosColores =>
        Anterior.Tema != Actual.Tema || Anterior.ContrasteAlto != Actual.ContrasteAlto || Anterior.ColoresDelSistema != Actual.ColoresDelSistema;

    /// <summary>Cambia la barra: la bandeja elige otros iconos.</summary>
    public bool CambiaLaBarra => Anterior.Barra != Actual.Barra;
}

/// <summary>
/// De dónde salen los ajustes de Windows que mira la app: la apariencia (tema, contraste alto, animaciones) y los
/// cambios de hora. Los avisos llegan en el hilo de la interfaz; <see cref="Cambio"/>, solo si el estado cambia de verdad.
/// La leen el tema del panel, la bandeja (barra clara u oscura) y el reloj del motor (animaciones y hora).
/// </summary>
public interface IFuenteDeApariencia
{
    EstadoDeApariencia Actual { get; }

    event EventHandler<CambioDeApariencia>? Cambio;

    /// <summary>Ha cambiado la hora o la zona del sistema (<c>WM_TIMECHANGE</c>): el cielo puede ser otro.</summary>
    event EventHandler? HoraCambiada;
}

/// <summary>Una apariencia que solo cambia cuando se le pide: para pruebas y dobles.</summary>
public sealed class FuenteDeAparienciaFija(EstadoDeApariencia inicial) : IFuenteDeApariencia
{
    public EstadoDeApariencia Actual { get; private set; } = inicial;

    public event EventHandler<CambioDeApariencia>? Cambio;

    public event EventHandler? HoraCambiada;

    public void CambiarLaHora() => HoraCambiada?.Invoke(this, EventArgs.Empty);

    public void Cambiar(EstadoDeApariencia nuevo)
    {
        if (nuevo == Actual) return;
        var anterior = Actual;
        Actual = nuevo;
        Cambio?.Invoke(this, new CambioDeApariencia(anterior, nuevo));
    }
}
