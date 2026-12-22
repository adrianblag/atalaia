using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>La barra de una lista o de un texto largo: solo el mando, que se arrastra.</summary>
internal sealed class BarraFina : FrameworkElement
{
    private static readonly DependencyProperty TintaProperty = DependencyProperty.Register(
        "Tinta", typeof(Brush), typeof(BarraFina), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly ScrollViewer _vista;
    private double? _agarre;

    /// <param name="color">El del mando, según sobre qué vaya.</param>
    public BarraFina(ScrollViewer vista, string color = "tarjeta-marco")
    {
        _vista = vista;
        Width = 12;
        Margin = new Thickness(0, 0, -12, 0);
        Cursor = Cursors.Arrow;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        vista.ScrollChanged += (_, _) => InvalidateVisual();
        this.ConPincel(TintaProperty, color);
    }

    private (double Y, double Alto)? Mando
    {
        get
        {
            double h = ActualHeight, sobra = _vista.ExtentHeight - _vista.ViewportHeight;
            if (sobra < 1 || h < 24) return null;
            var alto = Math.Max(20, h * _vista.ViewportHeight / _vista.ExtentHeight);
            return ((h - alto) * _vista.VerticalOffset / sobra, alto);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Mando is not { } m) return;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        dc.DrawRectangle((Brush?)GetValue(TintaProperty), null, new Rect(IsMouseOver || _agarre is not null ? 5 : 7, m.Y, IsMouseOver || _agarre is not null ? 6 : 4, m.Alto));
    }

    protected override void OnMouseEnter(MouseEventArgs e) => InvalidateVisual();

    protected override void OnMouseLeave(MouseEventArgs e) => InvalidateVisual();

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (Mando is not { } m) return;
        var y = e.GetPosition(this).Y;
        e.Handled = true;
        if (y < m.Y || y > m.Y + m.Alto)
        {
            _vista.ScrollToVerticalOffset(_vista.VerticalOffset + (y < m.Y ? -1 : 1) * _vista.ViewportHeight);
            return;
        }
        _agarre = y - m.Y;
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_agarre is not { } a || Mando is not { } m || ActualHeight - m.Alto < 1) return;
        _vista.ScrollToVerticalOffset((e.GetPosition(this).Y - a) / (ActualHeight - m.Alto) * (_vista.ExtentHeight - _vista.ViewportHeight));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _agarre = null;
        InvalidateVisual();
    }
}
