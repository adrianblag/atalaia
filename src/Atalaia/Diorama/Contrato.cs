using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Atalaia.Diorama;

// Modelos de diorama.json (contrato v3, design/diorama/ESQUEMA.md). Inmutables y leídos con el contexto generado
// (Json/ContextoJson.cs). Cada propiedad lleva el nombre de su clave en [JsonPropertyName]: el nombre de C# es el
// del dominio, en español. Los opcionales del contrato son anulables; el resto, obligatorios (required).

/// <summary>diorama.json: la fuente única del pixel art, los colores, las medidas y el movimiento. Lo da <see cref="CargadorDiorama"/>, validado.</summary>
public sealed record Contrato
{
    [JsonPropertyName("version")] public required int Version { get; init; }
    [JsonPropertyName("pixel")] public required ReglaDelPixel Pixel { get; init; }
    [JsonPropertyName("palettes")] public required ImmutableDictionary<string, Paleta> Paletas { get; init; }
    [JsonPropertyName("sprites")] public required ImmutableDictionary<string, Sprite> Sprites { get; init; }
    [JsonPropertyName("poses")] public required ImmutableDictionary<string, Pose> Poses { get; init; }
    [JsonPropertyName("occupants")] public required ImmutableDictionary<string, Ocupante> Ocupantes { get; init; }
    [JsonPropertyName("rooms")] public required ImmutableDictionary<string, Habitacion> Habitaciones { get; init; }
    [JsonPropertyName("composition")] public required Composicion Composicion { get; init; }
    [JsonPropertyName("sky")] public required HorarioDelCielo HorarioCielo { get; init; }
    [JsonPropertyName("tray")] public required IconosDeBandeja Bandeja { get; init; }
    /// <summary>Por época (<c>navidad</c>), los gorros de Clawd y Arco en sus habitaciones (ESQUEMA §18).</summary>
    [JsonPropertyName("seasons")] public required ImmutableDictionary<string, EpocaConGorros> Epocas { get; init; }
    [JsonPropertyName("mascots")] public required LibreriaDeMascotas Mascotas { get; init; }
    [JsonPropertyName("glyphs")] public required ImmutableDictionary<string, Glifo> Glifos { get; init; }
    [JsonPropertyName("tokens")] public required Tokens Tokens { get; init; }

    /// <summary>
    /// Las habitaciones de un ocupante (<c>clawd</c> o <c>arco</c>), en orden ordinal. Una cuenta solo puede elegir
    /// estas, y si la suya ya no existe usa la primera (ESQUEMA §8).
    /// </summary>
    public ImmutableArray<string> HabitacionesDe(string ocupante) =>
        [.. Habitaciones.Where(h => h.Value.Ocupante == ocupante).Select(h => h.Key).Order(StringComparer.Ordinal)];
}

/// <summary><c>pixel</c>: la regla del píxel (ESQUEMA §3). La app la calcula con <see cref="EscalaPixel"/>; esto la deja escrita.</summary>
public sealed record ReglaDelPixel
{
    [JsonPropertyName("base")] public required int Base { get; init; }
    [JsonPropertyName("rounding")] public required string Redondeo { get; init; }
    [JsonPropertyName("table")] public required ImmutableArray<EscalaYP> Tabla { get; init; }
}

public sealed record EscalaYP
{
    [JsonPropertyName("scale")] public required double Escala { get; init; }
    [JsonPropertyName("p")] public required int P { get; init; }
}

/// <summary><c>sprites[id]</c>: una imagen fija (ESQUEMA §5).</summary>
public sealed record Sprite
{
    /// <summary>Id de la paleta.</summary>
    [JsonPropertyName("palette")] public required string Paleta { get; init; }

    /// <summary>Punto del sprite que cae donde se coloca: su esquina va a (x − ancla.X, y − ancla.Y).</summary>
    [JsonPropertyName("anchor")] public required Punto Ancla { get; init; }

    /// <summary>Filas de igual ancho; un carácter por píxel y el punto, transparente.</summary>
    [JsonPropertyName("rows")] public required ImmutableArray<string> Filas { get; init; }

    [JsonIgnore] public int Ancho => Filas.IsDefaultOrEmpty ? 0 : Filas[0].Length;
    [JsonIgnore] public int Alto => Filas.IsDefault ? 0 : Filas.Length;
}

/// <summary><c>poses[id]</c>: una animación (ESQUEMA §6).</summary>
public sealed record Pose
{
    /// <summary>Pasos de <see cref="Secuencia"/> por segundo (1-60).</summary>
    [JsonPropertyName("fps")] public required int Fps { get; init; }

    /// <summary>Índices de <see cref="Fotogramas"/> en orden de reproducción.</summary>
    [JsonPropertyName("seq")] public required ImmutableArray<int> Secuencia { get; init; }

    /// <summary>Índice dentro de <see cref="Secuencia"/> del paso que se ve sin movimiento.</summary>
    [JsonPropertyName("still")] public required int Quieto { get; init; }

    /// <summary>Si se reproduce una vez y el ocupante pasa a <see cref="Despues"/>; si no, en bucle.</summary>
    [JsonPropertyName("once")] public required bool UnaVez { get; init; }

    /// <summary><c>then</c>: el estado de hueco al que pasa una pose de una vez (solo en esas).</summary>
    [JsonPropertyName("then")] public EstadoOcupante? Despues { get; init; }

    [JsonPropertyName("box")] public required Tamano Caja { get; init; }

    /// <summary>Punto de la caja que cae donde se coloca la pose: su esquina va a (X − origen.X, Y − origen.Y).</summary>
    [JsonPropertyName("origin")] public required Punto Origen { get; init; }

    /// <summary>Fotogramas distintos; cada uno, sprites colocados en coordenadas de la caja y pintados en orden.</summary>
    [JsonPropertyName("frames")] public required ImmutableArray<ImmutableArray<SpriteColocado>> Fotogramas { get; init; }
}

/// <summary>Un sprite dentro de un fotograma: (x, y) es donde cae su ancla, en coordenadas de la caja.</summary>
public sealed record SpriteColocado
{
    [JsonPropertyName("sprite")] public required string Sprite { get; init; }
    [JsonPropertyName("x")] public required int X { get; init; }
    [JsonPropertyName("y")] public required int Y { get; init; }
}

/// <summary><c>occupants[id]</c>: quién vive en una habitación y cómo se ve en cada estado (ESQUEMA §7).</summary>
public sealed record Ocupante
{
    /// <summary>Su paleta: los sprites con ella son los que ilumina la pantalla (§9, luz).</summary>
    [JsonPropertyName("palette")] public required string Paleta { get; init; }

    [JsonPropertyName("states")] public required ImmutableDictionary<EstadoOcupante, ImmutableArray<Capa>> Estados { get; init; }
}

/// <summary>Una capa de ocupante, de durmiente o de ambiente: una pose colocada en (x, y).</summary>
public sealed record Capa
{
    [JsonPropertyName("z")] public required Plano Plano { get; init; }
    [JsonPropertyName("when")] public Condicion? Cuando { get; init; }
    [JsonPropertyName("pose")] public required string Pose { get; init; }
    [JsonPropertyName("x")] public required int X { get; init; }
    [JsonPropertyName("y")] public required int Y { get; init; }
}

/// <summary>
/// <c>when</c>: la capa o el parche solo se pinta si se cumplen todas las listas presentes (ESQUEMA §8).
/// Una lista presente tiene al menos un valor y siempre hay al menos una lista (lo comprueba la carga).
/// </summary>
public sealed record Condicion
{
    [JsonPropertyName("theme")] public ImmutableArray<Tema>? Temas { get; init; }
    [JsonPropertyName("sky")] public ImmutableArray<Cielo>? Cielos { get; init; }
    [JsonPropertyName("state")] public ImmutableArray<EstadoSala>? Estados { get; init; }

    public bool Cumple(Tema tema, Cielo cielo, EstadoSala estado) =>
        (Temas is not { } temas || temas.Contains(tema))
        && (Cielos is not { } cielos || cielos.Contains(cielo))
        && (Estados is not { } estados || estados.Contains(estado));
}
