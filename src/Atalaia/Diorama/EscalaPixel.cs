using System.Collections.Immutable;

namespace Atalaia.Diorama;

/// <summary>
/// La regla del píxel (ESQUEMA §3) y la de las medidas (§13). Todo redondea con los medios hacia arriba
/// (<see cref="MidpointRounding.AwayFromZero"/>): el redondeo por defecto de .NET, al par, daría 2 en vez de 3 a 125 %.
/// La escala es la de WPF (<c>DpiScale.DpiScaleX</c> = ppp / 96).
/// </summary>
public static class EscalaPixel
{
    public const int Base = 2;

    /// <summary>P, los píxeles físicos de un píxel de arte: round(2 × escala). 100 % → 2, 125 % → 3, 150 % → 3, 175 % → 4.</summary>
    public static int P(double escala) => Math.Max(1, (int)Math.Round(Base * Validar(escala), MidpointRounding.AwayFromZero));

    /// <summary>P desde los ppp del monitor (96 = 100 %).</summary>
    public static int PDesdePpp(int ppp) => P(ppp / 96.0);

    /// <summary>Media P, para las miniaturas de Ajustes: max(1, round(P / 2)). 1, 2, 2 y 2 a 100, 125, 150 y 175 %.</summary>
    public static int MediaP(int p) => Math.Max(1, (int)Math.Round(p / 2.0, MidpointRounding.AwayFromZero));

    /// <summary>
    /// Una medida en DIP a píxeles físicos enteros: round(v × escala). Cada medida por separado: un margen de
    /// 2 + 2 DIP son 3 + 3 px a 125 %, no 5 (WPF con UseLayoutRounding suma antes y redondea al par).
    /// </summary>
    public static int Fisicos(double dip, double escala) => (int)Math.Round(dip * Validar(escala), MidpointRounding.AwayFromZero);

    /// <summary>La medida en DIP ya redondeada a píxeles físicos: round(v × escala) / escala. 10 DIP a 125 % = 10,4 (13 px).</summary>
    public static double Redondear(double dip, double escala) => Fisicos(dip, escala) / escala;

    /// <summary>n unidades P (<c>tokens.pixels</c>, glifos) en DIP: n × P / escala.</summary>
    public static double UnidadesPEnDip(int n, double escala) => n * P(escala) / escala;

    /// <summary>
    /// Lo que mide en DIP una imagen de <paramref name="pixelesArte"/> píxeles de arte ampliada P veces:
    /// una habitación de 56 mide 112 DIP a 100 % y 150 %, 134,4 a 125 % y 128 a 175 %.
    /// </summary>
    public static double ArteEnDip(int pixelesArte, double escala) => pixelesArte * P(escala) / escala;

    private static double Validar(double escala) =>
        double.IsFinite(escala) && escala > 0 ? escala : throw new ArgumentOutOfRangeException(nameof(escala), escala, "La escala tiene que ser positiva");
}

/// <summary>
/// Las medidas de los tokens ya redondeadas para la escala de una ventana (ESQUEMA §13): <c>Medida.*</c> y
/// <c>Pixel.*</c> en DIP. Se calculan una vez por ventana y se rehacen con DpiChanged; <c>UseLayoutRounding</c> queda solo como red.
/// </summary>
public sealed class MedidasRedondeadas
{
    private MedidasRedondeadas(double escala, ImmutableDictionary<string, double> medidas, ImmutableDictionary<string, double> unidadesP)
    {
        Escala = escala;
        P = EscalaPixel.P(escala);
        Medidas = medidas;
        UnidadesP = unidadesP;
    }

    public static MedidasRedondeadas Calcular(Tokens tokens, double escala) => new(
        escala,
        tokens.Medidas.ToImmutableDictionary(m => m.Key, m => EscalaPixel.Redondear(m.Value, escala), StringComparer.Ordinal),
        tokens.Pixeles.ToImmutableDictionary(m => m.Key, m => EscalaPixel.UnidadesPEnDip(m.Value, escala), StringComparer.Ordinal));

    public double Escala { get; }

    public int P { get; }

    /// <summary>Id de <c>tokens.sizes</c> → DIP redondeados a píxeles físicos.</summary>
    public ImmutableDictionary<string, double> Medidas { get; }

    /// <summary>Id de <c>tokens.pixels</c> → DIP (n × P / escala).</summary>
    public ImmutableDictionary<string, double> UnidadesP { get; }

    public double Medida(string id) => Medidas[id];

    public double Pixel(string id) => UnidadesP[id];
}
