using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>
/// Las formas escalonadas del pixel art de la interfaz (ESQUEMA §13, «Formas escalonadas»): rectángulos con las
/// esquinas recortadas en escalones. Se dibujan como un polígono en coordenadas que son múltiplos de P / escala DIP
/// sobre medidas ya redondeadas: con el elemento en píxel físico entero, cada borde cae entre dos píxeles y no hay
/// suavizado que lo emborrone (nada de recortes con antialias ni escalados no enteros).
/// </summary>
internal static class Escalonado
{
    /// <summary>
    /// El contorno de un rectángulo con <paramref name="pasos"/> escalones de <paramref name="escalon"/> DIP en cada
    /// esquina, en sentido horario. Con 0 pasos, el rectángulo.
    /// </summary>
    public static void Contorno(StreamGeometryContext g, Rect r, double escalon, int pasos)
    {
        double s = escalon, x0 = r.Left, y0 = r.Top, x1 = r.Right, y1 = r.Bottom;
        var n = s > 0 ? pasos : 0;
        g.BeginFigure(new Point(x0 + n * s, y0), isFilled: true, isClosed: true);
        g.LineTo(new Point(x1 - n * s, y0), true, false);
        for (var k = n; k >= 1; k--)
        {
            g.LineTo(new Point(x1 - k * s, y0 + (n - k + 1) * s), true, false);
            g.LineTo(new Point(x1 - (k - 1) * s, y0 + (n - k + 1) * s), true, false);
        }
        g.LineTo(new Point(x1, y1 - n * s), true, false);
        for (var k = 1; k <= n; k++)
        {
            g.LineTo(new Point(x1 - k * s, y1 - (n - k + 1) * s), true, false);
            g.LineTo(new Point(x1 - k * s, y1 - (n - k) * s), true, false);
        }
        g.LineTo(new Point(x0 + n * s, y1), true, false);
        for (var k = n; k >= 1; k--)
        {
            g.LineTo(new Point(x0 + k * s, y1 - (n - k + 1) * s), true, false);
            g.LineTo(new Point(x0 + (k - 1) * s, y1 - (n - k + 1) * s), true, false);
        }
        g.LineTo(new Point(x0, y0 + n * s), true, false);
        for (var k = 1; k <= n; k++)
        {
            g.LineTo(new Point(x0 + k * s, y0 + (n - k + 1) * s), true, false);
            g.LineTo(new Point(x0 + k * s, y0 + (n - k) * s), true, false);
        }
    }

    /// <summary>Una forma llena; null si no cabe.</summary>
    public static Geometry? Forma(Rect r, double escalon, int pasos)
    {
        if (r.Width <= 2 * pasos * escalon || r.Height <= 2 * pasos * escalon) return null;
        var g = new StreamGeometry();
        using (var c = g.Open()) Contorno(c, r, escalon, pasos);
        g.Freeze();
        return g;
    }

    /// <summary>Un marco de <paramref name="grosor"/> DIP: la forma de fuera menos la de dentro (con un escalón menos).</summary>
    public static Geometry? Marco(Rect r, double escalon, int pasos, double grosor)
    {
        if (r.Width <= 2 * pasos * escalon || r.Height <= 2 * pasos * escalon) return null;
        var g = new StreamGeometry { FillRule = FillRule.EvenOdd };
        using (var c = g.Open())
        {
            Contorno(c, r, escalon, pasos);
            var dentro = Dentro(r, grosor);
            if (dentro.Width > 0 && dentro.Height > 0) Contorno(c, dentro, escalon, Math.Max(0, pasos - 1));
        }
        g.Freeze();
        return g;
    }

    /// <summary>Un anillo de foco de <paramref name="grosor"/> DIP por fuera de <paramref name="r"/>, con las esquinas recortadas un escalón.</summary>
    public static Geometry? Anillo(Rect r, double grosor)
    {
        if (grosor <= 0) return null;
        var fuera = new Rect(r.X - grosor, r.Y - grosor, r.Width + 2 * grosor, r.Height + 2 * grosor);
        var g = new StreamGeometry { FillRule = FillRule.EvenOdd };
        using (var c = g.Open())
        {
            Contorno(c, fuera, grosor, 1);
            Contorno(c, r, 0, 0);
        }
        g.Freeze();
        return g;
    }

    public static Rect Dentro(Rect r, double d) =>
        r.Width > 2 * d && r.Height > 2 * d ? new Rect(r.X + d, r.Y + d, r.Width - 2 * d, r.Height - 2 * d) : Rect.Empty;
}

/// <summary>
/// Un pincel que pasa de un color a otro con el movimiento <c>boton</c> (150 ms, el <c>ease</c> de CSS) o de golpe sin
/// movimiento. Como en CSS, un color transparente se mezcla conservando el tono del otro (sin pasar por gris).
/// </summary>
internal sealed class ColorAnimado
{
    private static readonly KeySpline Suave = new(0.25, 0.1, 0.25, 1);

    public SolidColorBrush Pincel { get; } = new(Colors.Transparent);

    public void Ir(Color destino, TimeSpan duracion)
    {
        var actual = Pincel.Color;
        if (duracion <= TimeSpan.Zero || actual == destino)
        {
            Pincel.BeginAnimation(SolidColorBrush.ColorProperty, null);
            Pincel.Color = destino;
            return;
        }
        // Desde o hacia transparente: mismo tono con alfa 0, como la mezcla premultiplicada de CSS.
        if (actual.A == 0) actual = Color.FromArgb(0, destino.R, destino.G, destino.B);
        if (destino.A == 0) destino = Color.FromArgb(0, actual.R, actual.G, actual.B);
        var a = new ColorAnimationUsingKeyFrames { Duration = duracion, FillBehavior = FillBehavior.HoldEnd };
        a.KeyFrames.Add(new DiscreteColorKeyFrame(actual, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        a.KeyFrames.Add(new SplineColorKeyFrame(destino, KeyTime.FromTimeSpan(duracion), Suave));
        // El valor base es el destino: si otra transición empieza a medias, parte del color animado de ahora.
        Pincel.Color = destino;
        Pincel.BeginAnimation(SolidColorBrush.ColorProperty, a, HandoffBehavior.SnapshotAndReplace);
    }

    public static Color De(Brush? pincel) => pincel is SolidColorBrush s ? Color.FromArgb((byte)(s.Color.A * s.Opacity), s.Color.R, s.Color.G, s.Color.B) : Colors.Transparent;
}

/// <summary>
/// Un decorador con fondo y marco escalonados (botones, fichas, tarjetas, controles de Ajustes). El hijo va dentro del
/// marco y de su relleno. Los colores pasan con el movimiento <c>boton</c> si <see cref="Transicion"/> lo pide y hay
/// movimiento (ESQUEMA §13).
/// </summary>
public class FormaEscalonada : System.Windows.Controls.Decorator
{
    public static readonly DependencyProperty FondoProperty = DependencyProperty.Register(
        nameof(Fondo), typeof(Brush), typeof(FormaEscalonada), new FrameworkPropertyMetadata(null, AlCambiarColor));

    public static readonly DependencyProperty MarcoProperty = DependencyProperty.Register(
        nameof(Marco), typeof(Brush), typeof(FormaEscalonada), new FrameworkPropertyMetadata(null, AlCambiarColor));

    /// <summary>Grosor del marco en DIP (unidades P ya pasadas a DIP: <c>Pixel.*</c>). 0, sin marco.</summary>
    public static readonly DependencyProperty GrosorProperty = DependencyProperty.Register(
        nameof(Grosor), typeof(double), typeof(FormaEscalonada), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Lado de cada escalón en DIP (<c>Pixel.FichaEscalon</c>, <c>Pixel.TarjetaEscalon</c>…).</summary>
    public static readonly DependencyProperty EscalonProperty = DependencyProperty.Register(
        nameof(Escalon), typeof(double), typeof(FormaEscalonada), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Escalones por esquina de la forma de fuera: 1 en botones y fichas, 2 en las tarjetas.</summary>
    public static readonly DependencyProperty PasosProperty = DependencyProperty.Register(
        nameof(Pasos), typeof(int), typeof(FormaEscalonada), new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RellenoIzquierdoProperty = Relleno(nameof(RellenoIzquierdo));
    public static readonly DependencyProperty RellenoArribaProperty = Relleno(nameof(RellenoArriba));
    public static readonly DependencyProperty RellenoDerechoProperty = Relleno(nameof(RellenoDerecho));
    public static readonly DependencyProperty RellenoAbajoProperty = Relleno(nameof(RellenoAbajo));

    /// <summary>Si los cambios de color pasan con el movimiento <c>boton</c> (hover y pulsado).</summary>
    public static readonly DependencyProperty TransicionProperty = DependencyProperty.Register(
        nameof(Transicion), typeof(bool), typeof(FormaEscalonada), new FrameworkPropertyMetadata(false));

    private readonly ColorAnimado _fondo = new(), _marco = new();
    private bool _pintado;

    public Brush? Fondo { get => (Brush?)GetValue(FondoProperty); set => SetValue(FondoProperty, value); }

    public Brush? Marco { get => (Brush?)GetValue(MarcoProperty); set => SetValue(MarcoProperty, value); }

    public double Grosor { get => (double)GetValue(GrosorProperty); set => SetValue(GrosorProperty, value); }

    public double Escalon { get => (double)GetValue(EscalonProperty); set => SetValue(EscalonProperty, value); }

    public int Pasos { get => (int)GetValue(PasosProperty); set => SetValue(PasosProperty, value); }

    public double RellenoIzquierdo { get => (double)GetValue(RellenoIzquierdoProperty); set => SetValue(RellenoIzquierdoProperty, value); }

    public double RellenoArriba { get => (double)GetValue(RellenoArribaProperty); set => SetValue(RellenoArribaProperty, value); }

    public double RellenoDerecho { get => (double)GetValue(RellenoDerechoProperty); set => SetValue(RellenoDerechoProperty, value); }

    public double RellenoAbajo { get => (double)GetValue(RellenoAbajoProperty); set => SetValue(RellenoAbajoProperty, value); }

    public bool Transicion { get => (bool)GetValue(TransicionProperty); set => SetValue(TransicionProperty, value); }

    private static DependencyProperty Relleno(string nombre) => DependencyProperty.Register(
        nombre, typeof(double), typeof(FormaEscalonada), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    private static void AlCambiarColor(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var f = (FormaEscalonada)d;
        // El primer color se pone de golpe: solo los cambios de estado (hover, pulsado) pasan con movimiento.
        var duracion = f._pintado && f.Transicion ? Movimientos.Boton(f) : TimeSpan.Zero;
        var destino = ColorAnimado.De((Brush?)e.NewValue);
        if (e.Property == FondoProperty) f._fondo.Ir(destino, duracion);
        else f._marco.Ir(destino, duracion);
    }

    private Thickness Interior => new(Grosor + RellenoIzquierdo, Grosor + RellenoArriba, Grosor + RellenoDerecho, Grosor + RellenoAbajo);

    protected override Size MeasureOverride(Size constraint)
    {
        var i = Interior;
        var hueco = new Size(i.Left + i.Right, i.Top + i.Bottom);
        if (Child is null) return hueco;
        Child.Measure(new Size(Math.Max(0, constraint.Width - hueco.Width), Math.Max(0, constraint.Height - hueco.Height)));
        return new Size(Child.DesiredSize.Width + hueco.Width, Child.DesiredSize.Height + hueco.Height);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var i = Interior;
        Child?.Arrange(new Rect(i.Left, i.Top, Math.Max(0, arrangeSize.Width - i.Left - i.Right), Math.Max(0, arrangeSize.Height - i.Top - i.Bottom)));
        return arrangeSize;
    }

    protected override void OnRender(DrawingContext dc)
    {
        _pintado = true;
        var r = new Rect(RenderSize);
        if (Grosor > 0 && Marco is not null && Escalonado.Marco(r, Escalon, Pasos, Grosor) is { } marco)
            dc.DrawGeometry(_marco.Pincel, null, marco);
        var fondo = Grosor > 0 ? Escalonado.Forma(Escalonado.Dentro(r, Grosor), Escalon, Math.Max(0, Pasos - 1)) : Escalonado.Forma(r, Escalon, Pasos);
        if (Fondo is not null && fondo is not null) dc.DrawGeometry(_fondo.Pincel, null, fondo);
    }
}

/// <summary>
/// El anillo de foco escalonado (ESQUEMA §13): <c>Pixel.FocoGrosor</c> por fuera de la caja de su elemento, con las
/// esquinas recortadas un escalón. Va dentro de la plantilla, con un margen negativo de su grosor.
/// </summary>
public sealed class AnilloDeFoco : FrameworkElement
{
    public static readonly DependencyProperty GrosorProperty = DependencyProperty.Register(
        nameof(Grosor), typeof(double), typeof(AnilloDeFoco), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color), typeof(Brush), typeof(AnilloDeFoco), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    static AnilloDeFoco() => IsHitTestVisibleProperty.OverrideMetadata(typeof(AnilloDeFoco), new UIPropertyMetadata(false));

    public double Grosor { get => (double)GetValue(GrosorProperty); set => SetValue(GrosorProperty, value); }

    public Brush? Color { get => (Brush?)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        // El elemento ocupa la caja más el grosor por cada lado: el hueco de dentro es la caja del control.
        var t = Grosor;
        if (Color is null || t <= 0 || RenderSize.Width <= 2 * t || RenderSize.Height <= 2 * t) return;
        if (Escalonado.Anillo(new Rect(t, t, RenderSize.Width - 2 * t, RenderSize.Height - 2 * t), t) is { } g) dc.DrawGeometry(Color, null, g);
    }
}

/// <summary>Los tokens <c>motion</c> que usan las vistas, leídos del contrato heredado (ESQUEMA §13).</summary>
internal static class Movimientos
{
    /// <summary>La duración del movimiento <c>boton</c>, o cero sin movimiento o sin contrato.</summary>
    public static TimeSpan Boton(DependencyObject d) => Duracion(d, "boton");

    public static TimeSpan Duracion(DependencyObject d, string id) =>
        ContextoDeVista.GetConMovimiento(d) && ContextoDeVista.GetContrato(d) is { } c && c.Tokens.Movimientos.TryGetValue(id, out var m)
            ? m.Duracion : TimeSpan.Zero;

    public static Diorama.Movimiento? De(DependencyObject d, string id) =>
        ContextoDeVista.GetContrato(d) is { } c && c.Tokens.Movimientos.TryGetValue(id, out var m) ? m : null;
}
