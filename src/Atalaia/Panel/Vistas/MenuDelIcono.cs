using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Atalaia.Apariencia;
using Atalaia.Diorama;
using Atalaia.Panel.Ventana;
using Atalaia.Panel.Vistas.Primitivas;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// El menú del icono de la bandeja (40-pantallas.js, <c>menuBandeja</c>; ESQUEMA §13 y §16): una ventana propia encima
/// de la barra, junto al puntero y a <c>panel-margen</c> de ella, con el estilo del panel y las esquinas, el borde y la
/// sombra de DWM; su submenú es otra ventana. Se cierra al elegir, con Esc o Tab, o al perder el foco (un clic fuera).
/// </summary>
public sealed class MenuDelIcono
{
    private readonly Contrato _contrato;
    private readonly TemaDeLaApp _tema;
    private readonly FrameworkElement _contexto;
    private MenuAbierto? _abierto;

    /// <param name="contexto">De donde salen el arte, el tema y el movimiento (<see cref="ContextoDeVista"/>): la vista del panel.</param>
    public MenuDelIcono(Contrato contrato, TemaDeLaApp tema, FrameworkElement contexto)
    {
        _contrato = contrato;
        _tema = tema;
        _contexto = contexto;
    }

    public bool Abierto => _abierto?.Abierto == true;

    /// <summary>
    /// Abre el menú en el punto de <c>WM_CONTEXTMENU</c> (píxeles físicos de pantalla). Con el teclado, con la primera
    /// entrada elegida y las letras de acceso subrayadas.
    /// </summary>
    public MenuAbierto Abrir(int x, int y, bool teclado, IReadOnlyList<EntradaDeMenu> entradas)
    {
        _abierto?.Cerrar();
        var lugar = new LugarEnVentanas(this, x, y);
        _abierto = MenuAbierto.EnLugar(lugar, entradas, "Atalaia", conMarco: false, teclado);
        lugar.Arbol = _abierto;
        return _abierto;
    }

    public void Cerrar() => _abierto?.Cerrar();

    /// <summary>
    /// Dónde va el menú del icono, en píxeles físicos: pegado a la barra a <paramref name="margen"/> de ella y empezando
    /// en el puntero (o acabando en él, si no cabe), como <c>colocar(…, 'punto')</c>. Con la barra en un lado, igual pero
    /// en vertical. Siempre dentro del área, a <paramref name="margen"/> de sus bordes.
    /// </summary>
    internal static (int X, int Y) SitioJuntoAlPuntero(RectFisico area, BordeDeBarra borde, int px, int py, int ancho, int alto, int margen)
    {
        int x, y;
        if (borde is BordeDeBarra.Abajo or BordeDeBarra.Arriba)
        {
            x = px + ancho > area.Derecha - margen ? px - ancho : px;
            y = borde == BordeDeBarra.Abajo ? area.Abajo - margen - alto : area.Arriba + margen;
        }
        else
        {
            y = py + alto > area.Abajo - margen ? py - alto : py;
            x = borde == BordeDeBarra.Izquierda ? area.Izquierda + margen : area.Derecha - margen - ancho;
        }
        x = Math.Max(area.Izquierda + margen, Math.Min(x, area.Derecha - margen - ancho));
        y = Math.Max(area.Arriba + margen, Math.Min(y, area.Abajo - margen - alto));
        return (x, y);
    }

    // Una ventana por nivel. Pasar el foco entre ellas desactiva una y activa otra: solo se cierra todo cuando, tras el
    // cambio, ya no está activa ninguna.
    private sealed class LugarEnVentanas(MenuDelIcono dueno, int x, int y) : ILugarDeMenu
    {
        private readonly Dictionary<MenuPixel, VentanaDeMenu> _ventanas = [];

        public MenuAbierto? Arbol { get; set; }

        public Action Poner(MenuPixel nivel, MenuPixel? padre, FrameworkElement? fila)
        {
            var v = new VentanaDeMenu(nivel, dueno._contrato, dueno._tema, dueno._contexto, activar: padre is null);
            _ventanas[nivel] = v;
            v.Deactivated += (_, _) => v.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                if (Arbol is { Abierto: true } a && !_ventanas.Values.Any(w => w.IsActive)) a.Cerrar();
            });
            var monitor = Monitores.Para(RectFisico.DesdeTamano(x, y, 1, 1));
            var barra = Monitores.Barra();
            var borde = Colocacion.Borde(monitor, barra, RectFisico.DesdeTamano(x, y, 1, 1));
            var area = Colocacion.Area(monitor, barra, borde);
            var tokens = dueno._contrato.Tokens.Medidas;
            int Fisicos(string id, double escala) => EscalaPixel.Fisicos(tokens[id], escala);

            if (padre is null || fila is null || !_ventanas.TryGetValue(padre, out var vp))
            {
                v.Mostrar(x, y, (w, h) => SitioJuntoAlPuntero(area, borde, x, y, w, h, Fisicos("panel-margen", monitor.Escala)));
            }
            else
            {
                v.Owner = vp;
                var escala = VisualTreeHelper.GetDpi(fila).DpiScaleX;
                var arriba = fila.PointToScreen(new Point(0, 0)).Y;
                var alto = fila.ActualHeight * escala;
                var r = vp.Rectangulo;
                v.Mostrar(r.Derecha, (int)arriba, (w, h) =>
                {
                    var p = MenuAbierto.Colocar(new Size(w, h), new Size(area.Ancho, area.Alto),
                        new Rect(r.Izquierda - area.Izquierda, arriba - area.Arriba, r.Ancho, alto), ModoDeMenu.Lado,
                        Fisicos("panel-margen", escala), solape: Fisicos("submenu-solape", escala), arriba: Fisicos("menu-relleno", escala));
                    return (area.Izquierda + (int)Math.Round(p.X), area.Arriba + (int)Math.Round(p.Y));
                });
            }
            return () =>
            {
                _ventanas.Remove(nivel);
                // Si el que se cierra tiene el foco, antes se lo da a su padre: que Windows no active otra app.
                if (v.IsActive && padre is not null && _ventanas.TryGetValue(padre, out var p)) p.Activate();
                v.Close();
            };
        }

        public void Activar(MenuPixel nivel)
        {
            if (_ventanas.TryGetValue(nivel, out var v) && !v.IsActive) v.Activate();
        }
    }

    /// <summary>Una ventana de menú: sin marco propio, fuera de Alt+Tab, encima de todo y con lo de DWM.</summary>
    private sealed class VentanaDeMenu : Window
    {
        private readonly TemaDeLaApp _tema;
        private HWND _hwnd;

        public VentanaDeMenu(MenuPixel menu, Contrato contrato, TemaDeLaApp tema, FrameworkElement contexto, bool activar)
        {
            _tema = tema;
            Title = "Atalaia";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = activar;
            SizeToContent = SizeToContent.WidthAndHeight;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            // Como el panel: sin marco ni botones; el marco de DWM extendido a toda la ventana le da la sombra.
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(0),
                GlassFrameThickness = new Thickness(-1),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false,
            });
            Resources.MergedDictionaries.Add(RecursosDeTokens.Fijos(contrato.Tokens, tema.Apariencia.EscalaDeTexto));
            Resources.MergedDictionaries.Add(RecursosDeTokens.Colores(contrato.Tokens, tema.Apariencia));
            MedidasDeVentana.Enganchar(this, contrato.Tokens);
            ContextoDeVista.SetArte(this, ContextoDeVista.GetArte(contexto));
            ContextoDeVista.SetContrato(this, contrato);
            ContextoDeVista.SetTema(this, ContextoDeVista.GetTema(contexto));
            ContextoDeVista.SetConMovimiento(this, ContextoDeVista.GetConMovimiento(contexto));
            SetResourceReference(BackgroundProperty, NombresDeRecurso.Pincel("panel-fondo"));
            RenderOptions.SetClearTypeHint(menu, ClearTypeHint.Enabled);
            AutomationProperties.SetName(this, AutomationProperties.GetName(menu));
            Content = menu;
        }

        public RectFisico Rectangulo => PInvoke.GetWindowRect(_hwnd, out var r) ? new RectFisico(r.left, r.top, r.right, r.bottom) : default;

        /// <summary>
        /// La enseña tapada (DWM_CLOAK) en el monitor del punto, la mide a su escala, la pone en su sitio y la destapa: ni
        /// un fotograma fuera de sitio ni a otra escala.
        /// </summary>
        public void Mostrar(int x, int y, Func<int, int, (int X, int Y)> sitio)
        {
            _hwnd = (HWND)new WindowInteropHelper(this).EnsureHandle();
            Dwm(DWMWINDOWATTRIBUTE.DWMWA_CLOAK, (BOOL)true);
            Mover(x, y);
            Show();
            UpdateLayout();
            var r = Rectangulo;
            var (nx, ny) = sitio(r.Ancho, r.Alto);
            Mover(nx, ny);
            Dwm(DWMWINDOWATTRIBUTE.DWMWA_CLOAK, (BOOL)false);
            if (!ShowActivated) return;
            Activate();
            if (!IsActive) PInvoke.SetForegroundWindow(_hwnd);
        }

        private void Mover(int x, int y) => PInvoke.SetWindowPos(_hwnd, HWND.Null, x, y, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = (HWND)new WindowInteropHelper(this).Handle;
            var estilo = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            estilo = (estilo | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW) & ~WINDOW_EX_STYLE.WS_EX_APPWINDOW;
            PInvoke.SetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)estilo);
            Dwm(DWMWINDOWATTRIBUTE.DWMWA_TRANSITIONS_FORCEDISABLED, (BOOL)true);
            Dwm(DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND);
            Dwm(DWMWINDOWATTRIBUTE.DWMWA_SYSTEMBACKDROP_TYPE, DWM_SYSTEMBACKDROP_TYPE.DWMSBT_NONE);
            var c = _tema.Color("panel-borde");
            Dwm(DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, (uint)(c.R | c.G << 8 | c.B << 16));
            Dwm(DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, (BOOL)(_tema.Apariencia.Tema == Tema.Oscuro));
        }

        // Un atributo que esta versión de Windows no tiene se ignora: el menú sale igual, sin él.
        private void Dwm<T>(DWMWINDOWATTRIBUTE atributo, T valor) where T : unmanaged
        {
            if (!_hwnd.IsNull) PInvoke.DwmSetWindowAttribute(_hwnd, atributo, MemoryMarshal.AsBytes(new ReadOnlySpan<T>(ref valor)));
        }
    }
}
