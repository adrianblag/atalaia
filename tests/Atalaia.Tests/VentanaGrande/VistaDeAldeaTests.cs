using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Motor;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Atalaia.Tests.Bandeja;
using Atalaia.Tests.Panel.Vistas;
using Atalaia.VentanaGrande;

namespace Atalaia.Tests.VentanaGrande;

// Sin otras pruebas a la vez: con el equipo cargado, WPF hace la foto antes de haber volcado todas las losetas
[Collection(SinParalelo.Nombre)]
public sealed class VistaDeAldeaTests
{
    private static void Con(Action<AldeaDePrueba> cuerpo, int ancho = 1920, int alto = 1032, int cuentas = 4, string escenario = "normal", bool quieto = true, bool contrasteAlto = false) => HiloSta.Ejecutar(() =>
    {
        using var a = new AldeaDePrueba(ancho, alto, cuentas, escenario: escenario, quieto: quieto, contrasteAlto: contrasteAlto);
        cuerpo(a);
    });

    private static void Pulsar(ButtonBase b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b));

    internal static IEnumerable<T> Todos<T>(DependencyObject d) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var h = VisualTreeHelper.GetChild(d, i);
            if (h is T t) yield return t;
            foreach (var x in Todos<T>(h)) yield return x;
        }
    }

    private static string Dice(DependencyObject d) => string.Join('|', Todos<TextBlock>(d).Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text));

    [Fact]
    public void Los_tres_repartos()
    {
        Reparto Cual(int ancho, int alto, int n)
        {
            Reparto r = default;
            Con(a => r = a.Aldea.Lienzo.Escena!.Trazado.Reparto, ancho, alto, n);
            return r;
        }
        Assert.Equal(Reparto.Fila, Cual(1920, 1032, 4));
        Assert.Equal(Reparto.Fila, Cual(1920, 1032, 1));
        Assert.Equal(Reparto.AlLado, Cual(1120, 720, 4));
        Assert.Equal(Reparto.Bajo, Cual(1920, 1032, 5));
        Assert.Equal(Reparto.Bajo, Cual(1440, 900, 8));
    }

    [Fact]
    public void Elegir_una_casa_abre_su_ficha_y_Esc_la_cierra() => Con(a =>
    {
        Assert.Contains("Bitácora", Dice(a.Aldea.Tablon));
        Pulsar(a.Aldea.Casas["trabajo2"]);
        a.Asentar();
        Assert.Equal("trabajo2", a.Aldea.CuentaElegida);
        Assert.Equal("Ficha abierta", AutomationProperties.GetItemStatus(a.Aldea.Casas["trabajo2"]));
        var dice = Dice(a.Aldea.Tablon);
        Assert.Contains("Claude · Trabajo 2", dice);
        Assert.Contains("Abrir Claude con esta cuenta", dice);
        Assert.Contains("Lo último aquí", dice);
        Assert.Empty(a.Abiertas);
        Assert.True(a.Aldea.CerrarFicha());
        Assert.False(a.Aldea.CerrarFicha());
        a.Asentar();
        Assert.Contains("Bitácora", Dice(a.Aldea.Tablon));
    });

    [Fact]
    public void Desde_la_ficha_se_abre_la_app_o_una_sesion() => Con(a =>
    {
        a.Aldea.Elegir("trabajo2");
        a.Asentar();
        var botones = Todos<BotonPixel>(a.Aldea.Tablon).ToList();
        Pulsar(botones.Single(b => (string?)b.Tag == "abrir"));
        Pulsar(botones.First(b => ((string?)b.Tag)?.StartsWith("sesion:", StringComparison.Ordinal) == true));
        Assert.Equal(["trabajo2", "Página de reservas"], a.Abiertas);
        Pulsar(botones.Single(b => (string?)b.Tag == "volver"));
        Assert.Null(a.Aldea.CuentaElegida);
    });

    [Fact]
    public void Clawd_abre_la_cuenta_que_senala() => Con(a =>
    {
        Assert.StartsWith("Trabajo 2 te espera", AutomationProperties.GetName(a.Aldea.Guarda));
        Pulsar(a.Aldea.Guarda);
        Assert.Equal(["trabajo2"], a.Abiertas);
        Assert.Equal("trabajo2", a.Aldea.CuentaElegida);
    });

    [Fact]
    public void Sin_novedad_Clawd_saluda_y_no_abre_nada() => Con(a =>
    {
        Assert.Contains("sin novedad", AutomationProperties.GetName(a.Aldea.Guarda));
        Pulsar(a.Aldea.Guarda);
        Assert.Empty(a.Abiertas);
        Assert.Null(a.Aldea.CuentaElegida);
    }, escenario: "cerrado");

    [Fact]
    public void Las_flechas_van_de_casa_en_casa() => Con(a =>
    {
        var c = a.Aldea.Casas;
        CasaPulsable? De(string id, int dx, int dy) => a.Aldea.Vecina(c[id], dx, dy);
        Assert.Same(c["trabajo2"], De("trabajo1", 1, 0));
        Assert.Same(c["trabajo1"], De("trabajo2", -1, 0));
        Assert.Null(De("trabajo1", -1, 0));
        Assert.Same(c["laboratorio"], De("trabajo1", 0, 1));
        Assert.Same(c["personal"], De("proyectos", 0, -1));
        Assert.Null(De("equipo", 1, 0));
    }, cuentas: 8);

    [Fact]
    public void Todo_mando_tiene_nombre_para_el_Narrador()
    {
        foreach (var n in (int[])[4, 8])
            Con(a =>
            {
                foreach (var elegida in (string?[])[null, "trabajo1", "google"])
                {
                    a.Aldea.Elegir(elegida);
                    a.Asentar();
                    var mudos = Todos<ButtonBase>(a.Raiz).Where(b => b.Visibility == Visibility.Visible && b is BotonPixel { Focusable: true } && AutomationProperties.GetName(b).Length == 0).ToList();
                    Assert.True(mudos.Count == 0, string.Join(", ", mudos.Select(Dice)));
                }
                Assert.StartsWith("Claude · Trabajo 1: ", AutomationProperties.GetName(a.Aldea.Casas["trabajo1"]));
            }, cuentas: n);
    }

    [Fact]
    public void Las_casas_van_en_su_orden_con_el_tabulador() => Con(a =>
        Assert.Equal(["trabajo1", "trabajo2", "personal", "google", "laboratorio", "docencia", "proyectos", "equipo"],
            a.Aldea.Casas.OrderBy(c => c.Value.TabIndex).Select(c => c.Key)), cuentas: 8);

    [Fact]
    public void Una_cuenta_que_se_va_se_lleva_su_casa_y_su_ficha() => Con(a =>
    {
        a.Aldea.Elegir("google");
        a.Estado.CambiarEscenario("nuevo");
        HiloSta.Vaciar();
        a.Asentar();
        var hay = a.Estado.Instantanea.Cuentas.Where(c => !c.Terminal).Select(c => c.Id).Order();
        Assert.Equal(hay, a.Aldea.Casas.Keys.Order());
        Assert.True(a.Aldea.CuentaElegida is null || hay.Contains(a.Aldea.CuentaElegida));
    });

    [Fact]
    public void Fuera_de_la_vista_no_se_mueve_nada() => Con(a =>
    {
        var pintados = 0;
        a.Aldea.Lienzo.Pintado += (_, _) => pintados++;
        a.Motor.AvanzarHasta(a.Motor.Tiempo.Ms + 1000);
        Assert.InRange(pintados, 8, 12);
        a.Aldea.ALaVista = false;
        pintados = 0;
        a.Motor.AvanzarHasta(a.Motor.Tiempo.Ms + 5000);
        a.Estado.CambiarEscenario("limite");
        HiloSta.Vaciar();
        Assert.Equal(0, pintados);
        a.Aldea.ALaVista = true;
        a.Asentar();
        Assert.Equal("Trabajo 1", a.Aldea.Lienzo.Puesto!.Vecinas[0].Corto);
        Assert.Equal(EstadoDeCasa.Limite, a.Aldea.Lienzo.Puesto!.Vecinas[0].Estado);
    }, quieto: false);

    [Fact]
    public void Abierta_sin_que_se_vea_se_pinta_una_vez_para_no_salir_vacia() => HiloSta.Ejecutar(() =>
    {
        using var a = new AldeaDePrueba(1120, 720, quieto: false, aLaVista: false);
        Assert.NotNull(a.Aldea.Lienzo.Escena);
        var pintados = 0;
        a.Aldea.Lienzo.Pintado += (_, _) => pintados++;
        a.Motor.AvanzarHasta(a.Motor.Tiempo.Ms + 3000);
        Assert.Equal(0, pintados);
        // Y si cambia de tamaño, a la medida nueva
        a.Medir(1440, 900);
        a.Asentar();
        Assert.Equal(1440, a.Aldea.Lienzo.Puesto!.Ancho * a.Aldea.Lienzo.Puesto.Pixel.Arte);
        // Ningún mando se queda sin nombre
        Assert.All(Atalaia.Tests.Panel.Vistas.AyudasDeVistas.Descendientes<BotonPixel>(a.Raiz).Where(Atalaia.Tests.Panel.Vistas.AyudasDeVistas.SeVe), b => Assert.NotEqual("", System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(b).GetName()));
    });

    [Fact]
    public void Sin_movimiento_se_pinta_una_vez_y_basta() => Con(a =>
    {
        var pintados = 0;
        a.Aldea.Lienzo.Pintado += (_, _) => pintados++;
        a.Motor.AvanzarHasta(a.Motor.Tiempo.Ms + 5000);
        Assert.Equal(0, pintados);
    });

    [Fact]
    public void Solo_se_vuelcan_las_losetas_que_cambian() => Con(a =>
    {
        var lienzo = a.Aldea.Lienzo;
        lienzo.Repintar();
        Assert.Equal(0, lienzo.Losetas.Cambiadas);
        // Señalar una casa solo cambia su alrededor
        a.Aldea.Elegir(a.Aldea.Casas.Keys.First());
        Assert.InRange(lienzo.Losetas.Cambiadas, 1, lienzo.Losetas.Todas / 2);
    });

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1.25, 0)]
    [InlineData(1.5, 0)]
    [InlineData(1, 0.4)]
    [InlineData(1.5, 0.4)]
    public void Las_losetas_no_dejan_juntas(double escala, double corrida) => HiloSta.Ejecutar(() =>
    {
        // Con la sesión de Windows bloqueada no hay foto que mirar
        if (!RenderFueraDePantalla.Funciona) return;
        using var a = new AldeaDePrueba(1120, 720, escala: escala);
        var lienzo = a.Aldea.Lienzo;
        // En su panel y sin los carteles: la foto no hace caso del desplazamiento de lo que se le da
        var paisaje = (Canvas)lienzo.Parent;
        foreach (UIElement e in paisaje.Children) e.Visibility = e == lienzo ? Visibility.Visible : Visibility.Hidden;
        lienzo.RenderTransform = new TranslateTransform(corrida, corrida);
        a.Raiz.UpdateLayout();
        var (L, p) = (lienzo.Escena!.Vivo, lienzo.Puesto!.Pixel.P);
        int w = (L.W - 1) * p, h = (L.H - 1) * p;
        var foto = new RenderTargetBitmap(w, h, 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        foto.Render(paisaje);
        var px = new uint[w * h];
        foto.CopyPixels(px, w * 4, 0);
        for (var y = 1; y < h; y++)
        {
            for (var x = 1; x < w; x++)
            {
                // Corrida, cada punto sigue siendo un píxel de arte entero: el suyo o el de al lado, nunca una mezcla
                var igual = px[y * w + x] == L.Px[y / p * L.W + x / p] || (corrida > 0 && px[y * w + x] == L.Px[(y - 1) / p * L.W + (x - 1) / p]);
                if (!igual) Assert.Fail($"({x}, {y}): {px[y * w + x]:X8}, y no {L.Px[y / p * L.W + x / p]:X8}");
            }
        }
    });

    [Fact]
    public void Al_cambiar_de_tamano_cambia_de_reparto() => Con(a =>
    {
        a.Medir(1120, 720);
        a.Asentar();
        Assert.Equal(Reparto.AlLado, a.Aldea.Lienzo.Escena!.Trazado.Reparto);
        Assert.Equal(4, a.Aldea.Casas.Count);
    });

    [Fact]
    public void Con_contraste_alto_la_letra_va_sobre_liso() => Con(a =>
        Assert.All(a.Aldea.Casas.Values, c => Assert.NotNull(c.Cartel.Background)), contrasteAlto: true);

    [Fact]
    public void Sin_cuentas_el_tablon_dice_que_hacer() => HiloSta.Ejecutar(() =>
    {
        var hecho = new List<string>();
        var foto = new Instantanea([]) { Apps = new AppsDelEquipo(InstalacionDeClaude.No, false, false) };
        using var a = new AldeaDePrueba(1280, 720, foto: foto, conAcciones: new AccionesDelPanel { Descargar = x => hecho.Add(x.ToString()), VolverABuscar = () => hecho.Add("buscar") });
        Assert.Contains("Aún no vive nadie", Textos(a));
        Assert.Contains("No encuentro Claude ni Antigravity", Textos(a));
        foreach (var rotulo in (string[])["Descargar Claude", "Descargar Antigravity", "Volver a buscar"]) AyudasDeVistas.Pulsar(ConRotulo(a, rotulo));
        Assert.Equal(["Claude", "Antigravity", "buscar"], hecho);
    });

    [Fact]
    public void Dar_permiso_desde_la_ficha_pide_la_caja_de_esa_cuenta() => HiloSta.Ejecutar(() =>
    {
        var cuenta = new Cuenta
        {
            Id = "dos", Nombre = "Trabajo", Plan = "", App = AppDeCuenta.Claude, Sala = "estudio", Abrir = "Abrir Claude", EstadoApp = EstadoApp.Abierta,
            SesionDeUso = SesionDeUso.Falta, Error = new ErrorDeUso(TipoErrorUso.SinSesion, "Falta tu permiso para leer el uso", "Entra una vez."),
        };
        using var a = new AldeaDePrueba(1280, 720, foto: new Instantanea([cuenta]), conAcciones: new AccionesDelPanel { IniciarSesionDeUso = _ => null! });
        var pedidos = new List<string>();
        a.Aldea.PermisoPedido += pedidos.Add;
        a.Aldea.AjustesPedidos += () => pedidos.Add("ajustes");
        a.Aldea.Elegir("dos");
        a.Asentar();
        AyudasDeVistas.Pulsar(ConRotulo(a, "Dar permiso"));
        Assert.Equal(["dos"], pedidos);
    });

    [Fact]
    public void Lo_que_no_se_abre_se_avisa_sobre_la_aldea() => Con(a =>
    {
        var otra = 0;
        a.Aldea.Avisar(new FalloDeApertura("No se ha podido abrir Claude", null, () => otra++));
        a.Asentar();
        Assert.Contains("No se ha podido abrir Claude", Textos(a));
        AyudasDeVistas.Pulsar(ConRotulo(a, "Reintentar"));
        a.Asentar();
        Assert.Equal(1, otra);
        Assert.DoesNotContain("No se ha podido abrir Claude", Textos(a));
    });

    private static List<string> Textos(AldeaDePrueba a) =>
        [.. AyudasDeVistas.Descendientes<TextBlock>(a.Raiz).Where(AyudasDeVistas.SeVe).Select(t => t.Text)];

    private static ButtonBase ConRotulo(AldeaDePrueba a, string rotulo) =>
        AyudasDeVistas.Descendientes<ButtonBase>(a.Raiz).First(b => AyudasDeVistas.SeVe(b) && AyudasDeVistas.Descendientes<TextBlock>(b).Any(t => t.Text == rotulo));

    [Fact]
    public void Un_titulo_largo_se_recorta_con_puntos_suspensivos() => HiloSta.Ejecutar(() =>
    {
        var t = new TextBlock { Text = "Un título larguísimo que no cabe de ninguna manera en su sitio", TextTrimming = TextTrimming.CharacterEllipsis };
        Fila.SetEstirar(t, true);
        Fila.SetEncoger(t, true);
        var f = new Fila { Hueco = 4, Children = { t, new TextBlock { Text = "12 min" } } };
        f.Measure(new Size(150, 20));
        f.Arrange(new Rect(0, 0, 150, 20));
        Assert.True(t.DesiredSize.Width <= 150);
        Assert.True(t.ActualWidth < 150);
    });
}

/// <summary>Aparte, para que corra a la vez que las demás: monta la aldea más de doscientas veces.</summary>
public sealed class SitioDeLosCartelesTests
{
    /// <summary>Nada se corta: ni los carteles por abajo, ni una cifra, ni dos casas se pisan, con 1 a 8 cuentas.</summary>
    [Theory]
    [InlineData(1920, 1032)]
    [InlineData(1440, 900)]
    [InlineData(1120, 720)]
    [InlineData(1120, 680)]
    [InlineData(1366, 728)]
    [InlineData(2560, 1392)]
    [InlineData(1536, 816, 1.25)]
    [InlineData(1280, 672, 1.5)]
    [InlineData(1463, 775, 1.75)]
    [InlineData(1920, 1032, 2.0)]
    public void Todo_cabe_en_su_sitio(int ancho, int alto, double escala = 1)
    {
        string[] escenarios = escala == 1 ? ["normal", "limite", "errores", "cerrado"] : ["normal"];
        // Cada trozo, en su hilo: el arte de cada escena es suyo
        Parallel.ForEach(from e in escenarios from impares in (int[])[1, 0] select (e, impares), new ParallelOptions { MaxDegreeOfParallelism = 4 },
            trozo => HiloSta.Ejecutar(() => Mirar(ancho, alto, escala, trozo.e, Enumerable.Range(1, 8).Where(n => n % 2 == trozo.impares))));
    }

    private static void Mirar(int ancho, int alto, double escala, string escenario, IEnumerable<int> cuentas)
    {
        foreach (var n in cuentas)
        {
            using var a = new AldeaDePrueba(ancho, alto, n, escenario: escenario, escala: escala);
            var donde = $"{ancho}x{alto} al {escala:P0}, {n} cuentas, {escenario}";
            Assert.True(a.Aldea.Casas.Count == a.Estado.Instantanea.Cuentas.Count(c => !c.Terminal), donde);
            foreach (var (id, casa) in a.Aldea.Casas)
            {
                var caja = casa.Cartel;
                var dentro = (FrameworkElement)caja.Child;
                dentro.Measure(new Size(caja.Width, double.PositiveInfinity));
                Assert.True(dentro.DesiredSize.Height <= caja.Height + 0.5, $"{donde}: el cartel de {id} pide {dentro.DesiredSize.Height:0} y tiene {caja.Height:0}");
                dentro.Measure(new Size(caja.Width, caja.Height));
                // Las cifras y las horas (lo que no lleva puntos suspensivos) caben enteras
                foreach (var t in VistaDeAldeaTests.Todos<TextBlock>(caja).Where(t => t.TextTrimming == TextTrimming.None && t.ActualWidth > 0))
                {
                    var x = t.TranslatePoint(new Point(t.ActualWidth, 0), caja).X;
                    Assert.True(x <= caja.Width + 0.5, $"{donde}: «{t.Text}» del cartel de {id} llega a {x:0} de {caja.Width:0}");
                }
            }
            var cajas = a.Aldea.Casas.Values.Select(c => new Rect(Canvas.GetLeft(c.Cartel) + Canvas.GetLeft(c), Canvas.GetTop(c.Cartel) + Canvas.GetTop(c), c.Cartel.Width, c.Cartel.Height)).ToList();
            for (var i = 0; i < cajas.Count; i++)
                for (var j = i + 1; j < cajas.Count; j++)
                {
                    var c = Rect.Intersect(cajas[i], cajas[j]);
                    Assert.True(c.IsEmpty || c.Width < 1 || c.Height < 1, $"{donde}: se pisan dos carteles");
                }
            // Lo que no cabe a lo alto se alcanza bajando, y se avisa
            var ultima = cajas.Max(c => c.Bottom);
            Assert.Equal(ultima > a.Aldea.ActualHeight, a.Aldea.Mas.Visibility == Visibility.Visible);
        }
    }
}
