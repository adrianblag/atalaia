using System.Windows.Interop;
using Atalaia.Comun;
using Atalaia.Diorama;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.Apariencia;

/// <summary>Lee la apariencia del sistema. Se cambia en las pruebas para simular un cambio de tema sin tocar Windows.</summary>
public interface ILectorDeApariencia
{
    EstadoDeApariencia Leer();
}

/// <summary>
/// Los ajustes de Windows en caliente: la única ventana de la app que los oye. Escucha
/// <c>WM_SETTINGCHANGE</c> (barra clara u oscura con «ImmersiveColorSet», contraste alto, animaciones, tamaño del texto),
/// <c>WM_SYSCOLORCHANGE</c>, <c>WM_THEMECHANGED</c> y <c>WM_TIMECHANGE</c> (hora o zona, para el cielo del motor) en una
/// ventana oculta propia: los mensajes de difusión llegan a las ventanas de nivel superior, también a las ocultas, pero
/// no a las de solo mensajes. Ante los de apariencia relee todo, que es barato, y avisa si algo ha cambiado.
/// Se crea en el hilo de la interfaz y avisa en él.
/// </summary>
public sealed class DetectorDeApariencia : IFuenteDeApariencia, IDisposable
{
    private readonly ILectorDeApariencia _lector;
    private readonly HwndSource _ventana;

    public DetectorDeApariencia(ILectorDeApariencia? lector = null)
    {
        _lector = lector ?? new LectorDeWindows();
        Actual = _lector.Leer();
        // Oculta (sin WS_VISIBLE) y de nivel superior; WS_EX_TOOLWINDOW la deja fuera de Alt+Tab por si alguien la enseñara.
        _ventana = new HwndSource(new HwndSourceParameters("Atalaia · ajustes de Windows")
        {
            WindowStyle = 0,
            ExtendedWindowStyle = (int)WINDOW_EX_STYLE.WS_EX_TOOLWINDOW,
            Width = 0,
            Height = 0,
        });
        _ventana.AddHook(Gancho);
        Registro.Info("Apariencia", $"Barra {Actual.Barra.ComoJson()}, contraste alto {(Actual.ContrasteAlto ? "sí" : "no")}, animaciones de Windows {(Actual.AnimacionesDeWindows ? "sí" : "no")}");
    }

    public EstadoDeApariencia Actual { get; private set; }

    public event EventHandler<CambioDeApariencia>? Cambio;

    public event EventHandler? HoraCambiada;

    /// <summary>La ventana oculta que recibe los avisos del sistema (para las pruebas, que le mandan los mensajes).</summary>
    internal IntPtr Hwnd => _ventana.Handle;

    /// <summary>Vuelve a leer el sistema y avisa si algo ha cambiado.</summary>
    public void Releer()
    {
        EstadoDeApariencia nuevo;
        try
        {
            nuevo = _lector.Leer();
        }
        catch (Exception ex)
        {
            // Una lectura fallida no puede tumbar la interfaz: se queda el último estado bueno.
            Registro.Error("Apariencia", "No se pudo leer la apariencia del sistema", ex);
            return;
        }
        if (nuevo == Actual) return;
        var anterior = Actual;
        Actual = nuevo;
        Registro.Info("Apariencia", $"Cambio: barra {nuevo.Barra.ComoJson()}, contraste alto {(nuevo.ContrasteAlto ? "sí" : "no")}, animaciones de Windows {(nuevo.AnimacionesDeWindows ? "sí" : "no")}, texto al {nuevo.EscalaDeTexto:P0}");
        Cambio?.Invoke(this, new CambioDeApariencia(anterior, nuevo));
    }

    public void Dispose()
    {
        _ventana.RemoveHook(Gancho);
        _ventana.Dispose();
    }

    private IntPtr Gancho(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if ((uint)msg is PInvoke.WM_SETTINGCHANGE or PInvoke.WM_SYSCOLORCHANGE or PInvoke.WM_THEMECHANGED) Releer();
        else if ((uint)msg == PInvoke.WM_TIMECHANGE) HoraCambiada?.Invoke(this, EventArgs.Empty);
        return IntPtr.Zero;
    }
}

/// <summary>Lo lee de Windows: el registro (solo lectura) para la barra y <c>SystemParametersInfo</c> y <c>GetSysColor</c> para lo demás.</summary>
internal sealed class LectorDeWindows : ILectorDeApariencia
{
    private const string ClavePersonalizar = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string ClaveAccesibilidad = @"Software\Microsoft\Accessibility";

    public EstadoDeApariencia Leer()
    {
        var contrasteAlto = LeerContrasteAlto();
        return new EstadoDeApariencia(LeerBarra(), contrasteAlto, LeerAnimaciones(), contrasteAlto ? LeerColores() : null, LeerTexto());
    }

    /// <summary>De 100 a 225; sin el valor (nadie lo ha tocado), el tamaño normal.</summary>
    private static double LeerTexto()
    {
        using var clave = Registry.CurrentUser.OpenSubKey(ClaveAccesibilidad);
        return clave?.GetValue("TextScaleFactor") is int valor ? Math.Clamp(valor, 100, 225) / 100.0 : 1;
    }

    /// <summary>Sin el valor (Windows antiguo), la barra es oscura: la única que había.</summary>
    private static Barra LeerBarra()
    {
        using var clave = Registry.CurrentUser.OpenSubKey(ClavePersonalizar);
        return clave?.GetValue("SystemUsesLightTheme") is int valor && valor != 0 ? Barra.Claro : Barra.Oscuro;
    }

    private static unsafe bool LeerContrasteAlto()
    {
        var hc = new HIGHCONTRASTW { cbSize = (uint)sizeof(HIGHCONTRASTW) };
        return PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETHIGHCONTRAST, hc.cbSize, &hc, 0)
            && (hc.dwFlags & HIGHCONTRASTW_FLAGS.HCF_HIGHCONTRASTON) != 0;
    }

    /// <summary>Si no se puede leer, como Windows por defecto: con animaciones.</summary>
    private static unsafe bool LeerAnimaciones()
    {
        BOOL activas = true;
        return !PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETCLIENTAREAANIMATION, 0, &activas, 0) || activas;
    }

    private static ColoresDelSistema LeerColores() => new(
        Color(SYS_COLOR_INDEX.COLOR_WINDOW),
        Color(SYS_COLOR_INDEX.COLOR_WINDOWTEXT),
        Color(SYS_COLOR_INDEX.COLOR_HIGHLIGHT),
        Color(SYS_COLOR_INDEX.COLOR_HIGHLIGHTTEXT),
        Color(SYS_COLOR_INDEX.COLOR_GRAYTEXT));

    // COLORREF es 0x00BBGGRR.
    private static Rgb Color(SYS_COLOR_INDEX indice)
    {
        var c = PInvoke.GetSysColor(indice);
        return new Rgb((byte)c, (byte)(c >> 8), (byte)(c >> 16));
    }
}
