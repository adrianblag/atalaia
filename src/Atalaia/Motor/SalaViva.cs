using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Mascotas;

namespace Atalaia.Motor;

/// <summary>
/// Una habitación viva (ESQUEMA §9): un búfer de 56 × 36 que solo se recompone cuando cambia alguna capa (estado,
/// tema, cielo o un «then») y se repinta cuando cambia algún fotograma. Sigue el tema del motor y el cielo de la hora,
/// salvo que se fijen al crearla.
/// </summary>
internal sealed class SalaViva : LienzoVivo, ISalaViva
{
    private readonly Escena _escena = new();
    private readonly Tema? _temaFijo;
    private readonly Cielo? _cieloFijo;
    private string _sala;
    private bool _dependeDelCielo;
    private EstadoDeSala _estado = new(EstadoSala.Activa, []);
    private bool _recomponer = true;

    public SalaViva(MotorDelDiorama motor, string sala, double escala, int? p, Tema? tema, Cielo? cielo)
        : base(motor, Tamano(motor, sala).Ancho, Tamano(motor, sala).Alto, escala, p)
    {
        _sala = sala;
        _temaFijo = tema;
        _cieloFijo = cielo;
        _dependeDelCielo = motor.DependeDelCielo(sala);
        Repintar();
    }

    public string Sala => _sala;

    public EstadoDeSala Estado => _estado;

    public override bool SigueAlCielo => _cieloFijo is null && _dependeDelCielo;

    public void Cambiar(Cuenta cuenta)
    {
        // Si la habitación guardada ya no está en el contrato, la primera de su ocupante (ESQUEMA §2 y §8).
        var sala = Motor.Contrato.Habitaciones.ContainsKey(cuenta.Sala) ? cuenta.Sala : Motor.Contrato.HabitacionesDe(cuenta.App.Ocupante())[0];
        CambiarSala(sala);
        Cambiar(EstadoDeSala.De(cuenta, Motor.Reloj.Instante));
    }

    public void Cambiar(EstadoDeSala estado)
    {
        if (estado.Equals(_estado)) return;
        _estado = estado;
        _recomponer = true;
        Repintar();
    }

    /// <summary>Cambia de habitación (es un ajuste de la cuenta).</summary>
    public void CambiarSala(string sala)
    {
        if (sala == _sala) return;
        var tamano = Tamano(Motor, sala);
        _sala = sala;
        _dependeDelCielo = Motor.DependeDelCielo(sala);
        _recomponer = true;
        CambiarTamano(tamano.Ancho, tamano.Alto);
        Repintar();
    }

    protected override double Componer(double t, uint[] bufer)
    {
        var tema = _temaFijo ?? Motor.Tema;
        // Una habitación que no mira el cielo (el espacio) no lo pide: así no se evalúa por ella.
        var cielo = _cieloFijo ?? (_dependeDelCielo ? Motor.Reloj.Cielo : Cielo.Dia);
        if (_recomponer || tema != _escena.Tema || cielo != _escena.Cielo || Motor.Epoca != _escena.Epoca || t >= _escena.Cambio)
        {
            Compositor.Componer(Motor.Horno, _sala, _estado, tema, cielo, t, _escena, Motor.Epoca);
            _recomponer = false;
        }
        return _escena.Pintar(bufer, Ancho, Alto, t, Motor.Reloj.ConMovimiento);
    }

    private static Tamano Tamano(MotorDelDiorama motor, string sala) =>
        motor.Contrato.Habitaciones.TryGetValue(sala, out var h) ? h.Tamano
            : throw new ArgumentException($"No hay ninguna habitación «{sala}» en el contrato", nameof(sala));
}

/// <summary>Una pose viva del contrato: su caja a 1 ×, ampliada P veces, en bucle desde <c>desde</c>.</summary>
internal sealed class PoseViva : LienzoVivo
{
    private readonly string _pose;
    private readonly double _desde;
    private readonly Tema? _temaFijo;
    private PoseHorneada? _horneada;
    private Tema _temaHorneado;

    public PoseViva(MotorDelDiorama motor, string pose, double escala, int? p, double desde, Tema? tema)
        : base(motor, Caja(motor, pose).Ancho, Caja(motor, pose).Alto, escala, p)
    {
        _pose = pose;
        _desde = desde;
        _temaFijo = tema;
        Repintar();
    }

    protected override double Componer(double t, uint[] bufer)
    {
        var tema = _temaFijo ?? Motor.Tema;
        if (_horneada is null || tema != _temaHorneado)
        {
            _horneada = Motor.Horno.Pose(_pose, tema);
            _temaHorneado = tema;
        }
        Array.Clear(bufer);
        var conMovimiento = Motor.Reloj.ConMovimiento;
        _horneada.Pintar(bufer, Ancho, Alto, 0, 0, _desde, t, conMovimiento);
        return TiempoDePose.Siguiente(_horneada.Pose, _desde, t, conMovimiento);
    }

    private static Tamano Caja(MotorDelDiorama motor, string pose) =>
        motor.Contrato.Poses.TryGetValue(pose, out var p) ? p.Caja
            : throw new ArgumentException($"No hay ninguna pose «{pose}» en el contrato", nameof(pose));
}

/// <summary>
/// La miniatura de la mascota elegida (la de la cabecera), con el parpadeo de <see cref="IdsDeLaApp.PoseMini"/>. Sus dos
/// imágenes comparten caja, apoyadas abajo; con otra mascota o con gorro, cambia de tamaño.
/// </summary>
internal sealed class MiniViva : LienzoVivo
{
    private readonly Pose _parpadeo;
    private MascotaMontada? _mascota;
    private string? _epoca;
    private (Horneado Imagen, int X, int Y)[] _fotos = [];

    public MiniViva(MotorDelDiorama motor, double escala) : base(motor, 1, 1, escala, null)
    {
        _parpadeo = motor.Contrato.Poses[IdsDeLaApp.PoseMini];
        Repintar();
    }

    protected override void Ajustar()
    {
        if (!ReferenceEquals(_mascota, Motor.Mascota) || _epoca != Motor.Epoca) Montar(Motor.Mascota, Motor.Epoca);
    }

    // Aparte: lo que capturan las lambdas se reserva al entrar, y Ajustar va en cada fotograma
    private void Montar(MascotaMontada mascota, string? epoca)
    {
        (_mascota, _epoca) = (mascota, epoca);
        var fotos = Array.ConvertAll([false, true], cierra => Taller.Mini(mascota.Figura, cierra, epoca));
        int izquierda = fotos.Min(f => f.AnclaX), alto = fotos.Max(f => f.AnclaY);
        _fotos = Array.ConvertAll(fotos, f => (Horno.Hornear(f, mascota.Colores), f.AnclaX - izquierda, alto - f.AnclaY));
        CambiarTamano(_fotos.Max(f => f.X + f.Imagen.Ancho), alto);
    }

    protected override double Componer(double t, uint[] bufer)
    {
        var conMovimiento = Motor.Reloj.ConMovimiento;
        var (imagen, x, y) = _fotos[TiempoDePose.Fotograma(_parpadeo, 0, t, conMovimiento)];
        Array.Clear(bufer);
        Horno.Estampar(bufer, Ancho, Alto, imagen, x, y);
        return TiempoDePose.Siguiente(_parpadeo, 0, t, conMovimiento);
    }
}
