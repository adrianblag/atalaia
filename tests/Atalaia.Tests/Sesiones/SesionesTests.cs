using System.Collections.Concurrent;
using System.IO;
using System.Text;
using Atalaia.Abrir;
using Atalaia.Comun;
using Atalaia.Cuentas;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Motor;
using Atalaia.Panel.Vistas;
using Atalaia.Sesiones;
using Atalaia.Tests.Cuentas;

namespace Atalaia.Tests.Sesiones;

/// <summary>Registros con la forma de los de verdad, sin datos del equipo.</summary>
internal static class Registros
{
    public const long Ft = 134420756340501125;
    public const long Ms = 1797602034374;
    public const string Host = "local_0f1e2d3c-4b5a-4968-8776-655443322110";

    public static string Json(int pid = 33360, string? status = "busy", string? waitingFor = null, long ft = Ft, long sua = Ms, string? nombre = "Arreglar el icono", string? host = Host, string? extra = null)
    {
        var b = new StringBuilder("{");
        b.Append($"\"pid\":{pid},\"sessionId\":\"72b85d75-0000-0000-0000-000000000000\",\"cwd\":\"C:\\\\Users\\\\u\\\\Projects\\\\aba\",\"startedAt\":{Ms - 5000},");
        b.Append($"\"procStart\":\"{ft}\",\"version\":\"2.1.352\",\"peerProtocol\":1,\"peerFeatures\":[\"notify_idle\",\"artifact_yield\"],\"kind\":\"interactive\",");
        b.Append("\"entrypoint\":\"claude-desktop\",");
        if (host is not null) b.Append($"\"hostSessionId\":\"{host}\",");
        b.Append("\"pidDomain\":\"win32:equipo\",\"asksForConvertedSkills\":null,\"messagingSocketPath\":\"\\\\\\\\.\\\\pipe\\\\LOCAL\\\\cc-msg-ab\",");
        if (nombre is not null) b.Append($"\"name\":\"{nombre}\",\"nameSince\":{Ms},");
        if (extra is not null) b.Append(extra).Append(',');
        if (status is not null) b.Append($"\"status\":\"{status}\",");
        if (waitingFor is not null) b.Append($"\"waitingFor\":\"{waitingFor}\",");
        b.Append($"\"updatedAt\":{sua},\"statusUpdatedAt\":{sua}}}");
        return b.ToString();
    }

    public static RegistroDeSesion Leido(string json, int pid = 33360)
    {
        var (lectura, r) = LectorDeRegistro.Leer(Encoding.UTF8.GetBytes(json), pid);
        Assert.Equal(LecturaDeRegistro.Bien, lectura);
        return r!;
    }
}

public class LectorDeRegistroTests
{
    [Fact]
    public void LeeUnRegistroReal()
    {
        var r = Registros.Leido(Registros.Json(status: "waiting", waitingFor: "permission prompt"));
        Assert.Equal(33360, r.Pid);
        Assert.Equal(Registros.Ft, r.ProcStart);
        Assert.Equal(Registros.Host, r.HostSessionId);
        Assert.Equal("Arreglar el icono", r.Nombre);
        Assert.Equal("waiting", r.Status);
        Assert.Equal("permission prompt", r.WaitingFor);
        Assert.Equal(Registros.Ms, r.StatusUpdatedAt);
        Assert.Equal("2.1.352", r.Version);
        Assert.Equal("interactive", r.Kind);
    }

    [Fact]
    public void AceptaNumerosComoTextoYTextosComoNumero()
    {
        var r = Registros.Leido("""{"pid":"41","procStart":134420756340501125,"procStartFt":"134420756340501126","statusUpdatedAt":"1797602034374.5","status":"idle"}""");
        Assert.Equal(41, r.Pid);
        Assert.Equal(134420756340501125, r.ProcStart);
        Assert.Equal(134420756340501126, r.ProcStartAlterno);
        Assert.Null(r.StatusUpdatedAt);   // con decimales en un texto no es un entero
        var d = Registros.Leido("""{"pid":7,"statusUpdatedAt":1797602034374.9}""", 7);
        Assert.Equal(1797602034374, d.StatusUpdatedAt);
    }

    [Fact]
    public void ToleraCamposNuevosYTiposRaros()
    {
        var r = Registros.Leido("\uFEFF" + """{"pid":9,"nuevo":{"a":[1,{"b":2}]},"status":{"raro":true},"name":["x"],"tempo":"active","spare":true}""", 9);
        Assert.Null(r.Status);
        Assert.Null(r.Nombre);
        Assert.Equal("active", r.Tempo);
        Assert.True(r.Spare);
    }

    [Fact]
    public void SinPidUsaElDelNombre()
    {
        Assert.Equal(55, Registros.Leido("""{"status":"busy"}""", 55).Pid);
        Assert.Equal(LecturaDeRegistro.NoVale, LectorDeRegistro.Leer("""{"status":"busy"}"""u8, 0).Lectura);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("""{"pid":1,"status":"bu""")]
    [InlineData("""{"pid":1,"status":"busy"}{"pid":1""")]
    [InlineData("""{"pid":1,"peerFeatures":["a",""")]
    public void UnJsonAMediasSeReintenta(string json) =>
        Assert.Equal(LecturaDeRegistro.AMedias, LectorDeRegistro.Leer(Encoding.UTF8.GetBytes(json), 1).Lectura);

    [Theory]
    [InlineData("[1,2]")]
    [InlineData("\"texto\"")]
    public void LoQueNoEsUnObjetoNoVale(string json) =>
        Assert.Equal(LecturaDeRegistro.NoVale, LectorDeRegistro.Leer(Encoding.UTF8.GetBytes(json), 1).Lectura);

    [Theory]
    [InlineData("33360.json", 33360)]
    [InlineData("1.JSON", 1)]
    [InlineData("33360.9f06b527c0510342e8052e2f20c94a51b580fb56c719355c16caa9d79c820175.key", null)]
    [InlineData("33360.json.tmp", null)]
    [InlineData("33360.key.json", null)]
    [InlineData(".json", null)]
    [InlineData("0.json", null)]
    [InlineData("99999999999.json", null)]
    [InlineData("-3.json", null)]
    public void SoloSeLeenLosPidPuntoJson(string nombre, int? pid) => Assert.Equal(pid, VigilanteDeSesiones.PidDe(nombre));
}

public class EstadoDeRegistroTests
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.FromUnixTimeMilliseconds(Registros.Ms + 60_000);
    private static readonly DateTimeOffset Sua = DateTimeOffset.FromUnixTimeMilliseconds(Registros.Ms);

    [Theory]
    [InlineData("busy", null, EstadoSesion.Trabajando, null)]
    [InlineData("shell", null, EstadoSesion.Trabajando, null)]
    [InlineData("idle", null, EstadoSesion.Libre, null)]
    [InlineData("waiting", "permission prompt", EstadoSesion.Espera, Peticion.Permiso)]
    [InlineData("waiting", "input needed", EstadoSesion.Espera, Peticion.Pregunta)]
    [InlineData("waiting", "dialog open", EstadoSesion.Espera, Peticion.Pregunta)]
    [InlineData("WAITING", null, EstadoSesion.Espera, Peticion.Pregunta)]
    public void CadaStatusEsSuEstado(string status, string? waitingFor, EstadoSesion estado, Peticion? pide)
    {
        var e = EstadoDeRegistro.Leer(Registros.Leido(Registros.Json(status: status, waitingFor: waitingFor)), Ahora);
        Assert.Equal(estado, e.Estado);
        Assert.Equal(pide, e.Pide);
        Assert.False(e.SinEstado);
        Assert.Equal(Sua, e.Desde);
    }

    [Theory]
    [InlineData(null, null, EstadoSesion.Libre)]
    [InlineData("pensando", null, EstadoSesion.Libre)]
    [InlineData(null, "active", EstadoSesion.Trabajando)]
    [InlineData(null, "blocked", EstadoSesion.Espera)]
    [InlineData("nuevo", "idle", EstadoSesion.Libre)]
    public void SinStatusConocidoSeAvisaYSeUsaElTempo(string? status, string? tempo, EstadoSesion estado)
    {
        var extra = tempo is null ? null : $"\"tempo\":\"{tempo}\"";
        var e = EstadoDeRegistro.Leer(Registros.Leido(Registros.Json(status: status, extra: extra)), Ahora);
        Assert.True(e.SinEstado);
        Assert.Equal(estado, e.Estado);
    }

    [Fact]
    public void ElDesdeNuncaEsFuturoYTieneRespaldo()
    {
        Assert.Equal(Ahora, EstadoDeRegistro.Leer(Registros.Leido(Registros.Json(sua: Registros.Ms + 3_600_000)), Ahora).Desde);
        var sinFechas = Registros.Leido("""{"pid":3,"status":"busy","startedAt":1797602000000}""", 3);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1797602000000), EstadoDeRegistro.Leer(sinFechas, Ahora).Desde);
        Assert.Equal(Ahora, EstadoDeRegistro.Leer(Registros.Leido("""{"pid":3,"status":"busy","updatedAt":12}""", 3), Ahora).Desde);
    }

    [Fact]
    public void DeTrabajandoALibreHaTerminadoHastaQueSeVe()
    {
        var t0 = Sua;
        var t1 = Sua.AddMinutes(3);
        var nunca = DateTimeOffset.MinValue;
        var libre = new EstadoLeido(EstadoSesion.Libre, null, t1, false);

        // Lo que ya estaba libre al empezar es libre.
        Assert.Equal((EstadoSesion.Libre, t1), EstadoDeRegistro.Seguir(null, libre, nunca));
        // De trabajando a libre: terminado, y lo sigue estando en las vueltas siguientes.
        var terminado = EstadoDeRegistro.Seguir((EstadoSesion.Trabajando, t0), libre, nunca);
        Assert.Equal((EstadoSesion.Terminado, t1), terminado);
        Assert.Equal((EstadoSesion.Terminado, t1), EstadoDeRegistro.Seguir(terminado, libre, nunca));
        // Cerrado el panel después: visto, libre (y libre se queda).
        var visto = EstadoDeRegistro.Seguir(terminado, libre, t1.AddSeconds(1));
        Assert.Equal((EstadoSesion.Libre, t1), visto);
        Assert.Equal((EstadoSesion.Libre, t1), EstadoDeRegistro.Seguir(visto, libre, nunca));
        // Si se cerró antes de que terminara, sigue terminado.
        Assert.Equal(EstadoSesion.Terminado, EstadoDeRegistro.Seguir(terminado, libre, t1.AddSeconds(-1)).Estado);
        // De esperarte a libre (lo has parado tú) no es terminar.
        Assert.Equal(EstadoSesion.Libre, EstadoDeRegistro.Seguir((EstadoSesion.Espera, t0), libre, nunca).Estado);
        // Otro turno libre (otro «desde») ya no es el terminado de antes.
        Assert.Equal(EstadoSesion.Libre, EstadoDeRegistro.Seguir(terminado, libre with { Desde = t1.AddMinutes(1) }, nunca).Estado);
        // Lo demás pasa tal cual.
        var trabajando = new EstadoLeido(EstadoSesion.Trabajando, null, t1, false);
        Assert.Equal((EstadoSesion.Trabajando, t1), EstadoDeRegistro.Seguir(terminado, trabajando, nunca));
    }

    [Theory]
    [InlineData(Registros.Host, Registros.Host)]
    [InlineData("local_abc-DEF-123", "local_abc-DEF-123")]
    [InlineData("local_", null)]
    [InlineData("session_abc", null)]
    [InlineData("local_abc\" --otro", null)]
    [InlineData("local_abc&x=1", null)]
    [InlineData(null, null)]
    public void SoloLosIdsLocalesValenParaElEnlace(string? host, string? id) => Assert.Equal(id, EstadoDeRegistro.IdDeApp(host));

    [Fact]
    public void ElTituloEsElNombreOLaCarpeta()
    {
        Assert.Equal("Arreglar el icono", EstadoDeRegistro.Titulo(Registros.Leido(Registros.Json())));
        Assert.Equal("aba", EstadoDeRegistro.Titulo(Registros.Leido(Registros.Json(nombre: null))));
        Assert.Equal("Claude Code", EstadoDeRegistro.Titulo(Registros.Leido("""{"pid":1}""", 1)));
        Assert.Equal("Dos líneas en una", EstadoDeRegistro.Titulo(Registros.Leido("""{"pid":1,"name":"  Dos líneas\n\t en una "}""", 1)));
    }

    [Theory]
    [InlineData("interactive", false, true)]
    [InlineData("bg", false, true)]
    [InlineData(null, false, true)]
    [InlineData("daemon", false, false)]
    [InlineData("daemon-worker", false, false)]
    [InlineData("interactive", true, false)]
    public void LosServiciosYLasReservasNoSeEnsenan(string? kind, bool spare, bool se) =>
        Assert.Equal(se, EstadoDeRegistro.SeEnsena(new RegistroDeSesion(1, Kind: kind, Spare: spare)));
}

public class CuentaDelCliTests
{
    [Fact]
    public void LeeSoloLaCuentaDeOauthAccount()
    {
        var json = $$$"""{"numStartups":3,"projects":{"C:/x":{"oauthAccount":"no"}},"oauthAccount":{"emailAddress":"a@b.c","accountUuid":"{{{Datos.Uuid.ToUpperInvariant()}}}","organizationUuid":"x"},"z":1}""";
        Assert.Equal((true, Datos.Uuid), CuentaDelCli.Leer(Encoding.UTF8.GetBytes(json)));
        Assert.Equal((true, (string?)null), CuentaDelCli.Leer("""{"oauthAccount":null}"""u8));
        Assert.Equal((true, (string?)null), CuentaDelCli.Leer("""{"oauthAccount":{"accountUuid":"no-es-un-uuid"}}"""u8));
        Assert.Equal((true, (string?)null), CuentaDelCli.Leer("""{"otra":1}"""u8));
        Assert.False(CuentaDelCli.Leer("""{"projects":{"a":"""u8).Leido);
    }

    [Fact]
    public void RecuerdaLaCuentaHastaQueCambiaElArchivo()
    {
        var archivo = Path.Combine(Path.GetTempPath(), "am-cli-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var cli = new CuentaDelCli(archivo);
            Assert.Null(cli.Cuenta());
            File.WriteAllText(archivo, $$$"""{"oauthAccount":{"accountUuid":"{{{Datos.Uuid}}}"}}""");
            Assert.Equal(Datos.Uuid, cli.Cuenta());
            File.WriteAllText(archivo, """{"oauthAccount":{}, "relleno": 1234567}""");
            File.SetLastWriteTimeUtc(archivo, DateTime.UtcNow.AddMinutes(1));
            Assert.Null(cli.Cuenta());
        }
        finally
        {
            File.Delete(archivo);
        }
    }
}

/// <summary>Procesos de mentira: los vivos, con su hora de inicio y su ruta, y el final a mano.</summary>
internal sealed class ProcesosDePrueba : IProcesosVigilados
{
    private readonly ConcurrentDictionary<int, (long Inicio, string? Ruta)> _vivos = new();
    private readonly ConcurrentDictionary<int, List<Action>> _avisos = new();

    public int Aperturas;
    public int Abiertos;

    public void Vivo(int pid, long inicio = Registros.Ft, string? ruta = @"C:\Users\u\AppData\Local\ClaudeProfiles\trabajo2\claude-code\2.1.352\claude.exe") => _vivos[pid] = (inicio, ruta);

    public void Matar(int pid)
    {
        _vivos.TryRemove(pid, out _);
        if (_avisos.TryRemove(pid, out var avisos))
            foreach (var a in avisos) a();
    }

    public IProcesoVigilado? Abrir(int pid)
    {
        Interlocked.Increment(ref Aperturas);
        if (!_vivos.TryGetValue(pid, out var p)) return null;
        Interlocked.Increment(ref Abiertos);
        return new Proceso(this, pid, p.Inicio, p.Ruta);
    }

    private sealed class Proceso(ProcesosDePrueba dueno, int pid, long inicio, string? ruta) : IProcesoVigilado
    {
        public long Inicio { get; } = inicio;
        public string? Ruta { get; } = ruta;
        public void AlTerminar(Action aviso) => dueno._avisos.GetOrAdd(pid, _ => []).Add(aviso);
        public void Dispose() => Interlocked.Decrement(ref dueno.Abiertos);
    }
}

public sealed class VigilanteDeSesionesTests : IDisposable
{
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "am-sesiones-" + Guid.NewGuid().ToString("N"));
    private readonly ProcesosDePrueba _procesos = new();
    private readonly VigilanteDeSesiones _vigilante;
    private readonly List<FotoDeSesiones> _avisos = [];

    public VigilanteDeSesionesTests()
    {
        Directory.CreateDirectory(_carpeta);
        _vigilante = new VigilanteDeSesiones(_carpeta, () => Datos.Uuid, _procesos,
            new RelojFijo(DateTimeOffset.FromUnixTimeMilliseconds(Registros.Ms + 600_000)));
        _vigilante.Cambio += (_, f) => _avisos.Add(f);
    }

    public void Dispose()
    {
        _vigilante.Dispose();
        Directory.Delete(_carpeta, recursive: true);
    }

    // Cada escritura, un milisegundo después de la anterior: dos seguidas pueden caer en el mismo instante del reloj de
    // Windows y, si además ocupan lo mismo («busy» e «idle»), el vigilante no vería el cambio.
    private void Escribir(int pid, string json)
    {
        var ruta = Path.Combine(_carpeta, pid + ".json");
        File.WriteAllText(ruta, json);
        File.SetLastWriteTimeUtc(ruta, _escrito = _escrito.AddMilliseconds(1));
    }

    private DateTime _escrito = DateTime.UtcNow;

    [Fact]
    public void EnseñaLasSesionesVivasConSuEstado()
    {
        _procesos.Vivo(33360);
        Escribir(33360, Registros.Json(status: "waiting", waitingFor: "permission prompt"));
        _vigilante.Vuelta(repasar: true);
        var s = Assert.Single(_vigilante.Actual.Sesiones);
        Assert.Equal($"33360-{Registros.Ft}", s.Clave);
        Assert.Equal(EstadoSesion.Espera, s.Estado);
        Assert.Equal(Peticion.Permiso, s.Pide);
        Assert.Equal(Registros.Host, s.IdDeApp);
        Assert.Equal("Arreglar el icono", s.Titulo);
        Assert.Contains(@"\ClaudeProfiles\trabajo2\", s.Ejecutable);
        Assert.Null(s.CuentaDelCli);   // no es suelta: no se pregunta
        Assert.Single(_avisos);
        // Sin cambios, ni aviso ni otra apertura del proceso.
        _vigilante.Vuelta(repasar: true);
        Assert.Single(_avisos);
        Assert.Equal(1, _procesos.Aperturas);
    }

    [Fact]
    public void LosHuerfanosYLosPidReutilizadosNoSeEnsenan()
    {
        Escribir(100, Registros.Json(pid: 100));           // sin proceso
        _procesos.Vivo(200, inicio: Registros.Ft + 1);     // otro proceso con ese PID
        Escribir(200, Registros.Json(pid: 200));
        _vigilante.Vuelta(repasar: true);
        Assert.Empty(_vigilante.Actual.Sesiones);
        Assert.Equal(0, _procesos.Abiertos);
        // Un huérfano no se vuelve a abrir en cada vuelta: solo si su archivo cambia.
        var aperturas = _procesos.Aperturas;
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(aperturas, _procesos.Aperturas);
    }

    [Fact]
    public void UnProcesoQueMuereSeVaAlMomento()
    {
        _procesos.Vivo(1);
        _procesos.Vivo(2, inicio: Registros.Ft + 10);
        Escribir(1, Registros.Json(pid: 1));
        Escribir(2, Registros.Json(pid: 2, ft: Registros.Ft + 10));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal([1, 2], _vigilante.Actual.Sesiones.Select(s => s.Pid));
        _procesos.Matar(1);   // cierre brusco: el archivo se queda
        _vigilante.Vuelta(repasar: true);
        Assert.Equal([2], _vigilante.Actual.Sesiones.Select(s => s.Pid));
        Assert.Equal(1, _procesos.Abiertos);
        File.Delete(Path.Combine(_carpeta, "2.json"));   // cierre limpio
        _vigilante.Vuelta(repasar: true);
        Assert.Empty(_vigilante.Actual.Sesiones);
        Assert.Equal(0, _procesos.Abiertos);
    }

    [Fact]
    public void UnRegistroAMediasConservaLoAnterior()
    {
        _procesos.Vivo(5);
        Escribir(5, Registros.Json(pid: 5, status: "busy"));
        _vigilante.Vuelta(repasar: true);
        Escribir(5, Registros.Json(pid: 5, status: "idle")[..40]);
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(EstadoSesion.Trabajando, Assert.Single(_vigilante.Actual.Sesiones).Estado);
        Escribir(5, Registros.Json(pid: 5, status: "idle", sua: Registros.Ms + 1000));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(EstadoSesion.Terminado, Assert.Single(_vigilante.Actual.Sesiones).Estado);
    }

    [Fact]
    public void LoTerminadoPasaALibreAlCerrarElPanel()
    {
        _procesos.Vivo(5);
        Escribir(5, Registros.Json(pid: 5, status: "busy"));
        _vigilante.Vuelta(repasar: true);
        Escribir(5, Registros.Json(pid: 5, status: "idle", sua: Registros.Ms + 1000));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(EstadoSesion.Terminado, _vigilante.Actual.Sesiones[0].Estado);
        _vigilante.Vistas(DateTimeOffset.FromUnixTimeMilliseconds(Registros.Ms + 2000));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(EstadoSesion.Libre, _vigilante.Actual.Sesiones[0].Estado);
    }

    [Fact]
    public void LasSueltasLlevanLaCuentaDelCliYLosServiciosNoSalen()
    {
        _procesos.Vivo(7, ruta: @"C:\Users\u\.local\bin\claude.exe");
        Escribir(7, Registros.Json(pid: 7, host: null));
        _procesos.Vivo(8, inicio: Registros.Ft + 1);
        Escribir(8, Registros.Json(pid: 8, ft: Registros.Ft + 1, extra: "\"kind\":\"daemon\""));
        _vigilante.Vuelta(repasar: true);
        var s = Assert.Single(_vigilante.Actual.Sesiones);
        Assert.Null(s.IdDeApp);
        Assert.Equal(Datos.Uuid, s.CuentaDelCli);
    }

    [Theory]
    [InlineData(@"C:\Users\u\AppData\Roaming\npm\node_modules\@anthropic-ai\claude-code\bin\claude.exe", true)]
    [InlineData(@"C:\Users\u\scoop\apps\claude-code\current\claude.exe", true)]
    [InlineData(@"C:\Program Files\nodejs\node.exe", true)]
    [InlineData(@"C:\Program Files\nodejs\node.exe", false)]
    // Como administrador: no se deja leer la ruta, pero está viva.
    [InlineData(null, true)]
    [InlineData(null, false)]
    public void LasDeNpmScoopYNodeSonSueltasAunqueSuCarpetaSeLlameClaudeCode(string? ruta, bool conInicio)
    {
        _procesos.Vivo(7, ruta: ruta);
        var json = Registros.Json(pid: 7, host: null);
        // Sin procStart (otra versión) también se acepta node.exe, que es quien ejecuta un cli.js.
        Escribir(7, conInicio ? json : System.Text.RegularExpressions.Regex.Replace(json, "\"procStart\":\"?[^,\"]*\"?,?", ""));
        _vigilante.Vuelta(repasar: true);
        Assert.Equal(Datos.Uuid, Assert.Single(_vigilante.Actual.Sesiones).CuentaDelCli);
    }

    [Fact]
    public void ConOtraCarpetaDeClaudeCodeSeMiranLasDos()
    {
        const string usuario = @"C:\Users\ana";
        (string Sesiones, string Cuenta) deSiempre = (usuario + @"\.claude\sessions", usuario + @"\.claude.json");
        Assert.Equal([deSiempre], VigilanteDeSesiones.CarpetasDelUsuario(usuario, null).ToArray());
        Assert.Equal([deSiempre], VigilanteDeSesiones.CarpetasDelUsuario(usuario, "relativa").ToArray());
        Assert.Equal([deSiempre], VigilanteDeSesiones.CarpetasDelUsuario(usuario, usuario + @"\.claude\").ToArray());
        Assert.Equal([deSiempre, (@"D:\cfg\sessions", @"D:\cfg\.claude.json")], VigilanteDeSesiones.CarpetasDelUsuario(usuario, @"D:\cfg").ToArray());
    }

    [Fact]
    public void NoAbreLosKeyNiOtrosArchivos()
    {
        _procesos.Vivo(9);
        Escribir(9, Registros.Json(pid: 9));
        var key = Path.Combine(_carpeta, "9." + new string('a', 64) + ".key");
        File.WriteAllText(key, "secreto");
        // Bloqueado del todo: si alguien lo abriera, fallaría.
        using (new FileStream(key, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            _vigilante.Vuelta(repasar: true);
        }
        Assert.Single(_vigilante.Actual.Sesiones);
    }

    // En GitHub Actions, con dos núcleos para todas las pruebas a la vez, solo se mira que llegue.
    private static readonly TimeSpan Plazo = TimeSpan.FromSeconds(Environment.GetEnvironmentVariable("CI") is null ? 1 : 15);

    [Fact]
    public async Task ConElVigiaCadaCambioLlegaEnMenosDeUnSegundo()
    {
        _procesos.Vivo(11);
        var llego = new SemaphoreSlim(0);
        _vigilante.Cambio += (_, _) => llego.Release();
        _vigilante.Iniciar();
        await Task.Delay(200);
        foreach (var (status, estado) in new[] { ("busy", EstadoSesion.Trabajando), ("waiting", EstadoSesion.Espera), ("idle", EstadoSesion.Libre) })
        {
            while (llego.CurrentCount > 0) await llego.WaitAsync();
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            Escribir(11, Registros.Json(pid: 11, status: status, sua: Registros.Ms + reloj.ElapsedTicks));
            while (_vigilante.Actual.Sesiones.FirstOrDefault()?.Estado is var e && e != estado && e != EstadoSesion.Terminado)
                Assert.True(await llego.WaitAsync(Plazo), $"{status}: sin aviso a tiempo");
            Assert.True(reloj.Elapsed < Plazo);
        }
        _procesos.Matar(11);
        Assert.True(await llego.WaitAsync(Plazo));
        Assert.Empty(_vigilante.Actual.Sesiones);
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}

public class RepartoDeSesionesTests
{
    private static SesionDeClaude Sesion(int pid, string? ejecutable, string? host = Registros.Host, EstadoSesion estado = EstadoSesion.Trabajando, string? cli = null) =>
        new($"{pid}-1", pid, ejecutable, host, "s" + pid, estado, DateTimeOffset.UnixEpoch, null, false, Datos.Inicio.AddSeconds(pid), "2.1.352") { CuentaDelCli = cli };

    [Fact]
    public void CadaSesionVaASuCuentaOALaFilaTerminal()
    {
        var descubiertas = System.Collections.Immutable.ImmutableArray.Create(Datos.Claude(null) with { CuentaUuid = Datos.Uuid }, Datos.Claude("trabajo2"), Datos.Google());
        var foto = new FotoDeSesiones([
            Sesion(1, @"C:\Users\u\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc\claude-code\2.1.352\claude.exe"),
            Sesion(2, @"C:\Users\u\AppData\Local\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Local\ClaudeProfiles\Trabajo2\claude-code\2.1.352\claude.exe"),
            Sesion(3, @"C:\Users\u\.local\bin\claude.exe", host: null, cli: Datos.Uuid),
            Sesion(4, @"C:\Users\u\AppData\Local\ClaudeProfiles\desconocido\claude-code\2.1.352\claude.exe"),
        ]);

        var r = EstadoDeCuentas.Repartir(foto, descubiertas, Datos.Rutas);
        Assert.Equal(["1-1", "3-1"], r.PorCuenta["claude"].Select(s => s.Id));
        Assert.Equal(["2-1"], r.PorCuenta["claude:trabajo2"].Select(s => s.Id));
        Assert.False(r.PorCuenta.ContainsKey("google"));
        Assert.Empty(r.Terminal);
        var suelta = r.PorCuenta["claude"][1];
        Assert.True(suelta.EnTerminal);
        Assert.Equal(3, suelta.Pid);
        Assert.False(r.PorCuenta["claude"][0].EnTerminal);

        // Sin cuenta conocida para el CLI suelto: a la fila «Terminal», al final y sin ficha en Ajustes.
        var otra = EstadoDeCuentas.Repartir(new FotoDeSesiones([.. foto.Sesiones.Select(s => s with { CuentaDelCli = null })]), descubiertas, Datos.Rutas);
        Assert.Equal(["3-1"], otra.Terminal.Select(s => s.Id));
        var (estado, fichas) = EstadoDeCuentas.Construir(descubiertas, new Dictionary<string, EstadoApp>(), new Atalaia.Ajustes.AjustesApp(), Datos.HabitacionesDe, otra);
        var ultima = estado.Cuentas[^1];
        Assert.True(ultima.Terminal);
        Assert.Equal(EstadoDeCuentas.IdTerminal, ultima.Id);
        Assert.Equal(EstadoApp.Abierta, ultima.EstadoApp);
        Assert.DoesNotContain(fichas, f => f.Id == EstadoDeCuentas.IdTerminal);
        Assert.Equal(["1-1"], estado.Buscar("claude")!.Sesiones.Select(s => s.Id));
    }

    [Fact]
    public void ClaudeCodeFueraDeUnPerfilNoDesaparece()
    {
        var descubiertas = System.Collections.Immutable.ImmutableArray.Create(Datos.Claude(null) with { CuentaUuid = Datos.Uuid });
        const string npm = @"C:\Users\u\AppData\Roaming\npm\node_modules\@anthropic-ai\claude-code\bin\claude.exe";
        var r = EstadoDeCuentas.Repartir(new FotoDeSesiones(
        [
            Sesion(1, npm, host: null, cli: Datos.Uuid),
            // La de la otra carpeta de Claude Code, con otra cuenta.
            Sesion(2, npm, host: null, cli: "11111111-2222-3333-4444-555555555555"),
            Sesion(3, @"C:\Users\u\scoop\apps\claude-code\current\claude.exe", host: null),
            Sesion(4, @"C:\Program Files\nodejs\node.exe", host: null),
            Sesion(5, ejecutable: null, host: null),
        ]), descubiertas, Datos.Rutas);
        Assert.Equal(["1-1"], r.PorCuenta["claude"].Select(s => s.Id));
        Assert.Equal(["2-1", "3-1", "4-1", "5-1"], r.Terminal.Select(s => s.Id));
        Assert.All(r.Terminal, s => Assert.True(s.EnTerminal));
    }

    [Fact]
    public void LasDeVariasCarpetasSalenJuntasEnOrdenDeEntrada()
    {
        var junta = FotoDeSesiones.Juntar([new([Sesion(1, null), Sesion(4, null)]), new([Sesion(2, null)])]);
        Assert.Equal([1, 2, 4], junta.Sesiones.Select(s => s.Pid));
    }

    [Fact]
    public void SinSesionesNoHayFilaTerminal()
    {
        var (estado, _) = EstadoDeCuentas.Construir([Datos.Claude(null)], new Dictionary<string, EstadoApp>(), new Atalaia.Ajustes.AjustesApp(), Datos.HabitacionesDe,
            EstadoDeCuentas.Repartir(FotoDeSesiones.Vacia, [Datos.Claude(null)], Datos.Rutas));
        Assert.DoesNotContain(estado.Cuentas, c => c.Terminal);
    }
}

public class IrAUnaSesionTests
{
    [Theory]
    [InlineData(Registros.Host, false, "claude://code/continue?session=" + Registros.Host)]
    [InlineData(Registros.Host, true, "claude://code/needs-input?session=" + Registros.Host)]
    [InlineData("local_", false, null)]
    [InlineData("local_a b", false, null)]
    [InlineData("local_a\"&calc", false, null)]
    [InlineData("cse_abc", false, null)]
    [InlineData(null, false, null)]
    public void ElEnlaceSoloLlevaIdsLocales(string? id, bool espera, string? enlace) => Assert.Equal(enlace, AbridorDeApps.EnlaceDeSesion(id, espera));

    [Fact]
    public void LaTarjetaDiceComoIrYAvisaSinEstado()
    {
        var c = new Cuenta
        {
            Id = "claude", Nombre = "Claude · Trabajo 1", Plan = "Claude", App = AppDeCuenta.Claude, Sala = "estudio", Abrir = "Abrir", EstadoApp = EstadoApp.Cerrada,
            Sesiones = [
                new Sesion { Id = "a", Titulo = "En la terminal", Estado = EstadoSesion.Libre, Desde = DateTimeOffset.UnixEpoch, EnTerminal = true, Pid = 3, SinEstado = true },
            ],
        };
        var m = ModeloDeTarjeta.De(c, DateTimeOffset.UnixEpoch.AddMinutes(5), TimeZoneInfo.Utc);
        // Con la app cerrada, las de terminal se enseñan igual.
        Assert.False(m.Cerrada);
        Assert.Null(m.Linea);
        var s = Assert.Single(m.Sesiones);
        Assert.Equal("sin estado", s.Derecha);
        Assert.Contains("no dice su estado", s.Tooltip);
        Assert.EndsWith("Traer su terminal", s.Tooltip);
        Assert.EndsWith("Traer su terminal", s.NombreAccesible);
        // La habitación sigue la regla de la página: cerrada gana a todo (ESQUEMA §9).
        Assert.Equal(EstadoSala.Cerrada, EstadoDeSala.De(c, _ => 0).Sala);
    }
}
