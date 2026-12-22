using System.Diagnostics;
using System.IO;

namespace Atalaia.Cuota;

/// <summary>
/// Dónde están los programas que leen el uso:
/// <list type="bullet">
/// <item>Claude Code: el más nuevo de los que Claude Desktop guarda en cada perfil,
/// <c>&lt;perfil&gt;\claude-code\&lt;versión&gt;\&lt;hash&gt;\claude.exe</c>, verificado (con su <c>.verified</c>), y de los sueltos
/// (<c>~\.local\bin</c>, npm, scoop, winget y el PATH). Desktop borra las versiones viejas al actualizarse: se busca cada
/// vez (son unos pocos listados de carpetas).</item>
/// <item>agy: <c>%LOCALAPPDATA%\agy\bin\agy.exe</c> o, si no, el primero del PATH.</item>
/// </list>
/// </summary>
/// <param name="carpetaItinerante">%APPDATA%, donde npm instala lo global; por defecto, la de la carpeta del usuario.</param>
/// <param name="version">La versión de un <c>claude.exe</c>, o null si no es Claude Code (en las pruebas, un doble).</param>
public sealed class Programas(string carpetaLocal, string carpetaDeUsuario, string? path = null, string? carpetaItinerante = null, Func<string, Version?>? version = null)
{
    /// <summary>Los del usuario que ejecuta la app.</summary>
    public static Programas DelUsuario { get; } = new(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        carpetaItinerante: Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    private readonly string? _path = path ?? Environment.GetEnvironmentVariable("PATH");
    private readonly string _itinerante = carpetaItinerante ?? Path.Combine(carpetaDeUsuario, "AppData", "Roaming");
    private readonly Func<string, Version?> _version = version ?? VersionDe;

    /// <summary>Las carpetas <c>claude-code</c> de los perfiles de Claude Desktop (las dos rutas de los que tienen nombre).</summary>
    public IEnumerable<string> CarpetasDeClaudeCode()
    {
        // El perfil por defecto está en Claude-Data o, según la versión de la app, en lo que Windows le guarda de %APPDATA%.
        var cache = Path.Combine(carpetaLocal, "Packages", "Claude_pzs8sxrjxfjjc", "LocalCache");
        yield return Path.Combine(cache, "Roaming", "Claude", "claude-code");
        foreach (var raiz in new[] { Path.Combine(carpetaLocal, "Claude-Data"), Path.Combine(carpetaLocal, "ClaudeProfiles"), Path.Combine(cache, "Local", "ClaudeProfiles") })
        {
            foreach (var perfil in Subcarpetas(raiz))
                yield return Path.Combine(perfil, "claude-code");
        }
    }

    /// <summary>El <c>claude.exe</c> más nuevo, o null si no hay ninguno.</summary>
    public string? ClaudeCode()
    {
        (Version Version, string Exe)? mejor = null;
        foreach (var cc in CarpetasDeClaudeCode())
        {
            foreach (var carpeta in Subcarpetas(cc))
            {
                if (!Version.TryParse(Path.GetFileName(carpeta), out var v) || (mejor is { } m && Comparable(v) <= m.Version)) continue;
                foreach (var hash in Subcarpetas(carpeta))
                {
                    var exe = Path.Combine(hash, "claude.exe");
                    if (File.Exists(exe) && File.Exists(Path.Combine(hash, ".verified")))
                    {
                        mejor = (Comparable(v), exe);
                        break;
                    }
                }
            }
        }
        foreach (var exe in ClaudeCodeSueltos())
        {
            if (File.Exists(exe) && _version(exe) is { } v && (mejor is not { } m || Comparable(v) > m.Version)) mejor = (Comparable(v), exe);
        }
        return mejor?.Exe;
    }

    // Los claude.exe que no son de Claude Desktop: el instalador propio, npm global, scoop, winget y lo que haya en el PATH
    // (de cada carpeta, también lo que instalaría ahí npm, y scoop si es la suya de enlaces). Un npm antiguo, solo con
    // cli.js, no sirve: Claude Code se actualiza solo y Desktop trae el suyo.
    private IEnumerable<string> ClaudeCodeSueltos()
    {
        foreach (var carpeta in Subcarpetas(Path.Combine(carpetaLocal, "Microsoft", "WinGet", "Packages")))
        {
            if (Path.GetFileName(carpeta).StartsWith("Anthropic.ClaudeCode_", StringComparison.OrdinalIgnoreCase)) yield return Path.Combine(carpeta, "claude.exe");
        }
        foreach (var carpeta in CarpetasDelPath().Concat([Path.Combine(carpetaDeUsuario, ".local", "bin"), Path.Combine(_itinerante, "npm"), Path.Combine(carpetaDeUsuario, "scoop", "shims")]))
        {
            // Los alias de WindowsApps abren Claude Desktop, no Claude Code.
            if (Path.GetFileName(carpeta).Equals("WindowsApps", StringComparison.OrdinalIgnoreCase)) continue;
            yield return Path.Combine(carpeta, "claude.exe");
            yield return Path.Combine(carpeta, "node_modules", "@anthropic-ai", "claude-code", "bin", "claude.exe");
            if (Path.GetFileName(carpeta).Equals("shims", StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(carpeta) is { } scoop)
                yield return Path.Combine(scoop, "apps", "claude-code", "current", "claude.exe");
        }
    }

    // La que lleva el propio exe. Sin datos de versión puede ser Claude Code igual: vale, pero gana cualquier otro.
    private static Version? VersionDe(string exe)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(exe);
            if (info.ProductName is { Length: > 0 } producto && !producto.Contains("Claude Code", StringComparison.OrdinalIgnoreCase)) return null;
            return Version.TryParse(info.FileVersion, out var v) ? v : new Version(0, 0);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // «2.1.354» (la carpeta) y «2.1.354.0» (el exe) son la misma.
    private static Version Comparable(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    /// <summary>El <c>agy.exe</c>, o null si no está.</summary>
    public string? Agy() => Buscar("agy.exe", Path.Combine(carpetaLocal, "agy", "bin", "agy.exe"));

    // Su sitio de siempre o, si no, el primero del PATH.
    private string? Buscar(string nombre, string propio)
    {
        return File.Exists(propio) ? propio : CarpetasDelPath().Select(c => Path.Combine(c, nombre)).FirstOrDefault(File.Exists);
    }

    private IEnumerable<string> CarpetasDelPath() =>
        (_path ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(c => Path.TrimEndingDirectorySeparator(c.Trim('"')))
            // Una entrada relativa dependería de la carpeta de este proceso.
            .Where(c => Path.IsPathFullyQualified(c) && !c.Contains('\0'));

    private static IEnumerable<string> Subcarpetas(string carpeta)
    {
        try
        {
            return Directory.Exists(carpeta) ? Directory.GetDirectories(carpeta) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
