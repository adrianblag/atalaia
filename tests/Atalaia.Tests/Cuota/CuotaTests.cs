using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Cuota;
using Atalaia.Estado;
using Atalaia.Panel.Vistas;
using Atalaia.Tests.Cuentas;

namespace Atalaia.Tests.Cuota;

/// <summary>Respuestas con la forma de las de verdad, sin datos de ninguna cuenta.</summary>
internal static class Respuestas
{
    public const string Uuid = "0f1e2d3c-4b5a-4968-8776-655443322110";
    public const string Otra = "11111111-2222-3333-4444-555555555555";

    public static string Claude(string limites = Limites, bool disponible = true, string suscripcion = "\"pro\"") =>
        "{\"type\":\"control_response\",\"response\":{\"subtype\":\"success\",\"request_id\":\"" + LectorDeClaude.IdDePeticion + "\",\"response\":{" +
        "\"session\":{\"total_cost_usd\":0,\"model_usage\":{}},\"subscription_type\":" + suscripcion + ",\"rate_limits_available\":" + (disponible ? "true" : "false") +
        ",\"rate_limits\":" + (disponible ? limites : "null") + ",\"behaviors\":null}}}";

    public const string Limites =
        "{\"five_hour\":{\"utilization\":11,\"resets_at\":\"2026-12-18T19:10:00+00:00\",\"utilization_precise\":11,\"limit_dollars\":null}," +
        "\"seven_day\":{\"utilization\":62,\"resets_at\":\"2026-12-19T07:00:00+00:00\"},\"seven_day_opus\":null,\"tangelo\":null,\"model_scoped\":[]," +
        "\"limits\":[{\"kind\":\"session\",\"group\":\"session\",\"percent\":11,\"resets_at\":\"2026-12-18T19:10:00+00:00\",\"severity\":\"normal\",\"is_active\":false,\"scope\":null,\"percent_precise\":11}," +
        "{\"kind\":\"weekly_all\",\"group\":\"weekly\",\"percent\":62,\"resets_at\":\"2026-12-19T07:00:00+00:00\",\"severity\":\"normal\",\"is_active\":true,\"scope\":null,\"percent_precise\":61.2}]," +
        "\"meter\":{\"show_from\":70,\"warning\":75,\"critical\":90},\"nimbus_quill\":{\"x\":[1,2]}}";

    public const string Agy =
        "{\"conversation_id\":\"\",\"status\":\"SUCCESS\",\"response\":\"Gemini Models\\tWeekly…\",\"num_turns\":0,\"usage\":{\"total_tokens\":0}," +
        "\"command\":{\"name\":\"usage\",\"data\":{\"description\":\"…\",\"groups\":[" +
        "{\"name\":\"Gemini Models\",\"buckets\":[{\"id\":\"gemini-weekly\",\"window\":\"weekly\",\"remaining_fraction\":0.98902428150177,\"reset_time\":\"2026-12-21T14:08:25Z\"}," +
        "{\"id\":\"gemini-5h\",\"window\":\"5h\",\"remaining_fraction\":1,\"reset_time\":\"2026-12-18T19:44:08Z\"}]}," +
        "{\"name\":\"Claude and GPT models\",\"buckets\":[{\"id\":\"3p-weekly\",\"window\":\"weekly\",\"remaining_fraction\":1},{\"id\":\"3p-5h\",\"window\":\"5h\",\"remaining_fraction\":1,\"reset_time\":\"1970-01-01T00:00:00Z\"}]}]}}}";

    public static string ClaudeJson(string? uuid = Uuid, long? leidoMs = null) =>
        "{\"numStartups\":1,\"oauthAccount\":{\"emailAddress\":\"x@y.z\"" + (uuid is null ? "" : ",\"accountUuid\":\"" + uuid + "\"") + ",\"displayName\":\"X\"}," +
        "\"cachedFeatureFlags\":{\"a\":{\"b\":[1,2,{\"c\":null}]}}" +
        (leidoMs is { } ms ? ",\"cachedUsageUtilization\":{\"fetchedAtMs\":" + ms + ",\"accountUuid\":\"" + uuid + "\",\"utilization\":{\"five_hour\":null}}" : "") + "}";
}

public sealed class LectoresTests
{
    private static readonly DateTimeOffset Cinco = new(2026, 12, 18, 19, 10, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Semana = new(2026, 12, 19, 7, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Claude_lee_las_ventanas_de_limits_y_el_plan()
    {
        var r = LectorDeClaude.Leer("{\"type\":\"system\",\"subtype\":\"init\"}\n" + Respuestas.Claude() + "\n");
        Assert.True(r.Entendida && r.Disponible);
        var l = r.Lectura!;
        Assert.Equal([("5 h", 11, Cinco), ("Semana", 62, Semana)], l.Ventanas.Select(v => (v.Etiqueta, v.Porcentaje!.Value, v.Reinicio!.Value)));
        Assert.Equal("Claude Pro", l.Plan);
        Assert.Null(l.Limite);
    }

    [Fact]
    public void Claude_sin_sesion_no_tiene_uso()
    {
        var r = LectorDeClaude.Leer(Respuestas.Claude(disponible: false, suscripcion: "null"));
        Assert.True(r.Entendida);
        Assert.False(r.Disponible);
        Assert.Null(r.Lectura);
        // Debería darlo y esta vez no lo trae: no es lo mismo.
        r = LectorDeClaude.Leer(Respuestas.Claude("null"));
        Assert.True(r.Entendida && r.Disponible && r.Lectura is null);
    }

    [Fact]
    public void Claude_limites_de_modelo_limite_y_ventana_sin_empezar()
    {
        const string limites = "{\"limits\":[" +
            "{\"group\":\"weekly\",\"percent\":100,\"resets_at\":\"2026-12-19T07:00:00+00:00\",\"scope\":null}," +
            "{\"group\":\"weekly\",\"percent\":40.5,\"resets_at\":\"2026-12-20T07:00:00Z\",\"scope\":{\"model\":{\"display_name\":\"Fable\"}}}," +
            "{\"group\":\"session\",\"percent\":0,\"resets_at\":null,\"scope\":null}," +
            "{\"group\":\"otra\",\"percent\":5}]}";
        var l = LectorDeClaude.Leer(Respuestas.Claude(limites, suscripcion: "\"team\"")).Lectura!;
        Assert.Equal(["5 h", "Semana", "Fable semana"], l.Ventanas.Select(v => v.Etiqueta));
        Assert.True(l.Ventanas[0].SinEmpezar);
        Assert.Null(l.Ventanas[0].Porcentaje);
        Assert.Equal(41, l.Ventanas[2].Porcentaje);
        Assert.Equal(Semana, l.Limite);
        Assert.Equal("Claude Team", l.Plan);
    }

    [Fact]
    public void Claude_sin_limits_usa_five_hour_y_seven_day()
    {
        const string limites = "{\"five_hour\":{\"utilization\":150,\"resets_at\":\"2026-12-18T19:10:00+00:00\"},\"seven_day\":{\"utilization\":3.5,\"resets_at\":\"2026-12-19T07:00:00Z\"}}";
        var l = LectorDeClaude.Leer(Respuestas.Claude(limites)).Lectura!;
        Assert.Equal([("5 h", 100), ("Semana", 4)], l.Ventanas.Select(v => (v.Etiqueta, v.Porcentaje!.Value)));
        Assert.Equal(Cinco, l.Limite);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hola\n{roto")]
    [InlineData("{\"type\":\"control_response\",\"response\":{\"subtype\":\"success\",\"request_id\":\"otra\"}}")]
    [InlineData("{\"type\":\"control_response\",\"response\":{\"subtype\":\"error\",\"request_id\":\"atalaia-uso\",\"error\":\"no\"}}")]
    public void Claude_lo_que_no_es_la_respuesta_no_se_entiende(string salida)
    {
        var r = LectorDeClaude.Leer(salida);
        Assert.False(r.Entendida);
        Assert.NotNull(r.Fallo);
    }

    [Fact]
    public void Agy_lee_gemini_y_deja_los_grupos_sin_usar_en_una_nota()
    {
        var r = LectorDeAgy.Leer(Respuestas.Agy);
        Assert.True(r.Entendida);
        var l = r.Lectura!;
        Assert.Equal(["Gemini 5 h", "Gemini semana"], l.Ventanas.Select(v => v.Etiqueta));
        // Con todo por gastar, la de 5 h no ha empezado aunque traiga reset_time (el «si empezaras ahora»).
        Assert.True(l.Ventanas[0].SinEmpezar);
        Assert.Equal((1, new DateTimeOffset(2026, 12, 21, 14, 8, 25, TimeSpan.Zero)), (l.Ventanas[1].Porcentaje!.Value, l.Ventanas[1].Reinicio!.Value));
        Assert.Equal("Claude y GPT: sin usar", l.Nota);
        Assert.Null(l.Limite);
    }

    [Fact]
    public void Agy_agotado_es_el_limite_y_un_grupo_usado_lleva_barras()
    {
        var salida = Respuestas.Agy.Replace("\"remaining_fraction\":0.98902428150177", "\"remaining_fraction\":0.00001", StringComparison.Ordinal)
            .Replace("{\"id\":\"3p-weekly\",\"window\":\"weekly\",\"remaining_fraction\":1}", "{\"id\":\"3p-weekly\",\"window\":\"weekly\",\"remaining_fraction\":0.5,\"reset_time\":\"2026-12-22T10:00:00Z\"}", StringComparison.Ordinal);
        var l = LectorDeAgy.Leer(salida).Lectura!;
        Assert.Equal(["Gemini 5 h", "Gemini semana", "Claude y GPT 5 h", "Claude y GPT semana"], l.Ventanas.Select(v => v.Etiqueta));
        Assert.Equal(100, l.Ventanas[1].Porcentaje);
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 14, 8, 25, TimeSpan.Zero), l.Limite);
        Assert.Equal(50, l.Ventanas[3].Porcentaje);
        Assert.Null(l.Nota);
    }

    [Theory]
    [InlineData("{\"status\":\"ERROR\",\"response\":\"You are not logged in. Run agy login.\"}", true)]
    [InlineData("Please sign in to continue", true)]
    [InlineData("{\"status\":\"ERROR\",\"response\":\"quota service unavailable\"}", false)]
    [InlineData("{\"status\":\"SUCCESS\",\"command\":{\"data\":{\"groups\":[]}}}", false)]
    // Un fallo de red también habla de entrar: no quiere decir que falte la sesión.
    [InlineData("{\"status\":\"ERROR\",\"response\":\"failed to refresh login: Post \\\"https://example.com/token\\\": dial tcp: lookup example.com: no such host\"}", false)]
    [InlineData("<html><head><title>Hotel WiFi</title></head><body>Please sign in</body></html>", false)]
    [InlineData("407 Proxy Authentication Required: log in to continue", false)]
    [InlineData("login: tls: failed to verify certificate: x509: certificate signed by unknown authority", false)]
    public void Agy_los_fallos_dicen_si_falta_la_sesion(string salida, bool sinSesion)
    {
        var r = LectorDeAgy.Leer(salida);
        Assert.False(r.Entendida);
        Assert.Equal(sinSesion, r.SinSesion);
    }

    [Fact]
    public void Agy_sin_ninguna_ventana_es_un_plan_sin_uso()
    {
        Assert.True(LectorDeAgy.Leer("{\"status\":\"SUCCESS\",\"command\":{\"data\":{\"groups\":[]}}}").PlanSinUso);
        Assert.False(LectorDeAgy.Leer("{\"status\":\"ERROR\",\"response\":\"quota service unavailable\"}").PlanSinUso);
    }

    [Fact]
    public void Config_da_la_cuenta_y_cuando_se_leyo_el_uso_sin_nada_mas()
    {
        const long ms = 1797602034374;
        var d = ConfigDeClaudeCode.Leer(Encoding.UTF8.GetBytes(Respuestas.ClaudeJson(leidoMs: ms)));
        Assert.Equal(Respuestas.Uuid, d.CuentaUuid);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(ms), d.UsoLeidoEn);
        Assert.Equal(new ConfigDeClaudeCode.Datos(null, null), ConfigDeClaudeCode.Leer(Encoding.UTF8.GetBytes("{\"oauthAccount\":{\"accountUuid\":\"no\"}}")));
        Assert.Equal(new ConfigDeClaudeCode.Datos(null, null), ConfigDeClaudeCode.Leer("{\"oauthAc"u8));
    }

    [Theory]
    [InlineData("CLAUDECODE", true)]
    [InlineData("CLAUDE_CODE_OAUTH_TOKEN", true)]
    [InlineData("claude_config_dir", true)]
    [InlineData("ANTHROPIC_BASE_URL", true)]
    [InlineData("AGY_CLI_X", true)]
    [InlineData("CLAUDE_CODE_CERT_STORE", false)]
    [InlineData("claude_code_client_cert", false)]
    [InlineData("NODE_EXTRA_CA_CERTS", false)]
    [InlineData("HTTPS_PROXY", false)]
    [InlineData("PATH", false)]
    [InlineData("LOCALAPPDATA", false)]
    public void El_entorno_se_limpia_de_lo_que_cambia_a_quien_se_habla(string variable, bool fuera) =>
        Assert.Equal(fuera, EjecutorDeProcesos.SeQuita(variable));

    [Theory]
    [InlineData("proxy.example.com:8080", "http://proxy.example.com:8080")]
    [InlineData("http://proxy.example.com:8080/", "http://proxy.example.com:8080")]
    [InlineData("http=a.example.com:80;https=b.example.com:443;socks=c.example.com:1080", "http://b.example.com:443")]
    [InlineData("http=a.example.com:80", null)]
    [InlineData("socks=c.example.com:1080", null)]
    [InlineData("ftp://c.example.com", null)]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void El_proxy_de_Windows_para_la_web(string? servidor, string? proxy) => Assert.Equal(proxy, ProxyDeWindows.ParaLaWeb(servidor));

    [Fact]
    public void El_proxy_de_Windows_solo_se_pasa_si_no_se_dice_otro()
    {
        var entorno = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { ["CLAUDECODE"] = "1", ["PATH"] = "x" };
        EjecutorDeProcesos.Preparar(entorno, () => "http://proxy:8080");
        Assert.Equal(["HTTPS_PROXY", "NO_PROXY", "PATH"], entorno.Keys.Order());
        Assert.Equal("http://proxy:8080", entorno["HTTPS_PROXY"]);

        entorno = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { ["https_proxy"] = "http://otro:1" };
        EjecutorDeProcesos.Preparar(entorno, () => "http://proxy:8080");
        Assert.Equal("http://otro:1", Assert.Single(entorno).Value);

        entorno = [];
        EjecutorDeProcesos.Preparar(entorno, () => null);
        Assert.Empty(entorno);
    }

    [Fact]
    public void Programas_elige_el_claude_code_mas_nuevo_verificado()
    {
        var raiz = Directory.CreateTempSubdirectory("am-programas-");
        try
        {
            string Exe(string perfil, string version, bool verificado)
            {
                var c = Path.Combine(raiz.FullName, perfil, "claude-code", version, "abc");
                Directory.CreateDirectory(c);
                File.WriteAllText(Path.Combine(c, "claude.exe"), "");
                if (verificado) File.WriteAllText(Path.Combine(c, ".verified"), "");
                return Path.Combine(c, "claude.exe");
            }
            Exe(@"Claude-Data\claude_pzs8sxrjxfjjc", "2.1.351", true);
            var buena = Exe(@"ClaudeProfiles\trabajo2", "2.1.352", true);
            Exe(@"ClaudeProfiles\personal", "2.1.360", false);
            Directory.CreateDirectory(Path.Combine(raiz.FullName, @"ClaudeProfiles\personal\claude-code\predownload-version"));
            var p = new Programas(raiz.FullName, raiz.FullName, path: "");
            Assert.Equal(buena, p.ClaudeCode());
            Assert.Null(p.Agy());
        }
        finally
        {
            raiz.Delete(recursive: true);
        }
    }
}

public sealed class ClaudeCodeSueltoTests : IDisposable
{
    private readonly DirectoryInfo _raiz = Directory.CreateTempSubdirectory("am-sueltos-");
    private readonly Dictionary<string, Version?> _versiones = [];

    public void Dispose() => _raiz.Delete(recursive: true);

    private string Exe(string ruta, string? version)
    {
        var exe = Path.Combine(_raiz.FullName, ruta);
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        File.WriteAllText(exe, "");
        _versiones[exe] = version is null ? null : Version.Parse(version);
        return exe;
    }

    private Programas Programas(string path = "") => new(Path.Combine(_raiz.FullName, "local"), _raiz.FullName, path, Path.Combine(_raiz.FullName, "roaming"), exe => _versiones.GetValueOrDefault(exe));

    [Theory]
    [InlineData(@".local\bin\claude.exe")]
    [InlineData(@"roaming\npm\node_modules\@anthropic-ai\claude-code\bin\claude.exe")]
    [InlineData(@"scoop\apps\claude-code\current\claude.exe")]
    [InlineData(@"local\Microsoft\WinGet\Packages\Anthropic.ClaudeCode_Microsoft.Winget.Source_8wekyb3d8bbwe\claude.exe")]
    public void Se_encuentra_donde_lo_deja_cada_instalador(string ruta)
    {
        var exe = Exe(ruta, "2.1.300.0");
        Assert.Equal(exe, Programas().ClaudeCode());
    }

    [Fact]
    public void Entre_todos_gana_el_mas_nuevo_y_lo_que_no_es_Claude_Code_no_vale()
    {
        var delPerfil = Exe(@"local\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude\claude-code\2.1.352\h\claude.exe", null);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(delPerfil)!, ".verified"), "");
        Exe(@".local\bin\claude.exe", "2.1.352.0");
        Assert.Equal(delPerfil, Programas().ClaudeCode());
        var nuevo = Exe(@"path\claude.exe", "2.1.354.0");
        // Claude Desktop en el PATH: otro producto. Y el alias de la tienda abre la app.
        Exe(@"otra\claude.exe", null);
        Exe(@"Microsoft\WindowsApps\claude.exe", "9.0.0.0");
        var path = string.Join(';', new[] { "otra", @"Microsoft\WindowsApps", "path" }.Select(c => Path.Combine(_raiz.FullName, c)).Append("relativa").Append("\"\""));
        Assert.Equal(nuevo, Programas(path).ClaudeCode());
    }
}

public sealed class EjecutorDeProcesosTests
{
    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Fact]
    public async Task Lee_la_salida_y_el_codigo()
    {
        var r = await new EjecutorDeProcesos().EjecutarAsync(new OrdenDeProceso(Cmd, ["/d", "/c", "echo hola & exit 3"], Path.GetTempPath()));
        Assert.Equal((3, "hola"), (r.Codigo, r.Salida.Trim()));
    }

    [Fact]
    public async Task Un_hijo_que_se_queda_la_tuberia_no_lo_deja_esperando()
    {
        // ping sigue 20 s con la salida heredada después de que cmd acabe.
        var orden = new OrdenDeProceso(Cmd, ["/d", "/c", "echo hola & start /b ping -n 20 127.0.0.1"], Path.GetTempPath());
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var r = await new EjecutorDeProcesos().EjecutarAsync(orden);
        Assert.InRange(reloj.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(10));
        Assert.StartsWith("hola", r.Salida, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_entrada_viva_se_lee_mientras_corre_y_se_le_contesta()
    {
        // Lo que hace «claude auth login»: pide un código, espera la línea y acaba.
        var entrada = System.Threading.Channels.Channel.CreateUnbounded<string>();
        var visto = new System.Text.StringBuilder();
        var orden = new OrdenDeProceso(Cmd, ["/d", "/v:on", "/c", "echo pega el codigo& set /p x=& echo recibido !x!"], Path.GetTempPath())
        {
            Limite = TimeSpan.FromSeconds(20),
            EntradaViva = entrada.Reader,
            AlEscribir = t =>
            {
                lock (visto)
                {
                    visto.Append(t);
                    if (visto.ToString().Contains("pega el codigo", StringComparison.Ordinal)) entrada.Writer.TryWrite("abc");
                }
            },
        };
        var r = await new EjecutorDeProcesos().EjecutarAsync(orden);
        Assert.Contains("recibido abc", r.Salida, StringComparison.Ordinal);
        Assert.Contains("recibido abc", visto.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Al_cerrar_la_entrada_viva_el_programa_ve_el_final()
    {
        var entrada = System.Threading.Channels.Channel.CreateUnbounded<string>();
        entrada.Writer.Complete();
        var orden = new OrdenDeProceso(Cmd, ["/d", "/c", "set /p x= & echo fin"], Path.GetTempPath()) { Limite = TimeSpan.FromSeconds(20), EntradaViva = entrada.Reader };
        Assert.Contains("fin", (await new EjecutorDeProcesos().EjecutarAsync(orden)).Salida, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Se_pasa_del_limite_y_se_mata()
    {
        var orden = new OrdenDeProceso(Cmd, ["/d", "/c", "ping -n 20 127.0.0.1"], Path.GetTempPath()) { Limite = TimeSpan.FromMilliseconds(500) };
        await Assert.ThrowsAsync<TiempoAgotadoException>(() => new EjecutorDeProcesos().EjecutarAsync(orden));
    }
}

/// <summary>Un reloj que se mueve a mano.</summary>
internal sealed class RelojManual(DateTimeOffset inicio) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = inicio;

    public override DateTimeOffset GetUtcNow() => Ahora;
}

/// <summary>Un ejecutor que apunta lo que se le pide y contesta lo que se le diga.</summary>
internal sealed class EjecutorDePrueba : IEjecutorDeProcesos
{
    public List<OrdenDeProceso> Ordenes { get; } = [];
    public Func<OrdenDeProceso, SalidaDeProceso> Contestar { get; set; } = _ => new SalidaDeProceso(0, "", "", TimeSpan.Zero);
    public Action<OrdenDeProceso>? AlEjecutar { get; set; }

    public Task<SalidaDeProceso> EjecutarAsync(OrdenDeProceso orden, CancellationToken cancelar = default)
    {
        Ordenes.Add(orden);
        AlEjecutar?.Invoke(orden);
        return Task.FromResult(Contestar(orden));
    }
}

public sealed class ClaudeCodeDeLaAppTests : IDisposable
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 18, 16, 0, 0, TimeSpan.Zero);
    private readonly DirectoryInfo _raiz = Directory.CreateTempSubdirectory("am-claude-");
    private readonly EjecutorDePrueba _ejecutor = new();
    private readonly ClaudeCodeDeLaApp _claude;

    public ClaudeCodeDeLaAppTests()
    {
        var cc = Path.Combine(_raiz.FullName, "local", "Claude-Data", "x", "claude-code", "2.1.352", "h");
        Directory.CreateDirectory(cc);
        File.WriteAllText(Path.Combine(cc, "claude.exe"), "");
        File.WriteAllText(Path.Combine(cc, ".verified"), "");
        _claude = new ClaudeCodeDeLaApp(_ejecutor, new Programas(Path.Combine(_raiz.FullName, "local"), _raiz.FullName, ""), Path.Combine(_raiz.FullName, "cuentas"), new RelojManual(Ahora));
    }

    public void Dispose() => _raiz.Delete(recursive: true);

    private string Carpeta => _claude.CarpetaDe("claude:trabajo2");

    [Fact]
    public async Task Sin_Claude_Code_no_es_un_fallo()
    {
        ConSesion();
        var claude = new ClaudeCodeDeLaApp(_ejecutor, new Programas(Path.Combine(_raiz.FullName, "nada"), _raiz.FullName, ""), Path.Combine(_raiz.FullName, "cuentas"));
        Assert.Equal(TipoDeLectura.SinPrograma, (await claude.LeerAsync("claude:trabajo2", null)).Tipo);
        Assert.Equal(TipoDeLectura.SinPrograma, (await new AgyDeLaApp(_ejecutor, new Programas(_raiz.FullName, _raiz.FullName, ""), _raiz.FullName).LeerAsync(CancellationToken.None)).Tipo);
        Assert.Empty(_ejecutor.Ordenes);
    }

    private void ConSesion(string? uuid = Respuestas.Uuid, DateTimeOffset? leido = null)
    {
        Directory.CreateDirectory(Carpeta);
        File.WriteAllText(Path.Combine(Carpeta, ".credentials.json"), "{}");
        File.WriteAllText(Path.Combine(Carpeta, ".claude.json"), Respuestas.ClaudeJson(uuid, (leido ?? Ahora).ToUnixTimeMilliseconds()));
    }

    [Fact]
    public void La_carpeta_de_cada_cuenta_es_su_id_sin_dos_puntos() =>
        Assert.Equal(("claude", "claude-trabajo2"), (Path.GetFileName(_claude.CarpetaDe("claude")), Path.GetFileName(Carpeta)));

    [Fact]
    public async Task Sin_credenciales_no_se_lanza_nada()
    {
        var r = await _claude.LeerAsync("claude:trabajo2", Respuestas.Uuid);
        Assert.Equal(TipoDeLectura.SinSesion, r.Tipo);
        Assert.Empty(_ejecutor.Ordenes);
    }

    [Fact]
    public async Task Lee_con_su_carpeta_y_la_peticion_de_uso()
    {
        ConSesion();
        _ejecutor.Contestar = _ => new SalidaDeProceso(0, Respuestas.Claude(), "", TimeSpan.Zero);
        var r = await _claude.LeerAsync("claude:trabajo2", Respuestas.Uuid);
        Assert.Equal((TipoDeLectura.Leido, true), (r.Tipo, r.Fresco));
        Assert.Equal(["5 h", "Semana"], r.Lectura!.Ventanas.Select(v => v.Etiqueta));
        var o = Assert.Single(_ejecutor.Ordenes);
        Assert.Equal(Carpeta, o.Entorno["CLAUDE_CONFIG_DIR"]);
        Assert.Equal(Carpeta, o.Carpeta);
        Assert.Equal(LectorDeClaude.Peticion, o.Entrada);
        Assert.Contains("stream-json", o.Argumentos);
    }

    [Fact]
    public async Task Un_dato_que_no_se_ha_renovado_es_un_fallo_con_dato()
    {
        ConSesion(leido: Ahora.AddMinutes(-25));
        _ejecutor.Contestar = _ => new SalidaDeProceso(0, Respuestas.Claude(), "", TimeSpan.Zero);
        var r = await _claude.LeerAsync("claude:trabajo2", Respuestas.Uuid);
        Assert.Equal((TipoDeLectura.Leido, false, Ahora.AddMinutes(-25)), (r.Tipo, r.Fresco, r.DatoDe!.Value));
        Assert.NotNull(r.Causa);
    }

    [Fact]
    public async Task La_sesion_de_otra_cuenta_se_dice()
    {
        ConSesion(uuid: Respuestas.Otra);
        _ejecutor.Contestar = _ => new SalidaDeProceso(0, Respuestas.Claude(), "", TimeSpan.Zero);
        Assert.Equal(TipoDeLectura.OtraCuenta, (await _claude.LeerAsync("claude:trabajo2", Respuestas.Uuid)).Tipo);
        // Si el perfil no dice su cuenta, vale cualquiera.
        Assert.Equal(TipoDeLectura.Leido, (await _claude.LeerAsync("claude:trabajo2", null)).Tipo);
    }

    [Fact]
    public async Task Sin_uso_pregunta_si_hay_sesion()
    {
        ConSesion();
        var conSesion = false;
        _ejecutor.Contestar = o => o.Argumentos[0] == "auth"
            ? new SalidaDeProceso(conSesion ? 0 : 1, $"{{\"loggedIn\": {(conSesion ? "true" : "false")}, \"authMethod\": \"none\"}}", "", TimeSpan.Zero)
            : new SalidaDeProceso(0, Respuestas.Claude(disponible: false, suscripcion: "null"), "", TimeSpan.Zero);
        // Hay permiso guardado, pero ya no vale.
        Assert.Equal(TipoDeLectura.Caducada, (await _claude.LeerAsync("claude:trabajo2", Respuestas.Uuid)).Tipo);
        conSesion = true;
        // Con sesión y sin límites: es el plan.
        Assert.Equal(TipoDeLectura.PlanSinUso, (await _claude.LeerAsync("claude:trabajo2", Respuestas.Uuid)).Tipo);
        Assert.Equal(["auth", "status", "--json"], _ejecutor.Ordenes[^1].Argumentos);
    }

    [Fact]
    public async Task Un_uso_que_deberia_estar_y_no_viene_es_un_fallo_y_uno_sin_ventanas_es_el_plan()
    {
        ConSesion();
        var limites = "null";
        _ejecutor.Contestar = o => o.Argumentos[0] == "auth"
            ? new SalidaDeProceso(0, "{\"loggedIn\": true}", "", TimeSpan.Zero)
            : new SalidaDeProceso(0, Respuestas.Claude(limites, suscripcion: "\"enterprise\""), "", TimeSpan.Zero);
        Assert.Equal(TipoDeLectura.Fallo, (await _claude.LeerAsync("claude:trabajo2", Respuestas.Uuid)).Tipo);
        limites = "{\"five_hour\":null,\"seven_day\":null,\"limits\":[]}";
        var r = await _claude.LeerAsync("claude:trabajo2", Respuestas.Uuid);
        Assert.Equal((TipoDeLectura.PlanSinUso, "Claude Enterprise"), (r.Tipo, r.Lectura!.Plan));
    }

    [Fact]
    public async Task Un_proceso_que_no_contesta_o_no_se_lanza_es_un_fallo()
    {
        ConSesion();
        _ejecutor.AlEjecutar = o => throw new TiempoAgotadoException(o.Programa, o.Limite);
        Assert.Contains("30 s", (await _claude.LeerAsync("claude:trabajo2", null)).Causa);
        _ejecutor.AlEjecutar = _ => throw new System.ComponentModel.Win32Exception(2);
        Assert.Equal(TipoDeLectura.Fallo, (await _claude.LeerAsync("claude:trabajo2", null)).Tipo);
    }

    [Fact]
    public async Task El_inicio_de_sesion_comprueba_la_cuenta_y_si_es_otra_la_cierra()
    {
        _ejecutor.AlEjecutar = o =>
        {
            if (o.Argumentos.SequenceEqual(["auth", "login", "--claudeai"]))
            {
                Assert.False(o.MatarArbol);
                Assert.Equal(ClaudeCodeDeLaApp.LimiteDeInicio, o.Limite);
                ConSesion(uuid: Respuestas.Otra);
            }
        };
        var r = await _claude.IniciarSesionAsync("claude:trabajo2", Respuestas.Uuid, new CanalDeInicio(), CancellationToken.None);
        Assert.Equal(TipoDeInicio.OtraCuenta, r.Tipo);
        Assert.Equal(["auth", "logout"], _ejecutor.Ordenes[^1].Argumentos);
        Assert.False(Directory.Exists(Carpeta));

        _ejecutor.AlEjecutar = o => { if (o.Argumentos[0] == "auth" && o.Argumentos[1] == "login") ConSesion(); };
        Assert.Equal(TipoDeInicio.Iniciada, (await _claude.IniciarSesionAsync("claude:trabajo2", Respuestas.Uuid, new CanalDeInicio(), CancellationToken.None)).Tipo);
        Assert.True(_claude.TieneSesion("claude:trabajo2"));
    }

    [Fact]
    public async Task No_saber_con_que_cuenta_se_ha_entrado_no_es_haber_entrado_con_otra()
    {
        // El archivo llega un poco después de que Claude Code acabe.
        Task? tarde = null;
        _ejecutor.AlEjecutar = o =>
        {
            if (o.Argumentos[1] != "login") return;
            ConSesion(uuid: null);
            tarde = Task.Delay(300).ContinueWith(_ => ConSesion(uuid: Respuestas.Otra), TaskScheduler.Default);
        };
        Assert.Equal(TipoDeInicio.OtraCuenta, (await _claude.IniciarSesionAsync("claude:trabajo2", Respuestas.Uuid, new CanalDeInicio(), CancellationToken.None)).Tipo);
        await tarde!;

        // Si no llega a decirlo, se acepta.
        _ejecutor.AlEjecutar = o => { if (o.Argumentos[1] == "login") ConSesion(uuid: null); };
        Assert.Equal(TipoDeInicio.Iniciada, (await _claude.IniciarSesionAsync("claude:trabajo2", Respuestas.Uuid, new CanalDeInicio(), CancellationToken.None)).Tipo);
        Assert.True(_claude.TieneSesion("claude:trabajo2"));
    }
}

/// <summary>Fuentes de uso de mentira: cada cuenta contesta lo que se le diga y se cuentan las lecturas.</summary>
internal sealed class FuentesDePrueba : IFuentesDeUso
{
    public ConcurrentDictionary<string, Func<ResultadoDeLectura>> Lecturas { get; } = new();
    public ConcurrentDictionary<string, int> Veces { get; } = new();
    public HashSet<string> SinCredenciales { get; } = [];
    public bool ConPrograma { get; set; } = true;
    public Func<CanalDeInicio, CancellationToken, Task<ResultadoDeInicio>> Iniciar { get; set; } = (_, _) => Task.FromResult(new ResultadoDeInicio(TipoDeInicio.Iniciada));

    public bool TieneSesion(CuentaDeUso cuenta) => !SinCredenciales.Contains(cuenta.Id);

    public bool TienePrograma(CuentaDeUso cuenta) => ConPrograma;

    public string? Correo(CuentaDeUso cuenta) => "ana@example.com";

    public Task<ResultadoDeLectura> LeerAsync(CuentaDeUso cuenta, CancellationToken cancelar)
    {
        Veces.AddOrUpdate(cuenta.Id, 1, (_, n) => n + 1);
        return Task.FromResult(Lecturas.TryGetValue(cuenta.Id, out var f) ? f() : ResultadoDeLectura.Fallo("sin respuesta"));
    }

    public Task<ResultadoDeInicio> IniciarSesionAsync(CuentaDeUso cuenta, CanalDeInicio canal, CancellationToken cancelar) => Iniciar(canal, cancelar);

    public Task CerrarSesionAsync(CuentaDeUso cuenta) => Task.CompletedTask;
}

public sealed class VigilanteDeUsoTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 18, 16, 0, 0, TimeSpan.Zero);
    private readonly RelojManual _reloj = new(T0);
    private readonly FuentesDePrueba _fuentes = new();
    private readonly VigilanteDeUso _v;
    private static readonly CuentaDeUso Claude = new("claude", AppDeCuenta.Claude, Respuestas.Uuid);

    public VigilanteDeUsoTests() => _v = new VigilanteDeUso(_fuentes, _reloj);

    private static LecturaDeUso Lectura(int cinco = 30, DateTimeOffset? reinicio = null, DateTimeOffset? limite = null) => new()
    {
        Ventanas = [new VentanaDeUso { Etiqueta = "5 h", Porcentaje = cinco, Reinicio = reinicio ?? T0.AddHours(3) }, new VentanaDeUso { Etiqueta = "Semana", Porcentaje = 10, Reinicio = T0.AddDays(3) }],
        Plan = "Claude Team",
        Limite = limite,
    };

    private Task<TimeSpan> Vuelta() => _v.VueltaAsync(CancellationToken.None);

    private UsoDeCuenta Uso(string id = "claude") => _v.Foto.PorCuenta[id];

    [Fact]
    public async Task Lee_al_empezar_y_luego_cada_diez_minutos()
    {
        _fuentes.Lecturas["claude"] = () => new ResultadoDeLectura(TipoDeLectura.Leido, Lectura(), T0);
        _v.PonerCuentas([Claude]);
        Assert.Equal(VigilanteDeUso.Cadencia, await Vuelta());
        Assert.Equal((1, "Claude Team", SesionDeUso.Iniciada), (_fuentes.Veces["claude"], Uso().Plan, Uso().Sesion));
        Assert.Equal([30, 10], Uso().Ventanas.Select(v => v.Porcentaje!.Value));
        Assert.Null(Uso().Error);

        _reloj.Ahora += TimeSpan.FromMinutes(9);
        await Vuelta();
        Assert.Equal(1, _fuentes.Veces["claude"]);
        _reloj.Ahora += TimeSpan.FromMinutes(1);
        await Vuelta();
        Assert.Equal(2, _fuentes.Veces["claude"]);
    }

    [Fact]
    public async Task Vuelve_a_leer_a_los_cinco_segundos_de_un_reinicio_o_del_fin_del_limite()
    {
        _fuentes.Lecturas["claude"] = () => new ResultadoDeLectura(TipoDeLectura.Leido, Lectura(100, T0.AddMinutes(3), T0.AddMinutes(3)), T0);
        _v.PonerCuentas([Claude]);
        Assert.Equal(TimeSpan.FromMinutes(3) + VigilanteDeUso.TrasReinicio, await Vuelta());
        Assert.Equal(T0.AddMinutes(3), Uso().Limite);
    }

    [Fact]
    public async Task Un_fallo_sin_dato_espera_cada_vez_mas_y_dice_cuando_reintenta()
    {
        _v.PonerCuentas([Claude]);
        Assert.Equal(TimeSpan.FromMinutes(1), await Vuelta());
        var e = Uso().Error!;
        Assert.Equal((TipoErrorUso.NoDisponible, T0.AddMinutes(1), "sin respuesta"), (e.Tipo, e.Reintento!.Value, e.Causa));
        Assert.Equal(["5 h", "Semana"], Uso().Ventanas.Select(v => v.Etiqueta));
        Assert.All(Uso().Ventanas, v => Assert.Null(v.Porcentaje));

        _reloj.Ahora += TimeSpan.FromMinutes(1);
        Assert.Equal(TimeSpan.FromMinutes(2), await Vuelta());
        foreach (var minutos in new[] { 2, 4, 8, 10 })
        {
            _reloj.Ahora += TimeSpan.FromMinutes(minutos);
            await Vuelta();
        }
        Assert.Equal(T0.AddMinutes(1 + 2 + 4 + 8 + 10 + 10), Uso().Error!.Reintento);

        // Abrir el panel no se salta la espera.
        _v.PanelAbierto();
        await Vuelta();
        Assert.Equal(6, _fuentes.Veces["claude"]);
    }

    [Fact]
    public async Task Un_fallo_con_dato_deja_el_dato_y_el_aviso_de_viejo()
    {
        var bien = true;
        _fuentes.Lecturas["claude"] = () => bien
            ? new ResultadoDeLectura(TipoDeLectura.Leido, Lectura(), T0)
            : new ResultadoDeLectura(TipoDeLectura.Leido, Lectura(), T0, Fresco: false, Causa: "el servicio de uso no responde");
        _v.PonerCuentas([Claude]);
        await Vuelta();
        bien = false;
        _reloj.Ahora += VigilanteDeUso.Cadencia;
        await Vuelta();
        var e = Uso().Error!;
        Assert.Equal((TipoErrorUso.Desactualizado, T0, "el servicio de uso no responde"), (e.Tipo, e.DatoDe!.Value, e.Causa));
        Assert.Equal([30, 10], Uso().Ventanas.Select(v => v.Porcentaje!.Value));

        bien = true;
        _reloj.Ahora += TimeSpan.FromMinutes(1);
        await Vuelta();
        Assert.Null(Uso().Error);
    }

    [Fact]
    public async Task Sin_sesion_no_lanza_nada_y_lo_dice()
    {
        _fuentes.SinCredenciales.Add("claude");
        _v.PonerCuentas([Claude, new CuentaDeUso("google", AppDeCuenta.Antigravity, null)]);
        _fuentes.Lecturas["google"] = () => new ResultadoDeLectura(TipoDeLectura.SinSesion);
        await Vuelta();
        Assert.False(_fuentes.Veces.ContainsKey("claude"));
        Assert.Equal((TipoErrorUso.SinSesion, SesionDeUso.Falta), (Uso().Error!.Tipo, Uso().Sesion));
        Assert.Equal("Antigravity no tiene sesión", Uso("google").Error!.Texto);
    }

    [Fact]
    public async Task Sin_programa_o_con_un_plan_sin_uso_no_se_insiste()
    {
        var sinPrograma = true;
        _fuentes.Lecturas["claude"] = () => new ResultadoDeLectura(TipoDeLectura.PlanSinUso);
        _fuentes.Lecturas["google"] = () => new ResultadoDeLectura(sinPrograma ? TipoDeLectura.SinPrograma : TipoDeLectura.SinSesion);
        _v.PonerCuentas([Claude, new CuentaDeUso("google", AppDeCuenta.Antigravity, null)]);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(VigilanteDeUso.Cadencia, await Vuelta());
            _reloj.Ahora += VigilanteDeUso.Cadencia;
        }
        Assert.Equal((TipoErrorUso.PlanSinUso, SesionDeUso.Iniciada, null), (Uso().Error!.Tipo, Uso().Sesion, Uso().Error!.Reintento));
        Assert.Equal((TipoErrorUso.SinPrograma, SesionDeUso.Desconocida, null), (Uso("google").Error!.Tipo, Uso("google").Sesion, Uso("google").Error!.Reintento));
        Assert.True(Uso().Ventanas.IsEmpty && Uso("google").Ventanas.IsEmpty);

        // Al abrir el panel se busca otra vez el programa; al plan no se le vuelve a preguntar.
        _reloj.Ahora -= TimeSpan.FromMinutes(5);
        sinPrograma = false;
        _v.PanelAbierto();
        await Vuelta();
        Assert.Equal((3, 4), (_fuentes.Veces["claude"], _fuentes.Veces["google"]));
    }

    [Fact]
    public async Task Un_plan_que_ya_ha_dado_uso_no_deja_de_darlo()
    {
        var tipo = TipoDeLectura.Leido;
        _fuentes.Lecturas["claude"] = () => new ResultadoDeLectura(tipo, tipo == TipoDeLectura.Leido ? Lectura() : null, T0);
        _v.PonerCuentas([Claude]);
        await Vuelta();
        tipo = TipoDeLectura.PlanSinUso;
        _reloj.Ahora += VigilanteDeUso.Cadencia;
        Assert.Equal(TimeSpan.FromMinutes(1), await Vuelta());
        Assert.Equal(TipoErrorUso.Desactualizado, Uso().Error!.Tipo);
        Assert.Equal([30, 10], Uso().Ventanas.Select(v => v.Porcentaje!.Value));
    }

    [Fact]
    public async Task Al_abrir_el_panel_lee_lo_que_tiene_mas_de_un_minuto()
    {
        _fuentes.Lecturas["claude"] = () => new ResultadoDeLectura(TipoDeLectura.Leido, Lectura(), _reloj.Ahora);
        _v.PonerCuentas([Claude]);
        await Vuelta();
        _reloj.Ahora += TimeSpan.FromSeconds(30);
        _v.PanelAbierto();
        await Vuelta();
        Assert.Equal(1, _fuentes.Veces["claude"]);
        _reloj.Ahora += TimeSpan.FromSeconds(31);
        _v.PanelAbierto();
        await Vuelta();
        Assert.Equal(2, _fuentes.Veces["claude"]);
    }

    [Fact]
    public async Task Iniciar_con_otra_cuenta_lo_dice_en_la_tarjeta_hasta_que_se_lee()
    {
        _fuentes.SinCredenciales.Add("claude");
        _v.PonerCuentas([Claude]);
        await Vuelta();
        _fuentes.Iniciar = (_, _) => Task.FromResult(new ResultadoDeInicio(TipoDeInicio.OtraCuenta));
        Assert.Equal(TipoDeInicio.OtraCuenta, (await _v.IniciarSesionAsync("claude")).Tipo);
        await Vuelta();
        Assert.Equal(PuntoDelInicio.OtraCuenta, Uso().Inicio!.Punto);

        _fuentes.Iniciar = (_, _) =>
        {
            _fuentes.SinCredenciales.Clear();
            return Task.FromResult(new ResultadoDeInicio(TipoDeInicio.Iniciada));
        };
        _fuentes.Lecturas["claude"] = () => new ResultadoDeLectura(TipoDeLectura.Leido, Lectura(), _reloj.Ahora);
        Assert.Equal(TipoDeInicio.Iniciada, (await _v.IniciarSesionAsync("claude")).Tipo);
        Assert.True(Uso().Leyendo);
        await Vuelta();
        Assert.Equal((null, null, false, 2), (Uso().Inicio, Uso().Error, Uso().Leyendo, Uso().Ventanas.Length));
    }

    [Fact]
    public async Task Mientras_se_espera_al_navegador_lo_dice_la_tarjeta_y_se_puede_volver_o_cancelar()
    {
        _fuentes.SinCredenciales.Add("claude");
        _v.PonerCuentas([Claude]);
        await Vuelta();
        CanalDeInicio? canal = null;
        _fuentes.Iniciar = async (c, ct) =>
        {
            canal = c;
            c.AlEscribir("https://claude.ai/oauth/authorize?code=true&state=ejemplo\n");
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException();
        };
        Assert.Null(_v.EnlaceDelInicio("claude"));
        var primera = _v.IniciarSesionAsync("claude");
        Assert.Equal(PuntoDelInicio.Esperando, Uso().Inicio!.Punto);
        // Una lectura entre medias no quita la espera, y la caja que se abre otra vez es la misma.
        _reloj.Ahora += VigilanteDeUso.Cadencia;
        await Vuelta();
        Assert.Equal(PuntoDelInicio.Esperando, Uso().Inicio!.Punto);
        Assert.Same(primera, _v.IniciarSesionAsync("claude"));
        Assert.True(SpinWait.SpinUntil(() => _v.EnlaceDelInicio("claude") is not null, 5000));
        Assert.False(_v.EnviarCodigo("claude", "dos palabras"));
        Assert.True(_v.EnviarCodigo("claude", " codigo#estado "));
        Assert.Equal("ana@example.com", _v.Correo("claude"));

        _v.CancelarInicio("claude");
        Assert.Equal(TipoDeInicio.Cancelado, (await primera).Tipo);
        Assert.Null(Uso().Inicio);
        Assert.Null(_v.EnlaceDelInicio("claude"));
        Assert.Null(canal!.Enlace);
        Assert.False(_v.EnviarCodigo("claude", "tarde"));
    }

    [Fact]
    public async Task Un_permiso_que_no_llega_queda_dicho_y_se_puede_repetir()
    {
        _fuentes.SinCredenciales.Add("claude");
        _v.PonerCuentas([Claude]);
        await Vuelta();
        _fuentes.Iniciar = (_, _) => Task.FromResult(new ResultadoDeInicio(TipoDeInicio.Fallo, "sin respuesta"));
        await _v.IniciarSesionAsync("claude");
        await Vuelta();
        Assert.Equal(new InicioDePermiso(PuntoDelInicio.Fallo, "sin respuesta"), Uso().Inicio);
        _fuentes.Iniciar = (_, _) => throw new InvalidOperationException("raro");
        Assert.Equal(TipoDeInicio.Fallo, (await _v.IniciarSesionAsync("claude")).Tipo);
        Assert.Equal(TipoDeInicio.Fallo, (await _v.IniciarSesionAsync("no está")).Tipo);
    }

    [Fact]
    public async Task Sin_Claude_Code_lo_primero_que_falta_es_eso()
    {
        _fuentes.SinCredenciales.Add("claude");
        _fuentes.ConPrograma = false;
        _v.PonerCuentas([Claude]);
        await Vuelta();
        Assert.Equal((TipoErrorUso.SinPrograma, SesionDeUso.Falta), (Uso().Error!.Tipo, Uso().Sesion));
        // En cuanto Claude lo descarga, al abrir el panel ya se puede dar el permiso.
        _fuentes.ConPrograma = true;
        _v.PanelAbierto();
        await Vuelta();
        Assert.Equal(TipoErrorUso.SinSesion, Uso().Error!.Tipo);
    }

    [Fact]
    public async Task Caducado_o_de_otra_cuenta_sigue_guardado_y_se_puede_retirar()
    {
        var tipo = TipoDeLectura.Caducada;
        _fuentes.Lecturas["claude"] = () => new ResultadoDeLectura(tipo);
        _v.PonerCuentas([Claude]);
        await Vuelta();
        Assert.Equal((TipoErrorUso.Caducado, SesionDeUso.Iniciada), (Uso().Error!.Tipo, Uso().Sesion));
        tipo = TipoDeLectura.OtraCuenta;
        _reloj.Ahora += VigilanteDeUso.Cadencia;
        await Vuelta();
        Assert.Equal((TipoErrorUso.OtraCuenta, SesionDeUso.Iniciada), (Uso().Error!.Tipo, Uso().Sesion));
        tipo = TipoDeLectura.Fallo;
        _reloj.Ahora += VigilanteDeUso.Cadencia;
        await Vuelta();
        Assert.Equal((TipoErrorUso.NoDisponible, SesionDeUso.Iniciada), (Uso().Error!.Tipo, Uso().Sesion));
    }

    [Fact]
    public async Task Reintentar_lee_ya_y_sin_conexion_lo_dice()
    {
        var hay = false;
        using var v = new VigilanteDeUso(_fuentes, _reloj, () => hay);
        v.PonerCuentas([Claude]);
        await v.VueltaAsync(CancellationToken.None);
        Assert.True(v.Foto.PorCuenta["claude"].Error is { Tipo: TipoErrorUso.NoDisponible, SinRed: true });
        hay = true;
        _fuentes.Lecturas["claude"] = () => new ResultadoDeLectura(TipoDeLectura.Leido, Lectura(), _reloj.Ahora);
        await v.VueltaAsync(CancellationToken.None);
        Assert.Equal(1, _fuentes.Veces["claude"]);
        v.LeerYa("claude");
        Assert.True(v.Foto.PorCuenta["claude"].Leyendo);
        await v.VueltaAsync(CancellationToken.None);
        Assert.Equal((2, null, false), (_fuentes.Veces["claude"], v.Foto.PorCuenta["claude"].Error, v.Foto.PorCuenta["claude"].Leyendo));
    }

    [Fact]
    public async Task Solo_avisa_si_cambia_lo_que_se_ensena()
    {
        _fuentes.Lecturas["claude"] = () => new ResultadoDeLectura(TipoDeLectura.Leido, Lectura(), _reloj.Ahora);
        var avisos = 0;
        _v.Cambio += (_, _) => avisos++;
        _v.PonerCuentas([Claude]);
        await Vuelta();
        var antes = avisos;
        _reloj.Ahora += VigilanteDeUso.Cadencia;
        await Vuelta();
        Assert.Equal(antes, avisos);
    }
}

public sealed class UsoEnLaTarjetaTests
{
    private static readonly TimeZoneInfo Madrid = TimeZoneInfo.CreateCustomTimeZone("Madrid", TimeSpan.FromHours(1), "Madrid", "Madrid");
    private static readonly DateTimeOffset Ahora = new(2026, 12, 18, 11, 41, 0, TimeSpan.Zero);

    [Fact]
    public void El_aviso_se_escribe_a_la_hora_a_la_que_se_ensena()
    {
        var no = ModeloDeTarjeta.ErrorAhora(new ErrorDeUso(TipoErrorUso.NoDisponible, "x", "y") { Reintento = Ahora.AddMinutes(1), Causa = "el servicio no responde" }, Ahora, Madrid);
        Assert.Equal("No se ha podido leer el uso: el servicio no responde. Próximo intento a las 12:42; si sigue fallando, cada vez más espaciado (hasta 10 min).", no.Motivo);

        var viejo = ModeloDeTarjeta.ErrorAhora(new ErrorDeUso(TipoErrorUso.Desactualizado, "x", "y")
        {
            DatoDe = Ahora.AddMinutes(-25), Reintento = Ahora.AddMinutes(5), Causa = "el servicio de uso no responde",
        }, Ahora, Madrid);
        Assert.Equal("Actualizado hace 25\u00A0min", viejo.Texto);
        Assert.Equal("Actualizado hace 25\u00A0min · sin conexión", ModeloDeTarjeta.ErrorAhora(new ErrorDeUso(TipoErrorUso.Desactualizado, "x", "y")
        {
            DatoDe = Ahora.AddMinutes(-25), Reintento = Ahora.AddMinutes(5), SinRed = true,
        }, Ahora, Madrid).Texto);
        Assert.Equal("Último dato de uso a las 12:16 (el servicio de uso no responde). Próximo intento a las 12:46.", viejo.Motivo);

        // Los de demo.json vienen escritos.
        var demo = new ErrorDeUso(TipoErrorUso.Desactualizado, "Actualizado hace 25 min", "m");
        Assert.Same(demo, ModeloDeTarjeta.ErrorAhora(demo, Ahora, Madrid));
    }

    [Fact]
    public void El_uso_llega_a_su_cuenta_con_el_plan_del_servicio()
    {
        ImmutableArray<CuentaDescubierta> cuentas = [Datos.Claude(null), Datos.Google()];
        var reinicio = Ahora.AddHours(2);
        var uso = new FotoDeUso(ImmutableDictionary<string, UsoDeCuenta>.Empty
            .Add("claude", new UsoDeCuenta
            {
                Ventanas = [new VentanaDeUso { Etiqueta = "5 h", Porcentaje = 100, Reinicio = reinicio }],
                Limite = reinicio, Plan = "Claude Team", Sesion = SesionDeUso.Iniciada,
            })
            .Add("google", new UsoDeCuenta { Nota = "Claude y GPT: sin usar", Sesion = SesionDeUso.Falta, Error = new ErrorDeUso(TipoErrorUso.SinSesion, "agy no tiene sesión", "m") }));
        var (estado, fichas) = EstadoDeCuentas.Construir(cuentas, new Dictionary<string, EstadoApp>(), AjustesApp.PorDefecto, Datos.HabitacionesDe, uso: uso);
        var c = estado.Cuentas[0];
        Assert.Equal(("Claude Team", reinicio, true, 100), (c.Plan, c.Limite!.Value, c.EnLimite, c.Uso[0].Porcentaje!.Value));
        Assert.Equal(("Google AI", "Claude y GPT: sin usar", TipoErrorUso.SinSesion), (estado.Cuentas[1].Plan, estado.Cuentas[1].NotaUso, estado.Cuentas[1].Error!.Tipo));
        Assert.Equal([SesionDeUso.Iniciada, SesionDeUso.Falta], fichas.Select(f => f.SesionDeUso));
        Assert.Equal(Atalaia.Diorama.EstadoIcono.Limite, ReglasDeEstado.EstadoDelIcono(estado.Cuentas));
    }
}
