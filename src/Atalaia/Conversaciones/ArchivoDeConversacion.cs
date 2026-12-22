using System.IO;
using System.Text.Json;

// Este archivo lo compilan la app y Atalaia.Hook (enlazado): no puede usar nada más de la app.
namespace Atalaia.Conversaciones;

/// <summary>Cómo está una conversación de Antigravity según sus hooks: trabajando o libre (no hay «te espera» en la v1).</summary>
public enum EstadoDeConversacion { Libre, Trabajando }

/// <summary>Dónde corre: la app de Antigravity (su language server) o <c>agy</c> en una terminal.</summary>
public enum OrigenDeConversacion { Desconocido, App, Agy }

/// <summary>
/// Lo que un hook de Antigravity recibe por stdin y le importa al widget. El resto de la
/// entrada (las respuestas del modelo, lo que escribió el usuario) no se lee.
/// </summary>
/// <param name="Carpeta">El nombre de la carpeta en la que trabaja (el primero de <c>workspacePaths</c> o <c>cwd</c>), sin la ruta.</param>
/// <param name="FullyIdle">En <c>Stop</c>: si no le queda nada en segundo plano (un subagente, una orden).</param>
public sealed record EntradaDeHook(string Id, string? Raiz, string? Evento, bool? FullyIdle, string? Motivo, string? Carpeta, string? Transcript);

/// <summary>El proceso que tiene viva la conversación: el language server de la app o el <c>agy</c>.</summary>
/// <param name="Inicio">Su hora de inicio en FILETIME (UTC): con el PID, lo identifica aunque el PID se reutilice.</param>
public readonly record struct Anfitrion(int Pid, long Inicio, string? Nombre);

/// <summary>
/// El archivo <c>%LOCALAPPDATA%\Atalaia\antigravity\&lt;conversationId&gt;.json</c> que escribe el hook en cada
/// evento y vigila el widget. Las horas, en ms desde 1970 (UTC).
/// </summary>
/// <param name="Raiz">La conversación principal (<c>rootConversationId</c>): la misma si no es un subagente.</param>
/// <param name="Desde">Desde cuándo está en <paramref name="Estado"/> (se conserva mientras no cambie).</param>
/// <param name="Hora">El último evento.</param>
/// <param name="Carpeta">El nombre de la carpeta en la que trabaja, para el título.</param>
/// <param name="Motivo">El <c>terminationReason</c> del último <c>Stop</c> (diagnóstico).</param>
/// <param name="FullyIdle">El <c>fullyIdle</c> del último <c>Stop</c> (diagnóstico: no cambia el estado).</param>
public sealed record ArchivoDeConversacion(
    string Id, string Raiz, string Evento, EstadoDeConversacion Estado, long Desde, long Hora, OrigenDeConversacion Origen,
    string? Carpeta, Anfitrion Anfitrion, string? Motivo, bool? FullyIdle = null);

/// <summary>El formato del archivo y la regla de cada evento: puro, para el hook y para las pruebas.</summary>
public static class FormatoDeConversacion
{
    /// <summary>La versión del formato (<c>v</c>). El lector acepta la suya y las siguientes que traigan lo mismo.</summary>
    public const int Version = 1;

    /// <summary>Un archivo más grande no es nuestro.</summary>
    public const int TamanoMaximo = 16 * 1024;

    /// <summary><c>%LOCALAPPDATA%\Atalaia\antigravity</c>.</summary>
    public static string CarpetaDelUsuario => Path.Combine(Atalaia.Comun.Identidad.CarpetaDeDatos, "antigravity");

    /// <summary>¿Vale como nombre de archivo? Los ids de Antigravity son UUID: letras, cifras y guiones, hasta 64.</summary>
    public static bool IdValido(string? id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
        foreach (var c in id)
            if (!(char.IsAsciiLetterOrDigit(c) || c == '-')) return false;
        return true;
    }

    /// <summary>
    /// El estado tras un evento: <c>PreInvocation</c> (y cualquier otro del bucle) → trabajando; <c>Stop</c> → libre;
    /// <c>SessionStart</c> → libre si es nueva. <c>fullyIdle</c> no cuenta: <c>agy</c> acaba casi siempre con <c>false</c>
    /// (sigue una tarea suya de fondo), y un subagente que siga trabajando tiene su propio archivo, que mantiene trabajando
    /// a su grupo. El «desde» se conserva mientras el estado no cambie y el proceso sea el mismo.
    /// </summary>
    public static ArchivoDeConversacion Siguiente(ArchivoDeConversacion? antes, EntradaDeHook e, string evento, Anfitrion anfitrion, OrigenDeConversacion origen, long ahora)
    {
        var mismo = antes is not null && antes.Anfitrion == anfitrion;
        var estado = evento switch
        {
            "Stop" => EstadoDeConversacion.Libre,
            "SessionStart" => mismo ? antes!.Estado : EstadoDeConversacion.Libre,
            _ => EstadoDeConversacion.Trabajando,
        };
        var desde = mismo && antes!.Estado == estado ? antes.Desde : ahora;
        return new ArchivoDeConversacion(
            e.Id, IdValido(e.Raiz) ? e.Raiz! : e.Id, evento, estado, desde, ahora, origen,
            e.Carpeta ?? antes?.Carpeta, anfitrion, evento == "Stop" ? e.Motivo : antes?.Motivo, evento == "Stop" ? e.FullyIdle : antes?.FullyIdle);
    }

    /// <summary>El origen: por el proceso (<c>agy.exe</c> o <c>language_server*.exe</c>) y, si no, por la carpeta del transcript.</summary>
    public static OrigenDeConversacion Origen(string? proceso, string? transcript)
    {
        var nombre = proceso is null ? null : Path.GetFileNameWithoutExtension(proceso);
        if (nombre is not null)
        {
            if (nombre.Equals("agy", StringComparison.OrdinalIgnoreCase)) return OrigenDeConversacion.Agy;
            if (nombre.StartsWith("language_server", StringComparison.OrdinalIgnoreCase)) return OrigenDeConversacion.App;
        }
        if (transcript is null) return OrigenDeConversacion.Desconocido;
        if (transcript.Contains(@"\antigravity-cli\", StringComparison.OrdinalIgnoreCase)) return OrigenDeConversacion.Agy;
        return transcript.Contains(@"\antigravity\", StringComparison.OrdinalIgnoreCase) ? OrigenDeConversacion.App : OrigenDeConversacion.Desconocido;
    }

    /// <summary>La entrada de un hook; null si no es un objeto JSON con un <c>conversationId</c> válido.</summary>
    public static EntradaDeHook? LeerEntrada(ReadOnlySpan<byte> json)
    {
        string? id = null, raiz = null, evento = null, motivo = null, cwd = null, espacio = null, transcript = null;
        bool? libre = null;
        try
        {
            var r = new Utf8JsonReader(json, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = 64 });
            if (!r.Read() || r.TokenType != JsonTokenType.StartObject) return null;
            while (r.Read() && r.TokenType == JsonTokenType.PropertyName)
            {
                var nombre = r.GetString();
                if (!r.Read()) return null;
                switch (nombre)
                {
                    case "conversationId": id = Texto(ref r); break;
                    case "rootConversationId": raiz = Texto(ref r); break;
                    case "hookEventName": evento = Texto(ref r); break;
                    case "terminationReason": motivo = Texto(ref r); break;
                    case "cwd": cwd = Texto(ref r); break;
                    case "transcriptPath": transcript = Texto(ref r); break;
                    case "fullyIdle": libre = r.TokenType is JsonTokenType.True or JsonTokenType.False ? r.GetBoolean() : null; break;
                    case "workspacePaths":
                        if (r.TokenType == JsonTokenType.StartArray)
                        {
                            while (r.Read() && r.TokenType != JsonTokenType.EndArray)
                            {
                                if (r.TokenType == JsonTokenType.String) espacio ??= r.GetString();
                                else r.Skip();
                            }
                        }
                        else r.Skip();
                        break;
                    default: r.Skip(); break;
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }
        if (!IdValido(id)) return null;
        return new EntradaDeHook(id!, raiz, evento, libre, Corto(motivo, 64), NombreDeCarpeta(espacio) ?? NombreDeCarpeta(cwd), transcript);
    }

    /// <summary>El archivo como JSON (UTF-8, en una línea).</summary>
    public static byte[] Escribir(ArchivoDeConversacion a)
    {
        using var flujo = new MemoryStream(512);
        using (var w = new Utf8JsonWriter(flujo))
        {
            w.WriteStartObject();
            w.WriteNumber("v", Version);
            w.WriteString("id", a.Id);
            w.WriteString("raiz", a.Raiz);
            w.WriteString("evento", a.Evento);
            w.WriteString("estado", a.Estado == EstadoDeConversacion.Trabajando ? "trabajando" : "libre");
            w.WriteNumber("desde", a.Desde);
            w.WriteNumber("hora", a.Hora);
            w.WriteString("origen", a.Origen switch { OrigenDeConversacion.App => "app", OrigenDeConversacion.Agy => "agy", _ => "desconocido" });
            if (a.Carpeta is not null) w.WriteString("carpeta", a.Carpeta);
            w.WriteNumber("pid", a.Anfitrion.Pid);
            w.WriteNumber("inicio", a.Anfitrion.Inicio);
            if (a.Anfitrion.Nombre is not null) w.WriteString("proceso", a.Anfitrion.Nombre);
            if (a.Motivo is not null) w.WriteString("motivo", a.Motivo);
            if (a.FullyIdle is bool libre) w.WriteBoolean("fullyIdle", libre);
            w.WriteEndObject();
        }
        return flujo.ToArray();
    }

    /// <summary>
    /// Lee un archivo; null si no vale (no es un objeto, le falta el id, el estado o la hora, o es de una versión
    /// anterior). Acepta campos nuevos de cualquier tipo.
    /// </summary>
    public static ArchivoDeConversacion? Leer(ReadOnlySpan<byte> json)
    {
        string? id = null, raiz = null, evento = null, estado = null, origen = null, carpeta = null, proceso = null, motivo = null;
        long? desde = null, hora = null, inicio = null, version = null;
        bool? fullyIdle = null;
        int pid = 0;
        try
        {
            var r = new Utf8JsonReader(json, new JsonReaderOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 16 });
            if (!r.Read() || r.TokenType != JsonTokenType.StartObject) return null;
            while (r.Read() && r.TokenType == JsonTokenType.PropertyName)
            {
                var nombre = r.GetString();
                if (!r.Read()) return null;
                switch (nombre)
                {
                    case "v": version = Numero(ref r); break;
                    case "id": id = Texto(ref r); break;
                    case "raiz": raiz = Texto(ref r); break;
                    case "evento": evento = Texto(ref r); break;
                    case "estado": estado = Texto(ref r); break;
                    case "desde": desde = Numero(ref r); break;
                    case "hora": hora = Numero(ref r); break;
                    case "origen": origen = Texto(ref r); break;
                    case "carpeta": carpeta = Texto(ref r); break;
                    case "pid": pid = Numero(ref r) is long p and > 0 and <= int.MaxValue ? (int)p : 0; break;
                    case "inicio": inicio = Numero(ref r); break;
                    case "proceso": proceso = Texto(ref r); break;
                    case "motivo": motivo = Texto(ref r); break;
                    case "fullyIdle": fullyIdle = r.TokenType is JsonTokenType.True or JsonTokenType.False ? r.GetBoolean() : null; break;
                    default: r.Skip(); break;
                }
            }
            if (r.TokenType != JsonTokenType.EndObject) return null;
        }
        catch (JsonException)
        {
            return null;
        }
        if (version is not long v || v < Version || !IdValido(id) || hora is not long h) return null;
        var e = estado switch
        {
            "trabajando" => EstadoDeConversacion.Trabajando,
            "libre" => EstadoDeConversacion.Libre,
            _ => (EstadoDeConversacion?)null,
        };
        if (e is null) return null;
        return new ArchivoDeConversacion(
            id!, IdValido(raiz) ? raiz! : id!, evento ?? "", e.Value, desde ?? h, h,
            origen switch { "app" => OrigenDeConversacion.App, "agy" => OrigenDeConversacion.Agy, _ => OrigenDeConversacion.Desconocido },
            Corto(carpeta, 260), new Anfitrion(pid, inicio ?? 0, Corto(proceso, 260)), Corto(motivo, 64), fullyIdle);
    }

    /// <summary>El último tramo de una ruta (<c>c:\…\mi-proyecto</c> → <c>mi-proyecto</c>); null si no hay.</summary>
    public static string? NombreDeCarpeta(string? ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta)) return null;
        var limpia = ruta.Trim().TrimEnd('\\', '/');
        var corte = limpia.LastIndexOfAny(['\\', '/']);
        var nombre = corte >= 0 ? limpia[(corte + 1)..] : limpia;
        return nombre.Length == 0 || nombre.EndsWith(':') ? null : Corto(nombre, 260);
    }

    private static string? Texto(ref Utf8JsonReader r)
    {
        if (r.TokenType == JsonTokenType.String) return r.GetString();
        r.Skip();
        return null;
    }

    private static long? Numero(ref Utf8JsonReader r)
    {
        if (r.TokenType == JsonTokenType.Number && r.TryGetInt64(out var n)) return n;
        if (r.TokenType == JsonTokenType.String && long.TryParse(r.GetString(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out n)) return n;
        r.Skip();
        return null;
    }

    private static string? Corto(string? texto, int maximo) => texto is null ? null : texto.Length <= maximo ? texto : texto[..maximo];
}
