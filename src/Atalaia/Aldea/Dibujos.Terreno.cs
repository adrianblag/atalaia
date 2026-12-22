using static Atalaia.Aldea.Azar;

namespace Atalaia.Aldea;

// El suelo de la aldea (hierba, bancales, caminos) y lo que crece o se deja en él.
internal sealed partial class Dibujos
{
    private static readonly uint[] PastoDeVerano = [0xC3DC78, 0x92C25C, 0x6FA94F, 0x4F8D49, 0x3A7043];
    private static readonly uint[] PiedraDeBancal = [0xA7A8B4, 0x9697A8, 0xB7B6BC, 0x898BA0, 0xA39E9C];
    private static readonly uint[] PiedraDeLosa = [0xD8CFBE, 0xC4BCB2, 0xE2DAC8, 0xB3ACAC];
    private static readonly uint[] HojasSecas = [0xE58B3A, 0xC2542C, 0xF6C558];
    private static readonly uint[] HojasCaidas = [0xD9742A, 0xF6C558, 0xA8482C];
    private static readonly uint[] FloresDelPrado = [0xFFFFFF, 0xFFE27A, 0xF3A6C4];

    public static readonly uint[] Tojo = [0xF4CE4B, 0xD9A62B, 0xFFF0A0];
    public static readonly uint[] Brezos = [0xB884C9, 0x8E5FAA, 0xE3BDEB];

    /// <summary>Hierba entre dos perfiles: matas de luz y de sombra con borde tramado, sin puntos sueltos.</summary>
    public void Hierba(Lienzo L, int x0, int x1, Func<int, int> arriba, Func<int, int> abajo, double d, int s, double matas = 0.5, int hondo = 9)
    {
        var pasto = Pasto;
        var C = new uint[5];
        for (var i = 0; i < 5; i++) C[i] = Amb(pasto[i], d);
        uint frio0 = Amb(0xA9C4A4, d), frio1 = Amb(0x8BAE8C, d);
        var nieva = Nieva;
        for (var x = x0; x < x1; x++)
        {
            int a = arriba(x), b = Math.Min(L.H, abajo(x));
            for (var y = Math.Max(0, a); y < b; y++)
            {
                var k = y - a;
                var n = Ruido(x / 26.0, y / 8.0, s) * 0.72 + Ruido(x / 8.0, y / 3.0, s + 5) * 0.28;
                var luz = (n - 0.6) * 5 + Math.Max(0, 1 - k / 6.0) * 1.1;
                var sombra = (0.36 - n) * 5 + Math.Max(0, (double)(y - b + hondo) / hondo) * 0.9;
                L.P(x, y, k == 0 || (k == 1 && Picadillo(x >> 1, a, s) > 0.45) ? C[0]
                    : nieva && k > 3 && Trama(x, y, (n - 0.69) * 6) ? (Picadillo(x, y, 4) > 0.6 ? frio1 : frio0)
                    : Trama(x, y, luz) ? C[1] : Trama(x, y, sombra) ? C[3] : C[2]);
            }
        }
        var az = new Azar(s + 40);
        var cuantas = Redondo((x1 - x0) * matas);
        for (var i = 0; i < cuantas; i++)
        {
            var x = x0 + (int)Math.Floor(az.Otro() * (x1 - x0));
            int a = arriba(Lim(x, x0, x1 - 1)), b = abajo(Lim(x, x0, x1 - 1));
            var y = a + 3 + (int)Math.Floor(az.Otro() * Math.Max(1, b - a - 6));
            if (y >= b - 2) continue;
            if (az.Otro() > 0.42)
            {
                if (nieva) L.P(x, y, frio1).P(x + 1, y - 1, frio0).P(x + 2, y, frio1);
                else L.P(x, y, C[1]).P(x + 1, y - 1, C[0]).P(x + 2, y, C[1]).P(x + 1, y, C[3]);
            }
            else L.R(x, y, 3, 1, C[3]).P(x + 1, y - 1, C[1]);
            if (Epoca == Epoca.Otono && Picadillo(x, y, 9) > 0.3) L.R(x + 2, y + 1, 2, 1, Amb(HojasSecas[i % 3], d)).P(x - 2, y, Amb(HojasCaidas[i % 3], d));
            if (Epoca == Epoca.Primavera && Picadillo(x, y, 9) > 0.45) L.P(x + 1, y - 2, Amb(FloresDelPrado[i % 3], d)).P(x + 3, y - 1, Amb(FloresDelPrado[(i + 1) % 3], d));
        }
    }

    /// <summary>Muro de piedra seca que sigue un perfil: lo que sujeta cada bancal. <paramref name="hueco"/>: por donde pasa el camino.</summary>
    public void Bancal(Lienzo L, int x0, int x1, Func<int, int> arriba, int alto, double d, int s, Func<int, bool> hueco)
    {
        uint A(uint c) => Amb(c, d);
        for (var x = x0; x < x1; x++)
            if (!hueco(x)) L.R(x, arriba(x), 1, alto + 1, A(0x4A4660));
        for (int f = 0, y = 0; y < alto; f++)
        {
            var hh = Math.Min(alto - y, f > 0 ? 3 : 4);
            for (int x = x0 - (int)Math.Floor(Picadillo(f, 2, s) * 6), n = 0; x < x1; n++)
            {
                var an = 4 + (int)Math.Floor(Picadillo(n, f, s) * 5);
                if (!hueco(x) && !hueco(x + an - 1))
                {
                    var Y = arriba(Lim(x + (an >> 1), x0, x1 - 1)) + y;
                    L.R(x, Y, an - 1, hh - 1, A(PiedraDeBancal[(int)Math.Floor(Picadillo(n, f, s + 3) * 5)])).R(x, Y, an - 1, 1, A(0xCDCCCB));
                    if (Picadillo(n, f, s + 8) > 0.86) L.R(x, Y + hh - 2, 2, 1, A(0x6F9A58));
                }
                x += an;
            }
            y += hh;
        }
        var sombra = Amb(0x24304A, d);
        for (var x = x0; x < x1; x++)
        {
            if (hueco(x)) continue;
            var Y = arriba(x);
            var r = Picadillo(x, 9, s);
            L.P(x, Y - 1, A(PastoDeVerano[0]));
            if (r > 0.45) L.P(x, Y, A(PastoDeVerano[1]));
            if (r > 0.8) L.P(x, Y + 1, A(PastoDeVerano[2]));
            L.Tenir(x, Y + alto + 1, 1, 2, sombra, 0.34);
        }
    }

    /// <summary>Una losa: tres filas con las esquinas comidas, luz arriba y canto abajo.</summary>
    private void Losa(Lienzo L, int x, int y, int w, int s, double d)
    {
        uint A(uint k) => Amb(k, d);
        var c = A(PiedraDeLosa[(int)Math.Floor(Picadillo(x, y, s) * 4)]);
        if (w < 3) { L.R(x, y + 1, w, 2, c); return; }
        L.R(x, y, w, 3, c).R(x + 1, y, w - 2, 1, A(0xF1EADB)).R(x + 1, y + 2, w - 2, 1, A(0xA39A98));
        var junta = A(Verde(0x7C9158));
        L.P(x, y, junta).P(x + w - 1, y, junta).P(x, y + 2, junta).P(x + w - 1, y + 2, junta);
        if (w > 5 && Picadillo(x, y, s + 2) > 0.7) L.P(x + 2, y + 1, A(0x9A9196));
    }

    /// <summary>Camino de losas cuesta arriba: su centro en cada y, y su ancho, de w0 (arriba) a w1 (abajo).</summary>
    public void Camino(Lienzo L, int y0, int y1, Func<int, double> centro, int w0, int w1, double lejos = 0)
    {
        const int s = 21;
        (int W, int X, double D) En(int y)
        {
            var f = (double)(y - y0) / (y1 - y0);
            var w = Redondo(w0 + (w1 - w0) * f);
            return (w, Redondo(centro(y) - w / 2.0), lejos * (1 - f));
        }
        for (var y = y0; y < y1; y++)
        {
            var (w, x, d) = En(y);
            L.R(x, y, w, 1, Amb(Verde(0x7F9455), d));
            if (Picadillo(1, y, s) > 0.4) L.P(x - 1, y, Amb(Verde(0x6F8E4E), d));
            if (Picadillo(2, y, s) > 0.4) L.P(x + w, y, Amb(Verde(0x5F8248), d));
        }
        for (int y = y0, n = 0; y < y1; n++)
        {
            var (w, x, d) = En(y);
            if (w <= 7)
            {
                var an = Math.Max(3, w - n % 3);
                Losa(L, x + ((n & 1) != 0 ? w - an : 0), y, an, s, d);
                y += 3;
                continue;
            }
            var c = Redondo(w * ((n & 1) != 0 ? 0.38 : 0.6) + (Picadillo(n, 4, s) - 0.5) * 2);
            Losa(L, x, y, c, s, d);
            Losa(L, x + c + 1, y + (n % 3 == 0 ? 1 : 0), w - c - 1, s, d);
            y += 4;
        }
    }

    /// <summary>Senda llana que sigue el suelo: dos hiladas de losas con huecos por los que asoma la hierba.</summary>
    public void Senda(Lienzo L, int x0, int x1, Func<int, int> suelo, double d, int s)
    {
        var hierba = Amb(Verde(0x5F8248), d);
        for (int x = x0, n = 0; x < x1; n++)
        {
            var an = 5 + (int)Math.Floor(Picadillo(n, 0, s) * 5);
            var y = suelo(Lim(x + (an >> 1), x0, x1 - 1)) + (Picadillo(n, 1, s) > 0.6 ? 1 : 0);
            if (Picadillo(n, 2, s) > 0.08) { L.R(x, y + 3, an, 1, hierba); Losa(L, x, y, an, s, d); }
            if (Picadillo(n, 3, s) > 0.42)
            {
                var b = 3 + (int)Math.Floor(Picadillo(n, 4, s) * 4);
                L.R(x + 2, y + 7, b, 1, hierba);
                Losa(L, x + 2, y + 4, b, s + 1, d);
            }
            x += an + 1 + (Picadillo(n, 5, s) > 0.75 ? 2 : 0);
        }
    }

    public void Escalera(Lienzo L, int cx, int y, int w, int peldanos, double d)
    {
        uint A(uint c) => Amb(c, d);
        var x = Redondo(cx - w / 2.0);
        L.R(x - 3, y - 1, w + 6, peldanos * 3 + 2, A(0x4A4660));
        for (var i = 0; i < peldanos; i++) L.R(x, y + i * 3, w, 1, A(0xEFE8D8)).R(x, y + i * 3 + 1, w, 1, A(0xC4BCB2)).R(x, y + i * 3 + 2, w, 1, A(0x8F8890));
        foreach (var X in (ReadOnlySpan<int>)[x - 3, x + w])
            L.R(X, y - 2, 3, peldanos * 3 + 2, A(0xA7A8B4)).R(X, y - 2, 3, 1, A(0xCDCCCB)).R(X + 2, y, 1, peldanos * 3, A(0x898BA0));
    }

    /* ── plantas ── */

    /// <summary>Mata de flores grandes; <paramref name="c"/> son su color, su sombra y su luz.</summary>
    public void Hortensia(Lienzo L, int x, int y, uint[] c, int r)
    {
        L.Elipse(x, y - r, r + 2, r, Amb(0x2F6A45)).Elipse(x - 1, y - r - 1, r, r - 1, Amb(0x4C9155));
        ReadOnlySpan<(int, int)> flores = [(-r, -2), (0, -r - 1), (r - 1, -3), (-2, -1), (2, -r + 1)];
        for (var n = 0; n < flores.Length; n++)
        {
            var (i, j) = flores[n];
            L.R(x + i - 1, y + j - 2, 3, 3, Amb((n & 1) != 0 ? c[1] : c[0])).P(x + i - 1, y + j - 2, Amb(c[2])).P(x + i + 1, y + j, Amb(Mezcla(c[1], O, 0.25)));
        }
    }

    public void Brezo(Lienzo L, int x, int y, uint[] c, int n, double d = 0)
    {
        var az = new Azar(x * 7 + y);
        for (var i = 0; i < n; i++)
        {
            int X = x + (int)Math.Floor(az.Otro() * n * 1.3), Y = y - (int)Math.Floor(az.Otro() * 3);
            L.P(X, Y + 1, Amb(0x4C8A4C, d)).P(X, Y, Amb(c[i % 2], d)).P(X, Y - 1, Amb(i % 3 != 0 ? c[0] : c[2], d));
        }
    }

    /// <summary>Árbol de copa redonda, con los colores de la época. (x, y) = pie.</summary>
    public void Arbol(Lienzo L, int x, int y, int r, double d = 0, int? semilla = null) =>
        Nevar(L, x, y, r * 5, r * 5, (B, X, Y) => ArbolSinNieve(B, X, Y, r, d, semilla ?? x + 1), d);

    private void ArbolSinNieve(Lienzo L, int x, int y, int r, double d, int semilla)
    {
        var c = Copa ?? [0x3C7A4A, 0x5A9A56, 0x86BE68];
        uint A(uint k) => Amb(k, d);
        var a = new Azar(semilla);
        var alto = Redondo(r * 1.1);
        L.R(x - 1, y - alto, Math.Max(2, r >> 2), alto + 1, A(0x6B4630)).P(x - 1, y - 1, A(0x8A5E40));
        var cy = y - alto - Redondo(r * 0.6);
        ReadOnlySpan<(double, double)> sombra = [(0, 0), (-0.55, 0.25), (0.55, 0.25), (-0.25, -0.35), (0.3, -0.3)], cara = [(0, -0.1), (-0.5, 0.12), (0.45, 0.1), (-0.25, -0.42)];
        for (var n = 0; n < sombra.Length; n++)
        {
            var R = Redondo(r * (n > 0 ? 0.62 : 0.85));
            L.Elipse(Redondo(x + sombra[n].Item1 * r), Redondo(cy + sombra[n].Item2 * r), R, R, A(c[0]));
        }
        foreach (var (i, j) in cara)
        {
            var R = Redondo(r * 0.5);
            L.Elipse(Redondo(x + i * r) - 1, Redondo(cy + j * r) - 1, R, R, A(c[1]));
        }
        var medio = A(c[1]) | 0xFF000000;
        for (var i = 0; i < r * 1.6; i++)
        {
            int X = Redondo(x - r * 0.9 + a.Otro() * r * 1.4), Y = Redondo(cy - r * 0.8 + a.Otro() * r);
            if (L.Lee(X, Y) == medio) L.R(X, Y, 2, 1, A(c[2]));
        }
    }

    /// <summary>Pino por pisos. (x, y) = pie del tronco.</summary>
    public void Pino(Lienzo L, int x, int y, int h, double d = 0) => Nevar(L, x, y, h + 8, h + 14, (B, X, Y) => PinoSinNieve(B, X, Y, h, Pinocha, d), d);

    private void PinoSinNieve(Lienzo L, int x, int y, int h, uint[]? colores, double d = 0)
    {
        uint A(uint k) => Amb(k, d);
        var c = colores ?? [0x2F6B4F, 0x3F8560, 0x5BA070];
        var ancho = Math.Max(3, Redondo(h * 0.36));
        var pie = Redondo(h * 0.2);
        L.R(x, y - pie, Math.Max(1, h >> 4), pie + 1, A(0x5A3A28));
        var pisos = Math.Max(2, Redondo(h / 7.0));
        for (var k = 0; k < pisos; k++)
        {
            int y0 = y - h + Redondo(k * h * 0.8 / pisos), hh = Redondo(h * 0.8 / pisos) + 2, a = Redondo(ancho * (k + 1.3) / (pisos + 0.6));
            for (var j = 0; j < hh; j++)
            {
                int m = Redondo((double)(a * j) / hh), luz = (int)Math.Ceiling(m * 0.2);
                L.R(x - m, y0 + j, 2 * m + 1, 1, A(c[1])).R(x + luz, y0 + j, m - luz + 1, 1, A(c[0]));
                if (m > 0) L.P(x - m, y0 + j, A(c[2]));
            }
        }
    }

    /* ── enseres: con su nieve en invierno ── */

    private void ConNieve(Lienzo L, int x, int y, Action<Lienzo, int, int> pinta) => Nevar(L, x, y, 90, 60, pinta);

    public void Tiesto(Lienzo L, int x, int y, uint[] c) => ConNieve(L, x, y, (B, X, Y) =>
    {
        B.R(X, Y - 4, 6, 4, Amb(O)).R(X + 1, Y - 4, 4, 3, Amb(0xC96F47)).R(X + 1, Y - 4, 4, 1, Amb(0xE89A6C)).R(X, Y - 7, 6, 3, Amb(0x4C9155));
        B.P(X + 1, Y - 8, Amb(c[0])).P(X + 4, Y - 8, Amb(c[0])).P(X + 2, Y - 7, Amb(c[2])).P(X + 5, Y - 6, Amb(c[1])).P(X, Y - 6, Amb(c[0]));
    });

    /// <summary>Una pila de leña de <paramref name="n"/> troncos de ancho.</summary>
    public void Lena(Lienzo L, int x, int y, int n) => ConNieve(L, x, y, (B, x0, y0) =>
    {
        for (var f = 0; f < 3; f++)
            for (var i = 0; i < n - (f == 2 ? 1 : 0); i++)
            {
                int X = x0 + i * 4 + (f == 2 ? 2 : 0), Y = y0 - 4 - f * 3;
                B.R(X, Y, 4, 4, Amb(O)).R(X + 1, Y + 1, 2, 2, Amb((i + f & 1) != 0 ? 0xD9A871u : 0xC08A55u)).P(X + 1, Y + 1, Amb(0xF0CD98));
            }
    });

    public void Barril(Lienzo L, int x, int y) => ConNieve(L, x, y, (B, X, Y) =>
        B.Caja(X, Y - 10, 8, 10, Amb(0xA8703F), Amb(O)).R(X + 1, Y - 9, 2, 8, Amb(0xC98D55)).R(X, Y - 8, 8, 1, Amb(0x5E6480)).R(X, Y - 3, 8, 1, Amb(0x5E6480)));

    /// <summary>Hórreo: pies de granito con tornarratos, cámara de madera y tejado de pizarra. 30 × 28.</summary>
    public void Horreo(Lienzo L, int px, int py, double d) => ConNieve(L, px, py, (B, x, y) =>
    {
        uint A(uint c) => Amb(c, d);
        foreach (var X in (ReadOnlySpan<int>)[x + 5, x + 21])
        {
            B.R(X - 1, y - 9, 6, 9, A(O)).R(X, y - 9, 4, 9, A(0xA3A9BD)).R(X, y - 9, 1, 9, A(0xC9CDDA));
            B.R(X - 3, y - 11, 10, 3, A(O)).R(X - 2, y - 10, 8, 1, A(0xC9CDDA));
        }
        B.R(x + 1, y - 22, 28, 12, A(O)).R(x + 2, y - 21, 26, 10, A(0x9A5B3C));
        for (var i = 0; i < 26; i += 3) B.R(x + 2 + i, y - 20, 1, 8, A(0x6B3A2C)).P(x + 3 + i, y - 20, A(0xC07E55));
        foreach (var X in (ReadOnlySpan<int>)[x + 2, x + 13, x + 25]) B.R(X, y - 21, 3, 10, A(0xA3A9BD)).R(X, y - 21, 1, 10, A(0xC9CDDA));
        B.R(x + 2, y - 12, 26, 1, A(0xC9CDDA));
        Pizarra(B, x - 1, y - 22, 32, 7, A, k: 1.3, s: 5);
        B.R(x + 8, y - 32, 1, 3, A(O)).R(x + 7, y - 31, 3, 1, A(O)).R(x + 22, y - 32, 1, 3, A(O)).R(x + 21, y - 31, 3, 1, A(O));
    });

    public void Pozo(Lienzo L, int px, int py) => ConNieve(L, px, py, (B, x, y) =>
    {
        B.R(x + 1, y - 20, 2, 13, Amb(0x6B4630)).R(x + 13, y - 20, 2, 13, Amb(0x6B4630));
        Pizarra(B, x - 2, y - 19, 20, 5, c => Amb(c), k: 1.4, s: 9);
        B.R(x + 7, y - 19, 1, 6, Amb(O)).R(x + 6, y - 13, 3, 3, Amb(0xC08A55)).R(x - 1, y - 8, 18, 8, Amb(O));
        Muro(B, x, y - 7, 16, 7, GranitoDeLaHora, semilla: 4, alto: 3, ancho: 5);
        B.R(x - 1, y - 9, 18, 2, Amb(0xC9CDDA));
    });

    /// <summary>La ropa tendida. Está con lo quieto: no se mueve.</summary>
    public void Tendal(Lienzo L, int x, int y, int w)
    {
        foreach (var X in (ReadOnlySpan<int>)[x, x + w]) L.R(X, y - 15, 1, 15, Amb(0x6B4630)).P(X, y - 16, Amb(O));
        int Cuerda(int i) => Redondo(Math.Sin((double)i / w * Math.PI) * 2);
        for (var i = 0; i <= w; i++) L.P(x + i, y - 14 + Cuerda(i), Amb(0xE9E2D0));
        ReadOnlySpan<(uint Color, int Ancho, int Alto)> ropa = [(0xE8785A, 5, 6), (0xF1EBDC, 6, 8), (0x5F80CF, 4, 5), (0xF2C94C, 5, 6), (0xF1EBDC, 4, 7)];
        var X0 = x + 3;
        for (var i = 0; i < ropa.Length; i++)
        {
            var (c, a, h) = ropa[i];
            if (X0 + a > x + w - 1) continue;
            int Y = y - 13 + Cuerda(X0 - x), viento = !Quieto && i % 4 == 0 ? 1 : 0;
            L.R(X0, Y, a, h, Amb(c)).R(X0 + viento, Y + h, a - 1, 1, Amb(Mezcla(c, O, 0.25))).P(X0, Y, Amb(O));
            X0 += a + 2;
        }
    }

    /// <summary>Palleiro: el montón de paja en cono alrededor de un palo.</summary>
    public void Palleiro(Lienzo L, int px, int py, double tamano = 1) => ConNieve(L, px, py, (B, x, y) =>
    {
        int h = Redondo(20 * tamano), r = Redondo(8 * tamano);
        B.R(x, y - h - 4, 1, 6, Amb(0x6B4630));
        for (var j = 0; j <= h; j++)
        {
            var f = (double)j / h;
            int a = Math.Max(1, Redondo(r * Math.Pow(f, 0.7) * (f > 0.88 ? 1 - (f - 0.88) * 1.6 : 1))), Y = y - h + j;
            B.R(x - a - 1, Y, 2 * a + 3, 1, Amb(O));
            for (var i = -a; i <= a; i++)
            {
                double n = Picadillo(i + 20, Y >> 1, 5), u = (double)i / a;
                B.P(x + i, Y, Amb(u < -0.35 ? (n > 0.6 ? 0xF7E29Au : 0xE9C766u) : u < 0.45 ? (n > 0.7 ? 0xC99A3Eu : 0xDDB553u) : n > 0.6 ? 0xA97B2Eu : 0xBE9040u));
            }
        }
        B.R(x - r, y + 1, 2 * r + 1, 1, Amb(O));
        foreach (var f in (ReadOnlySpan<double>)[0.35, 0.66])
        {
            var a = Redondo(r * Math.Pow(f, 0.7));
            B.R(x - a, y - h + Redondo(h * f), 2 * a + 1, 1, Amb(0xA97B2E));
        }
    });

    private static readonly string[] FilasDeVaca =
    [
        "..oooooooooo..........", ".ohhhhhhhhhhoo........", "o.occccccccccco..w.w..", "o.occcccccccccoo.owo..", "o.occccccccccccooccco.",
        "..occccccccccccccceco.", "..ocsccccsccooccccccco", "..osoo.ososo.occcccwwo", "..oso..ososo..oocwwwo.", "..oso..ososo....oooo..", "..ooo..ooooo..........",
    ];

    /// <summary>La vaca rubia de la aldea: pasta de día y de noche se recoge.</summary>
    public void Vaca(Lienzo L, int x, int y) =>
        L.Filas(FilasDeVaca, [('o', Amb(O)), ('c', Amb(0xD08F52)), ('h', Amb(0xEDB67A)), ('s', Amb(0xA86C3A)), ('w', Amb(0xF6E3C8)), ('e', Amb(O))], x, y - 11);

    /// <summary>La farola del camino, encendida o no.</summary>
    public void Farola(Lienzo L, int px, int py, bool encendida, double d) => ConNieve(L, px, py, (B, x, y) =>
    {
        uint A(uint c) => Amb(c, d);
        B.R(x + 2, y - 13, 1, 13, A(O)).R(x + 1, y - 1, 3, 1, A(O)).P(x + 3, y - 12, A(0x5E6480)).R(x + 1, y - 21, 3, 1, A(O));
        Farol(B, x, y - 20, encendida ? 0xFFD36Bu : null);
    });

    /// <summary>Farolillo de 5 × 7 con la esquina en (x, y); sin luz, apagado.</summary>
    private void Farol(Lienzo L, int x, int y, uint? luz)
    {
        var o = Amb(0x2A2740);
        L.R(x + 1, y, 3, 1, o).R(x, y + 1, 5, 1, o).R(x, y + 6, 5, 1, o).R(x, y + 1, 1, 5, o).R(x + 4, y + 1, 1, 5, o);
        L.R(x + 1, y + 2, 3, 4, luz ?? Amb(0x8B93A8));
        if (luz is not null) L.R(x + 2, y + 3, 1, 2, 0xFFF7D6);
    }
}
