namespace Atalaia.Motor;

/// <summary>
/// El icono de la bandeja en el reloj único: dice qué fotograma toca y avisa (<see cref="Cambio"/>) solo cuando cambia
/// la imagen, para que la bandeja llame a <c>Shell_NotifyIcon(NIM_MODIFY)</c> solo entonces (ESQUEMA §11). Sin
/// movimiento, el fotograma quieto. La animación de un estado empieza cuando el icono entra en él (no en el instante 0
/// del reloj, como la página): así el aviso de «trabajando» o «te espera» se ve en el momento. Solo en el hilo de la
/// interfaz.
/// </summary>
public sealed class IconoVivo : IParticipanteDelReloj, IDisposable
{
    private readonly RelojUnico _reloj;
    private readonly IDisposable _alta;
    private AnimacionDeIcono _animacion;
    private int _actual;
    private double _desde;
    private double _proximo = double.PositiveInfinity;
    private bool _visible = true;

    public IconoVivo(RelojUnico reloj, AnimacionDeIcono animacion)
    {
        _reloj = reloj;
        _animacion = animacion;
        _desde = reloj.Ahora;
        Calcular(_desde);
        _alta = reloj.Registrar(this);
    }

    /// <summary>
    /// La animación del estado, el tamaño y la barra de ahora. Al cambiarla, avisa si cambia la imagen. Con otro estado,
    /// la animación vuelve a empezar; con otro tamaño o barra, sigue por donde iba.
    /// </summary>
    public AnimacionDeIcono Animacion
    {
        get => _animacion;
        set
        {
            if (ReferenceEquals(_animacion, value)) return;
            var antes = Actual;
            var ahora = _reloj.Ahora;
            if (value.Estado != _animacion.Estado) _desde = ahora;
            _animacion = value;
            Calcular(ahora);
            if (!ReferenceEquals(Actual, antes)) Cambio?.Invoke(this, EventArgs.Empty);
            _reloj.Reprogramar();
        }
    }

    /// <summary>El fotograma que se ve ahora.</summary>
    public FotogramaDeIcono Actual => _animacion.Fotogramas[_actual];

    /// <summary>
    /// Si se anima. La bandeja lo apaga con la sesión bloqueada o la pantalla apagada; al encenderlo, salta al fotograma
    /// que toca (y avisa si cambia).
    /// </summary>
    public bool Visible
    {
        get => _visible;
        set
        {
            if (_visible == value) return;
            _visible = value;
            if (value) Avanzar(_reloj.Ahora);
            _reloj.Reprogramar();
        }
    }

    /// <summary>Cambió <see cref="Actual"/> (otra imagen). Llega en el hilo de la interfaz.</summary>
    public event EventHandler? Cambio;

    bool IParticipanteDelReloj.SigueAlCielo => false;

    double IParticipanteDelReloj.ProximoCambio => _proximo;

    public void Avanzar(double t)
    {
        // Dentro de una misma animación, dos fotogramas con la misma imagen son iguales: no hace falta avisar.
        var antes = Actual.Imagen;
        Calcular(t);
        if (Actual.Imagen != antes) Cambio?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => _alta.Dispose();

    private void Calcular(double t)
    {
        var conMovimiento = _reloj.ConMovimiento;
        _actual = _animacion.FotogramaEn(t - _desde, conMovimiento);
        _proximo = _desde + _animacion.ProximoCambio(t - _desde, conMovimiento);
    }
}
