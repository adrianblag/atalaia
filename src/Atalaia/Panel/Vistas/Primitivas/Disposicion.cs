using System.Windows;
using WpfPanel = System.Windows.Controls.Panel;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>
/// Una fila como el <c>display:flex</c> de la página: los hijos de izquierda a derecha con <see cref="Hueco"/> entre
/// ellos (el <c>gap</c>), centrados en vertical salvo que pidan otra cosa. <see cref="EstirarProperty"/> reparte el
/// sitio que sobra (<c>flex: 1</c>, sin contar su ancho), <see cref="CrecerProperty"/> también, pero contando su ancho
/// (<c>flex: 1 1 auto</c>: el texto de una fila de menú, que la ensancha, o la etiqueta de una fila de Ajustes) y
/// <see cref="EncogerProperty"/> cede ancho si no cabe (<c>flex: 0 1 auto</c>, el nombre con puntos suspensivos). Los
/// ocultos no cuentan ni dejan hueco.
/// </summary>
public sealed class Fila : WpfPanel
{
    public static readonly DependencyProperty HuecoProperty = DependencyProperty.Register(
        nameof(Hueco), typeof(double), typeof(Fila), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty EstirarProperty = DependencyProperty.RegisterAttached(
        "Estirar", typeof(bool), typeof(Fila), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static readonly DependencyProperty EncogerProperty = DependencyProperty.RegisterAttached(
        "Encoger", typeof(bool), typeof(Fila), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static readonly DependencyProperty CrecerProperty = DependencyProperty.RegisterAttached(
        "Crecer", typeof(bool), typeof(Fila), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public double Hueco { get => (double)GetValue(HuecoProperty); set => SetValue(HuecoProperty, value); }

    public static bool GetCrecer(DependencyObject d) => (bool)d.GetValue(CrecerProperty);

    public static void SetCrecer(DependencyObject d, bool valor) => d.SetValue(CrecerProperty, valor);

    public static bool GetEstirar(DependencyObject d) => (bool)d.GetValue(EstirarProperty);

    public static void SetEstirar(DependencyObject d, bool valor) => d.SetValue(EstirarProperty, valor);

    public static bool GetEncoger(DependencyObject d) => (bool)d.GetValue(EncogerProperty);

    public static void SetEncoger(DependencyObject d, bool valor) => d.SetValue(EncogerProperty, valor);

    private double[] _anchos = [];

    protected override Size MeasureOverride(Size disponible)
    {
        var hijos = InternalChildren;
        _anchos = new double[hijos.Count];
        double total = 0, alto;
        var visibles = 0;
        // Primero, cada hijo a su tamaño natural.
        for (var i = 0; i < hijos.Count; i++)
        {
            var h = hijos[i];
            h.Measure(new Size(double.PositiveInfinity, disponible.Height));
            if (h.Visibility == Visibility.Collapsed) continue;
            visibles++;
            _anchos[i] = GetEstirar(h) ? 0 : h.DesiredSize.Width;
            total += _anchos[i];
        }
        total += Hueco * Math.Max(0, visibles - 1);
        // Si no cabe, encogen los que pueden, a partes iguales del exceso (como flex-shrink con la misma base).
        if (!double.IsInfinity(disponible.Width) && total > disponible.Width)
        {
            var exceso = total - disponible.Width;
            var encogibles = 0.0;
            for (var i = 0; i < hijos.Count; i++)
                if (hijos[i].Visibility != Visibility.Collapsed && GetEncoger(hijos[i])) encogibles += _anchos[i];
            if (encogibles > 0)
                for (var i = 0; i < hijos.Count; i++)
                {
                    var h = hijos[i];
                    if (h.Visibility == Visibility.Collapsed || !GetEncoger(h)) continue;
                    _anchos[i] = Math.Max(0, _anchos[i] - exceso * _anchos[i] / encogibles);
                    h.Measure(new Size(_anchos[i], disponible.Height));
                }
            total = Math.Min(total, disponible.Width);
        }
        // Los que se estiran y además pueden encoger se miden con lo que les va a tocar: así recortan con puntos suspensivos.
        if (!double.IsInfinity(disponible.Width) && hijos.Cast<UIElement>().Count(Elastico) is > 0 and var n)
        {
            var suyo = Math.Max(0, disponible.Width - total) / n;
            foreach (UIElement h in hijos)
                if (Elastico(h) && GetEncoger(h) && h.DesiredSize.Width > suyo) h.Measure(new Size(suyo, disponible.Height));
        }
        // Al encoger, un texto que parte en líneas crece hacia abajo.
        alto = 0;
        foreach (UIElement h in hijos)
            if (h.Visibility != Visibility.Collapsed) alto = Math.Max(alto, h.DesiredSize.Height);
        return new Size(total, alto);

        static bool Elastico(UIElement h) => h.Visibility != Visibility.Collapsed && GetEstirar(h);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var hijos = InternalChildren;
        if (_anchos.Length != hijos.Count) return final;
        double fijos = 0;
        int visibles = 0, estirables = 0, crecibles = 0;
        for (var i = 0; i < hijos.Count; i++)
        {
            if (hijos[i].Visibility == Visibility.Collapsed) continue;
            visibles++;
            if (GetEstirar(hijos[i])) estirables++;
            else fijos += _anchos[i];
            if (GetCrecer(hijos[i]) && !GetEstirar(hijos[i])) crecibles++;
        }
        var sobra = Math.Max(0, final.Width - fijos - Hueco * Math.Max(0, visibles - 1));
        double x = 0;
        var primero = true;
        for (var i = 0; i < hijos.Count; i++)
        {
            var h = hijos[i];
            if (h.Visibility == Visibility.Collapsed) continue;
            if (!primero) x += Hueco;
            primero = false;
            // Lo que sobra es de los que se estiran; si no hay, de los que crecen, encima de su ancho.
            var ancho = GetEstirar(h) ? sobra / estirables : estirables == 0 && GetCrecer(h) ? _anchos[i] + sobra / crecibles : _anchos[i];
            var altoHijo = Math.Min(h.DesiredSize.Height, final.Height);
            var y = (h as FrameworkElement)?.VerticalAlignment switch
            {
                VerticalAlignment.Top => 0,
                VerticalAlignment.Bottom => final.Height - altoHijo,
                VerticalAlignment.Stretch when h is FrameworkElement { Height: double.NaN } => 0,
                _ => (final.Height - altoHijo) / 2,
            };
            if (h is FrameworkElement { VerticalAlignment: VerticalAlignment.Stretch, Height: double.NaN }) altoHijo = final.Height;
            h.Arrange(new Rect(x, y, ancho, altoHijo));
            x += ancho;
        }
        return final;
    }
}

/// <summary>Una columna con <see cref="Hueco"/> entre hijos (el <c>gap</c> de un flex en columna). Los ocultos no dejan hueco.</summary>
public sealed class Pila : WpfPanel
{
    public static readonly DependencyProperty HuecoProperty = DependencyProperty.Register(
        nameof(Hueco), typeof(double), typeof(Pila), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Hueco { get => (double)GetValue(HuecoProperty); set => SetValue(HuecoProperty, value); }

    protected override Size MeasureOverride(Size disponible)
    {
        double ancho = 0, alto = 0;
        var visibles = 0;
        foreach (UIElement h in InternalChildren)
        {
            h.Measure(new Size(disponible.Width, double.PositiveInfinity));
            if (h.Visibility == Visibility.Collapsed) continue;
            visibles++;
            ancho = Math.Max(ancho, h.DesiredSize.Width);
            alto += h.DesiredSize.Height;
        }
        return new Size(ancho, alto + Hueco * Math.Max(0, visibles - 1));
    }

    protected override Size ArrangeOverride(Size final)
    {
        double y = 0;
        var primero = true;
        foreach (UIElement h in InternalChildren)
        {
            if (h.Visibility == Visibility.Collapsed) continue;
            if (!primero) y += Hueco;
            primero = false;
            h.Arrange(new Rect(0, y, final.Width, h.DesiredSize.Height));
            y += h.DesiredSize.Height;
        }
        return final;
    }
}

/// <summary>
/// Márgenes y rellenos hechos de medidas de los tokens (<c>Medida.*</c>, ya redondeadas). Cada lado es una propiedad
/// adjunta a la que se le pone la referencia del recurso (<c>SetResourceReference</c>), así que el margen se rehace solo
/// cuando el diccionario de la ventana cambia (otra escala). Un lado puede sumar varias medidas (marco + relleno).
/// </summary>
public static class Espacio
{
    private static readonly DependencyProperty[] Margenes = [.. new[] { "MI", "MA", "MD", "MB", "MI2", "MA2", "MD2", "MB2" }.Select(Lado)];
    private static readonly DependencyProperty[] Rellenos = [.. new[] { "RI", "RA", "RD", "RB", "RI2", "RA2", "RD2", "RB2" }.Select(Lado)];

    /// <summary>Los márgenes en negativo: para sacar un elemento por fuera de su caja (<c>margin: calc(-1 * x)</c>).</summary>
    public static readonly DependencyProperty NegativoProperty = DependencyProperty.RegisterAttached(
        "Negativo", typeof(bool), typeof(Espacio), new PropertyMetadata(false, Rehacer));

    private static DependencyProperty Lado(string nombre) => DependencyProperty.RegisterAttached(
        nombre, typeof(double), typeof(Espacio), new PropertyMetadata(0.0, Rehacer));

    private static void Rehacer(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement f) return;
        double L(DependencyProperty[] ps, int i) => (double)f.GetValue(ps[i]) + (double)f.GetValue(ps[i + 4]);
        if (Array.IndexOf(Rellenos, e.Property) >= 0)
        {
            var t = new Thickness(L(Rellenos, 0), L(Rellenos, 1), L(Rellenos, 2), L(Rellenos, 3));
            switch (f)
            {
                case System.Windows.Controls.Control c: c.Padding = t; break;
                case System.Windows.Controls.Border b: b.Padding = t; break;
                case System.Windows.Controls.TextBlock tb: tb.Padding = t; break;
            }
            return;
        }
        var signo = (bool)f.GetValue(NegativoProperty) ? -1 : 1;
        f.Margin = new Thickness(signo * L(Margenes, 0), signo * L(Margenes, 1), signo * L(Margenes, 2), signo * L(Margenes, 3));
    }

    /// <summary>
    /// El margen de cada lado con medidas de los tokens (ids de <c>tokens.sizes</c>; varios separados por «+» se suman,
    /// y uno que empieza por «px:» es de <c>tokens.pixels</c>). Null deja ese lado a 0.
    /// </summary>
    public static T Margen<T>(this T e, string? izquierda = null, string? arriba = null, string? derecha = null, string? abajo = null, bool negativo = false)
        where T : FrameworkElement
    {
        e.SetValue(NegativoProperty, negativo);
        Poner(e, Margenes, 0, izquierda);
        Poner(e, Margenes, 1, arriba);
        Poner(e, Margenes, 2, derecha);
        Poner(e, Margenes, 3, abajo);
        return e;
    }

    /// <summary>El relleno (<c>Padding</c> de un control, un borde o un texto) con medidas de los tokens, como <see cref="Margen"/>.</summary>
    public static T Relleno<T>(this T e, string? izquierda = null, string? arriba = null, string? derecha = null, string? abajo = null)
        where T : FrameworkElement
    {
        Poner(e, Rellenos, 0, izquierda);
        Poner(e, Rellenos, 1, arriba);
        Poner(e, Rellenos, 2, derecha);
        Poner(e, Rellenos, 3, abajo);
        return e;
    }

    private static void Poner(FrameworkElement e, DependencyProperty[] ps, int lado, string? ids)
    {
        e.ClearValue(ps[lado]);
        e.ClearValue(ps[lado + 4]);
        if (ids is null) return;
        var partes = ids.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length > 2) throw new ArgumentException($"Como mucho dos medidas por lado: «{ids}»", nameof(ids));
        for (var i = 0; i < partes.Length; i++)
            e.SetResourceReference(ps[lado + 4 * i], partes[i].StartsWith("px:", StringComparison.Ordinal) ? Recursos.Pixel(partes[i][3..]) : Recursos.Medida(partes[i]));
    }
}