using System.Buffers;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Atalaia.Comun;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;
using ClaseDeInformacion = Windows.Wdk.System.Threading.PROCESSINFOCLASS;
using ClaseDeSistema = Windows.Wdk.System.SystemInformation.SYSTEM_INFORMATION_CLASS;
using ComFILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;

namespace Atalaia.Procesos;

/// <summary>
/// Lo que costó un sondeo: tiempos, candidatos vivos, cuántos se leyeron, lo reservado en el montón administrado, los
/// procesos del equipo y el tamaño del búfer de la lista.
/// </summary>
public readonly record struct CosteDeSondeo(
    TimeSpan Total, TimeSpan Enumerar, TimeSpan Leer, TimeSpan Ventanas, int Candidatos, int Nuevos, long BytesReservados, int Procesos = 0, int Bufer = 0);

/// <summary>Los procesos de las apps en un momento, ya clasificados y con sus ventanas mirados.</summary>
public sealed record FotoDeProcesos(ImmutableArray<ProcesoDeApp> Procesos, CosteDeSondeo Coste)
{
    public static FotoDeProcesos Vacia { get; } = new([], default);
}

/// <summary>
/// Mira los procesos de las apps, sin WMI y casi sin reservar memoria: la app vive en la bandeja y
/// sondea cada pocos segundos, así que un sondeo en caliente no deja basura.
/// <list type="number">
/// <item><c>NtQuerySystemInformation</c> da la lista de procesos de esta sesión (<c>SystemSessionProcessInformation</c>; si
/// el sistema no lo deja, la entera con <c>SystemProcessInformation</c>) en un búfer propio que se reutiliza: nombre, PID,
/// padre, sesión y hora de inicio de cada proceso. Los nombres se comparan en el propio búfer; solo de los candidatos
/// (<see cref="ClasificadorDeProcesos.EsCandidato(ReadOnlySpan{char})"/>) de esta sesión se crea algo.</item>
/// <item>De cada candidato nuevo, con <c>PROCESS_QUERY_LIMITED_INFORMATION</c> y el asa cerrada enseguida: su ruta y su
/// línea de órdenes (<c>NtQueryInformationProcess</c>, <c>ProcessCommandLineInformation</c>).</item>
/// <item>De las apps, si tienen alguna ventana a la vista (un <c>EnumWindows</c>).</item>
/// </list>
/// Un proceso se reconoce por su PID y su hora de inicio (un PID reutilizado tiene otra), así que solo se leen los nuevos
/// y no hace falta tener asas abiertas entre sondeos. Si nada cambia, la clasificación y la lista que se devuelve son las
/// de antes. No es seguro entre hilos: lo usa un solo bucle de sondeo.
/// </summary>
public sealed class LectorDeProcesos : IDisposable
{
    /// <summary>Sondeos seguidos con el búfer de sobra (más del doble de lo que hace falta) antes de encogerlo.</summary>
    internal const int SondeosParaEncoger = 60;

    private const int Bloque = 64 * 1024;
    private const int TamanoMaximo = 256 * 1024 * 1024;
    private const uint DesajusteDeTamano = 0xC0000004;   // STATUS_INFO_LENGTH_MISMATCH
    private const int AccesoDenegado = 5;                // ERROR_ACCESS_DENIED

    // SystemSessionProcessInformation: la misma lista, solo con los procesos de una sesión (los de los servicios, en la
    // sesión 0, son un tercio y no son de las apps). No está en los metadatos de Win32.
    private const ClaseDeSistema ListaDeLaSesion = (ClaseDeSistema)53;

    // SYSTEM_SESSION_PROCESS_INFORMATION: la sesión y el búfer donde dejar su lista.
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct PeticionDeSesion
    {
        public uint Sesion;
        public uint Tamano;
        public void* Bufer;
    }

    // Un candidato vivo: lo que se sabe por la lista y, si ya se pudo leer, lo leído (si no, se reintenta en cada sondeo).
    private sealed class Conocido(string nombre, int padre)
    {
        public string Nombre { get; } = nombre;

        public int Padre { get; } = padre;

        public ProcesoLeido? Proceso { get; set; }

        public int Visto { get; set; }
    }

    private readonly Dictionary<(int Pid, long Inicio), Conocido> _conocidos = [];
    private readonly List<(int Pid, long Inicio)> _porLeer = [];
    private readonly List<(int Pid, long Inicio)> _idos = [];
    private readonly HashSet<int> _buscados = [];
    private readonly HashSet<int> _conVentana = [];
    private readonly WNDENUMPROC _alEnumerar;
    private readonly uint? _sesion;
    private byte[] _bufer = [];
    private bool _porSesion = true;
    private bool _avisadoSinPermiso;
    private int _holgados;
    private int _sondeo;
    private bool _cambio = true;
    private ImmutableArray<ProcesoDeApp> _clasificados = [];
    private ImmutableArray<ProcesoDeApp> _resultado = [];
    private ImmutableArray<ProcesoDeApp> _resultadoDe = [];
    private bool _cerrado;

    public LectorDeProcesos()
    {
        _alEnumerar = AlEnumerarVentana;
        // Solo los procesos de esta sesión: los de otros usuarios no son sus apps (ni se podrían leer).
        _sesion = PInvoke.ProcessIdToSessionId((uint)Environment.ProcessId, out var sesion) ? sesion : null;
    }

    /// <summary>Lo que ocupa ahora el búfer de la lista (para el registro y las pruebas).</summary>
    public int TamanoDelBufer => _bufer.Length;

    /// <summary>Un sondeo completo: lista, lee los nuevos, clasifica y mira las ventanas. Unos milisegundos (ver el informe de cuentas).</summary>
    public FotoDeProcesos Mirar()
    {
        ObjectDisposedException.ThrowIf(_cerrado, this);
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        var t0 = Stopwatch.GetTimestamp();
        _sondeo++;

        var (procesos, candidatos) = Enumerar();
        var t1 = Stopwatch.GetTimestamp();

        // Los nuevos (y los que aún no se pudieron leer).
        foreach (var clave in _porLeer)
        {
            var conocido = _conocidos[clave];
            conocido.Proceso = ClasificadorDeProcesos.EsServidorDeAntigravity(conocido.Nombre)
                // Del servidor de Antigravity solo importa quién es su padre, que ya da la lista.
                ? new ProcesoLeido(clave.Pid, conocido.Padre, conocido.Nombre, null, [], HoraDe(clave.Inicio))
                : Leer(clave.Pid, clave.Inicio, conocido);
            if (conocido.Proceso is not null) _cambio = true;
        }
        // Los que ya no están.
        _idos.Clear();
        foreach (var (clave, conocido) in _conocidos)
            if (conocido.Visto != _sondeo) _idos.Add(clave);
        foreach (var clave in _idos)
        {
            if (_conocidos.Remove(clave, out var ido) && ido.Proceso is not null) _cambio = true;
        }
        var t2 = Stopwatch.GetTimestamp();

        if (_cambio)
        {
            // Electron abre y cierra procesos hijos a menudo: si las apps son las mismas, se queda la lista de antes, y
            // quien la use puede saber que nada ha cambiado comparando la referencia.
            var clasificados = ClasificadorDeProcesos.Clasificar(_conocidos.Values.Where(c => c.Proceso is not null).Select(c => c.Proceso!));
            if (!clasificados.SequenceEqual(_clasificados))
            {
                _clasificados = clasificados;
                _buscados.Clear();
                foreach (var a in _clasificados)
                    if (a.Tipo is TipoDeProceso.ClaudeApp or TipoDeProceso.Antigravity or TipoDeProceso.Gemini) _buscados.Add(a.Pid);
            }
            _cambio = false;
        }
        var apps = ConVentanas();
        var t3 = Stopwatch.GetTimestamp();

        var coste = new CosteDeSondeo(
            Stopwatch.GetElapsedTime(t0, t3), Stopwatch.GetElapsedTime(t0, t1), Stopwatch.GetElapsedTime(t1, t2), Stopwatch.GetElapsedTime(t2, t3),
            candidatos, _porLeer.Count, GC.GetAllocatedBytesForCurrentThread() - bytes, procesos, _bufer.Length);
        return new FotoDeProcesos(apps, coste);
    }

    public void Dispose()
    {
        _cerrado = true;
        _conocidos.Clear();
        _bufer = [];
    }

    /// <summary>
    /// El tamaño del búfer para una lista de <paramref name="necesario"/> bytes: un cuarto más, para que quepa la que viene
    /// aunque nazcan procesos, en bloques de 64 KiB.
    /// </summary>
    internal static int TamanoPara(uint necesario)
    {
        var tamano = ((long)necesario + necesario / 4 + Bloque - 1) / Bloque * Bloque;
        return (int)Math.Clamp(tamano, Bloque, TamanoMaximo);
    }

    /// <summary>¿Sobra búfer? Más del doble de lo que pediría la lista de ahora (pasa tras un pico de procesos).</summary>
    internal static bool SobraBufer(int tamano, uint necesario) => tamano > 2L * TamanoPara(necesario);

    // La lista del sistema, recorrida en el propio búfer: marca los candidatos vivos y apunta los que hay que leer.
    private unsafe (int Procesos, int Candidatos) Enumerar()
    {
        _porLeer.Clear();
        if (_bufer.Length == 0) _bufer = NuevoBufer(4 * Bloque);
        for (var intento = 0; ; intento++)
        {
            uint necesario = 0;
            NTSTATUS estado;
            fixed (byte* p = _bufer)
            {
                if (_porSesion && _sesion is { } sesion)
                {
                    var peticion = new PeticionDeSesion { Sesion = sesion, Tamano = (uint)_bufer.Length, Bufer = p };
                    estado = Windows.Wdk.PInvoke.NtQuerySystemInformation(ListaDeLaSesion, &peticion, (uint)sizeof(PeticionDeSesion), ref necesario);
                    if (estado.Value < 0 && (uint)estado.Value != DesajusteDeTamano)
                    {
                        // Sin ella (otra versión de Windows, una política): la lista entera, y se filtra al recorrerla.
                        Registro.Aviso("Procesos", $"Sin lista por sesión (0x{(uint)estado.Value:X8}): se usa la de todo el equipo");
                        _porSesion = false;
                        continue;
                    }
                }
                else
                {
                    estado = Windows.Wdk.PInvoke.NtQuerySystemInformation(ClaseDeSistema.SystemProcessInformation, p, (uint)_bufer.Length, ref necesario);
                }
                if (estado.Value >= 0)
                {
                    var cuenta = Recorrer(new RecorridoDeProcesos(_bufer.AsSpan(0, (int)Math.Min(necesario, (uint)_bufer.Length)), (nint)p));
                    // Encoger solo tras un rato con el búfer de sobra: un pico no hace que se reserve y suelte una y otra vez.
                    _holgados = SobraBufer(_bufer.Length, necesario) ? _holgados + 1 : 0;
                    if (_holgados >= SondeosParaEncoger)
                    {
                        _bufer = NuevoBufer(TamanoPara(necesario));
                        _holgados = 0;
                    }
                    return cuenta;
                }
            }
            // No cabe (nacen procesos entre la pregunta y la respuesta): se agranda con margen y otra vez.
            if ((uint)estado.Value != DesajusteDeTamano || intento >= 8)
                throw new InvalidOperationException($"NtQuerySystemInformation ha fallado: 0x{(uint)estado.Value:X8}");
            var tamano = necesario > 0 ? TamanoPara(necesario) : Math.Max(Bloque, _bufer.Length * 2);
            if (tamano <= _bufer.Length) tamano = _bufer.Length + Bloque;
            if (tamano > TamanoMaximo) throw new InvalidOperationException("La lista de procesos no cabe en el búfer máximo");
            _bufer = NuevoBufer(tamano);
        }
    }

    private (int Procesos, int Candidatos) Recorrer(RecorridoDeProcesos lista)
    {
        int procesos = 0, candidatos = 0;
        while (lista.Siguiente())
        {
            procesos++;
            if (_sesion is { } sesion && lista.Sesion != sesion) continue;
            if (!ClasificadorDeProcesos.EsCandidato(lista.Nombre)) continue;
            candidatos++;
            var clave = (lista.Pid, lista.Inicio);
            ref var conocido = ref CollectionsMarshal.GetValueRefOrAddDefault(_conocidos, clave, out var existe);
            // El nombre se crea una vez por proceso, sin «.exe» (como Process.ProcessName).
            if (!existe) conocido = new Conocido(ClasificadorDeProcesos.SinExtension(lista.Nombre).ToString(), lista.Padre);
            conocido!.Visto = _sondeo;
            if (conocido.Proceso is null) _porLeer.Add(clave);
        }
        return (procesos, candidatos);
    }

    // En el montón de objetos fijos: no se mueve, así que los punteros de la lista (los nombres) valen mientras se recorre.
    private static byte[] NuevoBufer(int tamano) => GC.AllocateUninitializedArray<byte>(tamano, pinned: true);

    private static DateTime HoraDe(long inicio) => inicio > 0 ? DateTime.FromFileTimeUtc(inicio) : default;

    // Ruta y línea de órdenes de un candidato nuevo. Null si no se puede (otra vez en el próximo sondeo). El que no se deja
    // abrir (como administrador de otra cuenta) no va a cambiar: se queda con lo que da la lista y no se insiste.
    private unsafe ProcesoLeido? Leer(int pid, long inicio, Conocido conocido)
    {
        var asa = PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (asa.IsNull)
        {
            if (Marshal.GetLastPInvokeError() != AccesoDenegado) return null;
            if (!_avisadoSinPermiso) Registro.Aviso("Procesos", $"Sin permiso para leer {conocido.Nombre} ({pid}): quizá se ha abierto como administrador");
            _avisadoSinPermiso = true;
            return new ProcesoLeido(pid, conocido.Padre, conocido.Nombre, null, [], HoraDe(inicio));
        }
        try
        {
            // Entre la lista y OpenProcess el proceso pudo acabar y su PID pasar a otro: tiene que ser el mismo.
            ComFILETIME creacion, salida, nucleo, usuario;
            if (!PInvoke.GetProcessTimes(asa, &creacion, &salida, &nucleo, &usuario)
                || (((long)creacion.dwHighDateTime << 32) | (uint)creacion.dwLowDateTime) != inicio) return null;
            var ruta = LeerRuta(asa);
            // Sin línea de órdenes no se sabe su perfil: mejor nada que atribuirlo al de por defecto.
            var linea = ruta is null ? null : LeerLineaDeOrdenes(asa);
            return linea is null ? null : new ProcesoLeido(pid, conocido.Padre, conocido.Nombre, ruta, LineaDeOrdenes.Partir(linea), HoraDe(inicio));
        }
        finally
        {
            PInvoke.CloseHandle(asa);
        }
    }

    private static unsafe string? LeerRuta(HANDLE asa)
    {
        const int Corta = 512;
        var corta = stackalloc char[Corta];
        var largo = (uint)Corta;
        if (PInvoke.QueryFullProcessImageName(asa, default, corta, &largo)) return new string(corta, 0, (int)largo);
        // Más de 512 caracteres: una ruta larga (\\?\…), raro pero posible.
        var larga = ArrayPool<char>.Shared.Rent(32_768);
        try
        {
            fixed (char* p = larga)
            {
                largo = (uint)larga.Length;
                return PInvoke.QueryFullProcessImageName(asa, default, p, &largo) ? new string(p, 0, (int)largo) : null;
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(larga);
        }
    }

    // NtQueryInformationProcess(ProcessCommandLineInformation) deja un UNICODE_STRING y, detrás, el texto, en el mismo
    // búfer. Vale con permisos limitados (Windows 8.1+), también con los procesos de la app MSIX de Claude.
    private static unsafe string? LeerLineaDeOrdenes(HANDLE asa)
    {
        var tamano = 4096;
        for (var intento = 0; intento < 3; intento++)
        {
            var bufer = ArrayPool<byte>.Shared.Rent(tamano);
            try
            {
                uint necesario = 0;
                fixed (byte* p = bufer)
                {
                    var estado = Windows.Wdk.PInvoke.NtQueryInformationProcess(asa, ClaseDeInformacion.ProcessCommandLineInformation, p, (uint)bufer.Length, &necesario);
                    if (estado.Value >= 0)
                    {
                        var texto = (UNICODE_STRING*)p;
                        return texto->Buffer.Value is null ? "" : new string(texto->Buffer.Value, 0, texto->Length / sizeof(char));
                    }
                    // STATUS_INFO_LENGTH_MISMATCH, STATUS_BUFFER_TOO_SMALL o STATUS_BUFFER_OVERFLOW: otra vez, con lo que pide.
                    if ((uint)estado.Value is not (0xC0000004 or 0xC0000023 or 0x80000005) || necesario <= bufer.Length || necesario > 1 << 20) return null;
                    tamano = (int)necesario;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(bufer);
            }
        }
        return null;
    }

    // Una sola pasada por las ventanas de primer nivel (unas décimas de milisegundo) para todas las apps a la vez. Si
    // nada ha cambiado, la lista de antes.
    private ImmutableArray<ProcesoDeApp> ConVentanas()
    {
        _conVentana.Clear();
        if (_buscados.Count > 0) PInvoke.EnumWindows(_alEnumerar, default);
        if (_resultadoDe == _clasificados && MismasVentanas()) return _resultado;
        var apps = ImmutableArray.CreateBuilder<ProcesoDeApp>(_clasificados.Length);
        foreach (var a in _clasificados) apps.Add(_conVentana.Contains(a.Pid) ? a with { ConVentana = true } : a);
        _resultado = apps.MoveToImmutable();
        _resultadoDe = _clasificados;
        return _resultado;
    }

    private bool MismasVentanas()
    {
        foreach (var a in _resultado)
            if (a.ConVentana != _conVentana.Contains(a.Pid)) return false;
        return true;
    }

    // Una ventana «a la vista»: visible, de Chromium (las de Electron son Chrome_WidgetWin_*; las ocultas de ayuda
    // también, pero no son visibles), con tamaño y no ocultada por la propia app con DWM. Minimizada o en otro
    // escritorio virtual cuenta: la app está abierta.
    private unsafe BOOL AlEnumerarVentana(HWND ventana, LPARAM _)
    {
        PInvoke.GetWindowThreadProcessId(ventana, out var pid);
        if (!_buscados.Contains((int)pid) || _conVentana.Contains((int)pid) || !PInvoke.IsWindowVisible(ventana)) return true;
        Span<char> clase = stackalloc char[32];
        var largo = PInvoke.GetClassName(ventana, clase);
        if (!clase[..Math.Max(largo, 0)].StartsWith("Chrome_WidgetWin_", StringComparison.Ordinal)) return true;
        if (!PInvoke.GetWindowRect(ventana, out var r) || r.right <= r.left || r.bottom <= r.top) return true;
        uint oculta = 0;
        if (PInvoke.DwmGetWindowAttribute(ventana, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &oculta, sizeof(uint)).Succeeded && (oculta & 0x1) != 0) return true;   // DWM_CLOAKED_APP
        _conVentana.Add((int)pid);
        return true;
    }
}
