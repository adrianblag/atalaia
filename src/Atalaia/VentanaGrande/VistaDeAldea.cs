using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Aldea;
using Atalaia.Apariencia;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Historial;
using Atalaia.Motor;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.VentanaGrande;

/// <summary>De dónde saca la aldea lo que enseña.</summary>
internal sealed record FuentesDeLaAldea(IFuenteDeEstado Estado, AlmacenDeHistorial Historial, AlmacenDeAjustes Ajustes, AccionesDelPanel Acciones,
    MotorDelDiorama Motor, IFuenteDeApariencia Apariencia)
{
    public TimeProvider Reloj { get; init; } = TimeProvider.System;

    /// <summary>La del equipo, leída cada vez: puede cambiar con la ventana abierta (un viaje). Fija en las pruebas.</summary>
    public TimeZoneInfo Zona { get => field ?? TimeZoneInfo.Local; init; }
}

/// <summary>
/// Lo que hay bajo la barra de título: la ladera con sus casas y sus carteles, la mascota en la torre y el tablón. La ladera la
/// pinta <see cref="LienzoDeAldea"/>; aquí van los mandos encima, y qué cuenta está elegida.
/// </summary>
internal sealed class VistaDeAldea : Grid, IDisposable
{
    /// <summary>Lo que dura el saludo del vigía, en ms.</summary>
    private const double Saludo = 1600;

    // Lo que se lee cambia de minuto en minuto; el cielo y la fecha, mucho más despacio
    private static readonly TimeSpan CadaCuanto = TimeSpan.FromSeconds(15);

    private static readonly DependencyProperty BajadaProperty = DependencyProperty.Register("Bajada", typeof(double), typeof(VistaDeAldea),
        new PropertyMetadata(0.0, (d, e) => ((VistaDeAldea)d)._vista.ScrollToVerticalOffset((double)e.NewValue)));

    private readonly FuentesDeLaAldea _de;
    private readonly LienzoDeAldea _lienzo;
    private readonly ScrollViewer _vista;
    private readonly Canvas _paisaje = new() { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly Canvas _capa = new();
    private readonly TablonDeAnuncios _tablon;
    private readonly BotonPixel _guarda = Piezas.ConFoco(new BotonPixel());
    private readonly BotonPixel _letrero;
    private readonly GlifoPixel _glifoDelLetrero = new();
    private readonly TextBlock _textoDelLetrero = Piezas.Texto("", "ficha", recortar: false);
    private readonly BotonPixel _mas;
    private readonly GlifoPixel _glifoDeMas = new("chevron");
    private readonly TextBlock _textoDeMas = Piezas.Texto("", "ficha", recortar: false);
    private readonly FormaEscalonada _aviso;
    private readonly AvisoDeFallo _fallo;
    private readonly AvisoDeCierre _cierre;
    private readonly TextBlock _textoDelAviso = Piezas.Texto("", "ficha", recortar: false);
    private readonly DispatcherTimer _rato, _finDelAviso, _finDelSaludo;
    private readonly Dictionary<string, CasaPulsable> _casas = new(StringComparer.Ordinal);
    private readonly Dictionary<(string, double, double), double> _anchos = [];
    private readonly Cartero _cartero = new();
    private string? _elegida, _encima;
    private double? _saluda;
    private (string? Cuenta, bool Espera, (int, int, int, int) Sitio) _mirada;
    private bool _alaVista, _soltada;

    public VistaDeAldea(FuentesDeLaAldea de)
    {
        _de = de;
        ClipToBounds = true;
        ContextoDeVista.SetArte(this, de.Motor);
        ContextoDeVista.SetContrato(this, de.Motor.Contrato);
        this.Tinta("texto").Fuente("texto");
        Background = new SolidColorBrush(Color.FromRgb(0x15, 0x12, 0x1A));

        _lienzo = new LienzoDeAldea(de.Motor, MedirLetrero) { Momento = MomentoEn };
        _lienzo.EscenaPuesta += (_, _) => AlPonerEscena();
        _lienzo.Pintado += (_, _) => PonerMirada();
        _paisaje.Children.Add(_lienzo);
        _paisaje.Children.Add(_capa);
        // Un clic en el campo cierra la ficha
        _paisaje.MouseLeftButtonUp += (_, _) => Elegir(null);
        _vista = new ScrollViewer
        {
            Content = _paisaje, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false, PanningMode = PanningMode.VerticalOnly,
        };
        _vista.ScrollChanged += (_, _) => PonerMas();

        // El vigía y su letrero son un solo mando: llevan a la cuenta que señala y, si no señala a nadie, saluda
        _letrero = new BotonPixel
        {
            Content = new Fila { Hueco = 6, Children = { _glifoDelLetrero, _textoDelLetrero } }, SubrayarEncima = true, Focusable = false, Cursor = Cursors.Hand, Visibility = Visibility.Collapsed,
        };
        _guarda.Click += (_, _) => PulsarGuarda();
        _letrero.Click += (_, _) => PulsarGuarda();
        _capa.Children.Add(_guarda);
        _capa.Children.Add(_letrero);

        _tablon = new TablonDeAnuncios(de.Historial, de.Acciones) { HorizontalAlignment = HorizontalAlignment.Left };
        _tablon.Elegida += id => Elegir(id);
        _tablon.Abrir += Abrir;
        _tablon.Ajustes += () => AjustesPedidos?.Invoke();
        _tablon.Permiso += id => PermisoPedido?.Invoke(id);

        _mas = Piezas.ConFoco(new BotonPixel
        {
            Content = new Fila { Hueco = 7, Children = { _glifoDeMas, _textoDeMas } }, Height = 28, Padding = new Thickness(12, 0, 12, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed,
        });
        _mas.ConPincel(BotonPixel.FondoProperty, "tarjeta-fondo").ConPincel(BotonPixel.FondoEncimaProperty, "tarjeta-hover").ConPincel(BotonPixel.MarcoProperty, "escena-marco")
            .ConPixel(BotonPixel.GrosorMarcoProperty, "escena-marco").ConPixel(BotonPixel.EscalonProperty, "escena-marco");
        _mas.Click += (_, _) => IrAbajoOArriba();

        _aviso = new FormaEscalonada
        {
            Pasos = 1, Child = _textoDelAviso, RellenoIzquierdo = 14, RellenoArriba = 7, RellenoDerecho = 14, RellenoAbajo = 7, IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 14),
        };
        _aviso.ConPincel(FormaEscalonada.FondoProperty, "tarjeta-fondo").ConPincel(FormaEscalonada.MarcoProperty, "escena-marco")
            .ConPixel(FormaEscalonada.GrosorProperty, "escena-marco").ConPixel(FormaEscalonada.EscalonProperty, "escena-marco");
        AutomationProperties.SetLiveSetting(_textoDelAviso, AutomationLiveSetting.Polite);

        Children.Add(_vista);
        Children.Add(_tablon);
        Children.Add(_mas);
        Children.Add(_aviso);
        _fallo = new AvisoDeFallo(de.Acciones) { Width = 336, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
        Children.Add(_fallo);
        _cierre = new AvisoDeCierre(de.Acciones) { Width = 336, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        Children.Add(_cierre);
        AutomationProperties.SetName(this, T.Aldea_Nombre);

        _rato = new DispatcherTimer(DispatcherPriority.Background) { Interval = CadaCuanto };
        _rato.Tick += (_, _) => Refrescar();
        _finDelAviso = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };
        _finDelAviso.Tick += (_, _) => { _finDelAviso.Stop(); _aviso.Visibility = Visibility.Collapsed; };
        _finDelSaludo = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Saludo + 50) };
        _finDelSaludo.Tick += (_, _) => { _finDelSaludo.Stop(); _saluda = null; _lienzo.Repintar(); };

        de.Estado.Cambio += AlCambiarElEstado;
        de.Historial.Cambio += AlCambiar;
        de.Ajustes.Cambio += AlCambiarLosAjustes;
        de.Apariencia.Cambio += AlCambiarLaApariencia;
        de.Apariencia.HoraCambiada += AlCambiar;
        de.Motor.Reloj.MovimientoCambiado += AlCambiar;
        de.Motor.AspectoCambiado += AlCambiar;
        PonerTema();
        // También sin verse: abierta detrás de otra ventana, en Alt+Tab no puede salir vacía ni a otra medida
        SizeChanged += (_, _) => Refrescar(siempre: true);
    }

    /// <summary>Se piden los Ajustes.</summary>
    public event Action? AjustesPedidos;

    /// <summary>Se quiere dar permiso para leer el uso de una cuenta, por su id.</summary>
    public event Action<string>? PermisoPedido;

    /// <summary>Hay datos nuevos: la barra de título rehace su resumen.</summary>
    public event EventHandler? Refrescada;

    /// <summary>Si la ventana se ve. Si no, no se mueve nada ni se rehace lo que dicen los carteles.</summary>
    public bool ALaVista
    {
        get => _alaVista;
        set
        {
            if (_alaVista == value || _soltada) return;
            _alaVista = value;
            if (value)
            {
                Refrescar();
                _rato.Start();
            }
            else _rato.Stop();
            _lienzo.Visible = value;
        }
    }

    /// <summary>La cuenta con la ficha abierta.</summary>
    public string? CuentaElegida => _elegida;

    internal LienzoDeAldea Lienzo => _lienzo;

    internal TablonDeAnuncios Tablon => _tablon;

    internal IReadOnlyDictionary<string, CasaPulsable> Casas => _casas;

    internal BotonPixel Guarda => _guarda;

    internal BotonPixel Mas => _mas;

    /// <summary>La época que se pinta; null, la de la fecha (o la de siempre, con «Aldea de temporada» apagada). Para las pruebas.</summary>
    internal Epoca? EpocaFija { get; set; }

    internal Cielo? CieloFijo { get; set; }

    private DateTimeOffset Ahora => _de.Reloj.GetUtcNow();

    private void AlCambiar(object? sender, EventArgs e) => Refrescar();

    private void AlCambiarElEstado(object? sender, Instantanea e) => Refrescar();

    private void AlCambiarLosAjustes(object? sender, CambioDeAjustes e)
    {
        if (e.Antes.General.Temporada != e.Ahora.General.Temporada) Refrescar();
    }

    private void AlCambiarLaApariencia(object? sender, CambioDeApariencia e)
    {
        PonerTema();
        Refrescar();
    }

    /* ── qué se pinta ── */

    private double Escala => VisualTreeHelper.GetDpi(this).DpiScaleX;

    /// <summary>Rehace lo que ha cambiado: la ladera (si hace falta), los carteles y el tablón.</summary>
    /// <param name="siempre">Aunque la ventana no se vea.</param>
    public void Refrescar(bool siempre = false)
    {
        if (!(siempre || _alaVista) || _soltada || ActualWidth < 1 || ActualHeight < 1) return;
        _cierre.Mirar();
        var encargo = Encargar();
        _cartero.Mirar(_de.Estado.Instantanea.Cuentas);
        if (_lienzo.Escena is null) _lienzo.PintarYa(encargo);
        else
        {
            _lienzo.Pedir(encargo);
            if (encargo.Equals(_lienzo.Puesto))
            {
                PonerCarteles();
                PonerTablon();
            }
        }
        Refrescada?.Invoke(this, EventArgs.Empty);
    }

    private IEnumerable<Cuenta> ConCasa => _de.Estado.Instantanea.Cuentas.Where(c => !c.Terminal);

    private Encargo Encargar()
    {
        var cuentas = ConCasa.ToList();
        if (cuentas.Exists(c => _de.Ajustes.Actuales.De(c.Id)?.Casa is null))
            _de.Ajustes.Cambiar(a => Vecindario.RepartirCasas(a, cuentas));
        var reloj = _de.Motor.Reloj;
        var escala = Escala;
        // La medida es la de la ventana entera, como en el boceto: la barra de título también cuenta
        var px = PixelDeAldea.Para(ActualWidth * escala, (ActualHeight + BarraDeTitulo.Alto) * escala, escala);
        var hoy = DateOnly.FromDateTime(Frases.Local(Ahora, _de.Zona));
        return new Encargo(EnArte(ActualWidth), EnArte(ActualHeight), px,
            [.. cuentas.Select((c, i) => Vecindario.De(c, _de.Ajustes.Actuales.De(c.Id)?.Casa ?? i, reloj.Instante))],
            CieloFijo ?? reloj.Cielo, _de.Apariencia.Actual.Tema, EpocaFija ?? (_de.Ajustes.Actuales.General.Temporada ? Epocas.De(hoy) : Epoca.Verano), !reloj.ConMovimiento, _de.Motor.Mascota);

        int EnArte(double dip) => (int)Math.Ceiling(Math.Round(dip * escala, 3) / px.P);
    }

    // Los colores de la letra sobre la madera, que la pinta la escena. Con contraste alto, los del sistema sobre un fondo liso
    private void PonerTema()
    {
        ContextoDeVista.SetTema(this, _de.Apariencia.Actual.Tema);
        ContextoDeVista.SetConMovimiento(this, _de.Motor.Reloj.ConMovimiento);
        _capa.Resources = _de.Apariencia.Actual.ContrasteAlto ? [] : Madera.Recursos(_de.Apariencia.Actual.Tema);
        GraficaDeUso.PonerColores(Resources, RecursosDeTokens.Colores(_de.Motor.Contrato.Tokens, _de.Apariencia.Actual));
        foreach (var c in _casas.Values) c.Lisa = _de.Apariencia.Actual.ContrasteAlto;
    }

    private Momento MomentoEn(double t)
    {
        var quieto = !_de.Motor.Reloj.ConMovimiento;
        return new Momento(t, _cartero.En(t, quieto), _saluda is { } s && t - s < Saludo ? t - s : null, _elegida, _encima);
    }

    private void AlPonerEscena()
    {
        var (escena, px) = (_lienzo.Escena!, _lienzo.Puesto!.Pixel);
        var D = escena.Trazado;
        var p = px.Arte;
        _paisaje.Width = D.W0 * p;
        // Si caben todas las casas, el campo mide lo que la ventana: el último píxel de arte, cortado, no la hace desplazable
        _paisaje.Height = D.H * p > ActualHeight + p ? D.H * p : ActualHeight;
        _tablon.Margin = new Thickness(D.XDelTablon * p, 0, 0, 0);
        _tablon.Width = D.AnchoDelTablon * p;
        _cierre.Margin = new Thickness(0, 14, _tablon.Width, 0);
        _tablon.PonerMadera(_lienzo.Tablon!, px);
        PonerCarteles();
        PonerTablon();
        PonerMas();
        _mirada = default;
        PonerMirada();
    }

    /* ── los carteles ── */

    private void PonerCarteles()
    {
        var (escena, px) = (_lienzo.Escena!, _lienzo.Puesto!.Pixel);
        var D = escena.Trazado;
        var cuentas = ConCasa.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var (ahora, zona) = (Ahora, _de.Zona);
        foreach (var id in _casas.Keys.Where(id => !cuentas.ContainsKey(id)).ToList())
        {
            _capa.Children.Remove(_casas[id]);
            _casas.Remove(id);
        }
        if (_elegida is not null && !cuentas.ContainsKey(_elegida)) _elegida = null;
        foreach (var k in D.Casas)
        {
            if (!cuentas.TryGetValue(k.Cuenta.Id, out var c)) continue;
            if (!_casas.TryGetValue(c.Id, out var casa))
            {
                _casas[c.Id] = casa = new CasaPulsable { Lisa = _de.Apariencia.Actual.ContrasteAlto };
                var id = c.Id;
                casa.Click += (_, _) => Elegir(id);
                casa.MouseDoubleClick += (_, e) => { if (e.ChangedButton == MouseButton.Left) AbrirPorId(id); };
                casa.EncimaCambiado += si => Encima(si ? id : _encima == id ? null : _encima);
                _capa.Children.Add(casa);
            }
            casa.TabIndex = 10 + k.Indice;
            casa.Colocar(k, escena.Puntos(k.Indice).Cumbre, px);
            casa.Poner(ModeloDeCartel.De(c, D, k, _de.Historial, px.Interfaz, ahora, zona), px);
            casa.Elegida = c.Id == _elegida;
        }
    }

    private void Encima(string? id)
    {
        if (_encima == id) return;
        _encima = id;
        _lienzo.Repintar();
    }

    /// <summary>Abre la ficha de una cuenta en el tablón, o la cierra (null).</summary>
    public void Elegir(string? id)
    {
        if (_elegida == id || _lienzo.Escena is null) return;
        var antes = _elegida;
        _elegida = id;
        foreach (var (k, casa) in _casas) casa.Elegida = k == id;
        // Al volver a la bitácora desde la propia ficha, el foco vuelve a la casa
        var vuelve = id is null && antes is not null && _tablon.IsKeyboardFocusWithin;
        if (vuelve && _casas.TryGetValue(antes!, out var suya))
        {
            suya.Focus();
            suya.MostrarFoco(EntradaReciente.EsTeclado);
        }
        PonerTablon();
        _lienzo.Repintar();
    }

    /// <summary>Esc: cierra la ficha y devuelve el foco a su casa. False si no había ninguna.</summary>
    public bool CerrarFicha()
    {
        if (_elegida is not { } id) return false;
        if (_casas.TryGetValue(id, out var casa))
        {
            casa.Focus();
            casa.MostrarFoco();
        }
        Elegir(null);
        return true;
    }

    /// <summary>Las flechas van de casa en casa, a la que queda más a mano en esa dirección.</summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled || Keyboard.Modifiers != ModifierKeys.None || Keyboard.FocusedElement is not CasaPulsable suya || !_casas.ContainsValue(suya)) return;
        (int X, int Y) hacia = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => default };
        if (hacia == default) return;
        e.Handled = true;
        if (Vecina(suya, hacia.X, hacia.Y) is not { } otra) return;
        otra.Focus();
        otra.MostrarFoco();
    }

    internal CasaPulsable? Vecina(CasaPulsable suya, int dx, int dy)
    {
        var de = suya.Centro;
        return _casas.Values.Where(c => c != suya).Select(c => (Casa: c, Va: (c.Centro.X - de.X) * dx + (c.Centro.Y - de.Y) * dy, Aparta: Math.Abs((c.Centro.X - de.X) * dy) + Math.Abs((c.Centro.Y - de.Y) * dx)))
            .Where(c => c.Va > 8 && c.Va > c.Aparta).OrderBy(c => c.Va + 2 * c.Aparta).Select(c => c.Casa).FirstOrDefault();
    }

    private void PonerTablon()
    {
        if (_lienzo.Puesto is not { } e) return;
        _tablon.Poner(new PedidoDeTablon(_de.Estado.Instantanea.Cuentas, e.Vecinas, _elegida, _tablon.Width, ActualHeight, e.Pixel, Ahora, _de.Zona) { SinCuentas = EquipoSinCuentas.De(_de.Estado.Instantanea) });
    }

    /* ── abrir ── */

    private void AbrirPorId(string id)
    {
        if (ConCasa.FirstOrDefault(c => c.Id == id) is { } c) Abrir(c);
    }

    private void Abrir(Cuenta c)
    {
        if (_de.Acciones.AbrirCuenta is not { } abrir) return;
        _fallo.Poner(null);
        _textoDelAviso.Text = Idiomas.Con(T.Aldea_Abriendo, c.App == AppDeCuenta.Claude ? "Claude" : "Antigravity", Vecindario.Corto(c.Nombre));
        _aviso.Visibility = Visibility.Visible;
        _aviso.Margin = new Thickness(0, 0, _tablon.Width, _mas.IsVisible ? 48 : 14);
        _finDelAviso.Stop();
        _finDelAviso.Start();
        abrir(c);
    }

    /// <summary>El aviso de que Atalaia se cerró por un fallo, para las pruebas.</summary>
    internal AvisoDeCierre Cierre => _cierre;

    /// <summary>Avisa de que algo no se ha podido abrir, en el sitio del aviso de «Abriendo…». Se queda hasta que se quite.</summary>
    public void Avisar(FalloDeApertura fallo)
    {
        _finDelAviso.Stop();
        _aviso.Visibility = Visibility.Collapsed;
        _fallo.Margin = new Thickness(0, 0, _tablon.Width, _mas.IsVisible ? 48 : 14);
        _fallo.Poner(fallo);
    }

    /* ── el vigía y su letrero ── */

    private void PulsarGuarda()
    {
        if (_lienzo.Escena?.Mira is { } m)
        {
            Elegir(m.Casa.Cuenta.Id);
            AbrirPorId(m.Casa.Cuenta.Id);
            return;
        }
        _saluda = _de.Motor.Reloj.Ahora;
        _finDelSaludo.Stop();
        _finDelSaludo.Start();
        _lienzo.Repintar();
    }

    private static string DiceElLetrero(Mirada m) => Idiomas.Con(m.Espera ? T.Aldea_LetreroTeEspera : T.Aldea_LetreroTermino, m.Casa.Cuenta.Corto);

    // Lo que ocupa el letrero en píxeles de arte
    private (int W, int H) MedirLetrero(Mirada m, PixelDeAldea px)
    {
        var texto = DiceElLetrero(m);
        var clave = (texto, px.Escala, _textoDelLetrero.FontSize);
        if (!_anchos.TryGetValue(clave, out var ancho))
        {
            var letra = new Typeface(_textoDelLetrero.FontFamily, FontStyles.Normal, _textoDelLetrero.FontWeight, FontStretches.Normal);
            _anchos[clave] = ancho = new FormattedText(texto, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, letra, _textoDelLetrero.FontSize, Brushes.Black, px.Escala).Width;
        }
        return ((int)Math.Ceiling((ancho + 40) / px.Arte) + 2, Math.Max(10, (int)Math.Ceiling(26 / px.Arte)));
    }

    // A quién mira el vigía: el mando y el letrero dicen lo mismo que se ve
    private void PonerMirada()
    {
        if (_lienzo.Escena is not { } escena || _lienzo.Puesto is not { } puesto) return;
        var (m, D, p) = (escena.Mira, escena.Trazado, puesto.Pixel.Arte);
        var ahora = (m?.Casa.Cuenta.Id ?? "", m?.Espera ?? false, m is null ? default : escena.Letrero);
        if (_mirada.Cuenta is not null && _mirada.Equals((ahora.Item1, ahora.Item2, ahora.Item3))) return;
        _mirada = (ahora.Item1, ahora.Item2, ahora.Item3);
        Colocar(_guarda, D.Cc - 16, D.Ty - 28, 32, 30, p);
        AutomationProperties.SetName(_guarda, m is null ? T.Aldea_GuardaSinNovedad : Idiomas.Con(m.Espera ? T.Aldea_GuardaTeEspera : T.Aldea_GuardaTermino, m.Casa.Cuenta.Corto));
        _guarda.ToolTip = m is null ? T.Aldea_SinNovedad : DiceElLetrero(m);
        _letrero.Visibility = m is null ? Visibility.Collapsed : Visibility.Visible;
        if (m is null) return;
        var (x, y, w, h) = escena.Letrero;
        Colocar(_letrero, x, y, w, h, p);
        _textoDelLetrero.Text = DiceElLetrero(m);
        AutomationProperties.SetName(_letrero, Idiomas.Con(T.Aldea_Letrero, DiceElLetrero(m)));
        _glifoDelLetrero.Glifo = m.Espera ? "espera" : "terminado";
        _letrero.ToolTip = Idiomas.Con(T.Aldea_Abrir, ConCasa.FirstOrDefault(c => c.Id == m.Casa.Cuenta.Id)?.Nombre ?? m.Casa.Cuenta.Corto);
        _letrero.ConPincel(BotonPixel.TintaProperty, m.Espera ? "sesion-espera-texto" : "texto");
    }

    private static void Colocar(FrameworkElement e, int x, int y, int w, int h, double p)
    {
        Canvas.SetLeft(e, x * p);
        Canvas.SetTop(e, y * p);
        (e.Width, e.Height) = (w * p, h * p);
    }

    /* ── cuando no caben todas las casas ── */

    private void PonerMas()
    {
        var falta = _vista.ScrollableHeight;
        if (falta < 8 || _lienzo.Escena is not { } escena)
        {
            _mas.Visibility = Visibility.Collapsed;
            return;
        }
        var abajo = _vista.VerticalOffset < falta - 30;
        _textoDeMas.Text = abajo ? T.Aldea_MasCasas : T.Aldea_VolverALaTorre;
        _glifoDeMas.Volteo = !abajo;
        AutomationProperties.SetName(_mas, _textoDeMas.Text);
        _mas.Visibility = Visibility.Visible;
        _mas.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _mas.Margin = new Thickness(Math.Round(escena.Trazado.Cc * _lienzo.Puesto!.Pixel.Arte - _mas.DesiredSize.Width / 2), 0, 0, 8);
    }

    private void IrAbajoOArriba()
    {
        var a = _vista.VerticalOffset < _vista.ScrollableHeight - 30 ? _vista.ScrollableHeight : 0;
        if (!_de.Motor.Reloj.ConMovimiento)
        {
            _vista.ScrollToVerticalOffset(a);
            return;
        }
        BeginAnimation(BajadaProperty, new DoubleAnimation(_vista.VerticalOffset, a, TimeSpan.FromMilliseconds(320))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop,
        });
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Refrescar(siempre: true);
    }

    public void Dispose()
    {
        if (_soltada) return;
        ALaVista = false;
        _soltada = true;
        _rato.Stop();
        _finDelAviso.Stop();
        _finDelSaludo.Stop();
        _de.Estado.Cambio -= AlCambiarElEstado;
        _de.Historial.Cambio -= AlCambiar;
        _de.Ajustes.Cambio -= AlCambiarLosAjustes;
        _de.Apariencia.Cambio -= AlCambiarLaApariencia;
        _de.Apariencia.HoraCambiada -= AlCambiar;
        _de.Motor.Reloj.MovimientoCambiado -= AlCambiar;
        _de.Motor.AspectoCambiado -= AlCambiar;
        _lienzo.Dispose();
    }
}

/// <summary>El mando de una casa: la casa y su cartel, pulsables a la vez. La madera la pinta la escena; aquí va la letra.</summary>
internal sealed class CasaPulsable : BotonPixel
{
    private readonly Canvas _dentro = new();
    private readonly Border _cartel = new() { ClipToBounds = true };
    private ModeloDeCartel? _modelo;
    private PixelDeAldea _px;
    private bool _elegida, _lisa;

    public CasaPulsable()
    {
        Piezas.ConFoco(this);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        _cartel.Tinta("texto");
        _dentro.Children.Add(_cartel);
        Content = _dentro;
        MouseEnter += (_, _) => EncimaCambiado?.Invoke(true);
        MouseLeave += (_, _) => EncimaCambiado?.Invoke(IsKeyboardFocused);
        GotKeyboardFocus += (_, _) => EncimaCambiado?.Invoke(true);
        LostKeyboardFocus += (_, _) => EncimaCambiado?.Invoke(IsMouseOver);
    }

    public event Action<bool>? EncimaCambiado;

    public ModeloDeCartel? Modelo => _modelo;

    /// <summary>En la ladera, en DIP.</summary>
    public Point Centro => new(Canvas.GetLeft(this) + Width / 2, Canvas.GetTop(this) + Height / 2);

    internal Border Cartel => _cartel;

    /// <summary>Con contraste alto, la letra va sobre un fondo liso.</summary>
    public bool Lisa
    {
        get => _lisa;
        set
        {
            _lisa = value;
            if (value) _cartel.ConPincel(Border.BackgroundProperty, "tarjeta-fondo");
            else _cartel.ClearValue(Border.BackgroundProperty);
        }
    }

    public bool Elegida
    {
        get => _elegida;
        set
        {
            if (_elegida == value) return;
            _elegida = value;
            AutomationProperties.SetItemStatus(this, value ? T.Aldea_FichaAbierta : "");
        }
    }

    public void Colocar(Parcela k, int cumbre, PixelDeAldea px)
    {
        var (t, p) = (k.Cartel, px.Arte);
        int x0 = Math.Min(t.X, k.CasaX - 3), y0 = Math.Min(t.Y, cumbre), x1 = Math.Max(t.X + t.W, k.CasaX + k.CasaW + 3), y1 = Math.Max(t.Y + t.H, k.G);
        Canvas.SetLeft(this, x0 * p);
        Canvas.SetTop(this, y0 * p);
        (Width, Height) = ((x1 - x0) * p, (y1 - y0) * p);
        Canvas.SetLeft(_cartel, (t.X - x0) * p);
        Canvas.SetTop(_cartel, (t.Y - y0) * p);
        (_cartel.Width, _cartel.Height) = (t.W * p, t.H * p);
    }

    public void Poner(ModeloDeCartel m, PixelDeAldea px)
    {
        if (px == _px && m.Equals(_modelo)) return;
        (_modelo, _px) = (m, px);
        _cartel.Child = Piezas.Cartel(m, px);
        AutomationProperties.SetName(this, m.Accesible);
        AutomationProperties.SetHelpText(this, T.Aldea_CasaAyuda);
    }
}

/// <summary>Los colores de la letra sobre la madera de los carteles (<c>.cartel</c> de <c>a-aldea.css</c>).</summary>
internal static class Madera
{
    private static readonly (string Id, uint Claro, uint Oscuro)[] Colores =
    [
        ("texto", 0x2F2015, 0xF8EEDD), ("texto-suave", 0x5A4533, 0xD2C0AB), ("texto-tenue", 0x7A6350, 0xB7A48F),
        ("sesion-trabajando", 0xA8401E, 0xFFA583), ("sesion-antigravity", 0x274FA6, 0xA9C3FF), ("sesion-espera", 0x7A4C00, 0xFFD36B), ("sesion-espera-texto", 0x6A4100, 0xFFE08A),
        ("uso-madera-texto", 0x2F2015, 0xF8EEDD), ("uso-ambar-texto", 0x6E4300, 0xFFCB6B), ("uso-rojo-texto", 0x8E2316, 0xFFA799),
        ("barra-pista", 0xFFF7E4, 0x1C1314), ("barra-borde", 0xA98658, 0x0D0809),
    ];

    private static readonly (string Id, uint Oscuro)[] SoloOscuro = [("uso-madera-alto", 0xC9AC88), ("uso-madera-medio", 0xA98B69), ("uso-madera-bajo", 0x7E644B)];

    public static ResourceDictionary Recursos(Tema tema)
    {
        var r = new ResourceDictionary();
        foreach (var (id, claro, oscuro) in Colores) Poner(id, tema == Tema.Oscuro ? oscuro : claro);
        if (tema == Tema.Oscuro)
            foreach (var (id, oscuro) in SoloOscuro) Poner(id, oscuro);
        return r;

        void Poner(string id, uint c)
        {
            var b = new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c));
            b.Freeze();
            r[NombresDeRecurso.Pincel(id)] = b;
        }
    }
}
