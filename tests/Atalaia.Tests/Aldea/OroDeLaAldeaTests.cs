using System.Collections.Concurrent;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Mascotas;
using Atalaia.Motor;
using Atalaia.Tests.Motor;
using Xunit.Abstractions;

namespace Atalaia.Tests.Aldea;

/// <summary>
/// La aldea de C# frente a la del boceto (<c>design/ventana/a-aldea.js</c>), píxel a píxel: tres horas, dos temas, cinco
/// épocas, los tres repartos, de 1 a 8 cuentas y cada mascota. Las huellas las saca <c>design/ventana/oro/escenas.js</c>. Con
/// <c>ALDEA_CRUDO</c> = la carpeta de <c>escenas.js --crudo</c>, dice además dónde difieren y guarda las dos imágenes.
/// </summary>
public class OroDeLaAldeaTests(ITestOutputHelper salida)
{
    [Fact]
    public void Todas_las_escenas_iguales_que_el_boceto()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repositorio(), "design", "ventana", "oro", "oro.json")));
        var escenas = json.RootElement.EnumerateArray().ToArray();
        Assert.True(escenas.Length >= 80);
        var fallos = new ConcurrentBag<string>();
        var contrato = MotorDePrueba.Contrato;
        Parallel.ForEach(escenas, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, e =>
        {
            var nombre = Texto(e, "nombre");
            try { foreach (var f in Diferencias(contrato, e)) fallos.Add($"{nombre}: {f}"); }
            catch (Exception ex) { fallos.Add($"{nombre}: {ex}"); }
        });
        foreach (var f in fallos.Order()) salida.WriteLine(f);
        Assert.Empty(fallos);
    }

    private static IEnumerable<string> Diferencias(Contrato contrato, JsonElement e)
    {
        int w = Entero(e, "w"), h = Entero(e, "h"), p = Entero(e, "p");
        var (quieto, t, nombre) = (e.GetProperty("quieto").GetBoolean(), e.GetProperty("t").GetDouble(), Texto(e, "nombre"));
        var cuentas = Vecindario.De(Entero(e, "n"), Texto(e, "escenario"), quieto ? 0 : 1e9);
        var horno = new Horno(contrato);
        var arte = new Dibujos(horno, Motor.Oro.LeerCielo(Texto(e, "hora")), Motor.Oro.LeerTema(Texto(e, "tema")), Texto(e, "temporada") switch
        {
            "navidad" => Epoca.Navidad, "invierno" => Epoca.Invierno, "primavera" => Epoca.Primavera, "otono" => Epoca.Otono, _ => Epoca.Verano,
        }, quieto, Taller.Elegir(contrato, e.TryGetProperty("mascota", out var quien) && quien.GetString() is { } id ? id : contrato.Mascotas.DeSerie));
        var trazado = new Trazado(w, h, cuentas, p, 2);
        if (trazado.H != Entero(e, "alto")) { yield return $"mide {trazado.H} de alto y se esperaba {Entero(e, "alto")}"; yield break; }
        var escena = new EscenaDeAldea(horno, arte, trazado, m =>
        {
            var texto = m.Casa.Cuenta.Corto + (m.Espera ? " te espera" : " ha terminado");
            return ((int)Math.Ceiling((texto.Length * 6.4 + 40) / p) + 2, Math.Max(10, (int)Math.Ceiling(26.0 / p)));
        });
        escena.PintarFijo();
        if (Comparar(escena.Fijo, Texto(e, "fijo"), nombre + ".fijo") is { } a) yield return a;

        // El boceto repite el vuelo cada 18 s; la app lo hace una vez por sesión
        var terminadas = cuentas.Where(c => c.HaTerminado).ToArray();
        Vuelo? vuelo = terminadas.Length == 0 ? null : quieto ? new Vuelo(terminadas[0].Id, 2400)
            : new Vuelo(terminadas[(int)Math.Floor(t / 18000) % terminadas.Length].Id, t % 18000);
        escena.PintarVivo(new Momento(t, vuelo, null, e.GetProperty("elegida").GetString(), e.GetProperty("encima").GetString()));
        if (Comparar(escena.Vivo, Texto(e, "vivo"), nombre + ".vivo") is { } b) yield return b;

        if (e.GetProperty("tabla").GetString() is { } tabla)
        {
            var L = new Lienzo(trazado.AnchoDelTablon, h);
            arte.Tablon(L);
            if (Comparar(L, tabla, nombre + ".tablon") is { } c) yield return c;
        }
    }

    private static string? Comparar(Lienzo L, string huella, string nombre)
    {
        if (Convert.ToHexStringLower(SHA256.HashData(MemoryMarshal.AsBytes(L.Px.AsSpan())))[..24] == huella) return null;
        if (Environment.GetEnvironmentVariable("ALDEA_CRUDO") is not { Length: > 0 } carpeta) return nombre + " no es igual que el boceto";
        var crudo = File.ReadAllBytes(Path.Combine(carpeta, nombre + ".rgba"));
        var esperado = new Imagen(BitConverter.ToInt32(crudo, 0), BitConverter.ToInt32(crudo, 4), MemoryMarshal.Cast<byte, uint>(crudo.AsSpan(8)).ToArray());
        return esperado.Diferencias(new Imagen(L.W, L.H, L.Px), "aldea." + nombre) ?? nombre + ": huella distinta con píxeles iguales (oro.json viejo)";
    }

    private static string Repositorio([CallerFilePath] string aqui = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(aqui)!, "..", "..", ".."));

    private static string Texto(JsonElement e, string campo) => e.GetProperty(campo).GetString()!;

    private static int Entero(JsonElement e, string campo) => e.GetProperty(campo).GetInt32();
}
