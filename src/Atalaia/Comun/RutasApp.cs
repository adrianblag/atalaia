using System.IO;

namespace Atalaia.Comun;

internal static class RutasApp
{
    /// <summary>
    /// <c>%LOCALAPPDATA%\Atalaia\</c>: ajustes, registro y demás datos del usuario. Fuera de la carpeta de la app,
    /// porque Velopack la sustituye entera al actualizar.
    /// </summary>
    public static string CarpetaDatos { get; } = Identidad.CarpetaDeDatos;

    public static string ArchivoRegistro => Path.Combine(CarpetaDatos, "registro.log");
}
