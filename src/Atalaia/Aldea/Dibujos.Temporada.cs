using static Atalaia.Aldea.Azar;

namespace Atalaia.Aldea;

// La época del año: colores del campo, nieve y adornos (temporada.js). Los carteles, la letra y los colores de estado no cambian nunca.
internal sealed partial class Dibujos
{
    private static readonly uint[] ColorDeNieve = [0xFFFFFF, 0xE6EEF8, 0xC6D5E8];
    private static readonly uint[] HortensiaAzul = [0x7FA3E8, 0x5F80CF, 0xC9DAFF];
    private static readonly uint[] HortensiaRosa = [0xEE9ABF, 0xCC6F9F, 0xFFD3E4];
    private static readonly (uint Color, uint Brillo)[] Bombillas = [(0xF0523D, 0xFFC0A8), (0xFFC83D, 0xFFF3BF), (0x4FC46A, 0xCFFFD6), (0x5B9BFF, 0xD6E8FF)];
    private static readonly string[] FilasDeGorro = [".....ww", "..rrrww", ".rrrrd.", "rrrrrd.", "wwwwwww"];
    private static readonly string[] FilasDeCalabaza = ["....v...", "...vv...", ".aababa.", "aababbab", "cababbac", ".cacbac."];
    private static readonly string[] FilasDeCorona = ["..vvv..", ".vgvgv.", "vg...vv", "vv...gv", "vg...vv", ".vvrvv.", "..rrr.."];

    /// <summary>Navidad también es invierno: hay nieve en las dos.</summary>
    public bool Nieva => Epoca is Epoca.Navidad or Epoca.Invierno;

    private uint[] Pasto => Epoca switch
    {
        Epoca.Navidad or Epoca.Invierno => [0xFFFFFF, 0xF1F6FC, 0xDFE9F4, 0xC2D2E6, 0xA2B7D2],
        Epoca.Primavera => [0xD6EA80, 0xA2D662, 0x7ABB50, 0x549C4A, 0x3B7B44],
        Epoca.Otono => [0xDCD27C, 0xB4B65A, 0x8F9F4C, 0x6A8342, 0x4B6538],
        _ => PastoDeVerano,
    };

    private uint[]? Copa => Epoca switch
    {
        Epoca.Navidad or Epoca.Invierno => [0x8497B4, 0xD5E1EF, 0xFFFFFF],
        Epoca.Primavera => [0xC96F98, 0xEFA5C3, 0xFFDCE9],
        Epoca.Otono => [0xA8482C, 0xD9822F, 0xF6C558],
        _ => null,
    };

    private uint[]? Pinocha => Nieva ? [0x2C6350, 0x4C8A73, 0xF4F8FF] : null;

    /// <summary>Hortensias azules (en invierno, camelias; en otoño, secas).</summary>
    public uint[] Azul => Nieva ? [0xD8425A, 0xA62C46, 0xFFA3B0] : Epoca == Epoca.Otono ? [0xB87A9E, 0x8E5A80, 0xE0B4C8] : HortensiaAzul;

    /// <summary>Hortensias rosas (en invierno, camelias blancas; en otoño, crisantemos).</summary>
    public uint[] Rosa => Nieva ? [0xF6E3EA, 0xE3A9BC, 0xFFFFFF] : Epoca == Epoca.Otono ? [0xE58B3A, 0xB9552C, 0xFACB70] : HortensiaRosa;

    public uint[] ColoresDe(FlorDeCasa flor) => flor switch
    {
        FlorDeCasa.Azul => Azul,
        FlorDeCasa.Rosa => Rosa,
        FlorDeCasa.Tojo => Tojo,
        _ => Brezos,
    };

    /// <summary>Un verde suelto (la junta de una losa, la mata al pie de un poste), llevado a la época.</summary>
    private uint Verde(uint c) => Nieva ? Mezcla(c, 0xD5E1EF, 0.78) : Epoca == Epoca.Otono ? Mezcla(c, 0xA8893F, 0.35) : c;

    /* ── nieve posada ── */

    /// <summary>
    /// Dibuja algo en un lienzo aparte de w × h, con su pie centrado abajo, le pone nieve en todo lo que mira al cielo y lo
    /// copia en su sitio. Si no es época, lo dibuja sin más.
    /// </summary>
    private void Nevar(Lienzo L, int x, int y, int w, int h, Action<Lienzo, int, int> pinta, double d = 0)
    {
        if (!Nieva) { pinta(L, x, y); return; }
        int ax = w >> 1, ay = h - 8;
        var B = new Lienzo(w, h);
        pinta(B, ax, ay);
        var px = (uint[])B.Px.Clone();
        for (var i = 0; i < w; i++)
            for (var j = 1; j < h; j++)
            {
                if (px[j * w + i] == 0 || px[(j - 1) * w + i] != 0) continue;
                var g = Picadillo(i >> 1, j, 5) > 0.45 ? 2 : 1;
                for (var k = 0; k < g && j + k < h; k++)
                    if (px[(j + k) * w + i] != 0) B.P(i, j + k, Amb(ColorDeNieve[k], d));
            }
        L.Copiar(B, x - ax, y - ay);
    }

    /// <summary>Hasta dónde llega la nieve de un faldón (0..1).</summary>
    private static double Manto(int x, int s) => 0.5 + 0.34 * (Picadillo(x >> 2, 1, s) * 0.6 + Picadillo(x >> 1, 2, s) * 0.4);

    /// <summary>Una línea irregular de nieve por encima del canto de un cartel.</summary>
    private void NieveSobreTabla(Lienzo L, int x, int y, int w)
    {
        if (!Nieva) return;
        for (var i = 1; i < w - 1; i++)
        {
            var n = Picadillo((x + i) >> 2, 3, 8);
            if (n < 0.12) continue;
            L.P(x + i, y, Amb(ColorDeNieve[1]));
            if (n > 0.3) L.P(x + i, y - 1, Amb(ColorDeNieve[0]));
        }
    }

    private void NieveEnAlmenas(Lienzo L, int x, int y, int an)
    {
        if (!Nieva) return;
        const int a = 6;
        var n = Math.Max(2, Redondo((an + 3) / 9.0));
        var hueco = (double)(an - n * a) / (n - 1);
        for (var i = 0; i < n; i++)
        {
            var X = Redondo(x + i * (a + hueco));
            L.R(X, y - 6, a, 1, Amb(ColorDeNieve[0])).R(X - 1, y - 5, a + 2, 1, Amb(ColorDeNieve[0])).R(X, y - 4, a, 1, Amb(ColorDeNieve[1]));
        }
    }

    /* ── adornos ── */

    /// <summary>El gorro de Navidad de Clawd; <paramref name="alto"/>, a qué altura tiene la cabeza.</summary>
    private void Gorro(Lienzo L, int x, int y, int alto, bool izquierda, bool luz)
    {
        if (Epoca != Epoca.Navidad) return;
        uint A(uint c) => Mezcla(c, Amb(c), luz ? 0.2 : 0.4);
        var B = new Lienzo(11, 8).Filas(FilasDeGorro, [('w', A(0xFFF8EC)), ('r', A(0xD8344A)), ('d', A(0xA3203A))], 2, 2, izquierda).Contorno(Amb(O));
        L.Copiar(B, x - 5 + (izquierda ? -1 : 1), y - alto - 6);
    }

    /// <summary>Una bombilla de 2 × 2; el resplandor, un óvalo de 4 × <paramref name="ry"/> centrado en <paramref name="yLuz"/>.</summary>
    private void Bombilla(Lienzo L, int x, int y, int i, bool encendida, int yLuz, int ry, double fuerza, double apagada)
    {
        var (color, brillo) = Bombillas[i % 4];
        if (encendida && !Dia) L.Luz(x, yLuz, 4, ry, color, fuerza);
        L.R(x, y, 2, 2, encendida ? color : Mezcla(color, O, apagada));
        if (encendida) L.P(x, y, brillo);
    }

    /// <summary>Guirnalda de luces a la altura y, prendida cada 14 px; se encienden por turnos, despacio.</summary>
    public void Guirnalda(Lienzo L, int x0, int x1, int y, double t, int s)
    {
        if (Epoca != Epoca.Navidad) return;
        var k = Paso(t, 900);
        var n = Math.Max(1, Redondo((x1 - x0) / 14.0));
        var tramo = (double)(x1 - x0) / n;
        int Y(int x) => Redondo(y + Math.Sin((x - x0) % tramo / tramo * Math.PI) * 2);
        for (var x = x0; x <= x1; x++) L.P(x, Y(x), Amb(0x2C5A44));
        for (int x = x0 + 2, i = 0; x < x1; x += 5, i++) Bombilla(L, x, Y(x) + 1, i + s, (i + k) % 3 != 0, Y(x) + 2, 4, 0.5, 0.45);
    }

    public void Corona(Lienzo L, int x, int y)
    {
        if (Epoca != Epoca.Navidad) return;
        L.Copiar(new Lienzo(9, 9).Filas(FilasDeCorona, [('v', Amb(0x2F7A4C)), ('g', Amb(0x5DB06A)), ('r', Amb(0xD8344A))], 1, 1).Contorno(Amb(O)), x - 4, y - 4);
    }

    /// <summary>El abeto de Navidad al pie de la torre.</summary>
    public void Abeto(Lienzo L, int x, int y, int h) => Nevar(L, x, y, h + 10, h + 14, (B, X, Y) => PinoSinNieve(B, X, Y, h, [0x2F7A54, 0x4BA06E, 0xE6EEF8]));

    /// <summary>Las luces y la estrella del abeto.</summary>
    public void LucesDelAbeto(Lienzo L, int x, int y, int h, double t)
    {
        var k = Paso(t, 900);
        var an = h * 0.32;
        for (var i = 0; i < 15; i++)
        {
            double f = 0.2 + i / 15.0 * 0.62, m = Math.Max(1, an * (f - 0.08));
            var Y = Redondo(y - h + f * h);
            Bombilla(L, Redondo(x + Math.Sin(i * 2.4) * m * 0.85), Y, i, (i + k) % 3 != 0, Y, 3, 0.45, 0.4);
        }
        const uint s = 0xFFD95A;
        if (!Dia) L.Luz(x, y - h - 1, 9, 8, 0xFFD36B, 0.5);
        L.R(x, y - h - 4, 1, 7, s).R(x - 3, y - h - 1, 7, 1, s).R(x - 1, y - h - 2, 3, 3, s).P(x, y - h - 1, 0xFFFBE0).P(x - 2, y - h + 1, s).P(x + 2, y - h + 1, s);
    }

    public void MunecoDeNieve(Lienzo L, int x, int y)
    {
        var B = new Lienzo(20, 26);
        uint n0 = Amb(ColorDeNieve[0]), n1 = Amb(ColorDeNieve[1]), n2 = Amb(ColorDeNieve[2]);
        foreach (var (Y, a, b) in (ReadOnlySpan<(int, int, int)>)[(19, 6, 5), (11, 4, 4)])
            B.Elipse(10, Y, a, b, n2).Elipse(9, Y - 1, a - 1, b - 1, n1).Elipse(9, Y - 1, a - 2, b - 2, n0);
        B.R(6, 14, 9, 2, Amb(0xD9694A)).R(12, 15, 2, 5, Amb(0xD9694A)).R(12, 19, 2, 1, Amb(0xA64F35));                      // bufanda
        B.P(8, 10, Amb(O)).P(11, 10, Amb(O)).R(9, 12, 4, 1, Amb(0xF2944A)).P(9, 18, Amb(O)).P(9, 21, Amb(O));              // cara y botones
        B.R(6, 7, 9, 1, Amb(0x4A4E70)).R(8, 3, 5, 4, Amb(0x5E6480)).R(8, 6, 5, 1, Amb(0xD9694A)).Contorno(Amb(O));         // sombrero
        B.R(1, 15, 3, 1, Amb(0x6B4630)).P(1, 14, Amb(0x6B4630)).R(17, 14, 2, 1, Amb(0x6B4630)).P(18, 13, Amb(0x6B4630));   // brazos
        L.Copiar(B, x - 10, y - 24);
    }

    public void Calabaza(Lienzo L, int x, int y, bool espejo) =>
        L.Copiar(new Lienzo(12, 10).Filas(FilasDeCalabaza, [('v', Amb(0x5F7A3A)), ('a', Amb(0xEE9136)), ('b', Amb(0xD9742A)), ('c', Amb(0xA8501F))], 2, 2, espejo).Contorno(Amb(O)), x - 6, y - 9);

    /// <summary>Lo que cae: copos, pétalos u hojas, pocos y despacio.</summary>
    public void Aire(Lienzo L, int w, int h, double t)
    {
        if (Epoca == Epoca.Verano) return;
        var s = Quieto ? 9 : t / 1000;
        var az = new Azar(71);
        if (Nieva)
        {
            var copos = Redondo(w * h / 1500.0);
            uint c0 = Amb(0xFFFFFF), c1 = Mezcla(c0, 0xFFFFFF, 0.6);
            for (var i = 0; i < copos; i++)
            {
                double x0 = az.Otro() * w, y0 = az.Otro() * h, v = 5 + az.Otro() * 6, f = az.Otro() * 6.28;
                int x = Redondo((x0 + Math.Sin(s * 0.5 + f) * 5 + s * 1.5) % w), y = Redondo((y0 + s * v) % h);
                if (i % 4 == 0) L.P(x, y, c1).P(x + 1, y, c1).P(x, y + 1, c1).P(x + 1, y + 1, c1);
                else L.P(x, y, c0);
            }
            return;
        }
        var otono = Epoca == Epoca.Otono;
        ReadOnlySpan<uint> C = otono ? [0xE58B3A, 0xC2542C, 0xF6C558] : [0xFFD3E3, 0xF3A6C4, 0xFFFFFF];
        var n = Redondo(w / (otono ? 26.0 : 30.0));
        for (var i = 0; i < n; i++)
        {
            double x0 = az.Otro() * w, y0 = az.Otro() * h, v = 3 + az.Otro() * 4, f = az.Otro() * 6.28;
            int x = Redondo((x0 + Math.Sin(s * 0.9 + f) * 8 + s * 3) % w), y = Redondo((y0 + s * v) % h);
            var c = Amb(C[i % 3]);
            switch ((int)Math.Floor(s * 2 + f) % 3)
            {
                case 0: L.R(x, y, 2, 1, c); break;
                case 1: L.P(x, y, c).P(x + 1, y + 1, c); break;
                default: L.R(x, y, 1, 2, c); break;
            }
            if (otono && i % 2 != 0) L.P(x + 1, y, Amb(C[(i + 1) % 3]));
        }
    }

    /// <summary>Mariposas en primavera, de día, alrededor de sus sitios.</summary>
    public void Mariposas(Lienzo L, ReadOnlySpan<(int X, int Y)> sitios, double t)
    {
        if (Epoca != Epoca.Primavera || !Dia) return;
        var k = Quieto ? 1 : t / 1000;
        for (var i = 0; i < sitios.Length; i++)
        {
            int X = Redondo(sitios[i].X + Math.Sin(k * 0.5 + i * 2) * 15), Y = Redondo(sitios[i].Y + Math.Sin(k * 1.1 + i) * 6);
            var c = (i % 3) switch { 0 => 0xFFB03Au, 1 => 0x7FB2FFu, _ => 0xFFFFFFu };
            if (Quieto || (int)Math.Floor(k * 6) % 2 != 0) L.R(X - 2, Y - 1, 2, 2, c).R(X + 1, Y - 1, 2, 2, c).P(X - 1, Y + 1, c).P(X + 1, Y + 1, c);
            else L.R(X - 1, Y - 1, 1, 2, c).R(X + 1, Y - 1, 1, 2, c);
            L.R(X, Y - 1, 1, 3, O);
        }
    }
}
