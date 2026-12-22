using Windows.Win32;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.Bandeja;

/// <summary>
/// Lo que mide el icono de la bandeja (ESQUEMA §11): el HICON mide
/// <c>SM_CXSMICON</c> a los ppp del monitor de la barra. Qué dibujo va dentro y con qué margen lo decide quien da los
/// fotogramas (<see cref="IFuenteDeFotogramas"/>).
/// </summary>
public static class TamanoDelIcono
{
    /// <summary>Los ppp de referencia de Windows (100 %).</summary>
    public const uint PppBase = 96;

    /// <summary>
    /// El lado del HICON a unos ppp: <c>SM_CXSMICON</c> para esos ppp. 16, 20, 24, 28 y 32 a 100, 125, 150, 175 y
    /// 200 %; con escalas personalizadas, tamaños intermedios (17 a 110 %, 21 a 130 %, 25 a 160 % y 30 a 190 %).
    /// </summary>
    public static int Lado(uint ppp)
    {
        if (ppp == 0) ppp = PppBase;
        // GetSystemMetricsForDpi es de Windows 10 1607; la app pide Windows 11, y la cuenta de respaldo solo calla al analizador.
        return OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393)
            ? PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXSMICON, ppp)
            : (int)Math.Round(16.0 * ppp / PppBase);
    }

    /// <summary>
    /// Los ppp del monitor de la barra de tareas principal, que es la que lleva la bandeja. No los del proceso: la
    /// bandeja pinta el icono a la escala de su monitor. Si no se pueden leer, 96.
    /// </summary>
    public static uint PppDeLaBarra()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393)) return PppBase; // ver Lado
        var barra = PInvoke.FindWindow("Shell_TrayWnd", null);
        var monitor = PInvoke.MonitorFromWindow(barra, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        return PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var x, out _).Succeeded && x > 0 ? x : PppBase;
    }
}
