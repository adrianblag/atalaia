using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Atalaia.Diorama;
using Atalaia.Panel.Vistas.Primitivas;
using WpfPanel = System.Windows.Controls.Panel;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// Una entrada de menú (40-pantallas.js, <c>cajaMenu</c>): texto con «&amp;» delante de la tecla de acceso, acción,
/// entrada por defecto (en negrita), desactivada, pista a la derecha (el atajo, «ya abierta», «falta» en ámbar), glifo y
/// submenú. Un rótulo no se elige y el teclado lo salta, como a los separadores.
/// </summary>
public sealed record EntradaDeMenu
{
    public string Texto { get; init; } = "";
    public Action? Accion { get; init; }
    public bool Defecto { get; init; }
    public bool Desactivada { get; init; }
    public string? Pista { get; init; }
    public bool PistaAlerta { get; init; }
    public string? Glifo { get; init; }
    public IReadOnlyList<EntradaDeMenu>? Submenu { get; init; }
    public bool EsSeparador { get; init; }
    public bool EsRotulo { get; init; }

    public static EntradaDeMenu Separador { get; } = new() { EsSeparador = true };

    public static EntradaDeMenu Rotulo(string texto, string? glifo = null) => new() { Texto = texto, Glifo = glifo, EsRotulo = true };

    /// <summary>La tecla de acceso (la letra tras «&amp;»), en minúscula.</summary>
    public char? Tecla => Texto.IndexOf('&', StringComparison.Ordinal) is var i and >= 0 && i + 1 < Texto.Length ? char.ToLowerInvariant(Texto[i + 1]) : null;

    /// <summary>El texto sin «&amp;».</summary>
    public string Limpio => Texto.Replace("&", "", StringComparison.Ordinal);
}

/// <summary>Cómo se coloca un menú respecto de su ancla (<c>colocar()</c> de la página).</summary>
public enum ModoDeMenu { Debajo, Lado, Punto }

/// <summary>
/// Un nivel de menú con el estilo del panel (40-pantallas.css, <c>.pantalla-menu</c>): filas de <c>menu-fila</c>; la
/// elegida, con <c>boton-hover</c> escalonado y, si se eligió con el teclado, el marco de foco de una P; las letras de
/// acceso, subrayadas solo cuando se usa el teclado. El ratón y el teclado los lleva <see cref="MenuAbierto"/>.
/// </summary>
public sealed class MenuPixel : UserControl
{
    private readonly List<FilaDeMenu> _filas = [];
    private readonly Border _caja = new();
    private readonly List<Border> _sombras = [];
    private readonly Border? _anillo;
    private int _elegida = -1;
    private bool _tecleando, _teclas;
    private EntradaDeMenu? _desplegada;

    /// <param name="conMarco">En una capa del panel: radio, borde de 1 px físico por fuera y sombra detrás. En una ventana propia los pone DWM.</param>
    public MenuPixel(IReadOnlyList<EntradaDeMenu> entradas, string etiqueta, bool conMarco)
    {
        Entradas = entradas;
        Focusable = true;
        FocusVisualStyle = null;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.None);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.None);
        AutomationProperties.SetName(this, etiqueta);

        var iconos = entradas.Any(e => !e.EsSeparador && e.Glifo is not null);
        var pila = new StackPanel();
        foreach (var e in entradas)
            pila.Children.Add(e.EsSeparador ? Separador() : e.EsRotulo ? Rotulo(e, iconos) : NuevaFila(e, iconos));
        _caja.Child = pila;
        _caja.ConPincel(Border.BackgroundProperty, "panel-fondo").ConMedida(MinWidthProperty, "menu-ancho-min");
        _caja.Relleno("menu-relleno", "menu-relleno", "menu-relleno", "menu-relleno");
        _caja.MouseEnter += (_, _) => Entra?.Invoke();
        _caja.MouseLeave += (_, _) => Sale?.Invoke();
        if (conMarco)
        {
            // ESQUEMA §13: la sombra va en elementos aparte, detrás (nunca un efecto sobre el texto); el borde, de un
            // píxel físico por fuera, como el de DWM (el box-shadow 0 0 0 1px de la página).
            var raiz = new Grid();
            for (var i = 0; i < 2; i++)
            {
                var s = new Border { IsHitTestVisible = false };
                s.ConPincel(Border.BackgroundProperty, "panel-fondo");
                _sombras.Add(s);
                raiz.Children.Add(s);
            }
            _anillo = new Border { IsHitTestVisible = false };
            _anillo.ConPincel(Border.BorderBrushProperty, "panel-borde");
            raiz.Children.Add(_caja);
            raiz.Children.Add(_anillo);
            Content = raiz;
        }
        else Content = _caja;
        Loaded += (_, _) => PonerMarco();
        this.Tinta("texto").Fuente("texto");
        PreviewKeyDown += (_, e) => Tecla?.Invoke(e);
        PreviewTextInput += (_, e) =>
        {
            if (e.Text.Length == 1 && char.IsLetterOrDigit(e.Text[0]) && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
                Letra?.Invoke(char.ToLowerInvariant(e.Text[0]), e);
        };
    }

    public IReadOnlyList<EntradaDeMenu> Entradas { get; }

    /// <summary>Las filas que se eligen (sin separadores ni rótulos), en orden.</summary>
    public IReadOnlyList<BotonPixel> Filas => _filas;

    public EntradaDeMenu EntradaDe(int i) => _filas[i].Entrada;

    /// <summary>La fila elegida (−1 ninguna).</summary>
    public int Elegida => _elegida;

    /// <summary>La elegida lo fue con el teclado: lleva el marco de foco.</summary>
    public bool Tecleando => _tecleando;

    /// <summary>Es un submenú.</summary>
    public bool EsSubmenu { get; init; }

    /// <summary>La entrada cuyo submenú está abierto: se queda con el fondo de elegida (<c>aria-expanded</c>).</summary>
    public EntradaDeMenu? Desplegada
    {
        get => _desplegada;
        set
        {
            _desplegada = value;
            Pintar();
        }
    }

    /// <summary>Se está usando el teclado: las letras de acceso van subrayadas (<c>.pantalla-teclas</c>).</summary>
    public bool Teclas
    {
        get => _teclas;
        set
        {
            if (_teclas == value) return;
            _teclas = value;
            foreach (var f in _filas) f.PonerTexto(value);
        }
    }

    internal event Action<int>? FilaEncima;
    internal event Action<int>? FilaMovida;
    internal event Action<int>? FilaPulsada;
    internal event Action? Entra;
    internal event Action? Sale;
    internal event Action<KeyEventArgs>? Tecla;
    internal event Action<char, TextCompositionEventArgs>? Letra;

    /// <summary>Elige la fila <paramref name="i"/> (−1: ninguna) y le da el foco; con el teclado, con el marco de foco.</summary>
    public void Elegir(int i, bool teclado)
    {
        _elegida = i >= 0 && i < _filas.Count ? i : -1;
        _tecleando = _elegida >= 0 && teclado;
        Pintar();
        if (_elegida >= 0 && !_filas[_elegida].IsKeyboardFocused) _filas[_elegida].Focus();
    }

    private void Pintar()
    {
        for (var i = 0; i < _filas.Count; i++)
        {
            var f = _filas[i];
            var desplegada = ReferenceEquals(f.Entrada, _desplegada);
            f.EncimaForzado = (i == _elegida || desplegada) && !f.Entrada.Desactivada;
            if (_tecleando && i == _elegida && !desplegada)
            {
                // El marco del foco, de una P, alrededor del fondo de elegida (.pantalla-tecleando).
                f.ConPincel(BotonPixel.MarcoProperty, "foco").ConPixel(BotonPixel.GrosorMarcoProperty, "raya");
            }
            else
            {
                f.ClearValue(BotonPixel.MarcoProperty);
                f.ClearValue(BotonPixel.GrosorMarcoProperty);
            }
            f.Desplegada = desplegada;
        }
    }

    private void PonerMarco()
    {
        var px = 1 / VisualTreeHelper.GetDpi(this).DpiScaleX;
        var r = _anillo is null ? 0 : Recursos.BuscarMedida(this, "panel-radio");
        _caja.CornerRadius = new CornerRadius(r);
        if (_anillo is null) return;
        _anillo.Margin = new Thickness(-px);
        _anillo.BorderThickness = new Thickness(px);
        _anillo.CornerRadius = new CornerRadius(r + px);
        // Como la de DWM en los menús: una ancha y suave y otra corta; más oscuras en el tema oscuro.
        var oscuro = ContextoDeVista.GetTema(this) == Tema.Oscuro;
        var color = oscuro ? Colors.Black : Color.FromRgb(0x3C, 0x23, 0x0F);
        var capas = oscuro ? new[] { (24.0, 8.0, 0.5), (4.0, 1.0, 0.32) } : new[] { (20.0, 6.0, 0.22), (4.0, 1.0, 0.12) };
        for (var i = 0; i < _sombras.Count; i++)
        {
            _sombras[i].CornerRadius = new CornerRadius(r);
            _sombras[i].Effect = new DropShadowEffect
            {
                Color = color, BlurRadius = capas[i].Item1, ShadowDepth = capas[i].Item2, Direction = 270, Opacity = capas[i].Item3,
            };
        }
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (IsLoaded) PonerMarco();
    }

    private static UIElement Separador()
    {
        var raya = new Border();
        raya.ConPincel(Border.BackgroundProperty, "panel-borde").ConPixel(HeightProperty, "raya");
        // De lado a lado del menú: se come el relleno de la caja (margin: x calc(-1 * menu-relleno)).
        raya.Margen("menu-relleno", null, "menu-relleno", null, negativo: true);
        var s = new Border { Child = raya, IsHitTestVisible = false };
        s.Relleno(null, "menu-separador", null, "menu-separador");
        return s;
    }

    private static FrameworkElement Icono(string? glifo)
    {
        var b = new Border { Child = glifo is null ? null : new GlifoPixel(glifo) };
        b.ConMedida(WidthProperty, "menu-icono");
        return b;
    }

    private static UIElement Rotulo(EntradaDeMenu e, bool iconos)
    {
        var fila = new Fila();
        fila.ConMedida(Fila.HuecoProperty, "menu-hueco").ConMedida(HeightProperty, "menu-fila");
        if (iconos) fila.Children.Add(Icono(e.Glifo));
        fila.Children.Add(Recursos.Texto(e.Limpio, "texto", recortar: false));
        var r = new Border { Child = fila };
        r.Relleno("menu-relleno-fila", null, "menu-relleno-fila").Tinta("texto-suave");
        return r;
    }

    private FilaDeMenu NuevaFila(EntradaDeMenu e, bool iconos)
    {
        var contenido = new Fila();
        contenido.ConMedida(Fila.HuecoProperty, "menu-hueco");
        if (iconos) contenido.Children.Add(Icono(e.Glifo));
        var texto = Recursos.Texto("", e.Defecto ? "ficha" : "texto", recortar: false);
        Fila.SetCrecer(texto, true);
        contenido.Children.Add(texto);
        if (e.Submenu is not null)
        {
            var flecha = new GlifoPixel("flecha");
            flecha.Tinta("texto-suave").Margen("menu-pista");
            contenido.Children.Add(flecha);
        }
        else if (e.Pista is { } pista)
        {
            // Desactivada, la pista va del color de la fila (color: inherit).
            var p = Recursos.Texto(pista, e.PistaAlerta ? "ficha" : "texto", e.Desactivada ? null : e.PistaAlerta ? "uso-ambar-texto" : "texto-suave", recortar: false);
            p.Margen("menu-pista");
            contenido.Children.Add(p);
        }

        var i = _filas.Count;
        var fila = new FilaDeMenu(e, texto, this, i) { Content = contenido, HorizontalContentAlignment = HorizontalAlignment.Stretch, ConTransicion = false };
        fila.ConMedida(HeightProperty, "menu-fila").Relleno("menu-relleno-fila", null, "menu-relleno-fila");
        fila.ConPixel(BotonPixel.EscalonProperty, "ficha-escalon");
        fila.ConPincel(BotonPixel.TintaProperty, e.Desactivada ? "texto-tenue" : "texto");
        if (!e.Desactivada) fila.ConPincel(BotonPixel.FondoEncimaProperty, "boton-hover").ConPincel(BotonPixel.FondoPulsadoProperty, "boton-pulsado");
        fila.PonerTexto(false);
        fila.MouseEnter += (_, _) => FilaEncima?.Invoke(i);
        fila.MouseMove += (_, _) => FilaMovida?.Invoke(i);
        fila.Click += (_, _) => FilaPulsada?.Invoke(i);
        _filas.Add(fila);
        return fila;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ParDeMenu(this);

    private sealed class ParDeMenu(MenuPixel menu) : FrameworkElementAutomationPeer(menu)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Menu;

        protected override string GetClassNameCore() => "MenuPixel";
    }

    /// <summary>Una fila: para el Narrador, un elemento de menú con su posición, su estado y su submenú.</summary>
    private sealed class FilaDeMenu : BotonPixel
    {
        private readonly TextBlock _texto;
        private readonly MenuPixel _menu;
        private readonly int _indice;
        private bool _desplegada;

        public FilaDeMenu(EntradaDeMenu entrada, TextBlock texto, MenuPixel menu, int indice)
        {
            Entrada = entrada;
            _texto = texto;
            _menu = menu;
            _indice = indice;
            AutomationProperties.SetName(this, entrada.Limpio + (entrada.Pista is { } p ? $" ({p})" : ""));
            if (entrada.Tecla is { } k) AutomationProperties.SetAccessKey(this, char.ToUpperInvariant(k).ToString());
        }

        public EntradaDeMenu Entrada { get; }

        public bool Desplegada
        {
            get => _desplegada;
            set
            {
                if (_desplegada == value) return;
                _desplegada = value;
                if (Entrada.Submenu is not null && UIElementAutomationPeer.FromElement(this) is ParDeFila par) par.Avisar(!value, value);
            }
        }

        /// <summary>El texto, con la letra de acceso subrayada si se usa el teclado.</summary>
        public void PonerTexto(bool teclas)
        {
            var t = Entrada.Texto;
            var i = t.IndexOf('&', StringComparison.Ordinal);
            _texto.Inlines.Clear();
            if (i < 0 || i + 1 >= t.Length)
            {
                _texto.Inlines.Add(new Run(Entrada.Limpio));
                return;
            }
            if (i > 0) _texto.Inlines.Add(new Run(t[..i]));
            _texto.Inlines.Add(new Run(t[i + 1].ToString()) { TextDecorations = teclas ? TextDecorations.Underline : null });
            if (i + 2 < t.Length) _texto.Inlines.Add(new Run(t[(i + 2)..]));
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new ParDeFila(this);

        private sealed class ParDeFila(FilaDeMenu fila) : ButtonAutomationPeer(fila), IExpandCollapseProvider
        {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.MenuItem;

            protected override string GetClassNameCore() => "FilaDeMenu";

            protected override bool IsEnabledCore() => !fila.Entrada.Desactivada;

            protected override List<AutomationPeer>? GetChildrenCore() => null;

            protected override int GetPositionInSetCore() => fila._indice + 1;

            protected override int GetSizeOfSetCore() => fila._menu._filas.Count;

            public override object GetPattern(PatternInterface patron) => patron switch
            {
                PatternInterface.ExpandCollapse when fila.Entrada.Submenu is not null => this,
                PatternInterface.Invoke when fila.Entrada.Submenu is not null || fila.Entrada.Desactivada => null!,
                _ => base.GetPattern(patron),
            };

            public ExpandCollapseState ExpandCollapseState => fila._desplegada ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

            public void Expand()
            {
                if (!fila._desplegada && !fila.Entrada.Desactivada) fila._menu.FilaPulsada?.Invoke(fila._indice);
            }

            public void Collapse() { }

            internal void Avisar(bool antes, bool ahora) => RaisePropertyChangedEvent(
                ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
                antes ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed,
                ahora ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed);
        }
    }
}

/// <summary>Dónde va cada nivel de un menú abierto: capas del panel o ventanas propias (el menú del icono).</summary>
internal interface ILugarDeMenu
{
    /// <summary>Pone un nivel: el primero junto a su ancla; un submenú al lado de la fila de su padre. Devuelve cómo quitarlo.</summary>
    Action Poner(MenuPixel nivel, MenuPixel? padre, FrameworkElement? fila);

    /// <summary>Lo deja listo para el teclado (una ventana, activándola).</summary>
    void Activar(MenuPixel nivel);
}

/// <summary>
/// Un menú abierto (40-pantallas.js, <c>menu()</c>): sus niveles, el ratón (pasar por una fila la elige; un submenú se
/// abre, o el abierto se cierra, a los 300 ms), el teclado (↑/↓ en círculo, Inicio/RePág, Fin/AvPág, → abre el submenú,
/// ← vuelve, Intro/Espacio eligen, Esc cierra el nivel de más adentro, Tab lo cierra todo y una letra elige su entrada) y
/// elegir: primero se cierra todo (el foco vuelve a quien abrió el menú) y luego se hace lo elegido.
/// </summary>
public sealed class MenuAbierto
{
    private readonly ILugarDeMenu _lugar;
    private readonly bool _conMarco;
    private readonly Nivel _raiz;
    private bool _teclas;

    private MenuAbierto(ILugarDeMenu lugar, IReadOnlyList<EntradaDeMenu> entradas, string etiqueta, bool conMarco, bool teclado)
    {
        _lugar = lugar;
        _conMarco = conMarco;
        _teclas = teclado;
        _raiz = Crear(entradas, etiqueta, null);
        _raiz.Quitar = lugar.Poner(_raiz.Menu, null, null);
        Enfocar(_raiz, teclado ? 0 : -1);
    }

    public bool Abierto { get; private set; } = true;

    /// <summary>El primer nivel.</summary>
    public MenuPixel Menu => _raiz.Menu;

    /// <summary>El submenú abierto desde el primer nivel, si lo hay.</summary>
    public MenuPixel? Submenu => _raiz.Abierto?.Nivel.Menu;

    /// <summary>Se ha cerrado (eligiendo, con Esc o Tab, con un clic fuera o porque se ha quitado su capa).</summary>
    public event EventHandler? Cerrado;

    /// <summary>
    /// Abre un menú en una capa del panel (ESQUEMA §16), debajo de <paramref name="ancla"/> y alineado a su derecha (o
    /// encima si no cabe). Un velo cubre el panel: un clic fuera cierra sin llegar a lo de debajo. Cada submenú va en su
    /// capa. <paramref name="abridor"/> lleva <see cref="BotonPixel.Desplegado"/> mientras está abierto.
    /// </summary>
    public static MenuAbierto EnPanel(IAnfitrionDelPanel anfitrion, FrameworkElement ancla, IReadOnlyList<EntradaDeMenu> entradas,
        string etiqueta, bool teclado, BotonPixel? abridor = null)
    {
        var lugar = new LugarEnPanel(anfitrion, ancla);
        var m = new MenuAbierto(lugar, entradas, etiqueta, conMarco: true, teclado);
        lugar.Arbol = m;
        if (abridor is not null)
        {
            abridor.Desplegado = true;
            m.Cerrado += (_, _) => abridor.Desplegado = false;
        }
        return m;
    }

    internal static MenuAbierto EnLugar(ILugarDeMenu lugar, IReadOnlyList<EntradaDeMenu> entradas, string etiqueta, bool conMarco, bool teclado) =>
        new(lugar, entradas, etiqueta, conMarco, teclado);

    /// <summary>Lo cierra todo sin elegir nada.</summary>
    public void Cerrar()
    {
        if (!Abierto) return;
        CerrarSub(_raiz);
        _raiz.Quitar?.Invoke();
        Olvidar();
    }

    /// <summary>Ya no está (cerrado, o el panel se ha ocultado y ha vaciado sus capas): se apunta y se avisa una vez.</summary>
    internal void Olvidar()
    {
        if (!Abierto) return;
        Abierto = false;
        CerrarSub(_raiz);
        _raiz.Reloj.Stop();
        Cerrado?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Nivel(MenuPixel menu, Nivel? padre)
    {
        public MenuPixel Menu { get; } = menu;
        public Nivel? Padre { get; } = padre;
        public Action? Quitar { get; set; }
        public (int Indice, Nivel Nivel)? Abierto { get; set; }
        public DispatcherTimer Reloj { get; } = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(300) };
        public Action? Pendiente { get; set; }
    }

    private Nivel Crear(IReadOnlyList<EntradaDeMenu> entradas, string etiqueta, Nivel? padre)
    {
        var n = new Nivel(new MenuPixel(entradas, etiqueta, _conMarco) { EsSubmenu = padre is not null, Teclas = _teclas }, padre);
        n.Reloj.Tick += (_, _) =>
        {
            n.Reloj.Stop();
            n.Pendiente?.Invoke();
        };
        n.Menu.FilaEncima += i => Sobre(n, i);
        n.Menu.FilaMovida += i =>
        {
            if (n.Menu.Elegida != i || n.Menu.Tecleando) Elegir(n, i, false);
        };
        n.Menu.FilaPulsada += i => Activar(n, i, false);
        n.Menu.Entra += () => n.Padre?.Reloj.Stop();
        n.Menu.Sale += () =>
        {
            n.Reloj.Stop();
            if (n.Abierto is not null) return;
            n.Menu.Elegir(-1, false);
            if (n.Menu.IsKeyboardFocusWithin) n.Menu.Focus();
        };
        n.Menu.Tecla += e => Tecla(n, e);
        n.Menu.Letra += (c, e) => Letra(n, c, e);
        return n;
    }

    // Foco inicial de un nivel en cuanto está en su sitio: la fila i con el marco del teclado, o el menú mismo.
    private void Enfocar(Nivel n, int i)
    {
        void Hacer()
        {
            if (!Abierto) return;
            _lugar.Activar(n.Menu);
            if (i >= 0) n.Menu.Elegir(i, true);
            else n.Menu.Focus();
        }
        if (n.Menu.IsLoaded)
        {
            Hacer();
            return;
        }
        void AlCargar(object s, RoutedEventArgs e)
        {
            n.Menu.Loaded -= AlCargar;
            Hacer();
        }
        n.Menu.Loaded += AlCargar;
    }

    private void Elegir(Nivel n, int i, bool teclado)
    {
        _lugar.Activar(n.Menu);
        n.Menu.Elegir(i, teclado);
    }

    private static void Programar(Nivel n, Action accion)
    {
        n.Pendiente = accion;
        n.Reloj.Start();
    }

    private void Sobre(Nivel n, int i)
    {
        if (!Abierto) return;
        Elegir(n, i, false);
        n.Reloj.Stop();
        if (n.Abierto?.Indice == i) return;
        var e = n.Menu.EntradaDe(i);
        if (e.Submenu is not null && !e.Desactivada) Programar(n, () => AbrirSub(n, i, false));
        else if (n.Abierto is not null) Programar(n, () => CerrarSub(n));
    }

    private void Activar(Nivel n, int i, bool teclado)
    {
        if (!Abierto) return;
        var e = n.Menu.EntradaDe(i);
        if (e.Desactivada) return;
        if (e.Submenu is not null)
        {
            AbrirSub(n, i, teclado);
            return;
        }
        Cerrar();
        e.Accion?.Invoke();
    }

    private void AbrirSub(Nivel n, int i, bool teclado)
    {
        n.Reloj.Stop();
        if (!Abierto) return;
        if (n.Abierto is { } a && a.Indice == i)
        {
            if (teclado) Enfocar(a.Nivel, 0);
            return;
        }
        CerrarSub(n);
        var e = n.Menu.EntradaDe(i);
        var s = Crear(e.Submenu!, e.Limpio, n);
        n.Abierto = (i, s);
        n.Menu.Desplegada = e;
        s.Quitar = _lugar.Poner(s.Menu, n.Menu, n.Menu.Filas[i]);
        if (teclado) Enfocar(s, 0);
    }

    private static void CerrarSub(Nivel n)
    {
        n.Reloj.Stop();
        if (n.Abierto is not { } a) return;
        CerrarSub(a.Nivel);
        a.Nivel.Quitar?.Invoke();
        n.Abierto = null;
        n.Menu.Desplegada = null;
    }

    // ← o Esc en un submenú: se cierra y se vuelve a su fila, con el marco del teclado.
    private void AlPadre(Nivel n)
    {
        var p = n.Padre!;
        var i = p.Abierto?.Indice ?? -1;
        CerrarSub(p);
        if (i >= 0) Elegir(p, i, true);
    }

    private void Tecla(Nivel n, KeyEventArgs e)
    {
        if (!Abierto || e.Key == Key.System) return;
        if (!_teclas && e.Key is not (Key.Tab or Key.Escape))
        {
            _teclas = true;
            for (var x = _raiz; x is not null; x = x.Abierto?.Nivel) x.Menu.Teclas = true;
        }
        var total = n.Menu.Filas.Count;
        var i = n.Menu.Elegida;
        switch (e.Key)
        {
            case Key.Down: Elegir(n, i < 0 ? 0 : (i + 1) % total, true); break;
            case Key.Up: Elegir(n, i < 0 ? total - 1 : (i + total - 1) % total, true); break;
            case Key.Home or Key.PageUp: Elegir(n, 0, true); break;
            case Key.End or Key.PageDown: Elegir(n, total - 1, true); break;
            case Key.Right:
                if (i >= 0 && n.Menu.EntradaDe(i) is { Submenu: not null, Desactivada: false }) AbrirSub(n, i, true);
                break;
            case Key.Left:
                if (n.Padre is not null) AlPadre(n);
                break;
            case Key.Enter or Key.Space:
                if (i >= 0) Activar(n, i, true);
                break;
            case Key.Escape:
                // Esc es del menú, también dentro del panel: cierra el nivel de más adentro (ESQUEMA §16) y se marca,
                // para que la ventana no quite además otra capa.
                var hondo = n;
                while (hondo.Abierto is { } a) hondo = a.Nivel;
                if (hondo.Padre is null) Cerrar();
                else AlPadre(hondo);
                break;
            case Key.Tab: Cerrar(); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Letra(Nivel n, char c, TextCompositionEventArgs e)
    {
        if (!Abierto) return;
        for (var i = 0; i < n.Menu.Filas.Count; i++)
        {
            var x = n.Menu.EntradaDe(i);
            if (x.Tecla != c || x.Desactivada) continue;
            e.Handled = true;
            Elegir(n, i, true);
            Activar(n, i, true);
            return;
        }
    }

    /// <summary>
    /// <c>colocar()</c> de la página, en una zona de <paramref name="zona"/>: «debajo» (bajo el ancla y alineado a su
    /// derecha, a <paramref name="hueco"/>; encima si no cabe), «lado» (submenú: a la derecha del ancla, solapado
    /// <paramref name="solape"/>, o a la izquierda si no cabe; sube lo que mide <paramref name="arriba"/>, el relleno del
    /// menú, para que su primera fila quede a la altura de la del padre) o «punto» (en el punto del ancla y pegado abajo, o
    /// a su izquierda si no cabe). Siempre a <paramref name="margen"/> de los bordes; si no cabe, gana el mínimo.
    /// </summary>
    internal static Point Colocar(Size caja, Size zona, Rect ancla, ModoDeMenu modo, double margen, double hueco = 0, double solape = 0, double arriba = 0)
    {
        double w = caja.Width, h = caja.Height, x, y;
        switch (modo)
        {
            case ModoDeMenu.Lado:
                x = ancla.Right - solape;
                if (x + w > zona.Width - margen) x = ancla.X - w + solape;
                y = ancla.Y - arriba;
                break;
            case ModoDeMenu.Punto:
                x = ancla.X;
                if (x + w > zona.Width - margen) x = ancla.Right - w;
                y = zona.Height - h;
                break;
            default:
                x = ancla.Right - w;
                y = ancla.Bottom + hueco;
                if (y + h > zona.Height - margen && ancla.Y - hueco - h >= margen) y = ancla.Y - hueco - h;
                break;
        }
        x = Math.Max(margen, Math.Min(x, zona.Width - margen - w));
        y = Math.Max(margen, Math.Min(y, zona.Height - margen - h));
        return new Point(x, y);
    }

    /// <summary>En un píxel físico entero, redondeando las mitades hacia arriba como Math.round.</summary>
    internal static double AlPixel(double v, double escala) => Math.Floor(v * escala + 0.5) / escala;

    private static Rect Caja(FrameworkElement e, Visual respecto) =>
        e.TransformToVisual(respecto).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));

    // Las capas del panel: el primer nivel, sobre un velo que coge los clics de fuera; cada submenú, en una capa sin
    // fondo (fuera de él, el ratón llega al velo o al menú de debajo). Se colocan al maquetar: ni un fotograma fuera de sitio.
    private sealed class LugarEnPanel(IAnfitrionDelPanel anfitrion, FrameworkElement ancla) : ILugarDeMenu
    {
        public MenuAbierto? Arbol { get; set; }

        public Action Poner(MenuPixel nivel, MenuPixel? padre, FrameworkElement? fila)
        {
            if (padre is null || fila is null)
            {
                var velo = new CapaDeMenu(nivel, (capa, zona) => Colocar(nivel.DesiredSize, zona, Caja(ancla, capa), ModoDeMenu.Debajo,
                    Recursos.BuscarMedida(capa, "menu-margen"), Recursos.BuscarMedida(capa, "espaciado-2"))) { Background = Brushes.Transparent };
                velo.MouseDown += (_, e) =>
                {
                    if (!ReferenceEquals(e.OriginalSource, velo)) return;
                    e.Handled = true;
                    Arbol?.Cerrar();
                };
                velo.Unloaded += (_, _) => Arbol?.Olvidar();
                return anfitrion.PonerCapa(velo, foco: true);
            }
            var sub = new CapaDeMenu(nivel, (capa, zona) =>
            {
                var m = Caja(padre, capa);
                var r = Caja(fila, capa);
                return Colocar(nivel.DesiredSize, zona, new Rect(m.X, r.Y, m.Width, r.Height), ModoDeMenu.Lado,
                    Recursos.BuscarMedida(capa, "menu-margen"), solape: Recursos.BuscarMedida(capa, "submenu-solape"),
                    arriba: Recursos.BuscarMedida(capa, "menu-relleno"));
            });
            // Sin devolver el foco al quitarla: lo pone quien la quita (la fila del padre, o quien abrió el menú).
            return anfitrion.PonerCapa(sub, foco: false);
        }

        public void Activar(MenuPixel nivel) { }
    }

    /// <summary>Una capa con un menú, colocado por <c>sitio</c> al maquetar y en un píxel físico entero.</summary>
    private sealed class CapaDeMenu : WpfPanel
    {
        private readonly MenuPixel _menu;
        private readonly Func<CapaDeMenu, Size, Point> _sitio;

        public CapaDeMenu(MenuPixel menu, Func<CapaDeMenu, Size, Point> sitio)
        {
            _menu = menu;
            _sitio = sitio;
            Children.Add(menu);
        }

        protected override Size MeasureOverride(Size disponible)
        {
            _menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return default;
        }

        protected override Size ArrangeOverride(Size final)
        {
            var p = _sitio(this, final);
            var k = VisualTreeHelper.GetDpi(this).DpiScaleX;
            _menu.Arrange(new Rect(new Point(AlPixel(p.X, k), AlPixel(p.Y, k)), _menu.DesiredSize));
            return final;
        }
    }
}
