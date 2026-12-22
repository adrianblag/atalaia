using System.Collections.Immutable;
using Atalaia.Abrir;
using Atalaia.Ajustes;
using Atalaia.Comun;
using Atalaia.Conversaciones;
using Atalaia.Cuota;
using Atalaia.Estado;
using Atalaia.Procesos;
using Atalaia.Sesiones;

namespace Atalaia.Cuentas;

/// <summary>
/// La fuente de estado real: las cuentas del equipo, cada una con el estado de su app, con nombre, orden, ocultas y
/// habitación según los ajustes, sus sesiones de Claude Code (<see cref="PonerSesiones"/>), las conversaciones de Antigravity
/// (<see cref="PonerConversaciones"/>, con <see cref="PonerComplemento"/>) y su uso (<see cref="PonerUso"/>).
/// <list type="bullet">
/// <item>Sondea los procesos con un temporizador del grupo de hilos: cada 2 s con el panel a la vista y cada 10 s sin él
/// (<see cref="PanelVisible"/>); al mostrarse el panel, al momento; tras abrir una app, unas veces seguidas
/// (<see cref="SondearPronto"/>), para que se vea el cambio enseguida.</item>
/// <item>Vuelve a buscar cuentas cada minuto, al mostrarse el panel y, si aparece en marcha un perfil que no conoce, a
/// los pocos segundos.</item>
/// <item>A las cuentas nuevas les guarda sus ajustes (su sitio y su habitación por defecto).</item>
/// <item>En reposo no calcula nada: el estado solo se rehace si cambia su clave (las apps en marcha con sus ventanas,
/// las cuentas descubiertas o los ajustes de las cuentas), y solo se avisa si sale otro. La app vive en la bandeja:
/// un sondeo en reposo no deja basura (ver el informe de cuentas).</item>
/// <item><see cref="FuenteDeEstado.Cambio"/> y <see cref="FichasCambiadas"/> llegan en el hilo de la interfaz.</item>
/// </list>
/// </summary>
public sealed class FuenteDeCuentas : FuenteDeEstado
{
    public static readonly TimeSpan IntervaloConPanel = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan IntervaloSinPanel = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan IntervaloDeBusqueda = TimeSpan.FromMinutes(1);

    /// <summary>Si hay en marcha un perfil que no está entre las cuentas (recién creado), se busca otra vez pasado este rato.</summary>
    public static readonly TimeSpan EsperaConDesconocidos = TimeSpan.FromSeconds(5);

    // Tras abrir una app: tres sondeos seguidos, a los 0,5 s, 1,5 s y 4 s (Electron tarda en enseñar su ventana).
    private static readonly TimeSpan[] Rafaga = [TimeSpan.FromMilliseconds(2500), TimeSpan.FromMilliseconds(1000), TimeSpan.FromMilliseconds(500)];

    private readonly SynchronizationContext _hiloInterfaz;
    private readonly AlmacenDeAjustes _ajustes;
    private readonly Func<string, ImmutableArray<string>> _habitacionesDe;
    private readonly RutasDeClaude _rutas;
    private readonly IDescubridorDeCuentas _descubridor;
    private readonly Func<FotoDeProcesos> _mirar;
    private readonly LectorDeProcesos? _lector;
    private readonly TimeProvider _reloj;
    private readonly Lock _cerrojo = new();
    private readonly Timer _temporizador;

    private ImmutableArray<CuentaDescubierta> _descubiertas = [];
    private AppsDelEquipo? _apps;
    private AppsDelEquipo? _claveApps;
    private ImmutableArray<CuentaDescubierta> _conAjustes;
    private FotoDeProcesos _foto = FotoDeProcesos.Vacia;
    // La clave del último cálculo. Son los mismos arrays mientras nada cambia: el lector y la búsqueda devuelven el de
    // antes si el contenido es igual, y los ajustes solo cambian de lista si cambia una cuenta.
    private ImmutableArray<ProcesoDeApp> _claveProcesos;
    private ImmutableArray<CuentaDescubierta> _claveCuentas;
    private ImmutableArray<AjustesDeCuenta> _claveAjustes;
    private FotoDeSesiones _sesiones = FotoDeSesiones.Vacia;
    private FotoDeSesiones? _claveSesiones;
    private FotoDeUso _uso = FotoDeUso.Vacia;
    private FotoDeUso? _claveUso;
    private FotoDeConversaciones _conversaciones = FotoDeConversaciones.Vacia;
    private FotoDeConversaciones? _claveConversaciones;
    private EstadoDelComplemento _complemento = EstadoDelComplemento.NoAplica;
    private EstadoDelComplemento _claveComplemento = EstadoDelComplemento.NoAplica;
    private bool _calculado;
    private bool _hayDesconocidos;
    private Instantanea _publicada = Instantanea.Vacia;
    private ImmutableArray<FichaDeCuenta> _fichas = [];
    private ImmutableArray<FichaDeCuenta> _fichasEnInterfaz = [];
    private ImmutableDictionary<string, EstadoApp> _estados = ImmutableDictionary<string, EstadoApp>.Empty;
    private DateTimeOffset _ultimaBusqueda = DateTimeOffset.MinValue;
    private bool _buscarYa = true;
    private volatile bool _panelVisible;
    private volatile bool _iniciada;
    private volatile bool _cerrada;
    private int _ocupada;
    private int _otraVez;
    private int _rafaga;
    private readonly HashSet<string> _escribiendo = new(StringComparer.Ordinal);
    private long _sondeos;
    private double _msEnSondeos;

    /// <param name="hiloInterfaz">El contexto del Dispatcher: ahí llegan los avisos.</param>
    /// <param name="ajustes">Los ajustes guardados (nombre, orden, ocultas, habitación).</param>
    /// <param name="habitacionesDe">Las habitaciones de un ocupante, en orden ordinal (<c>Contrato.HabitacionesDe</c>).</param>
    /// <param name="rutas">Dónde están los perfiles de Claude; por defecto, los del usuario.</param>
    /// <param name="descubridor">De dónde salen las cuentas (pruebas: un doble).</param>
    /// <param name="mirar">Cómo se miran los procesos (pruebas: un doble); por defecto, un <see cref="LectorDeProcesos"/>.</param>
    public FuenteDeCuentas(SynchronizationContext hiloInterfaz, AlmacenDeAjustes ajustes, Func<string, ImmutableArray<string>> habitacionesDe,
        RutasDeClaude? rutas = null, IDescubridorDeCuentas? descubridor = null, Func<FotoDeProcesos>? mirar = null, TimeProvider? reloj = null)
        : base(Instantanea.Vacia, hiloInterfaz)
    {
        _hiloInterfaz = hiloInterfaz;
        _ajustes = ajustes;
        _habitacionesDe = habitacionesDe;
        _rutas = rutas ?? RutasDeClaude.DelUsuario;
        _descubridor = descubridor ?? new DescubridorDeCuentas(_rutas);
        if (mirar is null)
        {
            _lector = new LectorDeProcesos();
            mirar = _lector.Mirar;
        }
        _mirar = mirar;
        _reloj = reloj ?? TimeProvider.System;
        _ajustes.Cambio += AlCambiarAjustes;
        // Sin el contexto de ejecución de quien la crea: el temporizador vive lo que la app y no debe arrastrar nada.
        var suprimir = !ExecutionContext.IsFlowSuppressed();
        var flujo = suprimir ? ExecutionContext.SuppressFlow() : default;
        try
        {
            _temporizador = new Timer(static fuente => ((FuenteDeCuentas)fuente!).AlTocar(), this, Timeout.Infinite, Timeout.Infinite);
        }
        finally
        {
            if (suprimir) flujo.Undo();
        }
    }

    /// <summary>
    /// Todas las cuentas descubiertas, también las ocultas, en el orden del panel y con sus ajustes (para Ajustes ›
    /// Cuentas). Se lee en el hilo de la interfaz, que es donde cambia.
    /// </summary>
    public ImmutableArray<FichaDeCuenta> Fichas => _fichasEnInterfaz;

    /// <summary>Han cambiado las <see cref="Fichas"/>. Llega en el hilo de la interfaz.</summary>
    public event EventHandler? FichasCambiadas;

    /// <summary>
    /// Las fichas tras el primer sondeo de procesos, una vez: ya se sabe qué está abierto (para <c>--inicio</c>). Llega en
    /// el hilo de la interfaz.
    /// </summary>
    public event EventHandler<ImmutableArray<FichaDeCuenta>>? PrimeraFoto;

    /// <summary>
    /// Han cambiado las cuentas del equipo (también las ocultas), o la cuenta de algún perfil. Llega en un hilo del grupo,
    /// con las de ahora (para quien lee el uso).
    /// </summary>
    public event EventHandler<ImmutableArray<CuentaDescubierta>>? CuentasCambiadas;

    /// <summary>Las cuentas del equipo de la última búsqueda (también las ocultas).</summary>
    public ImmutableArray<CuentaDescubierta> Descubiertas
    {
        get { lock (_cerrojo) return _descubiertas; }
    }

    /// <summary>Con el panel a la vista se sondea cada 2 s; sin él, cada 10 s. Al mostrarse, se sondea al momento.</summary>
    public bool PanelVisible
    {
        get => _panelVisible;
        set
        {
            if (_panelVisible == value) return;
            _panelVisible = value;
            if (value)
            {
                // Al abrir el panel, también se buscan cuentas nuevas: es cuando el usuario mira.
                lock (_cerrojo) _buscarYa = true;
                SondearYa();
            }
        }
    }

    /// <summary>Lo último que se vio de los procesos (para diagnóstico y pruebas).</summary>
    public FotoDeProcesos UltimaFoto
    {
        get { lock (_cerrojo) return _foto; }
    }

    /// <summary>Cuántas veces se ha rehecho el estado (para el registro y las pruebas): en reposo no sube.</summary>
    internal int Calculos { get; private set; }

    /// <summary>Empieza a sondear (el primer sondeo, ya). Una vez.</summary>
    public void Iniciar()
    {
        lock (_cerrojo)
        {
            if (_iniciada || _cerrada) return;
            _iniciada = true;
        }
        Programar(TimeSpan.Zero);
    }

    /// <summary>Sondea ya, sin esperar al siguiente turno (si ya se ha iniciado).</summary>
    public void SondearYa()
    {
        if (!_iniciada) return;
        Volatile.Write(ref _otraVez, 1);
        Programar(TimeSpan.Zero);
    }

    /// <summary>Tras abrir una app: unos sondeos seguidos, para que el panel y el icono vean el cambio enseguida.</summary>
    public void SondearPronto()
    {
        Volatile.Write(ref _rafaga, Rafaga.Length);
        SondearYa();
    }

    /// <summary>Busca las cuentas otra vez ya (un perfil recién creado o escrito), sin esperar al minuto.</summary>
    public void BuscarYa()
    {
        lock (_cerrojo) _buscarYa = true;
        SondearYa();
    }

    /// <summary>
    /// El proceso principal de la app de una cuenta de Claude en la última foto (el que tiene ventana a la vista, si hay
    /// varios), o null si está cerrada.
    /// </summary>
    public ProcesoDeApp? ProcesoPrincipal(string id)
    {
        lock (_cerrojo)
        {
            return _foto.Procesos
                .Where(p => p.Tipo == TipoDeProceso.ClaudeApp && _rutas.IdDeCarpetaDeDatos(p.DirectorioDeDatos) == id)
                .OrderByDescending(p => p.ConVentana).ThenBy(p => p.Inicio)
                .FirstOrDefault();
        }
    }

    /// <summary>Qué abrir para una cuenta (ver <see cref="EstadoDeCuentas.Destino"/>). Null si no existe.</summary>
    public DestinoDeApertura? Destino(string id)
    {
        lock (_cerrojo) return EstadoDeCuentas.Destino(id, _descubiertas, _foto, _rutas);
    }

    /// <summary>
    /// Las sesiones de Claude Code de ahora (el vigilante del registro avisa en cuanto cambian): se reparten por cuenta y
    /// el estado se rehace al momento. Desde cualquier hilo.
    /// </summary>
    public void PonerSesiones(FotoDeSesiones sesiones)
    {
        lock (_cerrojo) _sesiones = sesiones;
        Recalcular();
    }

    /// <summary>
    /// Las conversaciones de Antigravity de ahora (el vigilante de la carpeta del hook avisa en cuanto cambian): van a la
    /// cuenta de Google y el estado se rehace al momento. Desde cualquier hilo.
    /// </summary>
    public void PonerConversaciones(FotoDeConversaciones conversaciones)
    {
        lock (_cerrojo) _conversaciones = conversaciones;
        Recalcular();
    }

    /// <summary>Si está el complemento de Antigravity (la tarjeta de Google y su fila de Ajustes lo enseñan). Desde cualquier hilo.</summary>
    public void PonerComplemento(EstadoDelComplemento complemento)
    {
        lock (_cerrojo) _complemento = complemento;
        Recalcular();
    }

    /// <summary>El uso de cada cuenta (el vigilante del uso avisa cuando cambia): el estado se rehace al momento. Desde cualquier hilo.</summary>
    public void PonerUso(FotoDeUso uso)
    {
        lock (_cerrojo) _uso = uso;
        Recalcular();
    }

    /// <summary>Un sondeo: cuentas (si toca), procesos, ajustes que falten y estado (si cambia la clave). El temporizador lo llama; las pruebas, también.</summary>
    internal void Sondear()
    {
        var ahora = _reloj.GetUtcNow();
        bool buscar;
        lock (_cerrojo)
        {
            var desde = ahora - _ultimaBusqueda;
            buscar = _buscarYa || desde >= IntervaloDeBusqueda || (_hayDesconocidos && desde >= EsperaConDesconocidos);
        }
        if (buscar) Buscar(ahora);

        var foto = _mirar();
        ImmutableArray<CuentaDescubierta> nuevas = default;
        bool primera;
        lock (_cerrojo)
        {
            _foto = foto;
            _sondeos++;
            primera = _sondeos == 1;
            _msEnSondeos += foto.Coste.Total.TotalMilliseconds;
            if (_sondeos == 1 || _sondeos % 360 == 0)
                Registro.Info("Cuentas", $"Sondeo de procesos: {foto.Coste.Total.TotalMilliseconds:F1} ms ({foto.Coste.Candidatos} candidatos, {foto.Coste.Nuevos} leídos); media {_msEnSondeos / _sondeos:F1} ms en {_sondeos}; estado rehecho {Calculos} veces");
            if (_descubiertas != _conAjustes) nuevas = _conAjustes = _descubiertas;
        }
        // Las cuentas nuevas reciben sus ajustes (sitio y habitación) antes de calcular el estado: así no salen un
        // momento en otra habitación. Solo hace falta mirarlo cuando cambian las cuentas.
        if (!nuevas.IsDefault) IncluirAjustesDe(nuevas);

        Recalcular();
        if (!primera || PrimeraFoto is null) return;
        ImmutableArray<FichaDeCuenta> fichas;
        lock (_cerrojo) fichas = _fichas;
        _hiloInterfaz.Post(static e =>
        {
            var (fuente, fichas) = ((FuenteDeCuentas, ImmutableArray<FichaDeCuenta>))e!;
            fuente.PrimeraFoto?.Invoke(fuente, fichas);
        }, (this, fichas));
    }

    protected override void Cerrar()
    {
        _cerrada = true;
        _ajustes.Cambio -= AlCambiarAjustes;
        // Espera al sondeo en curso (como mucho 2 s) antes de soltar el lector que usa.
        try { _temporizador.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(2)); }
        catch (AggregateException) { }
        _lector?.Dispose();
    }

    private void AlCambiarAjustes(object? sender, CambioDeAjustes e) => Recalcular();

    // Las cuentas del equipo. Si son las mismas que antes se queda el array de antes, para que la clave no cambie.
    private void Buscar(DateTimeOffset ahora)
    {
        var (descubiertas, apps) = _descubridor.Descubrir();
        var cambian = false;
        lock (_cerrojo)
        {
            if (apps != _apps) Registro.Info("Cuentas", $"Apps en el equipo: Claude {apps.Claude}, Antigravity {(apps.Antigravity ? "sí" : "no")}, Gemini {(apps.Gemini ? "sí" : "no")}");
            _apps = apps;
            if (!descubiertas.SequenceEqual(_descubiertas))
            {
                if (!descubiertas.Select(d => d.Id).SequenceEqual(_descubiertas.Select(d => d.Id)))
                    Registro.Info("Cuentas", $"Cuentas en el equipo: {descubiertas.Count(d => d.App == AppDeCuenta.Claude)} de Claude y {descubiertas.Count(d => d.App == AppDeCuenta.Antigravity)} de Google");
                _descubiertas = descubiertas;
                cambian = true;
            }
            _ultimaBusqueda = ahora;
            _buscarYa = false;
        }
        if (cambian) CuentasCambiadas?.Invoke(this, descubiertas);
    }

    // El segundo plano pedido con la instancia abierta se escribe en cuanto está cerrada (la app lee
    // su config al arrancar y la reescribe entera). Si el perfil ya lo tiene, solo se olvida lo pendiente. Fuera del
    // cerrojo y del hilo de la interfaz; una escritura a la vez por cuenta. Llamado con el cerrojo cogido.
    private void EscribirPendientes(ImmutableDictionary<string, EstadoApp> estados)
    {
        // Sin una foto de procesos todas parecen cerradas: nada hasta el primer sondeo.
        if (_sondeos == 0) return;
        foreach (var d in _descubiertas)
        {
            if (d.App != AppDeCuenta.Claude || d.Carpeta is not { } carpeta || _ajustes.Actuales.De(d.Id)?.SegundoPlano is not { } pedido) continue;
            if (estados.ContainsKey(d.Id) || !_escribiendo.Add(d.Id)) continue;
            var id = d.Id;
            var yaEsta = d.SegundoPlano == pedido;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var r = yaEsta ? EscrituraDeConfig.YaEstaba : ConfigDePerfil.EscribirSegundoPlano(carpeta, pedido);
                    Registro.Info("Cuentas", $"{id}: segundo plano {(pedido ? "encendido" : "apagado")} al cerrarse ({r})");
                    // Hecho, o imposible (un archivo que la app no aceptaría): se olvida. Un fallo pasajero se reintenta.
                    if (r != EscrituraDeConfig.Fallo)
                        _ajustes.Cambiar(a => a.De(id)?.SegundoPlano == pedido ? a.ConSegundoPlano(id, null) : a);
                    if (r == EscrituraDeConfig.Escrito) BuscarYa();
                }
                finally
                {
                    lock (_cerrojo) _escribiendo.Remove(id);
                }
            });
        }
    }

    private void IncluirAjustesDe(ImmutableArray<CuentaDescubierta> cuentas)
    {
        if (!EstadoDeCuentas.AjustesQueFaltan(cuentas, _ajustes.Actuales, _habitacionesDe).IsEmpty)
            _ajustes.Cambiar(a => a.Incluir(EstadoDeCuentas.AjustesQueFaltan(cuentas, a, _habitacionesDe)));
    }

    // Lo descubierto, la última foto y los ajustes de ahora → estado y fichas. Si la clave es la de antes, nada; si no,
    // se rehace y se avisa solo de lo que sale distinto, en orden.
    private void Recalcular()
    {
        lock (_cerrojo)
        {
            var porCuenta = _ajustes.Actuales.PorCuenta;
            if (_calculado && _foto.Procesos == _claveProcesos && _descubiertas == _claveCuentas && porCuenta == _claveAjustes
                && ReferenceEquals(_sesiones, _claveSesiones) && ReferenceEquals(_uso, _claveUso)
                && ReferenceEquals(_conversaciones, _claveConversaciones) && _complemento == _claveComplemento && _apps == _claveApps) return;
            _calculado = true;
            _claveProcesos = _foto.Procesos;
            _claveCuentas = _descubiertas;
            _claveAjustes = porCuenta;
            _claveSesiones = _sesiones;
            _claveUso = _uso;
            _claveConversaciones = _conversaciones;
            _claveComplemento = _complemento;
            _claveApps = _apps;
            Calculos++;

            _hayDesconocidos = HayDesconocidos();
            var estados = EstadoDeCuentas.EstadosDeApp(_foto, _rutas);
            var repartidas = EstadoDeCuentas.Repartir(_sesiones, _descubiertas, _rutas, _conversaciones);
            var (estado, fichas) = EstadoDeCuentas.Construir(_descubiertas, estados, _ajustes.Actuales, _habitacionesDe, repartidas, _uso, _complemento, _apps);
            foreach (var d in _descubiertas)
            {
                var antes = _estados.GetValueOrDefault(d.Id, EstadoApp.Cerrada);
                var ahora = estados.GetValueOrDefault(d.Id, EstadoApp.Cerrada);
                if (antes != ahora && _sondeos > 1) Registro.Info("Cuentas", $"{d.Id}: {antes} → {ahora}");
            }
            _estados = estados;
            EscribirPendientes(estados);
            if (!EstadoDeCuentas.Iguales(estado, _publicada))
            {
                _publicada = estado;
                Publicar(estado);
            }
            if (!fichas.SequenceEqual(_fichas))
            {
                _fichas = fichas;
                _hiloInterfaz.Post(static e =>
                {
                    var (fuente, fichas) = ((FuenteDeCuentas, ImmutableArray<FichaDeCuenta>))e!;
                    fuente._fichasEnInterfaz = fichas;
                    fuente.FichasCambiadas?.Invoke(fuente, EventArgs.Empty);
                }, (this, fichas));
            }
        }
    }

    // ¿Hay en marcha algún perfil de Claude que no está entre las cuentas, o que está sin estrenar (lo acaban de abrir por
    // primera vez y su carpeta saldrá enseguida)? Entonces se busca otra vez pronto.
    private bool HayDesconocidos()
    {
        foreach (var p in _foto.Procesos)
        {
            if (p.Tipo != TipoDeProceso.ClaudeApp || _rutas.IdDeCarpetaDeDatos(p.DirectorioDeDatos) is not { } id) continue;
            var conocida = false;
            foreach (var d in _descubiertas)
            {
                if (d.Id != id) continue;
                conocida = !d.SinEstrenar;
                break;
            }
            if (!conocida) return true;
        }
        return false;
    }

    // El temporizador: un sondeo cada vez y, al acabar, el siguiente turno. Sin tareas ni esperas: en reposo no reserva
    // nada. Si alguien pide un sondeo mientras hay uno en marcha, se hace otro al acabar.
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
                    Sondear();
                }
                catch (Exception ex)
                {
                    // Un fallo raro (un perfil a medio borrar, un proceso que muere al leerlo) no para la vigilancia.
                    Registro.Error("Cuentas", "El sondeo ha fallado", ex);
                }
            }
            while (Volatile.Read(ref _otraVez) == 1 && !_cerrada);
            Programar(SiguienteEspera());
        }
        finally
        {
            Volatile.Write(ref _ocupada, 0);
        }
        // Lo pidieron justo después de la última vuelta: que no espere al turno.
        if (Volatile.Read(ref _otraVez) == 1) Programar(TimeSpan.Zero);
    }

    private TimeSpan SiguienteEspera()
    {
        var rafaga = Volatile.Read(ref _rafaga);
        if (rafaga <= 0) return _panelVisible ? IntervaloConPanel : IntervaloSinPanel;
        Interlocked.CompareExchange(ref _rafaga, rafaga - 1, rafaga);
        return Rafaga[Math.Min(rafaga, Rafaga.Length) - 1];
    }

    private void Programar(TimeSpan espera)
    {
        if (_cerrada) return;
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
