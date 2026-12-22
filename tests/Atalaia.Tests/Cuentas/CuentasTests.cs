using System.IO;
using System.Collections.Immutable;
using System.Text;
using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Estado;
using Atalaia.Procesos;
using Atalaia.Tests.Ajustes;

namespace Atalaia.Tests.Cuentas;

/// <summary>Datos de mentira con la forma de los de verdad (sin nombres del equipo).</summary>
internal static class Datos
{
    public const string Local = @"C:\Users\u\AppData\Local";
    public const string Uuid = "0f1e2d3c-4b5a-4968-8776-655443322110";
    public static readonly DateTime Inicio = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
    public static readonly RutasDeClaude Rutas = new(Local, ruta => ruta.Equals(@"C:\Users\U12345~1\AppData", StringComparison.OrdinalIgnoreCase) ? @"C:\Users\u\AppData" : null);

    // Como en el contrato: clawd tiene tres habitaciones y arco una.
    public static ImmutableArray<string> HabitacionesDe(string ocupante) => ocupante == "clawd" ? ["despacho", "dormitorio", "estudio"] : ["espacio"];

    public static CuentaDescubierta Claude(string? perfil) => new()
    {
        Id = perfil is null ? RutasDeClaude.IdPorDefecto : RutasDeClaude.IdDePerfil(perfil),
        App = AppDeCuenta.Claude,
        NombrePorDefecto = DescubridorDeCuentas.NombreDePerfil(perfil),
        Plan = "Claude",
        Perfil = perfil,
    };

    public static CuentaDescubierta Google(bool gemini = true) => new()
    {
        Id = "google", App = AppDeCuenta.Antigravity, NombrePorDefecto = "Google AI", Plan = "Google AI", Ejecutable = @"C:\x\Antigravity.exe", Gemini = gemini,
    };

    public static ProcesoDeApp App(int pid, string? udd, bool ventana, TipoDeProceso tipo = TipoDeProceso.ClaudeApp) =>
        new(pid, tipo, @"C:\x\claude.exe", udd, Inicio.AddSeconds(pid), ventana);

    public static FotoDeProcesos Foto(params ProcesoDeApp[] procesos) => new([.. procesos], default);
}

public class RutasDeClaudeTests
{
    [Theory]
    [InlineData(null, "claude")]
    [InlineData("", "claude")]
    [InlineData(@"C:\Users\u\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc", "claude")]
    [InlineData(@"c:/users/U/appdata/local/claude-data/CLAUDE_PZS8SXRJXFJJC/", "claude")]
    [InlineData(@"C:\Users\u\AppData\Local\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Local\Claude-Data\claude_pzs8sxrjxfjjc", "claude")]
    [InlineData(@"C:\Users\u\AppData\Local\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude", "claude")]
    [InlineData(@"C:\Users\u\AppData\Local\ClaudeProfiles\trabajo2", "claude:trabajo2")]
    [InlineData(@"""C:\Users\u\AppData\Local\ClaudeProfiles\Trabajo2\\""", "claude:trabajo2")]
    [InlineData(@"C:\Users\u\AppData\Local\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Local\ClaudeProfiles\trabajo2", "claude:trabajo2")]
    [InlineData(@"C:\Users\u\AppData\Local\ClaudeProfiles\x\..\.\personal", "claude:personal")]
    [InlineData(@"\\?\C:\Users\u\AppData\Local\ClaudeProfiles\personal", "claude:personal")]
    [InlineData(@"C:\Users\U12345~1\AppData\Local\ClaudeProfiles\personal", "claude:personal")]
    [InlineData(@"D:\Perfiles\ClaudeProfiles\otro", null)]
    [InlineData(@"C:\Users\u\AppData\Local\ClaudeProfiles", null)]
    [InlineData(@"C:\Users\u\AppData\Local\Claude-Data", null)]
    [InlineData(@"ClaudeProfiles\relativo", null)]
    [InlineData(@"C:\Temp\otra-cosa", null)]
    public void Cada_carpeta_de_datos_es_de_su_perfil(string? carpeta, string? id) => Assert.Equal(id, Datos.Rutas.IdDeCarpetaDeDatos(carpeta));

    [Fact]
    public void Se_abre_con_la_ruta_que_ve_la_app()
    {
        Assert.Equal(@"C:\Users\u\AppData\Local\ClaudeProfiles\trabajo2", Datos.Rutas.RutaParaAbrir("trabajo2"));
        Assert.Equal(@"C:\Users\u\AppData\Local\Microsoft\WindowsApps\claude-desktop.exe", Datos.Rutas.Alias);
    }
}

public class LectorDeConfigClaudeTests
{
    [Fact]
    public void Lee_solo_la_cuenta_y_salta_lo_demas()
    {
        var json = $$"""
            {
              "oauth:tokenCache": "no-se-lee",
              "oauth:tokenCacheV2": { "a": [1, 2, { "b": "no-se-lee" }], "c": null },
              "lastActiveOrgUuid": "11111111-2222-3333-4444-555555555555",
              "lastKnownAccountUuid": "{{Datos.Uuid.ToUpperInvariant()}}",
              "despues": "x"
            }
            """;
        Assert.Equal(Datos.Uuid, LectorDeConfigClaude.CuentaDelPerfil(Encoding.UTF8.GetBytes(json)));
    }

    [Theory]
    [InlineData("""{"lastActiveOrgUuid":"11111111-2222-3333-4444-555555555555"}""")]
    [InlineData("""{"a":{"lastKnownAccountUuid":"0f1e2d3c-4b5a-4968-8776-655443322110"}}""")]
    [InlineData("""{"lastKnownAccountUuid":"no es un uuid"}""")]
    [InlineData("""{"lastKnownAccountUuid":42}""")]
    [InlineData("""{"oauth:tokenCache":"x","lastKnownAcc""")]
    [InlineData("""[]""")]
    [InlineData("")]
    public void Sin_cuenta_clara_no_hay_cuenta(string json) => Assert.Null(LectorDeConfigClaude.CuentaDelPerfil(Encoding.UTF8.GetBytes(json)));
}

public class AppsInstaladasTests
{
    [Fact]
    public void La_ruta_sale_de_la_carpeta_o_del_icono_y_solo_si_el_exe_esta()
    {
        EntradaDeDesinstalacion[] entradas =
        [
            new("Otra app", @"D:\Otra", null),
            new(null, @"D:\Sin nombre", null),
            new("Antigravity 2.42.0", null, @"D:\Apps\Antigravity\Antigravity.exe,0"),
            new("Gemini", @"""D:\Apps\Gemini""", @"""D:\Apps\Gemini\Gemini.exe"",0"),
            new("Rara", "relativa", "x,y"),
        ];
        Assert.Equal(@"D:\Apps\Antigravity\Antigravity.exe", AppsInstaladas.De(entradas, "Antigravity", "Antigravity.exe", _ => true));
        Assert.Equal(@"D:\Apps\Gemini\Gemini.exe", AppsInstaladas.De(entradas, "Gemini", "Gemini.exe", _ => true));
        Assert.Null(AppsInstaladas.De(entradas, "Gemini", "Gemini.exe", _ => false));
        Assert.Null(AppsInstaladas.De(entradas, "Rara", "x.exe", _ => true));
    }
}

public class DescubridorDeCuentasTests
{
    private static string Archivo(string ruta, string texto = "", DateTime? escrito = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        File.WriteAllText(ruta, texto);
        if (escrito is { } e) File.SetLastWriteTimeUtc(ruta, e);
        return ruta;
    }

    // Sin mirar las apps instaladas en el equipo que ejecuta las pruebas.
    private static Descubrimiento Descubrir(CarpetaTemporal carpeta, bool claude = true, Func<string, string, string?>? instalada = null) =>
        new DescubridorDeCuentas(new RutasDeClaude(carpeta.Ruta), programas: carpeta.Archivo("nada"), claudeInstalado: () => claude, instalada: instalada ?? ((_, _) => null)).Descubrir();

    [Fact]
    public void El_perfil_por_defecto_es_la_carpeta_en_la_que_la_app_ha_escrito_lo_ultimo()
    {
        using var carpeta = new CarpetaTemporal();
        var rutas = new RutasDeClaude(carpeta.Ruta);
        var (datos, paquete) = (rutas.PerfilesPorDefecto[0], rutas.PerfilesPorDefecto[1]);
        // Windows deja la del paquete vacía aunque la app use la otra: no cuenta.
        Directory.CreateDirectory(paquete);
        Assert.Null(rutas.PerfilPorDefecto());
        Archivo(Path.Combine(datos, "config.json"), "{}", Datos.Inicio);
        Assert.Equal(datos, rutas.PerfilPorDefecto());
        Archivo(Path.Combine(paquete, "config.json"), "{}", Datos.Inicio.AddDays(-1));
        Assert.Equal(datos, rutas.PerfilPorDefecto());
        Archivo(Path.Combine(paquete, "Local State"), "{}", Datos.Inicio.AddDays(1));
        Assert.Equal(paquete, rutas.PerfilPorDefecto());
    }

    [Fact]
    public void Claude_instalado_y_sin_abrir_da_su_cuenta_sin_estrenar()
    {
        using var carpeta = new CarpetaTemporal();
        var (cuentas, apps) = Descubrir(carpeta);
        var c = Assert.Single(cuentas);
        Assert.Equal(("claude", true, null, null), (c.Id, c.SinEstrenar, c.Carpeta, c.CuentaUuid));
        Assert.Equal(new AppsDelEquipo(InstalacionDeClaude.Actual, Antigravity: false, Gemini: false), apps);
        var (estado, fichas) = EstadoDeCuentas.Construir(cuentas, new Dictionary<string, EstadoApp>(), AjustesApp.PorDefecto, Datos.HabitacionesDe, apps: apps);
        Assert.True(estado.Cuentas[0].SinEstrenar);
        Assert.Equal(PasoDeCuenta.SinEstrenar, fichas[0].Preparacion.Paso);
        Assert.Same(apps, estado.Apps);

        Archivo(Path.Combine(new RutasDeClaude(carpeta.Ruta).PerfilesPorDefecto[1], "config.json"), $$"""{"lastKnownAccountUuid":"{{Datos.Uuid}}"}""");
        c = Assert.Single(Descubrir(carpeta).Cuentas);
        Assert.Equal((false, Datos.Uuid), (c.SinEstrenar, c.CuentaUuid));
    }

    [Fact]
    public void Sin_cuentas_dice_que_apps_hay()
    {
        using var carpeta = new CarpetaTemporal();
        Assert.Equal(new AppsDelEquipo(InstalacionDeClaude.No, false, false), Descubrir(carpeta, claude: false).Apps);

        // Del Claude clásico queda la carpeta al desinstalarlo: cuenta si está el programa.
        Directory.CreateDirectory(Path.Combine(carpeta.Ruta, "AnthropicClaude", "app-1.0.0"));
        Assert.Equal(InstalacionDeClaude.No, Descubrir(carpeta, claude: false).Apps.Claude);
        Archivo(Path.Combine(carpeta.Ruta, "AnthropicClaude", "app-1.0.1", "claude.exe"));
        Archivo(DeGemini(carpeta));
        var (cuentas, apps) = Descubrir(carpeta, claude: false);
        Assert.Empty(cuentas);
        Assert.Equal(new AppsDelEquipo(InstalacionDeClaude.Clasica, Antigravity: false, Gemini: true), apps);
    }

    [Fact]
    public void Antigravity_y_Gemini_en_otra_carpeta_salen_de_lo_que_dice_Windows()
    {
        using var carpeta = new CarpetaTemporal();
        var (cuentas, apps) = Descubrir(carpeta, claude: false, (nombre, exe) => $@"D:\Apps\{nombre}\{exe}");
        var c = Assert.Single(cuentas);
        Assert.Equal((@"D:\Apps\Antigravity\Antigravity.exe", true), (c.Ejecutable, c.Gemini));
        Assert.Equal(new AppsDelEquipo(InstalacionDeClaude.No, true, true), apps);
    }

    private static string DeGemini(CarpetaTemporal carpeta) => Path.Combine(carpeta.Ruta, "Google", "Gemini", "Gemini.exe");

    [Theory]
    [InlineData(null, "Claude · Principal")]
    [InlineData("trabajo2", "Claude · Trabajo 2")]
    [InlineData("personal", "Claude · Personal")]
    [InlineData("mi-perfil_B", "Claude · Mi perfil B")]
    [InlineData("v2x", "Claude · V 2x")]
    [InlineData("2026", "Claude · 2026")]
    public void Los_nombres_por_defecto(string? carpeta, string nombre) => Assert.Equal(nombre, DescubridorDeCuentas.NombreDePerfil(carpeta));

    [Fact]
    public void Junta_las_dos_rutas_lee_la_cuenta_y_ve_Antigravity_y_Gemini()
    {
        using var carpeta = new CarpetaTemporal();
        var rutas = new RutasDeClaude(carpeta.Ruta);
        Archivo(Path.Combine(rutas.PerfilesPorDefecto[0], "config.json"), $$"""{"oauth:tokenCache":"t","lastKnownAccountUuid":"{{Datos.Uuid}}"}""");
        Archivo(Path.Combine(rutas.PerfilesDelPaquete, "trabajo2", "config.json"), "{}");
        Archivo(Path.Combine(rutas.PerfilesDelPaquete, "Personal", "config.json"), $$"""{"lastKnownAccountUuid":"{{Datos.Uuid}}"}""");
        // En la ruta de verdad, «personal» solo tiene una carpeta de ayuda y «suelto» se creó fuera del contenedor.
        Directory.CreateDirectory(Path.Combine(rutas.PerfilesReales, "personal", "scratch-workspaces"));
        Archivo(Path.Combine(rutas.PerfilesReales, "suelto", "claude_desktop_config.json"), "{}");
        Directory.CreateDirectory(Path.Combine(rutas.PerfilesReales, "vacio"));
        Archivo(Path.Combine(carpeta.Ruta, "Programs", "antigravity", "Antigravity.exe"));
        Archivo(DeGemini(carpeta));

        var cuentas = Descubrir(carpeta).Cuentas;

        Assert.Equal(["claude", "claude:personal", "claude:suelto", "claude:trabajo2", "google"], cuentas.Select(c => c.Id));
        Assert.Equal(["Claude · Principal", "Claude · Personal", "Claude · Suelto", "Claude · Trabajo 2", "Google AI"], cuentas.Select(c => c.NombrePorDefecto));
        Assert.Equal([Datos.Uuid, Datos.Uuid, null, null, null], cuentas.Select(c => c.CuentaUuid));
        Assert.Equal("Personal", cuentas[1].Perfil);
        Assert.True(cuentas[4].Gemini);
        // La cuenta no va al registro.
        Assert.DoesNotContain(Datos.Uuid, cuentas[0].ToString());

        // Sin Claude Desktop instalado no hay cuentas de Claude; sin Gemini, la tarjeta no lo ofrece.
        File.Delete(DeGemini(carpeta));
        var sinClaude = Descubrir(carpeta, claude: false).Cuentas;
        Assert.Equal([("google", false)], sinClaude.Select(c => (c.Id, c.Gemini)));
    }
}

public class EstadoDeCuentasTests
{
    [Fact]
    public void El_estado_de_cada_app_sale_de_sus_procesos()
    {
        var estados = EstadoDeCuentas.EstadosDeApp(Datos.Foto(
            Datos.App(1, null, ventana: true),
            Datos.App(2, Datos.Local + @"\ClaudeProfiles\personal", ventana: false),
            // El que pasa los argumentos a la instancia viva y sale: no tapa la ventana de la otra.
            Datos.App(3, Datos.Local + @"\ClaudeProfiles\trabajo2", ventana: true),
            Datos.App(4, Datos.Local + @"\ClaudeProfiles\TRABAJO2", ventana: false),
            Datos.App(5, @"C:\Temp\otra", ventana: true),
            Datos.App(6, null, ventana: false, TipoDeProceso.ClaudeCode),
            Datos.App(7, null, ventana: false, TipoDeProceso.Antigravity)), Datos.Rutas);
        Assert.Equal(
            new Dictionary<string, EstadoApp> { ["claude"] = EstadoApp.Abierta, ["claude:personal"] = EstadoApp.SegundoPlano, ["claude:trabajo2"] = EstadoApp.Abierta, ["google"] = EstadoApp.SegundoPlano },
            estados);
    }

    [Fact]
    public void Las_cuentas_nuevas_reciben_una_habitacion_libre_de_su_ocupante()
    {
        ImmutableArray<CuentaDescubierta> cuentas = [Datos.Claude(null), Datos.Claude("a"), Datos.Claude("b"), Datos.Claude("c"), Datos.Google()];
        var ajustes = AjustesApp.PorDefecto.Incluir([new AjustesDeCuenta("claude:a") { Sala = "dormitorio" }]);
        var faltan = EstadoDeCuentas.AjustesQueFaltan(cuentas, ajustes, Datos.HabitacionesDe);
        Assert.Equal([("claude", "despacho"), ("claude:b", "estudio"), ("claude:c", "despacho"), ("google", "espacio")], faltan.Select(a => (a.Id, a.Sala)));
        Assert.Empty(EstadoDeCuentas.AjustesQueFaltan(cuentas, ajustes.Incluir(faltan), Datos.HabitacionesDe));
    }

    [Fact]
    public void El_panel_sigue_los_ajustes_y_Ajustes_ve_tambien_las_ocultas()
    {
        ImmutableArray<CuentaDescubierta> cuentas = [Datos.Claude(null), Datos.Claude("trabajo2"), Datos.Claude("nuevo"), Datos.Google()];
        var ajustes = AjustesApp.PorDefecto.Incluir(
        [
            new AjustesDeCuenta("google") { Sala = "espacio" },
            new AjustesDeCuenta("claude:trabajo2") { Nombre = "Claude · Empresa", Sala = "ya-no-existe" },
            new AjustesDeCuenta("claude") { Oculta = true, Sala = "estudio" },
            new AjustesDeCuenta("claude:borrada"),
        ]);
        var estados = new Dictionary<string, EstadoApp> { ["claude:trabajo2"] = EstadoApp.SegundoPlano };

        var (estado, fichas) = EstadoDeCuentas.Construir(cuentas, estados, ajustes, Datos.HabitacionesDe);

        Assert.Equal(["google", "claude:trabajo2", "claude:nuevo"], estado.Cuentas.Select(c => c.Id));
        Assert.Equal(["google", "claude:trabajo2", "claude", "claude:nuevo"], fichas.Select(f => f.Id));
        var empresa = estado.Cuentas[1];
        Assert.Equal(("Claude · Empresa", "despacho", EstadoApp.SegundoPlano, "Abrir Claude con la cuenta Empresa"), (empresa.Nombre, empresa.Sala, empresa.EstadoApp, empresa.Abrir));
        Assert.Equal(("Abrir Antigravity", true, "Google AI"), (estado.Cuentas[0].Abrir, estado.Cuentas[0].Gemini, estado.Cuentas[0].Plan));
        Assert.Equal((EstadoApp.Cerrada, "Claude · Nuevo"), (estado.Cuentas[2].EstadoApp, estado.Cuentas[2].Nombre));
        Assert.True(fichas[2].Oculta);
        Assert.Equal("estudio", fichas[2].Sala);
        Assert.All(estado.Cuentas, c => Assert.True(c.Sesiones.IsEmpty && c.Uso.IsEmpty && c.Error is null && c.Limite is null));

        var (otra, _) = EstadoDeCuentas.Construir(cuentas, estados, ajustes, Datos.HabitacionesDe);
        Assert.True(EstadoDeCuentas.Iguales(estado, otra));
        Assert.False(EstadoDeCuentas.Iguales(estado, EstadoDeCuentas.Construir(cuentas, new Dictionary<string, EstadoApp>(), ajustes, Datos.HabitacionesDe).Estado));
    }

    [Fact]
    public void Se_abre_con_la_misma_ruta_que_lleva_la_instancia_viva()
    {
        ImmutableArray<CuentaDescubierta> cuentas = [Datos.Claude(null), Datos.Claude("trabajo2"), Datos.Claude("personal"), Datos.Google()];
        var viva = @"c:\users\u\appdata\local\claudeprofiles\Trabajo2\";
        var foto = Datos.Foto(Datos.App(1, viva, ventana: true));

        Assert.Equal(viva, EstadoDeCuentas.Destino("claude:trabajo2", cuentas, foto, Datos.Rutas)!.DirectorioDeDatos);
        Assert.Equal(Datos.Local + @"\ClaudeProfiles\personal", EstadoDeCuentas.Destino("claude:personal", cuentas, foto, Datos.Rutas)!.DirectorioDeDatos);
        Assert.Null(EstadoDeCuentas.Destino("claude", cuentas, foto, Datos.Rutas)!.DirectorioDeDatos);
        Assert.Equal(@"C:\x\Antigravity.exe", EstadoDeCuentas.Destino("google", cuentas, foto, Datos.Rutas)!.Ejecutable);
        Assert.Null(EstadoDeCuentas.Destino("claude:otra", cuentas, foto, Datos.Rutas));
    }
}

public class FuenteDeCuentasTests
{
    private sealed class DescubridorFijo(params CuentaDescubierta[] cuentas) : IDescubridorDeCuentas
    {
        public ImmutableArray<CuentaDescubierta> Cuentas { get; set; } = [.. cuentas];

        public AppsDelEquipo Apps { get; set; } = new(InstalacionDeClaude.Actual, true, true);

        public int Veces { get; private set; }

        public Descubrimiento Descubrir()
        {
            Veces++;
            return new Descubrimiento(Cuentas, Apps);
        }
    }

    [Fact]
    public void Publica_en_el_hilo_de_la_interfaz_solo_lo_que_cambia_y_guarda_los_ajustes_de_las_nuevas()
    {
        var hilo = new ColaDeAvisos();
        using var almacen = new AlmacenDeAjustes(null, hilo);
        var descubridor = new DescubridorFijo(Datos.Claude(null), Datos.Google());
        var foto = Datos.Foto();
        using var fuente = new FuenteDeCuentas(hilo, almacen, Datos.HabitacionesDe, Datos.Rutas, descubridor, () => foto);
        var publicadas = new List<Instantanea>();
        var fichas = 0;
        fuente.Cambio += (_, e) => publicadas.Add(e);
        fuente.FichasCambiadas += (_, _) => fichas++;

        fuente.Sondear();
        Assert.Empty(publicadas);
        hilo.Ejecutar();
        Assert.Equal(["claude", "google"], publicadas[^1].Cuentas.Select(c => c.Id));
        Assert.Equal([("claude", "despacho"), ("google", "espacio")], almacen.Actuales.PorCuenta.Select(a => (a.Id, a.Sala)));
        Assert.Equal(2, fuente.Fichas.Length);
        var antes = (publicadas.Count, fichas);

        // Nada cambia: nada se publica.
        fuente.Sondear();
        hilo.Ejecutar();
        Assert.Equal(antes, (publicadas.Count, fichas));

        // La app se abre: se publica.
        foto = Datos.Foto(Datos.App(1, null, ventana: true));
        fuente.Sondear();
        hilo.Ejecutar();
        Assert.Equal(EstadoApp.Abierta, publicadas[^1].Cuentas[0].EstadoApp);

        // Un cambio de ajustes se ve sin esperar al sondeo.
        almacen.Cambiar(a => a.ConNombre("google", "Google · Casa").ConOculta("claude", true));
        hilo.Ejecutar();
        Assert.Equal([("google", "Google · Casa")], publicadas[^1].Cuentas.Select(c => (c.Id, c.Nombre)));
        Assert.True(fuente.Fichas.Single(f => f.Id == "claude").Oculta);
        Assert.Equal(1, descubridor.Veces);
    }

    [Fact]
    public void Un_perfil_en_marcha_que_no_conoce_hace_buscar_otra_vez()
    {
        var hilo = new ColaDeAvisos();
        using var almacen = new AlmacenDeAjustes(null, hilo);
        var descubridor = new DescubridorFijo(Datos.Claude(null));
        var reloj = new RelojDePrueba();
        var foto = Datos.Foto();
        using var fuente = new FuenteDeCuentas(hilo, almacen, Datos.HabitacionesDe, Datos.Rutas, descubridor, () => foto, reloj);

        fuente.Sondear();
        descubridor.Cuentas = [Datos.Claude(null), Datos.Claude("nuevo")];
        foto = Datos.Foto(Datos.App(1, Datos.Local + @"\ClaudeProfiles\nuevo", ventana: true));
        fuente.Sondear();
        Assert.Equal(1, descubridor.Veces);
        reloj.Pasar(TimeSpan.FromSeconds(6));
        fuente.Sondear();
        fuente.Sondear();
        hilo.Ejecutar();
        Assert.Equal(2, descubridor.Veces);
        Assert.Equal(EstadoApp.Abierta, fuente.Instantanea.Cuentas.Single(c => c.Id == "claude:nuevo").EstadoApp);
        Assert.Equal("dormitorio", almacen.Actuales.De("claude:nuevo")!.Sala);
    }

    [Fact]
    public void Una_cuenta_sin_estrenar_en_marcha_hace_buscar_su_carpeta_enseguida()
    {
        var hilo = new ColaDeAvisos();
        using var almacen = new AlmacenDeAjustes(null, hilo);
        var descubridor = new DescubridorFijo(Datos.Claude(null) with { SinEstrenar = true });
        var reloj = new RelojDePrueba();
        var foto = Datos.Foto();
        using var fuente = new FuenteDeCuentas(hilo, almacen, Datos.HabitacionesDe, Datos.Rutas, descubridor, () => foto, reloj);
        fuente.Sondear();
        reloj.Pasar(TimeSpan.FromSeconds(6));
        fuente.Sondear();
        Assert.Equal(1, descubridor.Veces);

        foto = Datos.Foto(Datos.App(1, null, ventana: true));
        descubridor.Cuentas = [Datos.Claude(null)];
        fuente.Sondear();
        fuente.Sondear();
        hilo.Ejecutar();
        Assert.Equal(2, descubridor.Veces);
        Assert.False(fuente.Instantanea.Cuentas[0].SinEstrenar);
    }

    [Fact]
    public void Instalar_una_app_que_no_da_cuentas_tambien_se_publica()
    {
        var hilo = new ColaDeAvisos();
        using var almacen = new AlmacenDeAjustes(null, hilo);
        var descubridor = new DescubridorFijo { Apps = new AppsDelEquipo(InstalacionDeClaude.No, false, false) };
        using var fuente = new FuenteDeCuentas(hilo, almacen, Datos.HabitacionesDe, Datos.Rutas, descubridor, () => Datos.Foto());
        Assert.Null(fuente.Instantanea.Apps);
        fuente.Sondear();
        hilo.Ejecutar();
        Assert.Equal(descubridor.Apps, fuente.Instantanea.Apps);

        descubridor.Apps = descubridor.Apps with { Gemini = true };
        fuente.PanelVisible = true;
        fuente.Sondear();
        hilo.Ejecutar();
        Assert.True(fuente.Instantanea.Apps!.Gemini);
    }

    [Fact]
    public void En_reposo_no_rehace_nada_ni_avisa_y_si_sale_lo_mismo_tampoco_avisa()
    {
        var hilo = new ColaDeAvisos();
        using var almacen = new AlmacenDeAjustes(null, hilo);
        var descubridor = new DescubridorFijo(Datos.Claude(null), Datos.Google());
        var foto = Datos.Foto(Datos.App(1, null, ventana: true));
        using var fuente = new FuenteDeCuentas(hilo, almacen, Datos.HabitacionesDe, Datos.Rutas, descubridor, () => foto);
        var avisos = 0;
        fuente.Cambio += (_, _) => avisos++;
        fuente.FichasCambiadas += (_, _) => avisos++;
        fuente.Sondear();
        hilo.Ejecutar();
        var (calculos, avisados) = (fuente.Calculos, avisos);
        Assert.Equal(2, avisados);

        // Nada cambia: ni se calcula ni se avisa.
        for (var i = 0; i < 5; i++) fuente.Sondear();
        hilo.Ejecutar();
        Assert.Equal((calculos, avisados), (fuente.Calculos, avisos));

        // Un ajuste general no es de las cuentas: tampoco.
        almacen.Cambiar(a => a with { General = a.General with { Terminado = false } });
        hilo.Ejecutar();
        Assert.Equal(calculos, fuente.Calculos);

        // Las mismas cuentas, otra vez: se queda la lista de antes y no cuenta como cambio.
        descubridor.Cuentas = [Datos.Claude(null), Datos.Google()];
        fuente.PanelVisible = true;
        fuente.Sondear();
        hilo.Ejecutar();
        Assert.Equal(2, descubridor.Veces);
        Assert.Equal(calculos, fuente.Calculos);

        // Otra foto con lo mismo: se rehace, pero sale igual y no se avisa.
        foto = Datos.Foto(Datos.App(1, null, ventana: true));
        fuente.Sondear();
        hilo.Ejecutar();
        Assert.Equal((calculos + 1, avisados), (fuente.Calculos, avisos));

        // Un cambio de verdad (la ventana se oculta): se rehace y se avisa.
        foto = Datos.Foto(Datos.App(1, null, ventana: false));
        fuente.Sondear();
        hilo.Ejecutar();
        Assert.Equal(calculos + 2, fuente.Calculos);
        Assert.Equal(EstadoApp.SegundoPlano, fuente.Instantanea.Cuentas[0].EstadoApp);
        Assert.True(avisos > avisados);
    }

    [Fact]
    public void El_temporizador_sondea_al_empezar_cuando_se_le_pide_y_para_al_cerrar()
    {
        var hilo = new ColaDeAvisos();
        using var almacen = new AlmacenDeAjustes(null, hilo);
        var foto = Datos.Foto();
        var veces = 0;
        var fuente = new FuenteDeCuentas(hilo, almacen, Datos.HabitacionesDe, Datos.Rutas, new DescubridorFijo(Datos.Claude(null)),
            () => { Interlocked.Increment(ref veces); return foto; });

        // Antes de empezar, pedir un sondeo no hace nada.
        fuente.SondearYa();
        Thread.Sleep(100);
        Assert.Equal(0, Volatile.Read(ref veces));

        fuente.Iniciar();
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref veces) >= 1, 5000));
        // El siguiente turno sería a los 10 s: este llega antes porque se pide.
        fuente.SondearYa();
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref veces) >= 2, 5000));

        fuente.Dispose();
        var alCerrar = Volatile.Read(ref veces);
        fuente.SondearYa();
        Thread.Sleep(200);
        Assert.Equal(alCerrar, Volatile.Read(ref veces));
    }

    private sealed class RelojDePrueba : TimeProvider
    {
        private DateTimeOffset _ahora = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _ahora;

        public void Pasar(TimeSpan tiempo) => _ahora += tiempo;
    }
}
