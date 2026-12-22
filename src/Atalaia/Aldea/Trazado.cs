using static Atalaia.Aldea.Azar;

namespace Atalaia.Aldea;

/// <summary>El sitio de una casa y de su cartel, en píxeles de arte.</summary>
internal sealed class Parcela
{
    public required Vecina Cuenta { get; init; }
    public required int Indice { get; init; }
    public int Fila { get; init; }

    /// <summary>La y del suelo.</summary>
    public int G { get; init; }

    /// <summary>El centro de la habitación.</summary>
    public int Cx { get; init; }

    public int CasaX { get; init; }
    public int CasaW { get; init; }
    public int Margen { get; init; }
    public int Ala { get; init; }
    public int AlaLado { get; init; }
    public int Farol { get; init; }

    /// <summary>Hacia qué lado (−1 o 1) queda el campo de la casa, y cuánto hueco tiene ahí.</summary>
    public int Lado { get; init; }
    public int Hueco { get; init; }
    public int LibreX { get; init; }

    /// <summary>Su columna, en los repartos con el cartel debajo.</summary>
    public int X0 { get; init; }
    public int Cw { get; init; }

    /// <summary>En la ventana estrecha: la casa y el cartel, pegados.</summary>
    public bool Corto { get; init; }

    public required CartelDeParcela Cartel { get; init; }
}

/// <summary>El cartel de una casa: su sitio y qué cabe en él.</summary>
/// <param name="Css">Su ancho en DIP.</param>
/// <param name="Sesiones">Cuántas sesiones se enseñan.</param>
/// <param name="Junto">Si el estado de cada sesión baja a su segunda línea (cartel estrecho).</param>
/// <param name="AltoDeGrafica">En píxeles de interfaz; 0, sin gráfica.</param>
/// <param name="Hueco">DIP libres en el cartel alto, sin contar la gráfica.</param>
internal sealed record CartelDeParcela(int X, int Y, int W, int H, double Css, int Sesiones, bool Junto, int AltoDeGrafica, double Hueco);

/// <summary>Los tres repartos de la aldea.</summary>
internal enum Reparto
{
    /// <summary>Hasta 4 cuentas: una fila de casas con el cartel alto debajo.</summary>
    Fila,

    /// <summary>Hasta 4 cuentas en una ventana estrecha: dos filas de dos, con el cartel al lado.</summary>
    AlLado,

    /// <summary>De 5 cuentas en adelante: filas de hasta cuatro, con el cartel bajo.</summary>
    Bajo,
}

/// <summary>
/// El reparto de la ladera para un tamaño de ventana, todo en píxeles de arte: el port de <c>plan()</c> de
/// <c>design/ventana/a-aldea.js</c>. Puro: solo cuentas.
/// </summary>
internal sealed class Trazado
{
    // Alturas del contenido de un cartel, en DIP: las mismas que usa la vista
    public const int AltoDeEstado = 24, AltoDeSesion = 18, AltoDeDetalle = 16, HuecoDeUso = 6, AltoDeUso = 18, AltoDeNombre = 20, AltoDeCabecera = 22;

    private readonly double _ladera;

    /// <param name="w">Ancho de la ventana (sin la barra de título), en píxeles de arte.</param>
    /// <param name="alto">Su alto.</param>
    /// <param name="p">DIP que mide un píxel de arte.</param>
    /// <param name="pui">DIP que mide un píxel de interfaz (el de las gráficas y los glifos).</param>
    public Trazado(int w, int alto, IReadOnlyList<Vecina> cuentas, double p, double pui)
    {
        W0 = w;
        var n = cuentas.Count;
        AnchoDelTablon = Lim(Redondo(w * 0.225), 88, 126);
        XDelTablon = w - AnchoDelTablon - 3;
        W = XDelTablon - 2;
        int pasoUna = W > 460 ? 30 : W > 400 ? 22 : 14, colsUna = Math.Max(2, n), cwUna = (W - pasoUna) / colsUna;
        Reparto = n > 4 ? Reparto.Bajo : cwUna >= 78 && cwUna * p >= 228 && alto >= 232 ? Reparto.Fila : Reparto.AlLado;
        var lado = Reparto == Reparto.AlLado;

        int cols;
        if (Reparto == Reparto.Fila) (cols, Paso) = (colsUna, pasoUna);
        else if (lado) (cols, Paso) = (2, W > 420 ? 30 : W > 320 ? 18 : 8);
        else (cols, Paso) = (W >= 4 * 78 + 14 && (W - 14) / 4.0 * p > 246 ? 4 : W >= 3 * 80 + 8 ? 3 : 2, W > 460 ? 30 : 14);
        var cw = (W - Paso) / cols;
        Filas = (n + cols - 1) / cols;
        var antes = cols >= 3 ? 2 : 1;                                                 // columnas a la izquierda del camino
        int Columna(int i) => i * cw + (i >= antes ? Paso : 0) + 1;
        Cc = antes * cw + (Paso >> 1) + 1;

        if (lado) AlLado(cuentas, alto, cw, Columna, p, pui);
        else if (Reparto == Reparto.Fila) EnFila(cuentas, alto, cw, antes, Columna, p, pui);
        else Bajo(cuentas, alto, cw, cols, antes, Columna, p);

        Horizonte = Redondo(Cima * 0.72);
        AltoDeLaTorre = Lim(Cima - 38, 36, Reparto == Reparto.Fila ? 104 : 84);
        AnchoDeLaTorre = Lim(Redondo(AltoDeLaTorre * 0.8), 42, 56);
        Ty = Cima - AltoDeLaTorre;
        _ladera = Math.Max(60, W * 0.19);
    }

    public Reparto Reparto { get; }

    public int W0 { get; }

    /// <summary>El ancho de la aldea, a la izquierda del tablón.</summary>
    public int W { get; }

    /// <summary>El alto de la escena: el de la ventana o más, si no caben todas las casas (entonces se desplaza).</summary>
    public int H { get; private set; }

    public int XDelTablon { get; }
    public int AnchoDelTablon { get; }

    public List<Parcela> Casas { get; } = [];

    public int Filas { get; }

    /// <summary>La y del suelo de cada fila.</summary>
    public List<int> G { get; } = [];

    /// <summary>El centro del camino (y de la torre) y el ancho que deja entre las casas.</summary>
    public int Cc { get; }
    public int Paso { get; }

    /// <summary>La cima de la colina: el pie de la torre.</summary>
    public int Cima { get; private set; }

    /// <summary>El suelo del adarve.</summary>
    public int Ty { get; }

    public int AltoDeLaTorre { get; }
    public int AnchoDeLaTorre { get; }
    public int Horizonte { get; }

    /// <summary>El alto del cartel (en los repartos con el cartel debajo) y lo que sube el piso de arriba.</summary>
    public int AltoDelCartel { get; private set; }
    public int Piso { get; private set; }

    /// <summary>Cartel bajo con sitio para el reinicio de cada barra.</summary>
    public bool Amplio { get; private set; }

    /// <summary>El suelo de una fila ondula: pasa por el pie de cada casa.</summary>
    public int Suelo(int f, int x)
    {
        Parcela? a = null;
        foreach (var k in Casas)                                                       // dentro de una fila van de izquierda a derecha
        {
            if (k.Fila != f) continue;
            if (x < k.Cx || (a is null && x <= k.Cx)) return a is null ? k.G : Redondo(a.G + (k.G - a.G) * Suave((double)(x - a.Cx) / (k.Cx - a.Cx)));
            a = k;
        }
        return a?.G ?? G[f];
    }

    /// <summary>El borde de arriba del bancal de una fila.</summary>
    public int Fondo(int f, int x) => Suelo(f, x) - (Reparto == Reparto.AlLado ? 40 : 33) + Redondo((Ruido(x / 34.0, f, 31) - 0.5) * 7);

    /// <summary>El perfil de la colina de la torre.</summary>
    public int Colina(int x)
    {
        var u = (x - Cc) / _ladera;
        return Cima + Redondo((1 - Math.Exp(-(u * u))) * (Reparto == Reparto.AlLado ? 26 : 22) + (Ruido(x / 22.0, 2, 17) - 0.5) * 5 * Math.Min(1, Math.Abs(x - Cc) / 40.0));
    }

    /// <summary>El centro del camino en cada y: serpentea por la colina y baja casi recto entre las casas.</summary>
    public double Camino(int y)
    {
        if (y >= G[0]) return Cc + Math.Sin((y - G[0]) / 24.0) * Math.Min(4, Paso / 8.0);
        var f = (double)(y - Cima) / Math.Max(1, G[0] - Cima);
        return Cc + Math.Sin(f * Math.PI * 1.9) * (Reparto == Reparto.AlLado ? 13 : 7) * (1 - f * 0.35) * Math.Sin(Math.Min(1, f) * Math.PI);
    }

    /// <summary>Dos filas de dos, con el cartel al lado de su casa; las casas se alternan dentro y fuera.</summary>
    private void AlLado(IReadOnlyList<Vecina> cuentas, int hv, int cw, Func<int, int> columna, double p, double pui)
    {
        var pie = hv > 300 ? 28 : hv > 260 ? 23 : 11;
        Cima = Redondo(hv * (hv < 260 ? 0.35 : 0.335));
        int g0 = Cima + Lim(Redondo(hv * 0.25), 58, 82), g1 = hv - pie;
        H = Math.Max(hv, g0 + 70 + pie);
        if (Filas > 1) G.AddRange([g0, H - pie]);
        else G.Add(Redondo((g0 + g1) / 2.0));
        int m = cw >= 160 ? 8 : 6, ala = cw >= 200 ? 18 : cw >= 165 ? 13 : 0, casaW = 56 + 2 * m + ala;
        var corto = cw < 160;
        int junta = corto ? -1 : 8, cartW = Math.Min(cw - casaW - junta - 2, Math.Max(105, (int)Math.Ceiling(300 / p)));
        var alto = (G.Count > 1 ? G[1] : H) - G[0] - (hv < 260 ? 8 : 24);
        ReadOnlySpan<int> desnivel = [5, -2, -2, 3];
        for (var i = 0; i < cuentas.Count; i++)
        {
            int f = i >> 1, col = i & 1, x0 = columna(col);
            var casaDentro = f % 2 == 0;
            var casaDer = col == 0 ? casaDentro : !casaDentro;
            var hueco = Math.Max(0, cw - casaW - cartW - junta - 2);
            var g = G[f] + (int)(desnivel[f % 2 * 2 + col] * (hv < 260 ? 0.5 : 1));
            int fuera = Redondo(hueco * 0.86), sep = hueco - fuera, x1 = col == 0 ? x0 + fuera : x0;
            var (n, junto, grafica, alturaCss) = MedirAlLado(cuentas[i].Sesiones, cartW * p, alto * p, p, pui);
            var ch = (int)Math.Ceiling(alturaCss / p);
            int casaX = casaDer ? x1 + cartW + sep + junta : x1 + 3, cartX = casaDer ? x1 : casaX + casaW + sep + junta, haciaCartel = casaDer ? -1 : 1;
            Casas.Add(new Parcela
            {
                Cuenta = cuentas[i], Indice = i, Fila = f, G = g, Margen = m, Ala = ala, AlaLado = -haciaCartel,
                Cx = casaX + (haciaCartel > 0 ? ala : 0) + m + 28, CasaX = casaX, CasaW = casaW, Corto = corto,
                Farol = corto ? (casaDentro ? -haciaCartel : 0) : haciaCartel,
                Cartel = new CartelDeParcela(cartX, g + 1 - ch, cartW, ch, cartW * p, n, junto, grafica ? 21 : 0, 0),
                LibreX = col == 0 ? x0 : x1 + casaW + sep + junta + cartW + 3, Hueco = fuera, Lado = col == 0 ? -1 : 1,
            });
        }
    }

    /// <summary>Una fila de casas, de dos pisos si hay altura, con el cartel alto debajo.</summary>
    private void EnFila(IReadOnlyList<Vecina> cuentas, int hv, int cw, int antes, Func<int, int> columna, double p, double pui)
    {
        const int m = 8;
        int pie = hv >= 320 ? 20 : hv >= 270 ? 14 : 9, ala = cw >= 130 ? 18 : cw >= 112 ? 16 : 0, casaW = 72 + ala, cartW = Math.Min(cw - 4, 136);
        var css = cartW * p;
        var GR = 24 + (int)Math.Ceiling(21 * pui);                                     // la gráfica más pequeña, con su pie
        (int N, bool Junto, double H)[] Medir(double max) => [.. cuentas.Select(c => MedirAlto(c.Sesiones, css, max, p))];
        static double Mayor((int N, bool Junto, double H)[] z) => z.Length == 0 ? 0 : z.Max(x => x.H);
        int piso = 26, cielo = 82 + 88;
        if (hv - pie - cielo < (int)Math.Ceiling((Mayor(Medir(1e4)) + 24) / p) && hv - pie - cielo < 84) (piso, cielo) = (0, 82 + 59);   // sin altura para dos pisos, casas bajas
        var max = (hv - pie - cielo) * p;
        var md = Medir(max);
        var necesario = Mayor(md);
        var grafica = necesario + GR <= max;
        var sobra = Math.Max(0, max - necesario - (grafica ? GR : 0));
        var ch = Math.Min(hv - pie - cielo, (int)Math.Ceiling((necesario + (grafica ? GR + Math.Min(sobra * 0.4, 24 * pui) : 0)) / p));
        var g0 = hv - pie - ch;
        H = hv;
        G.Add(g0);
        AltoDelCartel = ch;
        Piso = piso;
        Cima = g0 - (piso > 0 ? 88 : 59);
        ReadOnlySpan<int> desnivel = [4, -3, 0, 3];
        ReadOnlySpan<double> corrido = [0.4, -0.3, 0.3, -0.4];
        for (var i = 0; i < cuentas.Count; i++)
        {
            int x0 = columna(i), dentro = i < antes ? 1 : -1, casaX = x0 + Redondo((cw - casaW) / 2.0) + Redondo((cw - casaW - 8) / 2.0 * corrido[i % 4]);
            int alaLado = i % 3 == 1 ? 1 : -1, g = g0 + desnivel[i % 4], h = ch - desnivel[i % 4];
            var hueco = h * p - md[i].H;
            var ag = grafica ? (int)Math.Floor((hueco - 24) / pui) : 0;
            Casas.Add(new Parcela
            {
                Cuenta = cuentas[i], Indice = i, Fila = 0, G = g, Margen = m, Ala = ala, AlaLado = alaLado,
                Cx = casaX + (alaLado < 0 ? ala : 0) + m + 28, CasaX = casaX, CasaW = casaW, Farol = dentro,
                Cartel = new CartelDeParcela(x0 + Redondo((cw - cartW) / 2.0), g + 1, cartW, h, css, md[i].N, md[i].Junto, Lim(ag, 0, 34), hueco),
                X0 = x0, Cw = cw, Lado = -dentro,
            });
        }
    }

    /// <summary>Varias filas de casas bajas con el cartel bajo debajo. Si no caben, la aldea sigue hacia abajo.</summary>
    private void Bajo(IReadOnlyList<Vecina> cuentas, int hv, int cw, int cols, int antes, Func<int, int> columna, double p)
    {
        Amplio = hv >= 318;
        var ch = (int)Math.Ceiling(((Amplio ? 79 : 61) + 4 * p) / p);
        AltoDelCartel = ch;
        bool Cabe(int g, int s) => g + (Filas - 1) * (57 + ch + s) + ch + 9 <= hv;
        bool holgado = Cabe(145, 18), prieto = !holgado && Cabe(131, 13);
        int minimo = prieto ? 131 : 145, paso0 = 57 + ch + (prieto ? 13 : holgado ? 18 : 34), necesario = minimo + (Filas - 1) * paso0 + ch + 9, extra = Math.Max(0, hv - necesario);
        H = Math.Max(hv, necesario);
        var g0 = minimo + Redondo(extra * (Filas > 1 ? (extra < 30 ? 0.2 : 0.45) : 0.7));
        var paso = paso0 + (Filas > 1 ? Redondo(extra * (extra < 30 ? 0.7 : 0.38) / (Filas - 1)) : 0);
        for (var f = 0; f < Filas; f++) G.Add(g0 + f * paso);
        Cima = g0 - 59;
        const int m = 8;
        int ala = cw >= 112 ? 16 : 0, casaW = 72 + ala, cartW = Math.Min(cw - 4, 110);
        ReadOnlySpan<int> desnivel = [4, -4, -1, 3, -3, 3, -2, 4, 3, -2, 4, -1];
        ReadOnlySpan<double> corrido = [0.5, -0.4, 0.3, -0.5];
        for (var i = 0; i < cuentas.Count; i++)
        {
            int f = i / cols, col = i % cols, x0 = columna(col), g = G[f] + desnivel[f % 3 * 4 + col], dentro = col < antes ? 1 : -1;
            var casaX = x0 + Redondo((cw - casaW) / 2.0) + Redondo((cw - casaW - 8) / 2.0 * corrido[(i * 3 + f) % 4]);
            var alaLado = i % 3 == 1 ? 1 : -1;
            Casas.Add(new Parcela
            {
                Cuenta = cuentas[i], Indice = i, Fila = f, G = g, Margen = m, Ala = ala, AlaLado = alaLado,
                Cx = casaX + (alaLado < 0 ? ala : 0) + m + 28, CasaX = casaX, CasaW = casaW,
                Farol = cw < 84 && col != antes - 1 && col != antes ? 0 : dentro,
                Cartel = new CartelDeParcela(x0 + Redondo((cw - cartW) / 2.0), g + 1, cartW, ch, cartW * p, 1, false, 0, 0),
                X0 = x0, Cw = cw, Lado = -dentro,
            });
        }
    }

    /// <summary>Cuántas sesiones caben en un cartel de <paramref name="max"/> DIP y cuánto miden con lo demás (<paramref name="fijo"/>).</summary>
    private static (int N, double H) Caben(int sesiones, double fijo, double max)
    {
        double De(int k) => fijo + (k > 0 ? k * (AltoDeSesion + AltoDeDetalle) + (k < sesiones ? AltoDeDetalle : 0) : AltoDeSesion) + HuecoDeUso + 2 * AltoDeUso;
        var n = sesiones;
        while (n > 1 && De(n) > max) n--;
        return (n, De(n));
    }

    private static (int N, bool Junto, bool Grafica, double H) MedirAlLado(int sesiones, double css, double max, double p, double pui)
    {
        var (n, h) = Caben(sesiones, 4 * p + 7 + AltoDeNombre + AltoDeEstado, max);
        var alto = 25 + (int)Math.Ceiling(21 * pui);
        var cabe = h + alto <= max;
        return (n, css < 230, cabe, h + (cabe ? alto : 0));
    }

    private static (int N, bool Junto, double H) MedirAlto(int sesiones, double css, double max, double p)
    {
        var (n, h) = Caben(sesiones, 4 * p + 12 + AltoDeCabecera, max);
        return (n, css < 236, h);
    }
}
