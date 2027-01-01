using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Mascotas;

namespace Atalaia.Motor;

/// <summary>
/// Lo alto de la torre con una mascota de guardia, para elegirla en Ajustes: los mismos dibujos que la aldea
/// (<see cref="Dibujos"/>), con el cielo de la hora y el tema del motor. De noche arde el brasero, para que se vea bien. Otea
/// con su catalejo o, mientras se hace el personaje, posa de frente; al pedírselo, saluda.
/// </summary>
internal sealed class MiradorVivo : LienzoVivo, IMiradorVivo
{
    // Lo que dura el saludo (como al pulsarla en la aldea), el ancho de la torre y dónde queda su suelo, desde abajo
    private const double DuracionDelSaludo = 1600;
    private const int AnchoDeLaTorre = 46, Suelo = 11, Mar = 15;

    private readonly Lienzo _fijo, _vivo;
    private Dibujos? _arte;
    private MascotaMontada _mascota;
    private Epoca _epoca;
    private bool _posa;
    private double? _saluda;

    public MiradorVivo(MotorDelDiorama motor, double escala, int ancho, int alto, MascotaMontada mascota, Epoca epoca)
        : base(motor, ancho, alto, escala, EscalaPixel.P(escala) + 1)
    {
        (_mascota, _epoca) = (mascota, epoca);
        (_fijo, _vivo) = (new Lienzo(ancho, alto), new Lienzo(ancho, alto));
        Repintar();
    }

    public override bool SigueAlCielo => true;

    public void Poner(MascotaMontada mascota, Epoca epoca, bool posa = false)
    {
        if (ReferenceEquals(mascota, _mascota) && epoca == _epoca && posa == _posa) return;
        (_mascota, _epoca, _posa, _arte) = (mascota, epoca, posa, null);
        Repintar();
    }

    public void Saludar()
    {
        if (!Motor.Reloj.ConMovimiento) return;
        _saluda = Motor.Reloj.Ahora;
        Repintar();
    }

    protected override double Componer(double t, uint[] bufer)
    {
        var (cielo, quieto) = (Motor.Reloj.Cielo, !Motor.Reloj.ConMovimiento);
        if (_arte is null || _arte.Hora != cielo || _arte.Tema != Motor.Tema || _arte.Quieto != quieto)
        {
            _arte = new Dibujos(Motor.Horno, cielo, Motor.Tema, _epoca, quieto, _mascota);
            PintarFijo(_arte);
        }
        _fijo.Px.CopyTo(_vivo.Px, 0);
        int cx = Ancho >> 1, ty = Alto - Suelo, asta = cx + (AnchoDeLaTorre >> 1) - 6;
        _vivo.R(asta - 1, ty - 27, 3, 24, _arte.Amb(Dibujos.O)).R(asta, ty - 26, 1, 23, _arte.Amb(0xA8703F)).R(asta - 1, ty - 28, 3, 2, _arte.Amb(0xD79A35));
        _arte.Bandera(_vivo, asta + 2, ty - 25, t);
        // Si se quitan las animaciones a medio saludo, se acaba: nadie volvería a pintarlo
        if (quieto) _saluda = null;
        double? saludo = t - _saluda is { } ms and >= 0 and < DuracionDelSaludo ? ms : null;
        if (!_arte.Dia) _arte.Brasero(_vivo, cx - (AnchoDeLaTorre >> 1) + 8, ty - 1, t, arde: true);
        var puesto = new Dibujos.Puesto(cx, ty, AnchoDeLaTorre, EstadoDelVigia.Calma, saludo, Arde: !_arte.Dia);
        if (_posa && saludo is null) _arte.Posa(_vivo, puesto, t);
        else _arte.Guardia(_vivo, _vivo, puesto, t, null);
        _vivo.Px.CopyTo(bufer, 0);

        if (quieto) return double.PositiveInfinity;
        // La bandera ondea cada 160 ms, el vigía se mueve cada 125, el fuego cada 110 y el saludo cada 130
        var proximo = Math.Min((Math.Floor(t / 160) + 1) * 160, (Math.Floor(t / 125) + 1) * 125);
        if (!_arte.Dia) proximo = Math.Min(proximo, (Math.Floor(t / 110) + 1) * 110);
        return saludo is { } s ? Math.Min(proximo, t - s + (Math.Floor(s / 130) + 1) * 130) : proximo;
    }

    private void PintarFijo(Dibujos A)
    {
        var (L, w, h) = (_fijo, Ancho, Alto);
        int hz = h - Mar, cx = w >> 1;
        A.CieloDeLaHora(L, w, hz + 1);
        if (A.Noche)
        {
            A.Estrellas(L, w, hz - 8, 0);
            A.Luna(L, w * 5 / 6, 12, 6);
        }
        else A.Sol(L, w * 5 / 6, A.Dia ? 13 : hz - 5, A.Dia ? 6 : 8);
        A.Nube(L, w / 7, 14, 1, 2);
        A.Nube(L, w * 3 / 4, 24, 1, 9);
        A.Mar(L, hz, w, h - hz);
        A.Isla(L, -6, w * 2 / 5, 11, hz, 0x5E9070, 0.5, 9);
        A.Isla(L, w * 3 / 4, w * 2 / 5, 8, hz, 0x6E9A86, 0.6, 7);
        A.Atalaya(L, cx, h - Suelo, h + 60, AnchoDeLaTorre);
    }
}
