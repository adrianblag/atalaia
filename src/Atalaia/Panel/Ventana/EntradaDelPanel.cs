using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.Panel.Ventana;

/// <summary>
/// La entrada del panel: un desplazamiento corto desde la barra y un
/// fundido, unos 200 ms con desaceleración. El fundido es de la ventana entera (<c>WS_EX_LAYERED</c> con
/// <c>SetLayeredWindowAttributes</c>, que lo hace DWM) y nunca un <c>Opacity</c> del contenido, que pasaría el texto a
/// escala de grises (ESQUEMA §13). El desplazamiento mueve la raíz en píxeles físicos enteros, para que el pixel art no
/// se remuestree. Al acabar se quita <c>WS_EX_LAYERED</c>: la ventana vuelve a ser normal.
/// Solo dura lo que dura la entrada: se engancha a <c>CompositionTarget.Rendering</c> y se suelta al terminar.
/// </summary>
internal sealed class EntradaDelPanel
{
    // La duración y el desplazamiento son del contrato (motion.panel-entrada, sizes.panel-entrada-desplazamiento); la
    // curva, desaceleración cúbica como los paneles de Windows, es del código (Aplicar).
    internal const string IdMovimiento = "panel-entrada";
    internal const string IdDesplazamiento = "panel-entrada-desplazamiento";

    private readonly FrameworkElement _raiz;
    private readonly TimeSpan _duracion;
    private readonly double _desplazamientoDip;
    private readonly DispatcherTimer _red;
    private HWND _hwnd;
    private TranslateTransform? _traslacion;
    private (int X, int Y) _sentido;
    private double _escala = 1;
    private int _desplazamientoPx;
    private long _inicio;

    public EntradaDelPanel(FrameworkElement raiz, Diorama.Tokens tokens)
    {
        _raiz = raiz;
        _duracion = tokens.Movimientos[IdMovimiento].Duracion;
        _desplazamientoDip = tokens.Medidas[IdDesplazamiento];
        // Red: si WPF no llegara a pintar (CompositionTarget.Rendering no salta), la ventana no se queda transparente.
        _red = new DispatcherTimer(DispatcherPriority.Normal, raiz.Dispatcher) { Interval = _duracion * 2 };
        _red.Tick += (_, _) => Detener();
    }

    public bool EnMarcha => _traslacion is not null;

    /// <summary>
    /// Mientras pone o quita <c>WS_EX_LAYERED</c>. WPF lo quita en <c>WM_STYLECHANGING</c> a toda ventana que no sea de
    /// <c>AllowsTransparency</c>; la ventana deja pasar solo este cambio, el nuestro (comprobado en el exe de prueba).
    /// </summary>
    public bool CambiandoEstilo { get; private set; }

    /// <summary>
    /// Empieza con la ventana aún tapada (cloak): la deja transparente y desplazada hacia la barra, y quien llama la
    /// destapa a continuación. Cada fotograma la acerca y la hace más opaca.
    /// </summary>
    public void Empezar(HWND hwnd, BordeDeBarra borde, double escala)
    {
        Detener();
        _hwnd = hwnd;
        _escala = escala;
        _desplazamientoPx = Math.Max(1, Diorama.EscalaPixel.Fisicos(_desplazamientoDip, escala));
        // Viene de la barra: con la barra abajo empieza más abajo y sube.
        _sentido = borde switch
        {
            BordeDeBarra.Abajo => (0, 1),
            BordeDeBarra.Arriba => (0, -1),
            BordeDeBarra.Izquierda => (-1, 0),
            _ => (1, 0),
        };
        _traslacion = new TranslateTransform();
        _raiz.RenderTransform = _traslacion;
        Capas(true);
        Aplicar(0);
        _inicio = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += AlPintar;
        _red.Start();
    }

    /// <summary>Corta la entrada y deja la ventana como al final: opaca, normal y en su sitio.</summary>
    public void Detener()
    {
        if (_traslacion is null) return;
        _red.Stop();
        CompositionTarget.Rendering -= AlPintar;
        _traslacion = null;
        // Sin transformación (no una a cero): así WPF deja de tratar el texto como animado y vuelve a ClearType.
        _raiz.RenderTransform = Transform.Identity;
        Capas(false);
    }

    private void AlPintar(object? sender, EventArgs e)
    {
        var t = Math.Min(1.0, Stopwatch.GetElapsedTime(_inicio) / _duracion);
        if (t >= 1)
        {
            Detener();
            return;
        }
        Aplicar(1 - Math.Pow(1 - t, 3));
    }

    // f: 0 al empezar, 1 al acabar (ya con la desaceleración cúbica).
    private void Aplicar(double f)
    {
        if (_traslacion is null) return;
        PInvoke.SetLayeredWindowAttributes(_hwnd, new COLORREF(0), (byte)Math.Round(255 * f), LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
        var px = Math.Round((1 - f) * _desplazamientoPx);
        _traslacion.X = _sentido.X * px / _escala;
        _traslacion.Y = _sentido.Y * px / _escala;
    }

    private void Capas(bool poner)
    {
        if (_hwnd.IsNull) return;
        var estilo = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        var nuevo = poner ? estilo | WINDOW_EX_STYLE.WS_EX_LAYERED : estilo & ~WINDOW_EX_STYLE.WS_EX_LAYERED;
        if (nuevo == estilo) return;
        CambiandoEstilo = true;
        try { PInvoke.SetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)nuevo); }
        finally { CambiandoEstilo = false; }
    }
}
