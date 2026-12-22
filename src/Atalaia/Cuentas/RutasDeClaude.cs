using System.Collections.Immutable;
using System.IO;
using Windows.Win32;

namespace Atalaia.Cuentas;

/// <summary>
/// Dónde vive cada perfil de Claude Desktop y cómo se reconoce una ruta de perfil (docs/como-funciona.md, «Claude»):
/// <list type="bullet">
/// <item>el perfil por defecto, en <c>%LOCALAPPDATA%\Claude-Data\claude_pzs8sxrjxfjjc</c> (lo crea un ayudante fuera
/// del contenedor MSIX) o, según la versión, en <c>…\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude</c> (donde
/// Windows guarda lo que la app cree escribir en <c>%APPDATA%\Claude</c>); se abre sin <c>--user-data-dir</c>;</item>
/// <item>los demás se abren con <c>--user-data-dir=%LOCALAPPDATA%\ClaudeProfiles\&lt;nombre&gt;</c>, pero Windows guarda lo que
/// escribe la app en <c>…\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Local\ClaudeProfiles\&lt;nombre&gt;</c>. Lo que escribe un
/// proceso de fuera del contenedor va a la ruta de verdad: por eso se miran las dos.</item>
/// </list>
/// </summary>
public sealed class RutasDeClaude
{
    /// <summary>La familia del paquete MSIX de Claude Desktop.</summary>
    public const string FamiliaDelPaquete = "Claude_pzs8sxrjxfjjc";

    /// <summary>El AUMID de la app, para <c>IApplicationActivationManager</c>.</summary>
    public const string IdDeAplicacion = FamiliaDelPaquete + "!Claude";

    /// <summary>El id de la cuenta del perfil por defecto. Los demás son <c>claude:&lt;carpeta en minúsculas&gt;</c>.</summary>
    public const string IdPorDefecto = "claude";

    private const string PrefijoDeId = "claude:";

    private readonly Func<string, string?> _rutaLarga;

    /// <param name="carpetaLocal">%LOCALAPPDATA% (en las pruebas, una carpeta propia).</param>
    /// <param name="rutaLarga">Pasa una ruta existente a su forma larga (sin nombres 8.3); null, la de Windows.</param>
    public RutasDeClaude(string carpetaLocal, Func<string, string?>? rutaLarga = null)
    {
        CarpetaLocal = Path.TrimEndingDirectorySeparator(Path.GetFullPath(carpetaLocal));
        _rutaLarga = rutaLarga ?? RutaLargaDeWindows;
        var cache = Path.Combine(CarpetaLocal, "Packages", FamiliaDelPaquete, "LocalCache");
        PerfilesPorDefecto = [Path.Combine(CarpetaLocal, "Claude-Data", "claude_pzs8sxrjxfjjc"), Path.Combine(cache, "Roaming", "Claude")];
        PerfilesReales = Path.Combine(CarpetaLocal, "ClaudeProfiles");
        CarpetaDelPaquete = Path.Combine(cache, "Local");
        PerfilesDelPaquete = Path.Combine(CarpetaDelPaquete, "ClaudeProfiles");
        Alias = Path.Combine(CarpetaLocal, "Microsoft", "WindowsApps", "claude-desktop.exe");
    }

    /// <summary>Las del usuario que ejecuta la app.</summary>
    public static RutasDeClaude DelUsuario { get; } = new(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    public string CarpetaLocal { get; }

    /// <summary>Las carpetas donde puede estar el perfil por defecto.</summary>
    public ImmutableArray<string> PerfilesPorDefecto { get; }

    /// <summary><c>%LOCALAPPDATA%\ClaudeProfiles</c>: la ruta que ve la app (y con la que se abre cada perfil).</summary>
    public string PerfilesReales { get; }

    /// <summary><c>…\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Local\ClaudeProfiles</c>: donde están de verdad los datos.</summary>
    public string PerfilesDelPaquete { get; }

    /// <summary>El alias de ejecución <c>claude-desktop.exe</c> (respaldo para abrir).</summary>
    public string Alias { get; }

    private string CarpetaDelPaquete { get; }

    /// <summary>
    /// La carpeta del perfil por defecto que usa la app, o null si Claude aún no se ha abierto nunca. Se mira cada vez:
    /// aparece al abrirlo por primera vez. La carpeta sola no basta (Windows deja alguna vacía): tiene que haber escrito
    /// en ella. Si ha escrito en las dos (cambió de sitio con una versión), la del último cambio.
    /// </summary>
    public string? PerfilPorDefecto()
    {
        (string Carpeta, DateTime Escrito)? mejor = null;
        foreach (var carpeta in PerfilesPorDefecto)
        {
            foreach (var archivo in new[] { "config.json", "Local State" })
            {
                var info = new FileInfo(Path.Combine(carpeta, archivo));
                if (info.Exists && (mejor is not { } m || info.LastWriteTimeUtc > m.Escrito)) mejor = (carpeta, info.LastWriteTimeUtc);
            }
        }
        return mejor?.Carpeta;
    }

    /// <summary>El id de cuenta de un perfil con nombre (la carpeta, sin distinguir mayúsculas).</summary>
    public static string IdDePerfil(string carpeta) => PrefijoDeId + carpeta.ToLowerInvariant();

    /// <summary>
    /// La ruta con la que se abre un perfil con nombre: <c>%LOCALAPPDATA%\ClaudeProfiles\&lt;nombre&gt;</c>, la que llevan los
    /// procesos que abren los lanzadores. Escrita siempre igual, porque Electron reconoce su instancia abierta por la ruta.
    /// </summary>
    public string RutaParaAbrir(string carpeta) => Path.Combine(PerfilesReales, carpeta);

    /// <summary>
    /// El id de la cuenta de una carpeta de datos: la de un <c>--user-data-dir</c> o la de la que sale un Claude Code.
    /// Sin carpeta (o vacía) es el perfil por defecto, como hace Electron. Null si no es de ningún perfil de Claude.
    /// Compara sin distinguir mayúsculas, con las barras normalizadas, sin la barra final, sin <c>.</c> ni <c>..</c> y
    /// con los nombres 8.3 pasados a largos. Un perfil con nombre es una carpeta de <c>ClaudeProfiles</c>, la real o la del
    /// paquete: los de otros sitios no salen entre las cuentas ni se abren desde aquí, así que no son de ninguna.
    /// </summary>
    public string? IdDeCarpetaDeDatos(string? carpeta)
    {
        if (string.IsNullOrWhiteSpace(carpeta)) return IdPorDefecto;
        var ruta = Normalizar(carpeta);
        if (ruta is null) return null;
        if (PerfilesPorDefecto.Any(p => Igual(ruta, p)) || Igual(ruta, Path.Combine(CarpetaDelPaquete, "Claude-Data", "claude_pzs8sxrjxfjjc"))) return IdPorDefecto;
        var padre = Path.GetDirectoryName(ruta);
        var nombre = Path.GetFileName(ruta);
        return padre is not null && nombre.Length > 0 && (Igual(padre, PerfilesReales) || Igual(padre, PerfilesDelPaquete))
            ? IdDePerfil(nombre)
            : null;
    }

    /// <summary>
    /// Una ruta absoluta en su forma de comparar (ver <see cref="IdDeCarpetaDeDatos"/>), o null si no es absoluta:
    /// una relativa depende de la carpeta de trabajo de otro proceso, que no se sabe.
    /// </summary>
    public string? Normalizar(string ruta)
    {
        var r = ruta.Trim().Trim('"').Replace('/', '\\');
        if (r.StartsWith(@"\\?\UNC\", StringComparison.Ordinal)) r = @"\\" + r[8..];
        else if (r.StartsWith(@"\\?\", StringComparison.Ordinal)) r = r[4..];
        if (!Path.IsPathFullyQualified(r)) return null;
        try
        {
            r = Path.GetFullPath(r);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
        r = Path.TrimEndingDirectorySeparator(r);
        return r.Contains('~') ? ConNombresLargos(r) : r;
    }

    private static bool Igual(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // Un nombre 8.3 («C:\Users\ANAPRE~1\…») se pasa a largo con la parte que existe; lo de detrás (que puede existir
    // solo dentro del contenedor del paquete) se deja tal cual.
    private string ConNombresLargos(string ruta)
    {
        var existe = ruta;
        var resto = "";
        while (existe.Length > 3)
        {
            var larga = _rutaLarga(existe);
            if (larga is not null) return Path.TrimEndingDirectorySeparator(Path.Join(larga, resto));
            var padre = Path.GetDirectoryName(existe);
            if (padre is null) break;
            resto = Path.Join(Path.GetFileName(existe), resto);
            existe = padre;
        }
        return ruta;
    }

    private static string? RutaLargaDeWindows(string ruta)
    {
        Span<char> bufer = stackalloc char[1024];
        var largo = PInvoke.GetLongPathName(ruta, bufer);
        return largo is > 0 and < 1024 ? bufer[..(int)largo].ToString() : null;
    }
}
