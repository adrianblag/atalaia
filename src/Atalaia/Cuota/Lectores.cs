using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Atalaia.Estado;
using Atalaia.Idioma;

namespace Atalaia.Cuota;

/// <summary>Lo que se ha leído del uso de una cuenta: las ventanas en el orden del panel, el límite, el plan y una nota.</summary>
public sealed record LecturaDeUso
{
    public required ImmutableArray<VentanaDeUso> Ventanas { get; init; }

    /// <summary>Si alguna ventana está agotada: hasta cuándo (la que más tarda).</summary>
    public DateTimeOffset? Limite { get; init; }

    /// <summary>El plan que dice el servicio («Claude Team»); null si no lo dice.</summary>
    public string? Plan { get; init; }

    /// <summary>Lo que no lleva barra («Claude y GPT: sin usar»).</summary>
    public string? Nota { get; init; }

    public bool Equivale(LecturaDeUso? otra) =>
        otra is not null && Ventanas.SequenceEqual(otra.Ventanas) && Limite == otra.Limite && Plan == otra.Plan && Nota == otra.Nota;
}

/// <summary>
/// La respuesta de <c>get_usage</c>: si se ha entendido, si el servicio da uso a esa cuenta (sin sesión, o con un plan sin
/// límites, no) y lo leído (null también si debería darlo y esta vez no lo trae).
/// </summary>
public sealed record RespuestaDeClaude(bool Entendida, bool Disponible, LecturaDeUso? Lectura, string? Fallo = null)
{
    public static RespuestaDeClaude NoEntendida(string fallo) => new(false, false, null, fallo);
}

/// <summary>
/// Lee la respuesta de la petición de control <c>get_usage</c> de Claude Code. Tolerante: lo que no conoce
/// lo salta, y un campo con otro tipo cuenta como ausente. Las barras salen de <c>rate_limits.limits[]</c> (la forma
/// genérica: sesión, semana y las de un modelo o una superficie) y, si no viene, de <c>five_hour</c> y <c>seven_day</c>.
/// </summary>
public static class LectorDeClaude
{
    /// <summary>El id que lleva la petición, para reconocer su respuesta.</summary>
    public const string IdDePeticion = "atalaia-uso";

    /// <summary>La línea que se le escribe a Claude Code (<c>skip_behaviors</c>: no recorre los transcripts).</summary>
    public const string Peticion =
        "{\"type\":\"control_request\",\"request_id\":\"" + IdDePeticion + "\",\"request\":{\"subtype\":\"get_usage\",\"skip_behaviors\":true}}";

    public static RespuestaDeClaude Leer(string salida)
    {
        foreach (var linea in salida.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!linea.StartsWith('{')) continue;
            try
            {
                using var doc = JsonDocument.Parse(linea);
                var raiz = doc.RootElement;
                if (Texto(raiz, "type") != "control_response" || !Objeto(raiz, "response", out var r) || Texto(r, "request_id") != IdDePeticion) continue;
                if (Texto(r, "subtype") != "success")
                    return RespuestaDeClaude.NoEntendida(Error("Claude Code", Texto(r, "error")));
                if (!Objeto(r, "response", out var uso)) return RespuestaDeClaude.NoEntendida(Idiomas.Con(T.Cuota_CausaSinUso, "Claude Code"));
                var disponible = uso.TryGetProperty("rate_limits_available", out var d) && d.ValueKind == JsonValueKind.True;
                if (!disponible || !Objeto(uso, "rate_limits", out var limites)) return new RespuestaDeClaude(true, disponible, null);
                return new RespuestaDeClaude(true, true, Lectura(limites, Texto(uso, "subscription_type")));
            }
            catch (JsonException)
            {
                // Una línea que no es JSON entero: se sigue buscando.
            }
        }
        return RespuestaDeClaude.NoEntendida(Idiomas.Con(T.Cuota_CausaSinUso, "Claude Code"));
    }

    // «Claude Code ha contestado con un error (lo que diga)».
    internal static string Error(string programa, string? dice) =>
        string.IsNullOrWhiteSpace(dice) ? Idiomas.Con(T.Cuota_CausaError, programa) : Idiomas.Con(T.Cuota_CausaErrorCon, programa, Recortar(dice));

    /// <summary>«pro» → «Claude Pro». Null si no se sabe.</summary>
    public static string? Plan(string? suscripcion) => suscripcion switch
    {
        null or "" => null,
        _ => "Claude " + char.ToUpperInvariant(suscripcion[0]) + suscripcion[1..].ToLowerInvariant(),
    };

    private static LecturaDeUso Lectura(JsonElement limites, string? suscripcion)
    {
        var ventanas = new List<(VentanaDeUso Ventana, int? Valor)>();
        if (limites.TryGetProperty("limits", out var lista) && lista.ValueKind == JsonValueKind.Array && lista.GetArrayLength() > 0)
        {
            var generales = new List<(int Orden, VentanaDeUso, int?)>();
            var deModelo = new List<(VentanaDeUso, int?)>();
            foreach (var l in lista.EnumerateArray())
            {
                if (l.ValueKind != JsonValueKind.Object) continue;
                var grupo = Texto(l, "group");
                var cinco = grupo == "session";
                if (!cinco && grupo != "weekly") continue;
                var ambito = Ambito(l);
                var (ventana, valor) = Ventana(ambito, cinco, Numero(l, "percent"), Instante(l, "resets_at"));
                if (ambito is null) generales.Add((cinco ? 0 : 1, ventana, valor));
                else deModelo.Add((ventana, valor));
            }
            ventanas.AddRange(generales.OrderBy(g => g.Orden).Select(g => (g.Item2, g.Item3)));
            ventanas.AddRange(deModelo);
        }
        if (ventanas.Count == 0)
        {
            foreach (var (clave, ambito) in new[] { ("five_hour", null), ("seven_day", null), ("seven_day_opus", "Opus"), ("seven_day_sonnet", "Sonnet") })
                if (Objeto(limites, clave, out var v)) ventanas.Add(Ventana(ambito, clave == "five_hour", Numero(v, "utilization"), Instante(v, "resets_at")));
        }
        return new LecturaDeUso
        {
            Ventanas = [.. ventanas.Select(v => v.Ventana)],
            Limite = LimiteDe(ventanas),
            Plan = Plan(suscripcion),
        };
    }

    /// <summary>Una ventana sin datos: «5 h» y «Semana»; con un modelo o un grupo, «Gemini 5 h» y «Opus semana».</summary>
    internal static VentanaDeUso SinDatos(string? ambito, bool cinco) => new()
    {
        Etiqueta = ambito is null ? cinco ? T.Uso_5h : T.Uso_Semana : Idiomas.Con(cinco ? T.Cuota_5hDe : T.Cuota_SemanaDe, ambito),
        Duracion = cinco ? DuracionDeVentana.CincoHoras : DuracionDeVentana.Semana,
    };

    // El modelo o la superficie a la que se limita (scope.model.display_name o scope.surface.display_name); null si es general.
    private static string? Ambito(JsonElement l)
    {
        if (!Objeto(l, "scope", out var s)) return null;
        foreach (var clave in new[] { "model", "surface" })
            if (Objeto(s, clave, out var m) && Texto(m, "display_name") is { Length: > 0 } nombre) return nombre;
        return null;
    }

    internal static (VentanaDeUso, int?) Ventana(string? ambito, bool cinco, double? porcentaje, DateTimeOffset? reinicio)
    {
        var ventana = SinDatos(ambito, cinco);
        var valor = porcentaje is double p ? (int)Math.Clamp(Math.Round(p, MidpointRounding.AwayFromZero), 0, 100) : (int?)null;
        // Sin reinicio y sin nada usado: la ventana empieza con el primer mensaje.
        if (reinicio is null && valor is null or 0) return (ventana with { SinEmpezar = true }, null);
        return (ventana with { Porcentaje = valor, Reinicio = reinicio }, valor);
    }

    internal static DateTimeOffset? LimiteDe(IEnumerable<(VentanaDeUso Ventana, int? Valor)> ventanas)
    {
        DateTimeOffset? limite = null;
        foreach (var (v, valor) in ventanas)
            if (valor >= 100 && v.Reinicio is { } r && (limite is null || r > limite)) limite = r;
        return limite;
    }

    internal static string? Texto(JsonElement e, string clave) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(clave, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    internal static double? Numero(JsonElement e, string clave) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(clave, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : null;

    internal static bool Objeto(JsonElement e, string clave, out JsonElement valor)
    {
        valor = default;
        return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(clave, out valor) && valor.ValueKind == JsonValueKind.Object;
    }

    internal static DateTimeOffset? Instante(JsonElement e, string clave) =>
        Texto(e, clave) is { } t && DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var i) ? i : null;

    // Lo que dice un error, corto y en una línea (va al registro y al tooltip; nunca lleva secretos, pero por si acaso).
    internal static string Recortar(string texto)
    {
        var una = texto.ReplaceLineEndings(" ").Trim();
        return una.Length <= 120 ? una : una[..119] + "…";
    }
}

/// <summary>La respuesta de <c>agy usage --json</c>: si se ha entendido, lo leído, o por qué no.</summary>
/// <param name="PlanSinUso">Ha contestado bien y sin ninguna ventana: el plan no las da.</param>
/// <param name="SinRed">No ha llegado al servicio.</param>
public sealed record RespuestaDeAgy(bool Entendida, LecturaDeUso? Lectura, string? Fallo = null, bool SinSesion = false, bool PlanSinUso = false, bool SinRed = false);

/// <summary>
/// Lee <c>agy usage --json</c>: <c>command.data.groups[].buckets[]</c>, cada uno con
/// <c>window</c> (<c>5h</c>, <c>weekly</c>), <c>remaining_fraction</c> y <c>reset_time</c>. Lo que se pinta es lo usado.
/// Una ventana no ha empezado si no trae <c>reset_time</c>, si es de antes de 2001 (la marca de tiempo a cero) o si queda
/// todo (≥ 0,9999: el servidor contesta con «si empezaras ahora»). El primer grupo (Gemini) lleva barras; los demás,
/// barras si se han usado y si no una nota («Claude y GPT: sin usar»).
/// </summary>
public static class LectorDeAgy
{
    private static readonly DateTimeOffset AntesDeEmpezar = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static RespuestaDeAgy Leer(string salida)
    {
        var json = salida.Trim();
        var i = json.IndexOf('{', StringComparison.Ordinal);
        if (i < 0) return NoEntendida(salida, Idiomas.Con(T.Cuota_CausaSinUso, "Antigravity"));
        try
        {
            using var doc = JsonDocument.Parse(json[i..]);
            var raiz = doc.RootElement;
            var estado = LectorDeClaude.Texto(raiz, "status");
            if (estado != "SUCCESS")
            {
                var dice = LectorDeClaude.Texto(raiz, "response") ?? LectorDeClaude.Texto(raiz, "error") ?? "";
                return NoEntendida(dice, LectorDeClaude.Error("Antigravity", dice));
            }
            if (!LectorDeClaude.Objeto(raiz, "command", out var orden) || !LectorDeClaude.Objeto(orden, "data", out var datos)
                || !datos.TryGetProperty("groups", out var grupos) || grupos.ValueKind != JsonValueKind.Array)
                return new RespuestaDeAgy(false, null, Idiomas.Con(T.Cuota_CausaSinUso, "Antigravity"));

            var ventanas = new List<(VentanaDeUso, int?)>();
            var notas = new List<string>();
            var primero = true;
            foreach (var g in grupos.EnumerateArray())
            {
                if (!g.TryGetProperty("buckets", out var cubos) || cubos.ValueKind != JsonValueKind.Array) continue;
                var leidas = new List<(int Orden, VentanaDeUso Ventana, int? Valor)>();
                string? nombre = null;
                foreach (var b in cubos.EnumerateArray())
                {
                    nombre ??= NombreDeGrupo(LectorDeClaude.Texto(b, "id"), LectorDeClaude.Texto(g, "name"));
                    var cinco = LectorDeClaude.Texto(b, "window") == "5h";
                    if (!cinco && LectorDeClaude.Texto(b, "window") != "weekly") continue;
                    var queda = LectorDeClaude.Numero(b, "remaining_fraction");
                    var reinicio = LectorDeClaude.Instante(b, "reset_time");

                    var sinEmpezar = queda is null or >= 0.9999 || reinicio is null || reinicio < AntesDeEmpezar;
                    var ventana = sinEmpezar
                        ? (LectorDeClaude.SinDatos(nombre, cinco) with { SinEmpezar = true }, (int?)null)
                        : LectorDeClaude.Ventana(nombre, cinco, (1 - queda!.Value) * 100, reinicio);
                    // Agotada: aunque el redondeo diga 99 %, es el límite.
                    if (!sinEmpezar && queda <= 0.0001) ventana = (ventana.Item1 with { Porcentaje = 100 }, 100);
                    leidas.Add((cinco ? 0 : 1, ventana.Item1, ventana.Item2));
                }
                if (leidas.Count == 0 || nombre is null) continue;
                if (primero || leidas.Any(l => !l.Ventana.SinEmpezar)) ventanas.AddRange(leidas.OrderBy(l => l.Orden).Select(l => (l.Ventana, l.Valor)));
                else notas.Add(Idiomas.Con(T.Cuota_SinUsar, nombre));
                primero = false;
            }
            if (ventanas.Count == 0) return new RespuestaDeAgy(false, null, Idiomas.Con(T.Cuota_CausaSinUso, "Antigravity"), PlanSinUso: true);
            return new RespuestaDeAgy(true, new LecturaDeUso
            {
                Ventanas = [.. ventanas.Select(v => v.Item1)],
                Limite = LectorDeClaude.LimiteDe(ventanas),
                Nota = notas.Count > 0 ? string.Join(" · ", notas) : null,
            });
        }
        catch (JsonException)
        {
            return NoEntendida(salida, Idiomas.Con(T.Cuota_CausaSinUso, "Antigravity"));
        }
    }

    private static RespuestaDeAgy NoEntendida(string dice, string fallo) =>
        SinRed(dice) ? new(false, null, T.Cuota_CausaSinRed, SinRed: true) : new(false, null, fallo, SinSesion(dice));

    // Lo que dice un programa en Go cuando no llega al servicio, o quien contesta en su lugar: el proxy de la empresa (407) y
    // la página de entrada de una red wifi, que también dicen «login» y «sign in».
    private static readonly string[] DeRed =
    [
        "<html", "<!doctype", "proxy", "dial tcp", "no such host", "connection refused", "connection reset", "connection was forcibly closed", "network is unreachable",
        "i/o timeout", "timed out", "deadline exceeded", "tls:", "x509:", "certificate", "unexpected eof",
    ];

    private static readonly string[] DeSesion = ["not logged in", "log in", "login", "sign in", "unauthenticated", "not authenticated"];

    /// <summary>¿Dice que falta iniciar sesión? Lo que venga de la red no cuenta: sin conexión no se sabe.</summary>
    public static bool SinSesion(string texto) => !SinRed(texto) && Alguna(texto, DeSesion);

    /// <summary>¿Es un fallo de red (sin conexión, un proxy, un certificado)?</summary>
    public static bool SinRed(string texto) => Alguna(texto, DeRed);

    private static bool Alguna(string texto, string[] frases) => frases.Any(f => texto.Contains(f, StringComparison.OrdinalIgnoreCase));

    // Por el id del cubo, que es estable (gemini-5h, 3p-weekly); si no, el nombre del grupo sin «Models».
    private static string NombreDeGrupo(string? id, string? grupo)
    {
        if (id?.StartsWith("gemini", StringComparison.OrdinalIgnoreCase) == true) return "Gemini";
        if (id?.StartsWith("3p", StringComparison.OrdinalIgnoreCase) == true) return T.Cuota_ClaudeYGpt;
        var nombre = (grupo ?? "").Trim();
        foreach (var fin in new[] { " Models", " models" })
            if (nombre.EndsWith(fin, StringComparison.Ordinal)) nombre = nombre[..^fin.Length];
        return nombre.Length > 0 ? nombre : T.Cuota_Otros;
    }
}

/// <summary>
/// Del <c>.claude.json</c> de la carpeta de una cuenta, solo dos cosas: la cuenta del inicio de sesión
/// (<c>oauthAccount.accountUuid</c>) y cuándo leyó el uso del servicio por última vez
/// (<c>cachedUsageUtilization.fetchedAtMs</c>; sin red, Claude Code contesta con ese dato sin avisar). El archivo trae
/// también el correo, que solo se lee si se pide (para decir en pantalla con qué cuenta hay que entrar): se recorre con
/// <see cref="Utf8JsonReader"/> saltando lo demás, y el búfer se borra al acabar.
/// </summary>
public static class ConfigDeClaudeCode
{
    private const int TamanoMaximo = 16 * 1024 * 1024;

    public sealed record Datos(string? CuentaUuid, DateTimeOffset? UsoLeidoEn)
    {
        /// <summary>Solo si se ha pedido. No sale en <see cref="ToString"/>: no va al registro.</summary>
        public string? Correo { get; init; }

        private bool PrintMembers(StringBuilder texto)
        {
            texto.Append("UsoLeidoEn = ").Append(UsoLeidoEn);
            return true;
        }
    }

    /// <summary>Lo de <c>&lt;carpeta&gt;\.claude.json</c>; vacío si no está o no se puede leer.</summary>
    public static Datos Leer(string carpeta, bool conCorreo = false)
    {
        byte[]? bufer = null;
        var leidos = 0;
        try
        {
            using var flujo = new FileStream(Path.Combine(carpeta, ".claude.json"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
            if (flujo.Length is 0 or > TamanoMaximo) return new Datos(null, null);
            bufer = ArrayPool<byte>.Shared.Rent((int)flujo.Length);
            int n;
            while (leidos < bufer.Length && (n = flujo.Read(bufer, leidos, bufer.Length - leidos)) > 0) leidos += n;
            return Leer(bufer.AsSpan(0, leidos), conCorreo);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Datos(null, null);
        }
        finally
        {
            if (bufer is not null)
            {
                CryptographicOperations.ZeroMemory(bufer.AsSpan(0, leidos));
                ArrayPool<byte>.Shared.Return(bufer);
            }
        }
    }

    public static Datos Leer(ReadOnlySpan<byte> json, bool conCorreo = false)
    {
        string? cuenta = null, correo = null;
        DateTimeOffset? leido = null;
        try
        {
            var r = new Utf8JsonReader(json, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (!r.Read() || r.TokenType != JsonTokenType.StartObject) return new Datos(null, null);
            while (r.Read() && r.TokenType == JsonTokenType.PropertyName)
            {
                var esCuenta = r.ValueTextEquals("oauthAccount"u8);
                var esUso = r.ValueTextEquals("cachedUsageUtilization"u8);
                if (!r.Read()) break;
                if ((esCuenta || esUso) && r.TokenType == JsonTokenType.StartObject)
                {
                    while (r.Read() && r.TokenType == JsonTokenType.PropertyName)
                    {
                        var quiero = esCuenta ? r.ValueTextEquals("accountUuid"u8) : r.ValueTextEquals("fetchedAtMs"u8);
                        var esCorreo = conCorreo && esCuenta && r.ValueTextEquals("emailAddress"u8);
                        if (!r.Read()) break;
                        if (esCorreo && r.TokenType == JsonTokenType.String) correo = r.GetString();
                        if (quiero && esCuenta && r.TokenType == JsonTokenType.String && Guid.TryParse(r.GetString(), out var g)) cuenta = g.ToString("D");
                        else if (quiero && esUso && r.TokenType == JsonTokenType.Number && r.TryGetInt64(out var ms)
                                 && ms is > 0 and < 253402300799999) leido = DateTimeOffset.FromUnixTimeMilliseconds(ms);
                        else if (!r.TrySkip()) break;
                    }
                }
                else if (!r.TrySkip()) break;
            }
        }
        catch (JsonException)
        {
            // A medio escribir: lo que se haya leído.
        }
        return new Datos(cuenta, leido) { Correo = string.IsNullOrWhiteSpace(correo) ? null : correo };
    }
}
