using Atalaia.Ajustes;
using Atalaia.Aldea;
using System.Windows.Media.Imaging;
using Atalaia.Diorama;
using Atalaia.Motor;

namespace Atalaia.Tests.Motor;

/// <summary>El reloj único: programado al próximo cambio de lo que se ve, sin disparos si nada se mueve.</summary>
[Collection(ColeccionDelMotor.Nombre)]
public class RelojTests
{
    private sealed class Participante : IParticipanteDelReloj
    {
        public bool Visible { get; set; } = true;
        public bool SigueAlCielo { get; set; }
        public double ProximoCambio { get; set; } = double.PositiveInfinity;
        public List<double> Avances { get; } = [];
        public Func<double, double>? Siguiente { get; set; }

        public void Avanzar(double t)
        {
            Avances.Add(t);
            ProximoCambio = Siguiente?.Invoke(t) ?? double.PositiveInfinity;
        }
    }

    [Fact]
    public void Sin_nada_que_cambie_no_hay_temporizador() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var p = new Participante();
        using var alta = m.Reloj.Registrar(p);
        Assert.Equal(0, m.Programador.Programaciones);
        Assert.Null(m.Programador.Espera);
        m.AvanzarHasta(3_600_000);
        Assert.Equal(0, m.Reloj.Disparos);
    });

    [Fact]
    public void Se_programa_al_proximo_cambio_y_avanza_lo_que_toca() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var p = new Participante { ProximoCambio = 500, Siguiente = t => t + 250 };
        var otro = new Participante { ProximoCambio = 2000 };
        using var a1 = m.Reloj.Registrar(p);
        using var a2 = m.Reloj.Registrar(otro);
        Assert.Equal(TimeSpan.FromMilliseconds(500), m.Programador.Espera);

        // El temporizador de Windows llega a veces unos milisegundos antes: dentro del margen se pinta ya, con su instante.
        m.Tiempo.Ms = 495;
        m.Programador.Vencer();
        Assert.Equal([500.0], p.Avances);
        Assert.Empty(otro.Avances);
        Assert.Equal(TimeSpan.FromMilliseconds(750 - 495), m.Programador.Espera);

        // Fuera del margen no se pinta nada: solo se vuelve a programar.
        m.Tiempo.Ms = 700;
        m.Programador.Vencer();
        Assert.Single(p.Avances);
        Assert.Equal(TimeSpan.FromMilliseconds(50), m.Programador.Espera);
        Assert.Equal(2, m.Reloj.Disparos);
    });

    [Fact]
    public void Lo_que_no_se_ve_no_cuenta() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var p = new Participante { ProximoCambio = 300, Visible = false };
        using var alta = m.Reloj.Registrar(p);
        Assert.Null(m.Programador.Espera);
        p.Visible = true;
        m.Reloj.Reprogramar();
        Assert.Equal(TimeSpan.FromMilliseconds(300), m.Programador.Espera);
        p.Visible = false;
        m.Reloj.Reprogramar();
        Assert.Null(m.Programador.Espera);
        m.Programador.Vencer();   // aunque venciera, no se pinta lo que no se ve
        Assert.Empty(p.Avances);
    });

    [Fact]
    public void Al_darse_de_baja_se_deja_de_programar() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var p = new Participante { ProximoCambio = 300 };
        var alta = m.Reloj.Registrar(p);
        Assert.NotNull(m.Programador.Espera);
        alta.Dispose();
        Assert.Null(m.Programador.Espera);
    });

    [Fact]
    public void El_cielo_solo_se_sondea_con_algo_a_la_vista_que_lo_siga() => HiloSta.Ejecutar(() =>
    {
        var madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
        // Cinco minutos antes del atardecer del 17 de diciembre en Madrid (el primer cambio desde el mediodía).
        var cambio = ReglaDelCielo.ProximoCambio(MotorDePrueba.Contrato.HorarioCielo, new DateTimeOffset(2026, 12, 17, 11, 0, 0, TimeSpan.Zero), madrid)!.Value;
        using var m = new MotorDePrueba(inicio: cambio.AddMinutes(-5), zona: madrid);
        var p = new Participante { SigueAlCielo = true, Visible = false };
        using var alta = m.Reloj.Registrar(p);
        Assert.Null(m.Programador.Espera);   // nada a la vista: el cielo ni se mira

        p.Visible = true;
        m.Reloj.Reprogramar();
        Assert.Equal(Cielo.Dia, m.Reloj.Cielo);
        Assert.Equal(5 * 60_000, m.Programador.Espera!.Value.TotalMilliseconds, 3);

        // Al llegar el cambio, se repinta lo que sigue al cielo, con el cielo nuevo, y se programa el siguiente.
        m.Tiempo.Ms = 5 * 60_000;
        m.Programador.Vencer();
        Assert.Single(p.Avances);
        Assert.Equal(Cielo.Atardecer, m.Reloj.Cielo);
        Assert.InRange(m.Programador.Espera!.Value.TotalMilliseconds, 1, RelojUnico.CieloComoMucho);

        // Sin nada a la vista que siga al cielo, no se programa nada.
        p.SigueAlCielo = false;
        m.Reloj.Reprogramar();
        Assert.Null(m.Programador.Espera);
    });

    [Fact]
    public void Nunca_no_anima_pero_los_then_llegan_a_su_hora() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba(ModoAnimaciones.Nunca);
        m.Tiempo.Ms = 10_000;
        using var sala = m.MotorDelDiorama.CrearSala("estudio", 1, null, Tema.Claro, Cielo.Dia);
        sala.Cambiar(new EstadoDeSala(EstadoSala.Activa, [new("a", EstadoOcupante.Trabajando, 0)]));
        Assert.Null(m.Programador.Espera);   // trabajando, quieto: nada que programar

        // «terminado» se ve como su último paso y pasa a «libre» a su hora (ESQUEMA §6).
        var salto = TiempoDePose.Duracion(MotorDePrueba.Contrato.Poses[MotorDePrueba.Contrato.Ocupantes["clawd"].Estados[EstadoOcupante.Terminado].First(c => MotorDePrueba.Contrato.Poses[c.Pose].UnaVez).Pose]);
        sala.Cambiar(new EstadoDeSala(EstadoSala.Activa, [new("a", EstadoOcupante.Terminado, 9_900)]));
        Assert.Equal(9_900 + salto - 10_000, m.Programador.Espera!.Value.TotalMilliseconds, 3);
        var antes = Imagen.De((BitmapSource)sala.Imagen);
        m.Tiempo.Ms = 9_900 + salto;
        m.Programador.Vencer();
        Assert.NotNull(antes.Diferencias(Imagen.De((BitmapSource)sala.Imagen), "then"));
        Assert.Null(m.Programador.Espera);
    });

    [Fact]
    public void Con_movimiento_cada_disparo_cambia_la_imagen() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        m.Tiempo.Ms = 100_000;
        using var sala = m.MotorDelDiorama.CrearSala("estudio", 1, null, Tema.Claro, Cielo.Dia);
        sala.Cambiar(new EstadoDeSala(EstadoSala.Activa, [new("a", EstadoOcupante.Trabajando, 0)]));
        var disparos = 0;
        var cambios = 0;
        var antes = Imagen.De((BitmapSource)sala.Imagen);
        // Dos ciclos de la ráfaga (2,5 s cada uno): cada disparo trae un fotograma nuevo.
        while (m.Programador.Espera is { } espera && m.Tiempo.Ms < 105_000)
        {
            m.Tiempo.Ms += espera.TotalMilliseconds;
            m.Programador.Vencer();
            disparos++;
            var ahora = Imagen.De((BitmapSource)sala.Imagen);
            if (antes.Diferencias(ahora, "x") is not null) cambios++;
            antes = ahora;
        }
        Assert.InRange(disparos, 10, 200);
        Assert.True(cambios * 2 >= disparos, $"{disparos} disparos y solo {cambios} cambios de imagen");

        // El panel se oculta: el reloj se calla.
        sala.Visible = false;
        Assert.Null(m.Programador.Espera);
    });

    /// <summary>Sin animaciones nadie vuelve a pintar el mirador: si se quitan a medio saludo, no se queda con el brazo arriba.</summary>
    [Fact]
    public void El_mirador_acaba_el_saludo_si_se_quitan_las_animaciones() => HiloSta.Ejecutar(() =>
    {
        byte[] Foto(bool saluda)
        {
            using var m = new MotorDePrueba();
            using var mirador = m.MotorDelDiorama.CrearMirador(1, 300, 46, m.MotorDelDiorama.Mascota, Epoca.Verano);
            if (saluda) mirador.Saludar();
            m.AvanzarHasta(390);
            m.Opcion.Modo = ModoAnimaciones.Nunca;
            var b = (System.Windows.Media.Imaging.BitmapSource)mirador.Imagen;
            var px = new byte[b.PixelWidth * b.PixelHeight * 4];
            b.CopyPixels(px, b.PixelWidth * 4, 0);
            return px;
        }
        Assert.Equal(Foto(false), Foto(true));
    });

    [Fact]
    public void Como_Windows_sigue_al_ajuste_en_caliente() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba(ModoAnimaciones.ComoWindows);
        var p = new Participante();
        using var alta = m.Reloj.Registrar(p);
        var avisos = 0;
        m.Reloj.MovimientoCambiado += (_, _) => avisos++;
        Assert.True(m.Reloj.ConMovimiento);

        m.Windows.AnimacionesEncendidas = false;
        Assert.False(m.Reloj.ConMovimiento);
        Assert.Single(p.Avances);   // se repinta lo que se ve, ya quieto
        Assert.Equal(1, avisos);

        m.Opcion.Modo = ModoAnimaciones.Siempre;
        Assert.True(m.Reloj.ConMovimiento);
        m.Opcion.Modo = ModoAnimaciones.Nunca;
        Assert.False(m.Reloj.ConMovimiento);
        m.Windows.AnimacionesEncendidas = true;   // con «Nunca», Windows no cuenta
        Assert.False(m.Reloj.ConMovimiento);
        Assert.Equal(3, avisos);
    });
}
