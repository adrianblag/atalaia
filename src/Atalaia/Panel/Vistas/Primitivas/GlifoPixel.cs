using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>
/// Un glifo de la interfaz (ESQUEMA §12) a P píxeles físicos por píxel de arte. El monocromo es la geometría del motor
/// rellena con el <c>Foreground</c> heredado (como el <c>currentColor</c> de la página); el de color, el mapa de bits
/// del motor con la paleta del tema. Mide caja × P / escala DIP; con el redondeo del layout cae en píxel físico entero,
/// y sus bordes, en múltiplos de P: nítido a cualquier escala sin suavizado.
/// </summary>
public sealed class GlifoPixel : FrameworkElement
{
    public static readonly DependencyProperty GlifoProperty = DependencyProperty.Register(
        nameof(Glifo), typeof(string), typeof(GlifoPixel),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>El color del texto heredado, para los monocromos.</summary>
    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(GlifoPixel), new FrameworkPropertyMetadata(SystemColors.ControlTextBrush, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Volteado en horizontal (la «‹» de volver es la «›» en espejo).</summary>
    public static readonly DependencyProperty EspejoProperty = DependencyProperty.Register(
        nameof(Espejo), typeof(bool), typeof(GlifoPixel), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Volteado en vertical (el «▴» de subir es el chevron boca arriba).</summary>
    public static readonly DependencyProperty VolteoProperty = DependencyProperty.Register(
        nameof(Volteo), typeof(bool), typeof(GlifoPixel), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    static GlifoPixel()
    {
        // Rectángulos en píxel entero: sin suavizado no hay medio tono en ningún borde (el texto no se ve afectado).
        RenderOptions.EdgeModeProperty.OverrideMetadata(typeof(GlifoPixel), new FrameworkPropertyMetadata(EdgeMode.Aliased));
        RenderOptions.BitmapScalingModeProperty.OverrideMetadata(typeof(GlifoPixel), new FrameworkPropertyMetadata(BitmapScalingMode.NearestNeighbor));
        // Un glifo es decorado: el nombre lo lleva el control que lo contiene.
        FocusableProperty.OverrideMetadata(typeof(GlifoPixel), new FrameworkPropertyMetadata(false));
        IsHitTestVisibleProperty.OverrideMetadata(typeof(GlifoPixel), new UIPropertyMetadata(false));

    }

    public GlifoPixel() { }

    public GlifoPixel(string glifo) => Glifo = glifo;

    public string? Glifo
    {
        get => (string?)GetValue(GlifoProperty);
        set => SetValue(GlifoProperty, value);
    }

    public Brush? Foreground
    {
        get => (Brush?)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public bool Espejo
    {
        get => (bool)GetValue(EspejoProperty);
        set => SetValue(EspejoProperty, value);
    }

    public bool Volteo
    {
        get => (bool)GetValue(VolteoProperty);
        set => SetValue(VolteoProperty, value);
    }

    private double Escala => VisualTreeHelper.GetDpi(this).DpiScaleX;

    protected override Size MeasureOverride(Size availableSize)
    {
        var arte = ContextoDeVista.GetArte(this);
        return arte is null || string.IsNullOrEmpty(Glifo) ? default : arte.TamanoDeGlifo(Glifo, Escala);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var arte = ContextoDeVista.GetArte(this);
        if (arte is null || string.IsNullOrEmpty(Glifo)) return;
        var escala = Escala;
        var tamano = arte.TamanoDeGlifo(Glifo, escala);
        // Estirado en su hueco, el glifo va en medio y empieza en un píxel físico entero, redondeando las mitades hacia
        // arriba como Math.round en la página (alinear() de 20-panel.js); el redondeo de WPF las lleva al par.
        var x = Math.Round((RenderSize.Width - tamano.Width) / 2 * escala, MidpointRounding.AwayFromZero) / escala;
        var y = Math.Round((RenderSize.Height - tamano.Height) / 2 * escala, MidpointRounding.AwayFromZero) / escala;
        var movido = Math.Abs(x) > 1e-9 || Math.Abs(y) > 1e-9;
        if (movido) dc.PushTransform(new TranslateTransform(x, y));
        var volteos = Espejo || Volteo;
        if (volteos) dc.PushTransform(new ScaleTransform(Espejo ? -1 : 1, Volteo ? -1 : 1, tamano.Width / 2, tamano.Height / 2));
        if (EsMonocromo(this, Glifo)) dc.DrawGeometry(Foreground, null, arte.GeometriaDeGlifo(Glifo, escala));
        else dc.DrawImage(arte.Glifo(Glifo, escala, ContextoDeVista.GetTema(this)), new Rect(tamano));
        if (volteos) dc.Pop();
        if (movido) dc.Pop();
    }

    // El contrato dice qué glifos llevan paleta (mono = false); sin contrato, los de la tabla de ESQUEMA §12.
    private static bool EsMonocromo(DependencyObject d, string id) =>
        ContextoDeVista.GetContrato(d) is { } contrato && contrato.Glifos.TryGetValue(id, out var g) ? g.Mono : id is not ("claude" or "antigravity" or "gemini" or "ficha-espera" or "ficha-limite");
}