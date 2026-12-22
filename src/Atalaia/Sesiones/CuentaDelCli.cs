using System.Buffers;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Atalaia.Sesiones;

/// <summary>
/// La cuenta con la que ha iniciado sesión Claude Code suelto (<c>~/.claude.json</c> › <c>oauthAccount</c> ›
/// <c>accountUuid</c>). Ese archivo guarda también el correo y el nombre de la cuenta: se recorre con
/// <see cref="Utf8JsonReader"/>, saltando todo lo demás sin convertirlo en texto, y el búfer se borra al acabar. Claude
/// Code lo reescribe a menudo: se relee solo si cambian su fecha o su tamaño.
/// </summary>
public sealed class CuentaDelCli(string archivo)
{
    private const int TamanoMaximo = 16 * 1024 * 1024;
    private readonly Lock _cerrojo = new();
    private (DateTime Escrito, long Largo) _visto;
    private string? _uuid;


    /// <summary>El UUID de la cuenta, o null si no hay sesión iniciada o no se puede leer.</summary>
    public string? Cuenta()
    {
        lock (_cerrojo)
        {
            try
            {
                var info = new FileInfo(archivo);
                if (!info.Exists) return _uuid = null;
                var visto = (info.LastWriteTimeUtc, info.Length);
                if (visto == _visto) return _uuid;
                // Si estaba a medio escribir, no se apunta como visto: se vuelve a leer la próxima vez.
                var (leido, uuid) = Leer(archivo);
                if (leido) _visto = visto;
                return _uuid = uuid;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return _uuid;
            }
        }
    }

    private static (bool Leido, string? Uuid) Leer(string archivo)
    {
        byte[]? bufer = null;
        var leidos = 0;
        try
        {
            using var flujo = new FileStream(archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
            if (flujo.Length is 0 or > TamanoMaximo) return (true, null);
            bufer = ArrayPool<byte>.Shared.Rent((int)flujo.Length);
            int n;
            while (leidos < bufer.Length && (n = flujo.Read(bufer, leidos, bufer.Length - leidos)) > 0) leidos += n;
            return Leer(bufer.AsSpan(0, leidos));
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

    /// <summary>Lo mismo sobre los bytes: si se ha podido leer entero y la cuenta (null si no la hay).</summary>
    public static (bool Leido, string? Uuid) Leer(ReadOnlySpan<byte> json)
    {
        try
        {
            var r = new Utf8JsonReader(json, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (!r.Read() || r.TokenType != JsonTokenType.StartObject) return (true, null);
            while (r.Read() && r.TokenType == JsonTokenType.PropertyName)
            {
                var esLaCuenta = r.ValueTextEquals("oauthAccount"u8);
                if (!r.Read()) return (false, null);
                if (!esLaCuenta)
                {
                    if (!r.TrySkip()) return (false, null);
                    continue;
                }
                if (r.TokenType != JsonTokenType.StartObject) return (true, null);
                while (r.Read() && r.TokenType == JsonTokenType.PropertyName)
                {
                    var esElUuid = r.ValueTextEquals("accountUuid"u8);
                    if (!r.Read()) return (false, null);
                    if (esElUuid)
                        return (true, r.TokenType == JsonTokenType.String && Guid.TryParse(r.GetString(), out var g) ? g.ToString("D") : null);
                    if (!r.TrySkip()) return (false, null);
                }
                return (true, null);
            }
            return (true, null);
        }
        catch (JsonException)
        {
            return (false, null);
        }
    }
}
