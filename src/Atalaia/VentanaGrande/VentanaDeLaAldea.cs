using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Apariencia;
using Atalaia.Comun;
using Atalaia.Diorama;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Ventana;
using Atalaia.Panel.Vistas.Primitivas;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.VentanaGrande;

/// <summary>
/// La ventana grande: una ventana normal de Windows (en la barra de tareas, se mueve, se redimensiona, se maximiza) con
/// barra de título propia y la aldea debajo. Se crea al abrirla y se destruye al cerrarla.
/// </summary>
internal sealed class VentanaDeLaAldea : Window
{
    private const int HTMAXBUTTON = 9;

    /// <summary>Lo menos que mide, en DIP, si cabe en la pantalla: por debajo, los carteles no se leen.</summary>
    private const double AnchoMinimo = 1120, AltoMinimo = 680;

    /// <summary>Lo que mide la primera vez, en DIP.</summary>
    private const double AnchoInicial = 1440, AltoInicial = 900;

    private readonly TemaDeLaApp _tema;
    private readonly SitioDeVentana? _sitio;
    private readonly DockPanel _raiz = new() { LastChildFill = true };
    private readonly DispatcherTimer _mirarSiSeVe;
    private HWND _hwnd;
    private bool _tapada, _parada;

    /// <param name="sitio">Dónde estaba la última vez.</param>
    public VentanaDeLaAldea(FuentesDeLaAldea fuentes, TemaDeLaApp tema, Tokens tokens, SitioDeVentana? sitio)
    {
        _tema = tema;
        _sitio = sitio;
        Title = "Atalaia";
        Icon = BarraDeTitulo.IconoDeLaApp(32);
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        (Width, Height) = (AnchoInicial, AltoInicial);
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = BarraDeTitulo.Alto, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false,
        });
        this.ConPincel(BackgroundProperty, "panel-fondo");
        AutomationProperties.SetName(this, "Atalaia");
        MedidasDeVentana.Enganchar(this, tokens);

        Barra = new BarraDeTitulo();
        ContextoDeVista.SetArte(Barra, fuentes.Motor);
        ContextoDeVista.SetContrato(Barra, fuentes.Motor.Contrato);
        Aldea = new VistaDeAldea(fuentes);
        DockPanel.SetDock(Barra, Dock.Top);
        _raiz.Children.Add(Barra);
        _raiz.Children.Add(Aldea);
        _raiz.ConPincel(System.Windows.Controls.Panel.BackgroundProperty, "panel-fondo");
        RenderOptions.SetClearTypeHint(_raiz, ClearTypeHint.Enabled);
        Content = _raiz;

        Aldea.Refrescada += (_, _) => Barra.Poner(fuentes.Estado.Instantanea.Cuentas);
        Aldea.AjustesPedidos += () => AjustesPedidos?.Invoke();
        Aldea.PermisoPedido += id => PermisoPedido?.Invoke(id);
        Barra.Volver.Click += (_, _) => PanelPedido?.Invoke(this, EventArgs.Empty);
        Barra.Ajustes.Click += (_, _) => AjustesPedidos?.Invoke();
        Barra.Minimizar.Click += (_, _) => WindowState = WindowState.Minimized;
        Barra.Maximizar.Click += (_, _) => CambiarTamano();
        Barra.Cerrar.Click += (_, _) => Close();
        Barra.Poner(fuentes.Estado.Instantanea.Cuentas);

        _mirarSiSeVe = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _mirarSiSeVe.Tick += (_, _) => MirarSiSeVe();
        StateChanged += (_, _) => AlCambiarDeEstado();
        IsVisibleChanged += (_, _) => MirarSiSeVe();
        Activated += (_, _) => MirarSiSeVe();
        Deactivated += (_, _) => MirarSiSeVe();
        _tema.ColoresCambiados += AlCambiarLosColores;
    }

    public BarraDeTitulo Barra { get; }

    public VistaDeAldea Aldea { get; }

    /// <summary>«Volver al panel».</summary>
    public event EventHandler? PanelPedido;

    /// <summary>Se piden los Ajustes.</summary>
    public event Action? AjustesPedidos;

    /// <summary>«Dar permiso» de una cuenta, por su id: la caja es del panel.</summary>
    public event Action<string>? PermisoPedido;

    /// <summary>La ventana ha pasado a verse o a dejar de verse.</summary>
    public event EventHandler? ALaVistaCambiado;

    /// <summary>Dónde está ahora: lo que se guarda al cerrarla.</summary>
    public event Action<SitioDeVentana>? SitioCambiado;

    public bool ALaVista => Aldea.ALaVista;

    public void Refrescar() => Aldea.Refrescar();

    /// <summary>Avisa de que algo no se ha podido abrir.</summary>
    public void Avisar(FalloDeApertura fallo) => Aldea.Avisar(fallo);

    /// <summary>La sesión está bloqueada o la pantalla, apagada: no se mueve nada.</summary>
    public bool Parada
    {
        get => _parada;
        set
        {
            _parada = value;
            MirarSiSeVe();
        }
    }

    /// <summary>La enseña y la pone delante, esté como esté.</summary>
    public void Traer()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(this);
        Activate();
        if (!IsActive && !PInvoke.SetForegroundWindow(_hwnd)) Registro.Aviso("Ventana", "Windows no ha dado el primer plano a la ventana grande");
    }

    private void CambiarTamano()
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    /* ── si se ve ── */

    private void MirarSiSeVe()
    {
        var abierta = IsVisible && WindowState != WindowState.Minimized && !_parada;
        // Delante no puede estar tapada; detrás, se mira cada segundo
        _tapada = abierta && !IsActive && EstaTapada();
        if (abierta && !IsActive) _mirarSiSeVe.Start();
        else _mirarSiSeVe.Stop();
        var ve = abierta && !_tapada;
        if (Aldea.ALaVista == ve) return;
        Aldea.ALaVista = ve;
        ALaVistaCambiado?.Invoke(this, EventArgs.Empty);
    }

    // Si una sola ventana la cubre entera, o si está en otro escritorio
    private bool EstaTapada()
    {
        if (_hwnd.IsNull) return false;
        if (Oculta(_hwnd)) return true;
        if (Marco(_hwnd) is not { } mia) return false;
        var h = PInvoke.GetWindow(_hwnd, GET_WINDOW_CMD.GW_HWNDPREV);
        for (var i = 0; !h.IsNull && i < 500; i++, h = PInvoke.GetWindow(h, GET_WINDOW_CMD.GW_HWNDPREV))
        {
            if (!PInvoke.IsWindowVisible(h) || PInvoke.IsIconic(h)) continue;
            // Las que dejan ver a través (o el ratón) no cuentan
            var estilo = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(h, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            if ((estilo & (WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT)) != 0) continue;
            if (Marco(h) is { } o && o.left <= mia.left && o.top <= mia.top && o.right >= mia.right && o.bottom >= mia.bottom && !Oculta(h)) return true;
        }
        return false;
    }

    private static bool Oculta(HWND h)
    {
        uint oculta = 0;
        return PInvoke.DwmGetWindowAttribute(h, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, MemoryMarshal.AsBytes(new Span<uint>(ref oculta))).Succeeded && oculta != 0;
    }

    private static RECT? Marco(HWND h)
    {
        RECT r = default;
        return PInvoke.DwmGetWindowAttribute(h, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, MemoryMarshal.AsBytes(new Span<RECT>(ref r))).Succeeded ? r : null;
    }

    /* ── el sitio ── */

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = (HWND)new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_hwnd)?.AddHook(Gancho);
        AplicarDwm();
        PonerEnSuSitio();
    }

    // En la pantalla de la última vez (o en la más cercana, si ya no está); la primera, en la del ratón
    private unsafe void PonerEnSuSitio()
    {
        RectFisico? antes = _sitio is { } s ? RectFisico.DesdeTamano(s.X, s.Y, s.Ancho, s.Alto) : null;
        PInvoke.GetCursorPos(out var raton);
        var monitor = Monitores.Leer(antes is { } a
            ? PInvoke.MonitorFromRect(new RECT(a.Izquierda, a.Arriba, a.Derecha, a.Abajo), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST)
            : PInvoke.MonitorFromPoint(raton, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY));
        if (monitor.Trabajo.EstaVacio) return;
        var r = Lugar(monitor.Trabajo, monitor.Escala, antes);
        var w = new WINDOWPLACEMENT
        {
            length = (uint)sizeof(WINDOWPLACEMENT), showCmd = SHOW_WINDOW_CMD.SW_HIDE,
            rcNormalPosition = new RECT(r.Izquierda, r.Arriba, r.Derecha, r.Abajo),
        };
        // Al pasar a una pantalla con otra escala, WPF le cambia el tamaño por su cuenta: la segunda vez ya está en ella
        PInvoke.SetWindowPlacement(_hwnd, w);
        PInvoke.SetWindowPlacement(_hwnd, w);
        PonerMinimos();
        if (_sitio is { Maximizada: true }) WindowState = WindowState.Maximized;
    }

    /// <summary>
    /// Dónde va, en píxeles, en una pantalla con esa área de trabajo y esa escala. Donde estaba, si cabe; si no (otra
    /// pantalla, otra escala), del tamaño más parecido que quepa y dentro del área. La primera vez, en medio.
    /// </summary>
    internal static RectFisico Lugar(RectFisico area, double escala, RectFisico? antes)
    {
        int minimoAncho = Math.Min((int)(AnchoMinimo * escala), area.Ancho), minimoAlto = Math.Min((int)(AltoMinimo * escala), area.Alto);
        if (antes is not { } a)
        {
            var ancho = Math.Max(minimoAncho, (int)Math.Min(AnchoInicial * escala, area.Ancho * 0.94));
            var alto = Math.Max(minimoAlto, (int)Math.Min(AltoInicial * escala, area.Alto * 0.94));
            return RectFisico.DesdeTamano(area.Izquierda + (area.Ancho - ancho) / 2, area.Arriba + (area.Alto - alto) / 2, ancho, alto);
        }
        int suAncho = Math.Clamp(a.Ancho, minimoAncho, area.Ancho), suAlto = Math.Clamp(a.Alto, minimoAlto, area.Alto);
        if (suAncho == a.Ancho && suAlto == a.Alto && a.Interseca(area)) return a;
        return RectFisico.DesdeTamano(Math.Clamp(a.Izquierda, area.Izquierda, area.Derecha - suAncho), Math.Clamp(a.Arriba, area.Arriba, area.Abajo - suAlto), suAncho, suAlto);
    }

    // El mínimo de siempre o, en una pantalla más pequeña, la pantalla entera
    private void PonerMinimos()
    {
        if (Area(PInvoke.MonitorFromWindow(_hwnd, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST)) is not { } area) return;
        var escala = VisualTreeHelper.GetDpi(this).DpiScaleX;
        (MinWidth, MinHeight) = (Math.Min(AnchoMinimo, area.Width / escala), Math.Min(AltoMinimo, area.Height / escala));
    }

    private static unsafe RECT? Area(HMONITOR monitor)
    {
        var m = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        return PInvoke.GetMonitorInfo(monitor, ref m) ? m.rcWork : null;
    }

    private unsafe SitioDeVentana? Sitio()
    {
        var w = new WINDOWPLACEMENT { length = (uint)sizeof(WINDOWPLACEMENT) };
        if (_hwnd.IsNull || !PInvoke.GetWindowPlacement(_hwnd, ref w)) return null;
        var r = w.rcNormalPosition;
        var maximizada = WindowState == WindowState.Maximized || WindowState == WindowState.Minimized && (w.flags & WINDOWPLACEMENT_FLAGS.WPF_RESTORETOMAXIMIZED) != 0;
        return new SitioDeVentana(r.left, r.top, r.Width, r.Height, maximizada);
    }

    private void AlCambiarDeEstado()
    {
        Barra.PonerMaximizada(WindowState == WindowState.Maximized);
        MirarSiSeVe();
        // Maximizada, Windows la deja asomar unos píxeles por cada lado: el contenido se mete en la pantalla
        Dispatcher.InvokeAsync(PonerMargen, DispatcherPriority.Loaded);
    }

    private void PonerMargen()
    {
        var margen = default(Thickness);
        if (WindowState == WindowState.Maximized && PInvoke.GetWindowRect(_hwnd, out var r) && Area(PInvoke.MonitorFromWindow(_hwnd, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST)) is { } a)
        {
            var escala = VisualTreeHelper.GetDpi(this).DpiScaleX;
            margen = new Thickness(Math.Max(0, a.left - r.left) / escala, Math.Max(0, a.top - r.top) / escala, Math.Max(0, r.right - a.right) / escala, Math.Max(0, r.bottom - a.bottom) / escala);
        }
        _raiz.Margin = margen;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        PonerMinimos();
        Dispatcher.InvokeAsync(PonerMargen, DispatcherPriority.Loaded);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && Sitio() is { } sitio) SitioCambiado?.Invoke(sitio);
    }

    protected override void OnClosed(EventArgs e)
    {
        _mirarSiSeVe.Stop();
        _tema.ColoresCambiados -= AlCambiarLosColores;
        var seVeia = Aldea.ALaVista;
        Aldea.Dispose();
        if (seVeia) ALaVistaCambiado?.Invoke(this, EventArgs.Empty);
        base.OnClosed(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape && Aldea.CerrarFicha()) e.Handled = true;
    }

    /* ── Windows ── */

    private nint Gancho(nint hwnd, int mensaje, nint wParam, nint lParam, ref bool manejado)
    {
        switch ((uint)mensaje)
        {
            // El botón de maximizar dice lo que es: así Windows 11 enseña sus diseños al pasar por él. A cambio, el ratón
            // sobre él llega como mensajes del marco y hay que pintarlo y pulsarlo a mano
            case PInvoke.WM_NCHITTEST when SobreMaximizar(lParam):
                manejado = true;
                Barra.Maximizar.EncimaForzado = true;
                return HTMAXBUTTON;
            case PInvoke.WM_NCHITTEST:
            case PInvoke.WM_NCMOUSELEAVE:
                if (Barra.Maximizar.EncimaForzado is not null) Barra.Maximizar.EncimaForzado = null;
                break;
            case PInvoke.WM_NCLBUTTONDOWN when wParam == HTMAXBUTTON:
                manejado = true;
                break;
            case PInvoke.WM_NCLBUTTONUP when wParam == HTMAXBUTTON:
                manejado = true;
                CambiarTamano();
                break;
        }
        return 0;
    }

    private bool SobreMaximizar(nint lParam)
    {
        var b = Barra.Maximizar;
        if (!b.IsVisible || PresentationSource.FromVisual(b) is null) return false;
        var punto = b.PointFromScreen(new Point((short)(lParam & 0xFFFF), (short)(lParam >> 16 & 0xFFFF)));
        return punto.X >= 0 && punto.Y >= 0 && punto.X < b.ActualWidth && punto.Y < b.ActualHeight;
    }

    private void AlCambiarLosColores(object? sender, EventArgs e) => AplicarDwm();

    private void AplicarDwm()
    {
        if (_hwnd.IsNull) return;
        var oscuro = (BOOL)(_tema.Apariencia.Tema == Tema.Oscuro);
        ContextoDeVista.SetTema(Barra, _tema.Apariencia.Tema);
        PInvoke.DwmSetWindowAttribute(_hwnd, DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, MemoryMarshal.AsBytes(new ReadOnlySpan<BOOL>(ref oscuro)));
    }
}
