using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Atalaia.Panel.Vistas.Primitivas;
using WpfPanel = System.Windows.Controls.Panel;

namespace Atalaia.VentanaGrande;

/// <summary>
/// Las hojas del tablón, una debajo de otra. La que lleva <c>Crece</c> se queda con el alto que sobra (o con su mínimo, y
/// entonces el tablón se desplaza).
/// </summary>
internal sealed class ColumnaDelTablon : WpfPanel
{
    private const double Hueco = 11;

    public static readonly DependencyProperty CreceProperty = DependencyProperty.RegisterAttached(
        "Crece", typeof(double), typeof(ColumnaDelTablon), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    /// <summary>El mínimo de la hoja que crece; 0, la hoja mide lo suyo.</summary>
    public static double GetCrece(DependencyObject d) => (double)d.GetValue(CreceProperty);

    public static void SetCrece(DependencyObject d, double minimo) => d.SetValue(CreceProperty, minimo);

    private double _alto;

    /// <summary>El alto a la vista.</summary>
    public double AltoALaVista
    {
        get => _alto;
        set
        {
            if (_alto == value) return;
            _alto = value;
            InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size disponible)
    {
        var fijo = Hueco * Math.Max(0, InternalChildren.Count - 1);
        UIElement? crece = null;
        foreach (UIElement h in InternalChildren)
        {
            if (GetCrece(h) > 0) { crece = h; continue; }
            h.Measure(new Size(disponible.Width, double.PositiveInfinity));
            fijo += h.DesiredSize.Height;
        }
        if (crece is null) return new Size(0, fijo);
        var alto = Math.Max(GetCrece(crece), AltoALaVista - fijo);
        crece.Measure(new Size(disponible.Width, alto));
        return new Size(0, fijo + alto);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var fijo = Hueco * Math.Max(0, InternalChildren.Count - 1);
        foreach (UIElement h in InternalChildren)
            if (GetCrece(h) == 0) fijo += h.DesiredSize.Height;
        double y = 0;
        foreach (UIElement h in InternalChildren)
        {
            var alto = GetCrece(h) is > 0 and var minimo ? Math.Max(minimo, AltoALaVista - fijo) : h.DesiredSize.Height;
            h.Arrange(new Rect(0, y, final.Width, alto));
            y += alto + Hueco;
        }
        return final;
    }
}

/// <summary>
/// Una lista que se desplaza dentro de su hoja: nunca deja un renglón a medias por abajo y lleva a la derecha una barra
/// fina. Con el teclado, se desplaza con las flechas.
/// </summary>
internal sealed class ListaCabal : Grid
{
    private readonly Pila _pila = new();
    private readonly BarraFina _barra;

    public ListaCabal()
    {
        Vista = new ScrollViewer
        {
            Content = _pila, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = true, PanningMode = PanningMode.VerticalOnly, FocusVisualStyle = null,
            Margin = new Thickness(0, 0, -5, 0),   // la letra llega hasta la barra
        };
        _barra = new BarraFina(Vista) { HorizontalAlignment = HorizontalAlignment.Right };
        var foco = new AnilloDeFoco { Visibility = Visibility.Hidden }.ConPixel(AnilloDeFoco.GrosorProperty, "foco-grosor").ConPincel(AnilloDeFoco.ColorProperty, "foco").Aparte(-4, -2, -4, -2);
        Vista.GotKeyboardFocus += (_, _) => foco.Visibility = EntradaReciente.EsTeclado ? Visibility.Visible : Visibility.Hidden;
        Vista.LostKeyboardFocus += (_, _) => foco.Visibility = Visibility.Hidden;
        Vista.ScrollChanged += (_, e) =>
        {
            if (e.VerticalOffset + 2 * e.ViewportHeight > e.ExtentHeight) FaltaPoco?.Invoke(this, EventArgs.Empty);
        };
        Children.Add(Vista);
        Children.Add(_barra);
        Children.Add(foco);
    }

    public ScrollViewer Vista { get; }

    /// <summary>Los renglones. Los que no pueden quedar los últimos a la vista (el rótulo de un día) llevan <c>Tag</c>.</summary>
    public UIElementCollection Renglones => _pila.Children;

    /// <summary>Se está llegando al final: es el momento de añadir más renglones.</summary>
    public event EventHandler? FaltaPoco;

    protected override Size ArrangeOverride(Size final)
    {
        double y = 0, cabal = 0;
        foreach (FrameworkElement r in _pila.Children)
        {
            y += r.DesiredSize.Height;
            if (y > final.Height + 0.5) break;
            if (r.Tag is null) cabal = y;
        }
        // Todo cabe, o no cabe ni uno: el alto entero
        base.ArrangeOverride(y <= final.Height + 0.5 || cabal == 0 ? final : new Size(final.Width, cabal));
        return final;
    }

    protected override Size MeasureOverride(Size disponible)
    {
        base.MeasureOverride(disponible);
        return new Size(0, double.IsInfinity(disponible.Height) ? _pila.DesiredSize.Height : Math.Min(disponible.Height, _pila.DesiredSize.Height));
    }
}
