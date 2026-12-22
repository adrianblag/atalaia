using System.Text.Json.Serialization;

namespace Atalaia.Diorama.Json;

// Lectura estricta y sin reflexión: campos desconocidos, claves repetidas y null donde no cabe son errores.
// Los campos que faltan los detecta antes FormaDelContrato, con mensajes en español (en demo.json, required).
[JsonSourceGenerationOptions(
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    AllowDuplicateProperties = false)]
[JsonSerializable(typeof(Contrato))]
[JsonSerializable(typeof(DatosDemo))]
internal sealed partial class ContextoJson : JsonSerializerContext
{
}
