using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Atalaia.Diorama;
using Atalaia.Panel.Vistas.Primitivas;
using WpfPanel = System.Windows.Controls.Panel;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// Una caja flotante del panel (40-pantallas.js, <c>flotante()</c>): en una capa, bajo el botón que la abre y sobre un velo
/// que coge los clics de fuera (un clic fuera o Esc la cierran), con el marco de los menús (borde de un píxel físico por
/// fuera y la sombra en elementos aparte) y el foco dentro (Tab da la vuelta). Las cajas concretas pintan en
/// <see cref="Caja"/>: la de inicio de sesión, la confirmación de «Cerrar del todo» y la de una cuenta nueva.
/// </summary>
public abstract class CajaFlotante : UserControl
{
    private readonly List<Border> _sombras = [];
    private readonly Border _fondo = new();
    private readonly Border _anillo = new() { IsHitTestVisible = false };
    private readonly bool _alerta;
    private Action? _quitar;

    /// <param name="nombre">El nombre para el Narrador.</param>
    /// <param name="alerta">Es una confirmación (<c>alertdialog</c>).</param>
    protected CajaFlotante(string nombre, bool alerta = false)
    {
        _alerta = alerta;
        Focusable = false;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.Cycle);
        AutomationProperties.SetName(this, nombre);
        this.ConMedida(WidthProperty, "flotante-ancho").Tinta("texto").Fuente("texto");

        Caja.ConMedida(Pila.HuecoProperty, "flotante-hueco");
        _fondo.Child = Caja;
        _fondo.ConPincel(Border.BackgroundProperty, "panel-fondo");
        _fondo.Relleno("flotante-relleno", "flotante-relleno", "flotante-relleno", "flotante-relleno");
        _anillo.ConPincel(Border.BorderBrushProperty, "panel-borde");
        var raiz = new Grid();
        for (var i = 0; i < 2; i++)
        {
            var s = new Border { IsHitTestVisible = false };
            s.ConPincel(Border.BackgroundProperty, "panel-fondo");
            _sombras.Add(s);
            raiz.Children.Add(s);
        }
        raiz.Children.Add(_fondo);
        raiz.Children.Add(_anillo);
        Content = raiz;
        Loaded += (_, _) => PonerMarco();
        // Se va con el panel (al ocultarse): ya no se pinta.
        Unloaded += (_, _) =>
        {
            Cerrada = true;
            AlCerrarse();
        };
    }

    /// <summary>Donde pinta cada caja, de arriba abajo.</summary>
    protected Pila Caja { get; } = new();

    /// <summary>Ya no está (cerrada o ida con el panel).</summary>
    protected bool Cerrada { get; private set; }

    /// <summary>La pone en una capa del panel, bajo <paramref name="ancla"/>.</summary>
    protected static T Montar<T>(IAnfitrionDelPanel anfitrion, FrameworkElement ancla, T caja) where T : CajaFlotante
    {
        var velo = new CapaFlotante(caja, ancla) { Background = Brushes.Transparent };
        velo.MouseDown += (_, e) =>
        {
            if (!ReferenceEquals(e.OriginalSource, velo)) return;
            e.Handled = true;
            caja.Cerrar();
        };
        caja._quitar = anfitrion.PonerCapa(velo, foco: true);
        return caja;
    }

    /// <summary>La quita.</summary>
    public void Cerrar()
    {
        if (Cerrada) return;
        Cerrada = true;
        _quitar?.Invoke();
        AlCerrarse();
    }

    /// <summary>Al irse (cerrada o con el panel): soltar lo que tenga vivo.</summary>
    protected virtual void AlCerrarse()
    {
    }

    /// <summary>El título de la caja, con un glifo delante si lo lleva («atencion» en las confirmaciones).</summary>
    protected UIElement Titulo(string texto, string? glifo = null)
    {
        var t = Recursos.Texto(texto, "nombre", recortar: false);
        t.TextWrapping = TextWrapping.Wrap;
        if (glifo is null) return t;
        var fila = new Fila { Children = { new GlifoPixel(glifo), t } };
        Fila.SetEncoger(t, true);
        fila.ConMedida(Fila.HuecoProperty, "indicador-hueco");
        return fila;
    }

    /// <summary>Un párrafo que se parte en líneas.</summary>
    protected static TextBlock Parrafo(string texto, string? color = null)
    {
        var p = Recursos.Texto(texto, color: color, recortar: false);
        p.TextWrapping = TextWrapping.Wrap;
        return p;
    }

    /// <summary>La fila de botones, a la derecha.</summary>
    protected static Fila FilaDeBotones(params UIElement[] botones)
    {
        var fila = new Fila { HorizontalAlignment = HorizontalAlignment.Right };
        fila.ConMedida(Fila.HuecoProperty, "cabecera-hueco");
        fila.Margen(null, "espaciado-2", null, null);
        foreach (var b in botones) fila.Children.Add(b);
        return fila;
    }

    /// <summary>Pone el foco en <paramref name="foco"/> cuando la caja ya está en pantalla.</summary>
    protected void Enfocar(IInputElement foco) =>
        Dispatcher.BeginInvoke(() => { if (!Cerrada) foco.Focus(); }, System.Windows.Threading.DispatcherPriority.Input);

    private void PonerMarco()
    {
        var px = 1 / VisualTreeHelper.GetDpi(this).DpiScaleX;
        var r = Recursos.BuscarMedida(this, "panel-radio");
        _fondo.CornerRadius = new CornerRadius(r);
        _anillo.Margin = new Thickness(-px);
        _anillo.BorderThickness = new Thickness(px);
        _anillo.CornerRadius = new CornerRadius(r + px);
        var oscuro = ContextoDeVista.GetTema(this) == Tema.Oscuro;
        var color = oscuro ? Colors.Black : Color.FromRgb(0x3C, 0x23, 0x0F);
        var capas = oscuro ? new[] { (24.0, 8.0, 0.5), (4.0, 1.0, 0.32) } : new[] { (20.0, 6.0, 0.22), (4.0, 1.0, 0.12) };
        for (var i = 0; i < _sombras.Count; i++)
        {
            _sombras[i].CornerRadius = new CornerRadius(r);
            _sombras[i].Effect = new DropShadowEffect { Color = color, BlurRadius = capas[i].Item1, ShadowDepth = capas[i].Item2, Direction = 270, Opacity = capas[i].Item3 };
        }
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (IsLoaded) PonerMarco();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ParDeCaja(this);

    private sealed class ParDeCaja(CajaFlotante caja) : FrameworkElementAutomationPeer(caja)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Window;

        protected override string GetClassNameCore() => caja._alerta ? "AlertDialog" : "Dialog";

        protected override bool IsDialogCore() => true;
    }

    // La capa: la caja bajo el ancla (colocar(…, 'debajo', hueco: espaciado-2) de la página), en un píxel físico entero.
    private sealed class CapaFlotante : WpfPanel
    {
        private readonly CajaFlotante _caja;
        private readonly FrameworkElement _ancla;

        public CapaFlotante(CajaFlotante caja, FrameworkElement ancla)
        {
            _caja = caja;
            _ancla = ancla;
            Children.Add(caja);
        }

        protected override Size MeasureOverride(Size disponible)
        {
            _caja.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return default;
        }

        protected override Size ArrangeOverride(Size final)
        {
            var ancla = _ancla.IsVisible
                ? _ancla.TransformToVisual(this).TransformBounds(new Rect(0, 0, _ancla.ActualWidth, _ancla.ActualHeight))
                : new Rect(final.Width / 2, final.Height / 3, 0, 0);
            var p = MenuAbierto.Colocar(_caja.DesiredSize, final, ancla, ModoDeMenu.Debajo,
                Recursos.BuscarMedida(this, "menu-margen"), Recursos.BuscarMedida(this, "espaciado-2"));
            var k = VisualTreeHelper.GetDpi(this).DpiScaleX;
            _caja.Arrange(new Rect(new Point(MenuAbierto.AlPixel(p.X, k), MenuAbierto.AlPixel(p.Y, k)), _caja.DesiredSize));
            return final;
        }
    }
}
