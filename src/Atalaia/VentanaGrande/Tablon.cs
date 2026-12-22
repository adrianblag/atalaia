using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Aldea;
using Atalaia.Estado;
using Atalaia.Historial;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.VentanaGrande;

/// <summary>Lo que hace falta para llenar el tablón.</summary>
/// <param name="Cuentas">Todas, con la de «Terminal».</param>
/// <param name="Alto">El de la ventana sin la barra de título, en DIP; <paramref name="Ancho"/>, el del tablón.</param>
internal sealed record PedidoDeTablon(IReadOnlyList<Cuenta> Cuentas, IReadOnlyList<Vecina> Vecinas, string? Elegida, double Ancho, double Alto, PixelDeAldea Pixel, DateTimeOffset Ahora, TimeZoneInfo Zona)
{
    /// <summary>Qué decir si no hay ninguna cuenta (lo mismo que el panel).</summary>
    public EquipoSinCuentas? SinCuentas { get; init; }
}

/// <summary>
/// El tablón de la derecha. Sin ninguna casa elegida, los avisos, la bitácora y el uso de todas las cuentas; con una, su
/// ficha. Solo se rehace si cambia algo de lo que dice.
/// </summary>
internal sealed class TablonDeAnuncios : Grid
{
    private const uint Rojo = 0xC4543C, Verde = 0x4B8F74, Azul = 0x5F80CF, Morado = 0x8A68A8, Amarillo = 0xF4C04E;
    private const int PorTanda = 60;

    private readonly AlmacenDeHistorial _historial;
    private readonly AccionesDelPanel _acciones;
    private readonly PasosDeCuenta _pasos;
    private readonly ImagenMuda _madera = new() { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly ScrollViewer _vista;
    private readonly ColumnaDelTablon _hojas = new();
    private List<object?> _firma = [];
    private ListaCabal? _bitacora;

    public TablonDeAnuncios(AlmacenDeHistorial historial, AccionesDelPanel acciones)
    {
        _historial = historial;
        _acciones = acciones;
        _pasos = new PasosDeCuenta(acciones, (id, _) => Permiso?.Invoke(id), () => Ajustes?.Invoke());
        ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(_madera, BitmapScalingMode.NearestNeighbor);
        _hojas.Margin = new Thickness(4, 9, 4, 4);
        _vista = new ScrollViewer
        {
            Content = _hojas, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false, PanningMode = PanningMode.VerticalOnly,
        };
        _vista.SizeChanged += (_, e) => _hojas.AltoALaVista = Math.Max(0, e.NewSize.Height - 13);
        Children.Add(_madera);
        Children.Add(_vista);
        AutomationProperties.SetName(this, T.Tablon_Nombre);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Local);
    }

    /// <summary>Se elige una cuenta (un aviso o su gráfica), o ninguna (volver a la bitácora de todas).</summary>
    public event Action<string?>? Elegida;

    /// <summary>Se pide abrir la app de una cuenta.</summary>
    public event Action<Cuenta>? Abrir;

    /// <summary>Se quiere dar permiso para leer el uso de una cuenta.</summary>
    public event Action<string>? Permiso;

    /// <summary>Se piden los Ajustes.</summary>
    public event Action? Ajustes;

    public void PonerMadera(BitmapSource madera, PixelDeAldea px)
    {
        var p = px.Arte;
        _madera.Source = madera;
        (_madera.Width, _madera.Height) = (madera.PixelWidth * p, madera.PixelHeight * p);
        _vista.Margin = new Thickness(5 * p, 17 * p, 5 * p, 19 * p);
    }

    public void Poner(PedidoDeTablon q)
    {
        var elegida = q.Cuentas.FirstOrDefault(c => c.Id == q.Elegida && !c.Terminal);
        var firma = Firma(q, elegida);
        if (firma.SequenceEqual(_firma)) return;
        var otra = _firma.Count == 0 || !Equals(_firma[0], firma[0]);
        _firma = firma;

        // El foco y lo desplazado, a donde estaban
        var tenia = IsKeyboardFocusWithin;
        var clave = tenia ? (Keyboard.FocusedElement as FrameworkElement)?.Tag as string : null;
        var visible = Keyboard.FocusedElement is BotonPixel { FocoVisible: true };
        var bajado = otra ? 0 : _bitacora?.Vista.VerticalOffset ?? 0;
        if (otra) _vista.ScrollToTop();
        _hojas.Children.Clear();
        _bitacora = null;
        if (elegida is null) Todas(q);
        else Ficha(q, elegida);
        if (bajado > 0 && _bitacora is { } b)
        {
            b.Vista.UpdateLayout();
            b.Vista.ScrollToVerticalOffset(bajado);
        }
        if (!tenia) return;
        UpdateLayout();
        if (clave == "bitacora" && _bitacora is { } lista) lista.Vista.Focus();
        else if (Botones(_hojas).FirstOrDefault(x => clave is not null && (string?)x.Tag == clave) is { } igual) Enfocar(igual);
        else if (Botones(_hojas).FirstOrDefault() is { } primero) Enfocar(primero);

        void Enfocar(BotonPixel boton)
        {
            boton.Focus();
            boton.MostrarFoco(visible);
        }
    }

    private static IEnumerable<BotonPixel> Botones(DependencyObject d)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var h = VisualTreeHelper.GetChild(d, i);
            if (h is BotonPixel b) yield return b;
            foreach (var x in Botones(h)) yield return x;
        }
    }

    // Todo lo que sale en el tablón, para no rehacerlo si no cambia
    private List<object?> Firma(PedidoDeTablon q, Cuenta? elegida)
    {
        var f = new List<object?> { elegida?.Id, q.Ancho, q.Alto, q.Pixel, Frases.Local(q.Ahora, q.Zona).Date, _historial.Bitacora, q.SinCuentas };
        foreach (var c in elegida is null ? q.Cuentas : [elegida])
        {
            f.Add((c.Id, c.Nombre, c.Plan, c.NotaUso, c.App, c.EstadoApp, c.Gemini));
            f.Add(EstadoDicho.De(c, elegida is null, q.Ahora, q.Zona));
            foreach (var s in ModeloDeCartel.Orden(c)) f.Add(Renglon.De(c, s, true, 0, q.Ahora, q.Zona) is var r && elegida is null && s.Estado != EstadoSesion.Espera && !c.Terminal ? r.Titulo + r.Id : r);
            if (elegida is null) f.AddRange(ModeloDeCartel.UsoCorto(c, q.Ahora, q.Zona));
            else
            {
                var m = ModeloDeTarjeta.De(c, q.Ahora, q.Zona);
                f.AddRange(m.Uso);
                f.Add(m.Paso);
                f.Add(m.Aviso);
                f.Add(Frases.Hora(q.Ahora, q.Zona));
            }
            f.Add(string.Join(',', _historial.UltimoDia(c.Id, SerieDeUso.Corta)));
            f.Add(string.Join(',', _historial.UltimosDias(c.Id, SerieDeUso.Semana)));
        }
        return f;
    }

    private double AnchoDeGrafica(PedidoDeTablon q) => q.Ancho - 10 * q.Pixel.Arte - 8 - 28;

    /* ── todas las cuentas ── */

    private void Todas(PedidoDeTablon q)
    {
        var pui = q.Pixel.Interfaz;
        var cuentas = q.Cuentas.Where(c => !c.Terminal).ToList();
        string Corto(Cuenta c) => Vecindario.Corto(c.Nombre);
        if (cuentas.Count == 0)
        {
            var nadie = Hoja(T.Tablon_NadieTitulo, null);
            nadie.Children.Add(Piezas.Parrafo(T.Tablon_Nadie, "texto-suave"));
            if (q.SinCuentas is { } equipo)
            {
                nadie.Children.Add(Piezas.Parrafo(equipo.Titulo).Aparte(0, 9));
                nadie.Children.Add(Piezas.Parrafo(equipo.Texto, "texto-suave").Aparte(0, 3));
                foreach (var (accion, rotulo) in equipo.Botones.Where(b => _pasos.Puede(b.Accion)))
                {
                    var b = DelPaso(accion, rotulo);
                    b.Click += (_, _) => _pasos.Hacer(accion, b);
                    nadie.Children.Add(b.Aparte(0, 6));
                }
            }
            _hojas.Children.Add(Piezas.Papel(nadie, Rojo, pui));
        }
        foreach (var estado in (ReadOnlySpan<EstadoDeCasa>)[EstadoDeCasa.Espera, EstadoDeCasa.Limite])
            foreach (var c in cuentas.Where(c => Vecindario.EstadoDe(c) == estado))
            {
                var espera = estado == EstadoDeCasa.Espera;
                var dicho = EstadoDicho.De(c, true, q.Ahora, q.Zona);
                var texto = espera && ModeloDeCartel.Orden(c)[0] is { } s
                    ? Idiomas.Con(s.Pide == Peticion.Pregunta ? T.Tablon_TePregunta : T.Tablon_PidePermiso, s.Titulo)
                    : Idiomas.Con(c.Tope?.EsCorta == true ? T.Tablon_Tope5h : c.Tope?.EsSemanal == true ? T.Tablon_TopeSemana : T.Tablon_Tope,
                        Textos.ALas(c.Limite!.Value, q.Ahora, q.Zona));
                var de = Piezas.Parrafo(texto).Aparte(0, 5);
                var cab = new Fila { Hueco = 8, Children = { Piezas.Estado(dicho), Piezas.Texto(Corto(c), "cifra") } };
                Fila.SetEncoger(cab.Children[1], true);
                var b = new BotonPixel { Content = new StackPanel { Children = { cab, de } }, Tag = "aviso:" + c.Id };
                AutomationProperties.SetName(b, Idiomas.Con(T.Tablon_AvisoNombre, Corto(c), EstadoDicho.Hablado(c, q.Ahora, q.Zona), texto));
                b.Click += (_, _) => Elegida?.Invoke(c.Id);
                _hojas.Children.Add(Piezas.PapelPulsable(b, espera, espera ? Amarillo : Rojo, pui));
            }

        foreach (var c in q.Cuentas.Where(c => c.Terminal && !c.Sesiones.IsDefaultOrEmpty))
        {
            var hoja = Hoja(T.Tablon_EnTerminal, null);
            foreach (var s in ModeloDeCartel.Orden(c).Take(3)) hoja.Children.Add(BotonDeSesion(c, s, q));
            _hojas.Children.Add(Piezas.Papel(hoja, Morado, pui));
        }

        PonerBitacora(q, T.Tablon_Bitacora, T.Tablon_BitacoraDeTodas, _ => true, conNombre: true, 120, cuentas.Count == 0 ? T.Tablon_BitacoraVaciaAldea : T.Tablon_BitacoraVacia);
        if (cuentas.Count == 0) return;

        var alta = q.Alto > 940 && cuentas.Count <= 4;
        var alto = alta ? 15 + Math.Max(0, (int)Math.Floor((q.Alto - 1010) / 22)) : 9;
        var fila = alta ? Math.Ceiling(alto * pui) + 2 : q.Alto < 720 && cuentas.Count > 4 ? 18 : 22;
        PorCuenta(T.Tablon_Ventana24h, T.Tablon_Ventana24hDicha, SerieDeUso.Corta, Azul);
        if (alta) PorCuenta(T.Tablon_Semana14, T.Tablon_Semana14Dicha, SerieDeUso.Semana, Morado);

        void PorCuenta(string titulo, string dicho, SerieDeUso serie, uint color)
        {
            var hoja = new StackPanel { Children = { Piezas.Texto(titulo, "ficha", "texto-suave").Aparte(0, 0, 0, 4) } };
            foreach (var c in cuentas)
            {
                var u = ModeloDeCartel.UsoCorto(c, q.Ahora, q.Zona)[serie == SerieDeUso.Corta ? 0 : 1];
                var valores = serie == SerieDeUso.Corta ? _historial.UltimoDia(c.Id, serie) : _historial.UltimosDias(c.Id, serie);
                var linea = new Grid { Height = fila };
                linea.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
                linea.ColumnDefinitions.Add(new ColumnDefinition());
                linea.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
                var abajo = alta ? VerticalAlignment.Bottom : VerticalAlignment.Center;
                var nombre = Piezas.Texto(Corto(c)).Aparte(0, 0, 6);
                nombre.VerticalAlignment = abajo;
                var g = new GraficaDeUso(valores, (int)Math.Floor((AnchoDeGrafica(q) - 74 - 36 - 12) / pui), alto, pui, lisa: true) { VerticalAlignment = abajo };
                var v = Piezas.Texto(u.Cifra, u.SinDato ? "texto" : "cifra", ColorDeCifra(u), recortar: false);
                (v.HorizontalAlignment, v.VerticalAlignment) = (HorizontalAlignment.Right, abajo);
                SetColumn(g, 1);
                SetColumn(v, 2);
                linea.Children.Add(nombre);
                linea.Children.Add(g);
                linea.Children.Add(v);
                var b = Piezas.ConFoco(new BotonPixel { Content = linea, HorizontalContentAlignment = HorizontalAlignment.Stretch, Tag = titulo + c.Id, ToolTip = u.Tooltip });
                b.ConPincel(BotonPixel.FondoEncimaProperty, "tarjeta-boton-hover");
                AutomationProperties.SetName(b, Idiomas.Con(T.Tablon_GraficaNombre, Corto(c), dicho, u.ValorAccesible));
                b.Click += (_, _) => Elegida?.Invoke(c.Id);
                hoja.Children.Add(b.Aparte(0, 0, 0, alta ? 5 : 1));
            }
            ((FrameworkElement)hoja.Children[^1]).Margin = default;
            _hojas.Children.Add(Piezas.Papel(hoja, color, pui));
        }
    }

    private static string ColorDeCifra(ModeloDeUso u) => u.SinDato ? "texto-suave" : u.Nivel switch { NivelDeUso.Rojo => "uso-rojo-texto", NivelDeUso.Ambar => "uso-ambar-texto", _ => "uso-madera-texto" };

    private static StackPanel Hoja(string titulo, string? tambien)
    {
        var h = new StackPanel { Children = { Piezas.Texto(titulo, "titulo").Aparte(0, 0, 0, 4) } };
        if (tambien is not null) h.Children.Add(Piezas.Texto(tambien, color: "texto-suave"));
        return h;
    }

    /* ── la bitácora ── */

    private void PonerBitacora(PedidoDeTablon q, string titulo, string nombre, Func<Apunte, bool> vale, bool conNombre, double minimo, string? vacia)
    {
        var cortos = q.Cuentas.ToDictionary(c => c.Id, c => Vecindario.Corto(c.Nombre), StringComparer.Ordinal);
        // El título de una sesión cambia mientras vive: se enseña el de ahora
        var titulos = q.Cuentas.Where(c => !c.Sesiones.IsDefault).SelectMany(c => c.Sesiones).GroupBy(s => s.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Titulo, StringComparer.Ordinal);
        var pendientes = new Queue<Apunte>(Frases.DelUltimoAlPrimero(_historial.Bitacora).Where(a => cortos.ContainsKey(a.Cuenta) && vale(a)));
        if (pendientes.Count == 0 && vacia is null) return;
        var lista = _bitacora = new ListaCabal();
        lista.Vista.Tag = "bitacora";
        AutomationProperties.SetName(lista.Vista, nombre);
        var hoy = Frases.Local(q.Ahora, q.Zona).Date;
        var dia = hoy;
        Tanda();
        lista.FaltaPoco += (_, _) => Tanda();
        if (lista.Renglones.Count == 0) lista.Renglones.Add(Piezas.Parrafo(vacia!, "texto-suave"));
        var cuerpo = new DockPanel();
        var h = Piezas.Texto(titulo, "titulo").Aparte(0, 0, 0, 4);
        DockPanel.SetDock(h, Dock.Top);
        cuerpo.Children.Add(h);
        cuerpo.Children.Add(lista);
        var hoja = Piezas.Papel(cuerpo, Verde, q.Pixel.Interfaz);
        ColumnaDelTablon.SetCrece(hoja, minimo);
        _hojas.Children.Add(hoja);

        void Tanda()
        {
            for (var i = 0; i < PorTanda && pendientes.TryDequeue(out var a); i++)
            {
                var d = Frases.Local(a.Instante, q.Zona).Date;
                if (d != dia && d < hoy)
                {
                    dia = d;
                    lista.Renglones.Add(new Border { Tag = "dia", Child = Piezas.Texto(Frases.Dia(d, hoy), "ficha", "texto-suave"), Padding = new Thickness(0, 8, 0, 3) });
                }
                lista.Renglones.Add(DeBitacora(a, conNombre ? cortos[a.Cuenta] : null, a.Sesion is { } s && titulos.TryGetValue(s, out var t) ? t : a.Titulo, q.Zona));
            }
        }
    }

    private static Grid DeBitacora(Apunte a, string? cuenta, string? titulo, TimeZoneInfo zona)
    {
        var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        var hora = Piezas.Texto(Frases.Hora(a.Instante, zona), "reinicio", "texto-suave", recortar: false);
        hora.VerticalAlignment = VerticalAlignment.Top;
        var glifo = new Border { Child = new GlifoPixel(Frases.Glifo(a.Tipo)), Width = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }.Tinta(Frases.Tinta(a.Tipo));
        var frase = Frases.De(a, titulo, zona);
        var texto = Piezas.Parrafo(cuenta is null ? Frases.ConMayuscula(frase) : "");
        if (cuenta is not null)
        {
            texto.Inlines.Clear();
            texto.Inlines.Add(new Run(cuenta) { FontWeight = FontWeights.SemiBold });
            texto.Inlines.Add(new Run(" " + frase));
        }
        SetColumn(glifo, 1);
        SetColumn(texto, 2);
        g.Children.Add(hora);
        g.Children.Add(glifo);
        g.Children.Add(texto);
        return g;
    }

    /* ── la ficha de una cuenta ── */

    private void Ficha(PedidoDeTablon q, Cuenta c)
    {
        var pui = q.Pixel.Interfaz;
        var m = ModeloDeTarjeta.De(c, q.Ahora, q.Zona);
        var orden = ModeloDeCartel.Orden(c);
        var estado = Vecindario.EstadoDe(c);
        var pintura = q.Vecinas.FirstOrDefault(v => v.Id == c.Id)?.Diseno.Pintura[0] ?? Verde;

        var volver = Piezas.ConFoco(new BotonPixel
        {
            Content = new Fila { Hueco = 7, Children = { new Border { Child = new GlifoPixel("chevron") { LayoutTransform = new RotateTransform(90) }, Padding = new Thickness(2, 0, 2, 0) }, Piezas.Texto(T.Tablon_VolverTodas, recortar: false) } },
            Height = 22, Padding = new Thickness(4, 0, 6, 0), HorizontalAlignment = HorizontalAlignment.Left, Tag = "volver",
        });
        volver.ConPincel(BotonPixel.FondoEncimaProperty, "tarjeta-boton-hover").ConPincel(BotonPixel.TintaProperty, "texto-suave").ConPincel(BotonPixel.TintaEncimaProperty, "texto");
        AutomationProperties.SetName(volver, T.Tablon_VolverTodasNombre);
        volver.Click += (_, _) => Elegida?.Invoke(null);
        var plan = Piezas.Texto(c.Plan, color: "texto-suave");
        Fila.SetEstirar(plan, true);
        Fila.SetEncoger(plan, true);
        var hoja = new StackPanel
        {
            Children =
            {
                volver.Aparte(-4, -2, 0, 4), Piezas.Texto(c.Nombre, "titulo").Aparte(0, 0, 0, 4),
                new Fila { Hueco = 8, Height = 22, Children = { plan, Piezas.Estado(EstadoDicho.De(c, false, q.Ahora, q.Zona)) } },
                Piezas.Texto(orden.Count > 0 ? Idiomas.Cuantos(orden.Count, T.Tablon_SesionUna, T.Tablon_SesionVarias) : T.Tablon_Sesiones, "ficha", "texto-suave").Aparte(0, 9, 0, 3),
            },
        };
        foreach (var s in orden) hoja.Children.Add(BotonDeSesion(c, s, q));
        if (orden.Count == 0)
            hoja.Children.Add(Piezas.Parrafo(estado == EstadoDeCasa.Cerrada ? T.Tablon_AppCerrada
                : c.EstadoApp == EstadoApp.SegundoPlano ? T.Tablon_AppSegundoPlano : T.Tablon_AppSinSesiones, "texto-suave"));
        var app = c.App == AppDeCuenta.Claude ? "Claude" : "Antigravity";
        var abrir = Primario(Idiomas.Con(T.Tablon_AbrirConEstaCuenta, app), "abrir");
        abrir.Click += (_, _) => Abrir?.Invoke(c);
        hoja.Children.Add(abrir.Aparte(0, 9));
        _hojas.Children.Add(Piezas.Papel(hoja, pintura, pui, estado == EstadoDeCasa.Espera ? "espera-marco" : "escena-marco"));

        var uso = Hoja(T.Tablon_Uso, null);
        if (m.Uso.Length > 0) uso.Children.Add(Piezas.Usos(m.Uso, conReinicio: true, 18));
        if (c.NotaUso is { Length: > 0 } nota) uso.Children.Add(Piezas.Parrafo(nota, "texto-suave"));
        if (m.Aviso is { } aviso) uso.Children.Add(new Border { Child = Piezas.Parrafo(aviso.Texto, "uso-ambar-texto"), ToolTip = aviso.Motivo, Background = Brushes.Transparent });
        if (m.Paso is { } paso)
        {
            // Aquí hay sitio: el motivo, a la vista.
            var linea = Piezas.Parrafo(paso.Texto);
            if (paso.Glifo is { } glifo)
            {
                Fila.SetEncoger(linea, true);
                uso.Children.Add(new Fila { Hueco = 6, Children = { PasosDeCuenta.Glifo(glifo), linea } });
            }
            else uso.Children.Add(linea);
            if (paso.Motivo.Length > 0) uso.Children.Add(Piezas.Parrafo(paso.Motivo, "texto-suave").Aparte(0, 3));
            if (paso.Boton is { } rotulo && _pasos.Puede(paso.Accion))
            {
                var avanzar = DelPaso(paso.Accion, rotulo);
                AutomationProperties.SetName(avanzar, paso.NombreBoton);
                // Abrir la app, como el botón de arriba: con el aviso de que se está abriendo.
                avanzar.Click += (_, _) =>
                {
                    if (paso.Accion == AccionDeCuenta.AbrirApp) Abrir?.Invoke(c);
                    else _pasos.Hacer(paso.Accion, avanzar, c);
                };
                uso.Children.Add(avanzar.Aparte(0, 6));
            }
        }
        var alto = Math.Clamp(Azar.Redondo((q.Alto - 600 - Math.Max(0, orden.Count - 2) * 36) / 7), 22, 44);
        var corto = ModeloDeCartel.UsoCorto(c, q.Ahora, q.Zona);
        var hoy = Frases.Local(q.Ahora, q.Zona);
        uso.Children.Add(Grafica(T.Tablon_Ventana24h, corto[0], _historial.UltimoDia(c.Id, SerieDeUso.Corta),
            [Idiomas.Con(T.Fecha_AyerHora, Frases.Hora(q.Ahora, q.Zona)), Frases.Hora(q.Ahora.AddHours(-12), q.Zona), T.Tiempo_Ahora], Idiomas.Con(T.Tablon_Uso24h, c.Nombre)));
        uso.Children.Add(Grafica(T.Tablon_Semana14, corto[1], _historial.UltimosDias(c.Id, SerieDeUso.Semana),
            [Frases.DiaCorto(hoy.AddDays(-13)), Frases.DiaCorto(hoy.AddDays(-7)), T.Fecha_Hoy], Idiomas.Con(T.Tablon_UsoSemanal, c.Nombre)));
        _hojas.Children.Add(Piezas.Papel(uso, Azul, pui));

        if (q.Alto > 700) PonerBitacora(q, T.Tablon_LoUltimo, Idiomas.Con(T.Tablon_LoUltimoDe, c.Nombre), a => a.Cuenta == c.Id, conNombre: false, 84, null);

        StackPanel Grafica(string titulo, ModeloDeUso u, int?[] valores, string[] eje, string nombre)
        {
            var cifra = Piezas.Texto(u.Cifra, "cifra", recortar: false);
            cifra.HorizontalAlignment = HorizontalAlignment.Right;
            var g = new GraficaDeUso(valores, (int)Math.Floor(AnchoDeGrafica(q) / pui), alto, pui);
            AutomationProperties.SetName(g, nombre);
            var pie = new Grid { Width = g.Width, HorizontalAlignment = HorizontalAlignment.Left };
            for (var i = 0; i < 3; i++)
            {
                var t = Piezas.Texto(eje[i], color: "texto-suave", recortar: false);
                t.HorizontalAlignment = (HorizontalAlignment)i;
                pie.Children.Add(t);
            }
            return new StackPanel { Margin = new Thickness(0, 11, 0, 0), Children = { new Grid { Children = { Piezas.Texto(titulo), cifra } }.Aparte(0, 0, 0, 4), g, pie.Aparte(0, 2) } };
        }
    }

    // Lo que hace avanzar a una cuenta, principal; cancelar o volver a mirar, de caja, como en el panel.
    private static BotonPixel DelPaso(AccionDeCuenta accion, string rotulo)
    {
        var b = Primario(rotulo, "paso:" + accion);
        if (accion is AccionDeCuenta.Cancelar or AccionDeCuenta.Releer or AccionDeCuenta.VolverABuscar)
            b.ConPixel(BotonPixel.GrosorMarcoProperty, "control-marco").ConPincel(BotonPixel.MarcoProperty, "texto-tenue").ConPincel(BotonPixel.FondoProperty, "panel-fondo")
                .ConPincel(BotonPixel.FondoEncimaProperty, "boton-hover").ConPincel(BotonPixel.TintaProperty, "texto");
        return b;
    }

    private static BotonPixel Primario(string texto, string clave)
    {
        var b = Piezas.ConFoco(new BotonPixel { Content = Piezas.Texto(texto, "ficha"), Height = 28, Tag = clave });
        b.ConPincel(BotonPixel.FondoProperty, "boton-primario-fondo").ConPincel(BotonPixel.FondoEncimaProperty, "boton-primario-hover").ConPincel(BotonPixel.TintaProperty, "boton-primario-texto")
            .ConPixel(BotonPixel.EscalonProperty, "ficha-escalon");
        AutomationProperties.SetName(b, texto);
        return b;
    }

    private BotonPixel BotonDeSesion(Cuenta c, Sesion s, PedidoDeTablon q)
    {
        var r = Renglon.De(c, s, true, 0, q.Ahora, q.Zona);
        var b = Piezas.ConFoco(new BotonPixel { Content = Piezas.Renglon(r, r.Detalle is null ? 18 : 16), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0, 2, 0, 2), ToolTip = r.Tooltip, Tag = "sesion:" + s.Id });
        b.ConPincel(BotonPixel.FondoEncimaProperty, "tarjeta-boton-hover");
        AutomationProperties.SetName(b, r.Accesible);
        AutomationProperties.SetHelpText(b, r.Detalle ?? "");
        b.Click += (_, _) =>
        {
            if (_acciones.AbrirSesion is { } abrir) abrir(c, s);
            else Abrir?.Invoke(c);
        };
        return b;
    }
}
