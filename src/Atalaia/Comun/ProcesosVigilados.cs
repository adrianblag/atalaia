using System.Buffers;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;
using ComFILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;

namespace Atalaia.Comun;

/// <summary>El proceso vivo de una sesión (o del anfitrión de una conversación), abierto mientras se vigila: su hora de inicio, su ruta y su final.</summary>
public interface IProcesoVigilado : IDisposable
{
    /// <summary>La hora de inicio en FILETIME (UTC): con el PID, identifica el proceso (como <c>procStart</c>).</summary>
    long Inicio { get; }

    /// <summary>La ruta del ejecutable; null si no se pudo leer.</summary>
    string? Ruta { get; }

    /// <summary>Avisa una vez, en un hilo del grupo, cuando el proceso termina (enseguida si ya ha terminado).</summary>
    void AlTerminar(Action aviso);
}

/// <summary>Cómo se abren los procesos que se vigilan (en las pruebas, un doble).</summary>
public interface IProcesosVigilados
{
    /// <summary>El proceso vivo con ese PID; null si no existe o ya ha terminado. No poder abrirlo no es que no esté.</summary>
    IProcesoVigilado? Abrir(int pid);
}

/// <summary>
/// Los procesos de verdad: <c>OpenProcess</c> con permisos limitados y <c>SYNCHRONIZE</c>, y una espera del grupo de
/// hilos sobre el asa. Así un registro huérfano (el proceso murió sin borrarlo) cae en cuanto el proceso termina, sin
/// sondear. Tener el asa abierta impide además que Windows dé su PID a otro proceso mientras se vigila. Uno que no se deja
/// abrir así (como administrador) se reconoce por su hora de inicio y se mira cada <see cref="Sondeo"/> si sigue.
/// </summary>
public sealed class ProcesosDeWindows : IProcesosVigilados
{
    /// <summary>Cada cuánto se mira si sigue un proceso que no deja esperar a su final.</summary>
    public static readonly TimeSpan Sondeo = TimeSpan.FromSeconds(5);

    private const int AccesoDenegado = 5;   // ERROR_ACCESS_DENIED

    public IProcesoVigilado? Abrir(int pid)
    {
        if (pid <= 0) return null;
        var asa = PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_ACCESS_RIGHTS.PROCESS_SYNCHRONIZE, false, (uint)pid);
        if (asa.IsNull) return Marshal.GetLastPInvokeError() == AccesoDenegado ? AbrirSinEspera(pid) : null;
        var espera = new EsperaDeProceso(asa);
        try
        {
            // Un proceso que ya ha terminado puede seguir abriéndose mientras alguien tenga un asa: no vale.
            if (espera.WaitOne(0)) return Soltar(espera);
            if (Inicio(asa) is not { } inicio) return Soltar(espera);
            return new ProcesoDeWindows(espera, inicio, Ruta(asa));
        }
        catch
        {
            espera.Dispose();
            throw;
        }
    }

    // Sin permiso para esperarlo: su hora de inicio sale de la lista del sistema (que las da todas) y la ruta, si se puede.
    private static ProcesoSinEspera? AbrirSinEspera(int pid)
    {
        if (ListaDeProcesos.InicioDe(pid) is not { } inicio || inicio <= 0) return null;
        string? ruta = null;
        var asa = PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (!asa.IsNull)
        {
            ruta = Ruta(asa);
            PInvoke.CloseHandle(asa);
        }
        return new ProcesoSinEspera(pid, inicio, ruta);
    }

    private static IProcesoVigilado? Soltar(EsperaDeProceso espera)
    {
        espera.Dispose();
        return null;
    }

    private static unsafe long? Inicio(HANDLE asa)
    {
        ComFILETIME creacion, salida, nucleo, usuario;
        if (!PInvoke.GetProcessTimes(asa, &creacion, &salida, &nucleo, &usuario)) return null;
        return ((long)creacion.dwHighDateTime << 32) | (uint)creacion.dwLowDateTime;
    }

    private static unsafe string? Ruta(HANDLE asa)
    {
        var bufer = ArrayPool<char>.Shared.Rent(32_768);
        try
        {
            fixed (char* p = bufer)
            {
                var largo = (uint)bufer.Length;
                return PInvoke.QueryFullProcessImageName(asa, default, p, &largo) ? new string(p, 0, (int)largo) : null;
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(bufer);
        }
    }

    // El asa del proceso como WaitHandle (se cierra con él): sirve para WaitOne y para RegisterWaitForSingleObject.
    private sealed class EsperaDeProceso : WaitHandle
    {
        public unsafe EsperaDeProceso(HANDLE asa) => SafeWaitHandle = new SafeWaitHandle((nint)asa.Value, ownsHandle: true);
    }

    private sealed class ProcesoSinEspera(int pid, long inicio, string? ruta) : IProcesoVigilado
    {
        private readonly Lock _cerrojo = new();
        private Timer? _temporizador;
        private bool _cerrado;

        public long Inicio { get; } = inicio;

        public string? Ruta { get; } = ruta;

        public void AlTerminar(Action aviso)
        {
            lock (_cerrojo)
            {
                if (_cerrado || _temporizador is not null) return;
                _temporizador = new Timer(_ => Mirar(aviso), null, Sondeo, Sondeo);
            }
        }

        private void Mirar(Action aviso)
        {
            // 0: no se ha podido saber. Se vuelve a mirar en el siguiente turno.
            if (ListaDeProcesos.InicioDe(pid) is { } ahora && (ahora == Inicio || ahora == 0)) return;
            lock (_cerrojo)
            {
                if (_cerrado) return;
                Dispose();
            }
            aviso();
        }

        public void Dispose()
        {
            lock (_cerrojo)
            {
                _cerrado = true;
                _temporizador?.Dispose();
            }
        }
    }

    private sealed class ProcesoDeWindows(EsperaDeProceso espera, long inicio, string? ruta) : IProcesoVigilado
    {
        private readonly Lock _cerrojo = new();
        private RegisteredWaitHandle? _registro;
        private bool _cerrado;

        public long Inicio { get; } = inicio;

        public string? Ruta { get; } = ruta;

        public void AlTerminar(Action aviso)
        {
            lock (_cerrojo)
            {
                if (_cerrado || _registro is not null) return;
                _registro = ThreadPool.UnsafeRegisterWaitForSingleObject(espera, static (estado, _) => ((Action)estado!)(), aviso, Timeout.Infinite, executeOnlyOnce: true);
            }
        }

        public void Dispose()
        {
            lock (_cerrojo)
            {
                if (_cerrado) return;
                _cerrado = true;
                // Primero se quita la espera y luego se cierra el asa (al revés, la espera quedaría sobre un asa cerrada).
                _registro?.Unregister(null);
                _registro = null;
                espera.Dispose();
            }
        }
    }
}
