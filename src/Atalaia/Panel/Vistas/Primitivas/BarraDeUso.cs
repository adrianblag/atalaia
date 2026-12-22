using System.Windows;
using System.Windows.Media;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>El color de una barra de uso: madera por debajo del 75 %, ámbar desde el 75 % y rojo desde el 90 %.</summary>
public enum NivelDeUso { Madera, Ambar, Rojo }

/// <summary>
/// La barra de uso en unidades P (20-panel.css, <c>.bar</c>): la pista con un borde arriba y las esquinas recortadas, y el
/// relleno en tres franjas (1 + 2 + 1, <c>-alto</c>, <c>-medio</c> y <c>-bajo</c>) que acaba en un píxel entero de arte. Al
/// 100 %, las dos puntas recortadas. Mide <c>Pixel.BarraAlto</c> de alto; el ancho lo da la columna.
/// </summary>
public sealed class BarraDeUso : FrameworkElement
{
    public static readonly DependencyProperty FraccionProperty = DependencyProperty.Register(
        nameof(Fraccion), typeof(double?), typeof(BarraDeUso), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty NivelProperty = DependencyProperty.Register(
        nameof(Nivel), typeof(NivelDeUso), typeof(BarraDeUso), new FrameworkPropertyMetadata(NivelDeUso.Madera, (d, _) => ((BarraDeUso)d).Colores()));

    public static readonly DependencyProperty EscalonProperty = DependencyProperty.Register(
        nameof(Escalon), typeof(double), typeof(BarraDeUso), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty BordeProperty = Pincel("Borde");
    private static readonly DependencyProperty PistaProperty = Pincel("Pista");
    private static readonly DependencyProperty AltoProperty = Pincel("Alto");
    private static readonly DependencyProperty MedioProperty = Pincel("Medio");
    private static readonly DependencyProperty BajoProperty = Pincel("Bajo");

    static BarraDeUso()
    {
        RenderOptions.EdgeModeProperty.OverrideMetadata(typeof(BarraDeUso), new FrameworkPropertyMetadata(EdgeMode.Aliased));
        IsHitTestVisibleProperty.OverrideMetadata(typeof(BarraDeUso), new UIPropertyMetadata(false));
    }

    public BarraDeUso()
    {
        this.ConPixel(HeightProperty, "barra-alto").ConPixel(EscalonProperty, "barra-escalon");
        this.ConPincel(BordeProperty, "barra-borde").ConPincel(PistaProperty, "barra-pista");
        Colores();
    }

    /// <summary>Lo usado, de 0 a 1; null, sin relleno (sin datos o sin empezar).</summary>
    public double? Fraccion { get => (double?)GetValue(FraccionProperty); set => SetValue(FraccionProperty, value); }

    public NivelDeUso Nivel { get => (NivelDeUso)GetValue(NivelProperty); set => SetValue(NivelProperty, value); }

    /// <summary>Lado del escalón en DIP (<c>Pixel.BarraEscalon</c>): también el paso al que se redondea el relleno.</summary>
    public double Escalon { get => (double)GetValue(EscalonProperty); set => SetValue(EscalonProperty, value); }

    /// <summary>El nivel de un porcentaje: ámbar desde 75 y rojo desde 90.</summary>
    public static NivelDeUso NivelDe(int porcentaje) => porcentaje >= 90 ? NivelDeUso.Rojo : porcentaje >= 75 ? NivelDeUso.Ambar : NivelDeUso.Madera;

    private static DependencyProperty Pincel(string nombre) => DependencyProperty.Register(
        nombre, typeof(Brush), typeof(BarraDeUso), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private void Colores()
    {
        var n = Nivel switch { NivelDeUso.Ambar => "ambar", NivelDeUso.Rojo => "rojo", _ => "madera" };
        this.ConPincel(AltoProperty, $"uso-{n}-alto").ConPincel(MedioProperty, $"uso-{n}-medio").ConPincel(BajoProperty, $"uso-{n}-bajo");
    }

    /// <summary>
    /// El ancho del relleno en píxeles físicos: la fracción del ancho, redondeada al escalón más cercano y al menos un
    /// escalón (<c>max(q, round(nearest, v × 100 %, q))</c>). El ancho entero, si está lleno.
    /// </summary>
    public static int AnchoDelRelleno(double fraccion, int anchoPx, int escalonPx)
    {
        if (fraccion >= 1) return anchoPx;
        if (escalonPx <= 0) return (int)Math.Round(fraccion * anchoPx, MidpointRounding.AwayFromZero);
        var pasos = Math.Floor(fraccion * anchoPx / escalonPx + 0.5);
        return (int)Math.Max(escalonPx, Math.Min(anchoPx, pasos * escalonPx));
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = RenderSize.Width, h = RenderSize.Height, q = Escalon;
        if (w <= 2 * q || h <= 2 * q) return;
        var pista = (Brush?)GetValue(PistaProperty);
        var borde = (Brush?)GetValue(BordeProperty);
        // Pista: forma de un escalón y, encima, el borde de arriba entre las dos esquinas.
        if (Escalonado.Forma(new Rect(0, 0, w, h), q, 1) is { } forma) dc.DrawGeometry(pista, null, forma);
        dc.DrawRectangle(borde, null, new Rect(q, 0, w - 2 * q, q));
        if (Fraccion is not double f || f <= 0) return;

        var escala = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var anchoPx = (int)Math.Round(w * escala);
        var lleno = f >= 1;
        var relleno = AnchoDelRelleno(f, anchoPx, (int)Math.Round(q * escala)) / escala;
        Brush? alto = (Brush?)GetValue(AltoProperty), medio = (Brush?)GetValue(MedioProperty), bajo = (Brush?)GetValue(BajoProperty);
        // Punta izquierda recortada (y la derecha, si está lleno) y, entre medias, las tres franjas.
        dc.DrawRectangle(medio, null, new Rect(0, q, q, h - 2 * q));
        var fin = lleno ? w - q : relleno;
        if (lleno) dc.DrawRectangle(medio, null, new Rect(w - q, q, q, h - 2 * q));
        if (fin <= q) return;
        dc.DrawRectangle(alto, null, new Rect(q, 0, fin - q, q));
        dc.DrawRectangle(medio, null, new Rect(q, q, fin - q, h - 2 * q));
        dc.DrawRectangle(bajo, null, new Rect(q, h - q, fin - q, q));
    }
}
