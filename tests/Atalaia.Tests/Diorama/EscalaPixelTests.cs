using Atalaia.Diorama;

namespace Atalaia.Tests.Diorama;

public class EscalaPixelTests
{
    [Theory]
    [InlineData(1.0, 2)]
    [InlineData(1.25, 3)]
    [InlineData(1.5, 3)]
    [InlineData(1.75, 4)]
    [InlineData(2.0, 4)]
    [InlineData(2.25, 5)]
    [InlineData(2.5, 5)]
    [InlineData(3.0, 6)]
    public void P_redondea_los_medios_hacia_arriba(double escala, int p) => Assert.Equal(p, EscalaPixel.P(escala));

    [Theory]
    [InlineData(96, 2)]
    [InlineData(120, 3)]
    [InlineData(144, 3)]
    [InlineData(168, 4)]
    [InlineData(192, 4)]
    public void P_desde_los_ppp(int ppp, int p) => Assert.Equal(p, EscalaPixel.PDesdePpp(ppp));

    [Fact]
    public void El_redondeo_por_defecto_de_NET_daria_otro_P()
    {
        // Por eso la regla lleva AwayFromZero: al par, 125 % daría 2 y 175 % daría 4 por casualidad.
        Assert.Equal(2, (int)Math.Round(2 * 1.25));
        Assert.Equal(3, EscalaPixel.P(1.25));
    }

    [Theory]
    [InlineData(1.0, 1)]
    [InlineData(1.25, 2)]
    [InlineData(1.5, 2)]
    [InlineData(1.75, 2)]
    [InlineData(2.25, 3)]
    public void Media_P_de_las_miniaturas(double escala, int pm) => Assert.Equal(pm, EscalaPixel.MediaP(EscalaPixel.P(escala)));

    [Theory]
    [InlineData(10, 1.0, 10)]
    [InlineData(10, 1.25, 13)]
    [InlineData(2, 1.25, 3)]
    [InlineData(3, 1.5, 5)]
    [InlineData(1, 1.75, 2)]
    [InlineData(392, 1.75, 686)]
    public void Cada_medida_a_pixeles_fisicos(double dip, double escala, int fisicos) =>
        Assert.Equal(fisicos, EscalaPixel.Fisicos(dip, escala));

    [Fact]
    public void Los_margenes_se_redondean_uno_a_uno()
    {
        // 2 + 2 DIP a 125 %: 3 + 3 px, no los 5 de sumar antes de redondear.
        Assert.Equal(6, EscalaPixel.Fisicos(2, 1.25) + EscalaPixel.Fisicos(2, 1.25));
        Assert.Equal(5, EscalaPixel.Fisicos(2 + 2, 1.25));
        Assert.Equal(10.4, EscalaPixel.Redondear(10, 1.25), precision: 10);
    }

    [Theory]
    [InlineData(1.0, 112)]
    [InlineData(1.25, 134.4)]
    [InlineData(1.5, 112)]
    [InlineData(1.75, 128)]
    public void Una_habitacion_en_DIP(double escala, double dip) => Assert.Equal(dip, EscalaPixel.ArteEnDip(56, escala), precision: 10);

    [Fact]
    public void Escala_no_valida() => Assert.Throws<ArgumentOutOfRangeException>(() => EscalaPixel.P(0));

    [Fact]
    public void Medidas_redondeadas_de_una_ventana()
    {
        var tokens = CargadorDiorama.CargarContrato().Tokens;
        var m = MedidasRedondeadas.Calcular(tokens, 1.25);
        Assert.Equal(3, m.P);
        Assert.Equal(tokens.Medidas.Count, m.Medidas.Count);
        Assert.Equal(0.8, m.Medida("tarjeta-alza"), precision: 10); // 1 DIP → 1 px (1,25 redondea a 1) = 0,8 DIP
        Assert.Equal(392.0, m.Medida("panel-ancho"), precision: 10); // 490 px exactos
        Assert.Equal(4 * 3 / 1.25, m.Pixel("barra-alto"), precision: 10);
        foreach (var (id, v) in tokens.Medidas)
            Assert.Equal(EscalaPixel.Fisicos(v, 1.25), m.Medida(id) * 1.25, precision: 9);
    }
}
