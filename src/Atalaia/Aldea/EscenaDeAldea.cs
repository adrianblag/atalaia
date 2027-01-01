using Atalaia.Diorama;
using Atalaia.Motor;
using static Atalaia.Aldea.Azar;

namespace Atalaia.Aldea;

/// <summary>El vuelo de la gaviota que lleva la carta de una sesión que ha terminado: de qué casa sale y cuánto hace (ms).</summary>
internal readonly record struct Vuelo(string IdDeCuenta, double Ms);

/// <summary>Lo que cambia de un fotograma a otro sin tocar la ladera.</summary>
/// <param name="Elegida">El id de la cuenta con la ficha abierta.</param>
/// <param name="Encima">El de la que está bajo el ratón o con el foco.</param>
/// <param name="Saludo">Ms desde que le has pulsado al vigía sin que señale a nadie, o null.</param>
internal sealed record Momento(double T, Vuelo? Vuelo = null, double? Saludo = null, string? Elegida = null, string? Encima = null);

/// <summary>
/// La aldea pintada para un tamaño, unas cuentas, una hora, un tema y una época: el port de <c>pintarFijo</c> y
/// <c>pintarVivo</c> de <c>design/ventana/a-aldea.js</c>. <see cref="PintarFijo"/> hace la ladera (lo caro, una vez;
/// puede ir en otro hilo) y <see cref="PintarVivo"/>, cada fotograma encima.
/// </summary>
internal sealed class EscenaDeAldea
{
    /// <summary>Cuánto mira el vigía a cada cuenta que te espera, cuando son varias.</summary>
    public const double Turno = 5000;

    /// <summary>Lo que dura el vuelo de la gaviota, y hasta cuándo mira el vigía la casa de la que salió.</summary>
    public const double DuracionDelVuelo = 6000, MiradaAlVuelo = 7000;

    private readonly Horno _horno;
    private readonly Dibujos _arte;
    private readonly Trazado _trazado;
    private readonly Func<Mirada, (int W, int H)> _letrero;
    private readonly Casa[] _casas;
    private readonly List<(int X, int Y, int Rx, int Ry, uint Color, double Fuerza)> _halos = [];
    private readonly Lienzo _fijo;
    private readonly Lienzo _vivo;
    private readonly EstadoDelVigia _vigia;
    private Lienzo _enCielo = null!, _enMar = null!, _trasCasas = null!, _trasTablas = null!, _enPrado = null!;
    private byte[] _tablas = [];
    private int _astro, _finDelMar;
    private double _aparte;
    private (int X, int Y) _faro;
    private (int X, int Y)? _muneco;
    private (int X, int Y, int H)? _abeto;
    private (int X0, int X1, int Y)? _fiesta;

    /// <param name="letrero">Lo que mide (en píxeles de arte) el letrero de la torre para una mirada: depende de su texto.</param>
    public EscenaDeAldea(Horno horno, Dibujos arte, Trazado trazado, Func<Mirada, (int W, int H)> letrero)
    {
        _horno = horno;
        _arte = arte;
        _trazado = trazado;
        _letrero = letrero;
        _casas = [.. trazado.Casas.Select(k => new Casa(k))];
        _fijo = new Lienzo(trazado.W0, trazado.H);
        _vivo = new Lienzo(trazado.W0, trazado.H);
        _vigia = EstadoDelVigiaDe(trazado.Casas.Select(k => k.Cuenta));
    }

    /// <summary>Una casa ya puesta en la ladera, con su habitación viva.</summary>
    private sealed class Casa(Parcela parcela)
    {
        public Parcela K { get; } = parcela;
        public PuntosDeCasa P { get; set; } = null!;
        public int AltoDelHumo { get; set; } = 24;
        public int Viento { get; set; } = 13;
        public Motor.Escena Sala { get; } = new();
        public uint[] Bufer { get; set; } = [];
        public bool SalaCompuesta { get; set; }
    }

    public Trazado Trazado => _trazado;

    public Dibujos Arte => _arte;

    /// <summary>La ladera, quieta.</summary>
    public Lienzo Fijo => _fijo;

    /// <summary>El último fotograma.</summary>
    public Lienzo Vivo => _vivo;

    public PuntosDeCasa Puntos(int indice) => _casas[indice].P;

    /// <summary>A quién mira el vigía en el último fotograma, y la esquina y el tamaño de su letrero.</summary>
    public Mirada? Mira { get; private set; }

    public (int X, int Y, int W, int H) Letrero { get; private set; }

    /// <summary>Alguien te espera &gt; hay sesiones &gt; límite &gt; todo dormido.</summary>
    public static EstadoDelVigia EstadoDelVigiaDe(IEnumerable<Vecina> cuentas)
    {
        var estado = EstadoDelVigia.Duerme;
        foreach (var c in cuentas)
        {
            if (c.Estado == EstadoDeCasa.Espera) return EstadoDelVigia.Espera;
            if (c.Sesiones > 0) estado = EstadoDelVigia.Calma;
            else if (c.Estado == EstadoDeCasa.Limite && estado == EstadoDelVigia.Duerme) estado = EstadoDelVigia.Limite;
        }
        return estado;
    }

    /* ── la ladera, quieta ── */

    public void PintarFijo()
    {
        var (L, D, A) = (_fijo, _trazado, _arte);
        int w = L.W, h = L.H, tcx = D.Cc, hz = D.Horizonte, an = D.AnchoDeLaTorre, n = w * h;
        var lado = D.Reparto == Reparto.AlLado;
        _finDelMar = D.Cima + 34;

        /* cielo y mar */
        A.CieloDeLaHora(L, w, hz + 1);
        var soloCielo = (uint[])L.Px.Clone();
        _astro = Redondo(D.W * (D.W > 420 ? 0.79 : 0.8));
        if (A.Noche) A.Luna(L, _astro, Redondo(hz * 0.36), 9);
        else A.Sol(L, _astro, A.Dia ? Redondo(hz * 0.34) : hz - 6, A.Dia ? 9 : 11);
        foreach (var (x, y, tam, s) in (ReadOnlySpan<(double, double, int, int)>)[(0.1, 0.72, 2, 4), (0.3, 0.3, 2, 9), (0.62, 0.66, 1, 2), (0.93, 0.7, 2, 14), (1.18, 0.42, 3, 6)])
            A.Nube(L, Redondo(D.W * x), Redondo(hz * y), tam, s);
        A.Mar(L, hz, w, _finDelMar - hz);
        var soloMar = (uint[])L.Px.Clone();

        // Si la torre o su letrero caen delante del faro, el faro y los pájaros se van al otro lado
        _aparte = Math.Abs(D.W * 0.665 - tcx) < (an >> 1) + 74 ? 0.19 : 0;
        int xF = Redondo(D.W * (0.61 + _aparte)), enIsla = Redondo(D.W * 0.055);
        var isla = A.Isla(L, xF, Redondo(D.W * 0.2), 9, hz, 0x6E9A86, 0.55, 5);
        int fx = xF + enIsla, fy = isla(enIsla);
        A.Isla(L, Redondo(D.W * 0.04), Redondo(D.W * 0.24), 15, hz, 0x5E9070, 0.5, 9);
        A.Isla(L, Redondo(D.W * 0.9), Redondo(D.W * 0.5), 20, hz, 0x5E9070, 0.42, 3);
        A.Isla(L, Redondo(D.W * 0.23), Redondo(D.W * 0.12), 7, hz, 0x6E9A86, 0.62, 7);
        A.Faro(L, fx, fy);
        _faro = (fx, fy - 11);
        A.Dorna(L, lado ? tcx - (an >> 1) - 72 : Redondo(D.W * 0.33), hz + 11, 0.18);
        if (D.W > 300) A.Velero(L, Redondo(D.W * 0.7), hz + 6);

        /* tierra: en un lienzo aparte, para saber dónde quedan a la vista el cielo y el mar */
        var T = new Lienzo(w, h);
        foreach (var (f, alto) in (ReadOnlySpan<(double, int)>)[(0.02, 20), (0.075, 26), (0.13, 17), (0.9, 18), (0.96, 25), (1.04, 21), (1.12, 27), (1.2, 19)])
        {
            var x = Redondo(D.W * f);
            A.Pino(T, x, D.Colina(x) + 4, alto, 0.24);
        }
        A.Hierba(T, 0, w, D.Colina, x => D.Fondo(0, x) + 2, 0.2, 3, matas: 0.35, hondo: 5);
        for (var i = 0; i < D.W / 26.0; i++)
        {
            var x = (int)Math.Floor(Picadillo(i, 1, 77) * w);
            if (Math.Abs(x - tcx) > 34) A.Brezo(T, x, D.Colina(x) + 5 + (int)Math.Floor(Picadillo(i, 2, 77) * 9), (i & 1) != 0 ? Dibujos.Brezos : Dibujos.Tojo, 7, 0.2);
        }
        ArbolDeLaTorre(-0.13, 9, 5);
        if (A.Epoca != Epoca.Navidad) ArbolDeLaTorre(0.12, 8, 6);
        void ArbolDeLaTorre(double f, int r, int semilla)
        {
            var x = Redondo(tcx + f * D.W);
            A.Arbol(T, x, D.Colina(x) + 6, r, 0.18, semilla);
        }
        if (A.Nieva)                                                                   // el muñeco, donde no lo tape nada
        {
            ReadOnlySpan<(int X, int Y)> sitios =
            [
                (tcx - (an >> 1) - 17, D.Colina(tcx - (an >> 1) - 17) + 11), (tcx + (an >> 1) + 40, D.Colina(tcx + (an >> 1) + 40) + 12),
                (tcx + 17, D.G[0] - 4), (tcx - 17, D.G[0] - 4),
            ];
            foreach (var (X, Y) in sitios)
                if (X > 8 && X < D.W - 10 && Libre(X - 8, X + 8, Y - 20, Y)) { _muneco = (X, Y); break; }
        }
        A.Atalaya(T, tcx, D.Ty, D.Cima + 5, an);
        A.Corona(T, tcx, D.Cima - 7);
        if (A.Epoca == Epoca.Navidad)
        {
            _abeto = (tcx + (an >> 1) + 9, D.Cima + 4, Math.Min(36, D.AltoDeLaTorre - 30));
            A.Abeto(T, _abeto.Value.X, _abeto.Value.Y, _abeto.Value.H);
        }
        A.Brezo(T, tcx - (an >> 1) - 5, D.Cima + 6, Dibujos.Tojo, 8, 0.1);
        A.Brezo(T, tcx + (an >> 1) - 6, D.Cima + 6, Dibujos.Brezos, 9, 0.1);

        /* bancales: de lejos a cerca */
        var wCam = Lim(D.Paso - 4, 8, 14);
        bool EnElPaso(int x) => Math.Abs(x - tcx) < wCam / 2.0 + 4;
        for (var fila = 0; fila < Math.Max(1, D.Filas); fila++)
        {
            var f = fila;
            var d = D.Filas > 1 ? (f switch { 0 => 0.1, 1 => 0.03, _ => 0 }) : 0.04;
            var alto = f > 0 ? 8 : 5;
            var ultima = f + 1 >= D.Filas;
            A.Hierba(T, 0, w, x => D.Fondo(f, x) + (f > 0 ? alto : 0), x => ultima ? h : D.Fondo(f + 1, x) + 2, d, 11 + f * 6);
            A.Bancal(T, 0, w, x => D.Fondo(f, x), alto, d + (f > 0 ? 0 : 0.06), 3 + f, f > 0 ? x => Math.Abs(x - tcx) < wCam / 2.0 + 1 : EnElPaso);
            if (f == 0) A.Camino(T, D.Cima + 5, Math.Min(h, D.G[0] + 2), D.Camino, 6, wCam - 1, 0.2);
            else
            {
                A.Camino(T, D.G[f - 1], D.Fondo(f, tcx) + 2, D.Camino, wCam - 1, wCam, 0.08);
                A.Escalera(T, tcx, D.Fondo(f, tcx), wCam, 4, d);
                A.Camino(T, D.Fondo(f, tcx) + 13, ultima ? h : D.G[f] + 1, D.Camino, wCam, wCam + 1);
            }
            if (D.Filas <= 1) A.Camino(T, D.G[0], h, D.Camino, wCam, wCam + 2);
            var az = new Azar(90 + f);
            for (var i = 0; i < w / 34.0; i++)
            {
                var x = (int)Math.Floor(az.Otro() * w);
                var y = D.Fondo(f, x) + alto + 6 + (int)Math.Floor(az.Otro() * 14);
                if (!EnElPaso(x) && !EnElPaso(x + 8)) A.Brezo(T, x, y, i % 3 == 1 ? Dibujos.Tojo : Dibujos.Brezos, 6 + i % 4, d);
            }
            foreach (var c in _casas)
                if (c.K.Fila == f && (lado || c.K.Cw - c.K.CasaW > 30)) VecinosGrandes(T, c.K, d);
            A.Senda(T, 2, D.W + 6, x => D.Suelo(f, x) + (lado ? 4 : D.AltoDelCartel + 4), d, 7 + f);
            if (f == 0 && _muneco is { } m) A.MunecoDeNieve(T, m.X, m.Y);
            foreach (var c in _casas)
                if (c.K.Fila == f) PintarCasa(T, c);
            if (f > 0 ? D.Paso > 20 && (!lado || D.Paso > 24) : true)                  // farolas del camino
            {
                var (x, y) = f > 0 ? (tcx + (wCam >> 1) + 2, D.Fondo(f, tcx) - 2) : (Redondo(D.Camino(D.Cima + 22)) - 11, D.Cima + 25);
                A.Farola(T, x, y, !A.Dia, d);
                if (!A.Dia) _halos.Add((x + 2, y - 16, 20, 15, 0xFFC36B, A.Noche ? 0.6 : 0.4));
            }
        }
        foreach (var c in _casas)
        {
            var t = c.K.Cartel;
            A.Cartel(T, t.X, t.Y, t.W, t.H, lado ? c.K.G + 3 : t.Y + t.H + 3, c.K.Cuenta.Estado);
        }
        if (lado && D.Filas > 1)                                                       // en el prado libre, un palleiro y una vaca rubia
        {
            var abajo = _casas.Where(c => c.K.Fila == 1).Min(c => Math.Min(c.K.Cartel.Y, c.K.G - 60));
            int x = Redondo(D.W * 0.27), y = D.Suelo(0, x) + 34;
            if (y + 4 < abajo)
            {
                A.Palleiro(T, x, y);
                if (D.W > 420) A.Palleiro(T, x + 19, y + 3, 0.8);
            }
            x = Redondo(tcx + D.Paso * 0.5 + D.W * 0.12);
            y = D.Suelo(0, x) + 25;
            if (!A.Noche && y + 6 < abajo) A.Vaca(T, x, y);
        }
        /* primer trazado: matas grandes que enmarcan abajo */
        if (D.Reparto == Reparto.Fila && h - D.G[0] - D.AltoDelCartel > 11)
            Matas([(3, true, 5), (13, false, 4), (tcx - 17, false, 4), (tcx + 17, true, 4), (D.W - 13, true, 4), (D.W - 2, false, 5)]);
        if (lado && h - D.G[Math.Max(0, D.Filas - 1)] > 18) Matas([(4, true, 6), (16, false, 5), (D.W - 14, true, 5), (D.W - 2, false, 6)]);
        void Matas(ReadOnlySpan<(int X, bool Azul, int R)> matas)
        {
            for (var i = 0; i < matas.Length; i++) A.Hortensia(T, matas[i].X, h + (i & 1), matas[i].Azul ? A.Azul : A.Rosa, matas[i].R);
        }

        /* el nombre, en banderines de fiesta entre la torre y un palo */
        int xp = tcx - (an >> 1) - 98, yp = D.Ty + 2;
        var nombre = new Lienzo(w, h);
        if (xp > 2)
        {
            var pie = D.Colina(xp);
            L.R(xp - 1, yp - 3, 3, pie - yp + 6, A.Amb(Dibujos.O, 0.1)).R(xp, yp - 2, 1, pie - yp + 4, A.Amb(0xA8703F, 0.1)).R(xp - 1, yp - 5, 3, 3, A.Amb(0xD79A35));
            _fiesta = (xp, tcx - (an >> 1), yp - 4);
            A.Banderines(nombre, xp, yp - 1, tcx - (an >> 1), D.Ty + 5, 9);
        }

        /* dónde se ve cada cosa: el cielo, el mar, lo que no tapan carteles ni banderines, y el campo sin casas */
        byte[] cielo = new byte[n], mar = new byte[n], vista = new byte[n], sinTablas = new byte[n], prado = new byte[n];
        _tablas = new byte[n];
        for (var i = 0; i < n; i++)
        {
            if (T.Px[i] != 0 || nombre.Px[i] != 0) continue;
            if (i / w < hz) { if (L.Px[i] == soloCielo[i]) cielo[i] = 1; }
            else if (L.Px[i] == soloMar[i]) mar[i] = 1;
        }
        L.Copiar(T, 0, 0).Copiar(nombre, 0, 0);
        foreach (var c in _casas)
        {
            var t = c.K.Cartel;
            for (var y = Math.Max(0, t.Y); y < Math.Min(h, t.Y + t.H); y++) Rellenar(_tablas, 1, y * w + t.X, y * w + t.X + t.W);
        }
        foreach (var (x, y, rx, ry, c, fuerza) in _halos) L.Halo(x, y, rx, ry, c, fuerza, _tablas);
        for (var i = 0; i < n; i++)
        {
            if (_tablas[i] != 0) continue;
            sinTablas[i] = prado[i] = 1;
            if (nombre.Px[i] == 0) vista[i] = 1;
        }
        foreach (var c in _casas)
            for (var y = Math.Max(0, c.P.Cumbre - 6); y < Math.Min(h, c.P.Ry + 42); y++) Rellenar(prado, 0, Math.Max(0, y * w + c.P.X0 - 4), y * w + c.P.X1 + 4);
        _enCielo = _vivo.Tras(cielo);
        _enMar = _vivo.Tras(mar);
        _trasCasas = _vivo.Tras(vista);
        _trasTablas = _vivo.Tras(sinTablas);
        _enPrado = _vivo.Tras(prado);
    }

    private static void Rellenar(byte[] mascara, byte valor, int desde, int hasta)
    {
        hasta = Math.Min(hasta, mascara.Length);
        if (hasta > desde) mascara.AsSpan(desde, hasta - desde).Fill(valor);
    }

    /// <summary>Si un hueco no lo tapan ni las casas ni sus carteles.</summary>
    private bool Libre(int x0, int x1, int y0, int y1) => _trazado.Casas.TrueForAll(k =>
        (x1 < k.CasaX - 5 || x0 > k.CasaX + k.CasaW + 5 || y1 < k.G - (_trazado.Piso > 0 ? 92 : 62) || y0 > k.G)
        && (x1 < k.Cartel.X || x0 > k.Cartel.X + k.Cartel.W || y1 < k.Cartel.Y - 4 || y0 > k.Cartel.Y + k.Cartel.H));

    private void PintarCasa(Lienzo T, Casa c)
    {
        var (k, A) = (c.K, _arte);
        var P = c.P = A.Casa(T, k.Cx, k.G, k.Cuenta.Diseno, k.Margen, k.Ala, k.AlaLado, _trazado.Piso, k.Cuenta.Luces, k.Farol);
        if (_trazado.Reparto == Reparto.Bajo && k.Fila > 0 && P.Chimenea is { } ch)      // que el humo no llegue a los carteles de arriba
        {
            var tope = 0;
            foreach (var z in _trazado.Casas)
                if (z.Fila == k.Fila - 1 && z.Cartel.X - 4 < ch.X + 14 && z.Cartel.X + z.Cartel.W > ch.X) tope = Math.Max(tope, z.Cartel.Y + z.Cartel.H);
            var s = ch.Y - tope - 2;
            if (s < 24) (c.AltoDelHumo, c.Viento) = (Math.Max(6, s), 28);
        }
        Enseres(T, c);

        var luz = A.Dia ? 0 : A.Noche ? 1 : 0.6;
        if (luz == 0 || k.Cuenta.Luces == LucesDeCasa.Apagadas) return;
        var u = k.Cuenta.Luces == LucesDeCasa.Tenues ? 0.45 : 1;
        if (P.Farol is { } fa) _halos.Add((fa.X, fa.Y, 17, 13, 0xFFC36B, 0.55 * luz * u));
        if (P.Ventana is { } v) _halos.Add((v.X, v.Y, 11, 10, 0xFFC36B, 0.32 * luz * u));
        if (P.Oculo is { } o) _halos.Add((o.X, o.Y, 10, 8, 0xFFC36B, 0.3 * luz * u));
        foreach (var (x, y, r) in P.Altas) _halos.Add((x, y, r + 6, 13, k.Cuenta.Diseno.Tipo == TipoDeCasa.Cupula ? 0x8FA2FFu : 0xFFC36Bu, 0.3 * luz * u));
        _halos.Add((k.Cx, k.G + 3, 40, 9, k.Cuenta.DeGoogle ? 0x8FA2FFu : 0xFFC36Bu, 0.34 * luz * u));
    }

    /// <summary>Lo grande al lado de una casa: un hórreo, un pozo, la ropa tendida, pinos o un árbol, si caben.</summary>
    private void VecinosGrandes(Lienzo T, Parcela k, double d)
    {
        var A = _arte;
        var (V, lado) = (k.Cuenta.Diseno, _trazado.Reparto == Reparto.AlLado);
        int an = lado ? k.Hueco : (k.Cw - k.CasaW) >> 1, x = lado ? (k.Lado < 0 ? k.LibreX : k.LibreX + 6) : k.Lado < 0 ? k.X0 : k.CasaX + k.CasaW + 3, y = k.G - 14;
        if (an < (lado ? 20 : 12)) return;
        if (!lado)
        {
            if (V.Vecino == VecinoDeCasa.Pino || V.Tipo == TipoDeCasa.Cupula) A.Pino(T, x + (an >> 1), k.G - 12, 34, d);
            else A.Arbol(T, x + (an >> 1), k.G - 12, 9, d, k.Indice + 3);
            return;
        }
        switch (V.Vecino)
        {
            case VecinoDeCasa.Horreo when an >= 32: A.Horreo(T, x + 2, y + 4, d); break;
            case VecinoDeCasa.Pozo:
                A.Pozo(T, x + 6, y + 6);
                if (an > 40) A.Arbol(T, x + 34, y - 4, 10, d, 8);
                break;
            case VecinoDeCasa.Tendal: A.Tendal(T, x + 2, y + 6, Math.Min(34, an - 6)); break;
            case VecinoDeCasa.Pino:
                A.Pino(T, x + 10, y, 40, d);
                A.Pino(T, x + 24, y + 6, 28, d);
                break;
            default: A.Arbol(T, x + (an >> 1), y, 11, d, 6); break;
        }
    }

    /// <summary>Lo pequeño junto a la puerta: flores, leña, tiestos o un barril y, en otoño, calabazas.</summary>
    private void Enseres(Lienzo T, Casa casa)
    {
        var (k, P, A) = (casa.K, casa.P, _arte);
        var V = k.Cuenta.Diseno;
        var c = A.ColoresDe(V.Flor);
        var izquierda = (k.Farol != 0 ? k.Farol : -k.Lado) > 0;
        if (V.Flor is FlorDeCasa.Tojo or FlorDeCasa.Brezo) A.Brezo(T, izquierda ? P.X0 - 7 : P.X1 - 1, k.G, c, 8);
        else A.Hortensia(T, izquierda ? P.X0 - 1 : P.X1 + 1, k.G + 1, c, 4);
        if (A.Epoca == Epoca.Otono)
        {
            var x = izquierda ? P.X0 + 3 : P.X1 - 4;
            A.Calabaza(T, x, k.G + 1, izquierda);
            if (k.Indice % 2 != 0) A.Calabaza(T, x + (izquierda ? -8 : 8), k.G + 2, !izquierda);
        }
        int y = k.G + 1, X = izquierda ? P.X1 + 1 : P.X0 - 13;
        if (_trazado.Reparto == Reparto.AlLado || k.Cw - k.CasaW > 26)
        {
            if (V.Enser == EnserDeCasa.Lena) A.Lena(T, X, y, 3);
            else if (V.Enser == EnserDeCasa.Barril) A.Barril(T, izquierda ? X + 1 : X + 4, y);
            else A.Tiesto(T, izquierda ? X + 1 : X + 5, y, c);
        }
        else if (V.Enser != EnserDeCasa.Tiestos) A.Barril(T, izquierda ? X : X + 4, y);
        else A.Tiesto(T, izquierda ? X : X + 6, y, c);
    }

    /* ── lo que se mueve ── */

    public void PintarVivo(Momento m)
    {
        var (L, D, A, t) = (_vivo, _trazado, _arte, m.T);
        _fijo.Px.CopyTo(L.Px, 0);
        int tcx = D.Cc, an = D.AnchoDeLaTorre, x = tcx - (an >> 1), ty = D.Ty;
        A.Estrellas(_enCielo, L.W, D.Horizonte - 6, t);
        A.BrillosDelMar(_enMar, D.Horizonte, L.W, _finDelMar - D.Horizonte, t, A.Dia ? null : _astro);
        if (!A.Dia && (A.Quieto || (int)Math.Floor(t / 1000) % 4 == 0))                // el destello del faro
        {
            var (fx, fy) = _faro;
            L.R(fx - 1, fy - 1, 4, 2, 0xFFF6C8).R(fx - 5, fy, 3, 1, 0xFFD36B).R(fx + 4, fy, 3, 1, 0xFFD36B).R(fx - 9, fy, 2, 1, 0xB98F5A).R(fx + 9, fy, 2, 1, 0xB98F5A);
        }

        /* la torre: mástil, brasero y la mascota de guardia */
        var mx = x + an - 6;
        var arde = _vigia == EstadoDelVigia.Espera;
        L.R(mx - 1, ty - 27, 3, 24, A.Amb(Dibujos.O)).R(mx, ty - 26, 1, 23, A.Amb(0xA8703F)).R(mx - 1, ty - 28, 3, 2, A.Amb(0xD79A35));
        A.Bandera(L, mx + 2, ty - 25, t);
        Mira = Mirar(m);
        A.Guardia(L, _trasCasas, new Dibujos.Puesto(tcx, ty, an, _vigia, m.Saludo, arde), t, Mira);
        A.Guirnalda(L, x + 2, x + an - 3, ty + 10, t, 2);
        if (_abeto is { } ab) A.LucesDelAbeto(L, ab.X, ab.Y, ab.H, t);
        if (Mira is { } mira)
        {
            var (lw, lh) = _letrero(mira);
            var (lx, ly) = A.Letrero(L, x + an, ty + 13, lw, lh, mira.Espera);
            Letrero = (lx, ly, lw, lh);
        }
        A.Brasero(L, x - 6, ty + 7, t, arde);

        /* las casas */
        foreach (var c in _casas)
        {
            var (k, P) = (c.K, c.P);
            var v = k.Cuenta;
            if (v.Luces != LucesDeCasa.Apagadas) PintarSala(L, c, t);
            if (v.Diseno.Gato) A.Gato(L, P.X0 + (v.Diseno.Chimenea > 0 ? 34 : 24), P.Cumbre + 1, t);
            if (v.Trabajando > 0 && P.Chimenea is { } ch) A.Humo(_trasCasas, ch.X, ch.Y - 1, t + k.Indice * 700, Math.Min(3, v.Trabajando), c.AltoDelHumo, c.Viento);
            if (v.Luces != LucesDeCasa.Apagadas) A.Guirnalda(L, P.X0 - 2, P.X1 + 1, P.YE + (D.Piso > 0 ? 1 : -1), t, k.Indice);
            if (v.Estado == EstadoDeCasa.Espera)
            {
                var (X, Y) = PuntoDeEspera(c);
                L.Halo(X, Y + 12, 34, 27, 0xFFC94F, A.Dia ? 0.42 : 0.62, _tablas);
                A.FarolDeEspera(L, X, Y, t);
            }
            var elegida = v.Id == m.Elegida;
            if (elegida || v.Id == m.Encima)
            {
                var b = k.Cartel;
                L.Marco(b.X - 1, b.Y - 1, b.W + 2, b.H + 2, elegida ? (A.Oscuro ? 0xFFB08Fu : 0xB4532Fu) : 0xFFF3D3);
                if (elegida) L.Marco(b.X - 2, b.Y - 2, b.W + 4, b.H + 4, Dibujos.O);
            }
        }
        if (A.Noche)
            for (var f = 1; f < D.Filas; f++)
                A.Luciernagas(_enPrado, 8, D.Fondo(f, tcx) - (D.Reparto == Reparto.AlLado ? 24 : 14), D.W - 16, D.Reparto == Reparto.AlLado ? 34 : 24, t);
        Mensajera(L, m);
        A.Aire(_enPrado, D.W, D.H, t);
        A.Mariposas(_enPrado, [(tcx - (an >> 1) - 26, D.Cima + 6), (tcx + (an >> 1) + 30, D.Cima + 9), (tcx - 10, D.G[0] + 6)], t);
    }

    /// <summary>La habitación de una cuenta, con el motor del diorama: solo se vuelve a componer cuando toca.</summary>
    private void PintarSala(Lienzo L, Casa c, double t)
    {
        var sala = c.K.Cuenta.Sala;
        var (ancho, alto) = (_horno.Contrato.Habitaciones[sala].Tamano.Ancho, _horno.Contrato.Habitaciones[sala].Tamano.Alto);
        if (!c.SalaCompuesta || t >= c.Sala.Cambio)
        {
            if (c.Bufer.Length == 0) c.Bufer = new uint[ancho * alto];
            Compositor.Componer(_horno, sala, c.K.Cuenta.EnSala, _arte.Tema, _arte.Hora, t, c.Sala, _arte.Gorros);
            c.SalaCompuesta = true;
        }
        c.Sala.Pintar(c.Bufer, ancho, alto, t, !_arte.Quieto);
        L.Copiar(c.Bufer, ancho, alto, c.P.Rx, c.P.Ry, false);
    }

    /// <summary>Quien te espera (por turnos, si son varias); si no, quien acaba de terminar, mientras vuela la gaviota.</summary>
    private Mirada? Mirar(Momento m)
    {
        var esperan = _casas.Count(c => c.K.Cuenta.Estado == EstadoDeCasa.Espera);
        if (esperan > 0)
        {
            var turno = _arte.Quieto ? 0 : (int)Math.Floor(m.T / Turno) % esperan;
            var c = _casas.Where(z => z.K.Cuenta.Estado == EstadoDeCasa.Espera).ElementAt(turno);
            var (X, Y) = PuntoDeEspera(c);
            return new Mirada(c.K, true, X, Y + 11);
        }
        return m.Vuelo is { } v && v.Ms <= MiradaAlVuelo && DeCuenta(v.IdDeCuenta) is { } de ? new Mirada(de.K, false, de.K.Cx, de.P.Cumbre + 4) : null;
    }

    private Casa? DeCuenta(string id) => Array.Find(_casas, c => c.K.Cuenta.Id == id);

    /// <summary>De dónde cuelga el farol grande de «te espera».</summary>
    private (int X, int Y) PuntoDeEspera(Casa c)
    {
        var (k, P) = (c.K, c.P);
        var x = _trazado.Reparto != Reparto.AlLado ? (k.Farol > 0 ? P.X1 + 1 : P.X0 - 2)
            : k.Corto ? (k.Lado < 0 ? P.X0 + 8 : P.X1 - 8)
            : k.Farol > 0 ? P.X1 - 1 : P.X0;
        return (x, P.YB - 1);
    }

    /// <summary>
    /// Cuando una sesión termina, una gaviota lleva la carta de su casa al palo de los banderines (o a la torre, si no hay
    /// sitio para él). Si no hay ninguna, descansa allí.
    /// </summary>
    private void Mensajera(Lienzo L, Momento m)
    {
        var (D, A, t) = (_trazado, _arte, m.T);
        int tcx = D.Cc, medio = D.AnchoDeLaTorre >> 1;
        var aLaDerecha = Mira is { } mi && mi.X > tcx;
        var (mx, my) = _fiesta is { } fi ? (fi.X0, fi.Y - 1) : (tcx + (aLaDerecha ? -medio + 5 : medio - 13), D.Ty - 5);
        if (D.W > 250 && !A.Noche)
            foreach (var (fx, fy, f) in (ReadOnlySpan<(double, double, int)>)[(0.66, 0.5, 0), (0.7, 0.42, 1), (0.735, 0.55, 2)])
            {
                var k = A.Quieto ? 0 : t / 4000 + f;
                A.Pajaro(_enCielo, Redondo(D.W * (fx + _aparte) + Math.Sin(k) * 9), Redondo(D.Horizonte * fy + Math.Cos(k * 1.7) * 3), t, f);
            }
        if (m.Vuelo is not { } v || DeCuenta(v.IdDeCuenta) is not { } de)
        {
            if (_casas.Any(c => c.K.Cuenta.Luces != LucesDeCasa.Apagadas)) A.Gaviota(L, mx, my, t, izquierda: false, posada: true);
            return;
        }
        int x0 = de.K.Cx, y0 = de.P.Cumbre - 6;
        var avance = v.Ms / DuracionDelVuelo;
        if (avance >= 1) { A.Gaviota(L, mx, my, t, izquierda: x0 < tcx, posada: true); return; }
        var izquierda = mx < x0;
        int xt = mx + (izquierda ? 9 : -3), yt = my - 7;
        double xc = x0 + (xt - x0) * 0.35, yc = Math.Max(6, yt - 34);
        (int X, int Y) En(double g)
        {
            double u = Suave(g), w = 1 - u;
            return (Redondo(w * w * x0 + 2 * u * w * xc + u * u * xt), Math.Max(8, Redondo(w * w * y0 + 2 * u * w * yc + u * u * yt)));
        }
        if (A.Quieto)
        {
            // Sin movimiento, un momento del vuelo en el que no tape nada
            var brasero = tcx - medio - 6;
            bool Despejado((int X, int Y) p) =>
                (_fiesta is not { } b || p.X + 10 < b.X0 || p.X - 10 > b.X1 || p.Y + 9 < b.Y || p.Y - 8 > b.Y + 36)
                && !(Math.Abs(p.X - tcx + 0.13 * D.W) < 20 && p.Y > D.Cima - 24)
                && !(Math.Abs(p.X - brasero) < 17 && p.Y > D.Ty - 28)
                && !(Math.Abs(p.X - tcx) < 24 && p.Y > D.Ty - 40)
                && p.Y < D.Cima + 8;
            avance = 0;
            foreach (var g in (ReadOnlySpan<double>)[0.5, 0.46, 0.54, 0.42, 0.38, 0.34, 0.3, 0.26, 0.22, 0.18, 0.14, 0.1])
                if (Despejado(En(g))) { avance = g; break; }
            if (avance == 0) { A.Gaviota(L, mx, my, t, izquierda: true, posada: true); return; }
        }
        var (X, Y) = En(avance);
        A.Gaviota(_trasTablas, X, Y, t, izquierda, posada: false);
    }
}
