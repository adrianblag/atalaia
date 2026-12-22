using System.Buffers.Text;
using System.Globalization;
using System.Text.Json;

namespace Atalaia.Sesiones;

/// <summary>
/// Lo que se usa de un <c>~/.claude/sessions/&lt;pid&gt;.json</c> de Claude Code. Todo es opcional
/// menos el PID: el formato es interno y cambia entre versiones, así que lo que falte se trata más arriba.
/// </summary>
/// <param name="ProcStart">La hora de inicio del proceso en FILETIME (<c>procStart</c>, o <c>procStartFt</c>), si viene.</param>
/// <param name="ProcStartAlterno">El otro de los dos, si vienen ambos y son distintos (se acepta cualquiera).</param>
/// <param name="Status">El <c>status</c> tal cual (<c>busy</c>, <c>idle</c>, <c>waiting</c>, <c>shell</c>…).</param>
/// <param name="Tempo">El <c>tempo</c> del clasificador de progreso (<c>active</c>, <c>idle</c>, <c>blocked</c>): el respaldo si falta <c>status</c>.</param>
/// <param name="StatusUpdatedAt">Cuándo se escribió <c>status</c> (ms desde 1970).</param>
public sealed record RegistroDeSesion(
    int Pid,
    long? ProcStart = null,
    long? ProcStartAlterno = null,
    string? SessionId = null,
    string? HostSessionId = null,
    string? Nombre = null,
    string? Cwd = null,
    string? Status = null,
    string? WaitingFor = null,
    string? Tempo = null,
    long? StatusUpdatedAt = null,
    long? UpdatedAt = null,
    long? StartedAt = null,
    string? Entrypoint = null,
    string? Kind = null,
    string? Version = null,
    bool Spare = false);

/// <summary>Cómo fue la lectura de un registro.</summary>
public enum LecturaDeRegistro
{
    /// <summary>Leído.</summary>
    Bien,

    /// <summary>JSON incompleto o roto: se está escribiendo. Se vuelve a leer al poco.</summary>
    AMedias,

    /// <summary>JSON entero pero no es un registro (no es un objeto o no tiene PID): no se vuelve a mirar hasta que cambie.</summary>
    NoVale,
}

/// <summary>
/// El lector tolerante de los registros de sesión. Recorre el primer nivel con <see cref="Utf8JsonReader"/> y se queda
/// con los campos que conoce, en el tipo que traigan (un número o un texto con el número), saltando el resto sin
/// convertirlo: así acepta a la vez varias versiones del formato. Ningún campo es secreto (los secretos van en los
/// <c>.key</c> de al lado, que no se abren nunca), pero tampoco se guarda nada que no se use.
/// </summary>
public static class LectorDeRegistro
{
    private static readonly JsonReaderOptions Opciones = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = 16 };

    /// <summary>Lee un registro. <paramref name="pidDelNombre"/> es el del nombre del archivo: vale si el JSON no lo trae.</summary>
    public static (LecturaDeRegistro Lectura, RegistroDeSesion? Registro) Leer(ReadOnlySpan<byte> json, int pidDelNombre)
    {
        if (json.IsEmpty) return (LecturaDeRegistro.AMedias, null);
        // La marca de orden de bytes de UTF-8, por si alguna versión la escribe.
        if (json.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) json = json[3..];
        int? pid = null;
        long? procStart = null, procStartFt = null, statusUpdatedAt = null, updatedAt = null, startedAt = null;
        string? sessionId = null, host = null, nombre = null, cwd = null, status = null, waitingFor = null, tempo = null, entrypoint = null, kind = null, version = null;
        var spare = false;
        try
        {
            var r = new Utf8JsonReader(json, Opciones);
            if (!r.Read()) return (LecturaDeRegistro.AMedias, null);
            if (r.TokenType != JsonTokenType.StartObject) return (LecturaDeRegistro.NoVale, null);
            while (true)
            {
                if (!r.Read()) return (LecturaDeRegistro.AMedias, null);
                if (r.TokenType == JsonTokenType.EndObject) break;
                if (r.TokenType != JsonTokenType.PropertyName) return (LecturaDeRegistro.NoVale, null);
                var campo = Campo(ref r);
                if (!r.Read()) return (LecturaDeRegistro.AMedias, null);
                switch (campo)
                {
                    case Campos.Pid: pid = Entero(ref r) is long p and > 0 and <= int.MaxValue ? (int)p : null; break;
                    case Campos.ProcStart: procStart = Entero(ref r); break;
                    case Campos.ProcStartFt: procStartFt = Entero(ref r); break;
                    case Campos.SessionId: sessionId = Texto(ref r); break;
                    case Campos.HostSessionId: host = Texto(ref r); break;
                    case Campos.Name: nombre = Texto(ref r); break;
                    case Campos.Cwd: cwd = Texto(ref r); break;
                    case Campos.Status: status = Texto(ref r); break;
                    case Campos.WaitingFor: waitingFor = Texto(ref r); break;
                    case Campos.Tempo: tempo = Texto(ref r); break;
                    case Campos.StatusUpdatedAt: statusUpdatedAt = Entero(ref r); break;
                    case Campos.UpdatedAt: updatedAt = Entero(ref r); break;
                    case Campos.StartedAt: startedAt = Entero(ref r); break;
                    case Campos.Entrypoint: entrypoint = Texto(ref r); break;
                    case Campos.Kind: kind = Texto(ref r); break;
                    case Campos.Version: version = Texto(ref r); break;
                    case Campos.Spare: spare = r.TokenType == JsonTokenType.True; break;
                }
                // Lo que no se ha leído (otros campos, objetos, listas) se salta entero.
                if (r.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray && !r.TrySkip()) return (LecturaDeRegistro.AMedias, null);
            }
            // Lo que venga detrás del objeto (otro a medio escribir encima) también es un registro a medias.
            if (r.Read()) return (LecturaDeRegistro.AMedias, null);
        }
        catch (JsonException)
        {
            return (LecturaDeRegistro.AMedias, null);
        }

        pid ??= pidDelNombre > 0 ? pidDelNombre : null;
        if (pid is null) return (LecturaDeRegistro.NoVale, null);
        // procStart es el de siempre; procStartFt, por si alguna versión lo separa. Si vienen los dos, valen los dos.
        var inicio = procStart ?? procStartFt;
        var alterno = procStart is not null && procStartFt is not null && procStartFt != procStart ? procStartFt : null;
        return (LecturaDeRegistro.Bien, new RegistroDeSesion(pid.Value, inicio, alterno, sessionId, host, nombre, cwd, status, waitingFor, tempo,
            statusUpdatedAt, updatedAt, startedAt, entrypoint, kind, version, spare));
    }

    private enum Campos
    {
        Otro, Pid, ProcStart, ProcStartFt, SessionId, HostSessionId, Name, Cwd, Status, WaitingFor, Tempo, StatusUpdatedAt,
        UpdatedAt, StartedAt, Entrypoint, Kind, Version, Spare,
    }

    private static Campos Campo(ref Utf8JsonReader r) =>
        r.ValueTextEquals("pid"u8) ? Campos.Pid
        : r.ValueTextEquals("procStart"u8) ? Campos.ProcStart
        : r.ValueTextEquals("procStartFt"u8) ? Campos.ProcStartFt
        : r.ValueTextEquals("sessionId"u8) ? Campos.SessionId
        : r.ValueTextEquals("hostSessionId"u8) ? Campos.HostSessionId
        : r.ValueTextEquals("name"u8) ? Campos.Name
        : r.ValueTextEquals("cwd"u8) ? Campos.Cwd
        : r.ValueTextEquals("status"u8) ? Campos.Status
        : r.ValueTextEquals("waitingFor"u8) ? Campos.WaitingFor
        : r.ValueTextEquals("tempo"u8) ? Campos.Tempo
        : r.ValueTextEquals("statusUpdatedAt"u8) ? Campos.StatusUpdatedAt
        : r.ValueTextEquals("updatedAt"u8) ? Campos.UpdatedAt
        : r.ValueTextEquals("startedAt"u8) ? Campos.StartedAt
        : r.ValueTextEquals("entrypoint"u8) ? Campos.Entrypoint
        : r.ValueTextEquals("kind"u8) ? Campos.Kind
        : r.ValueTextEquals("version"u8) ? Campos.Version
        : r.ValueTextEquals("spare"u8) ? Campos.Spare
        : Campos.Otro;

    // Un texto, o null si es otra cosa (también si es muy largo: un título no pasa de unos cientos de caracteres).
    private static string? Texto(ref Utf8JsonReader r)
    {
        if (r.TokenType != JsonTokenType.String) return null;
        var largo = r.HasValueSequence ? r.ValueSequence.Length : r.ValueSpan.Length;
        return largo > 4096 ? null : r.GetString();
    }

    // Un entero, venga como número (1797602034374) o como texto ("134420756340501125"); null si no lo es.
    private static long? Entero(ref Utf8JsonReader r)
    {
        if (r.TokenType == JsonTokenType.Number)
        {
            if (r.TryGetInt64(out var n)) return n;
            // Un número con decimales (ms con fracción): se trunca.
            return r.TryGetDouble(out var d) && double.IsFinite(d) && Math.Abs(d) < 9e18 ? (long)d : null;
        }
        if (r.TokenType != JsonTokenType.String || r.HasValueSequence) return null;
        var texto = r.ValueSpan;
        if (!r.ValueIsEscaped && Utf8Parser.TryParse(texto, out long v, out var usados) && usados == texto.Length) return v;
        return long.TryParse(r.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v2) ? v2 : null;
    }
}
