using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Atalaia.Cuentas;

/// <summary>Una entrada de «Aplicaciones instaladas» de Windows, tal como la deja el instalador.</summary>
internal readonly record struct EntradaDeDesinstalacion(string? Nombre, string? Carpeta, string? Icono);

/// <summary>
/// Dónde se ha instalado una app según Windows (las claves <c>Uninstall</c> del usuario y del equipo): para las que no están
/// en su sitio de siempre. Los instaladores no rellenan lo mismo: el de Antigravity deja solo el icono, el de Gemini también
/// la carpeta.
/// </summary>
internal static class AppsInstaladas
{
    private const string Clave = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    /// <summary>La ruta de <paramref name="exe"/> de la app que se llama <paramref name="nombre"/> (o empieza así: «Antigravity 2.42.0»), o null.</summary>
    public static string? Buscar(string nombre, string exe) => De(Leer(), nombre, exe, File.Exists);

    internal static string? De(IEnumerable<EntradaDeDesinstalacion> entradas, string nombre, string exe, Func<string, bool> existe)
    {
        foreach (var e in entradas)
        {
            if (e.Nombre?.StartsWith(nombre, StringComparison.OrdinalIgnoreCase) != true) continue;
            var icono = SinIndice(e.Icono);
            foreach (var carpeta in new[] { e.Carpeta?.Trim().Trim('"'), icono.Length > 0 ? Path.GetDirectoryName(icono) : null })
            {
                if (string.IsNullOrWhiteSpace(carpeta) || !Path.IsPathFullyQualified(carpeta)) continue;
                var ruta = Path.Combine(carpeta, exe);
                if (existe(ruta)) return ruta;
            }
        }
        return null;
    }

    // DisplayIcon: «C:\…\App.exe,0» o «"C:\…\App.exe",0».
    private static string SinIndice(string? icono)
    {
        var t = (icono ?? "").Trim();
        if (t.StartsWith('"')) return t[1..].Split('"')[0];
        var coma = t.LastIndexOf(',');
        return coma > 0 && int.TryParse(t.AsSpan(coma + 1), out _) ? t[..coma] : t;
    }

    private static IEnumerable<EntradaDeDesinstalacion> Leer()
    {
        // Las del usuario son las mismas en 32 y en 64 bits; las del equipo, no.
        foreach (var (colmena, vista) in new[]
                 {
                     (RegistryHive.CurrentUser, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry64),
                     (RegistryHive.LocalMachine, RegistryView.Registry32),
                 })
        {
            var entradas = new List<EntradaDeDesinstalacion>();
            try
            {
                using var raiz = RegistryKey.OpenBaseKey(colmena, vista).OpenSubKey(Clave);
                foreach (var id in raiz?.GetSubKeyNames() ?? [])
                {
                    using var k = raiz!.OpenSubKey(id);
                    if (k?.GetValue("DisplayName") is string nombre)
                        entradas.Add(new EntradaDeDesinstalacion(nombre, k.GetValue("InstallLocation") as string, k.GetValue("DisplayIcon") as string));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                // Una clave que no deja leer: con las que haya dado y las de las otras.
            }
            foreach (var e in entradas) yield return e;
        }
    }
}
