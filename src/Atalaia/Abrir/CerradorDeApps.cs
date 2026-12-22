using System.Diagnostics;
using Atalaia.Comun;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.Abrir;

/// <summary>Cómo acaba «Cerrar del todo».</summary>
public enum FinDeCierre
{
    /// <summary>El proceso principal ha terminado.</summary>
    Cerrada,

    /// <summary>Ya no estaba (o el PID es ya de otro proceso).</summary>
    YaCerrada,

    /// <summary>No tiene la ventana que escucha el fin de sesión: no se le puede pedir.</summary>
    SinVentana,

    /// <summary>Se le ha pedido y sigue en marcha pasado el tiempo de espera. No se mata nunca.</summary>
    NoSeCierra,
}

public sealed record ResultadoDeCierre(FinDeCierre Fin, TimeSpan Tardanza);

/// <summary>
/// Cierra del todo una instancia de Claude Desktop con el mensaje con el que Windows cierra las apps al apagar o al
/// actualizar: <c>WM_QUERYENDSESSION</c> y después
/// <c>WM_ENDSESSION(TRUE, ENDSESSION_CLOSEAPP)</c> a sus ventanas <c>Chrome_WidgetWin_1</c> sin dueño, también ocultas. La
/// app sale sin preguntar (en la prueba, en 0,3-0,4 s): quien llama confirma antes si hay sesiones a medias. Nunca
/// <c>TerminateProcess</c>: si no sale, se dice. Antigravity no escucha este mensaje y no se cierra así.
/// </summary>
public sealed class CerradorDeApps(IProcesosVigilados procesos)
{
    /// <summary>Lo que se espera a que el proceso termine (la app tiene su propio vigilante de 15 s al salir).</summary>
    public static readonly TimeSpan Espera = TimeSpan.FromSeconds(20);

    private const string ClaseDeVentana = "Chrome_WidgetWin_1";
    private const uint SinRespuesta = 5000;

    /// <param name="cuenta">El id de la cuenta (para el registro).</param>
    /// <param name="pid">El proceso principal de la instancia.</param>
    /// <param name="inicio">Su hora de inicio (UTC), para no cerrar otro proceso que haya heredado el PID.</param>
    public async Task<ResultadoDeCierre> CerrarAsync(string cuenta, int pid, DateTime inicio, CancellationToken cancelar = default)
    {
        var reloj = Stopwatch.StartNew();
        using var proceso = procesos.Abrir(pid);
        if (proceso is null || proceso.Inicio != inicio.ToFileTimeUtc())
            return Apuntar(cuenta, new ResultadoDeCierre(FinDeCierre.YaCerrada, reloj.Elapsed));

        var terminado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        proceso.AlTerminar(() => terminado.TrySetResult());
        // SendMessageTimeout espera a que la app conteste: fuera del hilo de la interfaz.
        var pedidas = await Task.Run(() => Pedir(pid), cancelar).ConfigureAwait(false);
        if (pedidas == 0) return Apuntar(cuenta, new ResultadoDeCierre(FinDeCierre.SinVentana, reloj.Elapsed));

        var fin = await Task.WhenAny(terminado.Task, Task.Delay(Espera, cancelar)).ConfigureAwait(false) == terminado.Task
            ? FinDeCierre.Cerrada
            : FinDeCierre.NoSeCierra;
        return Apuntar(cuenta, new ResultadoDeCierre(fin, reloj.Elapsed));
    }

    // A cada ventana de la app: la pregunta (no la veta) y el aviso de que la sesión acaba porque se cierra la app.
    private static int Pedir(int pid)
    {
        var pedidas = 0;
        foreach (var ventana in VentanasDe(pid))
        {
            PInvoke.SendMessageTimeout(ventana, PInvoke.WM_QUERYENDSESSION, 0, (nint)PInvoke.ENDSESSION_CLOSEAPP,
                SEND_MESSAGE_TIMEOUT_FLAGS.SMTO_ABORTIFHUNG, SinRespuesta, out _);
            PInvoke.SendMessageTimeout(ventana, PInvoke.WM_ENDSESSION, 1, (nint)PInvoke.ENDSESSION_CLOSEAPP,
                SEND_MESSAGE_TIMEOUT_FLAGS.SMTO_ABORTIFHUNG, SinRespuesta, out _);
            pedidas++;
        }
        return pedidas;
    }

    // Las ventanas de primer nivel del proceso de la clase de Electron y sin dueño (la principal, oculta o no). Las
    // demás (la del icono, la de energía, las de IME) no escuchan el fin de sesión de la app.
    private static unsafe List<HWND> VentanasDe(int pid)
    {
        var ventanas = new List<HWND>();
        PInvoke.EnumWindows((ventana, _) =>
        {
            uint suyo;
            PInvoke.GetWindowThreadProcessId(ventana, &suyo);
            if (suyo == (uint)pid && PInvoke.GetWindow(ventana, GET_WINDOW_CMD.GW_OWNER).IsNull && EsDeElectron(ventana)) ventanas.Add(ventana);
            return true;
        }, 0);
        return ventanas;
    }

    private static unsafe bool EsDeElectron(HWND ventana)
    {
        Span<char> clase = stackalloc char[64];
        fixed (char* p = clase)
        {
            var largo = PInvoke.GetClassName(ventana, p, clase.Length);
            return largo > 0 && clase[..largo].SequenceEqual(ClaseDeVentana);
        }
    }

    private static ResultadoDeCierre Apuntar(string cuenta, ResultadoDeCierre r)
    {
        var texto = $"{cuenta}: cerrar del todo → {r.Fin} en {r.Tardanza.TotalMilliseconds:F0} ms";
        if (r.Fin is FinDeCierre.Cerrada or FinDeCierre.YaCerrada) Registro.Info("Abrir", texto);
        else Registro.Aviso("Abrir", texto);
        return r;
    }
}
