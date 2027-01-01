using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Diorama;

namespace Atalaia.Motor;

/// <summary>
/// Algo que el reloj único anima: una sala, la miniatura de la mascota o el icono de la bandeja. Dice cuándo cambia su imagen y se
/// repinta cuando le toca. Todo en el hilo de la interfaz.
/// </summary>
public interface IParticipanteDelReloj
{
    /// <summary>Si está a la vista. Lo que no se ve no se anima: el reloj no lo cuenta ni lo repinta.</summary>
    bool Visible { get; }

    /// <summary>Si su imagen depende del cielo de la hora (una sala sin cielo fijo). Solo entonces se sondea el cielo.</summary>
    bool SigueAlCielo { get; }

    /// <summary>Próximo instante (ms del reloj) en que cambia su imagen; <see cref="double.PositiveInfinity"/> si no cambia.</summary>
    double ProximoCambio { get; }

    /// <summary>Le toca: se repinta para el instante <paramref name="t"/> (ms del reloj) y recalcula <see cref="ProximoCambio"/>.</summary>
    void Avanzar(double t);
}

/// <summary>
/// El reloj único del panel y del icono (ESQUEMA §6 y §10; plan, «Diorama en WPF»). Un solo temporizador, programado
/// al próximo cambio de lo que está a la vista; si nada visible va a cambiar, no hay temporizador. El cielo solo se
/// sondea con alguna sala a la vista que lo siga. Respeta la opción de animaciones: sin movimiento, cada pose muestra
/// su <c>still</c> y solo quedan los cambios de estado (los <c>then</c>) y del cielo.
/// </summary>
/// <remarks>
/// El tiempo <c>t</c> del motor son milisegundos desde que se creó el reloj (en la página, <c>performance.now()</c>);
/// los instantes del estado (<see cref="Estado.Sesion.Desde"/>) se pasan a ese reloj con <see cref="Instante"/>.
/// </remarks>
public sealed class RelojUnico : IDisposable
{
    // El temporizador de WPF despierta con la resolución del sistema (unos 15,6 ms) y a veces un poco antes de la
    // hora: lo que cambia dentro de este margen se pinta ya, con su propio instante.
    internal const double Margen = 8;

    // Red contra los cambios de hora que no avisan: con una sala a la vista que siga el cielo, se reevalúa al menos
    // cada 15 minutos aunque el próximo cambio calculado quede más lejos.
    internal const double CieloComoMucho = 15 * 60_000;

    private readonly HorarioDelCielo _horario;
    private readonly IOpcionDeAnimaciones _opcion;
    private readonly IAjustesDeWindows? _windows;
    private readonly TimeProvider _tiempo;
    private readonly IProgramador _programador;
    private readonly long _inicio;
    private readonly DateTimeOffset _inicioUtc;
    private IParticipanteDelReloj[] _participantes = [];
    private bool _conMovimiento;
    private Cielo _cielo;
    private double _cieloEvaluado = double.NegativeInfinity;
    private double _cieloHasta = double.NegativeInfinity;
    private double _programadoPara = double.PositiveInfinity;
    private bool _desechado;

    /// <summary>El reloj de la app, sobre el <see cref="Dispatcher"/> del hilo que lo crea (el de la interfaz).</summary>
    public RelojUnico(Contrato contrato, IOpcionDeAnimaciones opcion, IAjustesDeWindows? windows = null, TimeProvider? tiempo = null)
        : this(contrato.HorarioCielo, opcion, windows, tiempo ?? TimeProvider.System, null)
    {
    }

    internal RelojUnico(HorarioDelCielo horario, IOpcionDeAnimaciones opcion, IAjustesDeWindows? windows, TimeProvider tiempo,
        Func<Action, IProgramador>? crearProgramador)
    {
        _horario = horario;
        _opcion = opcion;
        _windows = windows;
        _tiempo = tiempo;
        _inicio = tiempo.GetTimestamp();
        _inicioUtc = tiempo.GetUtcNow();
        _programador = (crearProgramador ?? (alVencer => new ProgramadorWpf(Dispatcher.CurrentDispatcher, alVencer)))(Tic);
        _conMovimiento = CalcularMovimiento();
        _opcion.Cambio += AlCambiarMovimiento;
        if (_windows is not null)
        {
            _windows.AnimacionesCambiadas += AlCambiarMovimiento;
            _windows.HoraCambiada += AlCambiarHora;
        }
    }

    /// <summary>El instante actual del motor: milisegundos desde que se creó el reloj.</summary>
    public double Ahora => _tiempo.GetElapsedTime(_inicio).TotalMilliseconds;

    /// <summary>Un instante del estado (por ejemplo, <see cref="Estado.Sesion.Desde"/>) en milisegundos del reloj; antes del arranque, negativo.</summary>
    public double Instante(DateTimeOffset momento) => (momento - _inicioUtc).TotalMilliseconds;

    /// <summary>
    /// Si hay movimiento: con <see cref="ModoAnimaciones.Siempre"/>, sí; con <see cref="ModoAnimaciones.Nunca"/>, no;
    /// con <see cref="ModoAnimaciones.ComoWindows"/>, lo que diga Windows.
    /// </summary>
    public bool ConMovimiento => _conMovimiento;

    /// <summary>Cuántas veces ha vencido el temporizador desde que nació (diagnóstico: en reposo no debería subir).</summary>
    public long Disparos { get; private set; }

    /// <summary>El cielo de ahora. Se recalcula al leerlo si ha llegado su próximo cambio (o si hace 15 min que no se mira).</summary>
    public Cielo Cielo
    {
        get
        {
            var t = Ahora;
            if (t >= _cieloHasta || t - _cieloEvaluado >= CieloComoMucho) EvaluarCielo(t);
            return _cielo;
        }
    }

    /// <summary>Cambió <see cref="ConMovimiento"/>. El reloj ya ha repintado lo que está a la vista.</summary>
    public event EventHandler? MovimientoCambiado;

    /// <summary>Da de alta algo que animar. Al desecharlo, se da de baja.</summary>
    public IDisposable Registrar(IParticipanteDelReloj participante)
    {
        ObjectDisposedException.ThrowIf(_desechado, this);
        _participantes = [.. _participantes, participante];
        Reprogramar();
        return new Baja(this, participante);
    }

    /// <summary>
    /// Vuelve a programar el temporizador. Lo llama un participante cuando cambia su <see cref="IParticipanteDelReloj.ProximoCambio"/>
    /// o su <see cref="IParticipanteDelReloj.Visible"/> fuera de <see cref="IParticipanteDelReloj.Avanzar"/>.
    /// </summary>
    public void Reprogramar()
    {
        if (_desechado) return;
        var proximo = double.PositiveInfinity;
        var conCielo = false;
        foreach (var p in _participantes)
        {
            if (!p.Visible) continue;
            if (p.ProximoCambio < proximo) proximo = p.ProximoCambio;
            conCielo |= p.SigueAlCielo;
        }
        if (conCielo)
        {
            // Sin evaluar aún (nadie ha pintado con él): se evalúa aquí en vez de pedir un disparo inmediato.
            if (double.IsNegativeInfinity(_cieloEvaluado)) EvaluarCielo(Ahora);
            proximo = Math.Min(proximo, Math.Min(_cieloHasta, _cieloEvaluado + CieloComoMucho));
        }

        if (double.IsPositiveInfinity(proximo))
        {
            if (!double.IsPositiveInfinity(_programadoPara)) _programador.Cancelar();
            _programadoPara = double.PositiveInfinity;
            return;
        }
        if (proximo == _programadoPara) return;
        _programadoPara = proximo;
        _programador.Programar(TimeSpan.FromMilliseconds(Math.Max(0, proximo - Ahora)));
    }

    public void Dispose()
    {
        if (_desechado) return;
        _desechado = true;
        _opcion.Cambio -= AlCambiarMovimiento;
        if (_windows is not null)
        {
            _windows.AnimacionesCambiadas -= AlCambiarMovimiento;
            _windows.HoraCambiada -= AlCambiarHora;
        }
        _programador.Cancelar();
        _participantes = [];
    }

    private void Tic()
    {
        Disparos++;
        _programadoPara = double.PositiveInfinity;
        if (_desechado) return;
        var t = Ahora;
        var participantes = _participantes;
        var conCielo = false;
        foreach (var p in participantes) conCielo |= p.Visible && p.SigueAlCielo;

        var cieloCambia = false;
        if (conCielo && (t + Margen >= _cieloHasta || t - _cieloEvaluado >= CieloComoMucho))
        {
            var antes = _cielo;
            EvaluarCielo(t);
            cieloCambia = _cielo != antes;
        }
        foreach (var p in participantes)
        {
            if (!p.Visible) continue;
            var sig = p.ProximoCambio;
            if (sig <= t + Margen) p.Avanzar(Math.Max(t, sig));
            else if (cieloCambia && p.SigueAlCielo) p.Avanzar(t);
        }
        Reprogramar();
    }

    private void EvaluarCielo(double t)
    {
        var ahora = _tiempo.GetUtcNow();
        var zona = _tiempo.LocalTimeZone;
        _cielo = ReglaDelCielo.En(_horario, ahora, zona);
        _cieloEvaluado = t;
        _cieloHasta = ReglaDelCielo.ProximoCambio(_horario, ahora, zona) is { } cambio
            ? t + (cambio - ahora).TotalMilliseconds
            : double.PositiveInfinity;
    }

    private bool CalcularMovimiento() => _opcion.Modo switch
    {
        ModoAnimaciones.Siempre => true,
        ModoAnimaciones.Nunca => false,
        _ => _windows?.AnimacionesEncendidas ?? true,
    };

    private void AlCambiarMovimiento(object? sender, EventArgs e)
    {
        if (_desechado) return;
        var antes = _conMovimiento;
        _conMovimiento = CalcularMovimiento();
        if (antes == _conMovimiento) return;
        // Se repinta lo que se ve (lo demás, al volver a verse) y se reprograma: sin movimiento, solo quedan los «then».
        var t = Ahora;
        foreach (var p in _participantes)
            if (p.Visible) p.Avanzar(t);
        Reprogramar();
        MovimientoCambiado?.Invoke(this, EventArgs.Empty);
    }

    private void AlCambiarHora(object? sender, EventArgs e)
    {
        if (_desechado) return;
        // La zona puede haber cambiado: .NET la guarda en caché. El cielo se recalcula al próximo vistazo.
        TimeZoneInfo.ClearCachedData();
        var antes = _cielo;
        var t = Ahora;
        EvaluarCielo(t);
        if (_cielo != antes)
            foreach (var p in _participantes)
                if (p.Visible && p.SigueAlCielo) p.Avanzar(t);
        Reprogramar();
    }

    private void DarDeBaja(IParticipanteDelReloj participante)
    {
        var i = Array.IndexOf(_participantes, participante);
        if (i < 0) return;
        _participantes = [.. _participantes.AsSpan(0, i), .. _participantes.AsSpan(i + 1)];
        Reprogramar();
    }

    private sealed class Baja(RelojUnico reloj, IParticipanteDelReloj participante) : IDisposable
    {
        private RelojUnico? _reloj = reloj;

        public void Dispose()
        {
            _reloj?.DarDeBaja(participante);
            _reloj = null;
        }
    }
}

/// <summary>El temporizador de una sola vez que usa el reloj (en las pruebas, uno falso).</summary>
internal interface IProgramador
{
    void Programar(TimeSpan espera);

    void Cancelar();
}

/// <summary>Un <see cref="DispatcherTimer"/> de un disparo, con prioridad de pintado.</summary>
internal sealed class ProgramadorWpf : IProgramador
{
    private readonly DispatcherTimer _temporizador;
    private readonly Action _alVencer;

    public ProgramadorWpf(Dispatcher dispatcher, Action alVencer)
    {
        _alVencer = alVencer;
        _temporizador = new DispatcherTimer(DispatcherPriority.Render, dispatcher);
        _temporizador.Tick += AlVencer;
    }

    public void Programar(TimeSpan espera)
    {
        _temporizador.Stop();
        _temporizador.Interval = espera;
        _temporizador.Start();
    }

    public void Cancelar() => _temporizador.Stop();

    private void AlVencer(object? sender, EventArgs e)
    {
        _temporizador.Stop();
        _alVencer();
    }
}
