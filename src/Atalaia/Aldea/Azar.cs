namespace Atalaia.Aldea;

/// <summary>
/// El azar con semilla y el ruido de la aldea, los mismos números que <c>design/ventana/base/kit.js</c>: con la misma
/// semilla sale siempre el mismo prado. Aquí también el redondeo de JavaScript (los medios, hacia arriba).
/// </summary>
internal sealed class Azar
{
    private static readonly byte[] Bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
    private uint _s;

    public Azar(int semilla)
    {
        _s = unchecked((uint)semilla * 2654435761);
        if (_s == 0) _s = 1;
    }

    /// <summary>El siguiente número, en [0, 1).</summary>
    public double Otro()
    {
        _s ^= _s << 13;
        _s ^= _s >> 17;
        _s ^= _s << 5;
        return _s / 4294967296.0;
    }

    /// <summary>Un número en [0, 1) que solo depende de sus tres enteros.</summary>
    public static double Picadillo(int x, int y, int s)
    {
        unchecked
        {
            var n = x * 374761393 + y * 668265263 + s * 1274126177;
            n = (n ^ (int)((uint)n >> 13)) * 1274126177;
            return (uint)(n ^ (int)((uint)n >> 16)) / 4294967296.0;
        }
    }

    /// <summary>Ruido suave en dos dimensiones, en [0, 1).</summary>
    public static double Ruido(double x, double y, int s)
    {
        int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
        double u = Suave(x - i), v = Suave(y - j);
        return (Picadillo(i, j, s) * (1 - u) + Picadillo(i + 1, j, s) * u) * (1 - v)
            + (Picadillo(i, j + 1, s) * (1 - u) + Picadillo(i + 1, j + 1, s) * u) * v;
    }

    public static double Suave(double f) => f * f * (3 - 2 * f);

    /// <summary>Si el tramado de densidad <paramref name="f"/> (0..1) pinta este píxel.</summary>
    public static bool Trama(int x, int y, double f) => f > (Bayer[(y & 3) * 4 + (x & 3)] + 0.5) / 16;

    public static int Redondo(double v) => (int)Math.Floor(v + 0.5);

    public static int Lim(int v, int a, int b) => Math.Max(a, Math.Min(b, v));
}
