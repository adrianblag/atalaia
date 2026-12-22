using System.Reflection;
using System.Runtime.InteropServices;
using Atalaia.Comun;

namespace Atalaia.Cuota;

/// <summary>Si Windows cree que hay conexión a internet (lo que dice el icono de red de la barra).</summary>
public static class Conexion
{
    private static readonly Guid GestorDeRedes = new("DCB00C01-570F-4A9B-8D69-199FDBA5723B");

    /// <summary>
    /// True si la hay o si no se puede saber. Solo sirve para explicar un fallo que ya ha pasado: detrás de algunos proxies
    /// Windows dice que no la hay aunque las apps lleguen.
    /// </summary>
    public static bool HayInternet()
    {
        try
        {
            // INetworkListManager: a diferencia de NetworkInterface, no se fía de las tarjetas de red virtuales.
            if (Type.GetTypeFromCLSID(GestorDeRedes) is not { } tipo || Activator.CreateInstance(tipo) is not { } gestor) return true;
            try
            {
                return tipo.InvokeMember("IsConnectedToInternet", BindingFlags.GetProperty, null, gestor, null) is not false;
            }
            finally
            {
                Marshal.FinalReleaseComObject(gestor);
            }
        }
        catch (Exception ex) when (ex is COMException or TargetInvocationException or UnauthorizedAccessException or InvalidCastException or MissingMethodException)
        {
            Registro.Aviso("Uso", "No se ha podido saber si hay conexión: " + ex.Message);
            return true;
        }
    }
}
