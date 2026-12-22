using System.IO;
using System.Runtime.InteropServices;
using Atalaia.Comun;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;
using ClaseDeInformacion = Windows.Wdk.System.Threading.PROCESSINFOCLASS;
using ComFILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;

namespace Atalaia.Abrir;

/// <summary>
/// Trae al frente la ventana desde la que corre un Claude Code de terminal: la del primer antepasado del proceso que
/// tenga una ventana a la vista. Vale para la terminal de Windows (su ventana es de <c>WindowsTerminal.exe</c>, padre
/// del intérprete), la consola clásica (su ventana se atribuye al proceso de consola) y las terminales de un editor (la del
/// editor). No sabe qué pestaña: trae la ventana.
/// </summary>
public static class VentanaDeTerminal
{
    private const int Generaciones = 8;

    /// <summary>Lo que se sabe de un proceso para seguir su linaje.</summary>
    internal readonly record struct Antepasado(int Padre, long Inicio, string? Nombre);

    // PROCESS_BASIC_INFORMATION (winternl.h la publica con el padre como «Reserved3»): en x64, seis campos de 8 bytes.
    [StructLayout(LayoutKind.Sequential)]
    private struct InformacionBasica
    {
        public nint Salida;
        public nint Peb;
        public nint Afinidad;
        public nint Prioridad;
        public nint Pid;
        public nint Padre;
    }

    /// <summary>Trae la ventana de la terminal de <paramref name="pid"/>. False si no hay ninguna a la vista.</summary>
    public static bool Traer(int pid)
    {
        var linaje = Linaje(pid, Leer);
        if (linaje.Count == 0) return false;
        var ventana = VentanaDe(linaje);
        if (ventana.IsNull)
        {
            Registro.Aviso("Abrir", $"Sin ventana de terminal para el proceso {pid} ({linaje.Count} antepasados mirados)");
            return false;
        }
        if (PInvoke.IsIconic(ventana)) PInvoke.ShowWindow(ventana, SHOW_WINDOW_CMD.SW_RESTORE);
        // El panel está en primer plano porque el usuario acaba de pulsarlo: puede dárselo a otra ventana.
        var hecho = PInvoke.SetForegroundWindow(ventana);
        Registro.Info("Abrir", $"Terminal del proceso {pid}: {(hecho ? "traída al frente" : "Windows no la ha traído")}");
        return hecho;
    }

    // El proceso y sus antepasados, del más cercano al más lejano. Un padre cuenta solo si nació antes que el hijo: si
    // no, su PID es de otro proceso que lo heredó al morir el de verdad. En el Explorador se acaba: es quien lanza la terminal
    // (Inicio, la barra de tareas), y sus ventanas son carpetas abiertas.
    internal static List<int> Linaje(int pid, Func<int, Antepasado?> leer)
    {
        var linaje = new List<int>(Generaciones);
        var actual = pid;
        long inicioHijo = long.MaxValue;
        for (var i = 0; i < Generaciones && actual > 4; i++)
        {
            if (leer(actual) is not { } info || info.Inicio > inicioHijo) break;
            if (string.Equals(info.Nombre, "explorer.exe", StringComparison.OrdinalIgnoreCase)) break;
            linaje.Add(actual);
            inicioHijo = info.Inicio;
            actual = info.Padre;
        }
        return linaje;
    }

    private static unsafe Antepasado? Leer(int pid)
    {
        var asa = PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (asa.IsNull) return null;
        try
        {
            ComFILETIME creacion, salida, nucleo, usuario;
            if (!PInvoke.GetProcessTimes(asa, &creacion, &salida, &nucleo, &usuario)) return null;
            InformacionBasica info;
            uint largo = 0;
            var estado = Windows.Wdk.PInvoke.NtQueryInformationProcess(asa, ClaseDeInformacion.ProcessBasicInformation, &info, (uint)sizeof(InformacionBasica), &largo);
            if (estado.Value < 0) return null;
            const int Corta = 1024;
            var ruta = stackalloc char[Corta];
            var cuanto = (uint)Corta;
            var nombre = PInvoke.QueryFullProcessImageName(asa, default, ruta, &cuanto) ? Path.GetFileName(new string(ruta, 0, (int)cuanto)) : null;
            return new Antepasado((int)info.Padre, ((long)creacion.dwHighDateTime << 32) | (uint)creacion.dwLowDateTime, nombre);
        }
        finally
        {
            PInvoke.CloseHandle(asa);
        }
    }

    // La ventana de primer nivel a la vista (visible, sin dueño, con tamaño y sin ocultar por DWM) del antepasado más
    // cercano que tenga una.
    private static HWND VentanaDe(List<int> linaje)
    {
        var mejor = HWND.Null;
        var mejorPuesto = int.MaxValue;
        PInvoke.EnumWindows((ventana, _) =>
        {
            PInvoke.GetWindowThreadProcessId(ventana, out var pid);
            var puesto = linaje.IndexOf((int)pid);
            if (puesto < 0 || puesto >= mejorPuesto || !AlaVista(ventana)) return true;
            mejor = ventana;
            mejorPuesto = puesto;
            return puesto > 0;
        }, default);
        return mejor;
    }

    private static unsafe bool AlaVista(HWND ventana)
    {
        if (!PInvoke.IsWindowVisible(ventana) || !PInvoke.GetWindow(ventana, GET_WINDOW_CMD.GW_OWNER).IsNull) return false;
        if (!PInvoke.GetWindowRect(ventana, out var r) || r.right <= r.left || r.bottom <= r.top) return false;
        uint oculta = 0;
        return !(PInvoke.DwmGetWindowAttribute(ventana, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &oculta, sizeof(uint)).Succeeded && (oculta & 0x1) != 0);   // DWM_CLOAKED_APP (la de otro escritorio virtual sí vale)
    }
}
