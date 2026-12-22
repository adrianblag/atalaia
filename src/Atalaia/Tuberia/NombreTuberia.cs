using System.Diagnostics;
using System.Security.Principal;
using Atalaia.Comun;

namespace Atalaia.Tuberia;

internal static class NombreTuberia
{
    public const string Prefijo = Identidad.Prefijo;

    /// <summary>
    /// <c>Atalaia.&lt;SID&gt;.&lt;sesión de Windows&gt;</c>. La tubería es de todo el equipo; el SID evita choques y
    /// PipeOptions.CurrentUserOnly, que otro usuario entre. La sesión, porque el mismo usuario puede tener dos (la de la
    /// pantalla y otra remota), cada una con su Atalaia y su mutex.
    /// </summary>
    public static string DelUsuarioActual()
    {
        using var este = Process.GetCurrentProcess();
        return De(SidDelUsuarioActual(), este.SessionId);
    }

    public static string De(string sid, int sesion) => $"{Prefijo}{sid}.{sesion}";

    public static string SidDelUsuarioActual()
    {
        using var identidad = WindowsIdentity.GetCurrent();
        return identidad.User?.Value ?? throw new InvalidOperationException("No se puede leer el SID del usuario actual");
    }
}
