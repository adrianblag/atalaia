using System.Collections.Immutable;
using Atalaia.Ajustes;
using Atalaia.Aldea;
using Atalaia.Apariencia;
using Atalaia.Estado;
using Atalaia.Historial;
using Atalaia.Idioma;
using Atalaia.Panel.Ventana;
using Atalaia.Panel.Vistas;
using Atalaia.VentanaGrande;
using Atalaia.Tests.Motor;
using Barrio = Atalaia.VentanaGrande.Vecindario;

namespace Atalaia.Tests.VentanaGrande;

/// <summary>Dónde se abre la ventana grande, con pantallas y escalas inventadas.</summary>
public sealed class SitioDeLaVentanaTests
{
    // Portátil de 1920×1080 al 150 %, uno de 1366×768, uno de 2560×1440 al 125 % a la izquierda y uno donde no cabe el mínimo
    [Theory]
    [InlineData(0, 0, 1920, 1032, 1.5, 58, 6, 1804, 1020)]
    [InlineData(0, 0, 1366, 720, 1, 41, 20, 1284, 680)]
    [InlineData(-2560, 0, 2560, 1392, 1.25, -2180, 133, 1800, 1125)]
    [InlineData(0, 0, 1280, 672, 1.5, 0, 0, 1280, 672)]
    public void La_primera_vez_en_medio_y_entera(int x, int y, int ancho, int alto, double escala, int suX, int suY, int suAncho, int suAlto) =>
        Assert.Equal(RectFisico.DesdeTamano(suX, suY, suAncho, suAlto), VentanaDeLaAldea.Lugar(RectFisico.DesdeTamano(x, y, ancho, alto), escala, null));

    [Fact]
    public void Las_demas_donde_estaba_si_cabe()
    {
        var area = RectFisico.DesdeTamano(0, 0, 1920, 1032);
        // A medias entre dos pantallas, también: la dejó ahí el usuario.
        var suya = RectFisico.DesdeTamano(1000, 100, 1200, 700);
        Assert.Equal(suya, VentanaDeLaAldea.Lugar(area, 1, suya));
        // De una pantalla más grande que ya no está.
        Assert.Equal(RectFisico.DesdeTamano(0, 0, 1920, 1032), VentanaDeLaAldea.Lugar(area, 1, RectFisico.DesdeTamano(2600, 200, 2400, 1300)));
        Assert.Equal(RectFisico.DesdeTamano(720, 200, 1200, 700), VentanaDeLaAldea.Lugar(area, 1, RectFisico.DesdeTamano(2600, 200, 1200, 700)));
        // La misma pantalla, ahora con otra escala: no baja del mínimo.
        Assert.Equal(RectFisico.DesdeTamano(240, 12, 1680, 1020), VentanaDeLaAldea.Lugar(area, 1.5, RectFisico.DesdeTamano(500, 100, 1200, 700)));
    }

    // Sin enseñarla: solo su ventana de Windows
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void La_ventana_de_verdad_se_queda_donde_se_dice(bool conSitio) => HiloSta.Ejecutar(() =>
    {
        using var aldea = new AldeaDePrueba(1280, 720);
        var tokens = MotorDePrueba.Contrato.Tokens;
        using var tema = new TemaDeLaApp(tokens, aldea.Apariencia, new System.Windows.ResourceDictionary());
        var fuentes = new FuentesDeLaAldea(aldea.Estado, aldea.Historial, aldea.Ajustes, new AccionesDelPanel(), aldea.Motor.MotorDelDiorama, aldea.Apariencia);
        var ventana = new VentanaDeLaAldea(fuentes, tema, tokens, conSitio ? new SitioDeVentana(90, 60, 1300, 750, false) : null);
        try
        {
            var hwnd = (Windows.Win32.Foundation.HWND)new System.Windows.Interop.WindowInteropHelper(ventana).EnsureHandle();
            var suya = Monitores.DeVentana(hwnd)!.Value;
            var monitor = Monitores.Para(suya);
            // La primera vez depende de la pantalla del ratón: lo que importa es que esté en medio y dentro.
            Assert.Equal(VentanaDeLaAldea.Lugar(monitor.Trabajo, monitor.Escala, conSitio ? RectFisico.DesdeTamano(90, 60, 1300, 750) : null), suya);
        }
        finally { ventana.Close(); }
    });
}

public sealed class VecindarioTests
{
    [Fact]
    public void Hasta_las_o_hasta_el_segun_el_dia_y_no_segun_como_se_escriba()
    {
        var madrid = TimeZoneInfo.CreateCustomTimeZone("prueba", TimeSpan.FromHours(1), null, null);
        var ahora = new DateTimeOffset(2026, 12, 3, 22, 30, 0, TimeSpan.Zero);
        string Frase(TimeSpan falta, TimeZoneInfo zona) => Textos.ConHasta(ahora + falta, ahora, zona, "hoy {0}", "otro {0}");
        Assert.Equal("hoy 23:50", Frase(TimeSpan.FromMinutes(20), madrid));
        // En UTC aún es el mismo día; en la zona a la que se ha viajado, no.
        Assert.Equal("hoy 23:10", Frase(TimeSpan.FromMinutes(40), TimeZoneInfo.Utc));
        Assert.Equal("otro vie 00:10", Frase(TimeSpan.FromMinutes(40), madrid));
    }

    private static readonly DateTimeOffset Ahora = AldeaDePrueba.HoraDelBoceto;

    internal static Cuenta Una(string id, AppDeCuenta app = AppDeCuenta.Claude, EstadoApp estado = EstadoApp.Abierta, params Sesion[] sesiones) => new()
    {
        Id = id, Nombre = "Claude · " + id, Plan = "Claude Pro", App = app, Sala = app == AppDeCuenta.Claude ? "estudio" : "espacio", Abrir = "Abrir", EstadoApp = estado, Sesiones = [.. sesiones], Uso = [],
    };

    internal static Sesion De(string id, EstadoSesion estado, int hace = 5) => new() { Id = id, Titulo = "Sesión " + id, Estado = estado, Desde = Ahora.AddMinutes(-hace) };

    [Theory]
    [InlineData("Claude · Trabajo 1", "Trabajo 1")]
    [InlineData("Google AI Pro", "Google")]
    [InlineData("Google · Equipo", "Equipo")]
    [InlineData("Mi cuenta", "Mi cuenta")]
    [InlineData("Claude · ", "Claude · ")]
    [InlineData("Claude · Un nombre larguísimo de verdad", "Un nombre larguís…")]
    public void El_nombre_corto(string nombre, string corto) => Assert.Equal(corto, Barrio.Corto(nombre));

    [Fact]
    public void Lo_que_mas_urge_decide_el_estado_de_la_casa()
    {
        var limite = Ahora.AddHours(1);
        Sesion t = De("t", EstadoSesion.Trabajando), e = De("e", EstadoSesion.Espera), l = De("l", EstadoSesion.Libre);
        Assert.Equal(EstadoDeCasa.Espera, Barrio.EstadoDe(Una("a", sesiones: [t, e]) with { Limite = limite }));
        Assert.Equal(EstadoDeCasa.Limite, Barrio.EstadoDe(Una("a", sesiones: [t]) with { Limite = limite }));
        Assert.Equal(EstadoDeCasa.Trabajando, Barrio.EstadoDe(Una("a", sesiones: [l, t])));
        Assert.Equal(EstadoDeCasa.Libre, Barrio.EstadoDe(Una("a", estado: EstadoApp.Cerrada, sesiones: [l])));
        Assert.Equal(EstadoDeCasa.Duerme, Barrio.EstadoDe(Una("a", estado: EstadoApp.SegundoPlano)));
        Assert.Equal(EstadoDeCasa.Cerrada, Barrio.EstadoDe(Una("a", estado: EstadoApp.Cerrada)));
    }

    [Fact]
    public void Con_la_app_cerrada_y_una_sesion_en_la_terminal_la_casa_esta_abierta()
    {
        var v = Barrio.De(Una("a", estado: EstadoApp.Cerrada, sesiones: [De("t", EstadoSesion.Trabajando)]), 0, _ => 0);
        Assert.Equal(LucesDeCasa.Encendidas, v.Luces);
        Assert.Single(v.EnSala.Sesiones);
    }

    [Fact]
    public void Cada_cuenta_tiene_su_casa_y_no_cambia_al_reordenar_ni_al_anadir()
    {
        var (a, b, g) = (Una("a"), Una("b"), Una("g", AppDeCuenta.Antigravity));
        var uno = Barrio.RepartirCasas(new AjustesApp(), [a, b, g]);
        int Casa(AjustesApp x, string id) => x.De(id)!.Casa!.Value;
        Assert.Equal(3, new[] { "a", "b", "g" }.Select(id => Casa(uno, id)).Distinct().Count());
        Assert.Equal(TipoDeCasa.Cupula, DisenoDeCasa.Todas[Casa(uno, "g")].Tipo);
        Assert.All(new[] { "a", "b" }, id => Assert.NotEqual(TipoDeCasa.Cupula, DisenoDeCasa.Todas[Casa(uno, id)].Tipo));

        var dos = Barrio.RepartirCasas(uno, [Una("nueva"), g, b, a]);
        Assert.All(new[] { "a", "b", "g" }, id => Assert.Equal(Casa(uno, id), Casa(dos, id)));
        Assert.DoesNotContain(Casa(dos, "nueva"), new[] { "a", "b", "g" }.Select(id => Casa(uno, id)));
        Assert.Same(dos, Barrio.RepartirCasas(dos, [a, b, g]));
    }

    [Fact]
    public void Con_mas_cuentas_que_casas_se_repite_la_menos_usada()
    {
        var muchas = Enumerable.Range(0, 14).Select(i => Una("c" + i)).ToList();
        var casas = muchas.Select(c => c.Id).Select(id => Barrio.RepartirCasas(new AjustesApp(), muchas).De(id)!.Casa!.Value).GroupBy(x => x).Select(x => x.Count()).ToList();
        Assert.True(casas.Max() - casas.Min() <= 1);
    }
}

public sealed class CarteroTests
{
    private static Cuenta Con(string id, params Sesion[] s) => VecindarioTests.Una(id, sesiones: s);

    private static Sesion Terminada(string id, int hace = 1) => VecindarioTests.De(id, EstadoSesion.Terminado, hace);

    [Fact]
    public void Una_carta_por_sesion_y_una_detras_de_otra()
    {
        var g = new Cartero();
        Assert.Null(g.En(0, quieto: false));
        g.Mirar([Con("a", Terminada("1", 3)), Con("b", Terminada("2", 1))]);
        Assert.Equal(new Vuelo("a", 0), g.En(1000, false));
        g.Mirar([Con("a", Terminada("1", 3)), Con("b", Terminada("2", 1))]);
        Assert.Equal("a", g.En(1500, false)!.Value.IdDeCuenta);
        var fin = 1000 + EscenaDeAldea.MiradaAlVuelo;
        Assert.Equal("b", g.En(fin + 1, false)!.Value.IdDeCuenta);
        // Tras el último, se queda posada en esa casa
        Assert.Equal("b", g.En(fin + 60_000, false)!.Value.IdDeCuenta);
        Assert.Equal("b", g.UltimaTerminada);
    }

    [Fact]
    public void La_que_vuelve_a_trabajar_antes_de_su_vuelo_ya_no_vuela()
    {
        var g = new Cartero();
        g.Mirar([Con("a", Terminada("1", 3), Terminada("2", 1))]);
        g.En(0, false);
        g.Mirar([Con("a", Terminada("1", 3), VecindarioTests.De("2", EstadoSesion.Trabajando))]);
        Assert.Equal(EscenaDeAldea.MiradaAlVuelo + 500, g.En(EscenaDeAldea.MiradaAlVuelo + 500, false)!.Value.Ms);
    }

    [Fact]
    public void Sin_movimiento_se_queda_quieta_mientras_haya_algo_terminado()
    {
        var g = new Cartero();
        g.Mirar([Con("a", Terminada("1"))]);
        Assert.Equal("a", g.En(0, quieto: true)!.Value.IdDeCuenta);
        Assert.Equal(g.En(0, true), g.En(9000, true));
        g.Mirar([Con("a")]);
        Assert.Null(g.En(9100, true));
        // Y al volver el movimiento no vuela lo que ya se vio
        Assert.Null(g.En(9200, false));
    }
}

public sealed class PixelDeAldeaTests
{
    [Theory]
    [InlineData(1920, 1032, 1.0, 3)]
    [InlineData(1440, 900, 1.0, 3)]
    [InlineData(1120, 720, 1.0, 3)]
    [InlineData(2560, 1400, 1.0, 4)]
    [InlineData(1920, 1032, 1.25, 4)]
    [InlineData(1920, 1032, 1.5, 4)]
    [InlineData(2880, 1700, 1.5, 5)]
    [InlineData(2880, 1700, 2.0, 6)]
    [InlineData(3840, 2080, 2.0, 6)]
    [InlineData(3840, 2160, 2.0, 7)]
    public void Pixeles_enteros_en_cualquier_escala(int ancho, int alto, double escala, int p)
    {
        var px = PixelDeAldea.Para(ancho, alto, escala);
        Assert.Equal(p, px.P);
        Assert.Equal(px.P, px.Arte * escala, 9);
        Assert.Equal(Math.Round(px.Interfaz * escala), px.Interfaz * escala, 9);
    }
}

public sealed class FrasesTests
{
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;
    private static readonly DateTimeOffset Ahora = AldeaDePrueba.HoraDelBoceto;

    [Fact]
    public void Las_fechas_de_mas_cerca_a_mas_lejos()
    {
        Assert.Equal("11:52", Frases.Cuando(Ahora.AddMinutes(-49), Ahora, Utc));
        Assert.Equal("mié 11:41", Frases.Cuando(Ahora.AddHours(-25), Ahora, Utc));
        Assert.Equal("26 nov", Frases.Cuando(Ahora.AddDays(-7), Ahora, Utc));
        Assert.Equal("ayer", Frases.CuandoCorto(Ahora.AddHours(-13), Ahora, Utc));
        Assert.Equal("lun", Frases.CuandoCorto(Ahora.AddDays(-3), Ahora, Utc));
        var hoy = new DateTime(2026, 12, 3);
        Assert.Equal("Ayer", Frases.Dia(hoy.AddDays(-1), hoy));
        Assert.Equal("Lunes", Frases.Dia(hoy.AddDays(-3), hoy));
        Assert.Equal("Lunes 23 nov", Frases.Dia(hoy.AddDays(-10), hoy));
    }

    [Fact]
    public void Cada_apunte_dice_lo_suyo()
    {
        Apunte A(TipoDeApunte t) => new(Ahora, "a", t);
        Assert.Equal("empezó «X»", Frases.De(A(TipoDeApunte.Empieza), "X", Utc));
        Assert.Equal("terminó una sesión", Frases.De(A(TipoDeApunte.Terminada), null, Utc));
        Assert.Equal("Una sesión quedó libre", Frases.De(A(TipoDeApunte.Libre), "", Utc));
        Assert.Equal("te pregunta en «X»", Frases.De(A(TipoDeApunte.Espera) with { Pide = Peticion.Pregunta }, "X", Utc));
        Assert.Equal("pide permiso en «X»", Frases.De(A(TipoDeApunte.Espera), "X", Utc));
        Assert.Equal("llegó al límite: sigue a las 14:21", Frases.De(A(TipoDeApunte.Limite) with { Hasta = Ahora.AddMinutes(100) }, null, Utc));
        Assert.Equal("llegó al límite de 5\u00a0h: sigue a las 14:21", Frases.De(A(TipoDeApunte.Limite) with { Hasta = Ahora.AddMinutes(100), Ventana = SerieDeUso.Corta }, null, Utc));
        Assert.StartsWith("llegó al límite: sigue el ", Frases.De(A(TipoDeApunte.Limite) with { Hasta = Ahora.AddDays(-2).AddDays(4) }, null, Utc));
    }

    [Fact]
    public void El_resumen_de_la_barra()
    {
        Assert.Equal("Nadie trabajando", Frases.Resumen([]));
        Assert.Equal("1 agente trabajando · 2 te esperan", Frases.Resumen([VecindarioTests.Una("a", sesiones:
            [VecindarioTests.De("1", EstadoSesion.Trabajando), VecindarioTests.De("2", EstadoSesion.Espera), VecindarioTests.De("3", EstadoSesion.Espera)])]));
    }
}
