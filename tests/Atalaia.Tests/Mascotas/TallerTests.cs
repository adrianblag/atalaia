using System.Collections.Concurrent;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Atalaia.Diorama;
using Atalaia.Mascotas;
using Atalaia.Tests.Motor;
using Xunit.Abstractions;

namespace Atalaia.Tests.Mascotas;

/// <summary>
/// El taller de C# frente al del diseño (<c>design/diorama/src/taller.js</c>), píxel a píxel: cada mascota, cada personaje
/// de serie y cada pieza y color del creador, con gorro y sin él. Las huellas las saca <c>Oro/generar.js</c>.
/// </summary>
public class TallerTests(ITestOutputHelper salida)
{
    private static readonly Contrato C = MotorDePrueba.Contrato;
    private static readonly Personaje Inicio = C.Mascotas.Creador.DeSerie[Creador.Inicio];

    [Fact]
    public void Todo_lo_que_monta_es_igual_que_en_el_diseno()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(Carpeta(), "oro.json")));
        var casos = json.RootElement.EnumerateArray().ToArray();
        Assert.True(casos.Length > 250);
        var fallos = new ConcurrentBag<string>();
        Parallel.ForEach(casos, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, e =>
        {
            var (quien, epoca) = (e.GetProperty("quien").GetString()!, e.GetProperty("epoca").GetString());
            var cambio = e.TryGetProperty("cambio", out var c) ? c.EnumerateObject().Single() : (JsonProperty?)null;
            var nombre = $"{quien} {cambio} {epoca}";
            var m = Taller.Elegir(C, quien, cambio is { } x ? Con(x.Name, x.Value.GetString()!) : null);
            void Mirar(string que, string esperado, Func<string> texto)
            {
                if (Huella(texto()) != esperado) fallos.Add($"{nombre}: {que}");
            }
            Mirar("poses", e.GetProperty("poses").GetString()!, () => string.Join('\n', Enum.GetValues<PoseDeMascota>().Select(p => Texto(Taller.Pose(m.Figura, p, epoca), m))));
            Mirar("mini", e.GetProperty("mini").GetString()!, () => string.Join('\n', new[] { false, true }.Select(cierra => Texto(Taller.Mini(m.Figura, cierra, epoca), m))));
            foreach (var i in e.GetProperty("iconos").EnumerateObject())
            {
                var (lado, barra) = (int.Parse(i.Name.Split('.')[0]), i.Name.EndsWith("oscuro") ? Barra.Oscuro : Barra.Claro);
                Mirar("icono " + i.Name, i.Value.GetString()!, () => string.Join("\n\n", Enum.GetValues<EstadoIcono>().Select(estado =>
                    string.Join('\n', C.Poses[C.Bandeja.Pose(lado, barra, estado)!].Fotogramas.Select((_, f) => Texto(Taller.Icono(C, m, lado, barra, estado, f, epoca), lado))))));
            }
        });
        foreach (var f in fallos.Order()) salida.WriteLine(f);
        Assert.Empty(fallos);
    }

    [Fact]
    public void Clawd_sale_del_taller_como_sus_sprites()
    {
        var m = Taller.Elegir(C, "clawd");
        foreach (var pose in Enum.GetValues<PoseDeMascota>())
        {
            var sprite = C.Sprites["clawd." + Taller.Nombre(pose)];
            var montado = Taller.Pose(m.Figura, pose, null);
            // Los sprites llevan aire alrededor: se comparan los píxeles desde el ancla de cada uno
            var suyos = Pixeles(sprite.Filas, 11, 14, c => C.Paletas[sprite.Paleta][c].Claro.Bgra32);
            Assert.Equal(suyos, Pixeles(montado.Filas, montado.AnclaX, montado.AnclaY, c => m.Colores[c]));
        }

        static SortedDictionary<(int, int), uint> Pixeles(IReadOnlyList<string> filas, int ax, int ay, Func<char, uint> color)
        {
            var p = new SortedDictionary<(int, int), uint>();
            for (var y = 0; y < filas.Count; y++)
                for (var x = 0; x < filas[y].Length; x++)
                    if (filas[y][x] != '.') p[(x - ax, y - ay)] = color(filas[y][x]);
            return p;
        }
    }

    [Fact]
    public void La_de_fabrica_es_Moucho_y_una_que_no_existe_tambien()
    {
        Assert.Equal("moucho", C.Mascotas.DeSerie);
        Assert.Same(C.Mascotas.Figuras["moucho"], Taller.Elegir(C, "moucho").Figura);
        Assert.Same(C.Mascotas.Figuras["moucho"], Taller.Elegir(C, "la-que-se-quito").Figura);
        // «A medida» sin personaje guardado: la oficial
        Assert.Same(C.Mascotas.Figuras["moucho"], Taller.Elegir(C, "medida").Figura);
    }

    [Fact]
    public void Un_personaje_con_piezas_que_ya_no_existen_se_arregla()
    {
        var roto = Inicio with { Pelo = "rasta", ColorDeLaRopa = "ultravioleta", Gafas = "" };
        var arreglado = C.Mascotas.Creador.Ajustar(roto);
        Assert.Equal(C.Mascotas.Creador.Apartados["hair"].Orden[0], arreglado.Pelo);
        Assert.Equal(C.Mascotas.Creador.OrdenDeColores["top"][0], arreglado.ColorDeLaRopa);
        Assert.Equal("ninguna", arreglado.Gafas);
        Assert.Equal(Inicio.Ropa, arreglado.Ropa);
        Assert.NotEmpty(Taller.Pose(Taller.Elegir(C, "medida", roto).Figura, PoseDeMascota.Base, null).Filas);
        Assert.Equal(Inicio, C.Mascotas.Creador.Ajustar(Inicio));
    }

    private static Personaje Con(string clave, string valor) =>
        clave == "skin" ? Inicio.ConColor(clave, valor)
        : clave.EndsWith("Color", StringComparison.Ordinal) ? Inicio.ConColor(clave[..^5], valor)
        : Inicio.Con(clave, valor);

    private static string Texto(Montaje s, MascotaMontada m) =>
        $"{s.AnclaX},{s.AnclaY};{s.Ancho}x{s.Alto};" + string.Join('/', s.Filas.Select(f => string.Join(',', f.Select(c => c == '.' ? "" : Hex(m.Colores[c])))));

    private static string Texto(uint[] icono, int lado) =>
        string.Join('/', Enumerable.Range(0, lado).Select(y => string.Join(',', Enumerable.Range(0, lado).Select(x => Hex(icono[y * lado + x])))));

    private static string Hex(uint c) => c == 0 ? "" : $"#{c & 0xFFFFFF:X6}";

    private static string Huella(string texto) => Convert.ToHexStringLower(SHA256.HashData(Encoding.Latin1.GetBytes(texto)))[..16];

    private static string Carpeta([CallerFilePath] string aqui = "") => Path.Combine(Path.GetDirectoryName(aqui)!, "Oro");
}
