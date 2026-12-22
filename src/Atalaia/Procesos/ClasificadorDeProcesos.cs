using System.Collections.Immutable;
using System.IO;

namespace Atalaia.Procesos;

/// <summary>Qué es un proceso de las apps que se vigilan.</summary>
public enum TipoDeProceso
{
    /// <summary>Claude Desktop (Electron del paquete MSIX, <c>WindowsApps\Claude_…\app\claude.exe</c>).</summary>
    ClaudeApp,

    /// <summary>Claude Code lanzado por un perfil de Claude Desktop (<c>&lt;perfil&gt;\claude-code\&lt;versión&gt;\…\claude.exe</c>).</summary>
    ClaudeCode,

    /// <summary>Otro <c>claude.exe</c>: Claude Code suelto (<c>~\.local\bin</c>, en una terminal).</summary>
    ClaudeCodeSuelto,

    /// <summary>La app de Antigravity (el <c>Antigravity.exe</c> principal).</summary>
    Antigravity,

    /// <summary>La app de Gemini (<c>Google\Gemini\app-x.y.z\Gemini.exe</c>).</summary>
    Gemini,
}

/// <summary>Lo que se lee de un proceso candidato: quién es, de dónde sale y con qué argumentos.</summary>
/// <param name="Nombre">El nombre del proceso, sin «.exe» (el de <c>Process.ProcessName</c>).</param>
/// <param name="Ruta">La ruta del ejecutable; null si no se pudo leer.</param>
/// <param name="Args">La línea de órdenes partida (el primero es el programa); vacía si no se pudo leer.</param>
/// <param name="Inicio">Cuándo arrancó (UTC).</param>
public sealed record ProcesoLeido(int Pid, int PidPadre, string Nombre, string? Ruta, IReadOnlyList<string> Args, DateTime Inicio);

/// <summary>Un proceso de una de las apps, ya clasificado.</summary>
/// <param name="DirectorioDeDatos">El <c>--user-data-dir</c> tal cual lo lleva (solo Claude Desktop; null si no lo lleva).</param>
/// <param name="ConVentana">Tiene alguna ventana a la vista (solo se mira en las apps: Claude, Antigravity y Gemini).</param>
public sealed record ProcesoDeApp(int Pid, TipoDeProceso Tipo, string Ruta, string? DirectorioDeDatos, DateTime Inicio, bool ConVentana = false);

/// <summary>
/// Clasifica por la ruta y los argumentos (docs/como-funciona.md). Las reglas son puras: el lector de Windows solo les da lo leído.
/// </summary>
public static class ClasificadorDeProcesos
{
    // Los únicos nombres que se miran: de los ~300 procesos del sistema, solo estos se abren y se leen.
    private static readonly string[] Nombres = ["claude", "antigravity", "gemini"];

    // Argumentos con los que Antigravity.exe hace de Node (ELECTRON_RUN_AS_NODE): lo lanzan su servidor y agy.
    private static readonly string[] InterruptoresDeNode = ["import", "require", "r", "eval", "e", "print", "p", "input-type", "loader", "experimental-loader"];

    /// <summary>¿Hay que leer este proceso? (por su nombre, con «.exe» o sin él, sin distinguir mayúsculas).</summary>
    public static bool EsCandidato(string nombre) => EsCandidato(nombre.AsSpan());

    /// <summary>Lo mismo sobre el nombre de la imagen tal como lo da la lista del sistema («claude.exe»), sin copiarlo.</summary>
    public static bool EsCandidato(ReadOnlySpan<char> nombre)
    {
        nombre = SinExtension(nombre);
        foreach (var n in Nombres)
            if (nombre.Equals(n, StringComparison.OrdinalIgnoreCase)) return true;
        return EsServidorDeAntigravity(nombre);
    }

    /// <summary>El nombre sin «.exe» (como <c>Process.ProcessName</c>).</summary>
    public static ReadOnlySpan<char> SinExtension(ReadOnlySpan<char> nombre) =>
        nombre.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? nombre[..^4] : nombre;

    /// <summary>¿Es un servidor de lenguaje de Antigravity? De él solo importa quién es su padre (la app).</summary>
    public static bool EsServidorDeAntigravity(ReadOnlySpan<char> nombre) => nombre.StartsWith("language_server", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Clasifica los procesos leídos y se queda con los que importan: las apps (solo su proceso principal, sin
    /// <c>--type=</c>) y los Claude Code. Los hijos de Electron, el Antigravity que hace de Node, los servidores de
    /// Antigravity y los ayudantes de Gemini se descartan.
    /// </summary>
    public static ImmutableArray<ProcesoDeApp> Clasificar(IEnumerable<ProcesoLeido> leidos)
    {
        var lista = leidos as IReadOnlyCollection<ProcesoLeido> ?? [.. leidos];
        var resultado = ImmutableArray.CreateBuilder<ProcesoDeApp>();
        var antigravity = new List<ProcesoLeido>();
        HashSet<int>? padresDeServidor = null;

        foreach (var p in lista)
        {
            // Del servidor de Antigravity basta su padre: el lector ni siquiera lo abre.
            if (EsServidorDeAntigravity(p.Nombre))
            {
                (padresDeServidor ??= []).Add(p.PidPadre);
                continue;
            }
            if (p.Ruta is not { Length: > 0 } ruta)
            {
                // No se deja leer (abierto como administrador). De Antigravity basta el nombre: el principal es el que no es
                // hijo de otro. De un claude.exe no se puede saber ni si es la app o Claude Code.
                if (p.Nombre.Equals("antigravity", StringComparison.OrdinalIgnoreCase)
                    && !lista.Any(o => o.Pid == p.PidPadre && o.Nombre.Equals(p.Nombre, StringComparison.OrdinalIgnoreCase))) antigravity.Add(p);
                continue;
            }
            switch (Path.GetFileName(ruta).ToLowerInvariant())
            {
                case "claude.exe":
                    if (EsDeClaudeDesktop(ruta))
                    {
                        if (EsPrincipal(p)) resultado.Add(new ProcesoDeApp(p.Pid, TipoDeProceso.ClaudeApp, ruta, LineaDeOrdenes.Interruptor(p.Args, "user-data-dir"), p.Inicio));
                    }
                    else
                    {
                        var tipo = CarpetaDeClaudeCode(ruta) is null ? TipoDeProceso.ClaudeCodeSuelto : TipoDeProceso.ClaudeCode;
                        resultado.Add(new ProcesoDeApp(p.Pid, tipo, ruta, null, p.Inicio));
                    }
                    break;
                case "antigravity.exe":
                    if (EsPrincipal(p) && !HaceDeNode(p.Args)) antigravity.Add(p);
                    break;
                case "gemini.exe":
                    // El Gemini.exe de la raíz solo lanza el de app-x.y.z y sale; el de verdad es este.
                    if (EsPrincipal(p) && Path.GetFileName(Path.GetDirectoryName(ruta))?.StartsWith("app-", StringComparison.OrdinalIgnoreCase) == true)
                        resultado.Add(new ProcesoDeApp(p.Pid, TipoDeProceso.Gemini, ruta, null, p.Inicio));
                    break;
            }
        }

        // Antigravity: si alguno es el padre de su servidor (language_server), ese es la app; si no (aún no ha
        // arrancado el servidor), valen todos los que quedan.
        var conServidor = padresDeServidor is null ? [] : antigravity.Where(a => padresDeServidor.Contains(a.Pid)).ToList();
        foreach (var a in conServidor.Count > 0 ? conServidor : antigravity)
            resultado.Add(new ProcesoDeApp(a.Pid, TipoDeProceso.Antigravity, a.Ruta ?? a.Nombre + ".exe", null, a.Inicio));
        return resultado.ToImmutable();
    }

    /// <summary>
    /// La carpeta de datos de la que sale un Claude Code de perfil: lo que va antes de <c>\claude-code\</c> en su ruta
    /// (<c>…\Claude-Data\claude_pzs8sxrjxfjjc</c> o <c>…\ClaudeProfiles\&lt;nombre&gt;</c>). Null si no es de un perfil.
    /// </summary>
    public static string? CarpetaDeClaudeCode(string ruta)
    {
        var i = ruta.IndexOf(@"\claude-code\", StringComparison.OrdinalIgnoreCase);
        return i > 0 ? ruta[..i] : null;
    }

    // El Electron de Claude Desktop vive en la carpeta app del paquete: WindowsApps\Claude_<versión>_<arq>__<editor>\app.
    private static bool EsDeClaudeDesktop(string ruta)
    {
        var carpeta = Path.GetDirectoryName(ruta);
        if (carpeta is null || !Path.GetFileName(carpeta).Equals("app", StringComparison.OrdinalIgnoreCase)) return false;
        var paquete = Path.GetFileName(Path.GetDirectoryName(carpeta));
        return paquete is not null && paquete.StartsWith("Claude_", StringComparison.OrdinalIgnoreCase)
            && ruta.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase);
    }

    // El proceso principal de una app Electron es el que no lleva --type= (renderer, gpu-process, utility…).
    private static bool EsPrincipal(ProcesoLeido p) => p.Args.Count > 0 && !LineaDeOrdenes.Tiene(p.Args, "type");

    private static bool HaceDeNode(IReadOnlyList<string> args)
    {
        foreach (var n in InterruptoresDeNode)
            if (LineaDeOrdenes.Tiene(args, n)) return true;
        foreach (var a in LineaDeOrdenes.Posicionales(args))
            if (a.EndsWith(".js", StringComparison.OrdinalIgnoreCase) || a.EndsWith(".cjs", StringComparison.OrdinalIgnoreCase)
                || a.EndsWith(".mjs", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

}
