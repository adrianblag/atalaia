namespace Atalaia.VentanaGrande;

/// <summary>Qué pide un clic en el icono o una pulsación del atajo.</summary>
internal enum Apertura
{
    /// <summary>Nada: sobra (el tercero de tres seguidos, o el aviso repetido de un doble clic).</summary>
    Nada,

    /// <summary>Abrir o cerrar el panel.</summary>
    Panel,

    /// <summary>Abrir la ventana grande o traerla al frente (el panel se quita).</summary>
    Ventana,
}

/// <summary>
/// El gesto doble: el primero actúa al momento, sin esperar por si llega otro; si se repite antes de medio segundo, pasa
/// a la ventana grande. El icono y el atajo llevan cada uno el suyo. Las horas son las de Windows, en ms desde que
/// arrancó: la de cuando se pulsa, no la de cuando se atiende (la primera vez, abrir el panel puede tardar más que eso).
/// </summary>
internal sealed class GestoDeApertura
{
    /// <summary>Lo que hay entre los dos, como mucho, en ms.</summary>
    public const int Doble = 500;

    private int? _ultimo;
    private bool _hecho;

    /// <param name="conDoble">Si dos seguidos abren la ventana; si no, cada uno es del panel.</param>
    public Apertura Pulsar(bool conDoble, int hora)
    {
        var seguido = Seguido(hora);
        if (!conDoble)
        {
            (_ultimo, _hecho) = (null, false);
            return Apertura.Panel;
        }
        _ultimo = hora;
        if (!seguido)
        {
            _hecho = false;
            return Apertura.Panel;
        }
        return Segundo();
    }

    /// <summary>
    /// Windows dice que ha sido un doble clic (con el tiempo que el usuario tenga puesto en Windows, que puede ser más
    /// largo). Puede llegar además del segundo clic: cuentan como uno.
    /// </summary>
    public Apertura DobleClic(int hora)
    {
        if (!Seguido(hora)) _hecho = false;
        _ultimo = hora;
        return Segundo();
    }

    /// <summary>La ventana ya está abierta. Si ha tardado, el segundo clic, que esperaba detrás del doble, sigue siendo del mismo gesto.</summary>
    public void Abierta(int hora) => _ultimo = hora;

    // La cuenta de Windows da la vuelta cada 49 días: la resta, sin signo, sigue valiendo
    private bool Seguido(int hora) => _ultimo is { } u && unchecked((uint)(hora - u)) < Doble;

    private Apertura Segundo()
    {
        if (_hecho) return Apertura.Nada;
        _hecho = true;
        return Apertura.Ventana;
    }
}
