using System.Collections.Immutable;
using System.IO;
using Atalaia.Comun;
using Atalaia.Estado;

namespace Atalaia.Conversaciones;

/// <summary>
/// Una conversación de Antigravity que se enseña: la principal con sus subagentes (los que tienen su
/// <c>rootConversationId</c>), ya validada y con el estado del panel.
/// </summary>
/// <param name="Clave">Estable mientras viva: <c>ag-&lt;rootConversationId&gt;</c> (el motor le asocia su «desde» por ella).</param>
/// <param name="Pid">El proceso que la tiene viva: el language server de la app o el <c>agy</c> (para traer su terminal).</param>
/// <param name="Subagentes">Cuántas conversaciones más hay en el grupo.</param>
public sealed record ConversacionDeAntigravity(
    string Clave, OrigenDeConversacion Origen, int Pid, string Titulo, EstadoSesion Estado, DateTimeOffset Desde, int Subagentes);

/// <summary>Las conversaciones vivas, en orden de entrada.</summary>
public sealed record FotoDeConversaciones(ImmutableArray<ConversacionDeAntigravity> Conversaciones)
{
    public static FotoDeConversaciones Vacia { get; } = new([]);

    /// <summary>¿Dicen lo mismo? (el record compara la lista por referencia).</summary>
    public bool Equivale(FotoDeConversaciones otra) => Conversaciones.SequenceEqual(otra.Conversaciones);
}

/// <summary>
/// Vigila la carpeta en la que el hook de Antigravity deja el estado de cada conversación
/// (<see cref="FormatoDeConversacion.CarpetaDelUsuario"/>):
/// <list type="bullet">
/// <item>Un <see cref="FileSystemWatcher"/> y un sondeo de respaldo (<see cref="RespaldoConPanel"/> o
/// <see cref="RespaldoSinPanel"/>), como el registro de Claude Code. El hook escribe al lado y renombra: un archivo se lee
/// entero o no se lee.</item>
/// <item>El proceso de cada conversación (su language server o su <c>agy</c>) se abre una vez y se espera a que termine:
/// entonces sus conversaciones están cerradas y sus archivos se borran.</item>
/// <item>Las subconversaciones van con su principal: el grupo trabaja si trabaja cualquiera.</item>
/// <item>Una conversación libre de la app que lleva <see cref="SinActividad"/> sin eventos deja de enseñarse (la app las
/// tiene vivas todas mientras está abierta); vuelve con su próximo evento. Las de <c>agy</c> caen al cerrarlo.</item>
/// <item>«Terminado», como en las sesiones de Claude Code (<see cref="ReglasDeEstado.Seguir"/>).</item>
/// </list>
/// Todo el trabajo va en un temporizador del grupo de hilos, de una vuelta en una vuelta; <see cref="Cambio"/> llega ahí.
/// </summary>
public sealed class VigilanteDeConversaciones : IDisposable
{
    public static readonly TimeSpan Agrupar = TimeSpan.FromMilliseconds(30);
    public static readonly TimeSpan RespaldoConPanel = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan RespaldoSinPanel = TimeSpan.FromSeconds(30);

    /// <summary>Lo que una conversación libre de la app puede pasar sin eventos antes de dejar de enseñarse.</summary>
    public static readonly TimeSpan SinActividad = TimeSpan.FromHours(1);

    // Un temporal que lleva esto en la carpeta es de un hook que murió a medias.
    private static readonly TimeSpan TemporalViejo = TimeSpan.FromMinutes(10);

    private sealed class Archivo
    {
        public DateTime Escrito { get; set; }
        public long Largo { get; set; } = -1;
        public ArchivoDeConversacion? Datos { get; set; }
    }

    private sealed class Vigilado(IProcesoVigilado? proceso)
    {
        public IProcesoVigilado? Proceso { get; } = proceso;
        public volatile bool Muerto;
    }

    private readonly string _carpeta;
    private readonly IProcesosVigilados _procesos;
    private readonly TimeProvider _reloj;
    private readonly Lock _cerrojo = new();
    private readonly Timer _temporizador;
    private readonly Dictionary<string, Archivo> _archivos = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(int Pid, long Inicio), Vigilado> _vigilados = [];
    private readonly HashSet<string> _sucios = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _orden = new(StringComparer.Ordinal);
    private Dictionary<string, (EstadoSesion Estado, DateTimeOffset Desde)> _seguimiento = new(StringComparer.Ordinal);
    private FileSystemWatcher? _vigia;
    private FotoDeConversaciones _actual = FotoDeConversaciones.Vacia;
    private DateTimeOffset _vistoHasta = DateTimeOffset.MinValue;
    private long? _programadaPara;
    private bool _repasar = true;
    private bool _olvidar;
    private volatile bool _panelVisible;
    private volatile bool _iniciado;
    private volatile bool _cerrado;
    private int _ocupada;
    private int _otraVez;

    /// <param name="carpeta">La carpeta del hook (<see cref="FormatoDeConversacion.CarpetaDelUsuario"/>).</param>
    /// <param name="procesos">Cómo se abren los procesos (pruebas: un doble).</param>
    public VigilanteDeConversaciones(string carpeta, IProcesosVigilados? procesos = null, TimeProvider? reloj = null)
    {
        _carpeta = carpeta;
        _procesos = procesos ?? new ProcesosDeWindows();
        _reloj = reloj ?? TimeProvider.System;
        var suprimir = !ExecutionContext.IsFlowSuppressed();
        var flujo = suprimir ? ExecutionContext.SuppressFlow() : default;
        try
        {
            _temporizador = new Timer(static v => ((VigilanteDeConversaciones)v!).AlTocar(), this, Timeout.Infinite, Timeout.Infinite);
        }
        finally
        {
            if (suprimir) flujo.Undo();
        }
    }

    /// <summary>Las conversaciones de ahora.</summary>
    public FotoDeConversaciones Actual
    {
        get { lock (_cerrojo) return _actual; }
    }

    /// <summary>Han cambiado las conversaciones. Llega en un hilo del grupo.</summary>
    public event EventHandler<FotoDeConversaciones>? Cambio;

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

    /// <summary>El panel se ha cerrado en <paramref name="cerradoEn"/>: lo que había terminado ya se ha visto y pasa a libre.</summary>
    public void Vistas(DateTimeOffset cerradoEn)
    {
        lock (_cerrojo)
        {
            if (cerradoEn <= _vistoHasta) return;
            _vistoHasta = cerradoEn;
        }
        Pedir(TimeSpan.Zero);
    }

    /// <summary>Borra lo que dejó el hook (se ha quitado el complemento: nadie lo pondrá al día) en la próxima vuelta.</summary>
    public void Olvidar()
    {
        lock (_cerrojo) _olvidar = true;
        Pedir(TimeSpan.Zero, repasar: true);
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
        string[] sucios;
        DateTimeOffset vistoHasta;
        bool olvidar;
        lock (_cerrojo)
        {
            _programadaPara = null;
            repasar |= _repasar;
            _repasar = false;
            sucios = [.. _sucios];
            _sucios.Clear();
            vistoHasta = _vistoHasta;
            olvidar = _olvidar;
            _olvidar = false;
        }

        if (olvidar) BorrarTodo();
        if (repasar) Repasar();
        foreach (var nombre in sucios) Mirar(nombre);

        var foto = Construir(vistoHasta);
        bool cambia;
        lock (_cerrojo)
        {
            cambia = !foto.Equivale(_actual);
            if (cambia) _actual = foto;
        }
        if (cambia) Cambio?.Invoke(this, foto);
    }

    // Lista la carpeta (creándola si hace falta: es de la app): los nuevos y los cambiados se leen, los que ya no están se
    // olvidan, y los temporales viejos se borran.
    private void Repasar()
    {
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            Directory.CreateDirectory(_carpeta);
            PonerVigia();
            var viejo = DateTime.UtcNow - TemporalViejo;
            foreach (var info in new DirectoryInfo(_carpeta).EnumerateFiles())
            {
                if (info.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                {
                    if (info.LastWriteTimeUtc < viejo) Borrar(info.FullName);
                    continue;
                }
                if (!EsNuestro(info.Name)) continue;
                vistos.Add(info.Name);
                if (!_archivos.TryGetValue(info.Name, out var a)) _archivos[info.Name] = a = new Archivo();
                if (a.Escrito != info.LastWriteTimeUtc || a.Largo != info.Length) Releer(info.FullName, a, info.LastWriteTimeUtc, info.Length);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Antigravity", "No se ha podido listar la carpeta de conversaciones: " + ex.GetType().Name);
            return;
        }
        foreach (var nombre in _archivos.Keys.Where(n => !vistos.Contains(n)).ToList()) _archivos.Remove(nombre);
    }

    // Un archivo del que ha llegado aviso: se relee siempre (dos eventos seguidos pueden dejar la misma fecha y tamaño).
    private void Mirar(string nombre)
    {
        var ruta = Path.Combine(_carpeta, nombre);
        var info = new FileInfo(ruta);
        if (!info.Exists)
        {
            _archivos.Remove(nombre);
            return;
        }
        if (!_archivos.TryGetValue(nombre, out var a)) _archivos[nombre] = a = new Archivo();
        Releer(ruta, a, info.LastWriteTimeUtc, info.Length);
    }

    private static void Releer(string ruta, Archivo a, DateTime escrito, long largo)
    {
        (a.Escrito, a.Largo) = (escrito, largo);
        try
        {
            // El hook lo cambia en cualquier momento: se comparte todo (también el borrado, que es su renombrado).
            using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
            if (flujo.Length > FormatoDeConversacion.TamanoMaximo)
            {
                a.Datos = null;
                return;
            }
            var bytes = new byte[flujo.Length];
            flujo.ReadExactly(bytes);
            var datos = FormatoDeConversacion.Leer(bytes);
            // Solo vale si es el suyo: el nombre es el id.
            a.Datos = datos is not null && string.Equals(datos.Id + ".json", Path.GetFileName(ruta), StringComparison.OrdinalIgnoreCase) ? datos : null;
        }
        catch (FileNotFoundException)
        {
            a.Datos = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Bloqueado un instante: se vuelve a leer en la próxima vuelta.
            (a.Escrito, a.Largo) = (default, -1);
        }
    }

    // De los archivos leídos, las conversaciones vivas agrupadas por su principal y lo que se enseña de cada una.
    private FotoDeConversaciones Construir(DateTimeOffset vistoHasta)
    {
        var ahora = _reloj.GetUtcNow();
        var usados = new HashSet<(int, long)>();
        var grupos = new Dictionary<string, List<ArchivoDeConversacion>>(StringComparer.Ordinal);
        foreach (var (nombre, a) in _archivos.ToList())
        {
            if (a.Datos is not { } d) continue;
            if (d.Anfitrion.Pid > 0)
            {
                var clave = (d.Anfitrion.Pid, d.Anfitrion.Inicio);
                usados.Add(clave);
                if (!Vivo(clave))
                {
                    // Su language server o su agy ha terminado: la conversación está cerrada y nadie volverá a escribirla.
                    Registro.Info("Antigravity", $"{d.Id[..Math.Min(8, d.Id.Length)]} ({Texto(d.Origen)}): cerrada (su proceso ha terminado)");
                    Borrar(Path.Combine(_carpeta, nombre));
                    _archivos.Remove(nombre);
                    continue;
                }
            }
            if (!grupos.TryGetValue(d.Raiz, out var g)) grupos[d.Raiz] = g = [];
            g.Add(d);
        }
        foreach (var clave in _vigilados.Keys.Where(k => !usados.Contains(k)).ToList())
            if (_vigilados.Remove(clave, out var v)) v.Proceso?.Dispose();

        var conversaciones = new List<(long Orden, ConversacionDeAntigravity Conversacion)>();
        var seguimiento = new Dictionary<string, (EstadoSesion, DateTimeOffset)>(StringComparer.Ordinal);
        foreach (var (raiz, g) in grupos)
        {
            var id = "ag-" + raiz;
            var principal = g.FirstOrDefault(d => d.Id == raiz) ?? g.MinBy(d => d.Desde)!;
            var trabajando = g.Where(d => d.Estado == EstadoDeConversacion.Trabajando).ToList();
            var leido = trabajando.Count > 0
                ? (Estado: EstadoSesion.Trabajando, Desde: trabajando.Min(d => d.Desde))
                : (Estado: EstadoSesion.Libre, Desde: g.Max(d => d.Desde));
            var hora = g.Max(d => d.Hora);
            var desde = Instante(Math.Min(leido.Desde, ahora.ToUnixTimeMilliseconds()));
            var hay = _seguimiento.TryGetValue(id, out var antes);
            var (estado, desdeVisto) = ReglasDeEstado.Seguir(hay ? antes : null, leido.Estado, desde, vistoHasta);
            // Libre y sin eventos en mucho rato (no en agy, que cae al cerrarse): se deja de enseñar hasta que vuelva.
            if (estado == EstadoSesion.Libre && principal.Origen != OrigenDeConversacion.Agy && ahora - Instante(hora) > SinActividad) continue;
            if (!hay || antes.Estado != estado)
            {
                // Diagnóstico (sin títulos): cada cambio, con lo que tardó en verse desde que el hook lo escribió.
                var tarde = (ahora - Instante(hora)).TotalMilliseconds;
                Registro.Info("Antigravity", $"{raiz[..Math.Min(8, raiz.Length)]} ({Texto(principal.Origen)}): {(hay ? antes.Estado.ToString() : "nueva")} → {estado} ({tarde:F0} ms tras escribirse)");
            }
            seguimiento[id] = (estado, desdeVisto);
            if (!_orden.TryGetValue(id, out var orden)) _orden[id] = orden = g.Min(d => d.Desde);
            var titulo = principal.Carpeta is { Length: > 0 } c ? Limpio(c) : principal.Origen == OrigenDeConversacion.Agy ? "agy" : "Antigravity";
            conversaciones.Add((orden, new ConversacionDeAntigravity(id, principal.Origen, principal.Anfitrion.Pid, titulo, estado, desdeVisto, g.Count - 1)));
        }
        _seguimiento = seguimiento;
        foreach (var id in _orden.Keys.Where(k => !seguimiento.ContainsKey(k)).ToList()) _orden.Remove(id);
        conversaciones.Sort(static (x, y) => x.Orden != y.Orden ? x.Orden.CompareTo(y.Orden) : string.CompareOrdinal(x.Conversacion.Clave, y.Conversacion.Clave));
        return new FotoDeConversaciones([.. conversaciones.Select(x => x.Conversacion)]);
    }

    // ¿Vive el proceso de esa conversación? Se abre una vez y se espera a que termine.
    private bool Vivo((int Pid, long Inicio) clave)
    {
        if (_vigilados.TryGetValue(clave, out var v)) return !v.Muerto && v.Proceso is not null;
        var proceso = _procesos.Abrir(clave.Pid);
        if (proceso is not null && proceso.Inicio != clave.Inicio)
        {
            proceso.Dispose();
            proceso = null;
        }
        var nuevo = new Vigilado(proceso);
        _vigilados[clave] = nuevo;
        if (proceso is null) return false;
        proceso.AlTerminar(() =>
        {
            nuevo.Muerto = true;
            Pedir(TimeSpan.Zero);
        });
        return true;
    }

    private void BorrarTodo()
    {
        try
        {
            if (!Directory.Exists(_carpeta)) return;
            foreach (var ruta in Directory.EnumerateFiles(_carpeta))
                if (EsNuestro(Path.GetFileName(ruta)) || ruta.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) Borrar(ruta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Antigravity", "No se ha podido vaciar la carpeta de conversaciones: " + ex.GetType().Name);
        }
        _archivos.Clear();
    }

    private static void Borrar(string ruta)
    {
        try { File.Delete(ruta); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>¿Es un <c>&lt;conversationId&gt;.json</c>?</summary>
    internal static bool EsNuestro(string nombre) =>
        nombre.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && FormatoDeConversacion.IdValido(nombre[..^5]);

    private static DateTimeOffset Instante(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(Math.Clamp(ms, 0, 253_402_300_799_999));

    private static string Texto(OrigenDeConversacion origen) => origen switch
    {
        OrigenDeConversacion.App => "app",
        OrigenDeConversacion.Agy => "agy",
        _ => "?",
    };

    // Una línea: sin caracteres de control.
    private static string Limpio(string texto)
    {
        var limpio = new string([.. texto.Where(c => !char.IsControl(c))]).Trim();
        return limpio.Length == 0 ? "Antigravity" : limpio;
    }

    private void PonerVigia()
    {
        lock (_cerrojo)
        {
            if (_vigia is not null || _cerrado) return;
            try
            {
                // Sin filtro: el hook escribe un .tmp y lo renombra a .json, y el aviso de ese renombrado es el que cuenta.
                var vigia = new FileSystemWatcher(_carpeta)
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
                    Registro.Aviso("Antigravity", "El aviso de cambios de las conversaciones ha fallado (" + e.GetException().GetType().Name + "): se lista entera");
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
                Registro.Info("Antigravity", "Vigilando las conversaciones de Antigravity");
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
            {
                Registro.Aviso("Antigravity", "No se pueden vigilar las conversaciones (" + ex.GetType().Name + "): queda el sondeo");
            }
        }
    }

    private void AlCambiar(object sender, FileSystemEventArgs e) => Sucio(e.Name);

    private void Sucio(string? nombre)
    {
        if (nombre is null || !EsNuestro(nombre)) return;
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
                    Registro.Error("Antigravity", "La vuelta ha fallado", ex);
                    lock (_cerrojo) _repasar = true;
                }
            }
            while (Volatile.Read(ref _otraVez) == 1 && !_cerrado);
        }
        finally
        {
            Volatile.Write(ref _ocupada, 0);
        }
        // El respaldo: lista la carpeta y deja de enseñar lo que lleva mucho sin actividad.
        Pedir(_panelVisible ? RespaldoConPanel : RespaldoSinPanel, repasar: true);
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
