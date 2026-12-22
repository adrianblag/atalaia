using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Atalaia.Apariencia;
using Atalaia.Comun;
using Atalaia.Diorama;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

using Atalaia.Panel.Vistas;

namespace Atalaia.Panel.Ventana;

/// <summary>El panel se ha mostrado: <see cref="Instante"/> es la última apertura (para la regla de «terminado» del icono).</summary>
public sealed class PanelMostradoEventArgs(DateTimeOffset instante) : EventArgs
{
    public DateTimeOffset Instante { get; } = instante;
}

/// <summary>
/// La ventana del panel y el anfitrión de las vistas.
/// <list type="bullet">
/// <item>Ventana normal sin marco (<c>WindowChrome</c>, sin <c>AllowsTransparency</c>, que quitaría ClearType y DWM), fuera de
/// Alt+Tab (<c>WS_EX_TOOLWINDOW</c>), con las esquinas, el borde y la sombra de DWM.</item>
/// <item>Se coloca en píxeles físicos junto al icono (<see cref="Colocacion"/>), en el monitor del icono y a su escala.</item>
/// <item>Se oculta al perder el foco; durante 300 ms ignora el clic en el icono, para que cerrar con él no lo reabra.</item>
/// <item>Entra sin parpadeo: tapada (cloak) hasta tener el primer fotograma, y con desplazamiento y fundido de ventana si
/// hay movimiento (<see cref="EntradaDelPanel"/>).</item>
/// <item>Anfitrión: <see cref="Contenido"/>, capas (<see cref="PonerCapa"/>), vista abierta (<see cref="AbrirVista"/>), Esc,
/// <see cref="AltoMaximo"/> y los avisos <see cref="Mostrado"/> y <see cref="Ocultado"/>.</item>
/// </list>
/// El foco y el teclado dentro de una vista son de la interfaz; los de la ventana (Esc, el foco al abrir si nadie lo
/// pone), de aquí.
/// </summary>
public sealed class VentanaDelPanel : Window, IAnfitrionDelPanel
{
    /// <summary>Lo que se ignora el clic en el icono tras ocultarse por perder el foco.</summary>
    public static readonly TimeSpan IgnorarClicTrasPerderFoco = TimeSpan.FromMilliseconds(300);

    private const uint SpiSetWorkArea = 0x002F;

    private readonly Tokens _tokens;
    private readonly TemaDeLaApp _tema;
    private readonly Func<RectFisico?> _rectanguloDelIcono;
    private readonly Func<bool> _hayMovimiento;
    private readonly TimeProvider _reloj;
    private readonly Grid _raiz;
    private readonly ContentPresenter _contenido;
    private readonly Grid _capas;
    private readonly PilaDeCapas _pila;
    private readonly EntradaDelPanel _entrada;
    private HWND _hwnd;
    private Sitio? _sitio;
    private bool _colocando;
    private long? _ocultoPorFocoEn;

    /// <param name="tokens">Los del contrato: medidas y colores del panel.</param>
    /// <param name="tema">Los colores de la app (el borde de DWM sigue a <c>panel-borde</c>).</param>
    /// <param name="rectanguloDelIcono">El rectángulo del icono en píxeles físicos (bandeja, <c>Shell_NotifyIconGetRect</c>), o null.</param>
    /// <param name="hayMovimiento">
    /// Si hay animaciones: el <c>ConMovimiento</c> del reloj único, que ya junta el ajuste «Animaciones» con lo que diga
    /// Windows. Sin ellas, aparece sin más.
    /// </param>
    /// <param name="reloj">Para las pruebas.</param>
    public VentanaDelPanel(Tokens tokens, TemaDeLaApp tema, Func<RectFisico?>? rectanguloDelIcono, Func<bool> hayMovimiento, TimeProvider? reloj = null)
    {
        _tokens = tokens;
        _tema = tema;
        _rectanguloDelIcono = rectanguloDelIcono ?? (() => null);
        _hayMovimiento = hayMovimiento ?? throw new ArgumentNullException(nameof(hayMovimiento));
        _reloj = reloj ?? TimeProvider.System;

        Title = "Atalaia";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        // Fuera de la barra lo deja WS_EX_TOOLWINDOW (OnSourceInitialized). Con ShowInTaskbar = false, WPF le pondría
        // una ventana dueña oculta («Hidden Window»): taskkill sin /F le manda WM_CLOSE a ella, y al destruirse se lleva
        // el panel sin que este se entere. Así el panel no tiene dueño y el WM_CLOSE le llega (CierrePedido).
        ShowInTaskbar = true;
        Topmost = true;
        ShowActivated = true;
        SizeToContent = SizeToContent.Height;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        // Sin marco ni botones; el marco de DWM extendido a toda la ventana le da la sombra.
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = new Thickness(-1),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
        });
        SetResourceReference(BackgroundProperty, NombresDeRecurso.Pincel("panel-fondo"));
        SetResourceReference(WidthProperty, NombresDeRecurso.Medida("panel-ancho"));
        AutomationProperties.SetName(this, "Atalaia");
        AutomationProperties.SetIsDialog(this, true);

        Medidas = MedidasDeVentana.Enganchar(this, tokens);
        Medidas.Cambio += (_, _) => Registro.Info("Panel", $"Escala {Medidas.Actuales.Escala:0.##} (P = {Medidas.Actuales.P})");

        _contenido = new ContentPresenter();
        // Las capas tapan el panel entero; sin fondo, no cogen el ratón: solo lo que se pone en ellas.
        _capas = new Grid();
        _raiz = new Grid { Children = { _contenido, _capas } };
        _raiz.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, NombresDeRecurso.Pincel("panel-fondo"));
        // El texto va sobre un fondo opaco: ClearType también mientras la ventana está en capas (la entrada).
        RenderOptions.SetClearTypeHint(_raiz, ClearTypeHint.Enabled);
        Content = _raiz;
        _pila = new PilaDeCapas(_capas, _raiz);
        _entrada = new EntradaDelPanel(_raiz, tokens);

        Deactivated += (_, _) => Ocultar(porFoco: true);
        _tema.ColoresCambiados += (_, _) => AplicarDwm();
    }

    /// <summary>Lo que se ve dentro (la vista de las tarjetas, de la interfaz).</summary>
    public UIElement? Contenido
    {
        get => _contenido.Content as UIElement;
        set => _contenido.Content = value;
    }

    /// <summary>Las medidas de esta ventana (<c>Medida.*</c>, <c>Pixel.*</c>), a su escala.</summary>
    public MedidasDeVentana Medidas { get; }

    /// <summary>El alto máximo en DIP, min(<c>panel-alto-max</c>, área de trabajo − 2 × <c>panel-margen</c>), del monitor donde se abrió.</summary>
    public double AltoMaximo { get; private set; } = double.PositiveInfinity;

    /// <summary>Ha cambiado <see cref="AltoMaximo"/> (al abrirse en otro monitor o al cambiar el área de trabajo).</summary>
    public event EventHandler? AltoMaximoCambiado;

    /// <summary>El panel se ha mostrado, ya activo: la interfaz puede poner aquí el foco inicial.</summary>
    public event EventHandler<PanelMostradoEventArgs>? Mostrado;

    /// <summary>El panel se ha ocultado (ya sin capas ni vista abierta).</summary>
    public event EventHandler? Ocultado;

    /// <summary>
    /// Alguien de fuera ha mandado <c>WM_CLOSE</c> al panel: <c>taskkill</c> sin <c>/F</c> o un instalador, que se lo
    /// mandan a la primera ventana de la app que ya se ha enseñado. Es una petición de salir de la app: el panel no se
    /// destruye (la app se quedaría viva y sin panel). Llega después, ya fuera del mensaje.
    /// </summary>
    public event EventHandler? CierrePedido;

    /// <summary>Destruye la ventana de verdad (al salir de la app). <see cref="Window.Close"/> pasaría por <see cref="CierrePedido"/>.</summary>
    public void CerrarDelTodo()
    {
        _cerrando = true;
        Close();
    }

    /// <summary>La última vez que se mostró, o null si aún no.</summary>
    public DateTimeOffset? UltimaApertura { get; private set; }

    /// <summary>Cuántas capas hay encima (menús, cajas).</summary>
    public int Capas => _pila.Capas;

    /// <summary>Hay una vista abierta en lugar de las tarjetas.</summary>
    public bool HayVistaAbierta => _pila.HayVista;

    /// <summary>Crea la ventana sin enseñarla, para que mostrarla luego sea inmediato.</summary>
    public void Preparar() => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>
    /// Pone <paramref name="nodo"/> encima del panel, dentro de él (un menú, una confirmación). Devuelve cómo quitarlo.
    /// Esc quita la última capa y el foco vuelve a donde estaba (con <paramref name="foco"/> = false no se toca).
    /// </summary>
    public Action PonerCapa(UIElement nodo, bool foco = true) => _pila.Poner(nodo, foco);

    public void CerrarCapas() => _pila.CerrarCapas();

    /// <summary>
    /// Apunta que la interfaz ha cambiado las tarjetas por otra vista (Ajustes). Esc, sin capas, llama a
    /// <paramref name="volver"/> (que la quita) y devuelve el foco a donde estaba al abrirla.
    /// </summary>
    public void AbrirVista(Action volver) => _pila.AbrirVista(volver);

    /// <summary>Vuelve de la vista abierta (el «‹» de la interfaz). False si no había ninguna.</summary>
    public bool Volver() => _pila.Volver();

    /// <summary>Abre o cierra (el atajo y el teclado).</summary>
    public void Alternar()
    {
        if (IsVisible) Ocultar();
        else Mostrar();
    }

    /// <summary>
    /// El clic en el icono. Con el panel abierto, el clic le quita el foco antes de llegar (y se oculta): si llega en
    /// menos de 300 ms, no lo vuelve a abrir. Así el icono abre y cierra.
    /// </summary>
    public void AlternarDesdeElIcono()
    {
        if (IsVisible) Ocultar();
        else if (_ocultoPorFocoEn is { } t && _reloj.GetElapsedTime(t) < IgnorarClicTrasPerderFoco) return;
        else Mostrar();
    }

    /// <summary>Lo enseña junto al icono, activo. Si ya está a la vista, solo lo activa.</summary>
    public void Mostrar()
    {
        if (IsVisible)
        {
            Activar();
            return;
        }
        Preparar();
        _hwnd = (HWND)new WindowInteropHelper(this).Handle;
        // Tapada hasta el final: ni el salto de monitor ni el primer fotograma se ven.
        Tapar(true);
        _colocando = true;
        try
        {
            Show();
            Colocar();
        }
        finally
        {
            _colocando = false;
        }
        Activar();
        UltimaApertura = _reloj.GetUtcNow();
        Mostrado?.Invoke(this, new PanelMostradoEventArgs(UltimaApertura.Value));
        if (!IsKeyboardFocusWithin) _raiz.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        // Se destapa cuando WPF ya ha pintado (Loaded va detrás de Render) y DWM lo tiene (DwmFlush).
        var borde = _sitio?.Borde ?? BordeDeBarra.Abajo;
        Dispatcher.InvokeAsync(() =>
        {
            if (!IsVisible) return;
            PInvoke.DwmFlush();
            if (_hayMovimiento()) _entrada.Empezar(_hwnd, borde, Medidas.Actuales.Escala);
            Tapar(false);
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Lo oculta, sin animación (el usuario ya está en otra cosa), y quita capas y vista.</summary>
    public void Ocultar() => Ocultar(porFoco: false);

    /// <summary>Esc: quita la última capa; si no hay, vuelve de la vista; si tampoco, cierra el panel (ESQUEMA §16).</summary>
    internal void Escape()
    {
        if (!_pila.Escape()) Ocultar();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = (HWND)new WindowInteropHelper(this).Handle;
        // Fuera de Alt+Tab y de la barra de tareas.
        var estilo = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        estilo = (estilo | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW) & ~WINDOW_EX_STYLE.WS_EX_APPWINDOW;
        PInvoke.SetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)estilo);
        // Sin las transiciones de DWM al mostrar y ocultar: la entrada es la nuestra y la salida, seca.
        Dwm(DWMWINDOWATTRIBUTE.DWMWA_TRANSITIONS_FORCEDISABLED, (BOOL)true);
        Dwm(DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND);
        // Fondo opaco propio: nada de Mica ni acrílico detrás de las escenas.
        Dwm(DWMWINDOWATTRIBUTE.DWMWA_SYSTEMBACKDROP_TYPE, DWM_SYSTEMBACKDROP_TYPE.DWMSBT_NONE);
        AplicarDwm();
        HwndSource.FromHwnd(_hwnd)?.AddHook(Gancho);
    }

    // WM_CLOSE de fuera (taskkill, un instalador): se pide salir de la app, una vez, y el panel no se destruye aquí.
    // Al salir, WPF cierra sus ventanas sin dejar cancelar; Desmontar lo cierra con CerrarDelTodo.
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_cerrando) return;
        _cerrando = true;
        e.Cancel = true;
        Dispatcher.InvokeAsync(() => CierrePedido?.Invoke(this, EventArgs.Empty));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // En la burbuja: si una vista o una capa usa Esc para lo suyo, lo marca y aquí no se hace nada.
        if (e.Handled || e.Key != Key.Escape) return;
        Escape();
        e.Handled = true;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        // Fuera de Mostrar (la escala del monitor cambia con el panel abierto), se recoloca con las medidas nuevas.
        if (!_colocando && IsVisible) Dispatcher.InvokeAsync(Recolocar, DispatcherPriority.Loaded);
    }

    private void Ocultar(bool porFoco)
    {
        if (!IsVisible) return;
        if (porFoco) _ocultoPorFocoEn = _reloj.GetTimestamp();
        _entrada.Detener();
        _pila.Vaciar();
        Hide();
        Ocultado?.Invoke(this, EventArgs.Empty);
    }

    private void Activar()
    {
        Activate();
        if (!IsActive && !PInvoke.SetForegroundWindow(_hwnd))
            Registro.Aviso("Panel", "Windows no ha dado el primer plano al panel: no se cerrará solo al perder el foco");
    }

    // Monitor, borde, área y alto máximo; y la ventana en su sitio con el tamaño que tiene a esa escala.
    private void Colocar()
    {
        var icono = _rectanguloDelIcono();
        var monitor = Monitores.Para(icono);
        var barra = Monitores.Barra();
        var borde = Colocacion.Borde(monitor, barra, icono);
        var area = Colocacion.Area(monitor, barra, borde);
        var margen = EscalaPixel.Fisicos(_tokens.Medidas["panel-margen"], monitor.Escala);
        _sitio = new Sitio(area, borde, icono, margen);
        PonerAltoMaximo(Colocacion.AltoMaximo(area, monitor.Escala, _tokens.Medidas["panel-alto-max"], _tokens.Medidas["panel-margen"]));
        // Primero al monitor (si su escala es otra, llega WM_DPICHANGED y se rehacen las medidas), luego medir a esa
        // escala y colocar con el tamaño de verdad.
        MoverA(_sitio.Value);
        UpdateLayout();
        MoverA(_sitio.Value);
    }

    private void Recolocar()
    {
        if (!IsVisible) return;
        _colocando = true;
        try { Colocar(); }
        finally { _colocando = false; }
    }

    private void MoverA(Sitio sitio)
    {
        if (Monitores.DeVentana(_hwnd) is not { } actual) return;
        var r = Colocacion.Rect(sitio.Area, sitio.Borde, sitio.Icono, actual.Ancho, actual.Alto, sitio.Margen);
        PInvoke.SetWindowPos(_hwnd, HWND.Null, r.Izquierda, r.Arriba, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
    }

    private void PonerAltoMaximo(double alto)
    {
        MaxHeight = alto;
        if (alto == AltoMaximo) return;
        AltoMaximo = alto;
        AltoMaximoCambiado?.Invoke(this, EventArgs.Empty);
    }

    private const uint WM_SYSCOMMAND = 0x0112;
    private const int SC_CLOSE = 0xF060;
    private bool _cerrando;

    private unsafe nint Gancho(nint hwnd, int mensaje, nint wParam, nint lParam, ref bool manejado)
    {
        switch ((uint)mensaje)
        {
            // Si el contenido cambia de alto con el panel abierto, el borde de la barra se queda donde estaba: se
            // corrige la posición en el mismo movimiento, sin un fotograma en el sitio equivocado.
            case PInvoke.WM_WINDOWPOSCHANGING when !_colocando && _sitio is { } sitio && IsVisible:
                var pos = (WINDOWPOS*)lParam;
                if ((pos->flags & SET_WINDOW_POS_FLAGS.SWP_NOSIZE) == 0)
                {
                    var r = Colocacion.Rect(sitio.Area, sitio.Borde, sitio.Icono, pos->cx, pos->cy, sitio.Margen);
                    pos->x = r.Izquierda;
                    pos->y = r.Arriba;
                    pos->flags &= ~SET_WINDOW_POS_FLAGS.SWP_NOMOVE;
                }
                break;
            // La entrada pone y quita WS_EX_LAYERED para el fundido de ventana: que WPF no lo deshaga.
            case PInvoke.WM_STYLECHANGING when (int)wParam == (int)WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE && _entrada.CambiandoEstilo:
                manejado = true;
                break;
            // Cambian los monitores o el área de trabajo (la barra se mueve o cambia de tamaño).
            case PInvoke.WM_DISPLAYCHANGE:
            case PInvoke.WM_SETTINGCHANGE when (uint)wParam == SpiSetWorkArea:
                if (IsVisible) Dispatcher.InvokeAsync(Recolocar, DispatcherPriority.Loaded);
                break;
            // Alt+F4 con el panel delante: se oculta, como Esc. Salir de la app es cosa del menú.
            case WM_SYSCOMMAND when ((int)wParam & 0xFFF0) == SC_CLOSE:
                Ocultar();
                manejado = true;
                break;
        }
        return 0;
    }

    private void Tapar(bool tapar) => Dwm(DWMWINDOWATTRIBUTE.DWMWA_CLOAK, (BOOL)tapar);

    // El borde de DWM, del color del borde del panel, y el modo oscuro de la ventana, del tema.
    private void AplicarDwm()
    {
        if (_hwnd.IsNull) return;
        var c = _tema.Color("panel-borde");
        Dwm(DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, (uint)(c.R | c.G << 8 | c.B << 16));
        Dwm(DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, (BOOL)(_tema.Apariencia.Tema == Tema.Oscuro));
    }

    private void Dwm<T>(DWMWINDOWATTRIBUTE atributo, T valor) where T : unmanaged
    {
        if (_hwnd.IsNull) return;
        var r = PInvoke.DwmSetWindowAttribute(_hwnd, atributo, MemoryMarshal.AsBytes(new ReadOnlySpan<T>(ref valor)));
        // Atributos que no existen en esta versión de Windows: se sigue sin ellos.
        if (r.Failed) Registro.Aviso("Panel", $"DWM no acepta {atributo}: 0x{r.Value:X8}");
    }

    private readonly record struct Sitio(RectFisico Area, BordeDeBarra Borde, RectFisico? Icono, int Margen);
}
