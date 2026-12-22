using System.Runtime.InteropServices;
using Atalaia.Conversaciones;

namespace Atalaia.Hook;

/// <summary>
/// El proceso que tiene viva la conversación: el padre del <c>cmd</c> que lanza el hook (el language server de la app o
/// el <c>agy</c>). Se sube por los padres saltando los <c>cmd.exe</c>, y cada padre tiene que
/// haber arrancado antes que su hijo: si no, su PID es de otro proceso y no se sabe.
/// </summary>
internal static partial class ProcesoAnfitrion
{
    private const uint ConsultaLimitada = 0x1000; // PROCESS_QUERY_LIMITED_INFORMATION

    public static unsafe Anfitrion? Buscar()
    {
        var hijo = (nint)(-1); // GetCurrentProcess()
        if (!Inicio(hijo, out var inicioHijo) || Padre(hijo) is not int pid) return null;
        for (var nivel = 0; nivel < 4 && pid > 0; nivel++)
        {
            var asa = OpenProcess(ConsultaLimitada, 0, (uint)pid);
            if (asa == 0) return null;
            try
            {
                if (!Inicio(asa, out var inicio) || inicio > inicioHijo) return null;
                var ruta = Ruta(asa);
                var nombre = ruta is null ? null : Path.GetFileName(ruta);
                if (!string.Equals(nombre, "cmd.exe", StringComparison.OrdinalIgnoreCase)) return new Anfitrion(pid, inicio, nombre);
                if (Padre(asa) is not int abuelo) return null;
                (pid, inicioHijo) = (abuelo, inicio);
            }
            finally
            {
                CloseHandle(asa);
            }
        }
        return null;
    }

    private static unsafe int? Padre(nint asa)
    {
        Basica info;
        return NtQueryInformationProcess(asa, 0, &info, (uint)sizeof(Basica), null) == 0 ? (int)info.Padre : null;
    }

    private static unsafe bool Inicio(nint asa, out long inicio)
    {
        long creacion, salida, nucleo, usuario;
        var bien = GetProcessTimes(asa, &creacion, &salida, &nucleo, &usuario) != 0;
        inicio = creacion;
        return bien;
    }

    private static unsafe string? Ruta(nint asa)
    {
        var bufer = stackalloc char[1024];
        var largo = 1024u;
        return QueryFullProcessImageNameW(asa, 0, bufer, &largo) != 0 ? new string(bufer, 0, (int)largo) : null;
    }

    // PROCESS_BASIC_INFORMATION: ExitStatus, PebBaseAddress, AffinityMask, BasePriority, UniqueProcessId, InheritedFromUniqueProcessId.
    [StructLayout(LayoutKind.Sequential)]
    private struct Basica
    {
        public nint Salida, Peb, Afinidad, Prioridad, Pid, Padre;
    }

    [LibraryImport("ntdll.dll")]
    private static unsafe partial int NtQueryInformationProcess(nint asa, int clase, void* info, uint largo, uint* devuelto);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(uint acceso, int heredar, uint pid);

    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(nint asa);

    [LibraryImport("kernel32.dll")]
    private static unsafe partial int GetProcessTimes(nint asa, long* creacion, long* salida, long* nucleo, long* usuario);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial int QueryFullProcessImageNameW(nint asa, uint marcas, char* nombre, uint* largo);
}
