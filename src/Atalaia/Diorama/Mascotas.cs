using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Atalaia.Diorama.Json;

namespace Atalaia.Diorama;

// Las mascotas del contrato (ESQUEMA §17) y los gorros de la época en las habitaciones (§18). Lo que se hace con ellas
// (poses, miniatura, iconos y el personaje a medida) está en Mascotas/Taller.cs. Lo opcional que no está en el JSON llega
// como default (el lector generado lo pone todo): de ahí los «init» que lo dejan vacío.

/// <summary><c>mascots</c>: quién puede hacer la guardia. Las casas no cambian: las de Claude son de Clawd y las de Antigravity, de Arco.</summary>
public sealed record LibreriaDeMascotas
{
    /// <summary>La oficial: la que sale sin elegir nada.</summary>
    [JsonPropertyName("default")] public required string DeSerie { get; init; }

    /// <summary>Las que se ofrecen, por orden: figuras y personajes de serie (<see cref="Creador.DeSerie"/>).</summary>
    [JsonPropertyName("order")] public required ImmutableArray<string> Orden { get; init; }

    /// <summary>La paleta de los gorros, común a todas.</summary>
    [JsonPropertyName("hat")] public required string PaletaDelGorro { get; init; }
    [JsonPropertyName("figures")] public required ImmutableDictionary<string, Figura> Figuras { get; init; }
    [JsonPropertyName("builder")] public required Creador Creador { get; init; }
}

/// <summary>
/// Un trozo de dibujo que se pone sobre otro, con su esquina en (x, y) del dibujo base (puede salirse de él): una letra
/// pinta, el punto borra y el espacio deja lo que había.
/// </summary>
public sealed record Trozo
{
    [JsonPropertyName("x")] public required int X { get; init; }
    [JsonPropertyName("y")] public required int Y { get; init; }
    [JsonPropertyName("rows")] public required ImmutableArray<string> Filas { get; init; }
}

/// <summary>Lo común a una figura y a sus dibujos pequeños: filas sin contorno (lo pone el taller) y sus cambios.</summary>
public record DibujoDeMascota
{
    [JsonPropertyName("rows")] public required ImmutableArray<string> Filas { get; init; }

    /// <summary>Lo de detrás: solo donde no hay nada.</summary>
    [JsonPropertyName("behind")] public ImmutableArray<Trozo> Detras { get; init => field = value.IsDefault ? [] : value; } = [];

    /// <summary>Lo que lleva en la cabeza: cede el sitio al gorro de la época.</summary>
    [JsonPropertyName("over")] public ImmutableArray<Trozo> Encima { get; init => field = value.IsDefault ? [] : value; } = [];

    /// <summary>Lo de delante de la cara.</summary>
    [JsonPropertyName("front")] public ImmutableArray<Trozo> Delante { get; init => field = value.IsDefault ? [] : value; } = [];
    [JsonPropertyName("eyes")] public required Ojos Ojos { get; init; }

    /// <summary>El gorro de cada época.</summary>
    [JsonPropertyName("hats")] public required ImmutableDictionary<string, ImmutableArray<Trozo>> Gorros { get; init; }

    /// <summary>Letra → letra: lo que se apaga cuando duerme (la luz del faro).</summary>
    [JsonPropertyName("off")] public ImmutableDictionary<string, string> Apaga { get; init => field = value ?? ImmutableDictionary<string, string>.Empty; } = ImmutableDictionary<string, string>.Empty;

    /// <summary>Sus gestos en el icono de la bandeja, por la variante del dibujo de Clawd a la que sustituyen; sin ellos, cabecea.</summary>
    [JsonPropertyName("moves")] public ImmutableDictionary<string, ImmutableArray<Trozo>>? Gestos { get; init; }
}

public sealed record Ojos
{
    [JsonPropertyName("closed")] public required ImmutableArray<Trozo> Cerrados { get; init; }
    [JsonPropertyName("tired")] public required ImmutableArray<Trozo> Cansados { get; init; }
    [JsonPropertyName("happy")] public required ImmutableArray<Trozo> Felices { get; init; }
}

public sealed record Brazos
{
    [JsonPropertyName("half")] public required ImmutableArray<Trozo> Medio { get; init; }
    [JsonPropertyName("up")] public required ImmutableArray<Trozo> Arriba { get; init; }
}

/// <summary><c>mascots.figures[id]</c>: una mascota dibujada a mano, o el cuerpo del personaje a medida.</summary>
public sealed record Figura : DibujoDeMascota
{
    /// <summary>Su paleta; no la lleva el cuerpo del personaje a medida, que saca los colores de la elección.</summary>
    [JsonPropertyName("palette")] public string? Paleta { get; init; }

    /// <summary>La fila que se quita al encogerse.</summary>
    [JsonPropertyName("waist")] public required int Talle { get; init; }

    /// <summary>Por dónde sale el catalejo mirando a la derecha, desde los pies.</summary>
    [JsonPropertyName("spyglass")] public required Punto Catalejo { get; init; }
    [JsonPropertyName("arms")] public required Brazos Brazos { get; init; }

    /// <summary>Las poses que tienen su propio dibujo.</summary>
    [JsonPropertyName("drawn")] public ImmutableDictionary<string, PoseDibujada> Propias { get; init => field = value ?? ImmutableDictionary<string, PoseDibujada>.Empty; } = ImmutableDictionary<string, PoseDibujada>.Empty;

    /// <summary>Un retoque solo para el icono de la bandeja.</summary>
    [JsonPropertyName("icon")] public ImmutableArray<Trozo> EnIcono { get; init => field = value.IsDefault ? [] : value; } = [];

    /// <summary>La de la cabecera del panel y los iconos de 16 y 32 píxeles.</summary>
    [JsonPropertyName("mini")] public required DibujoDeMascota Mini { get; init; }

    /// <summary>Tamaño del icono → su propio dibujo (los de Clawd).</summary>
    [JsonPropertyName("sizes")] public ImmutableDictionary<int, DibujoDeMascota> Tallas { get; init => field = value ?? ImmutableDictionary<int, DibujoDeMascota>.Empty; } = ImmutableDictionary<int, DibujoDeMascota>.Empty;
}

public sealed record PoseDibujada
{
    /// <summary>Cuántas filas baja la cabeza respecto al dibujo base: las que baja el gorro.</summary>
    [JsonPropertyName("drop")] public required int Baja { get; init; }
    [JsonPropertyName("rows")] public required ImmutableArray<string> Filas { get; init; }
}

/// <summary><c>mascots.builder</c>: las piezas del personaje a medida.</summary>
public sealed record Creador
{
    /// <summary>Los colores fijos, por letra.</summary>
    [JsonPropertyName("inks")] public required ImmutableDictionary<string, Rgb> Tintas { get; init; }

    /// <summary>Gama (<c>skin</c>, <c>hair</c>, <c>hat</c>, <c>top</c>, <c>bottom</c>, <c>extra</c>) → las letras que tiñe.</summary>
    [JsonPropertyName("ramps")] public required ImmutableDictionary<string, string> Gamas { get; init; }

    /// <summary>Gama → color → sus tonos, uno por letra de la gama.</summary>
    [JsonPropertyName("colors")] public required ImmutableDictionary<string, ImmutableDictionary<string, ImmutableArray<Rgb>>> Colores { get; init; }

    /// <summary>Gama → sus colores, en el orden en que se ofrecen.</summary>
    [JsonPropertyName("colorOrder")] public required ImmutableDictionary<string, ImmutableArray<string>> OrdenDeColores { get; init; }

    /// <summary>Los apartados en el orden en que se ponen sus piezas.</summary>
    [JsonPropertyName("layers")] public required ImmutableArray<string> Capas { get; init; }
    [JsonPropertyName("slots")] public required ImmutableDictionary<string, Apartado> Apartados { get; init; }
    [JsonPropertyName("body")] public required Figura Cuerpo { get; init; }

    /// <summary>Personajes ya hechos; <see cref="Inicio"/> es con el que empieza el creador.</summary>
    [JsonPropertyName("presets")] public required ImmutableDictionary<string, Personaje> DeSerie { get; init; }

    /// <summary>El id del personaje con el que empieza el creador.</summary>
    public const string Inicio = "inicio";

    /// <summary>El mismo personaje con piezas y colores que existen: lo que falte o ya no esté, por lo primero de su apartado.</summary>
    public Personaje Ajustar(Personaje p)
    {
        foreach (var (id, a) in Apartados)
            if (!a.Opciones.ContainsKey(p.De(id))) p = p.Con(id, a.Orden[0]);
        foreach (var (id, colores) in Colores)
            if (!colores.ContainsKey(p.ColorDe(id))) p = p.ConColor(id, OrdenDeColores[id][0]);
        return p;
    }
}

public sealed record Apartado
{
    [JsonPropertyName("order")] public required ImmutableArray<string> Orden { get; init; }
    [JsonPropertyName("options")] public required ImmutableDictionary<string, Pieza> Opciones { get; init; }
}

/// <summary>Los trozos de una pieza: los que cambian el cuerpo, los de detrás, los de encima y los de delante.</summary>
public record TrozosDePieza
{
    [JsonPropertyName("body")] public ImmutableArray<Trozo> Cuerpo { get; init => field = value.IsDefault ? [] : value; } = [];
    [JsonPropertyName("behind")] public ImmutableArray<Trozo> Detras { get; init => field = value.IsDefault ? [] : value; } = [];
    [JsonPropertyName("crown")] public ImmutableArray<Trozo> Encima { get; init => field = value.IsDefault ? [] : value; } = [];
    [JsonPropertyName("front")] public ImmutableArray<Trozo> Delante { get; init => field = value.IsDefault ? [] : value; } = [];
}

public sealed record Pieza : TrozosDePieza
{
    /// <summary>En los sombreros, cuánto pelo se ve.</summary>
    [JsonPropertyName("shows")] public PeloVisible? Pelo { get; init; }

    /// <summary>En la ropa, de qué color es cada letra de las mangas.</summary>
    [JsonPropertyName("sleeves")] public ImmutableDictionary<string, string> Mangas { get; init => field = value ?? ImmutableDictionary<string, string>.Empty; } = ImmutableDictionary<string, string>.Empty;
    [JsonPropertyName("mini")] public required TrozosDePieza Mini { get; init; }
}

/// <summary>Cuánto pelo deja ver un sombrero: <c>all</c>, <c>sides</c> (lo de los lados) o <c>none</c>.</summary>
[JsonConverter(typeof(ConvertidorPeloVisible))]
public enum PeloVisible { Todo, Lados, Nada }

/// <summary>
/// El personaje a medida: la pieza elegida en cada apartado y el color de cada gama. Con estos nombres está en el contrato
/// (los de serie) y en los ajustes (el de cada uno).
/// </summary>
public sealed record Personaje
{
    [JsonPropertyName("skin")] public required string Piel { get; init; }
    [JsonPropertyName("hair")] public required string Pelo { get; init; }
    [JsonPropertyName("hairColor")] public required string ColorDelPelo { get; init; }
    [JsonPropertyName("face")] public required string Cara { get; init; }
    [JsonPropertyName("beard")] public required string Barba { get; init; }
    [JsonPropertyName("glasses")] public required string Gafas { get; init; }
    [JsonPropertyName("hat")] public required string Sombrero { get; init; }
    [JsonPropertyName("hatColor")] public required string ColorDelSombrero { get; init; }
    [JsonPropertyName("top")] public required string Ropa { get; init; }
    [JsonPropertyName("topColor")] public required string ColorDeLaRopa { get; init; }
    [JsonPropertyName("bottom")] public required string Abajo { get; init; }
    [JsonPropertyName("bottomColor")] public required string ColorDeAbajo { get; init; }
    [JsonPropertyName("extra")] public required string Accesorio { get; init; }
    [JsonPropertyName("extraColor")] public required string ColorDelAccesorio { get; init; }

    /// <summary>Los apartados y las gamas que entiende la app, con los nombres del contrato.</summary>
    public static ImmutableArray<string> Apartados { get; } = ["hair", "face", "beard", "glasses", "hat", "top", "bottom", "extra"];
    public static ImmutableArray<string> Gamas { get; } = ["skin", "hair", "hat", "top", "bottom", "extra"];

    /// <summary>Sin nada elegido: para rellenarlo y pasarlo por <see cref="Creador.Ajustar"/>.</summary>
    public static Personaje Vacio { get; } = new()
    {
        Piel = "", Pelo = "", ColorDelPelo = "", Cara = "", Barba = "", Gafas = "", Sombrero = "", ColorDelSombrero = "",
        Ropa = "", ColorDeLaRopa = "", Abajo = "", ColorDeAbajo = "", Accesorio = "", ColorDelAccesorio = "",
    };

    /// <summary>La pieza de un apartado (<c>hair</c>, <c>face</c>, <c>beard</c>, <c>glasses</c>, <c>hat</c>, <c>top</c>, <c>bottom</c>, <c>extra</c>).</summary>
    public string De(string apartado) => apartado switch
    {
        "hair" => Pelo, "face" => Cara, "beard" => Barba, "glasses" => Gafas,
        "hat" => Sombrero, "top" => Ropa, "bottom" => Abajo, "extra" => Accesorio,
        _ => throw new ArgumentException($"No hay ningún apartado «{apartado}»", nameof(apartado)),
    };

    public Personaje Con(string apartado, string pieza) => apartado switch
    {
        "hair" => this with { Pelo = pieza }, "face" => this with { Cara = pieza }, "beard" => this with { Barba = pieza }, "glasses" => this with { Gafas = pieza },
        "hat" => this with { Sombrero = pieza }, "top" => this with { Ropa = pieza }, "bottom" => this with { Abajo = pieza }, "extra" => this with { Accesorio = pieza },
        _ => throw new ArgumentException($"No hay ningún apartado «{apartado}»", nameof(apartado)),
    };

    /// <summary>El color de una gama (<c>skin</c>, <c>hair</c>, <c>hat</c>, <c>top</c>, <c>bottom</c>, <c>extra</c>).</summary>
    public string ColorDe(string gama) => gama switch
    {
        "skin" => Piel, "hair" => ColorDelPelo, "hat" => ColorDelSombrero, "top" => ColorDeLaRopa, "bottom" => ColorDeAbajo, "extra" => ColorDelAccesorio,
        _ => throw new ArgumentException($"No hay ninguna gama «{gama}»", nameof(gama)),
    };

    public Personaje ConColor(string gama, string color) => gama switch
    {
        "skin" => this with { Piel = color }, "hair" => this with { ColorDelPelo = color }, "hat" => this with { ColorDelSombrero = color },
        "top" => this with { ColorDeLaRopa = color }, "bottom" => this with { ColorDeAbajo = color }, "extra" => this with { ColorDelAccesorio = color },
        _ => throw new ArgumentException($"No hay ninguna gama «{gama}»", nameof(gama)),
    };
}

/// <summary><c>seasons[id]</c>: sprite de Clawd o de Arco → el gorro que se pinta encima (ESQUEMA §18).</summary>
public sealed record EpocaConGorros
{
    [JsonPropertyName("hats")] public required ImmutableDictionary<string, GorroDeSprite> Gorros { get; init; }
}

/// <summary>Un gorro: su sprite y dónde cae su ancla, respecto al ancla del que lo lleva.</summary>
public sealed record GorroDeSprite
{
    [JsonPropertyName("sprite")] public required string Sprite { get; init; }
    [JsonPropertyName("x")] public required int X { get; init; }
    [JsonPropertyName("y")] public required int Y { get; init; }
}
