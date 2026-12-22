using Atalaia.Panel.Ventana;

namespace Atalaia.Tests.Panel.Ventana;

public class ColocacionTests
{
    // Lo que da el contrato: panel-ancho 392, panel-alto-max 720 y panel-margen 12 DIP.
    private const double Ancho = 392, AltoMax = 720, Margen = 12;

    private static RectFisico R(int x, int y, int ancho, int alto) => RectFisico.DesdeTamano(x, y, ancho, alto);

    // Un monitor de 1920 × 1080 con la barra de 48 px en un borde, a una escala.
    private static (MonitorFisico Monitor, RectFisico Barra) ConBarra(BordeDeBarra borde, double escala = 1, int x0 = 0, int y0 = 0, int ancho = 1920, int alto = 1080)
    {
        var m = R(x0, y0, ancho, alto);
        var b = (int)Math.Round(48 * escala, MidpointRounding.AwayFromZero);
        var (trabajo, barra) = borde switch
        {
            BordeDeBarra.Abajo => (m with { Abajo = m.Abajo - b }, m with { Arriba = m.Abajo - b }),
            BordeDeBarra.Arriba => (m with { Arriba = m.Arriba + b }, m with { Abajo = m.Arriba + b }),
            BordeDeBarra.Izquierda => (m with { Izquierda = m.Izquierda + b }, m with { Derecha = m.Izquierda + b }),
            _ => (m with { Derecha = m.Derecha - b }, m with { Izquierda = m.Derecha - b }),
        };
        return (new MonitorFisico(m, trabajo, escala), barra);
    }

    [Fact]
    public void Barra_abajo_junto_al_icono_y_a_12_px_del_area()
    {
        var (monitor, barra) = ConBarra(BordeDeBarra.Abajo);
        // Un icono en mitad de la barra: el panel se centra en él.
        var lugar = Colocacion.Colocar(monitor, barra, R(948, 1044, 24, 24), Ancho, 500, Margen);
        Assert.Equal(BordeDeBarra.Abajo, lugar.Borde);
        Assert.Equal(R(960 - 196, 1032 - 12 - 500, 392, 500), lugar.Rect);
        // Junto al reloj: no se sale, se queda a 12 px del borde derecho (como el boceto, right: panel-margen).
        lugar = Colocacion.Colocar(monitor, barra, R(1800, 1044, 24, 24), Ancho, 500, Margen);
        Assert.Equal(R(1920 - 12 - 392, 520, 392, 500), lugar.Rect);
        // En la otra punta, a 12 px del izquierdo.
        lugar = Colocacion.Colocar(monitor, barra, R(10, 1044, 24, 24), Ancho, 500, Margen);
        Assert.Equal(12, lugar.Rect.Izquierda);
    }

    [Fact]
    public void Barra_arriba()
    {
        var (monitor, barra) = ConBarra(BordeDeBarra.Arriba);
        var lugar = Colocacion.Colocar(monitor, barra, R(1800, 12, 24, 24), Ancho, 500, Margen);
        Assert.Equal(BordeDeBarra.Arriba, lugar.Borde);
        Assert.Equal(R(1516, 48 + 12, 392, 500), lugar.Rect);
    }

    [Fact]
    public void Barra_a_la_izquierda_y_a_la_derecha()
    {
        var (izq, barraIzq) = ConBarra(BordeDeBarra.Izquierda);
        var lugar = Colocacion.Colocar(izq, barraIzq, R(12, 980, 24, 24), Ancho, 500, Margen);
        Assert.Equal(BordeDeBarra.Izquierda, lugar.Borde);
        // Centrado en el icono a lo alto, pero sin bajar del área: 1080 - 12 - 500.
        Assert.Equal(R(48 + 12, 568, 392, 500), lugar.Rect);

        var (der, barraDer) = ConBarra(BordeDeBarra.Derecha);
        lugar = Colocacion.Colocar(der, barraDer, R(1884, 300, 24, 24), Ancho, 500, Margen);
        Assert.Equal(BordeDeBarra.Derecha, lugar.Borde);
        Assert.Equal(R(1872 - 12 - 392, 312 - 250, 392, 500), lugar.Rect);
    }

    [Fact]
    public void Sin_rectangulo_del_icono_va_a_la_esquina_de_la_barra()
    {
        var (abajo, b1) = ConBarra(BordeDeBarra.Abajo);
        Assert.Equal(R(1516, 520, 392, 500), Colocacion.Colocar(abajo, b1, null, Ancho, 500, Margen).Rect);
        var (izq, b2) = ConBarra(BordeDeBarra.Izquierda);
        Assert.Equal(R(60, 568, 392, 500), Colocacion.Colocar(izq, b2, null, Ancho, 500, Margen).Rect);
        // Sin barra ni recorte (barra en otro monitor que se oculta sola): abajo a la derecha.
        var suelto = new MonitorFisico(R(0, 0, 1920, 1080), R(0, 0, 1920, 1080), 1);
        Assert.Equal(new Lugar(R(1516, 568, 392, 500), BordeDeBarra.Abajo), Colocacion.Colocar(suelto, null, null, Ancho, 500, Margen));
    }

    [Theory]
    [InlineData(1.0, 392, 12)]
    [InlineData(1.25, 490, 15)]
    [InlineData(1.5, 588, 18)]
    [InlineData(1.75, 686, 21)]
    public void A_cada_escala_cada_medida_se_redondea_por_separado(double escala, int anchoPx, int margenPx)
    {
        var (monitor, barra) = ConBarra(BordeDeBarra.Abajo, escala, ancho: 2560, alto: 1440);
        var lugar = Colocacion.Colocar(monitor, barra, null, Ancho, 400, Margen);
        var altoPx = (int)Math.Round(400 * escala, MidpointRounding.AwayFromZero);
        Assert.Equal(anchoPx, lugar.Rect.Ancho);
        Assert.Equal(altoPx, lugar.Rect.Alto);
        Assert.Equal(2560 - margenPx, lugar.Rect.Derecha);
        Assert.Equal(monitor.Trabajo.Abajo - margenPx, lugar.Rect.Abajo);
    }

    [Fact]
    public void Varios_monitores_con_coordenadas_negativas_y_otra_escala()
    {
        // El icono en un monitor a la izquierda del principal (x negativas), al 150 %, con su barra abajo.
        var (segundo, barra) = ConBarra(BordeDeBarra.Abajo, 1.5, x0: -2560, y0: -200, ancho: 2560, alto: 1440);
        var icono = R(-300, 1240 - 200 - 50, 36, 36);
        var lugar = Colocacion.Colocar(segundo, barra, icono, Ancho, 500, Margen);
        Assert.Equal(BordeDeBarra.Abajo, lugar.Borde);
        Assert.Equal(588, lugar.Rect.Ancho);
        Assert.Equal(-18, lugar.Rect.Derecha);            // a 18 px (12 DIP al 150 %) del borde derecho de ese monitor
        Assert.Equal(segundo.Trabajo.Abajo - 18, lugar.Rect.Abajo);
        Assert.True(lugar.Rect.Izquierda >= segundo.Trabajo.Izquierda);
        // La barra del principal (otro monitor) no cuenta: el borde sale del área de trabajo de este.
        var principal = R(0, 1032, 1920, 48);
        Assert.Equal(BordeDeBarra.Abajo, Colocacion.Borde(segundo, principal, icono));
    }

    [Fact]
    public void Barra_que_se_oculta_sola()
    {
        // No reserva sitio: el área de trabajo es el monitor entero.
        var m = R(0, 0, 1920, 1080);
        var monitor = new MonitorFisico(m, m, 1);
        // A la vista (al pulsar el icono): el panel no la tapa.
        var visible = R(0, 1032, 1920, 48);
        var lugar = Colocacion.Colocar(monitor, visible, R(1800, 1044, 24, 24), Ancho, 500, Margen);
        Assert.Equal(BordeDeBarra.Abajo, lugar.Borde);
        Assert.Equal(1032 - 12, lugar.Rect.Abajo);
        // Escondida: asoma 2 px; sigue diciendo el borde.
        var escondida = R(0, 1078, 1920, 48);
        Assert.Equal(BordeDeBarra.Abajo, Colocacion.Borde(monitor, escondida, null));
        Assert.Equal(BordeDeBarra.Derecha, Colocacion.Borde(monitor, R(1918, 0, 48, 1080), null));
        Assert.Equal(BordeDeBarra.Arriba, Colocacion.Borde(monitor, R(0, -46, 1920, 48), null));
        // Sin barra conocida, el lado más cercano al icono.
        Assert.Equal(BordeDeBarra.Izquierda, Colocacion.Borde(monitor, null, R(4, 900, 24, 24)));
    }

    [Fact]
    public void Si_no_cabe_se_ve_el_principio()
    {
        var (monitor, barra) = ConBarra(BordeDeBarra.Abajo, alto: 600);
        var lugar = Colocacion.Colocar(monitor, barra, null, Ancho, 900, Margen);
        Assert.Equal(12, lugar.Rect.Arriba);
    }

    [Theory]
    [InlineData(1032, 1.0, 720)]     // 1920 × 1080 con la barra: manda panel-alto-max
    [InlineData(720, 1.0, 696)]      // 768 de alto con barra de 48: 720 - 24
    [InlineData(720, 1.25, 552)]     // 576 DIP - 24 = 552, entero en px: 690
    [InlineData(1000, 1.75, 547.4285714285714)] // 571,43 - 24 = 547,43 → 958 px / 1,75
    public void Alto_maximo(int areaPx, double escala, double esperado)
    {
        var alto = Colocacion.AltoMaximo(R(0, 0, 1000, areaPx), escala, AltoMax, Margen);
        Assert.Equal(esperado, alto, 9);
        // Siempre en un píxel físico entero.
        Assert.Equal(Math.Round(alto * escala), alto * escala, 9);
    }
}
