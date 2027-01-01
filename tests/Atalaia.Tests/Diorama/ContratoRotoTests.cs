using System.Text;
using System.Text.Json.Nodes;
using Atalaia.Diorama;

namespace Atalaia.Tests.Diorama;

// Copias rotas a propósito de diorama.json: cada una se rechaza al cargar, con un mensaje que dice qué y dónde.
public class ContratoRotoTests
{
    private static readonly string Original = Encoding.UTF8.GetString(CargadorDiorama.LeerRecurso(CargadorDiorama.RecursoContrato));

    private static string Rechazo(byte[] json) =>
        Assert.Throws<ContratoNoValidoException>(() => CargadorDiorama.CargarContrato(json)).Message;

    private static string Rechazo(Action<JsonObject> romper)
    {
        var raiz = JsonNode.Parse(Original)!.AsObject();
        romper(raiz);
        return Rechazo(Encoding.UTF8.GetBytes(raiz.ToJsonString()));
    }

    private static JsonObject Mini(JsonObject raiz) => raiz["poses"]![IdsDeLaApp.PoseMini]!.AsObject();

    public static TheoryData<string, Action<JsonObject>, string> Casos => new()
    {
        { "campo desconocido", r => Mini(r)["velocidad"] = 3, "Campo desconocido «velocidad» en poses.mini.parpadeo" },
        { "falta un campo", r => Mini(r).Remove("fps"), "Falta el campo «fps» en poses.mini.parpadeo" },
        { "null", r => r["tokens"]!["motion"]!["boton"]!["ms"] = null, "Valor null en tokens.motion.boton.ms" },
        { "decimal donde va un entero", r => r["tokens"]!["motion"]!["boton"]!["ms"] = 150.5, "Se espera un entero en tokens.motion.boton.ms" },
        { "otra versión", r => r["version"] = 2, "version tiene que ser 3" },
        { "color mal escrito", r => r["tokens"]!["colors"]!["texto"] = new JsonArray("#12345"), "Color no válido: «#12345»" },
        { "color con tres valores", r => r["tokens"]!["colors"]!["texto"] = new JsonArray("#111111", "#222222", "#333333"), "Color con más de dos valores" },
        { "carácter de paleta", r => r["palettes"]!["clawd"]!["oo"] = new JsonArray("#111111"), "Carácter de paleta no válido: «oo»" },
        { "valor de enum desconocido", r => r["occupants"]!["clawd"]!["states"]!["trabajando"]![0]!["z"] = "medio", "Valor desconocido «medio»: se espera back, front" },
        { "estado desconocido como clave", r => r["occupants"]!["clawd"]!["states"]!["bailando"] = new JsonArray(), "Valor desconocido «bailando»" },
        { "hora mal escrita", r => r["sky"]!["months"]![0]!["sunrise"] = "8:36", "Hora no válida: «8:36»" },
        { "punto con tres números", r => Mini(r)["origin"] = new JsonArray(0, 0, 0), "Un punto es [a, b], dos enteros" },
        { "carácter sin color", r => QuitarColor(r), "Caracteres sin color en sprite arco.base (paleta arco): Z" },
        { "still fuera de seq", r => Mini(r)["still"] = 99, "still no válido en pose mini.parpadeo: 99" },
        { "sprite fuera de la caja", r => Mini(r)["box"] = new JsonArray(1, 1), "Fuera de la caja 1 × 1 en pose mini.parpadeo" },
        { "sprite inexistente", r => Mini(r)["frames"]![0]![0]!["sprite"] = "no.existe", "Sprite inexistente «no.existe» en pose mini.parpadeo" },
        { "pose de una vez sin then", r => r["poses"]!["clawd.terminado"]!.AsObject().Remove("then"), "Pose de una vez sin «then» en pose clawd.terminado" },
        { "falta un glifo de la app", r => r["glyphs"]!.AsObject().Remove("engranaje"), "Falta el glifo «engranaje»" },
        { "falta un token de la app", r => r["tokens"]!["pixels"]!.AsObject().Remove("raya"), "Falta el token «raya» en tokens.pixels" },
        { "falta la pose del mini", r => r["poses"]!.AsObject().Remove(IdsDeLaApp.PoseMini), "Falta la pose mini.parpadeo" },
        { "tabla P cambiada", r => r["pixel"]!["table"]![1]!["p"] = 2, "pixel.table: a 125 % P tiene que ser 3" },
        { "when vacío", r => r["rooms"]!["estudio"]!["patches"]![2]!["when"] = new JsonObject(), "when vacío en habitación estudio, parche 2" },
        { "lista vacía en un when", r => r["rooms"]!["estudio"]!["patches"]![2]!["when"]!["state"] = new JsonArray(), "Lista vacía en el when de habitación estudio, parche 2: state" },
        { "falta un icono", r => r["tray"]!["icons"]!["16"]!["oscuro"]!.AsObject().Remove("espera"), "Falta el icono: bandeja 16 px, barra oscuro, espera" },
        { "movimiento sin duración", r => r["tokens"]!["motion"]!["boton"]!["ms"] = 0, "Duración no válida en tokens.motion.boton: 0 ms" },
        { "habitación de otro tamaño", r => r["rooms"]!["estudio"]!["size"] = new JsonArray(50, 36), "La habitación estudio no mide 56 × 36" },
        { "gorro de un sprite que no existe", r => r["seasons"]!["navidad"]!["hats"]!["clawd.nadie"] = new JsonObject { ["sprite"] = "no.existe", ["x"] = 0, ["y"] = 0 }, "El gorro de navidad es de un sprite inexistente: clawd.nadie" },
        { "mascota inexistente", r => r["mascots"]!["order"]!.AsArray().Add("nadie"), "Mascota inexistente «nadie» en mascots.order" },
        { "letra sin color en una mascota", r => r["mascots"]!["figures"]!["moucho"]!["rows"]![0] = "@" + r["mascots"]!["figures"]!["moucho"]!["rows"]![0]!.GetValue<string>()[1..], "Caracteres sin color en mascota moucho: @" },
        { "mascota sin gorro", r => r["mascots"]!["figures"]!["clawd"]!["mini"]!["hats"]!.AsObject().Remove("navidad"), "Falta el gorro de navidad en mascota clawd, mini" },
        { "pieza que no existe", r => r["mascots"]!["builder"]!["presets"]!["inicio"]!["hair"] = "rasta", "El personaje inicio pide una pieza o un color que no existe" },
        { "color sin todos sus tonos", r => r["mascots"]!["builder"]!["colors"]!["skin"]!["clara"]!.AsArray().RemoveAt(4), "El color clara de skin tiene 4 tonos y la gama, 5 letras" },
        { "hueco que no existe", r => r["rooms"]!["estudio"]!["slots"]!.AsArray().RemoveAt(1), "La habitación estudio tiene 1 huecos y la regla dice 2" },
    };

    // Una Z en la primera fila de arco.base: su paleta no la tiene.
    private static void QuitarColor(JsonObject r)
    {
        Assert.Null(r["palettes"]!["arco"]!["Z"]);
        var filas = r["sprites"]!["arco.base"]!["rows"]!.AsArray();
        filas[0] = "Z" + filas[0]!.GetValue<string>()[1..];
    }

    [Theory]
    [MemberData(nameof(Casos))]
    public void Se_rechaza_con_el_mensaje_adecuado(string caso, Action<JsonObject> romper, string esperado)
    {
        var mensaje = Rechazo(romper);
        Assert.True(mensaje.Contains(esperado, StringComparison.Ordinal), $"{caso}: se esperaba «{esperado}» en:\n{mensaje}");
        Assert.StartsWith("diorama.json no es válido", mensaje);
    }

    [Fact]
    public void JSON_mal_formado() => Assert.Contains("JSON mal formado", Rechazo("{\"version\": 3,"u8.ToArray()));

    [Fact]
    public void Clave_repetida() =>
        Assert.Contains("Clave repetida «version» en la raíz", Rechazo(Encoding.UTF8.GetBytes("{\"version\": 3, " + Original.TrimStart()[1..])));

    [Fact]
    public void El_mensaje_lista_todos_los_errores()
    {
        var ex = Assert.Throws<ContratoNoValidoException>(() =>
        {
            var raiz = JsonNode.Parse(Original)!.AsObject();
            Mini(raiz)["still"] = 99;
            raiz["glyphs"]!.AsObject().Remove("puntos");
            CargadorDiorama.CargarContrato(Encoding.UTF8.GetBytes(raiz.ToJsonString()));
        });
        Assert.Equal("diorama.json", ex.Archivo);
        Assert.Equal(2, ex.Errores.Count);
        Assert.Contains("(2 errores)", ex.Message);
    }

    [Fact]
    public void Con_BOM_tambien_carga() =>
        Assert.Equal(3, CargadorDiorama.CargarContrato(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Original)).ToArray()).Version);
}
