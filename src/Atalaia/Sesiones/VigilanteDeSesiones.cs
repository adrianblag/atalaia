using System.Buffers;
using System.Collections.Immutable;
using System.IO;
using Atalaia.Comun;
using Atalaia.Estado;

namespace Atalaia.Sesiones;

/// <summary>Una sesión de Claude Code viva, ya validada y con el estado que se enseña.</summary>
/// <param name="Clave">Estable mientras viva el proceso: <c>&lt;pid&gt;-&lt;procStart&gt;</c> (el motor le asocia su «desde» por ella).</param>
/// <param name="Ejecutable">La ruta del <c>claude.exe</c>: dice de qué perfil es (o que es el CLI suelto).</param>
/// <param name="IdDeApp">El <c>local_…</c> de Claude Desktop, si es de la app y vale para un enlace.</param>
/// <param name="SinEstado">El registro no trae un <c>status</c> conocido (otra versión del formato).</param>
/// <param name="Inicio">Cuándo arrancó el proceso: el orden de entrada.</param>
public sealed record SesionDeClaude(
    string Clave, int Pid, string? Ejecutable, string? IdDeApp, string Titulo, EstadoSesion Estado, DateTimeOffset Desde,
    Peticion? Pide, bool SinEstado, DateTime Inicio, string? Version)
{
    /// <summary>El nombre de la carpeta en la que trabaja, sin la ruta.</summary>
    public string? Carpeta { get; init; }

    /// <summary>Cuándo empezó: lo que dice el registro (<c>startedAt</c>) o, si no lo dice, cuándo arrancó el proceso.</summary>
    public DateTimeOffset Empezo { get; init; }

    /// <summary>Claude Code suelto: la cuenta de su inicio de sesión (la del <c>.claude.json</c> de su carpeta); null si no se sabe o es de la app.</summary>
    public string? CuentaDelCli { get; init; }
}

/// <summary>Las sesiones vivas, en orden de entrada.</summary>
public sealed record FotoDeSesiones(ImmutableArray<SesionDeClaude> Sesiones)
{
    public static FotoDeSesiones Vacia { get; } = new([]);

    /// <summary>¿Dicen lo mismo? (el record compara la lista por referencia).</summary>
    public bool Equivale(FotoDeSesiones otra) => Sesiones.SequenceEqual(otra.Sesiones);

    /// <summary>Las de varias carpetas de Claude Code, juntas y en orden de entrada.</summary>
    public static FotoDeSesiones Juntar(IEnumerable<FotoDeSesiones> fotos) =>
        new([.. fotos.SelectMany(f => f.Sesiones).OrderBy(s => s.Inicio).ThenBy(s => s.Pid)]);
}

/// <summary>
/// Vigila el registro de sesiones de Claude Code (<c>~/.claude/sessions</c>; docs/como-funciona.md, «Claude»):
/// <list type="bullet">
/// <item>Un <see cref="FileSystemWatcher"/> sobre los <c>*.json</c>, que se leen solo si su nombre es <c>&lt;pid&gt;.json</c>:
/// los <c>&lt;pid&gt;.&lt;hex&gt;.key</c> de al lado son secretos y no se abren nunca. Los avisos seguidos se juntan
/// (<see cref="Agrupar"/>) y un JSON a medio escribir se relee a los <see cref="Reintento"/>.</item>
/// <item>Un sondeo de respaldo (<see cref="RespaldoConPanel"/> o <see cref="RespaldoSinPanel"/>) que lista la carpeta:
/// por si se pierde algún aviso, o la carpeta aún no existe.</item>
/// <item>Un registro solo vale si su proceso vive y su hora de inicio es <c>procStart</c>. El proceso se abre una vez
/// y se espera a que termine (<see cref="IProcesosVigilados"/>): los registros huérfanos de un cierre brusco caen al
/// momento, sin sondear.</item>
/// <item>«Terminado»: el paso de trabajando a libre, hasta que se cierra el panel después (<see cref="Vistas"/>; ver
/// <see cref="EstadoDeRegistro.Seguir"/>).</item>
/// </list>
/// Todo el trabajo va en un temporizador del grupo de hilos, de una vuelta en una vuelta; <see cref="Cambio"/> llega ahí.
/// </summary>
public sealed class VigilanteDeSesiones : IDisposable
{
    public static readonly TimeSpan Agrupar = TimeSpan.FromMilliseconds(30);
    public static readonly TimeSpan Reintento = TimeSpan.FromMilliseconds(200);
    public static readonly TimeSpan RespaldoConPanel = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan RespaldoSinPanel = TimeSpan.FromSeconds(30);

    /// <summary>Lecturas a medias seguidas de un registro antes de dejarlo hasta que vuelva a cambiar.</summary>
    public const int Reintentos = 10;

    private const int TamanoMaximo = 64 * 1024;

    // Un <pid>.json: lo último leído y si hay que releerlo.
    private sealed class Archivo(string nombre, int pid)
    {
        public string Nombre { get; } = nombre;

        public int Pid { get; } = pid;
        public DateTime Escrito { get; set; }
        public long Largo { get; set; } = -1;
        public RegistroDeSesion? Registro { get; set; }
        public int Fallos { get; set; }
        public long? ReintentarEn { get; set; }
        public bool Releido { get; set; }
    }

    // El proceso de un registro: abierto y vigilado (null si no vale: muerto o de otro proceso).
    private sealed class Vigilado(IProcesoVigilado? proceso)
    {
        public IProcesoVigilado? Proceso { get; } = proceso;
        public volatile bool Muerto;
    }

    private readonly string _carpeta;
    private readonly Func<string?> _cuentaDelCli;
    private readonly IProcesosVigilados _procesos;
    private readonly TimeProvider _reloj;
    private readonly Lock _cerrojo = new();
    private readonly Timer _temporizador;
    private readonly Dictionary<string, Archivo> _archivos = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(int Pid, long? Inicio, long? Alterno), Vigilado> _vigilados = [];
    private readonly HashSet<string> _sucios = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _versiones = new(StringComparer.Ordinal);
    private readonly HashSet<(int, long?)> _huerfanosAvisados = [];
    private Dictionary<string, (EstadoSesion Estado, DateTimeOffset Desde)> _seguimiento = new(StringComparer.Ordinal);
    private FileSystemWatcher? _vigia;
    private FotoDeSesiones _actual = FotoDeSesiones.Vacia;
    private DateTimeOffset _vistoHasta = DateTimeOffset.MinValue;
    private long? _programadaPara;
    private bool _repasar = true;
    private volatile bool _panelVisible;
    private volatile bool _iniciado;
    private volatile bool _cerrado;
    private int _ocupada;
    private int _otraVez;

    /// <param name="carpeta">La carpeta del registro (<see cref="CarpetasDelUsuario"/>).</param>
    /// <param name="cuentaDelCli">La cuenta de Claude Code suelto (<see cref="CuentaDelCli.Cuenta"/>); solo se pregunta si hay sesiones sueltas.</param>
    /// <param name="procesos">Cómo se abren los procesos (pruebas: un doble).</param>
    public VigilanteDeSesiones(string carpeta, Func<string?>? cuentaDelCli = null, IProcesosVigilados? procesos = null, TimeProvider? reloj = null)
    {
        _carpeta = carpeta;
        _cuentaDelCli = cuentaDelCli ?? (() => null);
        _procesos = procesos ?? new ProcesosDeWindows();
        _reloj = reloj ?? TimeProvider.System;
        var suprimir = !ExecutionContext.IsFlowSuppressed();
        var flujo = suprimir ? ExecutionContext.SuppressFlow() : default;
        try
        {
            _temporizador = new Timer(static v => ((VigilanteDeSesiones)v!).AlTocar(), this, Timeout.Infinite, Timeout.Infinite);
        }
        finally
        {
            if (suprimir) flujo.Undo();
        }
    }

    /// <summary>
    /// Dónde apunta Claude Code sus sesiones y su cuenta: <c>~\.claude\sessions</c> con <c>~\.claude.json</c> y, si el usuario
    /// ha puesto <c>CLAUDE_CONFIG_DIR</c> en Windows, también los de esa carpeta (las terminales abiertas antes de ponerla
    /// siguen en la otra).
    /// </summary>
    public static ImmutableArray<(string Sesiones, string Cuenta)> CarpetasDelUsuario(string usuario, string? configurada)
    {
        var deSiempre = (Path.Combine(usuario, ".claude", "sessions"), Path.Combine(usuario, ".claude.json"));
        configurada = configurada?.Trim().Trim('"');
        if (string.IsNullOrEmpty(configurada) || !Path.IsPathFullyQualified(configurada)) return [deSiempre];
        var sesiones = Path.Combine(Path.GetFullPath(configurada), "sessions");
        return string.Equals(sesiones, deSiempre.Item1, StringComparison.OrdinalIgnoreCase)
            ? [deSiempre]
            : [deSiempre, (sesiones, Path.Combine(configurada, ".claude.json"))];
    }

    /// <summary>
    /// Las del usuario que ejecuta la app. La variable se lee de donde la guarda Windows, no del entorno de este proceso: si
    /// Atalaia se lanza desde una sesión de Claude Code, esa lleva la suya.
    /// </summary>
    public static ImmutableArray<(string Sesiones, string Cuenta)> CarpetasDelUsuario() =>
        CarpetasDelUsuario(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR", EnvironmentVariableTarget.User)
            ?? Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR", EnvironmentVariableTarget.Machine));

    /// <summary>Las sesiones de ahora.</summary>
    public FotoDeSesiones Actual
    {
        get { lock (_cerrojo) return _actual; }
    }

    /// <summary>Han cambiado las sesiones. Llega en un hilo del grupo.</summary>
    public event EventHandler<FotoDeSesiones>? Cambio;

    /// <summary>Con el panel a la vista, el sondeo de respaldo va más a menudo.</summary>
    public bool PanelVisible
    {
        get => _panelVisible;
        set
        {
            if (_panelVisible == value) return;
            _panelVisible = value;
            if (value) Pedir(TimeSpan.Zero, repasar: true);
        }
    }

    /// <summary>Empieza a vigilar (la primera vuelta, ya). Una vez.</summary>
    public void Iniciar()
    {
        if (_iniciado || _cerrado) return;
        _iniciado = true;
        Pedir(TimeSpan.Zero, repasar: true);
    }

    /// <summary>
    /// El panel se ha cerrado en <paramref name="cerradoEn"/>: lo que había terminado ya se ha visto y pasa a libre (el
    /// icono ya lo había quitado al abrirse el panel).
    /// </summary>
    public void Vistas(DateTimeOffset cerradoEn)
    {
        lock (_cerrojo)
        {
            if (cerradoEn <= _vistoHasta) return;
            _vistoHasta = cerradoEn;
        }
        Pedir(TimeSpan.Zero);
    }

    public void Dispose()
    {
        if (_cerrado) return;
        _cerrado = true;
        lock (_cerrojo)
        {
            _vigia?.Dispose();
            _vigia = null;
        }
        try { _temporizador.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(2)); }
        catch (AggregateException) { }
        lock (_cerrojo)
        {
            foreach (var v in _vigilados.Values) v.Proceso?.Dispose();
            _vigilados.Clear();
        }
    }

    /// <summary>
    /// Una vuelta entera: lee lo que ha cambiado, valida y publica si sale otra cosa. El temporizador la llama; las
    /// pruebas, también (con <paramref name="repasar"/>, que lista la carpeta como el sondeo de respaldo).
    /// </summary>
    internal void Vuelta(bool repasar = false)
    {
        var ahora = Environment.TickCount64;
        string[] sucios;
        DateTimeOffset vistoHasta;
        lock (_cerrojo)
        {
            _programadaPara = null;
            repasar |= _repasar;
            _repasar = false;
            sucios = [.. _sucios];
            _sucios.Clear();
            vistoHasta = _vistoHasta;
        }

        if (repasar) Repasar();
        foreach (var nombre in sucios) Mirar(nombre);
        foreach (var a in _archivos.Values)
            if (a.ReintentarEn is long cuando && cuando <= ahora) Releer(Path.Combine(_carpeta, a.Nombre), a);

        var foto = Construir(vistoHasta);
        foreach (var a in _archivos.Values) a.Releido = false;

        bool cambia;
        lock (_cerrojo)
        {
            cambia = !foto.Equivale(_actual);
            if (cambia) _actual = foto;
        }
        if (cambia) Cambio?.Invoke(this, foto);
    }

    // Lista la carpeta: los nuevos y los cambiados se leen, los que ya no están se olvidan. Si la carpeta no está, se
    // vigilará cuando aparezca.
    private void Repasar()
    {
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!Directory.Exists(_carpeta))
            {
                QuitarVigia();
                _archivos.Clear();
                return;
            }
            PonerVigia();
            foreach (var info in new DirectoryInfo(_carpeta).EnumerateFiles("*.json"))
            {
                if (PidDe(info.Name) is not int pid) continue;
                vistos.Add(info.Name);
                if (!_archivos.TryGetValue(info.Name, out var a)) _archivos[info.Name] = a = new Archivo(info.Name, pid);
                if (a.Escrito != info.LastWriteTimeUtc || a.Largo != info.Length) Releer(info.FullName, a, info.LastWriteTimeUtc, info.Length);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Sesiones", "No se ha podido listar el registro de sesiones: " + ex.GetType().Name);
            return;
        }
        foreach (var nombre in _archivos.Keys.Where(n => !vistos.Contains(n)).ToList()) _archivos.Remove(nombre);
    }

    // Un archivo del que ha llegado aviso: se relee (dos escrituras seguidas pueden dejar la misma fecha y el mismo
    // tamaño: «busy» e «idle» miden lo mismo), o se olvida si ya no está.
    private void Mirar(string nombre)
    {
        if (PidDe(nombre) is not int pid) return;
        var ruta = Path.Combine(_carpeta, nombre);
        var info = new FileInfo(ruta);
        if (!info.Exists)
        {
            _archivos.Remove(nombre);
            return;
        }
        if (!_archivos.TryGetValue(nombre, out var a)) _archivos[nombre] = a = new Archivo(nombre, pid);
        Releer(ruta, a, info.LastWriteTimeUtc, info.Length);
    }

    private void Releer(string ruta, Archivo a, DateTime? escrito = null, long? largo = null)
    {
        if (escrito is null)
        {
            var info = new FileInfo(ruta);
            if (!info.Exists)
            {
                a.ReintentarEn = null;
                return;
            }
            (escrito, largo) = (info.LastWriteTimeUtc, info.Length);
        }
        a.Releido = true;
        var (lectura, registro) = Leer(ruta, a.Pid);
        switch (lectura)
        {
            case LecturaDeRegistro.Bien:
                a.Registro = registro;
                a.Fallos = 0;
                a.ReintentarEn = null;
                (a.Escrito, a.Largo) = (escrito.Value, largo!.Value);
                if (registro!.Version is { } v && _versiones.Add(v))
                    Registro.Info("Sesiones", $"Registro de Claude Code {v}{(registro.Status is null ? " sin «status»" : "")}");
                break;
            case LecturaDeRegistro.AMedias:
                // Se queda lo último bueno (si lo hay) para que la sesión no parpadee, y se vuelve a leer al poco.
                a.Fallos++;
                (a.Escrito, a.Largo) = (default, -1);
                a.ReintentarEn = a.Fallos <= Reintentos ? Environment.TickCount64 + (long)Reintento.TotalMilliseconds : null;
                if (a.Fallos == Reintentos + 1) Registro.Aviso("Sesiones", $"El registro {a.Nombre} sigue a medias tras {Reintentos} lecturas: se espera a que cambie");
                break;
            default:
                a.Registro = null;
                a.Fallos = 0;
                a.ReintentarEn = null;
                (a.Escrito, a.Largo) = (escrito.Value, largo!.Value);
                break;
        }
    }

    private static (LecturaDeRegistro, RegistroDeSesion?) Leer(string ruta, int pid)
    {
        byte[]? bufer = null;
        try
        {
            // Claude Code lo reescribe en cualquier momento: se comparte todo para no estorbarle.
            using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
            if (flujo.Length > TamanoMaximo) return (LecturaDeRegistro.NoVale, null);
            bufer = ArrayPool<byte>.Shared.Rent((int)Math.Max(flujo.Length, 1));
            int leidos = 0, n;
            while (leidos < bufer.Length && (n = flujo.Read(bufer, leidos, bufer.Length - leidos)) > 0) leidos += n;
            return LectorDeRegistro.Leer(bufer.AsSpan(0, leidos), pid);
        }
        catch (FileNotFoundException)
        {
            return (LecturaDeRegistro.NoVale, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Bloqueado un instante por quien lo escribe: como si estuviera a medias.
            return (LecturaDeRegistro.AMedias, null);
        }
        finally
        {
            if (bufer is not null) ArrayPool<byte>.Shared.Return(bufer);
        }
    }

    // De los registros leídos, las sesiones vivas y lo que se enseña de cada una.
    private FotoDeSesiones Construir(DateTimeOffset vistoHasta)
    {
        var ahora = _reloj.GetUtcNow();
        var usados = new HashSet<(int, long?, long?)>();
        var sesiones = new List<SesionDeClaude>();
        var seguimiento = new Dictionary<string, (EstadoSesion, DateTimeOffset)>(StringComparer.Ordinal);
        (bool Leida, string? Uuid) cli = default;
        foreach (var a in _archivos.Values)
        {
            if (a.Registro is not { } r || !EstadoDeRegistro.SeEnsena(r)) continue;
            var clave = (r.Pid, r.ProcStart, r.ProcStartAlterno);
            // También los que no valen: así no se vuelven a abrir en cada vuelta.
            usados.Add(clave);
            if (Validar(clave, r, a.Releido) is not { } proceso) continue;
            var id = $"{r.Pid}-{proceso.Inicio}";
            var leido = EstadoDeRegistro.Leer(r, ahora);
            var (estado, desde) = EstadoDeRegistro.Seguir(_seguimiento.TryGetValue(id, out var antes) ? antes : null, leido, vistoHasta);
            if (antes.Estado != estado || !_seguimiento.ContainsKey(id))
            {
                // Diagnóstico (sin títulos): cada cambio, con lo que tardó en verse desde que Claude Code lo escribió.
                var tarde = r.UpdatedAt is long ms ? $" ({(ahora - DateTimeOffset.FromUnixTimeMilliseconds(ms)).TotalMilliseconds:F0} ms tras escribirse)" : "";
                Registro.Info("Sesiones", $"{r.Pid}: {(_seguimiento.ContainsKey(id) ? antes.Estado.ToString() : "nueva")} → {estado}{tarde}");
            }
            seguimiento[id] = (estado, desde);
            var idDeApp = EstadoDeRegistro.IdDeApp(r.HostSessionId);
            // Suelta si no la lleva la app. Por la ruta no basta: npm y scoop también instalan en una carpeta «claude-code».
            var suelta = idDeApp is null || proceso.Ruta?.Contains(@"\claude-code\", StringComparison.OrdinalIgnoreCase) != true;
            if (suelta && !cli.Leida) cli = (true, _cuentaDelCli());
            sesiones.Add(new SesionDeClaude(id, r.Pid, proceso.Ruta, idDeApp, EstadoDeRegistro.Titulo(r),
                estado, desde, estado == EstadoSesion.Espera ? leido.Pide : null, leido.SinEstado, DateTime.FromFileTimeUtc(proceso.Inicio), r.Version)
            {
                Carpeta = EstadoDeRegistro.Carpeta(r),
                Empezo = r.StartedAt is long inicio && inicio > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(inicio) : DateTimeOffset.FromFileTime(proceso.Inicio).ToUniversalTime(),
                CuentaDelCli = suelta ? cli.Uuid : null,
            });
        }
        _seguimiento = seguimiento;
        // Los procesos que ya no tienen registro (o han muerto) se sueltan.
        foreach (var clave in _vigilados.Keys.Where(k => !usados.Contains(k) || _vigilados[k].Muerto).ToList())
        {
            if (_vigilados.Remove(clave, out var v)) v.Proceso?.Dispose();
        }
        sesiones.Sort(static (x, y) => x.Inicio != y.Inicio ? x.Inicio.CompareTo(y.Inicio) : x.Pid.CompareTo(y.Pid));
        return new FotoDeSesiones([.. sesiones]);
    }

    // El proceso vivo de un registro, o null si no vale. Se abre una vez por registro; si no valía, se vuelve a probar
    // solo cuando el archivo cambia (quien lo escribe está vivo).
    private IProcesoVigilado? Validar((int Pid, long? Inicio, long? Alterno) clave, RegistroDeSesion r, bool releido)
    {
        if (_vigilados.TryGetValue(clave, out var v) && (v.Proceso is not null || !releido))
            return v.Muerto ? null : v.Proceso;
        v?.Proceso?.Dispose();

        var proceso = _procesos.Abrir(r.Pid);
        if (proceso is not null && !EsElMismo(r, proceso))
        {
            proceso.Dispose();
            proceso = null;
        }
        var nuevo = new Vigilado(proceso);
        _vigilados[clave] = nuevo;
        if (proceso is null)
        {
            if (_huerfanosAvisados.Add((r.Pid, r.ProcStart))) Registro.Info("Sesiones", $"Registro {r.Pid}.json sin su proceso: no se enseña");
            return null;
        }
        proceso.AlTerminar(() =>
        {
            nuevo.Muerto = true;
            Pedir(TimeSpan.Zero);
        });
        return proceso;
    }

    // El proceso es el del registro: misma hora de inicio. Sin procStart (otra versión), que sea Claude Code (claude.exe, o
    // el node.exe de una instalación antigua de npm) y no arrancase después del registro. Sin ruta (como administrador), se
    // le cree: no poder leerlo no es que sea otro.
    private static bool EsElMismo(RegistroDeSesion r, IProcesoVigilado p)
    {
        if (r.ProcStart is not null) return r.ProcStart == p.Inicio || r.ProcStartAlterno == p.Inicio;
        if (p.Ruta is { } ruta && Path.GetFileName(ruta).ToLowerInvariant() is not ("claude.exe" or "node.exe")) return false;
        return r.StartedAt is not long ms || DateTime.FromFileTimeUtc(p.Inicio) <= DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime.AddSeconds(5);
    }

    /// <summary>El PID de un nombre <c>&lt;pid&gt;.json</c>; null en cualquier otro (los <c>.key</c>, los temporales…).</summary>
    internal static int? PidDe(string nombre)
    {
        if (!nombre.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return null;
        var cifras = nombre.AsSpan(0, nombre.Length - 5);
        if (cifras.IsEmpty || cifras.Length > 10) return null;
        foreach (var c in cifras)
            if (c is < '0' or > '9') return null;
        return int.TryParse(cifras, out var pid) && pid > 0 ? pid : null;
    }

    private void PonerVigia()
    {
        lock (_cerrojo)
        {
            if (_vigia is not null || _cerrado) return;
            try
            {
                var vigia = new FileSystemWatcher(_carpeta, "*.json")
                {
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                    IncludeSubdirectories = false,
                    InternalBufferSize = 16 * 1024,
                };
                vigia.Created += AlCambiar;
                vigia.Changed += AlCambiar;
                vigia.Deleted += AlCambiar;
                vigia.Renamed += (_, e) =>
                {
                    Sucio(e.OldName);
                    Sucio(e.Name);
                };
                vigia.Error += (_, e) =>
                {
                    Registro.Aviso("Sesiones", "El aviso de cambios del registro ha fallado (" + e.GetException().GetType().Name + "): se lista entero");
                    lock (_cerrojo)
                    {
                        if (ReferenceEquals(_vigia, vigia))
                        {
                            _vigia.Dispose();
                            _vigia = null;
                        }
                    }
                    Pedir(TimeSpan.Zero, repasar: true);
                };
                vigia.EnableRaisingEvents = true;
                _vigia = vigia;
                Registro.Info("Sesiones", "Vigilando un registro de sesiones de Claude Code");
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
            {
                Registro.Aviso("Sesiones", "No se puede vigilar el registro de sesiones (" + ex.GetType().Name + "): queda el sondeo");
            }
        }
    }

    private void QuitarVigia()
    {
        lock (_cerrojo)
        {
            _vigia?.Dispose();
            _vigia = null;
        }
    }

    private void AlCambiar(object sender, FileSystemEventArgs e) => Sucio(e.Name);

    private void Sucio(string? nombre)
    {
        if (nombre is null || PidDe(nombre) is null) return;
        lock (_cerrojo) _sucios.Add(nombre);
        Pedir(Agrupar);
    }

    // Pide una vuelta dentro de «espera» (si ya hay una antes, vale esa).
    private void Pedir(TimeSpan espera, bool repasar = false)
    {
        if (_cerrado || !_iniciado) return;
        lock (_cerrojo)
        {
            if (repasar) _repasar = true;
            var cuando = Environment.TickCount64 + (long)espera.TotalMilliseconds;
            if (_programadaPara is long ya && ya <= cuando) return;
            _programadaPara = cuando;
        }
        if (Volatile.Read(ref _ocupada) == 1) Volatile.Write(ref _otraVez, 1);
        Programar(espera);
    }

    private void AlTocar()
    {
        if (Interlocked.Exchange(ref _ocupada, 1) == 1)
        {
            Volatile.Write(ref _otraVez, 1);
            return;
        }
        try
        {
            do
            {
                Volatile.Write(ref _otraVez, 0);
                try
                {
                    Vuelta();
                }
                catch (Exception ex)
                {
                    // Un fallo raro no para la vigilancia: la próxima vuelta lista la carpeta entera.
                    Registro.Error("Sesiones", "La vuelta ha fallado", ex);
                    lock (_cerrojo) _repasar = true;
                }
            }
            while (Volatile.Read(ref _otraVez) == 1 && !_cerrado);
        }
        finally
        {
            Volatile.Write(ref _ocupada, 0);
        }
        ProgramarSiguiente();
    }

    // La siguiente vuelta: un reintento pendiente o, si no, el respaldo (que lista la carpeta).
    private void ProgramarSiguiente()
    {
        long? reintento = null;
        foreach (var a in _archivos.Values)
            if (a.ReintentarEn is long r && (reintento is null || r < reintento)) reintento = r;
        if (reintento is long cuando) Pedir(TimeSpan.FromMilliseconds(Math.Max(0, cuando - Environment.TickCount64)));
        else Pedir(_panelVisible ? RespaldoConPanel : RespaldoSinPanel, repasar: true);
    }

    private void Programar(TimeSpan espera)
    {
        if (_cerrado) return;
        try
        {
            _temporizador.Change(espera, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
            // Se está cerrando.
        }
    }
}
