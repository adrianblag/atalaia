using System.IO;
using System.Security.Cryptography;
using System.Text;
using Windows.Win32;

namespace Atalaia.Bandeja;

/// <summary>
/// El GUID del icono (<c>NIF_GUID</c>). Windows ata el GUID a la ruta del exe y lo rechaza desde otra
/// ruta, así que sale de la ruta: un UUID v5 (RFC 9562) con un espacio de nombres propio del proyecto y
/// la ruta larga del exe en minúsculas. La app instalada (Velopack no cambia la ruta entre versiones) siempre tiene el
/// mismo, y una compilación de desarrollo tiene otro y convive con ella.
/// </summary>
public static class GuidDelIcono
{
    /// <summary>
    /// Espacio de nombres de Atalaia para los UUID v5. No se cambia nunca: con otro, el icono instalado perdería
    /// su entrada en la configuración de la bandeja (si estaba siempre visible, volvería al desbordamiento).
    /// </summary>
    public static readonly Guid EspacioDeNombres = new("6b7f3a1e-0c52-4d8e-9a4b-2f1d7c9e5a30");

    /// <summary>El GUID del icono para la ruta de un exe (se normaliza: absoluta, larga y en minúsculas).</summary>
    public static Guid DeLaRuta(string rutaDelExe) => UuidV5(EspacioDeNombres, Normalizar(rutaDelExe));

    /// <summary>El de este proceso.</summary>
    public static Guid DeEsteExe() =>
        DeLaRuta(Environment.ProcessPath ?? throw new InvalidOperationException("No se conoce la ruta del exe"));

    /// <summary>
    /// La forma única de una ruta: absoluta, con los nombres largos (una ruta 8.3 como <c>C:\Users\ABC~1\...</c> da la
    /// misma) y en minúsculas, porque en Windows las rutas no distinguen mayúsculas.
    /// </summary>
    public static string Normalizar(string ruta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruta);
        var completa = Path.GetFullPath(ruta);
        return (RutaLarga(completa) ?? completa).ToLowerInvariant();
    }

    private static string? RutaLarga(string ruta)
    {
        // Solo resuelve rutas que existen; si no, se queda la que hay (las pruebas usan rutas inventadas).
        // Si el búfer no basta, devuelve lo que necesita contando el nulo; si basta, el largo sin él.
        Span<char> bufer = stackalloc char[512];
        var largo = PInvoke.GetLongPathName(ruta, bufer);
        if (largo == 0) return null;
        if (largo < bufer.Length) return bufer[..(int)largo].ToString();
        var grande = new char[largo];
        largo = PInvoke.GetLongPathName(ruta, grande);
        return largo > 0 && largo < grande.Length ? grande.AsSpan(0, (int)largo).ToString() : null;
    }

    /// <summary>UUID v5: SHA-1 del espacio de nombres (en orden de red) y del nombre en UTF-8, con versión y variante.</summary>
    public static Guid UuidV5(Guid espacio, string nombre)
    {
        var bytesNombre = Encoding.UTF8.GetBytes(nombre);
        var entrada = new byte[16 + bytesNombre.Length];
        espacio.TryWriteBytes(entrada, bigEndian: true, out _);
        bytesNombre.CopyTo(entrada, 16);
        Span<byte> hash = stackalloc byte[20];
        SHA1.HashData(entrada, hash);
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash[..16], bigEndian: true);
    }
}
