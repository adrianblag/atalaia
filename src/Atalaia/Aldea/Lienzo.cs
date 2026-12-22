using Atalaia.Motor;

namespace Atalaia.Aldea;

/// <summary>
/// Un búfer a 1 píxel de arte con las primitivas de la aldea: el port de <c>Lienzo</c> de
/// <c>design/ventana/base/kit.js</c>. Los colores entran como 0xRRGGBB y se guardan opacos (0xFFRRGGBB, como el
/// motor); 0 es transparente. Todo recorta solo en los bordes.
/// </summary>
/// <remarks>
/// Con máscara (<see cref="Tras"/>), <see cref="P"/>, <see cref="R"/> y <see cref="Copiar"/> solo pintan donde deja: así
/// lo que se mueve queda detrás de lo que tiene delante. La vista comparte los píxeles con su lienzo.
/// </remarks>
internal sealed class Lienzo
{
    private readonly byte[]? _mascara;

    public Lienzo(int w, int h)
    {
        W = w;
        H = h;
        Px = new uint[w * h];
    }

    private Lienzo(Lienzo de, byte[] mascara)
    {
        W = de.W;
        H = de.H;
        Px = de.Px;
        _mascara = mascara;
    }

    public int W { get; }

    public int H { get; }

    public uint[] Px { get; }

    /// <summary>Los mismos píxeles, pero solo se pinta donde la máscara (una por píxel) no es 0.</summary>
    public Lienzo Tras(byte[] mascara) => new(this, mascara);

    public Lienzo P(int x, int y, uint c)
    {
        if ((uint)x < (uint)W && (uint)y < (uint)H)
        {
            var i = y * W + x;
            if (_mascara is null || _mascara[i] != 0) Px[i] = c | 0xFF000000;
        }
        return this;
    }

    /// <summary>Vuelve transparente un píxel.</summary>
    public Lienzo Borrar(int x, int y)
    {
        if ((uint)x < (uint)W && (uint)y < (uint)H) Px[y * W + x] = 0;
        return this;
    }

    /// <summary>El píxel guardado (con su alfa), o 0 fuera del lienzo.</summary>
    public uint Lee(int x, int y) => (uint)x < (uint)W && (uint)y < (uint)H ? Px[y * W + x] : 0;

    /// <summary>Rectángulo relleno.</summary>
    public Lienzo R(int x, int y, int w, int h, uint c)
    {
        int x0 = Math.Max(0, x), x1 = Math.Min(W, x + w), y1 = Math.Min(H, y + h);
        if (x1 <= x0) return this;
        c |= 0xFF000000;
        for (var j = Math.Max(0, y); j < y1; j++)
        {
            if (_mascara is null) Px.AsSpan(j * W + x0, x1 - x0).Fill(c);
            else
                for (var i = j * W + x0; i < j * W + x1; i++)
                    if (_mascara[i] != 0) Px[i] = c;
        }
        return this;
    }

    public Lienzo Marco(int x, int y, int w, int h, uint c) =>
        R(x, y, w, 1, c).R(x, y + h - 1, w, 1, c).R(x, y, 1, h, c).R(x + w - 1, y, 1, h, c);

    /// <summary>Caja con borde y las esquinas recortadas.</summary>
    public Lienzo Caja(int x, int y, int w, int h, uint c, uint borde) =>
        R(x + 1, y, w - 2, h, borde).R(x, y + 1, w, h - 2, borde).R(x + 1, y + 1, w - 2, h - 2, c);

    public Lienzo Elipse(int cx, int cy, int rx, int ry, uint c)
    {
        for (var y = -ry; y <= ry; y++)
        {
            var a = (int)Math.Floor(rx * Math.Sqrt(Math.Max(0, 1 - (double)(y * y) / (ry * ry))));
            R(cx - a, cy + y, 2 * a + 1, 1, c);
        }
        return this;
    }

    /// <summary>Degradado por franjas con tramado entre ellas, nunca suave. <paramref name="banda"/>: qué parte de cada franja va tramada con la siguiente.</summary>
    public Lienzo Franjas(int x, int y, int w, int h, ReadOnlySpan<uint> colores, double banda)
    {
        var n = colores.Length;
        var alto = (double)h / n;
        for (var j = 0; j < h; j++)
        {
            var i = Math.Min(n - 1, (int)Math.Floor(j / alto));
            var f = j / alto - i;
            var siguiente = colores[Math.Min(n - 1, i + 1)];
            var densidad = (f - (1 - banda)) / banda;
            R(x, y + j, w, 1, colores[i]);
            if (densidad <= 0) continue;
            for (var k = 0; k < w; k++)
                if (Azar.Trama(x + k, y + j, densidad * 0.94)) P(x + k, y + j, siguiente);
        }
        return this;
    }

    /// <summary>Un dibujo escrito a mano: filas de caracteres con su color; el punto (y lo que no está en la paleta) es transparente.</summary>
    public Lienzo Filas(ReadOnlySpan<string> filas, ReadOnlySpan<(char Letra, uint Color)> paleta, int x, int y, bool espejo = false)
    {
        for (var j = 0; j < filas.Length; j++)
        {
            var fila = filas[j];
            for (var i = 0; i < fila.Length; i++)
            {
                var k = fila[espejo ? fila.Length - 1 - i : i];
                if (k == '.') continue;
                foreach (var (letra, color) in paleta)
                    if (letra == k) { P(x + i, y + j, color); break; }
            }
        }
        return this;
    }

    /// <summary>Estampa otro lienzo (lo transparente no pinta).</summary>
    public Lienzo Copiar(Lienzo o, int x, int y) => Copiar(o.Px, o.W, o.H, x, y, false);

    /// <summary>Estampa una imagen horneada del motor, sin mirar su ancla.</summary>
    public Lienzo Copiar(Horneado o, int x, int y, bool espejo = false) => Copiar(o.Pixeles, o.Ancho, o.Alto, x, y, espejo);

    public Lienzo Copiar(uint[] px, int w, int h, int x, int y, bool espejo)
    {
        for (var j = Math.Max(0, -y); j < h && y + j < H; j++)
            for (var i = Math.Max(0, -x); i < w && x + i < W; i++)
            {
                var v = px[j * w + (espejo ? w - 1 - i : i)];
                if (v == 0) continue;
                var k = (y + j) * W + x + i;
                if (_mascara is null || _mascara[k] != 0) Px[k] = v;
            }
        return this;
    }

    /// <summary>Rodea lo opaco con un píxel (para dibujos hechos en un lienzo aparte).</summary>
    public Lienzo Contorno(uint c)
    {
        c |= 0xFF000000;
        var o = (uint[])Px.Clone();
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
            {
                var i = y * W + x;
                if (o[i] != 0) continue;
                if ((x > 0 && o[i - 1] != 0) || (x < W - 1 && o[i + 1] != 0) || (y > 0 && o[i - W] != 0) || (y < H - 1 && o[i + W] != 0)) Px[i] = c;
            }
        return this;
    }

    /// <summary>Luz pequeña (una bombilla): óvalo de dos niveles con el anillo de fuera tramado, sin quemar lo que hay.</summary>
    public Lienzo Luz(int cx, int cy, int rx, int ry, uint c, double fuerza)
    {
        for (var y = Math.Max(0, cy - ry); y <= Math.Min(H - 1, cy + ry); y++)
            for (var x = Math.Max(0, cx - rx); x <= Math.Min(W - 1, cx + rx); x++)
            {
                double u = (double)(x - cx) / rx, v = (double)(y - cy) / ry, d = u * u + v * v;
                if (d >= 1) continue;
                var f = d < 0.22 ? fuerza : d < 0.55 ? fuerza * 0.6 : Azar.Trama(x, y, (1 - d) * 1.6) ? fuerza * 0.34 : 0;
                if (f != 0) Hacia(y * W + x, c, f * 0.8);
            }
        return this;
    }

    /// <summary>
    /// Halo de luz tramado, en cuatro pasos y sin aro. <paramref name="fuera"/>: los píxeles que no toca (los carteles, que
    /// se tienen que leer igual a cualquier hora).
    /// </summary>
    public Lienzo Halo(int cx, int cy, int rx, int ry, uint c, double fuerza, byte[]? fuera = null)
    {
        for (var y = Math.Max(0, cy - ry); y <= Math.Min(H - 1, cy + ry); y++)
            for (var x = Math.Max(0, cx - rx); x <= Math.Min(W - 1, cx + rx); x++)
            {
                double u = (double)(x - cx) / rx, v = (double)(y - cy) / ry, d = Math.Sqrt(u * u + v * v);
                if (d >= 1) continue;
                var q = (1 - d) * 4.4;
                var b = (int)Math.Floor(q);
                var paso = Math.Min(4, b + (Azar.Trama(x, y, q - b) ? 1 : 0));
                var i = y * W + x;
                if (paso == 0 || (fuera is not null && fuera[i] != 0)) continue;
                Hacia(i, c, fuerza * paso / 4 * 0.8);
            }
        return this;
    }

    /// <summary>Tiñe una zona hacia un color, con la misma fuerza en toda ella. Lo transparente no se toca.</summary>
    public Lienzo Tenir(int x, int y, int w, int h, uint c, double fuerza)
    {
        for (var j = Math.Max(0, y); j < Math.Min(H, y + h); j++)
            for (var i = Math.Max(0, x); i < Math.Min(W, x + w); i++) Hacia(j * W + i, c, fuerza);
        return this;
    }

    private void Hacia(int i, uint c, double f)
    {
        var v = Px[i];
        if (v == 0) return;
        int r = (int)(v >> 16 & 255), g = (int)(v >> 8 & 255), b = (int)(v & 255);
        int r1 = (int)(c >> 16 & 255), g1 = (int)(c >> 8 & 255), b1 = (int)(c & 255);
        Px[i] = 0xFF000000 | (uint)Azar.Redondo(r + (r1 - r) * f) << 16 | (uint)Azar.Redondo(g + (g1 - g) * f) << 8 | (uint)Azar.Redondo(b + (b1 - b) * f);
    }
}
