using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Atalaia.Diorama;

/// <summary><c>rooms[id]</c>: decorado, huecos, luces, cielos y ambiente de una habitación de 56 × 36 (ESQUEMA §8).</summary>
public sealed record Habitacion
{
    /// <summary>Id del ocupante (<c>clawd</c> o <c>arco</c>): decide qué cuentas pueden elegirla.</summary>
    [JsonPropertyName("occupant")] public required string Ocupante { get; init; }
    [JsonPropertyName("size")] public required Tamano Tamano { get; init; }
    [JsonPropertyName("palette")] public required string Paleta { get; init; }

    /// <summary>La paleta en penumbra, para el estado <c>cerrada</c>.</summary>
    [JsonPropertyName("closedPalette")] public required string PaletaCerrada { get; init; }

    /// <summary>Parche completo de 56 × 36 en (0, 0), con el cielo de día ya pintado. Sin z ni when.</summary>
    [JsonPropertyName("back")] public required Parche Fondo { get; init; }
    [JsonPropertyName("windows")] public required ImmutableArray<VentanaDeHabitacion> Ventanas { get; init; }

    /// <summary>Con z (y when opcional), en orden de pintado.</summary>
    [JsonPropertyName("patches")] public required ImmutableArray<Parche> Parches { get; init; }
    [JsonPropertyName("slots")] public required ImmutableArray<Hueco> Huecos { get; init; }
    [JsonPropertyName("sleeper")] public required Durmiente Durmiente { get; init; }
    [JsonPropertyName("ambient")] public required ImmutableArray<Capa> Ambiente { get; init; }

    /// <summary>Esquina de arriba a la izquierda del cartel «+N».</summary>
    [JsonPropertyName("badge")] public required PosicionCartel Cartel { get; init; }
}

/// <summary>Filas de pixel art en (x, y) de la habitación, con su paleta. <c>z</c> y <c>when</c> solo en los que los llevan.</summary>
public sealed record Parche
{
    [JsonPropertyName("z")] public Plano? Plano { get; init; }
    [JsonPropertyName("when")] public Condicion? Cuando { get; init; }
    [JsonPropertyName("x")] public required int X { get; init; }
    [JsonPropertyName("y")] public required int Y { get; init; }
    [JsonPropertyName("rows")] public required ImmutableArray<string> Filas { get; init; }

    [JsonIgnore] public int Ancho => Filas.IsDefaultOrEmpty ? 0 : Filas[0].Length;
    [JsonIgnore] public int Alto => Filas.IsDefault ? 0 : Filas.Length;
}

/// <summary>Una ventana y el parche de su interior para cada cielo.</summary>
public sealed record VentanaDeHabitacion
{
    [JsonPropertyName("x")] public required int X { get; init; }
    [JsonPropertyName("y")] public required int Y { get; init; }
    [JsonPropertyName("w")] public required int Ancho { get; init; }
    [JsonPropertyName("h")] public required int Alto { get; init; }
    [JsonPropertyName("skies")] public required ImmutableDictionary<Cielo, Parche> Cielos { get; init; }
}

/// <summary>Un hueco: donde se coloca un ocupante despierto y sus luces.</summary>
public sealed record Hueco
{
    [JsonPropertyName("x")] public required int X { get; init; }
    [JsonPropertyName("y")] public required int Y { get; init; }

    /// <summary>Desde esta fila (de la habitación) el ocupante se pinta con la paleta iluminada de su luz.</summary>
    [JsonPropertyName("litFromY")] public required int IluminadoDesdeY { get; init; }
    [JsonPropertyName("lights")] public required ImmutableDictionary<Luz, LuzDeHueco> Luces { get; init; }
}

/// <summary>Una luz de un hueco: con qué paleta se ilumina el ocupante y qué parches pinta (halos y portátiles).</summary>
public sealed record LuzDeHueco
{
    /// <summary><c>lit</c>: id del ocupante → id de la paleta iluminada. Vacío si no ilumina.</summary>
    [JsonPropertyName("lit")] public required ImmutableDictionary<string, string> Iluminacion { get; init; }
    [JsonPropertyName("patches")] public required ImmutableArray<Parche> Parches { get; init; }
}

/// <summary>Dónde duerme el ocupante. Sus capas, si las hay, sustituyen a las de <c>durmiendo</c>.</summary>
public sealed record Durmiente
{
    [JsonPropertyName("x")] public required int X { get; init; }
    [JsonPropertyName("y")] public required int Y { get; init; }
    [JsonPropertyName("layers")] public required ImmutableArray<Capa> Capas { get; init; }
}

public sealed record PosicionCartel
{
    [JsonPropertyName("x")] public required int X { get; init; }
    [JsonPropertyName("y")] public required int Y { get; init; }
}

/// <summary><c>composition</c>: la regla que junta habitación, estado y ocupantes (ESQUEMA §9; la aplica el motor).</summary>
public sealed record Composicion
{
    [JsonPropertyName("roomStates")] public required ImmutableArray<EstadoSala> EstadosSala { get; init; }
    [JsonPropertyName("slotStates")] public required ImmutableArray<EstadoOcupante> EstadosHueco { get; init; }

    /// <summary>De más a menos: quién se ve cuando hay más sesiones que huecos.</summary>
    [JsonPropertyName("priority")] public required ImmutableArray<EstadoOcupante> Prioridad { get; init; }
    [JsonPropertyName("maxVisible")] public required int MaxVisibles { get; init; }
    [JsonPropertyName("lights")] public required ImmutableArray<Luz> Luces { get; init; }
    [JsonPropertyName("lightBySlotState")] public required ImmutableDictionary<EstadoOcupante, Luz> LuzPorEstado { get; init; }
    [JsonPropertyName("lightEmptySlot")] public required Luz LuzHuecoVacio { get; init; }
    [JsonPropertyName("lightClosed")] public required Luz LuzCerrada { get; init; }
    [JsonPropertyName("lightAsleep")] public required Luz LuzDurmiendo { get; init; }
    [JsonPropertyName("lightAtLimit")] public required Luz LuzLimite { get; init; }
    [JsonPropertyName("badge")] public required ReglaCartel Cartel { get; init; }
}

/// <summary>Los sprites del cartel «+N» y dónde van el «+» y la cifra dentro de la tabla.</summary>
public sealed record ReglaCartel
{
    [JsonPropertyName("board")] public required string Tabla { get; init; }
    [JsonPropertyName("plus")] public required string Mas { get; init; }

    /// <summary>Los sprites de las cifras 0 a 9.</summary>
    [JsonPropertyName("digits")] public required ImmutableArray<string> Cifras { get; init; }
    [JsonPropertyName("plusAt")] public required Punto PosicionMas { get; init; }
    [JsonPropertyName("digitAt")] public required Punto PosicionCifra { get; init; }

    /// <summary>El mayor N que se escribe.</summary>
    [JsonPropertyName("max")] public required int Maximo { get; init; }
}

/// <summary><c>sky</c>: el horario del cielo (ESQUEMA §10; lo calcula el motor).</summary>
public sealed record HorarioDelCielo
{
    [JsonPropertyName("names")] public required ImmutableArray<Cielo> Nombres { get; init; }
    [JsonPropertyName("dawn")] public required Margenes Alba { get; init; }
    [JsonPropertyName("dusk")] public required Margenes Ocaso { get; init; }

    /// <summary>Salida y puesta del sol del día 15 de cada mes (0 = enero) en Madrid, en hora estándar (CET).</summary>
    [JsonPropertyName("months")] public required ImmutableArray<SolDelMes> Meses { get; init; }
}

/// <summary>Minutos antes y después de la salida (o la puesta) del sol.</summary>
public sealed record Margenes
{
    [JsonPropertyName("before")] public required int Antes { get; init; }
    [JsonPropertyName("after")] public required int Despues { get; init; }
}

public sealed record SolDelMes
{
    [JsonPropertyName("sunrise"), JsonConverter(typeof(Json.ConvertidorHoraMinuto))] public required TimeOnly Salida { get; init; }
    [JsonPropertyName("sunset"), JsonConverter(typeof(Json.ConvertidorHoraMinuto))] public required TimeOnly Puesta { get; init; }
}
