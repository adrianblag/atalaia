using Atalaia.Diorama;
using Atalaia.Mascotas;
using Atalaia.Motor;
using static Atalaia.Aldea.Azar;

namespace Atalaia.Aldea;

/// <summary>
/// Los dibujos de la aldea, para una hora, un tema y una época: el port de <c>AL</c>, <c>TEMP</c> y las piezas de
/// <c>kit.js</c> que usa (<c>design/ventana/</c>). Las pruebas los comparan píxel a píxel con el boceto: un cambio aquí
/// se hace también allí.
/// </summary>
/// <remarks>
/// Los colores se escriben como se ven de día y pasan por <see cref="Amb"/> a la luz de la hora; lo que da luz
/// (ventanas, faroles, la luna) no pasa. Convenio: g es la y del suelo, la primera fila de hierba bajo la casa.
/// No comparte nada entre instancias: cada hilo, la suya.
/// </remarks>
internal sealed partial class Dibujos(Horno horno, Cielo hora, Tema tema, Epoca epoca, bool quieto, MascotaMontada mascota)
{
    /// <summary>El contorno ciruela de todo lo que está cerca.</summary>
    public const uint O = 0x2A2238;

    private readonly Dictionary<(uint Color, double Distancia), uint> _ambiente = [];
    private readonly Dictionary<(string Sprite, double Luz), Horneado> _sprites = [];
    private readonly Dictionary<(PoseDeMascota Pose, double Luz), Horneado> _poses = [];

    /// <summary>Cómo tiñe un color: a la hora, a una distancia o con la luz de una casa.</summary>
    private delegate uint Tinte(uint color);

    public Cielo Hora { get; } = hora;

    public Tema Tema { get; } = tema;

    public Epoca Epoca { get; } = epoca;

    /// <summary>La época, si hay gorros para ella: el de la mascota y los de Clawd y Arco en sus casas.</summary>
    public string? Gorros { get; } = epoca.ConGorros(horno.Contrato);

    /// <summary>Sin movimiento: cada cosa enseña un momento fijo y completo.</summary>
    public bool Quieto { get; } = quieto;

    public bool Oscuro => Tema == Tema.Oscuro;

    public bool Noche => Hora == Cielo.Noche;

    public bool Dia => Hora == Cielo.Dia;

    /// <summary>Un color a la luz de la hora; <paramref name="d"/> (0..1), la distancia, lo acerca a la bruma.</summary>
    public uint Amb(uint c, double d = 0)
    {
        if (_ambiente.TryGetValue((c, d), out var v)) return v;
        var (m0, m1, m2, s, tinte, fuerza, bruma) = Hora switch
        {
            Cielo.Dia => (1.0, 1.0, 1.0, 1.0, 0xFFFFFFu, 0.0, 0xC9E4F2u),
            Cielo.Atardecer => (0.98, 0.76, 0.70, 1.08, 0xE8785Au, 0.12, 0xF2A97Eu),
            _ => (0.36, 0.42, 0.66, 0.82, 0x26306Eu, 0.24, 0x36427Eu),
        };
        double r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255, gris = 0.3 * r + 0.59 * g + 0.11 * b;
        v = Hex((gris + (r - gris) * s) * m0, (gris + (g - gris) * s) * m1, (gris + (b - gris) * s) * m2);
        if (fuerza != 0) v = Mezcla(v, tinte, fuerza);
        if (d != 0) v = Mezcla(v, bruma, d);
        _ambiente.Add((c, d), v);
        return v;
    }

    /// <summary>De <paramref name="a"/> (t = 0) a <paramref name="b"/> (t = 1).</summary>
    public static uint Mezcla(uint a, uint b, double t)
    {
        double r = a >> 16 & 255, g = a >> 8 & 255, z = a & 255;
        return Hex(r + ((b >> 16 & 255) - r) * t, g + ((b >> 8 & 255) - g) * t, z + ((b & 255) - z) * t);
    }

    private static uint Hex(double r, double g, double b) => (uint)Canal(r) << 16 | (uint)Canal(g) << 8 | (uint)Canal(b);

    private static int Canal(double v) => Math.Clamp(Redondo(v), 0, 255);

    /// <summary>Un sprite del diorama con su esquina en (x, y); <paramref name="luz"/> (0..1), cuánto le llega la luz de la hora.</summary>
    private void Sprite(Lienzo L, string id, int x, int y, double luz = 0, bool espejo = false)
    {
        if (!_sprites.TryGetValue((id, luz), out var h))
        {
            h = ALaLuz(horno.Sprite(id, null, Tema), luz);
            _sprites.Add((id, luz), h);
        }
        L.Copiar(h, x, y, espejo);
    }

    /// <summary>La mascota en una pose, con los pies en (x, y) y el gorro de la época.</summary>
    private void Mascota(Lienzo L, PoseDeMascota pose, int x, int y, double luz, bool espejo = false)
    {
        var h = Foto(pose, luz);
        L.Copiar(h, x - (espejo ? h.Ancho - h.AnclaX : h.AnclaX), y - h.AnclaY, espejo);
    }

    private Horneado Foto(PoseDeMascota pose, double luz)
    {
        if (!_poses.TryGetValue((pose, luz), out var h))
        {
            h = ALaLuz(Horno.Hornear(Taller.Pose(mascota.Figura, pose, Gorros), mascota.Colores), luz);
            _poses.Add((pose, luz), h);
        }
        return h;
    }

    private Horneado ALaLuz(Horneado h, double luz)
    {
        if (luz == 0) return h;
        var px = (uint[])h.Pixeles.Clone();
        for (var i = 0; i < px.Length; i++)
            if (px[i] != 0) px[i] = 0xFF000000 | Mezcla(px[i] & 0xFFFFFF, Amb(px[i] & 0xFFFFFF), luz);
        return new Horneado(h.Ancho, h.Alto, h.AnclaX, h.AnclaY, px);
    }

    /// <summary>Un fotograma de <paramref name="cada"/> ms (0 sin movimiento).</summary>
    private int Paso(double t, double cada, int quieto = 0) => Quieto ? quieto : (int)Math.Floor(t / cada);

    /* ── cielo y mar ── */

    public void CieloDeLaHora(Lienzo L, int w, int h) => L.Franjas(0, 0, w, h, Hora switch
    {
        Cielo.Dia => [0x4FA3DC, 0x6FB7E6, 0x8FCAEE, 0xB0DAF3, 0xCFE8F5, 0xE9F3EE],
        Cielo.Atardecer => [0x3B3B78, 0x6A4A8C, 0xA85A8A, 0xDE7A78, 0xF5A46C, 0xFFD08A],
        _ => [0x0E1330, 0x141B40, 0x1B2552, 0x253268, 0x344583, 0x4A5E9F],
    }, 0.45);

    private uint[] Aguas => Hora switch
    {
        Cielo.Dia => [0x8CCBE0, 0x5FB0D2, 0x3F93C0, 0x2F7BAA, 0x266892],
        Cielo.Atardecer => [0xF2A77E, 0xC97C86, 0x8E5A86, 0x5E4476, 0x41345F],
        _ => [0x3C4F8C, 0x2B3A72, 0x1F2B5B, 0x172148, 0x111938],
    };

    public void Mar(Lienzo L, int y, int w, int h) => L.Franjas(0, y, w, h, Aguas, 0.45);

    /// <summary>Los brillos del mar, que se mueven, y el reflejo del sol o la luna en <paramref name="reflejo"/>.</summary>
    public void BrillosDelMar(Lienzo L, int y, int w, int h, double t, int? reflejo)
    {
        var C = Aguas;
        var brillo = Hora switch { Cielo.Dia => 0xE8F8FFu, Cielo.Atardecer => 0xFFDFA0u, _ => 0x7F93D6u };
        var k = Paso(t, 300);
        uint Agua(int j) => C[Math.Min(4, (int)Math.Floor((double)j / h * 5))];
        for (var j = 1; j < h; j += 2)
        {
            var paso = 9 + (j >> 1) * 2;
            for (var i = 0; i < w; i += paso)
            {
                var r = Picadillo(i, j, 9);
                var f = ((int)Math.Floor(r * 12) + k) % 12;
                if (f < 4) L.R(i + (int)Math.Floor(r * 7) + (f >> 1), y + j, 1 + Math.Min(5, j >> 3) + (f & 1), 1, Mezcla(Agua(j), brillo, 0.35));
            }
        }
        if (reflejo is not { } rx) return;
        for (var j = 0; j < h; j++)
        {
            var an = 2 + j * 0.22;
            var r = Picadillo(3, j, k);
            if (r > 0.35) L.R(Redondo(rx - an * r), y + j, Math.Max(1, Redondo(an * 2 * r * 0.8)), 1, Mezcla(Agua(j), brillo, 0.75));
        }
    }

    /// <summary>Estrellas que titilan: de noche y, pocas, al atardecer.</summary>
    public void Estrellas(Lienzo L, int w, int h, double t)
    {
        if (Dia) return;
        var n = Redondo((double)(w * h) / 190 * (Noche ? 1 : 0.25));
        var a = new Azar(5);
        for (var i = 0; i < n; i++)
        {
            int x = (int)Math.Floor(a.Otro() * w), y = (int)Math.Floor(a.Otro() * a.Otro() * h * 1.2);
            var b = a.Otro();
            var f = (int)Math.Floor(a.Otro() * 40);
            if (y >= h) continue;
            if (!Quieto && ((int)Math.Floor(t / 250) + f) % 40 <= 2) continue;
            L.P(x, y, b > 0.75 ? 0xF4F0FFu : b > 0.4 ? 0xA9B4E8u : 0x6C79B8u);
            if (b > 0.965) L.P(x - 1, y, 0x8C98D4).P(x + 1, y, 0x8C98D4).P(x, y - 1, 0x8C98D4).P(x, y + 1, 0x8C98D4);
        }
    }

    public void Luna(Lienzo L, int x, int y, int r)
    {
        L.Elipse(x, y, r, r, 0xFFF1BE);
        void Crater(double dx, double dy, double s)
        {
            var radio = Math.Max(1, Redondo(s));
            L.Elipse(Redondo(x + dx), Redondo(y + dy), radio, radio, 0xF2D27C);
        }
        Crater(-r * 0.35, -r * 0.2, r * 0.22);
        Crater(r * 0.25, r * 0.3, r * 0.3);
        Crater(r * 0.3, -r * 0.45, r * 0.14);
    }

    public void Sol(Lienzo L, int x, int y, int r)
    {
        var bajo = Hora == Cielo.Atardecer;
        L.Elipse(x, y, r, r, bajo ? 0xFFE08Au : 0xFFF3B0u).Elipse(x, y, r - 2, r - 2, bajo ? 0xFFF0B8u : 0xFFFBE0u);
    }

    /// <summary>Nube de cúmulos: (x, y) es el centro de la base y n, el tamaño (1..4).</summary>
    public void Nube(Lienzo L, int x, int y, int n, int semilla)
    {
        var a = new Azar(semilla);
        uint[] c = Hora switch
        {
            Cielo.Dia => [0xFFFFFF, 0xDCEBF5, 0xB9D3E6],
            Cielo.Atardecer => [0xFFD9A8, 0xE9988A, 0xA8628C],
            _ => [0x5A6BA8, 0x3E4C86, 0x2C3868],
        };
        var w = 9 + n * 9;
        var T = new Lienzo(w * 2 + 8, 8 + n * 6);
        int cx = w + 4, by = T.H - 3;
        var bolas = new (int X, int Y, int R)[3 + n * 2];
        for (var i = 0; i < bolas.Length; i++)
        {
            var f = (double)i / (2 + n * 2) * 2 - 1;
            bolas[i] = (cx + Redondo(f * w * 0.72), by - Redondo((1 - f * f) * n * 3 * (0.6 + a.Otro() * 0.5)), 3 + Redondo((1 - Math.Abs(f)) * n * 1.7 + a.Otro() * 2));
        }
        for (var v = 0; v < 3; v++)
            foreach (var b in bolas)
                T.Elipse(b.X + (v == 2 ? -1 : 0), b.Y - v, b.R + (v == 0 ? 1 : 0) - (v == 2 ? 1 : 0), Math.Max(1, b.R - (v > 0 ? 1 : 0) - (v == 2 ? 1 : 0)), c[2 - v]);
        Array.Clear(T.Px, by * T.W, (T.H - by) * T.W);
        L.Copiar(T, x - cx, y - by);
    }

    /// <summary>Una isla en el horizonte; devuelve su altura en cada x (contada desde su orilla).</summary>
    public Func<int, int> Isla(Lienzo L, int x, int w, int alto, int hz, uint c, double d, int s)
    {
        int Y(int i)
        {
            var f = (double)i / (w - 1);
            return hz - Redondo(alto * Math.Pow(Math.Sin(f * Math.PI), 0.75) * (0.62 + 0.38 * Ruido(i / (w / 5.0), 1, s)));
        }
        for (var i = 0; i < w; i++)
        {
            var y = Y(i);
            L.R(x + i, y, 1, hz - y + 1, Amb(c, d)).P(x + i, y, Amb(Mezcla(c, 0xFFF2B0, 0.35), d));
            for (var j = y + 2; j < hz; j++)
                if (Trama(x + i, j, (double)(j - y) / Math.Max(4, alto) * 0.7)) L.P(x + i, j, Amb(Mezcla(c, 0x1D2A4A, 0.2), d));
            if (Picadillo(i >> 1, 3, s) > 0.3) L.P(x + i, hz + 1, Amb(0xFFFFFF, d));
        }
        return i => Y(Lim(i, 0, w - 1));
    }

    /// <summary>La dorna: la barca de vela de la ría.</summary>
    public void Dorna(Lienzo L, int x, int y, double d)
    {
        uint A(uint k) => Amb(k, d);
        L.R(x, y - 2, 11, 2, A(0x7A3E30)).R(x + 1, y, 9, 1, A(0x4A2A3A)).R(x, y - 3, 1, 1, A(0x7A3E30)).R(x + 10, y - 3, 1, 1, A(0x7A3E30)).R(x + 5, y - 13, 1, 11, A(0x4A2A3A));
        for (var j = 0; j < 9; j++)
        {
            var foque = Redondo(j * 0.35);
            L.R(x + 6, y - 12 + j, 1 + Redondo(j * 0.55), 1, A(0xF6EBD2)).R(x + 4 - foque, y - 11 + j, foque, 1, A(0xE0CFAE));
        }
    }

    /// <summary>El faro de la isla, con su franja roja. (x, y) = pie de la torre.</summary>
    public void Faro(Lienzo L, int x, int y) =>
        L.R(x - 1, y - 9, 4, 10, Amb(0xEFEBE4, 0.1)).R(x + 2, y - 9, 1, 10, Amb(0xA9B0C4, 0.1))
            .R(x - 2, y - 8, 1, 9, Amb(0x6C7290, 0.3)).R(x + 3, y - 8, 1, 9, Amb(0x6C7290, 0.3))
            .R(x - 1, y - 7, 4, 2, Amb(0xC4543C, 0.1)).R(x - 1, y - 3, 4, 2, Amb(0xC4543C, 0.1))
            .R(x - 2, y - 10, 6, 1, Amb(0x3A4468, 0.15)).R(x - 1, y - 13, 4, 1, Amb(0x3A4468, 0.15)).R(x - 1, y - 12, 4, 2, Amb(0xC9D6E6, 0.1));

    /// <summary>El velero lejano.</summary>
    public void Velero(Lienzo L, int x, int y) =>
        L.R(x, y - 1, 5, 1, Amb(0x4A2A3A, 0.3)).R(x + 2, y - 6, 1, 5, Amb(0xF6EBD2, 0.3)).R(x + 3, y - 4, 1, 3, Amb(0xE0CFAE, 0.3));
}
