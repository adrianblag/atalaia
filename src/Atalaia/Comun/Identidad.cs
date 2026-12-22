// Este archivo lo compilan la app y Atalaia.Hook (enlazado): no puede usar nada más de la app.
using System.IO;

namespace Atalaia.Comun;

/// <summary>
/// Los nombres con los que Atalaia vive en el equipo: carpetas, tubería, instancia única, complemento de Antigravity,
/// instalación y arranque. Con <c>-p:Variante=prueba</c> cambian todos a la vez («Atalaia Prueba»): esa compilación
/// convive con la de verdad y no toca sus datos.
/// </summary>
public static class Identidad
{
#if PRUEBA
    public static readonly bool EsDePrueba = true;
    public const string Nombre = "Atalaia Prueba";
    public const string PackId = "Atalaia.Prueba";
    public const string Prefijo = "Atalaia.Prueba.";
    public const string Complemento = "atalaia-prueba";
#else
    /// <summary>La compilación de prueba (no la usa el usuario).</summary>
    public static readonly bool EsDePrueba = false;

    /// <summary>El nombre que ve el usuario, el de la carpeta de datos y el de la entrada de arranque.</summary>
    public const string Nombre = "Atalaia";

    /// <summary>
    /// El id de Velopack, que da la carpeta de instalación (<c>%LOCALAPPDATA%\Atalaia.App</c>). Nunca igual que
    /// <see cref="Nombre"/>: al desinstalar, Velopack borra esa carpeta entera, y los datos van en otra.
    /// </summary>
    public const string PackId = "Atalaia.App";

    /// <summary>El principio del nombre del mutex y de la tubería; detrás va el SID del usuario.</summary>
    public const string Prefijo = "Atalaia.";

    /// <summary>La carpeta y el nombre del complemento de Antigravity.</summary>
    public const string Complemento = "atalaia";
#endif

    private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    /// <summary>
    /// Si este proceso es la app instalada (<c>%LOCALAPPDATA%\Atalaia.App\current</c>). Solo ella escribe sin que se
    /// lo pidan: una compilación no le cambia el complemento de Antigravity.
    /// </summary>
    public static bool Instalada => MismaCarpeta(AppContext.BaseDirectory, Path.Combine(Local, PackId, "current"));

    /// <summary>
    /// Si dos rutas son la misma carpeta. <see cref="Path.GetFullPath(string)"/> alarga los nombres cortos
    /// (<c>C:\Users\ANA~1</c>), con los que puede arrancar la app según quién la abra.
    /// </summary>
    internal static bool MismaCarpeta(string una, string otra) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(una)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(otra)), StringComparison.OrdinalIgnoreCase);

    /// <summary><c>%LOCALAPPDATA%\Atalaia</c>: ajustes, registro y demás datos del usuario.</summary>
    public static string CarpetaDeDatos => Path.Combine(Local, Nombre);

    /// <summary>
    /// <c>%USERPROFILE%\.gemini\config\plugins</c>, donde Antigravity y <c>agy</c> buscan sus complementos. La compilación de
    /// prueba usa una suya dentro de sus datos: Antigravity no la lee.
    /// </summary>
    public static string CarpetaDeComplementos => EsDePrueba
        ? Path.Combine(CarpetaDeDatos, "gemini", "config", "plugins")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "config", "plugins");
}
