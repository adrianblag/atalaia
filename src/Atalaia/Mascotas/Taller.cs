using System.Collections.Immutable;
using Atalaia.Diorama;

namespace Atalaia.Mascotas;

/// <summary>Las diez poses del vigía (ESQUEMA §17).</summary>
public enum PoseDeMascota { Base, Parpadeo, Respira, BrazoMedio, BrazoArriba, Feliz, Mesa0, Mesa1, Cansado0, Cansado1 }

/// <summary>Una mascota lista para pintar: su figura (o la que sale de sus piezas) y sus colores, con los del gorro.</summary>
/// <param name="Figura">El dibujo.</param>
/// <param name="Colores">Por letra, el color en BGRA32; 0, ninguno.</param>
public sealed record MascotaMontada(Figura Figura, uint[] Colores);

/// <summary>Un dibujo montado, con su contorno: filas de letras y su ancla (los pies, en las poses).</summary>
public sealed record Montaje(ImmutableArray<string> Filas, int AnclaX, int AnclaY)
{
    public int Ancho => Filas.Length == 0 ? 0 : Filas[0].Length;
    public int Alto => Filas.Length;
}

/// <summary>
/// El taller de las mascotas: de un dibujo base y unos trozos salen las poses del vigía, la miniatura y los iconos de la
/// bandeja, con o sin el gorro de la época. Es <c>design/diorama/src/taller.js</c>, función a función, y las pruebas
/// comparan los dos píxel a píxel: un cambio aquí se hace también allí. Sin estado: vale en cualquier hilo.
/// </summary>
public static class Taller
{
    /// <summary>Cuánto se puede salir un trozo del dibujo base.</summary>
    internal const int Margen = 10;

    private const char Vacio = '.';

    private static readonly (int X, int Y)[] Vecinos = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private enum Cara { Abierta, Cerrada, Cansada, Feliz }

    private enum Brazo { Abajo, Medio, Arriba }

    // Cómo se monta un dibujo: la cara, el brazo, cuántas filas encoge, si se le apaga la luz, su gesto y si va en la bandeja
    private readonly record struct Receta(Cara Cara = Cara.Abierta, Brazo Brazo = Brazo.Abajo, int Encoge = 0, bool Apaga = false, string? Gesto = null, bool EnIcono = false);

    private static Receta De(PoseDeMascota pose) => pose switch
    {
        PoseDeMascota.Parpadeo => new(Cara.Cerrada),
        PoseDeMascota.Respira => new(Encoge: 1),
        PoseDeMascota.BrazoMedio => new(Brazo: Brazo.Medio),
        PoseDeMascota.BrazoArriba => new(Brazo: Brazo.Arriba),
        PoseDeMascota.Feliz => new(Cara.Feliz),
        PoseDeMascota.Mesa0 => new(Cara.Cerrada, Encoge: 2, Apaga: true),
        PoseDeMascota.Mesa1 => new(Cara.Cerrada, Encoge: 1, Apaga: true),
        PoseDeMascota.Cansado0 => new(Cara.Cansada, Encoge: 1),
        PoseDeMascota.Cansado1 => new(Cara.Cansada, Encoge: 2),
        _ => default,
    };

    /// <summary>El nombre de la pose en el contrato (<c>drawn</c>).</summary>
    internal static string Nombre(PoseDeMascota pose) => pose switch
    {
        PoseDeMascota.Base => "base",
        PoseDeMascota.Parpadeo => "parpadeo",
        PoseDeMascota.Respira => "respira",
        PoseDeMascota.BrazoMedio => "brazoMedio",
        PoseDeMascota.BrazoArriba => "brazoArriba",
        PoseDeMascota.Feliz => "feliz",
        PoseDeMascota.Mesa0 => "mesa0",
        PoseDeMascota.Mesa1 => "mesa1",
        PoseDeMascota.Cansado0 => "cansado0",
        _ => "cansado1",
    };

    /* ── la rejilla en la que se monta ── */

    /// <summary>Una rejilla de caracteres; el punto es transparente.</summary>
    private sealed class Rejilla
    {
        private readonly char[] _celdas;

        public Rejilla(int ancho, int alto)
        {
            (Ancho, Alto) = (ancho, alto);
            _celdas = new char[ancho * alto];
            Array.Fill(_celdas, Vacio);
        }

        public int Ancho { get; }
        public int Alto { get; }

        public char this[int x, int y]
        {
            get => _celdas[y * Ancho + x];
            set => _celdas[y * Ancho + x] = value;
        }

        /// <summary>Si hay algo pintado; fuera de la rejilla, no.</summary>
        public bool Lleno(int x, int y) => x >= 0 && y >= 0 && x < Ancho && y < Alto && this[x, y] != Vacio;

        /// <summary>Pone unos trozos en coordenadas del dibujo base; con <paramref name="debajo"/>, solo donde no hay nada.</summary>
        public void Poner(ImmutableArray<Trozo> trozos, bool debajo = false, int bajar = 0)
        {
            foreach (var t in trozos) Poner(t.Filas, t.X, t.Y + bajar, debajo);
        }

        public void Poner(ImmutableArray<string> filas, int x0, int y0, bool debajo = false)
        {
            for (var j = 0; j < filas.Length; j++)
                for (var i = 0; i < filas[j].Length; i++)
                {
                    int x = x0 + i + Margen, y = y0 + j + Margen;
                    if (filas[j][i] == ' ' || (debajo && this[x, y] != Vacio)) continue;
                    this[x, y] = filas[j][i];
                }
        }

        /// <summary>Quita una fila: lo de encima baja una.</summary>
        public void QuitarFila(int y)
        {
            Array.Copy(_celdas, 0, _celdas, Ancho, y * Ancho);
            Array.Fill(_celdas, Vacio, 0, Ancho);
        }

        public Rejilla ConContorno(char letra)
        {
            var s = new Rejilla(Ancho, Alto);
            for (var y = 0; y < Alto; y++)
                for (var x = 0; x < Ancho; x++)
                    s[x, y] = this[x, y] != Vacio ? this[x, y] : Toca(x, y) ? letra : Vacio;
            return s;
        }

        private bool Toca(int x, int y)
        {
            foreach (var (a, b) in Vecinos)
                if (Lleno(x + a, y + b)) return true;
            return false;
        }

        public void Cambiar(ImmutableDictionary<string, string> letras)
        {
            if (letras.IsEmpty) return;
            for (var i = 0; i < _celdas.Length; i++)
                if (letras.TryGetValue(_celdas[i].ToString(), out var otra)) _celdas[i] = otra[0];
        }

        /// <summary>La caja de lo pintado, inclusiva.</summary>
        public (int X0, int Y0, int X1, int Y1) Caja()
        {
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
            for (var y = 0; y < Alto; y++)
                for (var x = 0; x < Ancho; x++)
                {
                    if (this[x, y] == Vacio) continue;
                    (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y));
                }
            return (x0, y0, x1, y1);
        }

        public ImmutableArray<string> Recorte(int x0, int y0, int x1, int y1)
        {
            var filas = ImmutableArray.CreateBuilder<string>(y1 - y0 + 1);
            for (var y = y0; y <= y1; y++) filas.Add(new string(_celdas, y * Ancho + x0, x1 - x0 + 1));
            return filas.MoveToImmutable();
        }
    }

    /// <summary>
    /// El dibujo con sus trozos, sin contorno. Orden: el brazo, lo de detrás, lo de encima (el sombrero propio, que cede el
    /// sitio al gorro), la cara, lo de delante (gafas) y el gorro. Al encoger se quitan filas por el talle.
    /// </summary>
    private static Rejilla Montar(DibujoDeMascota D, Receta receta, string? epoca, PoseDibujada? propia = null)
    {
        var gorro = epoca is not null && D.Gorros.TryGetValue(epoca, out var suyo) ? suyo : [];
        var g = new Rejilla(D.Filas[0].Length + 2 * Margen, D.Filas.Length + 2 * Margen);
        if (propia is not null)
        {
            // Una pose con su propio dibujo ya trae la cara y el cuerpo; el gorro baja lo que baja la cabeza
            g.Poner(propia.Filas, 0, 0);
            g.Poner(gorro, bajar: propia.Baja);
            return g;
        }
        var figura = D as Figura;
        g.Poner(D.Filas, 0, 0);
        if (receta.Brazo != Brazo.Abajo) g.Poner(receta.Brazo == Brazo.Medio ? figura!.Brazos.Medio : figura!.Brazos.Arriba);
        g.Poner(D.Detras, debajo: true);
        if (gorro.IsEmpty) g.Poner(D.Encima);
        if (receta.Cara != Cara.Abierta) g.Poner(receta.Cara switch { Cara.Cerrada => D.Ojos.Cerrados, Cara.Cansada => D.Ojos.Cansados, _ => D.Ojos.Felices });
        if (receta.Gesto is not null && D.Gestos is { } gestos && gestos.TryGetValue(receta.Gesto, out var gesto)) g.Poner(gesto);
        g.Poner(D.Delante);
        g.Poner(gorro);
        if (receta.EnIcono && figura is not null) g.Poner(figura.EnIcono);
        for (var i = 0; i < receta.Encoge; i++) g.QuitarFila(figura!.Talle + Margen);
        if (receta.Apaga) g.Cambiar(D.Apaga);
        return g;
    }

    /// <summary>Una pose del vigía con su contorno; el ancla, en los pies y en el centro del dibujo base.</summary>
    /// <param name="epoca">La época del gorro (<c>navidad</c>), o null.</param>
    public static Montaje Pose(Figura F, PoseDeMascota pose, string? epoca)
    {
        var g = Montar(F, De(pose), epoca, F.Propias.GetValueOrDefault(Nombre(pose))).ConContorno('o');
        var (x0, y0, x1, y1) = g.Caja();
        var pies = F.Filas.Length + Margen + 1;
        return new Montaje(g.Recorte(x0, y0, x1, Math.Min(y1, pies - 1)), (F.Filas[0].Length >> 1) + Margen - x0, pies - y0);
    }

    /// <summary>La miniatura de la cabecera, con contorno; con <paramref name="cierra"/>, parpadeando. El ancla, abajo a la izquierda.</summary>
    public static Montaje Mini(Figura F, bool cierra, string? epoca)
    {
        var g = Montar(F.Mini, new Receta(cierra ? Cara.Cerrada : Cara.Abierta), epoca).ConContorno('o');
        var (x0, y0, x1, y1) = g.Caja();
        return new Montaje(g.Recorte(x0, y0, x1, y1), x0 - Margen + 1, F.Mini.Filas.Length + Margen + 1 - y0);
    }

    /* ── quién hace la guardia ── */

    /// <summary>
    /// La mascota de <paramref name="quien"/> (una de <c>mascots.order</c>) o, si no es ninguna, el personaje de
    /// <paramref name="personaje"/>; sin él, la oficial. Una pieza o un color que ya no existen se cambian por los primeros.
    /// </summary>
    public static MascotaMontada Elegir(Contrato contrato, string quien, Personaje? personaje = null)
    {
        var M = contrato.Mascotas;
        if (!M.Orden.Contains(quien) && personaje is null) quien = M.DeSerie;
        var colores = new uint[128];
        foreach (var (letra, color) in Paleta(contrato, M.PaletaDelGorro)) colores[letra] = color;
        if (!M.Figuras.TryGetValue(quien, out var figura))
            return new MascotaMontada(Armar(M.Creador, M.Creador.DeSerie.GetValueOrDefault(quien) ?? personaje!, colores), colores);
        foreach (var (letra, color) in Paleta(contrato, figura.Paleta!)) colores[letra] = color;
        return new MascotaMontada(figura, colores);
    }

    private static IEnumerable<(char, uint)> Paleta(Contrato contrato, string id)
    {
        var paleta = contrato.Paletas[id];
        return paleta.Caracteres.Select(c => (c, paleta[c].Claro.Bgra32));
    }

    /// <summary>De las piezas y una elección, una figura como las demás. El sombrero decide cuánto pelo se ve; la ropa, si la manga es tela.</summary>
    private static Figura Armar(Creador B, Personaje p, uint[] colores)
    {
        p = B.Ajustar(p);
        Pieza De(string apartado) => B.Apartados[apartado].Opciones[p.De(apartado)];
        foreach (var (letra, color) in B.Tintas) colores[letra[0]] = color.Bgra32;
        foreach (var (gama, letras) in B.Gamas)
        {
            var tonos = B.Colores[gama][p.ColorDe(gama)];
            for (var i = 0; i < letras.Length; i++) colores[letras[i]] = tonos[i].Bgra32;
        }
        foreach (var (manga, de) in De("top").Mangas) colores[manga[0]] = colores[de[0]];

        var visto = De("hat").Pelo ?? PeloVisible.Todo;
        DibujoDeMascota Juntar(DibujoDeMascota cuerpo, Func<Pieza, TrozosDePieza> trozos)
        {
            var filas = cuerpo.Filas.Select(f => f.ToCharArray()).ToArray();
            List<Trozo> detras = [], encima = [], delante = [];
            foreach (var apartado in B.Capas)
            {
                if (apartado == "hair" && visto == PeloVisible.Nada) continue;
                var d = trozos(De(apartado));
                foreach (var t in d.Cuerpo)
                    for (var j = 0; j < t.Filas.Length; j++)
                        for (var i = 0; i < t.Filas[j].Length; i++)
                            if (t.Filas[j][i] != ' ') filas[t.Y + j][t.X + i] = t.Filas[j][i];
                detras.AddRange(d.Detras);
                delante.AddRange(d.Delante);
                if (apartado != "hair" || visto == PeloVisible.Todo) encima.AddRange(d.Encima);
            }
            return cuerpo with { Filas = [.. filas.Select(f => new string(f))], Detras = [.. detras], Encima = [.. encima], Delante = [.. delante] };
        }
        return (Figura)Juntar(B.Cuerpo, x => x) with { Mini = Juntar(B.Cuerpo.Mini, x => x.Mini) };
    }

    /* ── colores ── */

    private static double Lineal(uint v)
    {
        var c = v / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static double Claridad(uint c) => 0.2126 * Lineal(c >> 16 & 255) + 0.7152 * Lineal(c >> 8 & 255) + 0.0722 * Lineal(c & 255);

    private static double Contraste(uint a, uint b)
    {
        double x = Claridad(a), y = Claridad(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    /// <summary>Un color llevado hacia el blanco, de 16 en 16 partes, hasta que se vea sobre el fondo (3:1).</summary>
    private static uint Aclarar(uint c, uint fondo)
    {
        for (uint k = 0; k <= 16; k++)
        {
            uint Canal(int s) { var v = c >> s & 255; return v + (255 - v) * k / 16 << s; }
            var q = 0xFF000000u | Canal(16) | Canal(8) | Canal(0);
            if (Contraste(q, fondo) >= 3) return q;
        }
        return 0xFFFFFFFFu;
    }

    /* ── el icono de la bandeja ── */

    /// <summary>
    /// Un fotograma del icono: lado × lado píxeles BGRA32, de arriba abajo. La mascota se pone en el sitio del Clawd de
    /// <c>tray.icons</c>: los avisos, los puntos, el destello y los tiempos son los suyos. A 16 px va la miniatura y a 32,
    /// la miniatura ×2; a los demás, el dibujo entero, y una figura puede traer el suyo para cualquier tamaño. Con algo que
    /// decir, se agacha lo justo para que el aviso no le tape los ojos.
    /// </summary>
    /// <param name="lado">16, 20, 24, 28 o 32.</param>
    /// <param name="fotograma">El de la pose de ese icono en el contrato.</param>
    public static uint[] Icono(Contrato contrato, MascotaMontada mascota, int lado, Barra barra, EstadoIcono estado, int fotograma, string? epoca)
    {
        var F = mascota.Figura;
        if (F.Tallas.TryGetValue(lado, out var propio)) return Pintar(contrato, propio, mascota.Colores, lado, barra, estado, fotograma, epoca);
        if (lado != 32) return Pintar(contrato, lado == 16 ? F.Mini : F, mascota.Colores, lado, barra, estado, fotograma, epoca);
        var g = Pintar(contrato, F.Mini, mascota.Colores, 16, barra, estado, fotograma, epoca);
        var doble = new uint[lado * lado];
        for (var y = 0; y < lado; y++)
            for (var x = 0; x < lado; x++) doble[y * lado + x] = g[(y >> 1) * 16 + (x >> 1)];
        return doble;
    }

    // Una capa del icono del contrato: «bandeja.20.clawd.felices» es la pieza clawd, variante felices
    private readonly record struct Capa(string Pieza, string Variante, int X, int Y, ImmutableArray<string> Filas);

    private static uint[] Pintar(Contrato contrato, DibujoDeMascota D, uint[] colores, int N, Barra barra, EstadoIcono estado, int fotograma, string? epoca)
    {
        var deAvisos = contrato.Paletas["bandeja"];
        var propia = D.Gestos is not null;
        var claro = barra == Barra.Claro;
        var pegatina = !claro && propia && N > 16;      // Clawd en la barra oscura: contorno y una línea clara alrededor
        var conBorde = claro || pegatina;

        Capa ella = default;
        var avisos = new List<Capa>();
        foreach (var c in contrato.Poses[contrato.Bandeja.Pose(N, pegatina ? Barra.Oscuro : Barra.Claro, estado)!].Fotogramas[fotograma])
        {
            var s = contrato.Sprites[c.Sprite];
            var partes = c.Sprite.Split('.');
            var capa = new Capa(partes[2], partes.Length > 3 ? partes[3] : "", c.X - s.Ancla.X, c.Y - s.Ancla.Y, s.Filas);
            if (capa.Pieza == "clawd") ella = capa;
            // Los puntos, arriba del todo: la mascota es más alta que Clawd
            else if (capa.Pieza != "borde") avisos.Add(!propia && capa.Pieza == "punto" ? capa with { Y = 0 } : capa);
        }

        // El dibujo sin contorno, y la fila de arriba de los ojos dentro de él
        var cara = ella.Variante switch { "cerrados" => Cara.Cerrada, "cansados" => Cara.Cansada, "felices" => Cara.Feliz, _ => Cara.Abierta };
        var montado = Montar(D, new Receta(cara, Apaga: estado == EstadoIcono.Reposo, Gesto: ella.Variante, EnIcono: true), epoca);
        var (x0, y0, x1, y1) = montado.Caja();
        var ojos = D.Ojos.Cerrados.Min(t => t.Y) + Margen - y0;
        var m = conBorde || propia ? 1 : 0;
        int alto = y1 - y0 + 1 + 2 * m, ancho = x1 - x0 + 1 + 2 * m;

        // Hasta dónde baja lo de arriba: los puntos no la tocan; la insignia y la señal le pueden tapar la frente, pero no los ojos
        var techo = 0;
        foreach (var c in avisos)
            techo = Math.Max(techo, c.Pieza switch { "punto" => c.Y + c.Filas.Length + (claro ? 0 : 1), "chispa" => 0, _ => c.Y + c.Filas.Length - ojos - m });
        var mueve = propia ? 0 : ella.Variante == "tecleoI" ? 1 : ella.Variante == "base" && estado == EstadoIcono.Espera ? -1 : 0;   // sin gestos propios, cabecea y da saltitos
        var abajo = N - alto - (pegatina ? 1 : 0);
        int izquierda = (int)Math.Floor((N - ancho) / 2.0), arriba = (propia && epoca is null ? abajo : Math.Max(abajo, techo)) + mueve;

        var figura = new Rejilla(N, N);
        for (var j = 0; j <= y1 - y0; j++)
            for (var i = 0; i <= x1 - x0; i++)
            {
                int x = izquierda + m + i, y = arriba + m + j;
                var c = montado[x0 + i, y0 + j];
                if (c != Vacio && x >= m && x < N - m && y >= 0 && y < N - m) figura[x, y] = c;
            }
        if (conBorde || propia) figura = figura.ConContorno('o');

        // Los avisos, encima; en la barra oscura, sin el contorno que da a la barra (o con todo, y la línea clara)
        Rejilla encima = new(N, N), conLinea = new(N, N);
        foreach (var c in avisos)
            for (var j = 0; j < c.Filas.Length; j++)
                for (var i = 0; i < c.Filas[j].Length; i++)
                {
                    int x = c.X + i, y = c.Y + j;
                    if (c.Filas[j][i] == Vacio || x < 0 || x >= N || y < 0 || y >= N) continue;
                    encima[x, y] = c.Filas[j][i];
                    if (c.Pieza is "insignia" or "pausa") conLinea[x, y] = '1';
                }
        bool Hay(int x, int y) => encima.Lleno(x, y) || figura.Lleno(x, y);
        bool AlAire(int x, int y)
        {
            foreach (var (a, b) in Vecinos)
                if (!Hay(x + a, y + b)) return true;
            return false;
        }
        bool JuntoA(int x, int y)
        {
            foreach (var (a, b) in Vecinos)
                if (figura.Lleno(x + a, y + b) || conLinea.Lleno(x + a, y + b)) return true;
            return false;
        }

        if (!conBorde)
        {
            var quitar = new List<(int X, int Y)>();
            do
            {
                quitar.Clear();
                for (var y = 0; y < N; y++)
                    for (var x = 0; x < N; x++)
                        if ((encima[x, y] is 'K' or 'X' || (propia && encima[x, y] == Vacio && figura[x, y] == 'o')) && AlAire(x, y)) quitar.Add((x, y));
                foreach (var (x, y) in quitar) encima[x, y] = figura[x, y] = Vacio;
            } while (quitar.Count > 0);
        }

        var pixeles = new uint[N * N];
        var fondo = contrato.Bandeja.ColoresBarra[Barra.Oscuro].Bgra32;
        for (var y = 0; y < N; y++)
            for (var x = 0; x < N; x++)
            {
                uint c = 0;
                if (encima[x, y] != Vacio) c = deAvisos[encima[x, y]].De(barra).Bgra32;
                else if (figura[x, y] != Vacio)
                {
                    c = colores[figura[x, y]];
                    if (!conBorde && AlAire(x, y)) c = Aclarar(c, fondo);
                }
                else if (pegatina && JuntoA(x, y)) c = deAvisos['L'].Claro.Bgra32;
                pixeles[y * N + x] = c;
            }
        return pixeles;
    }
}
