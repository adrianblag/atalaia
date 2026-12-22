using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace Atalaia.Panel.Ventana;

/// <summary>Lo que el sistema dice de los monitores y de la barra, ya en <see cref="RectFisico"/> y <see cref="MonitorFisico"/>.</summary>
internal static class Monitores
{
    /// <summary>
    /// El monitor donde se abre el panel: el del icono o, sin su rectángulo, el de la barra principal (donde está la
    /// bandeja en Windows 11) y, si tampoco, el principal.
    /// </summary>
    public static MonitorFisico Para(RectFisico? icono)
    {
        HMONITOR monitor;
        if (icono is { } r) monitor = PInvoke.MonitorFromRect(ComoRECT(r), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        else
        {
            var barra = PInvoke.FindWindow("Shell_TrayWnd", null);
            monitor = barra.IsNull
                ? PInvoke.MonitorFromRect(new RECT(0, 0, 1, 1), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY)
                : PInvoke.MonitorFromWindow(barra, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        }
        return Leer(monitor);
    }

    /// <summary>La barra principal (<c>Shell_TrayWnd</c>): aunque se oculte sola, su rectángulo dice en qué borde está.</summary>
    public static RectFisico? Barra()
    {
        var barra = PInvoke.FindWindow("Shell_TrayWnd", null);
        return !barra.IsNull && PInvoke.GetWindowRect(barra, out var r) ? DeRECT(r) : null;
    }

    public static RectFisico? DeVentana(HWND hwnd) => PInvoke.GetWindowRect(hwnd, out var r) ? DeRECT(r) : null;

    public static MonitorFisico Leer(HMONITOR monitor)
    {
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        PInvoke.GetMonitorInfo(monitor, ref info);
        uint ppp = 96;
        // Windows 8.1 o posterior (el manifiesto pide 10); si fallara, 100 %.
        if (OperatingSystem.IsWindowsVersionAtLeast(8, 1)
            && PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var x, out _).Succeeded && x > 0) ppp = x;
        return new MonitorFisico(DeRECT(info.rcMonitor), DeRECT(info.rcWork), ppp / 96.0);
    }

    private static RectFisico DeRECT(RECT r) => new(r.left, r.top, r.right, r.bottom);

    private static RECT ComoRECT(RectFisico r) => new(r.Izquierda, r.Arriba, r.Derecha, r.Abajo);
}
