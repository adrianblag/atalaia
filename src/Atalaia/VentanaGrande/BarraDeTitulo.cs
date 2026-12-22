using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.VentanaGrande;

/// <summary>La barra de título propia: el icono, qué pasa en la aldea, «Volver al panel», Ajustes y los tres botones de Windows.</summary>
internal sealed class BarraDeTitulo : Grid
{
    /// <summary>En DIP.</summary>
    public const double Alto = 34;

    private const string Restaurar = "\uE923", Ampliar = "\uE922";

    private static readonly FontFamily Iconos = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    private readonly ImagenMuda _icono = new() { Width = 16, Height = 16, Stretch = Stretch.Fill };
    private readonly TextBlock _resumen = Piezas.Texto("", color: "texto-suave");
    private readonly TextBlock _glifoDeMaximizar;

    public BarraDeTitulo()
    {
        Height = Alto;
        this.ConPincel(BackgroundProperty, "panel-fondo");
        var nombre = Piezas.Texto("Atalaia", "ficha", "texto", recortar: false);
        Fila.SetEncoger(_resumen, true);
        var hueco = new FrameworkElement();
        Fila.SetEstirar(hueco, true);
        Volver = Boton(new Fila { Hueco = 6, Children = { new GlifoPixel("chevron"), Piezas.Texto(T.Barra_VolverAlPanel, recortar: false) } }, T.Barra_VolverAlPanel, T.Barra_VolverAlPanelAyuda);
        Ajustes = Boton(new GlifoPixel("engranaje"), T.Barra_Ajustes, T.Barra_Ajustes);
        (Minimizar, _) = DeWindows("\uE921", T.Barra_Minimizar);
        (Maximizar, _glifoDeMaximizar) = DeWindows(Ampliar, T.Barra_Maximizar);
        (Cerrar, _) = DeWindows("\uE8BB", T.Barra_Cerrar);
        Cerrar.FondoEncima = Congelado(0xC4, 0x2B, 0x1C);
        Cerrar.FondoPulsado = Congelado(0xB0, 0x2A, 0x1D);
        Cerrar.TintaEncima = Cerrar.TintaPulsada = Brushes.White;
        var botones = new StackPanel { Orientation = Orientation.Horizontal, Children = { Minimizar, Maximizar, Cerrar } };
        Children.Add(new Fila { Hueco = 8, Margin = new Thickness(12, 0, 0, 0), Children = { _icono, nombre, _resumen, hueco, Volver, Ajustes, botones } });
        RenderOptions.SetBitmapScalingMode(_icono, BitmapScalingMode.HighQuality);
        PonerIcono();
        Loaded += (_, _) => PonerIcono();
        AutomationProperties.SetName(this, T.Barra_Nombre);
    }

    public BotonPixel Volver { get; }

    public BotonPixel Ajustes { get; }

    public BotonPixel Minimizar { get; }

    public BotonPixel Maximizar { get; }

    public BotonPixel Cerrar { get; }

    public string Resumen => _resumen.Text;

    public void Poner(IEnumerable<Cuenta> cuentas) => _resumen.Text = Frases.Resumen(cuentas);

    public void PonerMaximizada(bool maximizada)
    {
        _glifoDeMaximizar.Text = maximizada ? Restaurar : Ampliar;
        Maximizar.ToolTip = maximizada ? T.Barra_Restaurar : T.Barra_Maximizar;
        AutomationProperties.SetName(Maximizar, maximizada ? T.Barra_Restaurar : T.Barra_Maximizar);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        PonerIcono();
    }

    private void PonerIcono() => _icono.Source = IconoDeLaApp((int)Math.Round(16 * VisualTreeHelper.GetDpi(this).DpiScaleX));

    /// <summary>El icono de la app en el tamaño justo, o el que más se le acerca por arriba.</summary>
    public static BitmapSource? IconoDeLaApp(int lado)
    {
        using var s = typeof(BarraDeTitulo).Assembly.GetManifestResourceStream("Atalaia.Recursos.Atalaia.ico");
        if (s is null) return null;
        var hojas = BitmapDecoder.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderBy(f => f.PixelWidth).ToList();
        return hojas.FirstOrDefault(f => f.PixelWidth >= lado) ?? hojas.LastOrDefault();
    }

    private static BotonPixel Boton(UIElement contenido, string nombre, string ayuda)
    {
        var b = Piezas.ConFoco(new BotonPixel { Content = contenido, Height = 26, Padding = new Thickness(8, 0, 8, 0), ToolTip = ayuda });
        b.Cursor = null;
        b.ConPincel(BotonPixel.FondoEncimaProperty, "boton-hover").ConPincel(BotonPixel.FondoPulsadoProperty, "boton-pulsado").ConPincel(BotonPixel.TintaProperty, "texto-suave").ConPincel(BotonPixel.TintaEncimaProperty, "texto");
        AutomationProperties.SetName(b, nombre);
        WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        return b;
    }

    // Como en las demás ventanas: fuera del tabulador, y la ayuda de Windows en el de maximizar (los diseños de acople)
    private static (BotonPixel, TextBlock) DeWindows(string glifo, string nombre)
    {
        var t = new TextBlock { Text = glifo, FontFamily = Iconos, FontSize = 10 };
        var b = new BotonPixel { Content = t, Width = 46, Height = Alto, ToolTip = nombre, IsTabStop = false, Focusable = false };
        b.ConPincel(BotonPixel.FondoEncimaProperty, "boton-hover").ConPincel(BotonPixel.FondoPulsadoProperty, "boton-pulsado").ConPincel(BotonPixel.TintaProperty, "texto");
        AutomationProperties.SetName(b, nombre);
        WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        return (b, t);
    }

    private static SolidColorBrush Congelado(byte r, byte g, byte b)
    {
        var p = new SolidColorBrush(Color.FromRgb(r, g, b));
        p.Freeze();
        return p;
    }
}
