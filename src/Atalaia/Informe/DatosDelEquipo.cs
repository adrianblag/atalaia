using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows;
using Atalaia.Comun;
using Atalaia.Cuentas;
using Atalaia.Estado;
using Atalaia.Idioma;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.Informe;

/// <summary>De dónde sale el Claude o el Claude Code de este equipo, sin decir la carpeta.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Procedencia>))]
public enum Procedencia
{
    /// <summary>En un sitio que no se reconoce.</summary>
    Otra,

    /// <summary>Claude, del paquete MSIX (la versión actual).</summary>
    Paquete,

    /// <summary>Claude, de su instalador antiguo: Atalaia no lo admite.</summary>
    InstaladorAntiguo,

    /// <summary>Claude Code, el que descarga la app de Claude.</summary>
    AppDeClaude,

    /// <summary>Claude Code, instalado aparte (<c>~\.local\bin</c>, npm, winget o scoop).</summary>
    Aparte,
}

/// <summary>Un programa de los que usa Atalaia. Los null son «no se sabe».</summary>
public sealed record ProgramaDelEquipo(bool? Instalado, string? Version = null, Procedencia? De = null);

/// <summary>Una pantalla, en píxeles y con su escala en tanto por ciento.</summary>
public sealed record PantallaDelEquipo(int Ancho, int Alto, int Escala);

/// <summary>Cómo fue la última lectura del uso de una cuenta.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<LecturaDelUso>))]
public enum LecturaDelUso { SinLeer, Bien, Vieja, NoDisponible, SinSesion }

/// <summary>Una cuenta, sin decir cuál: su <paramref name="Numero"/> es el de su marca en el registro.</summary>
public sealed record CuentaDelInforme(int Numero, AppDeCuenta App, EstadoApp Estado, LecturaDelUso Uso, string? Causa);

/// <summary>
/// <c>equipo.json</c>: lo que hace falta saber de este equipo para entender un fallo, sin nada que diga de quién es. Cada
/// dato se lee por su cuenta y lo que falle queda en null, «no se sabe».
/// </summary>
public sealed partial record DatosDelEquipo
{
    public string? Atalaia { get; init; }

    /// <summary>La compilación de prueba («Atalaia Prueba»).</summary>
    public bool DePrueba { get; init; }

    /// <summary>La app instalada; si no, una compilación.</summary>
    public bool? Instalada { get; init; }

    public string? Net { get; init; }

    public string? IdiomaDeAtalaia { get; init; }

    public string? IdiomaDeWindows { get; init; }

    public string? FormatoRegional { get; init; }

    /// <summary>«Windows 11 25H2 (10.0.26300.7462)».</summary>
    public string? Windows { get; init; }

    public string? ArquitecturaDeWindows { get; init; }

    /// <summary>Distinta de la de Windows si va emulada.</summary>
    public string? ArquitecturaDeAtalaia { get; init; }

    public bool? EscritorioRemoto { get; init; }

    /// <summary>Atalaia va como administrador.</summary>
    public bool? ComoAdministrador { get; init; }

    /// <summary>La principal, la primera.</summary>
    public ImmutableArray<PantallaDelEquipo>? Pantallas { get; init; }

    public bool? ContrasteAlto { get; init; }

    public bool? AnimacionesDeWindows { get; init; }

    /// <summary>El «Tamaño del texto» de Accesibilidad, en tanto por ciento.</summary>
    public int? TamanoDelTexto { get; init; }

    public int? MemoriaEnMB { get; init; }

    public int? MinutosEnMarcha { get; init; }

    /// <summary>Hay un proxy puesto en Windows o en las variables de entorno.</summary>
    public bool? Proxy { get; init; }

    public ProgramaDelEquipo? Claude { get; init; }

    public ProgramaDelEquipo? ClaudeCode { get; init; }

    public ProgramaDelEquipo? Antigravity { get; init; }

    public ProgramaDelEquipo? Agy { get; init; }

    public ProgramaDelEquipo? Gemini { get; init; }

    public ImmutableArray<CuentaDelInforme> Cuentas { get; init; } = [];

    /// <summary>Lee los de este equipo. Unos milisegundos, sin red; en cualquier hilo.</summary>
    public static DatosDelEquipo Leer(FotoParaElInforme foto) => new()
    {
        Atalaia = VersionDeAtalaia,
        DePrueba = Identidad.EsDePrueba,
        Instalada = Probar(() => (bool?)Identidad.Instalada),
        Net = Environment.Version.ToString(),
        IdiomaDeAtalaia = Idiomas.Cultura.Name,
        IdiomaDeWindows = Probar(() => CultureInfo.InstalledUICulture.Name),
        FormatoRegional = Probar(() => CultureInfo.CurrentCulture.Name),
        Windows = Probar(LeerWindows),
        ArquitecturaDeWindows = RuntimeInformation.OSArchitecture.ToString(),
        ArquitecturaDeAtalaia = RuntimeInformation.ProcessArchitecture.ToString(),
        EscritorioRemoto = Probar(() => (bool?)(PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_REMOTESESSION) != 0)),
        ComoAdministrador = Probar(() => (bool?)Environment.IsPrivilegedProcess),
        Pantallas = Probar(LeerPantallas),
        ContrasteAlto = Probar(() => (bool?)SystemParameters.HighContrast),
        AnimacionesDeWindows = Probar(() => (bool?)SystemParameters.ClientAreaAnimation),
        TamanoDelTexto = Probar(() => (int?)(DelRegistro(@"Software\Microsoft\Accessibility", "TextScaleFactor") as int? ?? 100)),
        MemoriaEnMB = Probar(() => (int?)(Environment.WorkingSet / (1024 * 1024))),
        MinutosEnMarcha = Probar(() =>
        {
            using var yo = Process.GetCurrentProcess();
            return (int?)(DateTime.Now - yo.StartTime).TotalMinutes;
        }),
        Proxy = Probar(() => (bool?)HayProxy()),
        Claude = Probar(LeerClaude),
        ClaudeCode = Probar(() => Programa(foto.ClaudeCode)),
        Antigravity = Probar(() => Programa(foto.Antigravity)),
        Agy = Probar(() => Programa(foto.Agy)),
        Gemini = Probar(() => Programa(foto.Gemini)),
        Cuentas = CuentasDe(foto),
    };

    internal static string VersionDeAtalaia { get; } = typeof(DatosDelEquipo).Assembly.GetName().Version?.ToString(3) ?? "";

    /// <summary>El contenido de <c>equipo.json</c>.</summary>
    public string ComoJson() => JsonSerializer.Serialize(this, ContextoDelInforme.Legible.DatosDelEquipo);

    internal static ImmutableArray<CuentaDelInforme> CuentasDe(FotoParaElInforme foto) =>
    [
        .. foto.CuentasDelInforme.Select((c, i) => new CuentaDelInforme(i + 1, c.App, c.EstadoApp, c.Error?.Tipo switch
        {
            null => c.Uso.IsDefaultOrEmpty ? LecturaDelUso.SinLeer : LecturaDelUso.Bien,
            TipoErrorUso.Desactualizado => LecturaDelUso.Vieja,
            TipoErrorUso.SinSesion or TipoErrorUso.OtraCuenta or TipoErrorUso.Caducado => LecturaDelUso.SinSesion,
            _ => LecturaDelUso.NoDisponible,
        }, c.Error is { } e ? e.Causa ?? e.Texto : null)),
    ];

    /// <summary>Un programa por la ruta de su ejecutable: con ella se sabe la versión y de dónde salió; la ruta no se guarda.</summary>
    internal static ProgramaDelEquipo Programa(string? exe)
    {
        if (exe is null) return new ProgramaDelEquipo(false);
        // Claude Code lleva la versión en su carpeta; los demás, en el ejecutable.
        var carpeta = VersionEnLaCarpeta().Match(exe);
        var version = carpeta.Success ? carpeta.Groups[1].Value : File.Exists(exe) ? FileVersionInfo.GetVersionInfo(exe).FileVersion : null;
        if (!Path.GetFileName(exe).Equals("claude.exe", StringComparison.OrdinalIgnoreCase)) return new ProgramaDelEquipo(true, version);
        return new ProgramaDelEquipo(true, version, carpeta.Success ? Procedencia.AppDeClaude : InstaladoAparte().IsMatch(exe) ? Procedencia.Aparte : Procedencia.Otra);
    }

    /// <summary>La versión de un paquete, de su nombre completo: <c>Claude_19.1.0.0_x64__pzs8sxrjxfjjc</c>.</summary>
    internal static string? VersionDelPaquete(string nombre) => nombre.Split('_') is { Length: > 1 } partes ? partes[1] : null;

    private static unsafe ProgramaDelEquipo LeerClaude()
    {
        uint cuantos = 0, largo = 0;
        if (OperatingSystem.IsWindowsVersionAtLeast(8)) _ = PInvoke.GetPackagesByPackageFamily(RutasDeClaude.FamiliaDelPaquete, ref cuantos, default, ref largo, default);
        if (OperatingSystem.IsWindowsVersionAtLeast(8) && cuantos > 0 && largo > 0)
        {
            var nombres = new PWSTR[cuantos];
            var bufer = new char[largo];
            // Los nombres son punteros al búfer: no se puede mover mientras se leen.
            fixed (char* _ = bufer)
            {
                return PInvoke.GetPackagesByPackageFamily(RutasDeClaude.FamiliaDelPaquete, ref cuantos, nombres, ref largo, bufer) == WIN32_ERROR.ERROR_SUCCESS && cuantos > 0
                    ? new ProgramaDelEquipo(true, VersionDelPaquete(nombres[0].ToString()), Procedencia.Paquete)
                    : new ProgramaDelEquipo(true, null, Procedencia.Paquete);
            }
        }
        var antiguo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AnthropicClaude", "claude.exe");
        return File.Exists(antiguo)
            ? new ProgramaDelEquipo(true, FileVersionInfo.GetVersionInfo(antiguo).FileVersion, Procedencia.InstaladorAntiguo)
            : new ProgramaDelEquipo(false);
    }

    private static string LeerWindows()
    {
        var v = Environment.OSVersion.Version;
        using var clave = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        // Windows 11 sigue diciendo que es la 10: lo distingue la compilación.
        return $"Windows {(v.Build >= 22000 ? "11" : v.Major.ToString(CultureInfo.InvariantCulture))} {clave?.GetValue("DisplayVersion")} ({v.Major}.{v.Minor}.{v.Build}.{clave?.GetValue("UBR") ?? 0})"
            .Replace("  ", " ", StringComparison.Ordinal);
    }

    private static unsafe ImmutableArray<PantallaDelEquipo>? LeerPantallas()
    {
        const uint EsLaPrincipal = 1; // MONITORINFOF_PRIMARY, que los metadatos de Win32 no traen
        var pantallas = new List<(bool Principal, PantallaDelEquipo Datos)>();
        PInvoke.EnumDisplayMonitors(default, null, (monitor, _, _, _) =>
        {
            var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
            if (!PInvoke.GetMonitorInfo(monitor, ref info)) return true;
            var ppp = OperatingSystem.IsWindowsVersionAtLeast(8, 1) && PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var x, out _).Succeeded ? x : 96;
            var r = info.rcMonitor;
            pantallas.Add(((info.dwFlags & EsLaPrincipal) != 0, new PantallaDelEquipo(r.right - r.left, r.bottom - r.top, (int)(ppp * 100 / 96))));
            return true;
        }, default);
        return pantallas.Count == 0 ? null : [.. pantallas.OrderByDescending(p => p.Principal).Select(p => p.Datos)];
    }

    private static bool HayProxy()
    {
        const string Internet = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        return DelRegistro(Internet, "ProxyEnable") is int and not 0
            || DelRegistro(Internet, "AutoConfigURL") is string { Length: > 0 }
            || new[] { "HTTPS_PROXY", "HTTP_PROXY", "ALL_PROXY" }.Any(v => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(v)));
    }

    private static object? DelRegistro(string clave, string valor)
    {
        using var k = Registry.CurrentUser.OpenSubKey(clave);
        return k?.GetValue(valor);
    }

    private static T? Probar<T>(Func<T?> leer)
    {
        try
        {
            return leer();
        }
        catch (Exception ex)
        {
            Registro.Aviso("Informe", "Falta un dato del equipo: " + ex.GetType().Name);
            return default;
        }
    }

    [GeneratedRegex(@"\\claude-code\\(\d+(?:\.\d+)+)\\", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VersionEnLaCarpeta();

    [GeneratedRegex(@"\\\.local\\bin\\|\\npm\\|\\WinGet\\|\\scoop\\", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InstaladoAparte();
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(DatosDelEquipo))]
internal sealed partial class ContextoDelInforme : JsonSerializerContext
{
    /// <summary>Con las tildes y las marcas (<c>&lt;ruta 1&gt;</c>) a la vista: es un archivo para leer, no para una página web.</summary>
    public static ContextoDelInforme Legible => new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
