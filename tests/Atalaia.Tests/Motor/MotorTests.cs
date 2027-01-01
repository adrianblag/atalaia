using Atalaia.Ajustes;
using System.Collections.Immutable;
using System.Windows.Media.Imaging;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Mascotas;
using Atalaia.Motor;

namespace Atalaia.Tests.Motor;

/// <summary>El estado de la sala (estadoSala), los iconos a tamaños no estándar y que la ruta caliente no reserve memoria.</summary>
[Collection(ColeccionDelMotor.Nombre)]
public class MotorTests
{
    private static Cuenta Cuenta(EstadoApp app, DateTimeOffset? limite, params (EstadoSesion Estado, int Hace)[] sesiones) => new()
    {
        Id = "c",
        Nombre = "Claude · Prueba",
        Plan = "Pro",
        App = AppDeCuenta.Claude,
        Sala = "estudio",
        Abrir = "Abrir",
        EstadoApp = app,
        Limite = limite,
        Sesiones = [.. sesiones.Select((s, i) => new Sesion { Id = "s" + i, Titulo = "t", Estado = s.Estado, Desde = Inicio.AddMinutes(-s.Hace) })],
    };

    private static readonly DateTimeOffset Inicio = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static double Instante(DateTimeOffset d) => (d - Inicio).TotalMilliseconds;

    [Fact]
    public void EstadoSala_como_la_pagina()
    {
        var limite = Inicio.AddHours(1);
        // Cerrada gana a todo; luego el límite; en segundo plano sin sesiones, durmiendo; si no, activa.
        Assert.Equal(EstadoSala.Cerrada, EstadoDeSala.De(Cuenta(EstadoApp.Cerrada, limite, (EstadoSesion.Trabajando, 1)), Instante).Sala);
        Assert.Empty(EstadoDeSala.De(Cuenta(EstadoApp.Cerrada, null, (EstadoSesion.Trabajando, 1)), Instante).Sesiones);
        var enLimite = EstadoDeSala.De(Cuenta(EstadoApp.SegundoPlano, limite, (EstadoSesion.Espera, 3), (EstadoSesion.Libre, 0)), Instante);
        Assert.Equal(EstadoSala.Limite, enLimite.Sala);
        Assert.Equal([new SesionEnSala("s0", EstadoOcupante.Espera, -180_000), new SesionEnSala("s1", EstadoOcupante.Libre, 0)], enLimite.Sesiones.AsEnumerable());
        Assert.Equal(EstadoSala.Durmiendo, EstadoDeSala.De(Cuenta(EstadoApp.SegundoPlano, null), Instante).Sala);
        Assert.Equal(EstadoSala.Activa, EstadoDeSala.De(Cuenta(EstadoApp.SegundoPlano, null, (EstadoSesion.Terminado, 2)), Instante).Sala);
        Assert.Equal(EstadoSala.Activa, EstadoDeSala.De(Cuenta(EstadoApp.Abierta, null), Instante).Sala);
    }

    [Fact]
    public void EstadoSala_se_compara_por_contenido()
    {
        var a = EstadoDeSala.De(Cuenta(EstadoApp.Abierta, null, (EstadoSesion.Trabajando, 5)), Instante);
        var b = EstadoDeSala.De(Cuenta(EstadoApp.Abierta, null, (EstadoSesion.Trabajando, 5)), Instante);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, EstadoDeSala.De(Cuenta(EstadoApp.Abierta, null, (EstadoSesion.Trabajando, 6)), Instante));
    }

    [Fact]
    public void La_sala_de_una_cuenta_que_ya_no_existe_es_la_primera_de_su_ocupante() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        using var sala = m.MotorDelDiorama.CrearSala("estudio", 1);
        sala.Cambiar(Cuenta(EstadoApp.Abierta, null) with { Sala = "no-existe", App = AppDeCuenta.Antigravity });
        Assert.Equal(MotorDePrueba.Contrato.HabitacionesDe("arco")[0], sala.Sala);
        Assert.Throws<ArgumentException>(() => m.MotorDelDiorama.CrearSala("no-existe", 1));
    });

    [Theory]
    [InlineData(16, 16, 0)]
    [InlineData(17, 16, 0)]   // 110 %: el de 16, con el píxel que sobra a la derecha y abajo
    [InlineData(21, 20, 0)]
    [InlineData(25, 24, 0)]
    [InlineData(30, 28, 1)]   // 190 %: el de 28 con un píxel por lado
    [InlineData(36, 36, 0)]
    [InlineData(64, 48, 8)]
    public void Icono_de_otro_tamano_lleva_el_mayor_que_cabe_centrado(int tamano, int dentro, int margen) => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var iconos = m.MotorDelDiorama.Iconos;
        var animacion = iconos.Animacion(tamano, Barra.Claro, EstadoIcono.Reposo);
        var hecho = iconos.Animacion(dentro, Barra.Claro, EstadoIcono.Reposo);
        var grande = Imagen.DeBgra(animacion.Fotogramas[0].Bgra, tamano, tamano);
        var esperado = Imagen.DeBgra(hecho.Fotogramas[0].Bgra, dentro, dentro);
        Assert.Null(esperado.Diferencias(grande.Recorte(margen, margen, dentro, dentro), $"icono.{tamano}"));
        // Fuera del icono, transparente.
        var opacos = grande.Pixeles.Count(v => v != 0);
        Assert.Equal(esperado.Pixeles.Count(v => v != 0), opacos);
    });

    [Fact]
    public void Animacion_del_icono_con_duraciones_y_quieto() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var contrato = MotorDePrueba.Contrato;
        foreach (var estado in new[] { EstadoIcono.Reposo, EstadoIcono.Trabajando, EstadoIcono.Espera, EstadoIcono.Limite, EstadoIcono.Terminado })
        {
            var a = m.MotorDelDiorama.Iconos.Animacion(24, Barra.Oscuro, estado);
            var pose = contrato.Poses[contrato.Bandeja.Pose(24, Barra.Oscuro, estado)!];
            Assert.Equal(TimeSpan.FromMilliseconds(pose.Secuencia.Length * 1000.0 / pose.Fps), a.Ciclo);
            Assert.Equal(a.Ciclo.TotalMilliseconds, a.Fotogramas.Sum(f => f.Duracion.TotalMilliseconds), 6);
            Assert.Equal(pose.Secuencia[pose.Quieto], a.Fotogramas[a.Quieto].Imagen);
            // Dos seguidos nunca tienen la misma imagen (van juntos), y cada paso cae en su fotograma.
            for (var i = 1; i < a.Fotogramas.Length; i++) Assert.NotEqual(a.Fotogramas[i - 1].Imagen, a.Fotogramas[i].Imagen);
            for (var k = 0; k < pose.Secuencia.Length; k++)
                Assert.Equal(pose.Secuencia[k], a.Fotogramas[a.FotogramaEn(k * 1000.0 / pose.Fps + 1, true)].Imagen);
            Assert.Equal(estado is EstadoIcono.Trabajando or EstadoIcono.Espera, a.Animado);
        }
    });

    [Fact]
    public void IconoVivo_avisa_solo_cuando_cambia_la_imagen() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var trabajando = m.MotorDelDiorama.Iconos.Animacion(20, Barra.Claro, EstadoIcono.Trabajando);
        using var icono = new IconoVivo(m.Reloj, trabajando);
        var avisos = 0;
        icono.Cambio += (_, _) => avisos++;
        var disparos = 0;
        while (m.Programador.Espera is { } espera && m.Tiempo.Ms < trabajando.Ciclo.TotalMilliseconds * 2)
        {
            m.Tiempo.Ms += espera.TotalMilliseconds;
            m.Programador.Vencer();
            disparos++;
        }
        Assert.Equal(disparos, avisos);
        Assert.True(avisos > 0);

        // Bloqueo o pantalla apagada: quieto y sin temporizador. Reposo: tampoco.
        icono.Visible = false;
        Assert.Null(m.Programador.Espera);
        icono.Visible = true;
        icono.Animacion = m.MotorDelDiorama.Iconos.Animacion(20, Barra.Claro, EstadoIcono.Reposo);
        Assert.Null(m.Programador.Espera);
        m.Opcion.Modo = ModoAnimaciones.Nunca;
        icono.Animacion = trabajando;
        Assert.Null(m.Programador.Espera);
        Assert.Same(trabajando.Fotogramas[trabajando.Quieto], icono.Actual);
    });

    [Fact]
    public void IconoVivo_empieza_la_animacion_al_entrar_en_el_estado_y_no_al_cambiar_de_barra() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var iconos = m.MotorDelDiorama.Iconos;
        m.Tiempo.Ms = 10_100;   // a media ráfaga de «trabajando» si se contara desde el instante 0
        using var icono = new IconoVivo(m.Reloj, iconos.Animacion(16, Barra.Oscuro, EstadoIcono.Reposo));
        icono.Animacion = iconos.Animacion(16, Barra.Oscuro, EstadoIcono.Trabajando);
        Assert.Same(icono.Animacion.Fotogramas[0], icono.Actual);
        Assert.Equal(10_100 + 250 + 1, m.Programador.Para);

        // Otra barra a media animación: sigue por donde iba.
        m.AvanzarHasta(10_100 + 600);
        icono.Animacion = iconos.Animacion(16, Barra.Claro, EstadoIcono.Trabajando);
        Assert.Same(icono.Animacion.Fotogramas[2], icono.Actual);
    });

    [Fact]
    public void La_miniatura_sigue_a_la_mascota_y_a_la_epoca() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var motor = m.MotorDelDiorama;
        using var mini = motor.CrearMini(1);
        var avisos = new List<string?>();
        ((System.ComponentModel.INotifyPropertyChanged)mini).PropertyChanged += (_, e) => avisos.Add(e.PropertyName);
        foreach (var (quien, epoca) in new[] { ("moucho", null), ("clawd", null), ("clawd", "navidad"), ("adrian", "navidad"), ("moucho", "navidad") })
        {
            motor.PonerMascota(quien);
            motor.Epoca = epoca;
            var q = Taller.Elegir(MotorDePrueba.Contrato, quien);
            var abierta = Horno.Hornear(Taller.Mini(q.Figura, cierra: false, epoca), q.Colores);
            var obtenida = Imagen.De((BitmapSource)mini.Imagen);
            Assert.Equal((obtenida.Ancho, obtenida.Alto), (mini.AnchoDip, mini.AltoDip));
            // La caja es la de las dos imágenes: la de ojos abiertos, apoyada abajo, puede no llenarla
            Assert.InRange(obtenida.Ancho, abierta.Ancho * 2, abierta.Ancho * 2 + 4);
            Assert.InRange(obtenida.Alto, abierta.Alto * 2, abierta.Alto * 2 + 4);
            Assert.Equal(abierta.Pixeles.Count(p => p != 0) * 4, obtenida.Pixeles.Count(p => p != 0));
        }
        Assert.Contains(nameof(IArteVivo.Imagen), avisos);
    });

    [Fact]
    public void Otra_mascota_cambia_el_icono_y_con_la_misma_no_se_avisa() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        var (motor, avisos) = (m.MotorDelDiorama, 0);
        motor.Iconos.Cambio += (_, _) => avisos++;
        var antes = motor.Iconos.Animacion(16, Barra.Claro, EstadoIcono.Reposo);
        motor.PonerMascota("moucho");
        motor.Epoca = "una-que-no-existe";
        Assert.Equal(0, avisos);
        Assert.Same(antes, motor.Iconos.Animacion(16, Barra.Claro, EstadoIcono.Reposo));
        motor.Epoca = "navidad";
        motor.PonerMascota("faro");
        Assert.Equal(2, avisos);
        Assert.False(antes.Fotogramas[0].Bgra.SequenceEqual(motor.Iconos.Animacion(16, Barra.Claro, EstadoIcono.Reposo).Fotogramas[0].Bgra));
    });

    [Fact]
    public void La_ruta_caliente_no_reserva_memoria() => HiloSta.Ejecutar(() =>
    {
        using var m = new MotorDePrueba();
        m.Tiempo.Ms = 50_000;
        var demo = FuenteDemo.Convertir(CargadorDiorama.CargarDemo(MotorDePrueba.Contrato), DatosDemo.EscenarioNormal, m.Tiempo);
        var salas = demo.Cuentas.Select(c =>
        {
            var s = m.MotorDelDiorama.CrearSala(c.Sala, 1.25, null, Tema.Claro, Cielo.Noche);
            s.Cambiar(c);
            return s;
        }).ToList();
        using var mini = m.MotorDelDiorama.CrearMini(1.25);
        using var icono = new IconoVivo(m.Reloj, m.MotorDelDiorama.Iconos.Animacion(20, Barra.Claro, EstadoIcono.Trabajando));

        void Correr(double hasta)
        {
            while (m.Programador.Espera is { } espera && m.Tiempo.Ms < hasta)
            {
                m.Tiempo.Ms += espera.TotalMilliseconds;
                m.Programador.Vencer();
            }
        }
        Correr(70_000);   // en caliente: cachés llenas y búferes hechos
        var antes = GC.GetAllocatedBytesForCurrentThread();
        var t0 = m.Tiempo.Ms;
        Correr(t0 + 20_000);
        var reservado = GC.GetAllocatedBytesForCurrentThread() - antes;
        Assert.True(m.Tiempo.Ms > t0 + 19_000, "El reloj se paró antes de tiempo");
        Assert.Equal(0, reservado);
        foreach (var s in salas) s.Dispose();
    });
}
