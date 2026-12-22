using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Atalaia.Cuota;

/// <summary>
/// El proxy fijo que Windows tiene puesto para la web (Configuración › Red e Internet › Proxy). El navegador y Claude
/// Desktop lo usan solos; Claude Code y agy, solo si se lo dice <c>HTTPS_PROXY</c>. Uno automático (un script) no se resuelve.
/// </summary>
internal static class ProxyDeWindows
{
    private const string Clave = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

    /// <summary>El de ahora (<c>http://equipo:puerto</c>), o null si no hay.</summary>
    public static string? Fijo()
    {
        try
        {
            // La empresa puede poner uno para todo el equipo; entonces el del usuario no cuenta.
            using var directiva = Registry.LocalMachine.OpenSubKey(@"Software\Policies\Microsoft\Windows\CurrentVersion\Internet Settings");
            using var k = (directiva?.GetValue("ProxySettingsPerUser") is 0 ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(Clave);
            return k?.GetValue("ProxyEnable") is int and not 0 ? ParaLaWeb(k.GetValue("ProxyServer") as string) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    /// <summary>Lo que guarda Windows: «equipo:puerto» para todo o «http=…;https=…;socks=…» por separado.</summary>
    internal static string? ParaLaWeb(string? servidor)
    {
        if (string.IsNullOrWhiteSpace(servidor)) return null;
        var partes = servidor.Split([';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var suyo = partes.FirstOrDefault(p => p.StartsWith("https=", StringComparison.OrdinalIgnoreCase))?["https=".Length..]
            ?? partes.FirstOrDefault(p => !p.Contains('='));
        if (string.IsNullOrEmpty(suyo)) return null;
        if (!suyo.Contains("://", StringComparison.Ordinal)) suyo = "http://" + suyo;
        return Uri.TryCreate(suyo, UriKind.Absolute, out var uri) && uri.Host.Length > 0 && uri.Scheme is "http" or "https" ? suyo.TrimEnd('/') : null;
    }
}
