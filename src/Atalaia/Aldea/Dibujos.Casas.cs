using static Atalaia.Aldea.Azar;

namespace Atalaia.Aldea;

// Las casas, sus tejados y sus luces, los carteles y el tablón.
internal sealed partial class Dibujos
{
    private static readonly uint[] PizarraNormal = [0x66718F, 0x586281, 0x75809D, 0x4D5674];
    private static readonly uint[] CupulaAzul = [0x8FA2CC, 0x6379AB, 0x4A5C8C, 0x38466F];

    /// <summary>Los colores de un muro de sillares, ya a la luz que toque.</summary>
    private sealed record Piedra(uint Junta, uint[] Cara, uint Luz, uint Sombra, uint Borde, uint Musgo);

    private Piedra? _granito;

    private Piedra GranitoDeLaHora => _granito ??= Granito(c => Amb(c));

    private static Piedra Granito(Tinte A) =>
        new(A(0x5E6480), [A(0xA3A9BD), A(0x959BB2), A(0xAEB3C4), A(0x8C92AA)], A(0xC9CDDA), A(0x7A809A), A(0x2A2740), A(0x6F8F5A));

    /// <summary>Muro de sillares de tamaño irregular: junta oscura, luz arriba y sombra a la derecha. Hay musgo en las piedras cuyo azar pasa de <paramref name="musgoDesde"/>.</summary>
    private static void Muro(Lienzo L, int x, int y, int w, int h, Piedra p, int semilla, int alto, int ancho, double musgoDesde = 0.93)
    {
        var s = semilla == 0 ? 1 : semilla;
        L.R(x, y, w, h, p.Junta);
        for (int f = 0, j = 0; j < h; f++, j += alto)
            for (int i = -(int)Math.Floor(Picadillo(f, 1, s) * ancho), n = 0; i < w; n++)
            {
                var an = Math.Max(3, Redondo(ancho * (0.65 + Picadillo(n, f, s) * 0.7)));
                int a0 = Math.Max(0, i), a1 = Math.Min(w, i + an - 1), hh = Math.Min(alto - 1, h - j);
                if (a1 > a0 && hh > 0)
                {
                    L.R(x + a0, y + j, a1 - a0, hh, p.Cara[(int)Math.Floor(Picadillo(n, f, s + 3) * p.Cara.Length)]).R(x + a0, y + j, a1 - a0, 1, p.Luz);
                    if (hh > 2) L.P(x + a1 - 1, y + j + hh - 1, p.Sombra).P(x + a1 - 1, y + j + 1, p.Sombra);
                    if (Picadillo(n, f, s + 9) > musgoDesde) L.R(x + a0, y + j + hh - 1, Math.Min(3, a1 - a0), 1, p.Musgo);
                }
                i += an;
            }
    }

    /* ── tejados ── */

    /// <summary>
    /// Faldón de pizarra. (x, y) = esquina izquierda de la fila justo encima del alero; k = cuánto entra cada fila por los
    /// lados.
    /// </summary>
    private void Pizarra(Lienzo L, int x, int y, int w, int h, Tinte A, double k = 0.7, int s = 1, double musgo = 0)
    {
        var C = PizarraNormal;
        for (var j = 0; j < h; j++)
        {
            int e = Redondo((h - 1 - j) * k), Y = y - h + 1 + j, a = x + e, an = w - 2 * e;
            if (an < 3) continue;
            int f = (h - 1 - j) / 3, r = (h - 1 - j) % 3;
            for (var i = 0; i < an; i++)
            {
                int X = a + i, u = X - x + ((f & 1) != 0 ? 2 : 0), n = u / 5;
                var c = C[(int)Math.Floor(Picadillo(n, f, s) * 3.4) & 3];
                L.P(X, Y, A(r == 0 ? Mezcla(c, O, 0.34) : u % 5 == 0 ? Mezcla(c, O, 0.24) : r == 2 ? Mezcla(c, 0xD6DEF2, 0.2) : c));
                if (musgo != 0 && r != 0 && Picadillo(n, f, s + 6) > 1 - musgo && u % 5 < 4) L.P(X, Y, A(r == 2 ? 0x8FB062u : 0x6F9450u));
            }
            if (Nieva)
                for (var i = 1; i < an - 1; i++)
                {
                    var q = j - Manto(a + i, s) * h;
                    if (q < 0) L.P(a + i, Y, A(ColorDeNieve[q > -1.2 ? 2 : j < 2 || Picadillo((a + i) >> 1, j, s) > 0.18 ? 0 : 1]));
                }
            L.P(a, Y, A(O)).P(a + an - 1, Y, A(O));
        }
        var cumbre = Redondo((h - 1) * k);
        var ancho = w - 2 * cumbre;
        L.R(x + cumbre - 1, y - h - 1, ancho + 2, 3, A(O)).R(x + cumbre, y - h, ancho, 1, A(0xA9B2CB));
        for (var i = 3; i < ancho; i += 5) L.P(x + cumbre + i, y - h, A(0x7E88A6));
        if (Nieva)
            L.R(x + cumbre, y - h - 2, ancho, 1, A(O)).R(x + cumbre - 1, y - h - 1, ancho + 2, 2, A(ColorDeNieve[0])).R(x + cumbre, y - h + 1, ancho, 1, A(ColorDeNieve[1]));
        L.R(x - 1, y + 1, w + 2, 1, A(O)).R(x, y, w, 1, A(Mezcla(C[3], O, 0.25)));
    }

    /// <summary>El tejado visto por la punta: el triángulo de pared (<paramref name="pared"/>, fila a fila) y las dos aguas en ángulo.</summary>
    private void Hastial(Lienzo L, int x, int y, int w, int h, Action<int, int, int> pared, Tinte A)
    {
        var m = (w - 1) / 2.0;
        for (var j = 0; j <= h; j++)
        {
            var a = Redondo(m * j / h);
            if (a > 4) pared(x + Redondo(m) - a + 4, y - h + j, 2 * a - 7);
        }
        int Vertiente(int i) => y - h + Redondo(Math.Abs(i - m) / m * h);
        for (var i = 0; i < w; i++)
        {
            var Y = Vertiente(i);
            var c = PizarraNormal[i / 4 % 3];
            L.R(x + i, Y - 2, 1, 6, A(O)).R(x + i, Y - 1, 1, 1, A(0xA9B2CB)).R(x + i, Y, 1, 2, A(i % 4 != 0 ? c : Mezcla(c, O, 0.3))).P(x + i, Y + 2, A(Mezcla(c, O, 0.35)));
        }
        if (Nieva)
            for (var i = 1; i < w - 1; i++)
            {
                var Y = Vertiente(i);
                L.P(x + i, Y - 3, A(O)).R(x + i, Y - 2, 1, 2, A(ColorDeNieve[0])).P(x + i, Y, A(ColorDeNieve[Picadillo((x + i) >> 1, 4, 2) > 0.4 ? 1 : 2]));
                if (Picadillo((x + i) >> 2, 6, 3) > 0.5) L.P(x + i, Y + 1, A(ColorDeNieve[2]));
            }
        var medio = (int)Math.Floor(m);
        L.R(x + medio - 2, y - h - 4, 6, 3, A(O)).R(x + medio - 1, y - h - 3, 4, 1, A(Nieva ? ColorDeNieve[0] : 0xC9CDDA));
    }

    private void Chimenea(Lienzo L, int x, int y, int h, bool encalada)
    {
        L.R(x, y - h, 9, h, Amb(O));
        if (encalada) L.R(x + 1, y - h, 7, h, Amb(0xEFE7D6)).R(x + 6, y - h, 2, h, Amb(0xCFC3B2));
        else Muro(L, x + 1, y - h, 7, h, GranitoDeLaHora, semilla: x, alto: 3, ancho: 4);
        L.R(x - 1, y - h - 2, 11, 3, Amb(O)).R(x, y - h - 1, 9, 1, Amb(0xC9CDDA)).R(x + 2, y - h - 4, 5, 2, Amb(O)).R(x + 3, y - h - 3, 3, 1, Amb(0xA8553C));
        if (Nieva) L.R(x - 1, y - h - 2, 3, 1, Amb(ColorDeNieve[0])).R(x + 7, y - h - 2, 3, 1, Amb(ColorDeNieve[0]));
    }

    /* ── ventanas: la luz no pasa por la hora ── */

    private static (uint Cara, uint Alta)? LuzDe(LucesDeCasa luces) => luces switch
    {
        LucesDeCasa.Encendidas => (0xFFD97E, 0xFFF2B8),
        LucesDeCasa.Tenues => (0xB9825A, 0xD9A36C),
        _ => null,
    };

    private void Ventana(Lienzo L, int x, int y, int w, int h, LucesDeCasa luces, uint[] pintura, bool sinHojas = false)
    {
        L.R(x - 1, y - 1, w + 2, h + 2, Amb(O));
        if (LuzDe(luces) is not { } v)
        {
            L.R(x, y, w, h, Amb(pintura[0]));
            for (var i = 1; i < w; i += 2) L.R(x + i, y, 1, h, Amb(pintura[1]));
            L.R(x, y + (h >> 1), w, 1, Amb(pintura[2]));
        }
        else
        {
            L.R(x, y, w, h, v.Cara).R(x, y, w, Math.Max(1, h >> 2), v.Alta).R(x + (w >> 1), y, 1, h, Amb(0x6B4630)).R(x, y + (h >> 1), w, 1, Amb(0x6B4630));
            if (!sinHojas)
                foreach (var X in (ReadOnlySpan<int>)[x - 4, x + w + 1])
                {
                    L.R(X, y - 1, 3, h + 2, Amb(O)).R(X, y, 2, h, Amb(pintura[0]));
                    for (var j = 1; j < h; j += 2) L.R(X, y + j, 2, 1, Amb(pintura[1]));
                }
        }
        L.R(x - 2, y + h + 1, w + 4, 1, Amb(0xC9CDDA));
    }

    /* ── la casa ── */

    /// <summary>
    /// Una casa entera, con el centro de su habitación en cx y el suelo en g (la habitación, 56 × 36, va de g − 40 a g − 5).
    /// Devuelve los puntos donde ocurre lo vivo.
    /// </summary>
    /// <param name="margen">Pared a cada lado de la habitación.</param>
    /// <param name="ala">Ancho del ala con ventana (0, sin ala), al lado <paramref name="alaLado"/> (−1 o 1).</param>
    /// <param name="alto">Lo que sube el piso de arriba (0, casa baja).</param>
    /// <param name="farol">En qué lado cuelga el farolillo de la puerta (0, sin él).</param>
    public PuntosDeCasa Casa(Lienzo L, int cx, int g, DisenoDeCasa V, int margen, int ala, int alaLado, int alto, LucesDeCasa luces, int farol)
    {
        // Con luz dentro, la fachada no se apaga del todo
        var viva = luces == LucesDeCasa.Encendidas ? (Noche ? 0.7 : 0.8) : luces == LucesDeCasa.Tenues ? 0.88 : 1;
        uint A(uint c) => Dia || viva == 1 ? Amb(c) : Mezcla(c, Amb(c), viva);
        int rx = cx - 28, ry = g - 40, yB = g - 44, tj = alto > 0 ? 4 : 0;
        int X0 = rx - margen - (alaLado < 0 ? ala : 0), X1 = rx + 56 + margen + (alaLado > 0 ? ala : 0), W = X1 - X0, yE = yB - alto, s = V.Semilla;
        var P = new PuntosDeCasa { Rx = rx, Ry = ry, X0 = X0, X1 = X1, YE = yE, YB = yB };
        var piedra = Granito(A);
        uint[] pintura = V.Pintura;

        L.R(X0 - 1, yE, W + 2, g - yE, A(O));
        if (V.Encalada)
        {
            L.R(X0, yE, W, g - yE - 1, A(0xF0E8D8));
            for (var j = 0; j < g - yE - 1; j++)
                for (var i = 0; i < W; i++)
                {
                    var n = Ruido((X0 + i) / 7.0, (yE + j) / 4.0, s);
                    if (n > 0.72) L.P(X0 + i, yE + j, A(0xE2D7C3));
                    else if (n < 0.16) L.P(X0 + i, yE + j, A(0xFBF6EA));
                }
            for (int j = 0, f = 0; j < g - yE - 1; j += 4, f++)                       // esquinas de sillería
            {
                int a = (f & 1) != 0 ? 3 : 5, b = Math.Min(3, g - yE - 1 - j);
                L.R(X0, yE + j, a, b, A(0xA3A9BD)).R(X0, yE + j, a, 1, A(0xC9CDDA)).R(X1 - a, yE + j, a, b, A(0x959BB2)).R(X1 - a, yE + j, a, 1, A(0xC9CDDA));
            }
        }
        else Muro(L, X0, yE, W, g - yE - 1, piedra, s, alto: 4, ancho: 7, musgoDesde: 0.94);
        L.R(X0, g - 4, W, 3, A(0x8C92AA)).R(X0, g - 4, W, 1, A(0xB9BECE));            // zócalo
        for (var i = 4; i < W; i += 9) L.R(X0 + i, g - 3, 1, 2, A(0x5E6480));
        if (V.Hiedra)
        {
            var x = V.Chimenea > 0 ? X0 : X1 - 6;
            for (var j = 0; j < 34 + alto; j++)
                for (var i = 0; i < 6; i++)
                    if (Picadillo(i, j, s) > 0.15 + i * 0.13 + (j < 8 ? 0.2 : 0))
                        L.P(V.Chimenea > 0 ? x + i : x + 5 - i, yE + 6 + j, A(Picadillo(i, j, 2) > 0.5 ? 0x4C9155u : 0x2F6A45u));
        }
        if (ala > 0)
        {
            int an = ala >= 16 ? 6 : 5, x = (alaLado < 0 ? X0 : X1 - ala) + (ala - an) / 2 + (alaLado < 0 ? 1 : -1);
            Ventana(L, x, yB + 11, an, 10, luces, pintura);
            P.Ventana = (x + (an >> 1), yB + 16);
            if (ala >= 16)                                                            // jardinera
            {
                L.R(x - 3, yB + 24, an + 6, 3, A(O)).R(x - 2, yB + 24, an + 4, 2, A(0x8A5E40));
                for (var i = 0; i < an + 4; i += 2) L.P(x - 2 + i, yB + 23, A(i % 4 != 0 ? 0xEE9ABFu : 0xE8785Au)).P(x - 1 + i, yB + 23, A(0x4C9155));
            }
        }
        if (alto > 0) Piso(L, X0, W, yE, yB, V, luces, P, A);

        /* la boca de la casa: marco, dintel, umbral y contraventanas */
        L.R(rx - 1, ry - 1, 58, 38, A(O)).R(rx - 4, ry - 4, 64, 3, A(0x8A5E40)).R(rx - 4, ry - 4, 64, 1, A(0xB98355)).R(rx - 5, ry - 4, 1, 3, A(O)).R(rx + 60, ry - 4, 1, 3, A(O));
        L.R(rx - 3, g - 4, 62, 4, A(O)).R(rx - 2, g - 4, 60, 2, A(0xC9CDDA)).R(rx - 2, g - 2, 60, 1, A(0x959BB2));
        uint p0 = A(pintura[0]), p1 = A(pintura[1]), p2 = A(pintura[2]);
        if (luces == LucesDeCasa.Apagadas)
        {
            L.R(rx, ry, 56, 36, p0);
            for (var i = 0; i < 56; i += 4) L.R(rx + i + 3, ry, 1, 36, p1).R(rx + i, ry, 1, 36, p2);
            foreach (var y in (ReadOnlySpan<int>)[ry + 5, ry + 28]) L.R(rx, y, 56, 3, p2).R(rx, y + 2, 56, 1, p1);
            L.R(rx + 27, ry, 2, 36, A(O));
            foreach (var x in (ReadOnlySpan<int>)[rx + 12, rx + 40]) L.R(x, ry + 14, 4, 6, A(O)).R(x - 1, ry + 15, 6, 4, A(O));
            foreach (var x in (ReadOnlySpan<int>)[rx + 24, rx + 30]) L.R(x, ry + 17, 2, 3, A(0xC9A24A));
            foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(rx, 5), (rx, 28), (rx + 50, 5), (rx + 50, 28)]) L.R(x, ry + y + 1, 6, 1, A(O));
        }
        else
            foreach (var x in (ReadOnlySpan<int>)[rx - 6, rx + 57])
            {
                L.R(x, ry, 5, 36, A(O)).R(x + 1, ry + 1, 3, 34, p0).R(x + 1, ry + 1, 1, 34, p2);
                for (var j = 3; j < 34; j += 3) L.R(x + 1, ry + j, 3, 1, p1);
            }

        /* arriba: cúpula, hastial o tejado a dos aguas */
        int tx = X0 - 3, tw = W + 6;
        if (V.Tipo == TipoDeCasa.Cupula) Cupula(L, X0, X1, yE, V, luces, P, A);
        else if (V.Tipo == TipoDeCasa.Hastial)
        {
            var ap = 16 + tj;
            P.Cumbre = yE - ap - 1;
            if (V.Chimenea != 0)
            {
                var x = V.Chimenea < 0 ? X0 + 8 : X1 - 17;
                Chimenea(L, x, yE - 2, 13 + tj, V.Encalada);
                P.Chimenea = (x + 4, yE - 20 - tj);
            }
            Hastial(L, tx, yE - 1, tw, ap, (x, y, w) =>
            {
                if (V.Encalada) { L.R(x, y, w, 1, A((y & 7) != 0 ? 0xF0E8D8u : 0xE2D7C3u)); return; }
                for (var i = 0; i < w; i++)
                {
                    int f = y >> 2, u = x + i + (f & 1) * 3;
                    L.P(x + i, y, A(u % 6 == 0 || (y & 3) == 3 ? 0x5E6480u : (y & 3) == 0 ? 0xC9CDDAu : CarasDeGranito[(int)Math.Floor(Picadillo((int)Math.Floor(u / 6.0), f, s) * 4)]));
                }
            }, A);
            int ox = X0 + (W >> 1) - 2, oy = yE - 10;                                 // óculo
            L.R(ox - 1, oy, 7, 5, A(O)).R(ox, oy - 1, 5, 7, A(O)).R(ox, oy, 5, 5, LuzDe(luces)?.Cara ?? p1).R(ox + 2, oy, 1, 5, A(0x6B4630)).R(ox, oy + 2, 5, 1, A(0x6B4630));
            P.Oculo = (ox + 2, oy + 2);
            if (V.Campana)
            {
                int x = X0 + (W >> 1), y = P.Cumbre - 4;
                L.R(x - 5, y - 10, 2, 10, A(0xA3A9BD)).R(x + 5, y - 10, 2, 10, A(0xA3A9BD)).R(x - 6, y - 12, 14, 2, A(0xC9CDDA)).Marco(x - 6, y - 13, 14, 1, A(O));
                L.R(x - 6, y - 11, 1, 11, A(O)).R(x + 7, y - 11, 1, 11, A(O)).R(x - 3, y - 10, 1, 10, A(O)).R(x + 4, y - 10, 1, 10, A(O));
                L.R(x - 1, y - 9, 4, 5, A(0xD79A35)).R(x - 2, y - 5, 6, 1, A(0xFFD978)).P(x, y - 3, A(O)).P(x + 1, y - 3, A(O));
                P.Cumbre = y - 13;
            }
        }
        else
        {
            var ht = 14 + tj;
            P.Cumbre = yE - ht - 2;
            if (V.Chimenea != 0)
            {
                var x = V.Chimenea < 0 ? X0 + 10 : X1 - 19;
                Chimenea(L, x, yE - 5, 13 + tj, V.Encalada);
                P.Chimenea = (x + 4, yE - 23 - tj);
            }
            Pizarra(L, tx, yE - 1, tw, ht, A, k: 0.75, s: s, musgo: V.Musgo);
            if (V.Buhardilla)
            {
                int x = V.Chimenea < 0 ? X1 - 28 : X0 + 14, y = yE - 3;
                L.R(x - 1, y - 8, 12, 8, A(O)).R(x, y - 8, 10, 7, A(V.Encalada ? 0xF0E8D8u : 0xA3A9BDu));
                Ventana(L, x + 2, y - 7, 6, 5, luces, pintura, sinHojas: true);
                for (var i = 0; i < 14; i++)
                {
                    var Y = y - 9 - Redondo((6.5 - Math.Abs(i - 6.5)) * 0.6);
                    L.R(x - 2 + i, Y - 1, 1, 3, A(O)).P(x - 2 + i, Y, A(0x8A94B0));
                }
                P.Oculo = (x + 5, y - 5);
            }
        }
        L.Tenir(X0, yE, W, 1, Amb(O), 0.4);                                           // sombra del alero
        for (var x = X0; x < X0 + W; x++)
            if (Trama(x, yE + 1, 0.5)) L.Tenir(x, yE + 1, 1, 1, Amb(O), 0.3);
        if (farol != 0)
        {
            var fx = farol < 0 ? X0 - 7 : X1 + 2;
            L.R(farol < 0 ? fx + 2 : fx - 2, yB + 7, 5, 1, A(O)).P(fx + 2, yB + 8, A(O));
            Farol(L, fx, yB + 8, luces switch { LucesDeCasa.Encendidas => 0xFFD36Bu, LucesDeCasa.Tenues => 0xC98F5Au, _ => null });
            if (luces == LucesDeCasa.Tenues) L.R(fx + 2, yB + 11, 1, 2, 0xF0C080);
            P.Farol = (fx + 2, yB + 12);
        }
        if (luces == LucesDeCasa.Apagadas) Corona(L, rx + 27, ry + 9);
        return P;
    }

    private static readonly uint[] CarasDeGranito = [0xA3A9BD, 0x959BB2, 0xAEB3C4, 0x8C92AA];

    /// <summary>
    /// El piso de arriba, cuando hay sitio: balconada de madera, galería de cristales blancos o tambor del observatorio.
    /// Sus luces siguen a la casa.
    /// </summary>
    private void Piso(Lienzo L, int X0, int W, int yE, int yB, DisenoDeCasa V, LucesDeCasa luces, PuntosDeCasa P, Tinte A)
    {
        var v = LuzDe(luces);
        int cx = X0 + (W >> 1), an = Math.Min(W - 16, 64) & ~1, x = cx - (an >> 1);
        var o = A(O);
        uint[] F = [A(0xE8785A), A(0xEE9ABF), A(0xF4CE4B)];
        void Nieve(int a, int y, int w) { if (Nieva) L.R(a, y, w, 1, A(ColorDeNieve[0])); }
        if (V.Tipo == TipoDeCasa.Hastial)
        {
            int y = yE + 5, h = yB - y - 3, n = an >= 60 ? 7 : 6, pw = (an - 3) / n, w = n * pw + 1, a = cx - (w >> 1);
            uint B = A(0xFBF6EA), S = A(0xCFC6B4), cristal = v?.Cara ?? A(0x7E93B4);
            L.R(a - 2, y - 2, w + 4, h + 4, o).R(a - 1, y - 1, w + 2, h + 2, B).R(a - 1, y + h, w + 2, 1, S);
            for (var i = 0; i < n; i++)
            {
                var X = a + 1 + i * pw;
                L.R(X, y + 1, pw - 1, h - 6, cristal);
                if (v is { } luz) L.R(X, y + 1, pw - 1, 3, luz.Alta);
                else L.R(X, y + 1, pw - 1, 2, A(0xA9BCD6));
                L.R(X, y + 5, pw - 1, 1, B).R(X + ((pw - 1) >> 1), y + 1, 1, h - 6, B).R(X + pw - 1, y + 1, 1, h - 6, S);
                L.R(X, y + h - 4, pw - 1, 3, A(V.Pintura[0])).R(X, y + h - 4, pw - 1, 1, A(V.Pintura[2]));
            }
            L.R(a - 3, y + h + 1, w + 6, 2, o).R(a - 2, y + h + 1, w + 4, 1, A(0xC9CDDA));
            Nieve(a - 2, y - 2, w + 4);
            P.Altas.Add((cx, y + 8, 30));
        }
        else if (V.Tipo == TipoDeCasa.Cupula)
        {
            // Tambor: tres ventanas de arco y un aro de latón
            L.R(X0, yB - 3, W, 2, A(0xC9CDDA)).R(X0, yB - 1, W, 1, o).R(X0, yE + 4, W, 1, A(0xD79A35)).R(X0, yE + 5, W, 1, A(0x8E5A1E));
            var (bajo, arriba) = luces switch { LucesDeCasa.Encendidas => (0x8FA2FFu, 0xCBD5FFu), LucesDeCasa.Tenues => (0x5C6699u, 0x7F88B8u), _ => (A(0x3B4468), A(0x4A557E)) };
            for (var i = -1; i <= 1; i++)
            {
                const int w = 9;
                int X = cx + i * Redondo(an / 3.0) - 4, y = yE + 9, h = yB - y - 5;
                L.R(X - 2, y + 1, w + 4, h + 2, A(0xC9CDDA)).R(X, y - 2, w, 2, A(0xC9CDDA)).R(X - 1, y - 1, w + 2, 2, A(0xC9CDDA));
                L.R(X - 1, y + 2, w + 2, h, o).R(X, y, w, 2, o).R(X + 1, y - 1, w - 2, 1, o);
                L.R(X, y + 2, w, h - 1, bajo).R(X + 1, y, w - 2, 2, arriba).R(X, y + 2, w, 3, arriba).R(X + 4, y, 1, h + 1, o).R(X, y + 6, w, 1, o);
                Nieve(X - 2, y + h + 2, w + 4);
                P.Altas.Add((X + 4, y + 6, 11));
            }
        }
        else
        {
            const int ph = 17;                                                        // balconada
            int y = yB - 11, pt = yB - 2 - ph;
            L.R(cx - 6, pt - 1, 13, ph + 1, o);
            if (v is { } luz) L.R(cx - 5, pt, 11, ph, luz.Cara).R(cx - 5, pt, 11, 4, luz.Alta);
            else
            {
                L.R(cx - 5, pt, 11, ph, A(V.Pintura[0]));
                for (var i = 1; i < 11; i += 2) L.R(cx - 5 + i, pt, 1, ph, A(V.Pintura[1]));
            }
            L.R(cx, pt, 1, ph, A(0x6B4630)).R(cx - 5, pt + 6, 11, 1, A(0x6B4630)).R(cx - 7, pt - 2, 15, 1, A(0xC9CDDA));
            var dx = Redondo(an / 2.0) - 9;
            foreach (var X in (ReadOnlySpan<int>)[cx - dx - 3, cx + dx - 3]) Ventana(L, X, pt + 1, 7, 9, luces, V.Pintura);
            P.Altas.Add((cx, pt + 6, 12));
            P.Altas.Add((cx - dx, pt + 5, 9));
            P.Altas.Add((cx + dx, pt + 5, 9));
            L.R(x - 2, y, an + 4, 2, o).R(x - 1, y, an + 2, 1, A(0xB98355));
            for (var i = 0; i <= an; i += 3) L.R(x + i, y + 2, 1, 7, A(0x8A5E40)).P(x + i, y + 5, A(0xB98355));
            L.R(x - 2, y + 1, 1, 10, o).R(x + an + 1, y + 1, 1, 10, o).R(x - 3, yB - 3, an + 6, 3, o).R(x - 2, yB - 3, an + 4, 2, A(0x8A5E40)).R(x - 2, yB - 3, an + 4, 1, A(0xB98355));
            Nieve(x - 2, y - 1, an + 4);
            ReadOnlySpan<int> macetas = [x + 4, x + (an >> 1) - 13, x + (an >> 1) + 9, x + an - 8];
            for (var i = 0; i < macetas.Length; i++)
            {
                var X = macetas[i];
                L.R(X, y + 2, 5, 3, A(0xC96F47)).R(X, y + 2, 5, 1, A(0xE89A6C)).R(X - 1, y - 1, 7, 2, A(Epoca == Epoca.Otono ? 0x7E8A3Cu : 0x4C9155u));
                L.P(X, y - 2, F[i % 3]).P(X + 2, y - 2, F[(i + 1) % 3]).P(X + 4, y - 2, F[i % 3]).P(X + 3, y - 1, F[(i + 2) % 3]).P(X - 1, y - 1, F[(i + 1) % 3]);
                if (Nieva) L.P(X + 1, y - 2, A(0xFFFFFF)).P(X + 3, y - 2, A(0xFFFFFF));
            }
        }
    }

    /// <summary>Observatorio: cornisa, cúpula con nervios de latón, rendija y telescopio.</summary>
    private void Cupula(Lienzo L, int X0, int X1, int yE, DisenoDeCasa V, LucesDeCasa luces, PuntosDeCasa P, Tinte A)
    {
        const int h = 19;
        int W = X1 - X0, cx = X0 + (W >> 1), r = (W >> 1) - 3, y0 = yE - 4;
        var C = V.Cupula ?? CupulaAzul;
        L.R(X1 - 7, yE - 14, 6, 11, A(O)).R(X1 - 6, yE - 14, 2, 11, A(0x8B93A8)).R(X1 - 4, yE - 14, 2, 11, A(0x5E6480)).R(X1 - 9, yE - 16, 10, 2, A(O)).R(X1 - 8, yE - 16, 8, 1, A(0xA3A9BD));
        P.Chimenea = (X1 - 4, yE - 18);
        static double Arco(double f) => Math.Sqrt(Math.Max(0, 1 - f * f));
        for (var j = 0; j <= h + 1; j++)
        {
            var a = (int)Math.Floor((r + 1) * Arco((double)j / (h + 1)));
            L.R(cx - a, y0 - j, 2 * a + 1, 1, A(O));
        }
        for (var j = 0; j <= h; j++)
        {
            var f = (double)j / h;
            var a = (int)Math.Floor(r * Arco(f));
            for (var i = -a; i <= a; i++)
            {
                double u = i / Math.Max(1, r * Math.Sqrt(Math.Max(0.02, 1 - f * f))), l = -u * 0.8 + f * 0.5;
                var tono = l > 0.62 ? 0 : l > 0.45 && Trama(cx + i, y0 - j, 0.5) ? 0 : l > -0.12 ? 1 : l > -0.3 && Trama(cx + i, y0 - j, 0.5) ? 1 : l > -0.62 ? 2 : 3;
                L.P(cx + i, y0 - j, A(C[tono]));
                if (!Nieva) continue;
                var m = h * (0.72 - 0.3 * Manto(cx + i, V.Semilla)) - j;
                if (m < 0) L.P(cx + i, y0 - j, A(ColorDeNieve[m > -1.5 ? 2 : u > 0.5 ? 1 : 0]));
            }
        }
        void Nervio(double u, uint c1, uint c2)
        {
            for (var j = 0; j <= h; j++)
            {
                var x = cx + Redondo(u * (r * Arco((double)j / h)));
                L.P(x, y0 - j, A(c1)).P(x + 1, y0 - j, A(c2));
            }
        }
        Nervio(-0.78, 0xE3B355, 0x8E5A1E);
        Nervio(0.72, 0xB98030, 0x6B4218);
        bool abierta = luces == LucesDeCasa.Encendidas, cerrada = luces == LucesDeCasa.Apagadas;
        for (var j = 0; j <= h - 1; j++)
        {
            var a = r * Arco((double)j / h);
            int x0 = cx + Redondo(-0.3 * a), x1 = cx + Redondo(0.22 * a);
            if (!cerrada) L.R(x0, y0 - j, x1 - x0 + 1, 1, abierta ? (j < 6 ? 0x3C3A86u : 0x241F56u) : A(0x241F46));
            L.P(x0 - 1, y0 - j, A(0xFFD978)).P(x0, y0 - j, A(O)).P(x1 + 1, y0 - j, A(0xD79A35)).P(x1 + 2, y0 - j, A(O));
            if (cerrada && j % 4 == 0) L.R(x0 + 1, y0 - j, x1 - x0, 1, A(C[3]));
        }
        if (abierta) L.P(cx - 4, y0 - 5, 0xF4F0FF).P(cx + 1, y0 - 3, 0xA9B4E8);
        if (!cerrada)
        {
            // Telescopio a 45°: tubo claro, dos aros de latón y la lente fuera de la cúpula
            const int n = 15;
            int xb = cx - 5, yb = y0 - 7;
            void Tubo(int d0, int d1, int grueso, uint c)
            {
                for (var k = d0; k <= d1; k++)
                    for (var i = -grueso; i <= grueso; i++) L.R(xb + k + i, yb - k + i, 2, 1, c);
            }
            Tubo(-1, n - 4, 2, A(O));
            Tubo(n - 5, n + 1, 3, A(O));
            Tubo(0, n - 5, 1, A(0xB7BED2));
            Tubo(n - 4, n, 2, A(0xB7BED2));
            for (var k = 0; k <= n; k++)
            {
                var g = k > n - 5 ? 2 : 1;
                L.R(xb + k - g, yb - k - g, 2, 1, A(0xEEF0F6)).R(xb + k + g, yb - k + g, 2, 1, A(0x7F88A6));
            }
            foreach (var (k, g) in (ReadOnlySpan<(int, int)>)[(1, 1), (n - 5, 2), (n, 2)])
                for (var i = -g; i <= g; i++) L.R(xb + k + i, yb - k + i, 2, 1, k == n ? (abierta ? 0xBFEFFF : A(0x8B93A8)) : A(i < 0 ? 0xFFD978u : 0xC48A34u));
        }
        L.R(X0 - 3, yE - 4, W + 6, 5, A(O)).R(X0 - 2, yE - 3, W + 4, 2, A(0xC9CDDA)).R(X0 - 2, yE - 1, W + 4, 1, A(0x8C92AA));
        for (var i = 3; i < W; i += 6) L.R(X0 - 2 + i, yE - 1, 3, 2, A(O)).R(X0 - 2 + i, yE - 1, 2, 1, A(0xA3A9BD));
        P.Cumbre = y0 - h - 3;
        if (Nieva) L.R(X0 - 2, yE - 4, W + 4, 1, A(ColorDeNieve[0]));
    }

    /// <summary>Farol grande con «!»: se ve de lejos y de día. (x, y) = gancho; 13 × 20.</summary>
    public void FarolDeEspera(Lienzo L, int x, int y, double t)
    {
        var k = Paso(t, 180);
        ReadOnlySpan<int> vaiven = [0, 0, 1, 1, 1, 0, 0, -1, -1, -1];
        var X = x - 6 + (k / 10 % 3 == 0 ? vaiven[k % 10] : 0);
        var vivo = Quieto || k % 8 < 6;
        L.R(x, y, 1, 3, O).R(X + 4, y + 3, 5, 1, O).R(X + 2, y + 4, 9, 2, O).R(X + 3, y + 4, 7, 1, 0xD79A35).R(X, y + 6, 13, 12, O).R(X + 1, y + 6, 11, 1, 0x8E5A1E);
        L.R(X + 1, y + 7, 11, 10, vivo ? 0xFFD45Eu : 0xF2B848u).R(X + 2, y + 8, 9, 8, vivo ? 0xFFE99Au : 0xFFD97Cu).R(X + 2, y + 18, 9, 2, O).R(X + 3, y + 18, 7, 1, 0xD79A35);
        L.R(X + 5, y + 8, 3, 5, 0x4A1D10).R(X + 5, y + 14, 3, 2, 0x4A1D10);
    }

    /* ── carteles de madera: el tema manda en su color; la hora solo lo templa ── */

    private (uint Cara, uint Veta, uint Luz, uint Sombra, uint Canto, uint Clavo) Maderas()
    {
        var q = Oscuro ? (Dia ? 0 : 0.12) : Hora switch { Diorama.Cielo.Dia => 0, Diorama.Cielo.Atardecer => 0.14, _ => 0.2 };
        uint T(uint c) => Mezcla(c, Amb(c), q);
        return Oscuro
            ? (T(0x3D2D2C), T(0x372827), T(0x7A5B49), T(0x241819), T(0x5A4238), T(0xA98A6C))
            : (T(0xF2DFB9), T(0xECD6AC), T(0xFFF3D3), T(0xB88E5B), T(0xD0A872), T(0x8A5E40));
    }

    /// <summary>La cara de un cartel que avisa de que te esperan.</summary>
    private uint CaraDeEspera(uint cara) => Oscuro ? 0x3F321E : Mezcla(cara, 0xFFE9A8, 0.55);

    /// <summary>Un cartel sobre dos postes que llegan a <paramref name="pie"/>; con marco si te esperan o si está en el límite.</summary>
    public void Cartel(Lienzo L, int x, int y, int w, int h, int pie, EstadoDeCasa estado)
    {
        var M = Maderas();
        var o = Amb(O);
        foreach (var X in (ReadOnlySpan<int>)[x + 7, x + w - 10])
        {
            L.R(X - 1, y - 3, 5, pie - y + 3, o).R(X, y - 2, 3, pie - y + 1, Amb(0x8A5E40)).R(X, y - 2, 1, pie - y + 1, Amb(0xB98355));
            L.R(X - 2, pie, 7, 1, Amb(Verde(0x3A7043))).P(X - 2, pie - 1, Amb(Verde(0x4F8D49))).P(X + 4, pie - 1, Amb(Verde(0x92C25C)));
        }
        L.R(x + 1, y, w - 2, h, o).R(x, y + 1, w, h - 2, o).R(x + 1, y + 1, w - 2, h - 2, M.Canto).R(x + 1, y + 1, w - 2, 1, M.Luz);
        L.R(x + 1, y + h - 2, w - 2, 1, M.Sombra).R(x + w - 2, y + 2, 1, h - 3, M.Sombra).R(x + 2, y + 2, w - 4, h - 4, M.Cara);
        for (var j = 8; j < h - 5; j += 8) L.R(x + 2, y + 2 + j, w - 4, 1, M.Veta);
        if (estado is EstadoDeCasa.Espera or EstadoDeCasa.Limite)
        {
            var espera = estado == EstadoDeCasa.Espera;
            var (a, b) = espera ? (0xF4C04Eu, 0xA66A05u) : (0xD56252u, 0x86261Bu);
            L.Marco(x + 1, y + 1, w - 2, h - 2, a).R(x + 1, y + h - 2, w - 2, 1, b).R(x + w - 2, y + 2, 1, h - 3, b);
            if (espera) L.R(x + 2, y + 2, w - 4, h - 4, CaraDeEspera(M.Cara));
        }
        else L.P(x + 2, y + 2, M.Clavo).P(x + w - 3, y + 2, M.Clavo).P(x + 2, y + h - 3, M.Clavo).P(x + w - 3, y + h - 3, M.Clavo);
        NieveSobreTabla(L, x, y, w);
    }

    /// <summary>Letrero que cuelga de un brazo de hierro. (x, y) = donde sale el brazo de la pared. Devuelve la esquina de la tabla.</summary>
    public (int X, int Y) Letrero(Lienzo L, int x, int y, int w, int h, bool espera)
    {
        var o = Amb(O);
        var M = Maderas();
        int X = x + 4, Y = y + 5;
        L.R(x, y, w + 3, 2, o).R(x, y, w + 2, 1, Amb(0x6C7290)).P(x + w + 3, y - 1, o).R(x, y + 2, 2, 4, o).P(x + 2, y + 2, o).P(x + 2, y + 3, o);
        foreach (var i in (ReadOnlySpan<int>)[X + 4, X + w - 6]) L.R(i, y + 2, 1, 3, o).R(i + 1, y + 2, 1, 3, Amb(0x8B93A8));
        L.R(X + 1, Y, w - 2, h, o).R(X, Y + 1, w, h - 2, o).R(X + 1, Y + 1, w - 2, h - 2, espera ? 0xF4C04E : M.Canto).R(X + 2, Y + 2, w - 4, h - 4, espera ? CaraDeEspera(M.Cara) : M.Cara);
        if (Nieva) L.R(x, y - 1, w + 3, 1, Amb(ColorDeNieve[0]));
        return (X, Y);
    }

    /// <summary>El tablón de la derecha: dos postes, el marco, las tablas del fondo y su tejadillo. Los papeles van encima, aparte.</summary>
    public void Tablon(Lienzo L)
    {
        int w = L.W, h = L.H, fin = h - 13;
        const int y0 = 13;
        var o = Amb(O);
        foreach (var x in (ReadOnlySpan<int>)[7, w - 13])
        {
            L.R(x, y0, 7, h - y0, o).R(x + 1, y0, 5, h - y0, Amb(0x7A4E36)).R(x + 1, y0, 1, h - y0, Amb(0xA8703F)).R(x + 5, y0, 1, h - y0, Amb(0x5A3828));
            for (var i = 0; i < 9; i++) L.R(x - 2 + i + (i & 1), h - 2 - (int)(Picadillo(i, x, 3) * 5), 1, 8, Amb(Verde((i & 1) != 0 ? 0x4F8D49u : 0x92C25Cu)));
        }
        L.R(1, y0, w - 2, fin - y0, o).R(0, y0 + 1, w, fin - y0 - 2, o).R(1, y0 + 1, w - 2, fin - y0 - 2, Amb(0x9A6440)).R(1, y0 + 1, 1, fin - y0 - 2, Amb(0xC98D55));
        L.R(1, fin - 2, w - 2, 1, Amb(0x6B4030)).R(w - 2, y0 + 1, 1, fin - y0 - 2, Amb(0x6B4030));
        const int X = 5, Y = y0 + 4;
        int W = w - 10, H = fin - y0 - 9;
        L.R(X - 1, Y - 1, W + 2, H + 2, o);
        for (var i = 0; i < W; i += 13)
        {
            L.R(X + i, Y, Math.Min(13, W - i), H, Amb((i / 13 % 3) switch { 0 => 0x6E4632, 1 => 0x64402F, _ => 0x74492F })).R(X + i, Y, 1, H, Amb(0x4A2E26));
            for (var j = 0; j < H; j++)
                if (Picadillo(i + 3, j >> 3, 4) > 0.6) L.P(X + Math.Min(W - 1, i + 4 + (int)(Picadillo(i, j >> 4, 6) * 5)), Y + j, Amb(0x5A3828));
        }
        L.R(X, Y, W, 2, Amb(0x4A2E26));
        foreach (var (i, j) in (ReadOnlySpan<(int, int)>)[(2, y0 + 2), (w - 4, y0 + 2), (2, fin - 5), (w - 4, fin - 5)]) L.R(i, j, 2, 2, Amb(0xC9CDDA)).P(i + 1, j + 1, Amb(0x5E6480));
        Pizarra(L, 0, y0 - 1, w, 10, c => Amb(c), k: 0.8, s: 4, musgo: 0.06);
        L.Tenir(1, y0 + 1, w - 2, 2, o, 0.35);
    }
}
