using Atalaia.Ajustes;
using System.Collections.Immutable;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Diorama;
using Atalaia.Diorama.Json;
using Atalaia.Estado;
using Atalaia.Motor;
using Xunit.Abstractions;

namespace Atalaia.Tests.Motor;

/// <summary>
/// El motor de C# frente al motor JS del boceto, píxel a píxel: salas (también con los gorros de la época), iconos, glifos, el mini de Clawd, cielo y las salas
/// del panel de <c>--demo</c>. Las referencias las saca <c>Oro/generar.js</c> (se regeneran si cambia el diseño).
/// </summary>
[Collection(ColeccionDelMotor.Nombre)]
public class OroTests(ITestOutputHelper salida)
{
    public static TheoryData<string> Salas() => Ids("salas", e => e.GetProperty("id").GetString()!);

    public static TheoryData<string> Iconos() => Ids("iconos", ClaveIcono);

    public static TheoryData<string> Glifos() => Ids("glifos", ClaveGlifo);

    public static TheoryData<string> Paneles() => Ids("panel", ClavePanel);

    [Theory]
    [MemberData(nameof(Salas))]
    public void Sala_igual_que_el_motor_JS(string id) => HiloSta.Ejecutar(() =>
    {
        var caso = Buscar("salas", e => e.GetProperty("id").GetString() == id);
        var p = caso.GetProperty("p").GetInt32();
        using var m = new MotorDePrueba(caso.GetProperty("quieto").GetBoolean() ? ModoAnimaciones.Nunca : ModoAnimaciones.Siempre);
        m.Tiempo.Ms = caso.GetProperty("t").GetDouble();
        m.MotorDelDiorama.Epoca = caso.GetProperty("epoca").GetString();
        using var sala = m.MotorDelDiorama.CrearSala(caso.GetProperty("sala").GetString()!, Oro.Escala(p), p,
            Oro.LeerTema(caso.GetProperty("tema").GetString()!), Oro.LeerCielo(caso.GetProperty("cielo").GetString()!));
        sala.Cambiar(new EstadoDeSala(Oro.LeerSala(caso.GetProperty("room").GetString()!),
            [.. caso.GetProperty("slots").EnumerateArray().Select((s, i) =>
                new SesionEnSala("s" + i, Oro.LeerOcupante(s.GetProperty("state").GetString()!), s.GetProperty("desde").GetDouble()))]));

        var obtenido = Imagen.De((BitmapSource)sala.Imagen);
        Assert.Null(Oro.Png(caso.GetProperty("png").GetString()!).Diferencias(obtenido, "sala." + id));
    });

    [Theory]
    [MemberData(nameof(Iconos))]
    public void Icono_igual_que_el_motor_JS(string clave) => HiloSta.Ejecutar(() =>
    {
        var caso = Buscar("iconos", e => ClaveIcono(e) == clave);
        var tamano = caso.GetProperty("tamano").GetInt32();
        var barra = caso.GetProperty("barra").GetString() == "oscuro" ? Barra.Oscuro : Barra.Claro;
        Assert.True(Tablas.EstadoIcono.TryValor(caso.GetProperty("estado").GetString()!, out var estado));
        using var m = new MotorDePrueba();
        // Los del contrato son los de Clawd: el taller, con él, tiene que dar los mismos píxeles
        m.MotorDelDiorama.PonerMascota("clawd");
        var animacion = m.MotorDelDiorama.Iconos.Animacion(tamano, barra, estado);
        var tira = Oro.Png(caso.GetProperty("png").GetString()!);
        var fallos = new List<string>();

        foreach (var f in caso.GetProperty("fotogramas").EnumerateArray())
        {
            var imagen = f.GetProperty("fotograma").GetInt32();
            var fotograma = animacion.Fotogramas.First(x => x.Imagen == imagen);
            var esperado = tira.Recorte(f.GetProperty("x").GetInt32(), 0, tamano, tamano);
            if (esperado.Diferencias(Imagen.DeBgra(fotograma.Bgra, tamano, tamano), $"icono.{clave}.{imagen}") is { } d) fallos.Add(d);
        }
        // Sin movimiento, el still: su imagen y sus píxeles.
        var quieto = animacion.Fotogramas[animacion.Quieto];
        Assert.Equal(caso.GetProperty("still").GetInt32(), quieto.Imagen);
        Assert.Equal(animacion.Quieto, animacion.FotogramaEn(123456, conMovimiento: false));
        if (tira.Recorte(caso.GetProperty("quieto").GetInt32(), 0, tamano, tamano).Diferencias(Imagen.DeBgra(quieto.Bgra, tamano, tamano), $"icono.{clave}.quieto") is { } q)
            fallos.Add(q);
        Assert.Empty(fallos);
    });

    [Theory]
    [MemberData(nameof(Glifos))]
    public void Glifo_igual_que_el_SVG_de_la_pagina(string clave) => HiloSta.Ejecutar(() =>
    {
        var caso = Buscar("glifos", e => ClaveGlifo(e) == clave);
        var id = caso.GetProperty("id").GetString()!;
        var p = caso.GetProperty("p").GetInt32();
        var escala = Oro.Escala(p);
        using var m = new MotorDePrueba();
        var esperado = Oro.Png(caso.GetProperty("png").GetString()!)
            .Recorte(caso.GetProperty("x").GetInt32(), 0, caso.GetProperty("w").GetInt32(), caso.GetProperty("h").GetInt32());

        if (caso.GetProperty("mono").GetBoolean())
        {
            var color = (Color)ColorConverter.ConvertFromString(caso.GetProperty("color").GetString()!);
            Assert.Null(esperado.Diferencias(Imagen.De(m.MotorDelDiorama.Glifo(id, escala, color)), "glifo." + clave));
            var geometria = m.MotorDelDiorama.GeometriaDeGlifo(id, escala);
            // Siempre, sin pintar: la geometría contiene el centro de cada píxel físico pintado del oro y de ningún otro.
            // Los glifos son cuadrados enteros de P píxeles, así que mirar los centros es exacto.
            Assert.Null(Cobertura(geometria, esperado, escala, "geometria." + clave));
            // Rellenada con ese color y sin suavizado pinta lo mismo; solo si el render fuera de pantalla pinta (con la
            // sesión de Windows bloqueada, RenderTargetBitmap no pinta nada).
            if (RenderFueraDePantalla.Funciona)
                Assert.Null(esperado.Diferencias(PintarGeometria(geometria, esperado, escala, color), "geometria." + clave));
            else
                salida.WriteLine($"geometria.{clave}: sin comparar con RenderTargetBitmap (el render fuera de pantalla no pinta: ¿sesión bloqueada?); comprobada con FillContains.");
        }
        else
        {
            var imagen = m.MotorDelDiorama.Glifo(id, escala, Oro.LeerTema(caso.GetProperty("tema").GetString()!));
            Assert.Null(esperado.Diferencias(Imagen.De(imagen), "glifo." + clave));
        }
        var tamano = m.MotorDelDiorama.TamanoDeGlifo(id, escala);
        Assert.Equal(esperado.Ancho / escala, tamano.Width, 9);
        Assert.Equal(esperado.Alto / escala, tamano.Height, 9);
    });

    [Fact]
    public void Mini_Clawd_igual_que_el_motor_JS() => HiloSta.Ejecutar(() =>
    {
        var fallos = new List<string>();
        foreach (var tiraOro in Oro.Raiz.GetProperty("mini").EnumerateArray())
        {
            var p = tiraOro.GetProperty("p").GetInt32();
            var tema = Oro.LeerTema(tiraOro.GetProperty("tema").GetString()!);
            var tira = Oro.Png(tiraOro.GetProperty("png").GetString()!);
            var caja = MotorDePrueba.Contrato.Poses[IdsDeLaApp.PoseMini].Caja;
            foreach (var f in tiraOro.GetProperty("fotogramas").EnumerateArray())
            {
                using var m = new MotorDePrueba();
                m.Tiempo.Ms = f.GetProperty("t").GetDouble();
                using var mini = m.MotorDelDiorama.CrearPose(IdsDeLaApp.PoseMini, Oro.Escala(p), p, 0, tema);
                var esperado = tira.Recorte(f.GetProperty("x").GetInt32(), 0, caja.Ancho * p, caja.Alto * p);
                if (esperado.Diferencias(Imagen.De((BitmapSource)mini.Imagen), $"mini.P{p}.{tema}.{f.GetProperty("fotograma").GetInt32()}") is { } d) fallos.Add(d);
            }
            // Sin movimiento, el still.
            using (var m = new MotorDePrueba(ModoAnimaciones.Nunca))
            {
                m.Tiempo.Ms = 98765;
                using var mini = m.MotorDelDiorama.CrearPose(IdsDeLaApp.PoseMini, Oro.Escala(p), p, 0, tema);
                var still = tiraOro.GetProperty("still").GetInt32();
                var x = tiraOro.GetProperty("fotogramas").EnumerateArray().First(f => f.GetProperty("fotograma").GetInt32() == still).GetProperty("x").GetInt32();
                if (tira.Recorte(x, 0, caja.Ancho * p, caja.Alto * p).Diferencias(Imagen.De((BitmapSource)mini.Imagen), $"mini.P{p}.{tema}.quieto") is { } d) fallos.Add(d);
            }
            // Mide caja × P píxeles y caja × P / escala DIP (lo que Mostrar le da a su Image; el tamaño natural no cuenta).
            using (var m = new MotorDePrueba())
            {
                using var mini = m.MotorDelDiorama.CrearPose(IdsDeLaApp.PoseMini, Oro.Escala(p));
                Assert.Equal(caja.Ancho * p / Oro.Escala(p), mini.AnchoDip, 9);
                Assert.Equal(caja.Ancho * p, ((BitmapSource)mini.Imagen).PixelWidth);
            }
        }
        Assert.Empty(fallos);
    });

    [Fact]
    public void Cielo_cambia_en_los_mismos_minutos_que_la_pagina()
    {
        var cielo = Oro.Raiz.GetProperty("cielo");
        var horario = MotorDePrueba.Contrato.HorarioCielo;
        var madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
        var instante = DateTimeOffset.FromUnixTimeMilliseconds(cielo.GetProperty("desde").GetInt64() * 60_000);
        var hasta = DateTimeOffset.FromUnixTimeMilliseconds(cielo.GetProperty("hasta").GetInt64() * 60_000);
        Assert.Equal(Oro.LeerCielo(cielo.GetProperty("inicial").GetString()!), ReglaDelCielo.En(horario, instante, madrid));

        var n = 0;
        foreach (var cambio in cielo.GetProperty("cambios").EnumerateArray())
        {
            var esperado = DateTimeOffset.FromUnixTimeMilliseconds(cambio[0].GetInt64() * 60_000);
            var siguiente = ReglaDelCielo.ProximoCambio(horario, instante, madrid);
            Assert.True(siguiente == esperado, $"Cambio {n}: se esperaba {esperado:u} y sale {siguiente:u}");
            Assert.Equal(Oro.LeerCielo(cambio[1].GetString()!), ReglaDelCielo.En(horario, esperado, madrid));
            instante = esperado;
            n++;
        }
        Assert.True(ReglaDelCielo.ProximoCambio(horario, instante, madrid) is not { } ultimo || ultimo >= hasta);
        Assert.True(n > 1000, "Muy pocos cambios de cielo en el oro: " + n);
    }

    [Theory]
    [MemberData(nameof(Paneles))]
    public void Salas_del_panel_de_demo_igual_que_el_boceto(string clave) => HiloSta.Ejecutar(() =>
    {
        var caso = Buscar("panel", e => ClavePanel(e) == clave);
        using var m = new MotorDePrueba(caso.GetProperty("quieto").GetBoolean() ? ModoAnimaciones.Nunca : ModoAnimaciones.Siempre);
        // Las sesiones entraron en su estado «hace» minutos antes del arranque del reloj, como en la página
        // (desde = −hace × 60 000); luego el reloj llega al instante de la captura.
        var cuentas = FuenteDemo.Convertir(CargadorDiorama.CargarDemo(MotorDePrueba.Contrato), caso.GetProperty("escenario").GetString()!, m.Tiempo);
        m.Tiempo.Ms = caso.GetProperty("t").GetDouble();
        var tema = Oro.LeerTema(caso.GetProperty("tema").GetString()!);
        var tira = Oro.Png(caso.GetProperty("png").GetString()!);
        var fallos = new List<string>();
        Assert.True(caso.GetProperty("cuentas").GetArrayLength() > 0, "El oro del panel no trae salas");
        foreach (var c in caso.GetProperty("cuentas").EnumerateArray())
        {
            var cuenta = cuentas.Buscar(c.GetProperty("id").GetString()!)!;
            using var sala = m.MotorDelDiorama.CrearSala(cuenta.Sala, 1, 2, tema, Cielo.Dia);
            sala.Cambiar(cuenta);
            var esperado = tira.Recorte(c.GetProperty("x").GetInt32(), 0, c.GetProperty("w").GetInt32(), c.GetProperty("h").GetInt32());
            if (esperado.Diferencias(Imagen.De((BitmapSource)sala.Imagen), $"panel.{clave}.{cuenta.Id}") is { } d) fallos.Add(d);
        }
        Assert.Empty(fallos);
    });

    /// <summary>
    /// Null si la geometría (en DIP) contiene el centro de cada píxel físico pintado del oro y el de ningún otro. No pinta
    /// nada: vale con la sesión bloqueada.
    /// </summary>
    private static string? Cobertura(Geometry geometria, Imagen oro, double escala, string nombre)
    {
        int distintos = 0, primero = -1;
        for (var y = 0; y < oro.Alto; y++)
            for (var x = 0; x < oro.Ancho; x++)
            {
                var dentro = geometria.FillContains(new Point((x + 0.5) / escala, (y + 0.5) / escala), 1e-3, ToleranceType.Absolute);
                var pintado = oro.Pixeles[y * oro.Ancho + x] >> 24 != 0;
                if (dentro == pintado) continue;
                if (distintos++ == 0) primero = y * oro.Ancho + x;
            }
        return distintos == 0 ? null
            : $"{nombre}: {distintos} píxeles distintos; el primero en ({primero % oro.Ancho}, {primero / oro.Ancho})";
    }

    /// <summary>Rellena la geometría con el color, sin suavizado, a los ppp de la escala, en un lienzo del tamaño del oro.</summary>
    private static Imagen PintarGeometria(Geometry geometria, Imagen tamano, double escala, Color color)
    {
        var visual = new DrawingVisual();
        RenderOptions.SetEdgeMode(visual, EdgeMode.Aliased);
        using (var dc = visual.RenderOpen()) dc.DrawGeometry(new SolidColorBrush(color), null, geometria);
        var rtb = new RenderTargetBitmap(tamano.Ancho, tamano.Alto, 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        rtb.Render(visual);
        return Imagen.De(rtb);
    }

    private static string ClaveIcono(JsonElement e) =>
        $"{e.GetProperty("tamano").GetInt32()}.{e.GetProperty("barra").GetString()}.{e.GetProperty("estado").GetString()}";

    private static string ClaveGlifo(JsonElement e) =>
        $"{e.GetProperty("id").GetString()}.P{e.GetProperty("p").GetInt32()}.{e.GetProperty("tema").GetString()}";

    private static string ClavePanel(JsonElement e) =>
        $"{e.GetProperty("escenario").GetString()}.{e.GetProperty("tema").GetString()}{(e.GetProperty("quieto").GetBoolean() ? ".quieto" : "")}";

    private static TheoryData<string> Ids(string seccion, Func<JsonElement, string> clave)
    {
        var datos = new TheoryData<string>();
        foreach (var e in Oro.Raiz.GetProperty(seccion).EnumerateArray()) datos.Add(clave(e));
        return datos;
    }

    private static JsonElement Buscar(string seccion, Func<JsonElement, bool> filtro) =>
        Oro.Raiz.GetProperty(seccion).EnumerateArray().First(filtro);
}
