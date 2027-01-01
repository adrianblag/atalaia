using Atalaia.Mascotas;
using static Atalaia.Aldea.Azar;

namespace Atalaia.Aldea;

// La atalaya y su vida: la mascota de guardia, el catalejo, el fuego, los banderines y la gaviota mensajera.
internal sealed partial class Dibujos
{
    private static readonly (char, uint)[] LatonDelCatalejo = [('o', 0x3A1A18), ('a', 0xB87A22), ('b', 0xF2BE48), ('c', 0xFFF0B0), ('v', 0xBFEFFF)];

    // El catalejo según hacia dónde mira: recto (otea), tendido (las casas de los extremos) o a 45° (las de al lado)
    private static readonly string[] CatalejoRecto =
    [
        ".........oooooo",
        "...ooooooocccco",
        "oooccccobbbbbvo",
        "oabbbbbobbbbbvo",
        "ooaaaaaoaaaaavo",
        "...oooooaaaaaao",
        ".........oooooo",
    ];
    private static readonly string[] CatalejoTendido =
    [
        ".oo..............",
        "obcooo...........",
        "oabbccoooooo.....",
        ".ooaabbocccccoo..",
        "...oooaobbbbbccoo",
        "......ooabbbbbbvo",
        "........oaabbbbvo",
        ".........oooaabvo",
        "............ooavo",
        "..............oo.",
    ];
    private static readonly string[] CatalejoCercano =
    [
        ".ooo..........",
        "oabco.........",
        "oaabco........",
        ".oaabcooo.....",
        "..oaaboccoo...",
        "...ooobbbcco..",
        "....oabbbbbco.",
        "....oaabbbbbvo",
        ".....oaabbbvvo",
        "......oaabvvo.",
        ".......oavvo..",
        "........ooo...",
    ];
    private static readonly string[][] GaviotaVolando =
    [
        [".w.......w.....", ".gw.....wg.....", "..gww.wwg......", "...gwwwwwwo....", "....wwwwwwbb...", ".....gwwg......"],
        ["...............", "www.....www....", ".gwwwwwwwg.....", "...gwwwwwwo....", "....wwwwwwbb...", ".....gwwg......"],
        ["...............", "...............", "..wwwwwwww.....", "gwwgwwwwwwo....", "gg..wwwwwwbb...", ".....gwwg......"],
    ];
    private static readonly string[] GaviotaPosada =
    [
        "....www..",
        "...wwow..",
        "...wwwbb.",
        ".wwwww...",
        "ggwwww...",
        ".gggw....",
        "...b.....",
    ];
    private static readonly string[][] FilasDeGato =
    [
        ["o.o......", "ooo......", "aoa......", "oooo.....", ".oooo...o", ".oooooo.o", ".ooooooo.", ".oo.oo..."],
        ["o.o......", "ooo......", "aoa.....o", "oooo....o", ".oooo...o", ".oooooo.o", ".ooooooo.", ".oo.oo..."],
    ];

    /// <summary>La torre: fuste de sillares, cornisa, imposta, ventanas, puerta y hiedra. ty = suelo del adarve; an = ancho.</summary>
    public void Atalaya(Lienzo L, int cx, int ty, int pie, int an)
    {
        int x = cx - (an >> 1), alto = pie - ty, w = an - 6;
        var G = GranitoDeLaHora;
        L.R(x + 2, ty, w + 2, alto, G.Borde);
        Muro(L, x + 3, ty, w, alto, G, semilla: 6, alto: 5, ancho: 8, musgoDesde: 0.95);
        var sombra = Redondo(w * 0.24);
        for (var j = 0; j < alto; j++)
            for (var i = 0; i < sombra; i++)
                if (Trama(x + an - 4 - i, ty + j, 1 - (double)i / sombra)) L.Tenir(x + an - 4 - i, ty + j, 1, 1, Amb(0x4A4E70), 0.45);
        for (var i = 0; i < an; i += 4) L.R(x + i, ty + 6, 3, 4, G.Borde).R(x + i, ty + 6, 2, 3, G.Cara[3]);      // matacanes
        L.Caja(x - 1, ty, an + 2, 7, G.Cara[1], G.Borde).R(x, ty + 1, an, 1, G.Luz).R(x, ty + 5, an, 1, G.Sombra);

        var n = Math.Min(16, alto >> 2);                                                                         // el pie se ensancha
        for (var j = 0; j < n; j++)
        {
            int e = 1 + j / 3, Y = pie - n + j;
            var junta = j % 4 == 3;
            L.R(x + 2 - e, Y, e + 1, 1, Amb(O)).R(x + 3 - e, Y, e, 1, Amb(junta ? 0x7A809Au : 0xAEB3C4u)).R(x + 3 + w, Y, e + 1, 1, Amb(O)).R(x + 3 + w, Y, e, 1, Amb(junta ? 0x5E6480u : 0x7A809Au));
        }
        var imposta = ty + 10 + Redondo((alto - 24) * 0.42);
        L.R(x + 2, imposta, w + 2, 3, Amb(O)).R(x + 2, imposta, w + 2, 2, Amb(0xC9CDDA)).R(x + 2, imposta + 1, w + 2, 1, Amb(0x959BB2));
        void Saetera(int X, int Y)
        {
            L.R(X - 2, Y - 1, 7, 9, Amb(0xC9CDDA)).R(X - 1, Y, 5, 7, Amb(O)).R(X, Y + 1, 3, 5, Dia ? Amb(0x3B4468) : 0xFFD36B);
            if (!Dia) L.P(X + 1, Y + 2, 0xFFF7D6);
        }
        Saetera(cx - 1, ty + 14);
        if (alto > 58) Saetera(cx - 1, imposta + 7);

        int px = cx - 5, py = pie - 15;                                                                          // la puerta
        L.R(px - 1, py + 2, 13, 13, Amb(0xC9CDDA)).R(px, py + 1, 11, 1, Amb(0xC9CDDA)).R(px + 2, py - 1, 7, 2, Amb(0xC9CDDA));
        L.R(px, py + 3, 11, 12, Amb(O)).R(px + 1, py + 2, 9, 1, Amb(O)).R(px + 3, py + 1, 5, 1, Amb(O)).R(px + 1, py + 4, 9, 11, Amb(0x8A5E40)).R(px + 2, py + 3, 7, 1, Amb(0x8A5E40));
        for (var i = 1; i < 9; i += 2) L.R(px + 1 + i, py + 4, 1, 11, Amb(0x6B4630));
        L.R(px + 1, py + 7, 9, 1, Amb(0x5E6480)).P(px + 8, py + 9, Amb(0xFFD978));
        for (var j = 0; j < 24; j++)                                                                             // hiedra
            for (var i = 0; i < 9; i++)
                if (Picadillo(i, j, 8) > 0.2 + Math.Abs(i - 3) * 0.13 + (24 - j < 6 ? 0 : j < 9 ? 0.35 - j * 0.02 : 0))
                    L.P(x + an - 13 + i, pie - 24 + j, Amb(Picadillo(i, j, 3) > 0.55 ? 0x5C9C55u : 0x2F6A45u));
    }

    /// <summary>Las almenas, por delante de la mascota: se pintan después.</summary>
    private void Almenas(Lienzo L, int x, int y, int ancho)
    {
        const int a = 6, h = 4;
        var G = GranitoDeLaHora;
        var n = Math.Max(2, Redondo((ancho + 3) / 9.0));
        var hueco = (double)(ancho - n * a) / (n - 1);
        for (var i = 0; i < n; i++)
        {
            var X = Redondo(x + i * (a + hueco));
            L.R(X - 1, y - h, a + 2, h + 2, G.Borde).R(X, y - h + 1, a, h + 1, G.Cara[i * 7 % 3]).R(X, y - h + 1, a, 1, G.Luz).R(X + a - 1, y - h + 2, 1, h - 1, G.Sombra);
        }
        L.R(x, y, ancho, 2, G.Cara[0]).R(x, y, ancho, 1, G.Luz);
        NieveEnAlmenas(L, x, y, ancho);
    }

    public void Bandera(Lienzo L, int x, int y, double t)
    {
        var k = Paso(t, 160);
        for (var i = 0; i < 13; i++)
        {
            var d = Redondo(Math.Sin((i - k) * 0.55) * Math.Min(1.4, i * 0.25));
            L.R(x + i, y + d, 1, 8, Amb((i >> 2 & 1) != 0 ? 0xE8855Fu : 0xD9694Au)).P(x + i, y + d + 7, Amb(0xA64F35));
        }
    }

    /// <summary>El brasero de la torre: arde cuando alguien te espera.</summary>
    public void Brasero(Lienzo L, int x, int y, double t, bool arde)
    {
        var o = Amb(O);
        L.R(x, y, 7, 1, o).R(x - 4, y - 7, 9, 2, o).R(x - 3, y - 6, 7, 4, o).R(x - 2, y - 5, 5, 3, Amb(0x6A6684)).P(x - 1, y - 5, o).P(x + 1, y - 4, o).R(x - 1, y - 2, 3, 3, o);
        if (!arde) { L.R(x - 3, y - 8, 7, 1, Amb(0x6B4630)).R(x - 1, y - 9, 4, 1, Amb(0x8A5E40)); return; }
        L.Halo(x + 6, y - 10, 34, 24, 0xFFB347, Dia ? 0.3 : 0.62);
        Fuego(L, x, y - 7, t, 12);
    }

    private void Fuego(Lienzo L, int x, int y, double t, int alto)
    {
        var k = Paso(t, 110, quieto: 3);
        ReadOnlySpan<(int, double, uint)> llamas = [(4, 1, 0xD7583A), (3, 0.8, 0xF2994A), (2, 0.58, 0xFFD36B), (1, 0.32, 0xFFF6C8)];
        for (var n = 0; n < llamas.Length; n++)
        {
            var (r, f, c) = llamas[n];
            for (var i = -r; i <= r; i++)
            {
                var h = Redondo(alto * f * (1 - (double)Math.Abs(i) / (r + 1)) * (0.75 + 0.5 * Picadillo(i + 9, k, n)));
                L.R(x + i, y - h, 1, h + 1, c);
            }
        }
        if (Quieto) return;
        for (var i = 0; i < 3; i++)                                                                              // chispas
        {
            var f = (k + i * 5) % 14 / 14.0;
            L.P(x + Redondo(Math.Sin(k * 0.7 + i * 2) * 3 + f * 4), y - alto - Redondo(f * 10), f < 0.5 ? 0xFFD36Bu : 0xF2994Au);
        }
    }

    // Las letras de los banderines, de 5 × 7
    private static readonly Dictionary<char, string> Letras = new()
    {
        ['A'] = "01110100011000111111100011000110001",
        ['T'] = "11111001000010000100001000010000100",
        ['L'] = "10000100001000010000100001000011111",
        ['I'] = "11111001000010000100001000010011111",
    };

    /// <summary>Banderines de fiesta con el nombre del programa: cuelgan de una cuerda entre dos puntos.</summary>
    public void Banderines(Lienzo L, int xa, int ya, int xb, int yb, int comba)
    {
        const string nombre = "ATALAIA";
        const int paso = 12;
        int Cuerda(int x)
        {
            var f = (double)(x - xa) / (xb - xa);
            return Redondo(ya + (yb - ya) * f + Math.Sin(f * Math.PI) * comba);
        }
        var inicio = Redondo((xa + xb) / 2.0 - (nombre.Length * paso - 2) / 2.0);
        for (var x = xa; x <= xb; x++) L.P(x, Cuerda(x), Amb(0x5A4334));
        var q = Dia ? 0 : Noche ? 0.45 : 0.3;
        uint T(uint c) => Mezcla(c, Amb(c), q);
        for (var i = 0; i < nombre.Length; i++)
        {
            int X = inicio + i * paso, Y = Cuerda(X + 5);
            var ia = i is 4 or 5;
            uint c = T(ia ? 0xD9694Au : (i & 1) != 0 ? 0xF3E3BEu : 0xFBF1DAu), b = T(ia ? 0xA64F35u : 0xD3B98Cu);
            L.R(X - 1, Y, 12, 13, T(O)).Borrar(X - 1, Y + 12).Borrar(X + 10, Y + 12);
            for (var j = 1; j < 4; j++) L.R(X + j, Y + 12 + j, 10 - 2 * j, 1, T(O));
            L.R(X, Y + 1, 10, 11, c).R(X, Y + 1, 10, 1, b).R(X + 1, Y + 12, 8, 1, c).R(X + 2, Y + 13, 6, 1, b).R(X + 3, Y + 14, 4, 1, b);
            var letra = Letras[nombre[i]];
            for (var n = 0; n < letra.Length; n++)
                if (letra[n] == '1') L.P(X + 2 + n % 5, Y + 4 + n / 5, ia ? 0xFFF3DCu : 0x4A2A3Au);
        }
    }

    /* ── la mascota de guardia ── */

    /// <summary>Lo que hace falta saber para pintar a la mascota en su torre.</summary>
    /// <param name="Cx">El centro de la torre.</param>
    /// <param name="Ty">El suelo del adarve.</param>
    /// <param name="Saludo">Ms desde que le has pulsado sin que señale a nadie, o null.</param>
    /// <param name="Arde">Si el brasero le da luz.</param>
    public readonly record struct Puesto(int Cx, int Ty, int Ancho, EstadoDelVigia Vigia, double? Saludo, bool Arde);

    /// <summary>
    /// El vigía: saluda, otea, avisa o apunta con el catalejo a <paramref name="mira"/>, con la línea de su mirada en
    /// <paramref name="vista"/> (el mismo lienzo, detrás de carteles y banderines).
    /// </summary>
    public void Guardia(Lienzo L, Lienzo vista, Puesto T, double t, Mirada? mira)
    {
        var lado = mira is null ? 0 : mira.X < T.Cx ? -1 : 1;
        int x = T.Cx + lado * Redondo(T.Ancho * 0.14), y = T.Ty - 3, k = Paso(t, 125);
        var n = LuzEnLaTorre(T);
        var laton = new (char, uint)[LatonDelCatalejo.Length];
        for (var i = 0; i < laton.Length; i++)
        {
            var (letra, c) = LatonDelCatalejo[i];
            laton[i] = (letra, letra == 'v' ? c : Mezcla(c, Amb(c), n));
        }
        void Delante() => Almenas(L, T.Cx - (T.Ancho >> 1), T.Ty, T.Ancho);
        void Ella(PoseDeMascota pose, bool espejo, int dy = 0) => Mascota(L, pose, x, y - dy, n, espejo);
        // Lo que levanta del suelo, con dos píxeles de aire, y por dónde le sale el catalejo
        var alto = Foto(PoseDeMascota.Base, n).AnclaY + 2;
        var (ox, oy) = mascota.Figura.Catalejo;

        if (T.Saludo is { } ms)                                                                                  // le has pulsado y no hay nada: te saluda
        {
            var f = (int)Math.Floor(ms / 130);
            Ella(f % 4 < 2 ? PoseDeMascota.BrazoArriba : PoseDeMascota.BrazoMedio, false, f % 4 == 1 ? 2 : 0);
            Delante();
            return;
        }
        if (mira is null && T.Vigia != EstadoDelVigia.Calma)
        {
            Vigia(L, x, y, T.Vigia, k, n, alto);
            Delante();
            return;
        }
        if (mira is null)                                                                                        // otea a un lado y a otro, 6 s cada vez
        {
            var c = Quieto ? 60 : k % 96;
            var izquierda = c >= 48;
            var f = c % 48;
            Ella(f is 20 or 21 ? PoseDeMascota.Parpadeo : (f >> 3 & 1) != 0 ? PoseDeMascota.Respira : PoseDeMascota.Base, izquierda);
            Delante();
            if (f is > 3 and < 45) L.Filas(CatalejoRecto, laton, izquierda ? x - ox - 15 : x + ox, y + oy - (f >> 4 & 1), izquierda);
            return;
        }

        var derecha = lado > 0;
        var salto = mira.Espera && !Quieto && k % 14 < 2 ? 1 : 0;
        if (mira.Espera) Ella(k % 4 < 2 ? PoseDeMascota.BrazoArriba : PoseDeMascota.BrazoMedio, derecha, salto);
        else Ella((k >> 3 & 1) != 0 ? PoseDeMascota.Respira : PoseDeMascota.Base, !derecha);
        Delante();
        var inclinacion = (double)Math.Abs(mira.X - x) / Math.Max(1, mira.Y - y);
        var F = inclinacion > 1.15 ? CatalejoTendido : CatalejoCercano;
        int a = F[0].Length, fx = derecha ? x + ox - 1 : x - ox + 1 - a, fy = y + oy - 1 - salto;
        L.Filas(F, laton, fx, fy, !derecha);
        if (mira.Espera) Sprite(L, "fx.bocadillo", x - 4 + (derecha ? -3 : 3), Math.Max(1, y - alto - 11 - (k % 12 < 6 ? 0 : 1)), espejo: derecha);

        // La mirada: guiones que caminan en arco del catalejo a la casa
        int x0 = derecha ? fx + a : fx - 1, y0 = fy + F.Length, dx = mira.X - x0, dy = mira.Y - y0;
        double cx = x0 + (derecha ? 1 : -1) * Math.Max(16, Math.Min(34, Math.Abs(dx) * 0.7)), cy = y0 + dy * 0.28;
        double largo = Math.Sqrt((double)dx * dx + (double)dy * dy) * 1.06, fase = Quieto ? 0 : t / 110 % 8;
        uint c1 = mira.Espera ? 0xFFE27Au : 0xFFF6E0u, c2 = Amb(0x5A3A4A);
        for (var q = 2 + fase; q < largo - (mira.Espera ? 14 : 8); q += 8)
            for (var e = 0; e < 3; e++)
            {
                double f = (q + e) / largo, v = 1 - f;
                int X = Redondo(v * v * x0 + 2 * v * f * cx + f * f * mira.X), Y = Redondo(v * v * y0 + 2 * v * f * cy + f * f * mira.Y);
                vista.P(X, Y + 1, c2).P(X, Y, c1);
            }
    }

    /// <summary>
    /// La mascota de frente y sin catalejo, que respira y parpadea: para verla bien mientras se hace, en el mirador de Ajustes
    /// (en la aldea no sale: el boceto no la tiene).
    /// </summary>
    public void Posa(Lienzo L, Puesto T, double t)
    {
        var f = Paso(t, 125) % 48;
        Mascota(L, f is 20 or 21 ? PoseDeMascota.Parpadeo : (f >> 3 & 1) != 0 ? PoseDeMascota.Respira : PoseDeMascota.Base, T.Cx, T.Ty - 3, LuzEnLaTorre(T));
        Almenas(L, T.Cx - (T.Ancho >> 1), T.Ty, T.Ancho);
    }

    // Cuánto le llega la luz de la hora: junto al fuego, menos
    private double LuzEnLaTorre(Puesto T) => (Dia ? 0 : Noche ? 0.42 : 0.35) * (T.Arde ? 0.4 : 1);

    /// <summary>El vigía cuando no otea ni señala: cansado por el límite o dormido.</summary>
    private void Vigia(Lienzo L, int x, int y, EstadoDelVigia estado, int k, double luz, int alto)
    {
        switch (estado)
        {
            case EstadoDelVigia.Duerme:
                Mascota(L, (k / 8 & 1) != 0 ? PoseDeMascota.Mesa1 : PoseDeMascota.Mesa0, x, y, luz);
                var z = Quieto ? 4 : (k >> 1) % 12;
                if (z > 2) Sprite(L, "fx.zS", x + 9, y - alto - (z >> 2));
                if (z > 6) Sprite(L, "fx.zL", x + 13, y - alto - 6 - (z >> 2));
                break;
            case EstadoDelVigia.Limite:
                Mascota(L, (k / 6 & 1) != 0 ? PoseDeMascota.Cansado1 : PoseDeMascota.Cansado0, x, y, luz);
                if ((k >> 2) % 6 < 3) Sprite(L, "fx.gota", x + 9, y - alto + 1);
                break;
        }
    }

    /* ── lo que vuela, corre y echa humo ── */

    private (char, uint)[] PlumasDeGaviota => [('w', Amb(0xFFFFFF)), ('g', Amb(0x9FB0C8)), ('o', Amb(O)), ('b', Amb(0xF2A63B))];

    /// <summary>La gaviota mensajera en vuelo con una carta, o posada en su palo.</summary>
    public void Gaviota(Lienzo L, int x, int y, double t, bool izquierda, bool posada)
    {
        var B = new Lienzo(19, 15);
        if (posada)
        {
            B.Filas(GaviotaPosada, PlumasDeGaviota, 5, 3, izquierda).Contorno(Amb(O));
            L.Copiar(B, x - 9, y - 10);
            return;
        }
        var X = izquierda ? 10 : 3;
        uint T(uint c) => Mezcla(c, Amb(c), 0.35);
        B.R(X, 8, 6, 4, T(0xFFF6DC)).P(X, 8, T(0xD3B98C)).P(X + 5, 8, T(0xD3B98C)).P(X + 1, 9, T(0xD3B98C)).P(X + 4, 9, T(0xD3B98C)).R(X + 2, 9, 2, 2, T(0xC4442E));
        ReadOnlySpan<int> alas = [0, 1, 2, 1];
        B.Filas(GaviotaVolando[alas[Paso(t, 130) % 4]], PlumasDeGaviota, 2, 2, izquierda).Contorno(Amb(O));
        L.Copiar(B, x - 9, y - 6);
    }

    /// <summary>Un pájaro lejano.</summary>
    public void Pajaro(Lienzo L, int x, int y, double t, int f)
    {
        var c = Amb(0xFFFFFF);
        ReadOnlySpan<int> alas = [0, 1, 2, 1];
        L.P(x, y, c);
        switch (alas[Quieto ? f % 3 : (int)Math.Floor(t / 240 + f) % 4])
        {
            case 0: L.P(x - 1, y - 1, c).P(x + 1, y - 1, c).P(x - 2, y - 2, c).P(x + 2, y - 2, c); break;
            case 1: L.R(x - 2, y - 1, 2, 1, c).R(x + 1, y - 1, 2, 1, c).P(x - 3, y, c).P(x + 3, y, c); break;
            default: L.R(x - 2, y, 5, 1, c).P(x - 3, y + 1, c).P(x + 3, y + 1, c); break;
        }
    }

    /// <summary>
    /// Humo: trabajar se ve de lejos. Bolas que nacen pequeñas, crecen, se tuercen con el viento y se deshacen en trama;
    /// <paramref name="n"/>, cuántos trabajan (1..3).
    /// </summary>
    public void Humo(Lienzo L, int x, int y, double t, int n, int alto = 24, int viento = 13)
    {
        uint[] C = Noche ? [0xA9B0D6, 0x7F88B8, 0x5C6699] : Dia ? [0xFFFFFF, 0xE3E8EC, 0xB9C3CE] : [0xFFE6CF, 0xE9B9AE, 0xB98795];
        int N = 5 + n, grueso = alto < 14 ? 2 : 3;
        var k = Quieto ? 0.37 : t / 4200;
        for (var i = N - 1; i >= 0; i--)
        {
            var f = (k + (double)i / N) % 1;
            var r = Math.Min(grueso, f < 0.12 ? 1 : f < 0.32 ? 2 : f < 0.8 ? 3 : 2);
            int X = Redondo(x + (alto < 14 ? f : f * f) * viento + Math.Sin(f * 7 + i) * 1.4), Y = Redondo(y - f * alto);
            var denso = f > 0.62 ? 1 - (f - 0.62) / 0.42 : 1;
            for (var j = -r; j <= r; j++)
                for (var m = -r; m <= r; m++)
                {
                    if (m * m + j * j > r * r + 0.8 || !Trama(X + m, Y + j, denso)) continue;
                    var l = m + j * 1.4;
                    L.P(X + m, Y + j, l < -r * 0.3 ? C[0] : l < r * 0.9 ? C[1] : C[2]);
                }
        }
    }

    /// <summary>El gato negro del tejado: mueve el rabo y parpadea.</summary>
    public void Gato(Lienzo L, int x, int y, double t)
    {
        var rabo = !Quieto && (int)Math.Floor(t / 700) % 5 == 0 ? 1 : 0;
        var ciega = !Quieto && (int)Math.Floor(t / 180) % 21 == 0;
        L.Filas(FilasDeGato[rabo], [('o', Amb(0x3A3048)), ('a', ciega ? Amb(0x3A3048) : Noche ? 0xFFE08A : Amb(0xF4C04E))], x, y - 8).P(x, y - 4, Amb(0x6B5E80));
    }

    /// <summary>Luciérnagas: solo de noche, pocas y a su aire.</summary>
    public void Luciernagas(Lienzo L, int x0, int y0, int w, int h, double t)
    {
        var n = Math.Max(4, Redondo(w * h / 1500.0));
        var az = new Azar(12);
        for (var i = 0; i < n; i++)
        {
            double X = x0 + az.Otro() * w, Y = y0 + az.Otro() * h, f = az.Otro() * 6.28, k = Quieto ? i * 1.9 : t / 1300 + f;
            if (Math.Sin(k) < 0.1) continue;
            int x = Redondo(X + Math.Sin(k * 0.6 + f) * 5), y = Redondo(Y + Math.Cos(k * 0.5) * 3);
            L.P(x, y, 0xF4FF9E);
            if (Math.Sin(k) > 0.75) L.P(x + 1, y, 0x8FA85E).P(x - 1, y, 0x8FA85E).P(x, y - 1, 0x8FA85E).P(x, y + 1, 0x8FA85E);
        }
    }
}
