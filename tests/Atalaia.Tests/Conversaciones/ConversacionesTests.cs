using System.IO;
using System.Text;
using System.Text.Json;
using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Conversaciones;
using Atalaia.Estado;
using Atalaia.Panel.Vistas;
using Atalaia.Sesiones;
using Atalaia.Tests.Cuentas;
using Atalaia.Tests.Cuota;
using Atalaia.Tests.Sesiones;

namespace Atalaia.Tests.Conversaciones;

internal static class Conversacion
{
    public const string Principal = "b522b4ee-d1b6-4dc1-8bf7-0773b32c8eda";
    public const string Subagente = "8acb435c-7ba5-49d8-a62c-73907993be90";
    public const long Ms = 1_797_700_000_000;
    public static readonly Anfitrion App = new(25580, 134_400_000_000_000_000, "language_server.exe");
    public static readonly Anfitrion Agy = new(29924, 134_400_000_000_000_001, "agy.EXE");

    // Una entrada real de la app, con los textos largos que el lector no mira.
    public static string Entrada(string evento, string id = Principal, string? raiz = Principal, bool? libre = null) =>
        "{\"artifactDirectoryPath\":\"C:\\\\Users\\\\u\\\\.gemini\\\\antigravity\\\\brain\\\\" + id + "\"," +
        "\"continuationActive\":false,\"conversationId\":\"" + id + "\",\"cwd\":\"c:\\\\Users\\\\u\\\\Projects\\\\calculadora\"," +
        "\"error\":\"\",\"executionNum\":0," + (libre is bool l ? "\"fullyIdle\":" + (l ? "true" : "false") + "," : "") +
        "\"hookEventName\":\"" + evento + "\",\"lastUserInput\":\"Lanza un subagente…\",\"modelName\":\"gemini-4-neon-high\"," +
        "\"finalModelOutput\":\"" + new string('x', 5000) + "\",\"toolCall\":{\"id\":\"t1\",\"name\":\"run_command\",\"args\":{\"a\":[1,2]}}," +
        (raiz is null ? "" : "\"rootConversationId\":\"" + raiz + "\",") + "\"terminationReason\":\"NO_TOOL_CALL\"," +
        "\"transcriptPath\":\"C:\\\\Users\\\\u\\\\.gemini\\\\antigravity\\\\brain\\\\" + id + "\\\\.system_generated\\\\logs\\\\transcript_full.jsonl\"," +
        "\"workspacePaths\":[\"c:\\\\Users\\\\u\\\\Projects\\\\calculadora\"]}";

    public static EntradaDeHook Leer(string json) => FormatoDeConversacion.LeerEntrada(Encoding.UTF8.GetBytes(json))!;

    public static ArchivoDeConversacion Archivo(string id = Principal, string? raiz = null, EstadoDeConversacion estado = EstadoDeConversacion.Trabajando,
        long desde = Ms, long? hora = null, OrigenDeConversacion origen = OrigenDeConversacion.App, Anfitrion? anfitrion = null, string? carpeta = "calculadora") =>
        new(id, raiz ?? id, "PreInvocation", estado, desde, hora ?? desde, origen, carpeta, anfitrion ?? App, null);
}

public class FormatoDeConversacionTests
{
    [Fact]
    public void LeeDeLaEntradaSoloLoQueImporta()
    {
        var e = Conversacion.Leer(Conversacion.Entrada("Stop", Conversacion.Subagente, libre: false));
        Assert.Equal(Conversacion.Subagente, e.Id);
        Assert.Equal(Conversacion.Principal, e.Raiz);
        Assert.Equal("Stop", e.Evento);
        Assert.False(e.FullyIdle);
        Assert.Equal("NO_TOOL_CALL", e.Motivo);
        Assert.Equal("calculadora", e.Carpeta);
        Assert.Contains(@"\antigravity\brain\", e.Transcript);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"conversationId\":\"../../x\"}")]
    [InlineData("{\"conversationId\":42}")]
    [InlineData("{\"hookEventName\":\"Stop\"}")]
    [InlineData("{\"conversationId\":\"abc\"")]
    public void UnaEntradaQueNoValeNoEscribeNada(string json) => Assert.Null(FormatoDeConversacion.LeerEntrada(Encoding.UTF8.GetBytes(json)));

    [Fact]
    public void CadaEventoDejaSuEstadoYConservaElDesde()
    {
        var a = Conversacion.App;
        var inicio = FormatoDeConversacion.Siguiente(null, Conversacion.Leer(Conversacion.Entrada("SessionStart")), "SessionStart", a, OrigenDeConversacion.App, 1000);
        Assert.Equal(EstadoDeConversacion.Libre, inicio.Estado);
        Assert.Equal("calculadora", inicio.Carpeta);

        var paso = Conversacion.Leer(Conversacion.Entrada("PreInvocation"));
        var t1 = FormatoDeConversacion.Siguiente(inicio, paso, "PreInvocation", a, OrigenDeConversacion.App, 2000);
        var t2 = FormatoDeConversacion.Siguiente(t1, paso, "PreInvocation", a, OrigenDeConversacion.App, 3000);
        Assert.Equal((EstadoDeConversacion.Trabajando, 2000L, 3000L), (t2.Estado, t2.Desde, t2.Hora));

        // Stop la deja libre aunque diga que le queda algo de fondo (agy acaba así casi siempre; un subagente tiene su archivo).
        var libre = FormatoDeConversacion.Siguiente(t2, Conversacion.Leer(Conversacion.Entrada("Stop", libre: false)), "Stop", a, OrigenDeConversacion.App, 4000);
        Assert.Equal((EstadoDeConversacion.Libre, 4000L), (libre.Estado, libre.Desde));
        Assert.Equal("NO_TOOL_CALL", libre.Motivo);
        Assert.False(libre.FullyIdle);
        var otraVez = FormatoDeConversacion.Siguiente(libre, Conversacion.Leer(Conversacion.Entrada("Stop", libre: true)), "Stop", a, OrigenDeConversacion.App, 5000);
        Assert.Equal((EstadoDeConversacion.Libre, 4000L), (otraVez.Estado, otraVez.Desde));

        // Un SessionStart de una conversación que ya trabaja no la deja libre; con otro proceso, empieza de nuevo.
        Assert.Equal(EstadoDeConversacion.Trabajando, FormatoDeConversacion.Siguiente(t2, paso, "SessionStart", a, OrigenDeConversacion.App, 6000).Estado);
        var otro = FormatoDeConversacion.Siguiente(t2, paso, "PreInvocation", Conversacion.Agy, OrigenDeConversacion.Agy, 7000);
        Assert.Equal(7000, otro.Desde);
    }

    [Fact]
    public void SinRaizLaPrincipalEsElla()
    {
        var e = Conversacion.Leer(Conversacion.Entrada("PreInvocation", raiz: null));
        Assert.Equal(Conversacion.Principal, FormatoDeConversacion.Siguiente(null, e, "PreInvocation", default, OrigenDeConversacion.Desconocido, 1).Raiz);
    }

    [Fact]
    public void ElArchivoSeEscribeYSeLeeIgual()
    {
        var a = Conversacion.Archivo(raiz: Conversacion.Principal, desde: 10, hora: 20) with { Motivo = "USER_CANCELED", Evento = "Stop", FullyIdle = false };
        var bytes = FormatoDeConversacion.Escribir(a);
        Assert.Equal(a, FormatoDeConversacion.Leer(bytes));
        var json = Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain("\n", json);
        Assert.Contains("\"estado\":\"trabajando\"", json);
    }

    [Fact]
    public void ElLectorEsTolerante()
    {
        var bien = "{\"v\":2,\"id\":\"" + Conversacion.Principal + "\",\"estado\":\"libre\",\"hora\":\"123\",\"pid\":\"7\",\"nuevo\":{\"x\":[1]},\"origen\":\"otro\"}";
        var a = FormatoDeConversacion.Leer(Encoding.UTF8.GetBytes(bien))!;
        Assert.Equal((EstadoDeConversacion.Libre, 123L, 123L, 7, OrigenDeConversacion.Desconocido), (a.Estado, a.Hora, a.Desde, a.Anfitrion.Pid, a.Origen));
        Assert.Equal(Conversacion.Principal, a.Raiz);

        Assert.Null(FormatoDeConversacion.Leer(Encoding.UTF8.GetBytes(bien.Replace("\"v\":2", "\"v\":0"))));
        Assert.Null(FormatoDeConversacion.Leer(Encoding.UTF8.GetBytes(bien.Replace("libre", "espera"))));
        Assert.Null(FormatoDeConversacion.Leer(Encoding.UTF8.GetBytes(bien.Replace(",\"hora\":\"123\"", ""))));
        Assert.Null(FormatoDeConversacion.Leer(Encoding.UTF8.GetBytes(bien[..^1])));
    }

    [Theory]
    [InlineData("agy.EXE", null, OrigenDeConversacion.Agy)]
    [InlineData("language_server.exe", null, OrigenDeConversacion.App)]
    [InlineData("pwsh.exe", @"C:\Users\u\.gemini\antigravity-cli\brain\x\t.jsonl", OrigenDeConversacion.Agy)]
    [InlineData(null, @"C:\Users\u\.gemini\antigravity\brain\x\t.jsonl", OrigenDeConversacion.App)]
    [InlineData(null, @"C:\Users\u\.gemini\antigravity-ide\brain\x\t.jsonl", OrigenDeConversacion.Desconocido)]
    [InlineData(null, null, OrigenDeConversacion.Desconocido)]
    public void ElOrigenSaleDelProcesoYSiNoDelTranscript(string? proceso, string? transcript, OrigenDeConversacion origen) =>
        Assert.Equal(origen, FormatoDeConversacion.Origen(proceso, transcript));

    [Theory]
    [InlineData(@"c:\Users\u\Projects\calculadora\", "calculadora")]
    [InlineData("/home/u/x", "x")]
    [InlineData(@"C:\", null)]
    [InlineData("  ", null)]
    public void ElTituloEsLaCarpeta(string ruta, string? nombre) => Assert.Equal(nombre, FormatoDeConversacion.NombreDeCarpeta(ruta));
}

public sealed class VigilanteDeConversacionesTests : IDisposable
{
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "am-antigravity-" + Guid.NewGuid().ToString("N"));
    private readonly ProcesosDePrueba _procesos = new();
    private readonly RelojManual _reloj = new(DateTimeOffset.FromUnixTimeMilliseconds(Conversacion.Ms + 60_000));
    private readonly VigilanteDeConversaciones _vigilante;
    private readonly List<FotoDeConversaciones> _avisos = [];

    public VigilanteDeConversacionesTests()
    {
        Directory.CreateDirectory(_carpeta);
        _vigilante = new VigilanteDeConversaciones(_carpeta, _procesos, _reloj);
        _vigilante.Cambio += (_, f) => _avisos.Add(f);
        _procesos.Vivo(Conversacion.App.Pid, Conversacion.App.Inicio);
        _procesos.Vivo(Conversacion.Agy.Pid, Conversacion.Agy.Inicio);
    }

    public void Dispose()
    {
        _vigilante.Dispose();
        Directory.Delete(_carpeta, recursive: true);
    }

    private string Ruta(string id) => Path.Combine(_carpeta, id + ".json");

    private void Escribir(ArchivoDeConversacion a) => File.WriteAllBytes(Ruta(a.Id), FormatoDeConversacion.Escribir(a));

    [Fact]
    public void LosSubagentesVanConSuPrincipal()
    {
        Escribir(Conversacion.Archivo(estado: EstadoDeConversacion.Libre, desde: Conversacion.Ms - 5000));
        Escribir(Conversacion.Archivo(Conversacion.Subagente, Conversacion.Principal, desde: Conversacion.Ms, carpeta: "otra"));
        _vigilante.Vuelta(repasar: true);
        var c = Assert.Single(_vigilante.Actual.Conversaciones);
        Assert.Equal("ag-" + Conversacion.Principal, c.Clave);
        Assert.Equal(EstadoSesion.Trabajando, c.Estado);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(Conversacion.Ms), c.Desde);
        Assert.Equal("calculadora", c.Titulo);
        Assert.Equal(1, c.Subagentes);
        Assert.Equal(OrigenDeConversacion.App, c.Origen);
    }

    [Fact]
    public void AlTerminarSuProcesoSeCierraYSeBorra()
    {
        Escribir(Conversacion.Archivo());
        Escribir(Conversacion.Archivo(Conversacion.Subagente, origen: OrigenDeConversacion.Agy, anfitrion: Conversacion.Agy));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(2, _vigilante.Actual.Conversaciones.Length);

        _procesos.Matar(Conversacion.Agy.Pid);
        _vigilante.Vuelta();
        Assert.Equal("ag-" + Conversacion.Principal, Assert.Single(_vigilante.Actual.Conversaciones).Clave);
        Assert.False(File.Exists(Ruta(Conversacion.Subagente)));
        Assert.True(File.Exists(Ruta(Conversacion.Principal)));
    }

    [Fact]
    public void UnPidReutilizadoNoVale()
    {
        Escribir(Conversacion.Archivo(anfitrion: Conversacion.App with { Inicio = 5 }));
        _vigilante.Vuelta(repasar: true);
        Assert.Empty(_vigilante.Actual.Conversaciones);
        Assert.False(File.Exists(Ruta(Conversacion.Principal)));
    }

    [Fact]
    public void LaLibreDeLaAppSeDejaDeVerTrasUnaHoraSinEventos()
    {
        Escribir(Conversacion.Archivo(estado: EstadoDeConversacion.Libre));
        Escribir(Conversacion.Archivo(Conversacion.Subagente, estado: EstadoDeConversacion.Libre, origen: OrigenDeConversacion.Agy, anfitrion: Conversacion.Agy));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(2, _vigilante.Actual.Conversaciones.Length);

        _reloj.Ahora += VigilanteDeConversaciones.SinActividad;
        _vigilante.Vuelta(repasar: true);
        // La de agy sigue (cae al cerrarse agy); la de la app no se enseña, pero su archivo sigue ahí.
        Assert.Equal(OrigenDeConversacion.Agy, Assert.Single(_vigilante.Actual.Conversaciones).Origen);
        Assert.True(File.Exists(Ruta(Conversacion.Principal)));

        // Con un evento nuevo, vuelve.
        var ahora = _reloj.Ahora.ToUnixTimeMilliseconds();
        Escribir(Conversacion.Archivo(desde: ahora));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(2, _vigilante.Actual.Conversaciones.Length);
    }

    [Fact]
    public void TerminadoHastaQueSeVe()
    {
        Escribir(Conversacion.Archivo());
        _vigilante.Vuelta(repasar: true);
        Escribir(Conversacion.Archivo(estado: EstadoDeConversacion.Libre, desde: Conversacion.Ms + 1000));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(EstadoSesion.Terminado, Assert.Single(_vigilante.Actual.Conversaciones).Estado);
        _vigilante.Vistas(_reloj.Ahora);
        _vigilante.Vuelta();
        Assert.Equal(EstadoSesion.Libre, Assert.Single(_vigilante.Actual.Conversaciones).Estado);
    }

    [Fact]
    public void LoQueNoEsNuestroNoSeLee()
    {
        File.WriteAllText(Path.Combine(_carpeta, "basura.json"), "{");
        File.WriteAllText(Path.Combine(_carpeta, "nota.txt"), "x");
        // Un archivo con el id de otra conversación dentro no vale.
        File.WriteAllBytes(Ruta(Conversacion.Subagente), FormatoDeConversacion.Escribir(Conversacion.Archivo()));
        _vigilante.Vuelta(repasar: true);
        Assert.Empty(_vigilante.Actual.Conversaciones);
        Assert.Empty(_avisos);
    }

    [Fact]
    public void OlvidarBorraLoQueDejoElHook()
    {
        Escribir(Conversacion.Archivo());
        File.WriteAllText(Path.Combine(_carpeta, Conversacion.Principal + ".1.tmp"), "{");
        _vigilante.Vuelta(repasar: true);
        _vigilante.Olvidar();
        _vigilante.Vuelta();
        Assert.Empty(_vigilante.Actual.Conversaciones);
        Assert.Empty(Directory.EnumerateFiles(_carpeta));
    }

    [Fact]
    public void ElOrdenEsElDeEntrada()
    {
        Escribir(Conversacion.Archivo(Conversacion.Subagente, desde: Conversacion.Ms + 10));
        Escribir(Conversacion.Archivo(desde: Conversacion.Ms));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(["ag-" + Conversacion.Principal, "ag-" + Conversacion.Subagente], _vigilante.Actual.Conversaciones.Select(c => c.Clave));
        // Un evento nuevo no la cambia de sitio.
        Escribir(Conversacion.Archivo(estado: EstadoDeConversacion.Libre, desde: Conversacion.Ms + 50));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal("ag-" + Conversacion.Principal, _vigilante.Actual.Conversaciones[0].Clave);
    }

    [Fact]
    public void AvisaSoloSiCambia()
    {
        Escribir(Conversacion.Archivo());
        _vigilante.Vuelta(repasar: true);
        _vigilante.Vuelta(repasar: true);
        Assert.Single(_avisos);
    }
}

public sealed class ComplementoDeAntigravityTests : IDisposable
{
    private readonly string _raiz = Path.Combine(Path.GetTempPath(), "am-complemento-" + Guid.NewGuid().ToString("N"));
    private readonly string _plugins;
    private readonly string _origen;

    public ComplementoDeAntigravityTests()
    {
        _plugins = Path.Combine(_raiz, ".gemini", "config", "plugins");
        _origen = Path.Combine(_raiz, "app", "hook");
        Directory.CreateDirectory(_plugins);
        Directory.CreateDirectory(_origen);
        File.WriteAllText(Path.Combine(_origen, ComplementoDeAntigravity.Hook), "hook");
    }

    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    private bool _arranca = true;

    private ComplementoDeAntigravity Nuevo() => new(_plugins, _origen, "0.4.0", exe =>
    {
        Assert.True(File.Exists(exe));
        return _arranca;
    });

    [Fact]
    public void SeInstalaSeMiraYSeQuita()
    {
        var c = Nuevo();
        var cambios = new List<EstadoDelComplemento>();
        c.Cambio += (_, e) => cambios.Add(e);
        Assert.Equal(EstadoDelComplemento.SinInstalar, c.Mirar());

        Assert.True(c.Instalar().Bien);
        Assert.Equal(EstadoDelComplemento.Instalado, c.Estado);
        var carpeta = Path.Combine(_plugins, "atalaia");
        Assert.Equal("hook", File.ReadAllText(Path.Combine(carpeta, ComplementoDeAntigravity.Hook)));
        Assert.Empty(Directory.EnumerateFiles(carpeta, "*.tmp"));

        var datos = Path.Combine(_raiz, ".gemini", "antigravity", "plugin_data", "atalaia");
        Directory.CreateDirectory(datos);
        Assert.True(c.Quitar().Bien);
        Assert.False(Directory.Exists(carpeta));
        Assert.False(Directory.Exists(datos));
        Assert.Equal([EstadoDelComplemento.SinInstalar, EstadoDelComplemento.Instalado, EstadoDelComplemento.SinInstalar], cambios);
    }

    [Fact]
    public void ElHooksJsonLlamaAlHookConPuntoYBarraInvertida()
    {
        using var doc = JsonDocument.Parse(ComplementoDeAntigravity.HooksJson());
        var hook = doc.RootElement.GetProperty("atalaia");
        Assert.False(doc.RootElement.TryGetProperty("$schema", out _));
        Assert.Equal(["SessionStart", "PreInvocation", "Stop"], hook.EnumerateObject().Select(p => p.Name));
        foreach (var evento in hook.EnumerateObject())
        {
            var h = Assert.Single(evento.Value.EnumerateArray().ToList());
            Assert.Equal("command", h.GetProperty("type").GetString());
            Assert.Equal(@".\Atalaia.Hook.exe " + evento.Name, h.GetProperty("command").GetString());
            Assert.Equal(5, h.GetProperty("timeout").GetInt32());
        }
        using var plugin = JsonDocument.Parse(ComplementoDeAntigravity.PluginJson("0.4.0"));
        Assert.Equal("atalaia", plugin.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public void AlArrancarSePoneAlDiaSoloSiEstaInstalado()
    {
        var c = Nuevo();
        c.Mirar(ponerAlDia: true);
        Assert.False(Directory.Exists(c.Carpeta));

        c.Instalar();
        var exe = Path.Combine(c.Carpeta, ComplementoDeAntigravity.Hook);
        File.WriteAllText(Path.Combine(_origen, ComplementoDeAntigravity.Hook), "nuevo");
        // Lo que dejó la 1.1.0, cuando el hook no iba en un solo archivo.
        File.WriteAllText(Path.Combine(c.Carpeta, "Atalaia.Hook.dll"), "vieja");
        var antes = File.GetLastWriteTimeUtc(Path.Combine(c.Carpeta, "hooks.json"));
        Assert.Equal(EstadoDelComplemento.Instalado, Nuevo().Mirar(ponerAlDia: true));
        Assert.Equal("nuevo", File.ReadAllText(exe));
        Assert.Equal(["Atalaia.Hook.exe", "hooks.json", "plugin.json"], Directory.EnumerateFiles(c.Carpeta).Select(Path.GetFileName).Order());
        Assert.Equal(antes, File.GetLastWriteTimeUtc(Path.Combine(c.Carpeta, "hooks.json")));
    }

    [Fact]
    public void SiElHookNoArrancaNoSeQuedaYLoDice()
    {
        _arranca = false;
        var c = Nuevo();
        var r = c.Instalar();
        Assert.False(r.Bien);
        Assert.Contains("antivirus", r.Fallo);
        Assert.False(Directory.Exists(c.Carpeta));
        Assert.Equal(EstadoDelComplemento.SinInstalar, c.Estado);

        // Uno que ya estaba y cuya versión nueva no arranca: el agente no puede quedarse llamándolo.
        _arranca = true;
        c.Instalar();
        File.WriteAllText(Path.Combine(_origen, ComplementoDeAntigravity.Hook), "nuevo");
        _arranca = false;
        Assert.Equal(EstadoDelComplemento.SinInstalar, c.Mirar(ponerAlDia: true));
        Assert.False(File.Exists(Path.Combine(c.Carpeta, "hooks.json")));
    }

    [Fact]
    public void SiElAntivirusSeLlevaElExeSeQuitaElHooksJson()
    {
        var c = Nuevo();
        c.Instalar();
        File.Delete(Path.Combine(c.Carpeta, ComplementoDeAntigravity.Hook));
        Assert.Equal(EstadoDelComplemento.SinInstalar, c.Mirar());
        Assert.False(File.Exists(Path.Combine(c.Carpeta, "hooks.json")));
    }

    [Fact]
    public void ElHookDeVerdadPasaLaPruebaYOtroProgramaNo()
    {
        // Lo compila la solución, con la misma configuración que las pruebas (…\bin\Debug\net10.0-windows).
        var bin = new DirectoryInfo(AppContext.BaseDirectory);
        var hook = Path.Combine(bin.Parent!.Parent!.Parent!.Parent!.Parent!.FullName, "src", "Atalaia.Hook", "bin", bin.Parent.Name, "net10.0");
        var c = new ComplementoDeAntigravity(_plugins, hook);
        Assert.Equal(ResultadoDelComplemento.Hecho, c.Instalar());
        // No es un ejecutable: Windows no lo arranca.
        Assert.False(new ComplementoDeAntigravity(_plugins, _origen).Instalar().Bien);
    }

    [Fact]
    public void BastaConQueExistaLaCarpetaDeGemini()
    {
        Directory.Delete(Path.Combine(_raiz, ".gemini", "config"), recursive: true);
        Assert.True(Nuevo().Instalar().Bien);
    }

    [Fact]
    public void SinAntigravityOSinHookNoInstala()
    {
        Assert.False(new ComplementoDeAntigravity(Path.Combine(_raiz, "no", "config", "plugins"), _origen).Instalar().Bien);
        File.Delete(Path.Combine(_origen, ComplementoDeAntigravity.Hook));
        var r = Nuevo().Instalar();
        Assert.False(r.Bien);
        Assert.Contains("hook", r.Fallo);
        Assert.False(Directory.Exists(Path.Combine(_plugins, "atalaia")));
    }
}

public class ConversacionesEnElPanelTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private static FotoDeConversaciones Foto() => new([
        new ConversacionDeAntigravity("ag-1", OrigenDeConversacion.App, 25580, "calculadora", EstadoSesion.Trabajando, Ahora.AddMinutes(-3), 1),
        new ConversacionDeAntigravity("ag-2", OrigenDeConversacion.Agy, 29924, "atalaia", EstadoSesion.Libre, Ahora, 0),
    ]);

    [Fact]
    public void VanALaCuentaDeGoogle()
    {
        var descubiertas = System.Collections.Immutable.ImmutableArray.Create(Datos.Claude(null), Datos.Google());
        var r = EstadoDeCuentas.Repartir(FotoDeSesiones.Vacia, descubiertas, Datos.Rutas, Foto());
        var suyas = r.PorCuenta["google"];
        Assert.Equal(["ag-1", "ag-2"], suyas.Select(s => s.Id));
        Assert.False(suyas[0].EnTerminal);
        Assert.True(suyas[1].EnTerminal);
        Assert.Equal(29924, suyas[1].Pid);
        Assert.False(r.PorCuenta.ContainsKey("claude"));

        // Sin cuenta de Google, no van a ninguna parte.
        Assert.Empty(EstadoDeCuentas.Repartir(FotoDeSesiones.Vacia, [Datos.Claude(null)], Datos.Rutas, Foto()).PorCuenta);
    }

    [Fact]
    public void ElComplementoSoloEsDeAntigravity()
    {
        var descubiertas = System.Collections.Immutable.ImmutableArray.Create(Datos.Claude(null), Datos.Google());
        var (estado, fichas) = EstadoDeCuentas.Construir(descubiertas, new Dictionary<string, EstadoApp>(), new AjustesApp(), Datos.HabitacionesDe,
            complemento: EstadoDelComplemento.SinInstalar);
        Assert.Equal(EstadoDelComplemento.NoAplica, estado.Buscar("claude")!.Complemento);
        Assert.Equal(EstadoDelComplemento.SinInstalar, estado.Buscar("google")!.Complemento);
        Assert.Equal(EstadoDelComplemento.SinInstalar, fichas.Single(f => f.Id == "google").Complemento);
    }

    [Fact]
    public void LaTarjetaOfreceElComplementoSiFaltaYNoHaySesiones()
    {
        var c = new Cuenta
        {
            Id = "google", Nombre = "Google AI", Plan = "Google AI Pro", App = AppDeCuenta.Antigravity, Sala = "espacio", Abrir = "Abrir Antigravity",
            EstadoApp = EstadoApp.Abierta, Complemento = EstadoDelComplemento.SinInstalar,
        };
        Assert.True(ModeloDeTarjeta.De(c, Ahora, TimeZoneInfo.Utc).OfreceComplemento);
        Assert.False(ModeloDeTarjeta.De(c with { Complemento = EstadoDelComplemento.Instalado }, Ahora, TimeZoneInfo.Utc).OfreceComplemento);
        Assert.False(ModeloDeTarjeta.De(c with { App = AppDeCuenta.Claude }, Ahora, TimeZoneInfo.Utc).OfreceComplemento);

        var sesion = new Sesion { Id = "ag-1", Titulo = "calculadora", Estado = EstadoSesion.Trabajando, Desde = Ahora.AddMinutes(-3) };
        var m = ModeloDeTarjeta.De(c with { Sesiones = [sesion] }, Ahora, TimeZoneInfo.Utc);
        Assert.False(m.OfreceComplemento);
        var s = Assert.Single(m.Sesiones);
        Assert.Equal("arco", s.Glifo);
        Assert.EndsWith("Abrir Antigravity", s.Tooltip);
        Assert.EndsWith("Abrir Antigravity", s.NombreAccesible);
    }
}
