using Windows.Win32.UI.Shell;

namespace Atalaia.Bandeja;

/// <summary>
/// Lo que falta a <c>NOTIFYICONDATAW</c> de CsWin32: poner el tooltip cortado a lo que cabe. Las estructuras y
/// <c>Shell_NotifyIcon</c> son las generadas para x64 (<c>CsWin32PlatformTarget</c>); una prueba fija sus tamaños.
/// </summary>
internal static class IconoNativo
{
    /// <summary><c>szTip</c> tiene 128 caracteres con el nulo final.</summary>
    public const int LargoMaximoDelTexto = 127;

    /// <summary>Copia un texto en <c>szTip</c>, cortado a lo que cabe y con el nulo final.</summary>
    public static void PonerTexto(ref NOTIFYICONDATAW datos, string texto)
    {
        var destino = datos.szTip.AsSpan();
        var largo = Math.Min(texto.Length, LargoMaximoDelTexto);
        texto.AsSpan(0, largo).CopyTo(destino);
        destino[largo..].Clear();
    }

    /// <summary>El texto puesto, hasta el primer nulo (para el diagnóstico y las pruebas).</summary>
    public static string LeerTexto(ref NOTIFYICONDATAW datos) => datos.szTip.ToString();
}
