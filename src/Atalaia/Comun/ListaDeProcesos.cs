using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ClaseDeSistema = Windows.Wdk.System.SystemInformation.SYSTEM_INFORMATION_CLASS;

namespace Atalaia.Comun;

/// <summary>La lista de procesos del sistema (<c>NtQuerySystemInformation</c>): está todo, también lo que no se deja abrir.</summary>
internal static class ListaDeProcesos
{
    private const uint DesajusteDeTamano = 0xC0000004;   // STATUS_INFO_LENGTH_MISMATCH

    /// <summary>La hora de inicio (FILETIME, UTC) del proceso con ese PID; null si no está, 0 si no se ha podido saber.</summary>
    public static unsafe long? InicioDe(int pid)
    {
        for (var tamano = 512 * 1024; tamano <= 64 * 1024 * 1024; tamano *= 2)
        {
            var bufer = ArrayPool<byte>.Shared.Rent(tamano);
            try
            {
                fixed (byte* p = bufer)
                {
                    uint necesario = 0;
                    var estado = Windows.Wdk.PInvoke.NtQuerySystemInformation(ClaseDeSistema.SystemProcessInformation, p, (uint)bufer.Length, ref necesario);
                    if ((uint)estado.Value == DesajusteDeTamano) continue;
                    if (estado.Value < 0) return 0;
                    var lista = new RecorridoDeProcesos(bufer.AsSpan(0, (int)Math.Min(necesario, (uint)bufer.Length)), (nint)p);
                    while (lista.Siguiente())
                        if (lista.Pid == pid) return lista.Inicio;
                    return null;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(bufer);
            }
        }
        return 0;
    }
}

/// <summary>
/// La cabecera de cada proceso en la lista de <c>SystemProcessInformation</c> (<c>SYSTEM_PROCESS_INFORMATION</c> de
/// ntexapi.h, igual desde Windows Vista; winternl.h la publica con estos campos como «reservados»). Detrás van sus hilos.
/// Con los tipos de C, la distribución secuencial da los mismos desplazamientos en 32 y en 64 bits.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CabeceraDeProceso
{
    public uint SiguienteEntrada;       // NextEntryOffset: desde esta entrada; 0 en la última
    public uint Hilos;                  // NumberOfThreads
    public long PrivadoDelConjunto;     // WorkingSetPrivateSize
    public uint FallosDuros;            // HardFaultCount
    public uint MaximoDeHilos;          // NumberOfThreadsHighWatermark
    public ulong Ciclos;                // CycleTime
    public long Inicio;                 // CreateTime (FILETIME, UTC)
    public long TiempoDeUsuario;        // UserTime
    public long TiempoDeNucleo;         // KernelTime
    public ushort NombreLargo;          // ImageName.Length, en bytes
    public ushort NombreMaximo;         // ImageName.MaximumLength
    public nint NombreBufer;            // ImageName.Buffer: apunta dentro del mismo búfer
    public int Prioridad;               // BasePriority
    public nint Pid;                    // UniqueProcessId
    public nint Padre;                  // InheritedFromUniqueProcessId
    public uint Asas;                   // HandleCount
    public uint Sesion;                 // SessionId
}

/// <summary>
/// Recorre la lista de <c>SystemProcessInformation</c> sin crear nada: cada entrada, con su nombre como un trozo del
/// propio búfer. Comprueba los límites: una entrada o un nombre fuera del búfer acaba el recorrido o se queda sin nombre.
/// </summary>
/// <param name="lista">Los bytes que escribió el sistema.</param>
/// <param name="direccion">Dónde está <paramref name="lista"/> en memoria (fija): los nombres son punteros.</param>
internal ref struct RecorridoDeProcesos(ReadOnlySpan<byte> lista, nint direccion)
{
    private readonly ReadOnlySpan<byte> _lista = lista;
    private int _siguiente;
    private bool _fin = lista.IsEmpty;

    public int Pid { get; private set; }

    public int Padre { get; private set; }

    public uint Sesion { get; private set; }

    /// <summary>La hora de inicio en FILETIME (UTC): con el PID, identifica el proceso.</summary>
    public long Inicio { get; private set; }

    /// <summary>El nombre de la imagen («claude.exe»), sin copiar; vacío si no tiene (el proceso inactivo del sistema).</summary>
    public ReadOnlySpan<char> Nombre { get; private set; }

    public bool Siguiente()
    {
        var tamano = Unsafe.SizeOf<CabeceraDeProceso>();
        if (_fin || _siguiente > _lista.Length - tamano)
        {
            _fin = true;
            return false;
        }
        ref readonly var c = ref MemoryMarshal.AsRef<CabeceraDeProceso>(_lista.Slice(_siguiente, tamano));
        Pid = (int)c.Pid;
        Padre = (int)c.Padre;
        Sesion = c.Sesion;
        Inicio = c.Inicio;
        var desde = (long)c.NombreBufer - direccion;
        Nombre = c.NombreBufer != 0 && c.NombreLargo % 2 == 0 && desde >= 0 && desde + c.NombreLargo <= _lista.Length
            ? MemoryMarshal.Cast<byte, char>(_lista.Slice((int)desde, c.NombreLargo))
            : [];
        if (c.SiguienteEntrada == 0 || c.SiguienteEntrada < tamano) _fin = true;
        else _siguiente += (int)c.SiguienteEntrada;
        return true;
    }
}
