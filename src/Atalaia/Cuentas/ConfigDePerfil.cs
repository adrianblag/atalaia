using System.Buffers;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Atalaia.Comun;

namespace Atalaia.Cuentas;

/// <summary>Cómo acaba escribir el segundo plano de un perfil.</summary>
public enum EscrituraDeConfig
{
    /// <summary>Escrito.</summary>
    Escrito,

    /// <summary>Ya tenía ese valor: no se toca el archivo.</summary>
    YaEstaba,

    /// <summary>El archivo no es un JSON que la app aceptaría (o <c>preferences</c> no es un objeto): no se toca.</summary>
    NoValido,

    /// <summary>No se ha podido leer o escribir (en uso, sin permiso…).</summary>
    Fallo,
}

/// <summary>
/// <c>claude_desktop_config.json</c> de un perfil de Claude Desktop, solo para <c>preferences.menuBarEnabled</c> («Seguir en
/// segundo plano al cerrar»). La app lo lee una vez al arrancar y lo
/// reescribe entero, así que solo se escribe con su instancia cerrada (lo comprueba quien llama), de forma atómica
/// (temporal y renombrar) y con el resto tal cual. Puede llevar <c>mcpServers</c> con variables de entorno: nunca va al
/// registro, y al leer se saltan los demás valores sin convertirlos en texto.
/// </summary>
public static class ConfigDePerfil
{
    public const string Archivo = "claude_desktop_config.json";

    private const int TamanoMaximo = 4 * 1024 * 1024;

    private static ReadOnlySpan<byte> Bom => [0xEF, 0xBB, 0xBF];

    /// <summary>
    /// El segundo plano de un perfil: el valor de <c>preferences.menuBarEnabled</c>; true si falta (el de la app por
    /// defecto) o si no hay archivo; null si no se puede leer o no es JSON.
    /// </summary>
    public static bool? LeerSegundoPlano(string carpeta)
    {
        var ruta = Path.Combine(carpeta, Archivo);
        byte[]? bufer = null;
        var leidos = 0;
        try
        {
            if (!File.Exists(ruta)) return true;
            using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
            if (flujo.Length > TamanoMaximo) return null;
            if (flujo.Length == 0) return null;
            bufer = ArrayPool<byte>.Shared.Rent((int)flujo.Length);
            int n;
            while (leidos < bufer.Length && (n = flujo.Read(bufer, leidos, bufer.Length - leidos)) > 0) leidos += n;
            return LeerSegundoPlano(bufer.AsSpan(0, leidos));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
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

    /// <summary>Lo mismo, sobre los bytes del archivo.</summary>
    public static bool? LeerSegundoPlano(ReadOnlySpan<byte> json)
    {
        if (json.StartsWith(Bom)) json = json[Bom.Length..];
        try
        {
            var lector = new Utf8JsonReader(json, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (!lector.Read() || lector.TokenType != JsonTokenType.StartObject) return null;
            bool? valor = true;
            while (lector.Read() && lector.TokenType == JsonTokenType.PropertyName)
            {
                var esPreferencias = lector.ValueTextEquals("preferences"u8);
                if (!lector.Read()) return null;
                if (esPreferencias && lector.TokenType == JsonTokenType.StartObject)
                {
                    while (lector.Read() && lector.TokenType == JsonTokenType.PropertyName)
                    {
                        var esLaClave = lector.ValueTextEquals("menuBarEnabled"u8);
                        if (!lector.Read()) return null;
                        if (esLaClave) valor = lector.TokenType switch { JsonTokenType.True => true, JsonTokenType.False => false, _ => valor };
                        else if (!lector.TrySkip()) return null;
                    }
                }
                else if (!lector.TrySkip()) return null;
            }
            return valor;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Escribe <c>preferences.menuBarEnabled</c> en el perfil de <paramref name="carpeta"/>, con el resto igual (orden,
    /// números y textos). Sin archivo, lo crea solo con eso. Solo con la instancia del perfil cerrada.
    /// </summary>
    public static EscrituraDeConfig EscribirSegundoPlano(string carpeta, bool valor)
    {
        var ruta = Path.Combine(carpeta, Archivo);
        try
        {
            JsonObject raiz;
            if (File.Exists(ruta))
            {
                var bytes = File.ReadAllBytes(ruta);
                try
                {
                    // Como la app (disallowComments): sin comentarios ni comas finales. Si no lo acepta ella, no se toca.
                    var json = bytes.AsSpan();
                    if (json.StartsWith(Bom)) json = json[Bom.Length..];
                    if (bytes.Length > TamanoMaximo || JsonNode.Parse(json) is not JsonObject leido) return EscrituraDeConfig.NoValido;
                    raiz = leido;
                }
                catch (JsonException)
                {
                    return EscrituraDeConfig.NoValido;
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(bytes);
                }
            }
            else
            {
                raiz = [];
            }

            JsonObject preferencias;
            switch (raiz["preferences"])
            {
                case null when !raiz.ContainsKey("preferences"):
                    preferencias = [];
                    raiz["preferences"] = preferencias;
                    break;
                case JsonObject p:
                    preferencias = p;
                    break;
                default:
                    return EscrituraDeConfig.NoValido;
            }
            if (preferencias["menuBarEnabled"] is JsonValue actual && actual.GetValueKind() == (valor ? JsonValueKind.True : JsonValueKind.False))
                return EscrituraDeConfig.YaEstaba;
            preferencias["menuBarEnabled"] = valor;

            EscribirAtomico(ruta, raiz);
            return EscrituraDeConfig.Escrito;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Cuentas", $"No se ha podido escribir el segundo plano en {Path.GetFileName(carpeta)}: {ex.GetType().Name} (0x{ex.HResult:X8})");
            return EscrituraDeConfig.Fallo;
        }
    }

    /// <summary>
    /// JSON con sangría de 2 espacios (como lo escribe la app) y sin escapar los acentos, a un temporal al lado y
    /// renombrado encima: quien lea, la app o el widget, ve el archivo de antes o el de después, nunca a medias.
    /// </summary>
    internal static void EscribirAtomico(string ruta, JsonNode raiz)
    {
        var temporal = ruta + "." + Guid.NewGuid().ToString("N")[..8] + ".am.tmp";
        try
        {
            using (var flujo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            using (var escritor = new Utf8JsonWriter(flujo, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                raiz.WriteTo(escritor);
            }
            // Un antivirus o el indexador pueden tenerlo abierto un momento: unos pocos intentos.
            for (var intento = 1; ; intento++)
            {
                try
                {
                    File.Move(temporal, ruta, overwrite: true);
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && intento < 5)
                {
                    Thread.Sleep(50 * intento);
                }
            }
        }
        finally
        {
            try { File.Delete(temporal); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}

/// <summary>
/// Crea un perfil de Claude Desktop para «Añadir cuenta de Claude»: la carpeta en <c>ClaudeProfiles</c> del paquete (donde
/// lee y escribe la app) con <c>claude_desktop_config.json</c> y el segundo plano encendido. Así ya es
/// un perfil para el descubridor, antes de que la app lo abra.
/// </summary>
public static class CreadorDePerfiles
{
    private static readonly string[] Reservados = ["con", "prn", "aux", "nul", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9"];

    /// <summary>
    /// La carpeta de un nombre: minúsculas, sin acentos, solo letras y cifras ASCII, con guiones entre palabras
    /// («Trabajo 3» → <c>trabajo-3</c>, «Clínica» → <c>clinica</c>). Null si no queda nada (<see cref="Crear"/> le busca otra).
    /// </summary>
    public static string? CarpetaPara(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return null;
        var texto = new StringBuilder();
        var guion = false;
        foreach (var c in nombre.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            var minuscula = char.ToLowerInvariant(c);
            if (char.IsAsciiLetterOrDigit(minuscula))
            {
                if (guion && texto.Length > 0) texto.Append('-');
                guion = false;
                texto.Append(minuscula);
            }
            else
            {
                guion = true;
            }
            if (texto.Length >= 32) break;
        }
        var carpeta = texto.ToString().TrimEnd('-');
        if (carpeta.Length == 0) return null;
        return Reservados.Contains(carpeta) ? carpeta + "-1" : carpeta;
    }

    /// <summary>
    /// Crea el perfil y devuelve su carpeta (el nombre, sin ruta). Si ya hay uno con ese nombre (en cualquiera de las dos
    /// rutas), le pone «-2», «-3»… Un nombre sin letras latinas (日本, Алиса) da <c>cuenta-1</c>, <c>cuenta-2</c>…: el
    /// visible lo guarda quien llama. Null si no tiene ni letras ni cifras.
    /// </summary>
    public static string? Crear(RutasDeClaude rutas, string nombre)
    {
        var suya = CarpetaPara(nombre);
        if (suya is null && !nombre.EnumerateRunes().Any(Rune.IsLetterOrDigit)) return null;
        for (var n = 1; n < 100; n++)
        {
            var carpeta = suya is null ? $"cuenta-{n}" : n == 1 ? suya : $"{suya}-{n}";
            var enPaquete = Path.Combine(rutas.PerfilesDelPaquete, carpeta);
            if (Directory.Exists(enPaquete) || Directory.Exists(Path.Combine(rutas.PerfilesReales, carpeta))) continue;
            Directory.CreateDirectory(enPaquete);
            if (ConfigDePerfil.EscribirSegundoPlano(enPaquete, true) != EscrituraDeConfig.Escrito)
                throw new IOException("No se ha podido escribir la configuración del perfil nuevo");
            Registro.Info("Cuentas", $"Perfil nuevo de Claude: {carpeta}");
            return carpeta;
        }
        return null;
    }
}
