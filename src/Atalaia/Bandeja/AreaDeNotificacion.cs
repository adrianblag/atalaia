using System.Runtime.CompilerServices;
using System.Windows;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;
using static Atalaia.Bandeja.IconoNativo;
using static Windows.Win32.UI.Shell.NOTIFY_ICON_DATA_FLAGS;
using static Windows.Win32.UI.Shell.NOTIFY_ICON_MESSAGE;

namespace Atalaia.Bandeja;

/// <summary>
/// Las llamadas al área de notificación para el icono de la app. Es una interfaz para que las pruebas no pongan
/// iconos de verdad: cada ruta de exe deja su propia entrada en la configuración de la bandeja de Windows.
/// </summary>
internal interface IAreaDeNotificacion
{
    /// <summary><c>NIM_ADD</c> y <c>NIM_SETVERSION</c> (versión 4). False si el Explorador no lo acepta.</summary>
    bool Anadir(nint hicon, string texto);

    /// <summary><c>NIM_MODIFY</c> del icono, del texto o de los dos (null: no cambia).</summary>
    bool Modificar(nint? hicon, string? texto);

    /// <summary><c>NIM_DELETE</c>.</summary>
    bool Quitar();

    /// <summary>El rectángulo del icono en píxeles físicos de pantalla (<c>Shell_NotifyIconGetRect</c>), o null.</summary>
    Int32Rect? Rectangulo();
}

/// <summary>
/// El área de notificación de Windows: <c>Shell_NotifyIcon</c> con <c>NIF_GUID</c> en todas las llamadas (si falta en
/// alguna, Windows no reconoce el icono: es el fallo más común, según la documentación de <c>NOTIFYICONDATA</c>).
/// </summary>
internal sealed class AreaDeNotificacion(HWND ventana, Guid guid, uint mensaje) : IAreaDeNotificacion
{
    // Con NIF_GUID manda el GUID; el id va igual en HIWORD(lParam) de los avisos.
    private const uint Id = 1;

    public Guid Guid { get; } = guid;

    public bool Anadir(nint hicon, string texto)
    {
        var datos = Datos(NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP);
        datos.uCallbackMessage = mensaje;
        datos.hIcon = (HICON)hicon;
        PonerTexto(ref datos, texto);
        if (!PInvoke.Shell_NotifyIcon(NIM_ADD, in datos)) return false;
        // Versión 4: NIN_SELECT y NIN_KEYSELECT, el punto de anclaje en wParam y el tooltip propio con NIF_SHOWTIP.
        var version = Datos(0);
        version.uVersion = PInvoke.NOTIFYICON_VERSION_4;
        return PInvoke.Shell_NotifyIcon(NIM_SETVERSION, in version);
    }

    public bool Modificar(nint? hicon, string? texto)
    {
        if (hicon is null && texto is null) return true;
        // NIF_SHOWTIP va siempre: con la versión 4, una llamada sin él deja el tooltip apagado.
        var datos = Datos(NIF_SHOWTIP | (hicon is null ? 0 : NIF_ICON) | (texto is null ? 0 : NIF_TIP));
        if (hicon is { } h) datos.hIcon = (HICON)h;
        if (texto is not null) PonerTexto(ref datos, texto);
        return PInvoke.Shell_NotifyIcon(NIM_MODIFY, in datos);
    }

    public bool Quitar()
    {
        var datos = Datos(0);
        return PInvoke.Shell_NotifyIcon(NIM_DELETE, in datos);
    }

    public Int32Rect? Rectangulo()
    {
        var id = new NOTIFYICONIDENTIFIER { cbSize = (uint)Unsafe.SizeOf<NOTIFYICONIDENTIFIER>(), hWnd = ventana, uID = Id, guidItem = Guid };
        if (PInvoke.Shell_NotifyIconGetRect(in id, out var r).Failed || r.right <= r.left || r.bottom <= r.top) return null;
        return new Int32Rect(r.left, r.top, r.right - r.left, r.bottom - r.top);
    }

    private NOTIFYICONDATAW Datos(NOTIFY_ICON_DATA_FLAGS banderas) => new()
    {
        cbSize = (uint)Unsafe.SizeOf<NOTIFYICONDATAW>(),
        hWnd = ventana,
        uID = Id,
        uFlags = banderas | NIF_GUID,
        guidItem = Guid,
    };
}
