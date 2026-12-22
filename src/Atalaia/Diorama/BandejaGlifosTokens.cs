using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Atalaia.Diorama;

/// <summary>
/// <c>tray</c>: los iconos de la bandeja (ESQUEMA §11). Cada píxel del icono es un píxel físico: no usan P.
/// (No se llama «Bandeja» para no chocar con el espacio de nombres del área de la bandeja.)
/// </summary>
public sealed record IconosDeBandeja
{
    /// <summary>Tamaños dibujados a mano: 16, 20, 24, 28 y 32.</summary>
    [JsonPropertyName("drawn")] public required ImmutableArray<int> Dibujados { get; init; }
    [JsonPropertyName("bars")] public required ImmutableArray<Barra> Barras { get; init; }

    /// <summary>El color de referencia de cada barra de Windows 11.</summary>
    [JsonPropertyName("barColors")] public required ImmutableDictionary<Barra, Rgb> ColoresBarra { get; init; }
    [JsonPropertyName("states")] public required ImmutableArray<EstadoIcono> Estados { get; init; }

    /// <summary>Estados que la app enseña según un ajuste (hoy, <c>terminado</c>, con <c>general.terminado</c>).</summary>
    [JsonPropertyName("optionalStates")] public required ImmutableArray<EstadoIcono> EstadosOpcionales { get; init; }

    /// <summary><c>icons[tamaño][barra][estado]</c> = id de pose (caja N × N, origin 0,0, en bucle).</summary>
    [JsonPropertyName("icons")] public required ImmutableDictionary<int, ImmutableDictionary<Barra, ImmutableDictionary<EstadoIcono, string>>> Iconos { get; init; }

    /// <summary>Tamaños que salen de otro ampliado (36, 40 y 48).</summary>
    [JsonPropertyName("derived")] public required ImmutableArray<TamanoDerivado> Derivados { get; init; }

    /// <summary>El id de la pose de un icono, o null si ese tamaño no está dibujado.</summary>
    public string? Pose(int tamano, Barra barra, EstadoIcono estado) =>
        Iconos.TryGetValue(tamano, out var porBarra) && porBarra.TryGetValue(barra, out var porEstado)
        && porEstado.TryGetValue(estado, out var pose) ? pose : null;
}

/// <summary>El icono de <see cref="Desde"/> ampliado <see cref="Escala"/> veces, con <see cref="Margen"/> píxeles transparentes por lado.</summary>
public sealed record TamanoDerivado
{
    [JsonPropertyName("size")] public required int Tamano { get; init; }
    [JsonPropertyName("from")] public required int Desde { get; init; }
    [JsonPropertyName("scale")] public required int Escala { get; init; }
    [JsonPropertyName("pad")] public required int Margen { get; init; }
}

/// <summary><c>glyphs[id]</c>: un glifo de interfaz, a P píxeles físicos por píxel (ESQUEMA §12).</summary>
public sealed record Glifo
{
    /// <summary>Monocromo: filas de <c>#</c> y <c>.</c>; el <c>#</c> toma el color del texto. Si no, lleva paleta.</summary>
    [JsonPropertyName("mono")] public required bool Mono { get; init; }
    [JsonPropertyName("palette")] public string? Paleta { get; init; }
    [JsonPropertyName("box")] public required Tamano Caja { get; init; }
    [JsonPropertyName("rows")] public required ImmutableArray<string> Filas { get; init; }
}

/// <summary><c>tokens</c>: colores, fuentes, medidas y movimiento del panel (ESQUEMA §13).</summary>
public sealed record Tokens
{
    [JsonPropertyName("colors")] public required ImmutableDictionary<string, ColorPar> Colores { get; init; }
    [JsonPropertyName("fonts")] public required ImmutableDictionary<string, Fuente> Fuentes { get; init; }

    /// <summary>Medidas en DIP a 100 %. A cada escala se redondean una a una (<see cref="EscalaPixel.Fisicos"/>).</summary>
    [JsonPropertyName("sizes")] public required ImmutableDictionary<string, double> Medidas { get; init; }

    /// <summary>Medidas del pixel art de la interfaz en unidades P: n = n × P píxeles físicos.</summary>
    [JsonPropertyName("pixels")] public required ImmutableDictionary<string, int> Pixeles { get; init; }
    [JsonPropertyName("motion")] public required ImmutableDictionary<string, Movimiento> Movimientos { get; init; }

    /// <summary>Pares que comprueba gen.js. La app no los usa al pintar: antes de usar un par nuevo, se añade al contrato.</summary>
    [JsonPropertyName("contrast")] public required ImmutableArray<ParContraste> Contraste { get; init; }
}

public sealed record Fuente
{
    /// <summary>Segoe UI Variable Text o Display.</summary>
    [JsonPropertyName("family")] public required string Familia { get; init; }
    [JsonPropertyName("fallback")] public required string Respaldo { get; init; }

    /// <summary>En DIP.</summary>
    [JsonPropertyName("size")] public required double Tamano { get; init; }

    /// <summary>Peso OpenType (400, 600, 700).</summary>
    [JsonPropertyName("weight")] public required int Peso { get; init; }

    /// <summary>Alto de línea en DIP (con LineStackingStrategy=BlockLineHeight).</summary>
    [JsonPropertyName("lineHeight")] public required double AltoLinea { get; init; }

    /// <summary>Cifras de ancho fijo (Typography.NumeralAlignment = Tabular).</summary>
    [JsonPropertyName("tabular")] public required bool Tabular { get; init; }
}

/// <summary><c>motion[id]</c>: lo que se mueve en la interfaz y no es una pose.</summary>
public sealed record Movimiento
{
    [JsonPropertyName("ms")] public required int Ms { get; init; }

    /// <summary>0 = continuo (KeySpline 0.25,0.1 0.25,1, el «ease» de CSS); n = en n saltos.</summary>
    [JsonPropertyName("steps")] public required int Pasos { get; init; }
    [JsonPropertyName("repeat")] public required int Repeticiones { get; init; }

    [JsonIgnore] public TimeSpan Duracion => TimeSpan.FromMilliseconds(Ms);
}

public sealed record ParContraste
{
    [JsonPropertyName("fg")] public required string Frente { get; init; }
    [JsonPropertyName("bg")] public required string Fondo { get; init; }
    [JsonPropertyName("min")] public required double Minimo { get; init; }
    [JsonPropertyName("kind")] public required TipoContraste Tipo { get; init; }
}
