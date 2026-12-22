using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Atalaia.Estado;

namespace Atalaia.Historial;

/// <summary>Qué ha pasado.</summary>
public enum TipoDeApunte
{
    /// <summary>Ha empezado una sesión.</summary>
    Empieza,

    /// <summary>Una sesión te espera.</summary>
    Espera,

    /// <summary>Has respondido a la que te esperaba.</summary>
    Respondida,

    /// <summary>Una sesión ha terminado lo que hacía.</summary>
    Terminada,

    /// <summary>Una sesión que te esperaba ha quedado libre.</summary>
    Libre,

    /// <summary>La cuenta ha llegado al límite.</summary>
    Limite,

    /// <summary>El uso de una ventana ha pasado del 75 % o del 90 %.</summary>
    Uso,

    /// <summary>Se ha reiniciado una ventana de uso.</summary>
    Reinicio,

    /// <summary>La app se ha quedado en segundo plano.</summary>
    SegundoPlano,

    /// <summary>La app se ha cerrado.</summary>
    Cerrada,
}

/// <summary>Cuál de las dos ventanas de uso.</summary>
public enum SerieDeUso
{
    /// <summary>La de 5 h.</summary>
    Corta,

    /// <summary>La semanal.</summary>
    Semana,
}

/// <summary>
/// Un renglón de la bitácora. Guarda datos, no frases: el texto lo escribe quien lo enseña. Nunca lleva nada de lo que
/// se dice en una conversación, solo el título de la sesión.
/// </summary>
/// <param name="Cuenta">El id de la cuenta.</param>
public sealed record Apunte(DateTimeOffset Instante, string Cuenta, TipoDeApunte Tipo)
{
    /// <summary>El id de la sesión, si es de una sesión.</summary>
    public string? Sesion { get; init; }

    /// <summary>Su título.</summary>
    public string? Titulo { get; init; }

    /// <summary>Qué pide (<see cref="TipoDeApunte.Espera"/>).</summary>
    public Peticion? Pide { get; init; }

    /// <summary>La ventana de uso (<see cref="TipoDeApunte.Uso"/>, <see cref="TipoDeApunte.Reinicio"/> y, si se sabe, <see cref="TipoDeApunte.Limite"/>).</summary>
    public SerieDeUso? Ventana { get; init; }

    /// <summary>De qué porcentaje ha pasado (<see cref="TipoDeApunte.Uso"/>).</summary>
    public int? Porcentaje { get; init; }

    /// <summary>Hasta cuándo (<see cref="TipoDeApunte.Limite"/>).</summary>
    public DateTimeOffset? Hasta { get; init; }
}

/// <summary>
/// Un apunte como va en <c>bitacora.jsonl</c>, uno por línea:
/// <c>{"t":1798288860000,"c":"trabajo2","e":"espera","s":"33360-13…","n":"Página de reservas","p":"permiso"}</c>.
/// </summary>
internal sealed class LineaDeBitacora
{
    private static readonly string[] Tipos = ["empieza", "espera", "respondida", "terminado", "libre", "limite", "uso", "reinicio", "segundo", "cerrada"];

    [JsonPropertyName("t")] public long Instante { get; set; }

    [JsonPropertyName("c")] public string? Cuenta { get; set; }

    [JsonPropertyName("e")] public string? Tipo { get; set; }

    [JsonPropertyName("s")] public string? Sesion { get; set; }

    [JsonPropertyName("n")] public string? Titulo { get; set; }

    [JsonPropertyName("p")] public string? Pide { get; set; }

    [JsonPropertyName("v")] public string? Ventana { get; set; }

    [JsonPropertyName("u")] public int? Porcentaje { get; set; }

    [JsonPropertyName("h")] public long? Hasta { get; set; }

    public static byte[] Escribir(Apunte a) => JsonSerializer.SerializeToUtf8Bytes(new LineaDeBitacora
    {
        Instante = a.Instante.ToUnixTimeMilliseconds(),
        Cuenta = a.Cuenta,
        Tipo = Tipos[(int)a.Tipo],
        Sesion = a.Sesion,
        Titulo = a.Titulo,
        Pide = a.Pide switch { Peticion.Permiso => "permiso", Peticion.Pregunta => "pregunta", _ => null },
        Ventana = a.Ventana switch { SerieDeUso.Corta => "5h", SerieDeUso.Semana => "semana", _ => null },
        Porcentaje = a.Porcentaje,
        Hasta = a.Hasta?.ToUnixTimeMilliseconds(),
    }, ContextoJsonHistorial.Compacto.LineaDeBitacora);

    /// <summary>El apunte de una línea, o null si no vale (cortada, de otra versión o tocada a mano).</summary>
    public static Apunte? Leer(ReadOnlySpan<byte> linea)
    {
        try
        {
            if (JsonSerializer.Deserialize(linea, ContextoJsonHistorial.Compacto.LineaDeBitacora) is not { Cuenta: { Length: > 0 } cuenta } l) return null;
            var tipo = Array.IndexOf(Tipos, l.Tipo);
            if (tipo < 0) return null;
            return new Apunte(DateTimeOffset.FromUnixTimeMilliseconds(l.Instante), cuenta, (TipoDeApunte)tipo)
            {
                Sesion = l.Sesion,
                Titulo = l.Titulo,
                Pide = l.Pide switch { "permiso" => Peticion.Permiso, "pregunta" => Peticion.Pregunta, _ => null },
                Ventana = l.Ventana switch { "5h" => SerieDeUso.Corta, "semana" => SerieDeUso.Semana, _ => null },
                Porcentaje = l.Porcentaje,
                Hasta = l.Hasta is long h ? DateTimeOffset.FromUnixTimeMilliseconds(h) : null,
            };
        }
        catch (Exception ex) when (ex is JsonException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip)]
[JsonSerializable(typeof(LineaDeBitacora))]
[JsonSerializable(typeof(ArchivoDeUso))]
internal sealed partial class ContextoJsonHistorial : JsonSerializerContext
{
    /// <summary>En una línea y con las tildes tal cual: no va nunca dentro de una página.</summary>
    public static ContextoJsonHistorial Compacto { get; } = new(new JsonSerializerOptions
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });
}
