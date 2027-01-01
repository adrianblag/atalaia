using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Idioma;
using Atalaia.Mascotas;
using Atalaia.Motor;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// «Mascota», una vista dentro del panel que se abre desde Ajustes: arriba, la torre con la elegida de guardia y, debajo, la
/// galería con todas o el creador del personaje a medida (sus piezas por pestañas). Elegir vale al momento: se guarda y
/// cambian la torre, la cabecera y el icono. El teclado, como en Ajustes: ↑/↓ entre filas, ←/→ dentro de la fila, Inicio y
/// Fin; Esc en el creador vuelve a la galería.
/// </summary>
public sealed class VistaMascotas : UserControl
{
    // Las cajas de los retratos, en píxeles de arte: con sitio para el brazo arriba y el gorro. En el creador, lo que va en la
    // cabeza se ve de cerca (hasta el pecho) y lo demás, entero
    internal static readonly (Tamano Caja, int Centro) Entera = (new(28, 25), 13);
    private static readonly (Tamano Caja, int Centro) DeCreador = (new(20, 25), 9);
    private const int AltoDelMirador = 46, FilasDeCabeza = 18, Adelanto = 7;

    // Las pestañas del creador: qué apartados tiene cada una, con su gama de color
    private static readonly (Func<string> Titulo, (string Apartado, string? Gama)[] Apartados)[] Pestanas =
    [
        (() => T.Creador_Cara, [("skin", "skin"), ("face", null), ("beard", null), ("glasses", null)]),
        (() => T.Creador_Pelo, [("hair", "hair")]),
        (() => T.Creador_Sombrero, [("hat", "hat")]),
        (() => T.Creador_Ropa, [("top", "top"), ("bottom", "bottom")]),
        (() => T.Creador_Accesorio, [("extra", "extra")]),
    ];

    private readonly AlmacenDeAjustes _almacen;
    private readonly Contrato _contrato;
    private readonly Action _volver;
    private readonly Func<DateOnly> _hoy;
    private readonly Dictionary<string, MascotaMontada> _montadas = [];
    private (Personaje Personaje, MascotaMontada Mascota)? _aMedida;
    private (string Elegida, Personaje Personaje, Epoca Epoca) _puesto;
    private readonly TextBlock _titulo = Recursos.Texto("", "nombre");
    private readonly ImagenMuda _imagen = new() { Cursor = Cursors.Hand };
    private readonly FormaEscalonada _marco = new() { Pasos = 1 };
    private readonly TextBlock _nombre = Recursos.Texto("", "nombre", recortar: false);
    private readonly TextBlock _frase = Recursos.Texto("", color: "texto-suave", recortar: false);
    private readonly Pila _quien = new();
    private readonly Pila _cuerpo = new();
    private readonly List<Func<IEnumerable<IReadOnlyList<Control>>>> _filas = [];
    private readonly List<Action> _alDia = [];
    private IMiradorVivo? _mirador;
    private IDisposable? _mostrado;
    private double _anchoDelMirador;
    private Segmentos? _pestanas;
    private bool _creando, _pedido;
    private int _pestana;

    /// <param name="volver">Vuelve a donde estaba (Ajustes o las tarjetas).</param>
    /// <param name="hoy">El día, para saber si es época de gorros.</param>
    public VistaMascotas(AlmacenDeAjustes almacen, Contrato contrato, Action volver, Func<DateOnly> hoy)
    {
        (_almacen, _contrato, _volver, _hoy) = (almacen, contrato, volver, hoy);
        Focusable = false;
        AutomationProperties.SetName(this, T.Mascota_Titulo);
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.None);

        Atras = Botones.Icono(new GlifoPixel("flecha") { Espejo = true }, T.Ajustes_Volver);
        Atras.Click += (_, _) => Salir();
        var cabecera = new Fila { Children = { Atras, _titulo } };
        cabecera.ConMedida(Fila.HuecoProperty, "espaciado-2").ConMedida(MinHeightProperty, "boton-icono").Margen(null, null, null, "espaciado-1");

        // El mirador, con el marco de las habitaciones
        _marco.Child = _imagen;
        _marco.ConPincel(FormaEscalonada.FondoProperty, "escena-marco").ConPixel(FormaEscalonada.EscalonProperty, "escena-marco")
            .ConPixel(FormaEscalonada.RellenoIzquierdoProperty, "escena-marco").ConPixel(FormaEscalonada.RellenoArribaProperty, "escena-marco")
            .ConPixel(FormaEscalonada.RellenoDerechoProperty, "escena-marco").ConPixel(FormaEscalonada.RellenoAbajoProperty, "escena-marco");
        _imagen.MouseLeftButtonUp += (_, _) => _mirador?.Saludar();
        _marco.HorizontalAlignment = HorizontalAlignment.Center;

        _frase.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(_nombre, AutomationLiveSetting.Polite);
        _quien.Children.Add(_nombre);
        _quien.Children.Add(_frase);
        _quien.Margen("espaciado-4", "espaciado-3", "espaciado-4", "espaciado-4");
        _cuerpo.ConMedida(Pila.HuecoProperty, "espaciado-4");
        Content = new Pila { Children = { cabecera, _marco, _quien, _cuerpo } };

        PreviewKeyDown += AlPulsarTecla;
        SizeChanged += (_, e) => { if (e.WidthChanged) PonerMirador(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) PonerMirador(); else SoltarMirador(); };
        _almacen.Cambio += (_, _) => Pedir();
    }

    public BotonPixel Atras { get; }

    /// <summary>Si se ve el creador y no la galería.</summary>
    internal bool Creando => _creando;

    /// <summary>El azar de «Al azar» (en las pruebas, con semilla).</summary>
    internal Random Azar { get; set; } = Random.Shared;

    /// <summary>La elegida ahora: una de <c>mascots.order</c> o <see cref="AjustesGenerales.AMedida"/>.</summary>
    internal string Elegida
    {
        get
        {
            var elegida = _almacen.Actuales.General.Mascota;
            return elegida == AjustesGenerales.AMedida || elegida is not null && _contrato.Mascotas.Orden.Contains(elegida) ? elegida : _contrato.Mascotas.DeSerie;
        }
    }

    internal Personaje Personaje =>
        _contrato.Mascotas.Creador.Ajustar(_almacen.Actuales.General.Personaje ?? _contrato.Mascotas.Creador.DeSerie[Creador.Inicio]);

    /// <summary>La de ahora, para la fila de Ajustes: cómo se pinta, con qué gorro y cómo se llama.</summary>
    internal (MascotaMontada Mascota, string? Epoca, string Nombre) Puesta => (Ahora, Gorros, Textos.Nombre(Elegida));

    /// <summary>Se abre la vista: la galería, con el foco en volver.</summary>
    public void Mostrar()
    {
        _creando = false;
        if (!_almacen.Actuales.General.MascotaVista) _almacen.Cambiar(a => a with { General = a.General with { MascotaVista = true } });
        Pintar();
        Dispatcher.BeginInvoke(() => Navegacion.Enfocar(Atras, EntradaReciente.EsTeclado), DispatcherPriority.Loaded);
    }

    private void Salir()
    {
        if (_creando) IrA(creador: false);
        else _volver();
    }

    private void IrA(bool creador)
    {
        _creando = creador;
        Pintar();
        (Parent as ScrollViewer)?.ScrollToTop();
        var destino = creador ? _pestanas!.BotonElegido! : Casillas.First(c => c.Elegida);
        Dispatcher.BeginInvoke(() => { if (IsVisible) Navegacion.Enfocar(destino, EntradaReciente.EsTeclado); }, DispatcherPriority.Loaded);
    }

    /// <summary>Han cambiado los ajustes (aquí o en otra ventana) o el día: se pone al día en su sitio, si algo es otro.</summary>
    internal void Pedir()
    {
        if (_pedido) return;
        _pedido = true;
        Dispatcher.BeginInvoke(() =>
        {
            _pedido = false;
            if (IsVisible && _puesto != (Elegida, Personaje, Epoca)) Refrescar();
        }, DispatcherPriority.Background);
    }

    private void Refrescar()
    {
        _puesto = (Elegida, Personaje, Epoca);
        foreach (var poner in _alDia) poner();
        _mirador?.Poner(Ahora, EpocaDelMirador, _creando);
    }

    // ───── Quién hace la guardia ─────

    private Epoca Epoca => _almacen.Actuales.General.Temporada ? Epocas.De(_hoy()) : Epoca.Verano;

    private string? Gorros => Epoca.ConGorros(_contrato);

    // En el creador va sin el gorro de la época, que taparía el sombrero que se está eligiendo; la nieve se queda
    private Epoca EpocaDelMirador => _creando && Epoca == Epoca.Navidad ? Epoca.Invierno : Epoca;

    private MascotaMontada Ahora => Elegida == AjustesGenerales.AMedida ? AMedida : De(Elegida);

    // El personaje de ahora: el mismo objeto mientras no cambie, para no volver a pintarlo
    private MascotaMontada AMedida
    {
        get
        {
            var p = Personaje;
            if (_aMedida is not { } a || a.Personaje != p) _aMedida = a = (p, Montar(p));
            return a.Mascota;
        }
    }

    private MascotaMontada De(string id)
    {
        if (!_montadas.TryGetValue(id, out var m)) _montadas.Add(id, m = Taller.Elegir(_contrato, id));
        return m;
    }

    private MascotaMontada Montar(Personaje p) => Taller.Elegir(_contrato, AjustesGenerales.AMedida, p);

    /// <summary>Elige una de la galería; con la de a medida, se abre el creador.</summary>
    internal void Elegir(string id)
    {
        var medida = id == AjustesGenerales.AMedida;
        var personaje = Personaje;
        // La oficial se guarda como «ninguna»: es la de fábrica
        _almacen.Cambiar(a => a with
        {
            General = a.General with { Mascota = id == _contrato.Mascotas.DeSerie ? null : id, Personaje = medida ? personaje : a.General.Personaje },
        });
        Refrescar();
        _mirador?.Saludar();
        if (medida) IrA(creador: true);
    }

    private void Cambiar(Personaje p)
    {
        _almacen.Cambiar(a => a with { General = a.General with { Mascota = AjustesGenerales.AMedida, Personaje = p } });
        Refrescar();
    }

    /// <summary>Uno cualquiera: lo que no lleva casi todo el mundo (sombrero, barba, gafas, accesorio) sale la mitad de las veces.</summary>
    internal void AlAzar()
    {
        var B = _contrato.Mascotas.Creador;
        var p = Personaje;
        foreach (var apartado in Personaje.Apartados)
        {
            var orden = B.Apartados[apartado].Orden;
            var poco = apartado is "hat" or "beard" or "glasses" or "extra";
            p = p.Con(apartado, poco && Azar.Next(2) == 0 ? orden[0] : orden[Azar.Next(orden.Length)]);
        }
        foreach (var gama in Personaje.Gamas) p = p.ConColor(gama, B.OrdenDeColores[gama][Azar.Next(B.OrdenDeColores[gama].Length)]);
        Cambiar(p);
        _mirador?.Saludar();
    }

    // ───── El mirador ─────

    private void PonerMirador()
    {
        if (!IsVisible || ActualWidth <= 0 || ContextoDeVista.GetArte(this) is not { } arte) return;
        var ancho = ActualWidth - 2 * Recursos.BuscarPixel(this, "escena-marco");
        if (_mirador is not null && ancho == _anchoDelMirador) return;
        SoltarMirador();
        _anchoDelMirador = ancho;
        var quien = Ahora;
        _mirador = arte.CrearMirador(VisualTreeHelper.GetDpi(this).DpiScaleX, ancho, AltoDelMirador, quien, EpocaDelMirador);
        _mirador.Poner(quien, EpocaDelMirador, _creando);
        _mostrado = _mirador.Mostrar(_imagen);
    }

    private void SoltarMirador()
    {
        _mostrado?.Dispose();
        _mirador?.Dispose();
        (_mostrado, _mirador) = (null, null);
    }

    protected override void OnDpiChanged(DpiScale antes, DpiScale ahora)
    {
        base.OnDpiChanged(antes, ahora);
        SoltarMirador();
        PonerMirador();
    }

    // ───── Lo de debajo ─────

    private void Pintar()
    {
        _cuerpo.Children.Clear();
        _filas.Clear();
        _alDia.Clear();
        _titulo.Text = _creando ? T.Creador_Titulo : T.Mascota_Titulo;
        _quien.Visibility = _creando ? Visibility.Collapsed : Visibility.Visible;
        _cuerpo.Margen(null, _creando ? "espaciado-4" : null);
        if (_creando) PintarCreador();
        else PintarGaleria();
        Refrescar();
    }

    /// <summary>Las casillas a la vista.</summary>
    internal IEnumerable<Casilla> Casillas => _filas.SelectMany(f => f()).SelectMany(f => f).OfType<Casilla>();

    private void PintarGaleria()
    {
        string[] todas = [.. _contrato.Mascotas.Orden, AjustesGenerales.AMedida];
        var cuadricula = new Cuadricula { Maximo = 5 };
        cuadricula.ConMedida(Cuadricula.HuecoProperty, "espaciado-2");
        for (var i = 0; i < todas.Length; i++)
        {
            var id = todas[i];
            var nombre = Nombre(id);
            var retrato = new RetratoDeMascota(Entera.Caja, Entera.Centro);
            var texto = Recursos.Texto(nombre, "ficha", recortar: false);
            texto.HorizontalAlignment = HorizontalAlignment.Center;
            var dentro = new Pila { Children = { retrato, texto } };
            dentro.ConMedida(Pila.HuecoProperty, "espaciado-1");
            var c = new Casilla(nombre) { Content = dentro, Tag = id, Indice = i, Total = todas.Length };
            c.Relleno("espaciado-1", "espaciado-3", "espaciado-1", "espaciado-2");
            AutomationProperties.SetHelpText(c, Textos.Frase(id));
            c.Click += (_, _) => Elegir(id);
            // Con el ratón encima o el foco, saluda
            void Retratar() => retrato.Poner(id == AjustesGenerales.AMedida ? AMedida : De(id), Gorros,
                c.IsMouseOver || c.FocoVisible ? PoseDeMascota.BrazoArriba : PoseDeMascota.Base);
            c.EstadoCambiado += (_, _) => Retratar();
            c.FocoVisibleCambiado += (_, _) => Retratar();
            cuadricula.Children.Add(c);
            _alDia.Add(() =>
            {
                c.Poner(Elegida == id);
                Retratar();
            });
        }
        _cuerpo.Children.Add(cuadricula);
        _filas.Add(() => cuadricula.Filas);
        _alDia.Add(() =>
        {
            _nombre.Text = Nombre(Elegida);
            _frase.Text = Textos.Frase(Elegida);
        });

        string Nombre(string id) => Textos.Nombre(id);
    }

    private void PintarCreador()
    {
        _pestanas = new Segmentos([.. Pestanas.Select(p => p.Titulo())]) { Elegido = _pestana, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(_pestanas, T.Creador_Titulo);
        _pestanas.Cambiado += (_, i) =>
        {
            _pestana = i;
            Pintar();
            Navegacion.Enfocar(_pestanas!.BotonElegido!, EntradaReciente.EsTeclado);
        };
        _cuerpo.Children.Add(_pestanas);
        _filas.Add(() => _pestanas.BotonElegido is { } b ? [[b]] : []);
        foreach (var (apartado, gama) in Pestanas[_pestana].Apartados) PintarApartado(apartado, gama);

        var azar = Botones.DeCaja(T.Creador_AlAzar);
        azar.Click += (_, _) => AlAzar();
        var principio = Botones.Enlace(T.Creador_Empezar);
        principio.Click += (_, _) => Cambiar(_contrato.Mascotas.Creador.DeSerie[Creador.Inicio]);
        var listo = Botones.Primario(T.Pasos_Listo);
        listo.Click += (_, _) => IrA(creador: false);
        var hueco = new FrameworkElement();
        Fila.SetEstirar(hueco, true);
        var pie = new Fila { Children = { azar, principio, hueco, listo } };
        pie.ConMedida(Fila.HuecoProperty, "espaciado-2").Margen(null, "espaciado-2");
        _cuerpo.Children.Add(pie);
        _filas.Add(() => [[azar, principio, listo]]);
    }

    // Un apartado: su nombre y el de la pieza puesta, las piezas (cada una, en el personaje de ahora) y sus colores
    private void PintarApartado(string apartado, string? gama)
    {
        var B = _contrato.Mascotas.Creador;
        var titulo = Recursos.Texto(Textos.Apartado(apartado), "ficha", "texto-suave", recortar: false);
        var puesta = Recursos.Texto("", "ficha", recortar: false);
        var cabecera = new Fila { Children = { titulo, puesta } };
        cabecera.ConMedida(Fila.HuecoProperty, "espaciado-3");
        var pila = new Pila { Children = { cabecera } };
        pila.ConMedida(Pila.HuecoProperty, "espaciado-2");
        if (apartado == "skin")
        {
            pila.Children.Add(Colores("skin", T.Creador_Piel));
            _alDia.Add(() => puesta.Text = Textos.Color(Personaje.Piel));
        }
        else
        {
            var cabeza = apartado is not ("top" or "bottom" or "extra");
            var orden = B.Apartados[apartado].Orden;
            var cuadricula = new Cuadricula { Maximo = 7 };
            cuadricula.ConMedida(Cuadricula.HuecoProperty, "espaciado-1");
            for (var i = 0; i < orden.Length; i++)
            {
                var pieza = orden[i];
                var retrato = new RetratoDeMascota(cabeza ? new(DeCreador.Caja.Ancho, FilasDeCabeza) : DeCreador.Caja, DeCreador.Centro, cabeza ? FilasDeCabeza + Adelanto : DeCreador.Caja.Alto);
                var nombre = Textos.Pieza(apartado, pieza);
                var c = new Casilla(nombre) { Content = retrato, ToolTip = nombre, Tag = pieza, Indice = i, Total = orden.Length };
                c.Relleno("espaciado-1", "espaciado-1", "espaciado-1", "espaciado-1");
                c.Click += (_, _) => Cambiar(Personaje.Con(apartado, pieza));
                cuadricula.Children.Add(c);
                _alDia.Add(() =>
                {
                    c.Poner(Personaje.De(apartado) == pieza);
                    // El pelo y la barba se eligen sin sombrero ni gafas que los tapen
                    var p = Personaje.Con(apartado, pieza);
                    if (apartado == "hair") p = p.Con("hat", B.Apartados["hat"].Orden[0]);
                    retrato.Poner(Montar(p), epoca: null);
                });
            }
            pila.Children.Add(new Grupo(cuadricula, Textos.Apartado(apartado)));
            _filas.Add(() => cuadricula.Filas);
            _alDia.Add(() => puesta.Text = Textos.Pieza(apartado, Personaje.De(apartado)));
            if (gama is not null)
            {
                var colores = Colores(gama, T.Creador_Color);
                pila.Children.Add(colores);
                // Una corona o nada no se pintan de ningún color; el del pelo es también el de la barba
                _alDia.Add(() => colores.Visibility = gama == "hair" || SeVe(gama) ? Visibility.Visible : Visibility.Collapsed);
            }
        }
        _cuerpo.Children.Add(pila);
    }

    private Grupo Colores(string gama, string nombre)
    {
        var B = _contrato.Mascotas.Creador;
        var orden = B.OrdenDeColores[gama];
        var cuadricula = new Cuadricula { Maximo = 13 };
        cuadricula.ConMedida(Cuadricula.HuecoProperty, "espaciado-1");
        for (var i = 0; i < orden.Length; i++)
        {
            var color = orden[i];
            var c = new CasillaDeColor(Textos.Color(color), B.Colores[gama][color]) { Tag = color, Indice = i, Total = orden.Length };
            c.Click += (_, _) => Cambiar(Personaje.ConColor(gama, color));
            cuadricula.Children.Add(c);
            _alDia.Add(() => c.Poner(Personaje.ColorDe(gama) == color));
        }
        var grupo = new Grupo(cuadricula, nombre);
        _filas.Add(() => grupo.Visibility == Visibility.Visible ? cuadricula.Filas : []);
        return grupo;
    }

    // Si el personaje de ahora lleva algo de esa gama. Se mira ya montado: el pantalón, por ejemplo, es el del propio cuerpo
    private bool SeVe(string gama)
    {
        var (F, letras) = (AMedida.Figura, _contrato.Mascotas.Creador.Gamas[gama]);
        return F.Filas.Concat(new[] { F.Detras, F.Encima, F.Delante }.SelectMany(t => t).SelectMany(t => t.Filas)).Any(f => f.AsSpan().IndexOfAny(letras) >= 0);
    }

    // ───── Teclado ─────

    private void AlPulsarTecla(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        if (e.Key == Key.Escape && _creando)
        {
            e.Handled = true;
            IrA(creador: false);
            return;
        }
        if (Keyboard.FocusedElement is not DependencyObject foco) return;
        // En las pestañas, ←/→ eligen la de al lado (Segmentos)
        if (_creando && _pestanas!.IsAncestorOf(foco) && e.Key is Key.Left or Key.Right) return;
        Navegacion.Mover(e, FilasDeTeclado(), foco);
    }

    /// <summary>Las filas del teclado: volver, las pestañas, las casillas como se ven y los botones de abajo.</summary>
    internal List<IReadOnlyList<Control>> FilasDeTeclado() => [[Atras], .. _filas.SelectMany(f => f())];

    /// <summary>Los nombres de las mascotas, las piezas y los colores: van por su id del contrato, y una prueba mira que no falte ninguno.</summary>
    internal static class Textos
    {
        public static string Nombre(string mascota) => De("Mascota_" + mascota);

        public static string Frase(string mascota) => De("Mascota_Frase_" + mascota);

        public static string Apartado(string apartado) => De("Creador_Apartado_" + apartado);

        public static string Pieza(string apartado, string pieza) => De($"Creador_{apartado}_{pieza}");

        public static string Color(string color) => De("Color_" + color);

        private static string De(string clave) => T.ResourceManager.GetString(clave, Idiomas.Cultura) ?? clave;
    }
}
