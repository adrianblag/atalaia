using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Motor;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// El contenido del panel (pagina/20-panel.js, <c>panel()</c>): la cabecera con la mascota, las píldoras y el
/// engranaje; la lista de tarjetas con el aviso «hay más abajo»; y el teclado de ESQUEMA §16 (flechas entre filas y
/// dentro de cada fila, Inicio y Fin). Esc es de la ventana. Los tiempos relativos se refrescan al minuto mientras se ve.
/// </summary>
public sealed class VistaPanel : UserControl
{
    private readonly IFuenteDeEstado _estado;
    private readonly AccionesDelPanel _acciones;
    private readonly IAnfitrionDelPanel? _anfitrion;
    private readonly TimeProvider _reloj;
    private readonly TimeZoneInfo? _zona;
    private readonly Fila _cabecera = new();
    private readonly ImagenMuda _mini = new() { ToolTip = "Atalaia" };
    private readonly TextBlock _titulo = Recursos.Texto("Atalaia", "titulo");
    private readonly BotonPixel _pildoraEspera;
    private readonly BotonPixel _pildoraLimite;
    private readonly TextBlock _textoEspera = Recursos.Texto("", "ficha", recortar: false);
    private readonly TextBlock _textoLimite = Recursos.Texto("", "ficha", recortar: false);
    private readonly BotonPixel _engranaje, _expandir;
    private readonly ScrollViewer _desplazamiento;
    private readonly ScrollViewer _desplazamientoVista;
    private readonly VistaAjustes? _ajustes;
    private readonly VistaPrimerosPasos? _primeros;
    private readonly VistaAlgoVaMal? _mal;
    private readonly VistaMascotas? _mascotas;
    private readonly AlmacenDeAjustes? _almacen;
    private readonly EntornoDeAjustes _entorno;
    private readonly PasosDeCuenta _pasos;
    private readonly AvisoDeFallo _fallo;
    private readonly AvisoDeCierre _cierre;
    private readonly AvisoDeMascota? _nueva;
    private readonly TarjetaSinCuentas _sinCuentas;
    private bool _primerosDesdeAjustes, _ajustesDesdePrimeros, _mascotasDesdeAjustes;
    // De dónde se abrió «Algo va mal» (null, de las tarjetas), y si se ha dejado o solo se ha ocultado el panel.
    private object? _malDesde;
    private bool _malSigue;
    private Action? _alCerrarLaVista;
    private readonly Pila _lista = new();
    private readonly Grid _pista = new();
    private readonly Grid _contenido = new();
    private readonly DispatcherTimer _minuto;
    private readonly Dictionary<string, TarjetaDeCuenta> _tarjetas = new(StringComparer.Ordinal);
    private IArteVivo? _arteMini;
    private IDisposable? _miniMostrado;

    /// <param name="ajustes">Los ajustes guardados: sin ellos, no hay vista de Ajustes y los menús no la ofrecen.</param>
    /// <param name="entorno">Lo que Ajustes enseña y no se guarda (cuentas descubiertas, atajo ocupado…).</param>
    public VistaPanel(IFuenteDeEstado estado, AccionesDelPanel acciones, IArteDelPanel arte, Contrato contrato,
        IAnfitrionDelPanel? anfitrion = null, AlmacenDeAjustes? ajustes = null, EntornoDeAjustes? entorno = null,
        TimeProvider? reloj = null, TimeZoneInfo? zona = null)
    {
        _estado = estado;
        _acciones = acciones;
        _anfitrion = anfitrion;
        _reloj = reloj ?? TimeProvider.System;
        _zona = zona;
        _entorno = entorno ?? new EntornoDeAjustes();
        _pasos = new PasosDeCuenta(acciones, anfitrion is null ? null : AbrirInicioDeSesion, ajustes is null ? null : () => AbrirAjustes());
        _fallo = new AvisoDeFallo(acciones);
        _fallo.Margen("lista-relleno", null, "lista-relleno", "lista-relleno-abajo");
        _cierre = new AvisoDeCierre(acciones);
        _cierre.Margen("lista-relleno", null, "lista-relleno", "lista-relleno-abajo");
        _sinCuentas = new TarjetaSinCuentas(_pasos);
        ContextoDeVista.SetArte(this, arte);
        ContextoDeVista.SetContrato(this, contrato);
        Focusable = false;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        this.ConPincel(BackgroundProperty, "panel-fondo").Tinta("texto").Fuente("texto");
        AutomationProperties.SetName(this, "Atalaia");

        // Cabecera: la mascota, título (sin píldoras), píldoras, hueco, «Expandir» y engranaje.
        // Crece si la mascota, con su gorro, no cabe (a 125 % y a 175 %, 41 y 39 DIP)
        _cabecera.ConMedida(MinHeightProperty, "cabecera-alto").ConMedida(Fila.HuecoProperty, "cabecera-hueco");
        _cabecera.Margen("cabecera-relleno-izquierda", null, "cabecera-relleno-derecha");
        _pildoraEspera = Botones.Pildora(Botones.GlifoYTexto("espera", _textoEspera, "pildora-hueco"), limite: false);
        _pildoraEspera.ToolTip = T.Panel_IrALaEspera;
        _pildoraEspera.Click += (_, _) => Enfocar(_tarjetas.Values.Select(t => t.SesionQueEspera).FirstOrDefault(s => s is not null));
        _pildoraLimite = Botones.Pildora(Botones.GlifoYTexto("ficha-limite", _textoLimite, "pildora-hueco"), limite: true);
        _pildoraLimite.ToolTip = T.Panel_IrAlLimite;
        _pildoraLimite.Click += (_, _) => Enfocar(_tarjetas.Values.FirstOrDefault(t => t.Modelo?.Ficha == FichaDeTarjeta.Limite || t.Modelo?.Cuenta.Limite is not null)?.Nombre);
        _engranaje = Botones.Icono(Botones.Glifo("engranaje"), T.Panel_Ajustes);
        _engranaje.Click += (_, _) => AbrirMenuDelEngranaje();
        _expandir = Botones.Icono(Botones.Glifo("expandir"), T.Panel_ExpandirAyuda);
        AutomationProperties.SetName(_expandir, T.Panel_Expandir);
        _expandir.Click += (_, _) => _acciones.AbrirVentanaGrande?.Invoke();
        _expandir.Visibility = acciones.AbrirVentanaGrande is null ? Visibility.Collapsed : Visibility.Visible;
        var hueco = new FrameworkElement();
        Fila.SetEstirar(hueco, true);
        _cabecera.Children.Add(_mini);
        _cabecera.Children.Add(_titulo);
        _cabecera.Children.Add(_pildoraEspera);
        _cabecera.Children.Add(_pildoraLimite);
        _cabecera.Children.Add(hueco);
        // Los dos botones, juntos: el hueco de la cabecera es para lo demás
        _cabecera.Children.Add(new Fila { Children = { _expandir, _engranaje } });

        // Lista: tarjetas con su hueco; la columna de etiquetas de uso es la misma en todas.
        _lista.ConMedida(Pila.HuecoProperty, "tarjeta-hueco");
        _lista.Margen("lista-relleno", null, "lista-relleno", "lista-relleno-abajo");
        Grid.SetIsSharedSizeScope(_lista, true);
        _desplazamiento = new ScrollViewer
        {
            Content = _lista,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            PanningMode = PanningMode.VerticalOnly,
        };
        _desplazamiento.ScrollChanged += (_, _) => PonerPista();

        // Ajustes va en lugar de la lista (panel.mostrar() de la página), con su propio desplazamiento y el mismo relleno.
        // Primeros pasos va en el mismo sitio, desde Ajustes o sola la primera vez.
        _almacen = ajustes;
        if (ajustes is not null)
        {
            _mascotas = new VistaMascotas(ajustes, contrato, VolverDeAjustes, () => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_reloj.GetUtcNow(), _zona ?? TimeZoneInfo.Local).DateTime));
            _mascotas.Margen("lista-relleno", null, "lista-relleno", "lista-relleno-abajo");
            _nueva = new AvisoDeMascota(ajustes, AbrirMascotas, NoPerderElFoco);
            _nueva.Margen("lista-relleno", null, "lista-relleno", "lista-relleno-abajo");
            _ajustes = new VistaAjustes(ajustes, _entorno, acciones, VolverDeAjustes, _pasos, AbrirCuentaNueva, AbrirPrimerosPasos, _mascotas, AbrirMascotas);
            _ajustes.Margen("lista-relleno", null, "lista-relleno", "lista-relleno-abajo");
            _ajustes.GrabandoCambiado += (_, si) => GrabandoAtajo?.Invoke(this, si);
            _primeros = new VistaPrimerosPasos(ajustes, _entorno, acciones, VolverDePrimerosPasos, _pasos, AbrirCuentaNueva, ElegirAtajo);
            _primeros.Margen("lista-relleno", null, "lista-relleno", "lista-relleno-abajo");
            if (acciones.Informe is { } informe)
            {
                _mal = new VistaAlgoVaMal(informe, ajustes, anfitrion, VolverDeAjustes, () =>
                {
                    acciones.AbrirPanel?.Invoke();
                    AbrirAlgoVaMal();
                });
                _mal.Margen("lista-relleno", null, "lista-relleno", "lista-relleno-abajo");
            }
        }
        _desplazamientoVista = new ScrollViewer
        {
            Content = _ajustes,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            PanningMode = PanningMode.VerticalOnly,
            Visibility = Visibility.Collapsed,
        };
        _desplazamientoVista.ScrollChanged += (_, _) => PonerPista();

        // «Hay más abajo»: una franja con la raya de arriba y «›» hacia abajo; un clic baja tres cuartos.
        var raya = new Border { VerticalAlignment = VerticalAlignment.Top };
        raya.ConPincel(Border.BackgroundProperty, "tarjeta-marco").ConPixel(HeightProperty, "raya");
        var chevron = new GlifoPixel("chevron");
        _pista.Children.Add(raya);
        _pista.Children.Add(chevron);
        _pista.VerticalAlignment = VerticalAlignment.Bottom;
        _pista.Cursor = Cursors.Hand;
        _pista.ToolTip = T.Panel_HayMas;
        _pista.ConPincel(Grid.BackgroundProperty, "panel-fondo").ConMedida(HeightProperty, "pista-alto").Tinta("texto-tenue");
        _pista.MouseEnter += (_, _) => _pista.Tinta("texto");
        _pista.MouseLeave += (_, _) => _pista.Tinta("texto-tenue");
        _pista.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            var s = Desplazable;
            s.ScrollToVerticalOffset(s.VerticalOffset + s.ViewportHeight * 0.75);
        };
        _contenido.Children.Add(_desplazamiento);
        _contenido.Children.Add(_desplazamientoVista);
        _contenido.Children.Add(_pista);

        var raiz = new Grid();
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var avisos = new Pila { Children = { _cierre, _fallo } };
        if (_nueva is not null) avisos.Children.Insert(1, _nueva);
        Grid.SetRow(avisos, 1);
        Grid.SetRow(_contenido, 2);
        raiz.Children.Add(_cabecera);
        raiz.Children.Add(avisos);
        raiz.Children.Add(_contenido);
        Content = raiz;

        _minuto = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
        _minuto.Tick += (_, _) => { Refrescar(); ProgramarMinuto(); };
        _estado.Cambio += (_, _) =>
        {
            Refrescar();
            CajaDeInicio?.Actualizar();
        };
        _entorno.Cambio += (_, _) => CajaDeInicio?.Actualizar();
        if (_anfitrion is not null)
        {
            _anfitrion.Ocultado += (_, _) =>
            {
                _alCerrarLaVista = null;
                _fallo.Poner(null);
            };
            _anfitrion.AltoMaximoCambiado += (_, _) => MaxHeight = _anfitrion.AltoMaximo;
            _anfitrion.Mostrado += (_, _) => AlMostrar();
            MaxHeight = _anfitrion.AltoMaximo;
        }
        IsVisibleChanged += (_, _) => { if (IsVisible) { Refrescar(); ProgramarMinuto(); } else _minuto.Stop(); };
        Loaded += (_, _) => PonerMini();
        Unloaded += (_, _) => SoltarMini();
        PreviewKeyDown += AlPulsarTecla;
        Refrescar();
    }

    /// <summary>El menú del engranaje o de un «⋯», mientras está abierto.</summary>
    public MenuAbierto? MenuActual { get; private set; }

    /// <summary>La vista de Ajustes (null sin almacén de ajustes).</summary>
    public VistaAjustes? Ajustes => _ajustes;

    /// <summary>Si se ve Ajustes en lugar de las tarjetas.</summary>
    public bool AjustesAbiertos => VistaAbierta && ReferenceEquals(_desplazamientoVista.Content, _ajustes);

    /// <summary>Si se ven los primeros pasos en lugar de las tarjetas.</summary>
    public bool PrimerosPasosAbiertos => VistaAbierta && ReferenceEquals(_desplazamientoVista.Content, _primeros);

    /// <summary>La vista de primeros pasos (null sin almacén de ajustes).</summary>
    internal VistaPrimerosPasos? PrimerosPasos => _primeros;

    /// <summary>«Algo va mal» (null si no se ofrece).</summary>
    internal VistaAlgoVaMal? AlgoVaMal => _mal;

    /// <summary>La pantalla de las mascotas, para las pruebas.</summary>
    internal VistaMascotas? Mascotas => _mascotas;

    public bool MascotasAbiertas => VistaAbierta && ReferenceEquals(_desplazamientoVista.Content, _mascotas);

    /// <summary>El aviso de que hay mascota nueva, para las pruebas.</summary>
    internal AvisoDeMascota? MascotaNueva => _nueva;

    /// <summary>Si se ve «Algo va mal» en lugar de las tarjetas.</summary>
    public bool AlgoVaMalAbierto => VistaAbierta && ReferenceEquals(_desplazamientoVista.Content, _mal);

    // Si se ve una vista (Ajustes, primeros pasos o «Algo va mal») en lugar de las tarjetas.
    private bool VistaAbierta => _desplazamientoVista.Visibility == Visibility.Visible;

    /// <summary>
    /// Empieza (true) o acaba la grabación de un atajo nuevo en Ajustes: mientras dura, la bandeja suelta el atajo para que
    /// la combinación llegue a la vista.
    /// </summary>
    public event EventHandler<bool>? GrabandoAtajo;

    /// <summary>
    /// Enseña Ajustes en lugar de las tarjetas (el menú del icono, el engranaje, «Ajustes de la cuenta»), con la cuenta
    /// dada desplegada y el foco en ella, o en volver. Esc o volver devuelven las tarjetas.
    /// </summary>
    public void AbrirAjustes(string? cuenta = null)
    {
        if (_ajustes is null) return;
        if (!AjustesAbiertos)
        {
            _ajustesDesdePrimeros = PrimerosPasosAbiertos;
            AbrirVista();
            _desplazamientoVista.Content = _ajustes;
            _desplazamientoVista.ScrollToTop();
        }
        _ajustes.Mostrar(cuenta);
        Dispatcher.BeginInvoke(PonerPista, DispatcherPriority.Loaded);
    }

    // La vista va en lugar de la lista; el anfitrión la cierra con Esc, volver o al ocultarse el panel.
    private void AbrirVista()
    {
        if (VistaAbierta) return;
        _desplazamiento.Visibility = Visibility.Collapsed;
        _desplazamientoVista.Visibility = Visibility.Visible;
        _nueva?.Mirar(conLasTarjetas: false);
        _anfitrion?.AbrirVista(CerrarVista);
    }

    // Lo llama el anfitrión (Esc, volver, al ocultarse el panel), que luego devuelve el foco. Lo que viene detrás espera un
    // turno: si es que el panel se oculta, Ocultado lo borra antes, y los primeros pasos siguen donde estaban.
    private void CerrarVista()
    {
        if (!VistaAbierta) return;
        if (AlgoVaMalAbierto) _alCerrarLaVista = DejarAlgoVaMal;
        else if (MascotasAbiertas) _alCerrarLaVista = _mascotasDesdeAjustes ? DejarMascotas : null;
        else
        {
            _alCerrarLaVista = PrimerosPasosAbiertos ? AcabarPrimerosPasos : _ajustesDesdePrimeros ? AbrirPrimerosPasos : null;
            _ajustesDesdePrimeros = false;
        }
        Dispatcher.BeginInvoke(() =>
        {
            var sigue = _alCerrarLaVista;
            _alCerrarLaVista = null;
            if (sigue is null) NoPerderElFoco();
            else sigue();
        }, DispatcherPriority.Normal);
        _ajustes?.AlCerrar();
        _desplazamientoVista.Content = _ajustes;
        _desplazamientoVista.Visibility = Visibility.Collapsed;
        _desplazamiento.Visibility = Visibility.Visible;
        _nueva?.Mirar(conLasTarjetas: true);
        Dispatcher.BeginInvoke(PonerPista, DispatcherPriority.Loaded);
    }

    // Lo que tenía el foco ya no se ve (el aviso de la mascota): a la primera tarjeta, que sin foco no van las flechas.
    private void NoPerderElFoco()
    {
        if (!IsVisible || VistaAbierta || Keyboard.FocusedElement is UIElement { IsVisible: true } and not Window) return;
        Navegacion.Enfocar(Tarjetas.FirstOrDefault()?.Nombre ?? _engranaje, EntradaReciente.EsTeclado);
    }

    private void VolverDeAjustes()
    {
        if (_anfitrion?.Volver() != true) CerrarVista();
    }

    /// <summary>Los primeros pasos están empezados y sin acabar, aunque ahora no se vean: al abrir el panel siguen.</summary>
    public bool PrimerosPasosAMedias { get; private set; }

    /// <summary>
    /// Enseña los primeros pasos en lugar de las tarjetas o de Ajustes («Ver los primeros pasos»), desde donde se quedaron.
    /// Al acabar vuelve a donde estaba.
    /// </summary>
    public void AbrirPrimerosPasos()
    {
        if (_primeros is null || PrimerosPasosAbiertos) return;
        _primerosDesdeAjustes = AjustesAbiertos && !_ajustesDesdePrimeros;
        _ajustesDesdePrimeros = false;
        if (AjustesAbiertos) _ajustes?.AlCerrar();
        AbrirVista();
        PrimerosPasosAMedias = true;
        _desplazamientoVista.Content = _primeros;
        _desplazamientoVista.ScrollToTop();
        _primeros.Mostrar();
        Dispatcher.BeginInvoke(PonerPista, DispatcherPriority.Loaded);
    }

    // Solo así quedan vistos y no vuelven a salir solos: con Listo, Saltar o Esc, no porque el panel se oculte.
    private void AcabarPrimerosPasos()
    {
        PrimerosPasosAMedias = false;
        _primeros?.Reiniciar();
        if (_almacen is { Actuales.General.PrimerosPasos: false } almacen)
            almacen.Cambiar(a => a with { General = a.General with { PrimerosPasos = true, MascotaVista = true } });
    }

    // Elegir otro atajo en los primeros pasos: Ajustes, ya grabando; al volver, siguen los pasos.
    private void ElegirAtajo()
    {
        AbrirAjustes();
        _ajustes?.GrabarAtajo();
    }

    // Saltar, Listo o Esc: a Ajustes (con el foco en «Ver los primeros pasos») si vino de allí; si no, a las tarjetas.
    private void VolverDePrimerosPasos()
    {
        if (!PrimerosPasosAbiertos) return;
        AcabarPrimerosPasos();
        if (!_primerosDesdeAjustes || _ajustes is null)
        {
            VolverDeAjustes();
            return;
        }
        _desplazamientoVista.Content = _ajustes;
        _ajustes.MostrarPrimeros();
        Dispatcher.BeginInvoke(PonerPista, DispatcherPriority.Loaded);
    }

    /// <summary>Enseña las mascotas en lugar de Ajustes o de las tarjetas (el aviso de la nueva). Al salir vuelve a donde estaba.</summary>
    public void AbrirMascotas()
    {
        if (_mascotas is null || MascotasAbiertas) return;
        _mascotasDesdeAjustes = AjustesAbiertos;
        if (AjustesAbiertos) _ajustes?.AlCerrar();
        AbrirVista();
        _desplazamientoVista.Content = _mascotas;
        _desplazamientoVista.ScrollToTop();
        _mascotas.Mostrar();
        Dispatcher.BeginInvoke(PonerPista, DispatcherPriority.Loaded);
    }

    private void DejarMascotas()
    {
        var desdePrimeros = _ajustesDesdePrimeros;
        AbrirAjustes();
        _ajustesDesdePrimeros = desdePrimeros;
        _ajustes?.MostrarMascota();
    }

    /// <summary>
    /// Enseña «Algo va mal» en lugar de lo que se vea, con el texto del fallo puesto o donde se quedó. Al salir vuelve a donde
    /// estaba; si lo que pasa es que el panel se oculta, al abrirlo sigue.
    /// </summary>
    public void AbrirAlgoVaMal(string? texto = null)
    {
        if (_mal is null) return;
        if (!AlgoVaMalAbierto)
        {
            if (VistaAbierta || !_malSigue) _malDesde = VistaAbierta ? _desplazamientoVista.Content : null;
            if (AjustesAbiertos) _ajustes?.AlCerrar();
            AbrirVista();
            _malSigue = true;
            _desplazamientoVista.Content = _mal;
            _desplazamientoVista.ScrollToTop();
        }
        _mal.Mostrar(texto);
        Dispatcher.BeginInvoke(PonerPista, DispatcherPriority.Loaded);
    }

    /// <summary>Puede que sea otro día, y con él otra época: al día los gorros de lo que se ve en Ajustes.</summary>
    public void MirarLaEpoca()
    {
        if (AjustesAbiertos) _ajustes?.Refrescar();
        _mascotas?.Pedir();
    }

    // «‹» o Esc: a Ajustes (con el foco en su botón), a los primeros pasos, a las mascotas o a las tarjetas.
    private void DejarAlgoVaMal()
    {
        var (desde, desdePrimeros) = (_malDesde, _ajustesDesdePrimeros);
        (_malDesde, _malSigue) = (null, false);
        _mal?.AlDejarla();
        if (desde is null) return;
        if (ReferenceEquals(desde, _primeros))
        {
            AbrirPrimerosPasos();
            return;
        }
        if (ReferenceEquals(desde, _mascotas))
        {
            var desdeAjustes = _mascotasDesdeAjustes;
            AbrirMascotas();
            _mascotasDesdeAjustes = desdeAjustes;
            return;
        }
        AbrirAjustes();
        _ajustesDesdePrimeros = desdePrimeros;
        _ajustes?.MostrarAlgoVaMal();
    }

    // Lo que se desplaza ahora: la lista o la vista abierta.
    private ScrollViewer Desplazable => VistaAbierta ? _desplazamientoVista : _desplazamiento;

    // El engranaje: Ajustes, Más › terminales y Salir, bajo el botón (40-pantallas.js, menuEngranaje). Con Ajustes ya
    // abierto, su entrada no hace nada (como en la página).
    private void AbrirMenuDelEngranaje()
    {
        if (_anfitrion is null) return;
        var ajustes = _ajustes is null ? null : (Action)(() => { if (!AjustesAbiertos) AbrirAjustes(); });
        MenuActual = MenuAbierto.EnPanel(_anfitrion, _engranaje, EntradasDeMenu.DelEngranaje(_acciones, _estado.Instantanea.Cuentas, ajustes),
            T.Panel_Menu, EntradaReciente.EsTeclado, _engranaje);
    }

    // El «⋯» de una tarjeta (menuCuenta): sus acciones y los ajustes de la cuenta, bajo el botón.
    private void AbrirMenuDeCuenta(TarjetaDeCuenta tarjeta, FrameworkElement ancla)
    {
        if (_anfitrion is null || tarjeta.Modelo is not { } modelo) return;
        var id = modelo.Cuenta.Id;
        var ajustes = _ajustes is null ? null : (Action)(() => AbrirAjustes(id));
        var iniciar = _acciones.IniciarSesionDeUso is null ? null : (Action)(() => AbrirInicioDeSesion(id, ancla));
        // «Cerrar del todo», solo en Claude (Antigravity no escucha el fin de sesión).
        var cerrar = _acciones.CerrarDelTodo is null || modelo.Cuenta.App != AppDeCuenta.Claude ? null : (Action)(() => PedirCierre(modelo.Cuenta, ancla));
        MenuActual = MenuAbierto.EnPanel(_anfitrion, ancla, EntradasDeMenu.DeCuenta(_acciones, modelo, ajustes, iniciar, cerrar),
            Idiomas.Con(T.Panel_AccionesDe, modelo.Cuenta.Nombre), EntradaReciente.EsTeclado, ancla as BotonPixel);
    }

    /// <summary>La confirmación de «Cerrar del todo» abierta (para las pruebas), o null.</summary>
    internal CajaDeCierre? CajaDeCierre { get; private set; }

    /// <summary>
    /// «Cerrar del todo»: si hay sesiones trabajando o esperándote, primero la confirmación bajo <paramref name="ancla"/>
    /// (la app se cerrará sin preguntar); si no, ya.
    /// </summary>
    internal void PedirCierre(Cuenta c, FrameworkElement ancla)
    {
        if (_acciones.CerrarDelTodo is not { } cerrar) return;
        var medias = CajaDeCierre.AMedias(c);
        if (medias.Count == 0 || _anfitrion is null) cerrar(c);
        else CajaDeCierre = CajaDeCierre.Abrir(_anfitrion, ancla, c, medias, () => cerrar(c));
    }

    /// <summary>La caja «Añadir otra cuenta de Claude» abierta (para las pruebas), o null.</summary>
    internal CajaDeCuentaNueva? CajaDeCuentaNueva { get; private set; }

    /// <summary>Abre «Añadir otra cuenta de Claude» bajo <paramref name="ancla"/> (Ajustes o los primeros pasos).</summary>
    internal void AbrirCuentaNueva(FrameworkElement ancla)
    {
        if (_anfitrion is null || _acciones.AnadirCuenta is not { } crear) return;
        CajaDeCuentaNueva = CajaDeCuentaNueva.Abrir(_anfitrion, ancla, crear);
    }

    /// <summary>La caja del permiso para leer el uso abierta (para las pruebas), o null.</summary>
    internal CajaDeInicioDeSesion? CajaDeInicio { get; private set; }

    /// <summary>Abre el permiso para leer el uso de una cuenta bajo <paramref name="ancla"/> (la tarjeta, su «⋯», Ajustes o los primeros pasos).</summary>
    internal void AbrirInicioDeSesion(string id, FrameworkElement ancla)
    {
        if (_anfitrion is null || _acciones.IniciarSesionDeUso is null) return;
        CajaDeInicio = CajaDeInicioDeSesion.Abrir(_anfitrion, ancla, id, _acciones, Buscar);

        // De la tarjeta o, si está oculta, de su ficha.
        (Cuenta, PreparacionDeCuenta)? Buscar(string cuenta) =>
            _estado.Instantanea.Cuentas.FirstOrDefault(c => c.Id == cuenta) is { } c ? (c, c.Preparacion)
            : _entorno.Cuentas.FirstOrDefault(f => f.Id == cuenta) is { } f ? (PasosDeCuenta.CuentaDe(f), f.Preparacion)
            : null;
    }

    /// <summary>Lo mismo, bajo la tarjeta de la cuenta: se ha pedido desde la aldea, con el panel recién abierto.</summary>
    public void DarPermiso(string id)
    {
        if (VistaAbierta && _anfitrion?.Volver() != true) CerrarVista();
        // Lo ha pedido él: los primeros pasos esperan a la próxima.
        _alCerrarLaVista = null;
        Refrescar();
        // Con las tarjetas ya colocadas: la caja va bajo la suya.
        Dispatcher.BeginInvoke(() =>
        {
            if (!IsVisible) return;
            var tarjeta = Tarjetas.FirstOrDefault(t => t.Modelo?.Cuenta.Id == id);
            tarjeta?.BringIntoView();
            UpdateLayout();
            AbrirInicioDeSesion(id, tarjeta?.Filas.LastOrDefault()?.LastOrDefault() ?? (FrameworkElement)_engranaje);
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Avisa, encima de lo que se vea, de que algo no se ha podido abrir. Dura hasta que se cierre el panel.</summary>
    public void Avisar(FalloDeApertura fallo)
    {
        _fallo.Poner(fallo);
        if (IsKeyboardFocusWithin && _fallo.Botones.FirstOrDefault() is { } b) Enfocar(b);
    }

    /// <summary>El aviso de lo que no se ha podido abrir y la tarjeta de sin cuentas, para las pruebas.</summary>
    internal (AvisoDeFallo Fallo, TarjetaSinCuentas SinCuentas) Avisos => (_fallo, _sinCuentas);

    /// <summary>El aviso de que Atalaia se cerró por un fallo, para las pruebas.</summary>
    internal AvisoDeCierre Cierre => _cierre;

    /// <summary>Las tarjetas a la vista, en orden.</summary>
    public IEnumerable<TarjetaDeCuenta> Tarjetas => _lista.Children.OfType<TarjetaDeCuenta>();

    /// <summary>El engranaje (los menús se anclan a él y el foco vuelve a él).</summary>
    public Control Engranaje => _engranaje;

    /// <summary>«Expandir»: abre la ventana grande.</summary>
    public Control Expandir => _expandir;

    /// <summary>Si la lista tiene más abajo de lo que se ve (y por eso se enseña la franja).</summary>
    public bool HayMasAbajo => _pista.Visibility == Visibility.Visible;

    /// <summary>Rehace los modelos con la instantánea de ahora; cada tarjeta se rehace solo si cambia lo que enseña.</summary>
    public void Refrescar()
    {
        _cierre.Mirar();
        var ahora = _reloj.GetUtcNow();
        var cuentas = _estado.Instantanea.Cuentas;
        var vistas = new HashSet<string>(StringComparer.Ordinal);
        var orden = new List<TarjetaDeCuenta>(cuentas.Length);
        foreach (var c in cuentas)
        {
            // La del equipo, leída cada vez: puede cambiar con la app abierta (un viaje).
            var modelo = ModeloDeTarjeta.De(c, ahora, _zona ?? TimeZoneInfo.Local);
            if (_tarjetas.TryGetValue(c.Id, out var t)) t.Actualizar(modelo);
            else
            {
                t = new TarjetaDeCuenta(modelo, _acciones, AbrirMenuDeCuenta, _pasos, _ajustes is null ? null : id => AbrirAjustes(id));
                _tarjetas[c.Id] = t;
            }
            vistas.Add(c.Id);
            orden.Add(t);
        }
        foreach (var id in _tarjetas.Keys.Where(id => !vistas.Contains(id)).ToList()) _tarjetas.Remove(id);
        var lista = new List<UIElement>(orden);
        if (EquipoSinCuentas.De(_estado.Instantanea) is { } equipo)
        {
            _sinCuentas.Poner(equipo);
            lista.Insert(0, _sinCuentas);
        }
        if (!lista.SequenceEqual(_lista.Children.Cast<UIElement>()))
        {
            _lista.Children.Clear();
            foreach (var x in lista) _lista.Children.Add(x);
        }

        int espera = cuentas.Sum(c => c.Cuantas(EstadoSesion.Espera)), limite = cuentas.Count(c => c.Limite is not null);
        _textoEspera.Text = Idiomas.Cuantos(espera, T.Panel_TeEsperaUna, T.Panel_TeEsperaVarias);
        _textoLimite.Text = Idiomas.Con(T.Panel_EnElLimite, limite);
        _pildoraEspera.Visibility = espera > 0 ? Visibility.Visible : Visibility.Collapsed;
        _pildoraLimite.Visibility = limite > 0 ? Visibility.Visible : Visibility.Collapsed;
        _titulo.Visibility = espera > 0 || limite > 0 ? Visibility.Collapsed : Visibility.Visible;
        Dispatcher.BeginInvoke(PonerPista, DispatcherPriority.Loaded);
    }

    /// <summary>Al mostrarse el panel: arriba del todo, el foco en la primera tarjeta y el parpadeo de las que esperan.</summary>
    public void AlMostrar()
    {
        _cierre.Mirar();
        _nueva?.Mirar(!VistaAbierta);
        if (_malSigue && !VistaAbierta)
        {
            if (_mal is { AMedias: true })
            {
                AbrirAlgoVaMal();
                return;
            }
            (_malDesde, _malSigue) = (null, false);
        }
        // La primera vez, los primeros pasos; y si se quedaron a medias, por donde iban.
        if ((PrimerosPasosAMedias || _almacen is { Actuales.General.PrimerosPasos: false }) && !VistaAbierta)
        {
            AbrirPrimerosPasos();
            return;
        }
        Refrescar();
        _desplazamiento.ScrollToTop();
        if ((Tarjetas.FirstOrDefault()?.Nombre ?? _sinCuentas.Botones.FirstOrDefault()) is BotonPixel { IsVisible: true } primero)
        {
            primero.Focus();
            primero.MostrarFoco(EntradaReciente.EsTeclado);
        }
        foreach (var t in Tarjetas) t.Parpadear();
    }

    private void PonerPista()
    {
        var s = Desplazable;
        _pista.Visibility = s.ScrollableHeight - s.VerticalOffset > 0.5 ? Visibility.Visible : Visibility.Collapsed;
    }

    // El siguiente minuto en punto (más un poco): «12 min» cambia a la vez que el reloj de Windows.
    private void ProgramarMinuto()
    {
        var ahora = _reloj.GetUtcNow();
        var siguiente = new DateTimeOffset(ahora.Year, ahora.Month, ahora.Day, ahora.Hour, ahora.Minute, 0, ahora.Offset).AddMinutes(1);
        _minuto.Interval = siguiente - ahora + TimeSpan.FromMilliseconds(50);
        _minuto.Start();
    }

    /// <summary>Crea el arte (la mascota y las salas) sin esperar a <c>Loaded</c>: para pintar fuera de pantalla.</summary>
    internal void PrepararArte()
    {
        PonerMini();
        foreach (var t in Tarjetas) t.PonerSala();
    }

    private void PonerMini()
    {
        if (_arteMini is not null || ContextoDeVista.GetArte(this) is not { } arte) return;
        _arteMini = arte.CrearMini(VisualTreeHelper.GetDpi(this).DpiScaleX);
        _miniMostrado = _arteMini.Mostrar(_mini);
    }

    private void SoltarMini()
    {
        _miniMostrado?.Dispose();
        _miniMostrado = null;
        _arteMini?.Dispose();
        _arteMini = null;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        SoltarMini();
        PonerMini();
    }

    private static void Enfocar(Control? c)
    {
        if (c is null) return;
        c.BringIntoView();
        c.Focus();
        if (c is BotonPixel b) b.MostrarFoco(true);
    }

    /// <summary>Las filas del teclado: la cabecera y, por tarjeta, la del nombre, cada sesión y el botón de sesión de uso.</summary>
    internal List<IReadOnlyList<Control>> FilasDeTeclado()
    {
        var filas = new List<IReadOnlyList<Control>>();
        var cabecera = new List<Control>();
        if (_pildoraEspera.IsVisible) cabecera.Add(_pildoraEspera);
        if (_pildoraLimite.IsVisible) cabecera.Add(_pildoraLimite);
        if (_expandir.Visibility == Visibility.Visible) cabecera.Add(_expandir);
        cabecera.Add(_engranaje);
        filas.Add(cabecera);
        if (_cierre.Botones.Count > 0) filas.Add(_cierre.Botones);
        if (_nueva is { Visibility: Visibility.Visible }) filas.Add(_nueva.Botones);
        if (_fallo.Botones.Count > 0) filas.Add(_fallo.Botones);
        // Con Ajustes abierto, la vista lleva su teclado y aquí solo queda la cabecera (filas() de la página).
        if (VistaAbierta) return filas;
        if (_lista.Children.Contains(_sinCuentas) && _sinCuentas.Botones.Count > 0) filas.Add(_sinCuentas.Botones);
        foreach (var t in Tarjetas) filas.AddRange(t.Filas);
        return filas;
    }

    private void AlPulsarTecla(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || Keyboard.FocusedElement is not Control actual) return;
        var filas = FilasDeTeclado();
        var (f, k) = (-1, -1);
        for (var i = 0; i < filas.Count && f < 0; i++)
            for (var j = 0; j < filas[i].Count; j++)
                if (ReferenceEquals(filas[i][j], actual)) { (f, k) = (i, j); break; }
        if (f < 0) return;
        Control? destino = e.Key switch
        {
            Key.Up when f > 0 => Columna(filas[f - 1], k),
            Key.Down when f < filas.Count - 1 => Columna(filas[f + 1], k),
            Key.Left => filas[f][(k - 1 + filas[f].Count) % filas[f].Count],
            Key.Right => filas[f][(k + 1) % filas[f].Count],
            Key.Home when !VistaAbierta => Tarjetas.FirstOrDefault()?.Nombre,
            Key.End when !VistaAbierta => Tarjetas.LastOrDefault()?.Nombre,
            _ => null,
        };
        if (e.Key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Home or Key.End) e.Handled = true;
        if (destino is not null && !ReferenceEquals(destino, actual)) Enfocar(destino);
    }

    // Misma columna si la fila la tiene; si no, la última.
    private static Control Columna(IReadOnlyList<Control> fila, int k) => fila[Math.Min(k, fila.Count - 1)];
}
