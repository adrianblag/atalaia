using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Atalaia.Diorama.Json;
using Atalaia.Estado;

namespace Atalaia.Diorama;

// Modelos de demo.json: los datos ficticios del boceto (src/demo.js) para --demo. No son del contrato: son la forma
// cruda del archivo, que FuenteDemo (Estado/) pasa al modelo de estado. Las claves ya están en español (camelCase);
// los valores cerrados son los enums de Estado/.

/// <summary>demo.json: escenarios de cuentas ficticias (<c>normal</c>, <c>limite</c>, <c>cerrado</c>…).</summary>
public sealed record DatosDemo
{
    /// <summary>Los escenarios que se ofrecen, con su nombre (<c>errores</c> existe pero no se ofrece).</summary>
    [JsonPropertyName("nombres")] public required ImmutableArray<NombreEscenario> Nombres { get; init; }
    [JsonPropertyName("escenarios")] public required ImmutableDictionary<string, ImmutableArray<CuentaDemo>> Escenarios { get; init; }

    public const string EscenarioNormal = "normal";

    /// <summary>Las cuentas de un escenario; si no existe, las de <c>normal</c> (como el boceto con un ?escenario= desconocido).</summary>
    public ImmutableArray<CuentaDemo> Escenario(string id) =>
        Escenarios.TryGetValue(id, out var cuentas) ? cuentas : Escenarios[EscenarioNormal];
}

[JsonConverter(typeof(ConvertidorNombreEscenario))]
public readonly record struct NombreEscenario(string Id, string Nombre);

/// <summary>Una cuenta ficticia: la forma de <c>Panel.cuentas()</c> en el boceto (cabecera de <c>pagina/20-panel.js</c>).</summary>
public sealed record CuentaDemo
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("nombre")] public required string Nombre { get; init; }
    [JsonPropertyName("plan")] public required string Plan { get; init; }
    [JsonPropertyName("app")] public required AppDeCuenta App { get; init; }

    /// <summary>Id de la habitación (una de las del ocupante de su app).</summary>
    [JsonPropertyName("sala")] public required string Sala { get; init; }

    /// <summary>Texto del botón de abrir.</summary>
    [JsonPropertyName("abrir")] public required string Abrir { get; init; }
    [JsonPropertyName("estadoApp")] public required EstadoApp EstadoApp { get; init; }

    /// <summary>Si la cuenta está en el límite: hasta cuándo.</summary>
    [JsonPropertyName("limite")] public ReinicioDemo? Limite { get; init; }
    [JsonPropertyName("sesiones")] public required ImmutableArray<SesionDemo> Sesiones { get; init; }
    [JsonPropertyName("uso")] public required ImmutableArray<UsoDemo> Uso { get; init; }
    [JsonPropertyName("notaUso")] public string? NotaUso { get; init; }
    [JsonPropertyName("error")] public ErrorDemo? Error { get; init; }

    /// <summary>Si la cuenta lleva el botón «Abrir Gemini» (solo Google AI Pro). Si está, vale true.</summary>
    [JsonPropertyName("gemini")] public bool? Gemini { get; init; }
}

public sealed record SesionDemo
{
    [JsonPropertyName("titulo")] public required string Titulo { get; init; }

    [JsonPropertyName("estado")] public required EstadoSesion Estado { get; init; }

    /// <summary>Minutos desde que entró en ese estado.</summary>
    [JsonPropertyName("hace")] public required int Hace { get; init; }

    /// <summary>Qué pide una sesión que te espera.</summary>
    [JsonPropertyName("pide")] public Peticion? Pide { get; init; }
}

public sealed record UsoDemo
{
    [JsonPropertyName("etiqueta")] public required string Etiqueta { get; init; }

    /// <summary>Porcentaje de 0 a 100, o null si no se sabe.</summary>
    [JsonPropertyName("v")] public required int? Valor { get; init; }
    [JsonPropertyName("reinicio")] public ReinicioDemo? Reinicio { get; init; }

    /// <summary>Ventana de uso sin empezar (va con v = null y sin reinicio).</summary>
    [JsonPropertyName("sinEmpezar")] public bool? SinEmpezar { get; init; }
}

/// <summary>Un instante de reinicio (o de fin del límite), corto para la tarjeta y exacto para el tooltip.</summary>
public sealed record ReinicioDemo
{
    [JsonPropertyName("corto")] public required string Corto { get; init; }
    [JsonPropertyName("exacto")] public required string Exacto { get; init; }
}

public sealed record ErrorDemo
{
    [JsonPropertyName("tipo")] public required TipoErrorUso Tipo { get; init; }
    [JsonPropertyName("texto")] public required string Texto { get; init; }
    [JsonPropertyName("motivo")] public required string Motivo { get; init; }
}
