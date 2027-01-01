using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Atalaia.Diorama;
using Atalaia.Mascotas;

namespace Atalaia.Motor;

/// <summary>
/// Una imagen horneada a 1 × (un píxel de arte = un píxel): BGRA32 como <c>uint</c> (0xAARRGGBB), opaca o 0
/// (transparente), con su ancla. El contrato no lleva alfa, así que vale igual premultiplicada (Pbgra32) que no.
/// </summary>
internal sealed class Horneado(int ancho, int alto, int anclaX, int anclaY, uint[] pixeles)
{
    public int Ancho { get; } = ancho;
    public int Alto { get; } = alto;
    public int AnclaX { get; } = anclaX;
    public int AnclaY { get; } = anclaY;
    public uint[] Pixeles { get; } = pixeles;
}

/// <summary>
/// Hornea filas de caracteres a píxeles con la paleta de un tema y las guarda (sprite|paleta|tema y parche|paleta|tema,
/// como <c>hornear()</c> y <c>hornearParche()</c> de la página). Lo horneado no cambia: se comparte sin copiar.
/// Solo en el hilo de la interfaz.
/// </summary>
internal sealed class Horno(Contrato contrato)
{
    private readonly Dictionary<(string Sprite, string Paleta, Tema Tema), Horneado> _sprites = [];
    private readonly Dictionary<(Parche Parche, string Paleta, Tema Tema), Horneado> _parches = new(new ComparadorDeParche());
    private readonly Dictionary<(string Pose, Tema Tema, string? De, string? A, string? Epoca), PoseHorneada> _poses = [];

    public Contrato Contrato { get; } = contrato;

    /// <summary>Un sprite con su paleta (o con otra, la iluminada) en un tema.</summary>
    public Horneado Sprite(string id, string? paleta, Tema tema)
    {
        var sprite = Contrato.Sprites[id];
        var clave = (id, paleta ?? sprite.Paleta, tema);
        if (!_sprites.TryGetValue(clave, out var horneado))
        {
            horneado = Hornear(sprite.Filas, Contrato.Paletas[clave.Item2], tema, sprite.Ancla.X, sprite.Ancla.Y);
            _sprites.Add(clave, horneado);
        }
        return horneado;
    }

    /// <summary>Un parche de habitación con la paleta de la habitación (normal o cerrada), con el ancla en 0, 0.</summary>
    public Horneado Parche(Parche parche, string paleta, Tema tema)
    {
        var clave = (parche, paleta, tema);
        if (!_parches.TryGetValue(clave, out var horneado))
        {
            horneado = Hornear(parche.Filas, Contrato.Paletas[paleta], tema, 0, 0);
            _parches.Add(clave, horneado);
        }
        return horneado;
    }

    /// <summary>
    /// Los fotogramas de una pose con sus sprites horneados. Con luz, los sprites con la paleta del ocupante
    /// (<paramref name="de"/>) llevan además su versión con la paleta iluminada (<paramref name="a"/>), como la página. Con
    /// una <paramref name="epoca"/> del contrato, cada sprite que tenga gorro lo lleva encima (ESQUEMA §18).
    /// </summary>
    public PoseHorneada Pose(string id, Tema tema, string? de = null, string? a = null, string? epoca = null)
    {
        var clave = (id, tema, de, a, epoca);
        if (!_poses.TryGetValue(clave, out var horneada))
        {
            var pose = Contrato.Poses[id];
            var gorros = epoca is null ? null : Contrato.Epocas[epoca].Gorros;
            var fotogramas = new SpriteHorneado[pose.Fotogramas.Length][];
            for (var f = 0; f < fotogramas.Length; f++)
            {
                var colocados = pose.Fotogramas[f];
                var lista = new List<SpriteHorneado>(colocados.Length);
                foreach (var c in colocados)
                {
                    var paleta = Contrato.Sprites[c.Sprite].Paleta;
                    var normal = Sprite(c.Sprite, paleta, tema);
                    var iluminado = de is not null && a is not null && paleta == de ? Sprite(c.Sprite, a, tema) : null;
                    lista.Add(new SpriteHorneado(normal, iluminado, c.X - normal.AnclaX, c.Y - normal.AnclaY));
                    if (gorros is null || !gorros.TryGetValue(c.Sprite, out var g)) continue;
                    var gorro = Sprite(g.Sprite, null, tema);
                    lista.Add(new SpriteHorneado(gorro, null, c.X + g.X - gorro.AnclaX, c.Y + g.Y - gorro.AnclaY));
                }
                fotogramas[f] = [.. lista];
            }
            horneada = new PoseHorneada(pose, fotogramas);
            _poses.Add(clave, horneada);
        }
        return horneada;
    }

    /// <summary>Lo que ocupan las cachés: píxeles horneados × 4 bytes (sin contar los diccionarios).</summary>
    public long Bytes
    {
        get
        {
            long total = 0;
            foreach (var h in _sprites.Values) total += h.Pixeles.LongLength * 4;
            foreach (var h in _parches.Values) total += h.Pixeles.LongLength * 4;
            return total;
        }
    }

    /// <summary>Filas de caracteres → píxeles (<c>hornearFilas()</c>): el punto es transparente.</summary>
    public static Horneado Hornear(ImmutableArray<string> filas, Paleta paleta, Tema tema, int anclaX, int anclaY)
    {
        var alto = filas.Length;
        var ancho = alto == 0 ? 0 : filas[0].Length;
        var pixeles = new uint[ancho * alto];
        for (var y = 0; y < alto; y++)
        {
            var fila = filas[y];
            for (var x = 0; x < ancho; x++)
            {
                var c = fila[x];
                if (c != '.') pixeles[y * ancho + x] = paleta[c].De(tema).Bgra32;
            }
        }
        return new Horneado(ancho, alto, anclaX, anclaY, pixeles);
    }

    /// <summary>Un dibujo del taller de las mascotas, con sus colores.</summary>
    public static Horneado Hornear(Montaje dibujo, uint[] colores)
    {
        var pixeles = new uint[dibujo.Ancho * dibujo.Alto];
        for (var y = 0; y < dibujo.Alto; y++)
            for (var x = 0; x < dibujo.Ancho; x++)
                if (dibujo.Filas[y][x] != '.') pixeles[y * dibujo.Ancho + x] = colores[dibujo.Filas[y][x]];
        return new Horneado(dibujo.Ancho, dibujo.Alto, dibujo.AnclaX, dibujo.AnclaY, pixeles);
    }

    /// <summary>
    /// Copia <paramref name="imagen"/> con su esquina en (x0, y0) sobre el búfer, sin pintar lo transparente
    /// (<c>estampar()</c>). Las filas del búfer con Y ≥ <paramref name="corte"/> salen de <paramref name="otra"/> (la misma
    /// imagen con la paleta iluminada por la pantalla).
    /// </summary>
    public static void Estampar(uint[] bufer, int ancho, int alto, Horneado imagen, int x0, int y0, Horneado? otra = null, int corte = int.MaxValue)
    {
        var w = imagen.Ancho;
        var desdeX = Math.Max(0, -x0);
        var hastaX = Math.Min(w, ancho - x0);
        if (desdeX >= hastaX) return;
        for (var y = Math.Max(0, -y0); y < imagen.Alto; y++)
        {
            var Y = y0 + y;
            if (Y >= alto) break;
            var origen = otra is not null && Y >= corte ? otra.Pixeles : imagen.Pixeles;
            var o = y * w;
            var d = Y * ancho + x0;
            for (var x = desdeX; x < hastaX; x++)
            {
                var v = origen[o + x];
                if (v != 0) bufer[d + x] = v;
            }
        }
    }

    /// <summary>Los parches se guardan por identidad: dos parches con las mismas filas en sitios distintos son dos.</summary>
    private sealed class ComparadorDeParche : IEqualityComparer<(Parche Parche, string Paleta, Tema Tema)>
    {
        public bool Equals((Parche Parche, string Paleta, Tema Tema) a, (Parche Parche, string Paleta, Tema Tema) b) =>
            ReferenceEquals(a.Parche, b.Parche) && a.Paleta == b.Paleta && a.Tema == b.Tema;

        public int GetHashCode((Parche Parche, string Paleta, Tema Tema) c) =>
            HashCode.Combine(RuntimeHelpers.GetHashCode(c.Parche), c.Paleta, c.Tema);
    }
}

/// <summary>Un sprite de un fotograma, horneado: su imagen, la iluminada (o null) y su esquina en la caja de la pose.</summary>
internal readonly record struct SpriteHorneado(Horneado Normal, Horneado? Iluminado, int X, int Y);

/// <summary>Una pose con los sprites de cada fotograma (de <c>frames</c>) ya horneados.</summary>
internal sealed class PoseHorneada(Pose pose, SpriteHorneado[][] fotogramas)
{
    public Pose Pose { get; } = pose;

    /// <summary>Por índice de <c>frames</c>: los sprites en orden de pintado.</summary>
    public SpriteHorneado[][] Fotogramas { get; } = fotogramas;

    /// <summary>Pinta el fotograma que toca en <paramref name="t"/> con la esquina de la caja en (x0, y0) (<c>pintarPose()</c>).</summary>
    public void Pintar(uint[] bufer, int ancho, int alto, int x0, int y0, double desde, double t, bool conMovimiento, int corte = int.MaxValue)
    {
        foreach (var s in Fotogramas[TiempoDePose.Fotograma(Pose, desde, t, conMovimiento)])
            Horno.Estampar(bufer, ancho, alto, s.Normal, x0 + s.X, y0 + s.Y, s.Iluminado, corte);
    }
}
