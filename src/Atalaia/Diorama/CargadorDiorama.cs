using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Atalaia.Diorama.Json;
using Atalaia.Estado;

namespace Atalaia.Diorama;

/// <summary>
/// Carga y valida <c>diorama.json</c> y <c>demo.json</c>, incrustados en el ensamblado desde <c>design/diorama/</c>.
/// Si algo no vale, lanza <see cref="ContratoNoValidoException"/> con todos los errores: la app falla al arrancar.
/// </summary>
public static class CargadorDiorama
{
    public const string RecursoContrato = "Atalaia.Diorama.diorama.json";
    public const string RecursoDemo = "Atalaia.Diorama.demo.json";

    private static readonly JsonDocumentOptions OpcionesDocumento = new() { CommentHandling = JsonCommentHandling.Disallow, MaxDepth = 64 };

    /// <summary>El contrato incrustado, validado. Tarda unos milisegundos: se carga una vez, al arrancar.</summary>
    public static Contrato CargarContrato() => CargarContrato(LeerRecurso(RecursoContrato));

    public static Contrato CargarContrato(ReadOnlyMemory<byte> utf8)
    {
        const string archivo = "diorama.json";
        utf8 = SinBom(utf8);
        var errores = new List<string>();
        try
        {
            using (var documento = JsonDocument.Parse(utf8, OpcionesDocumento))
                FormaDelContrato.Comprobar(documento.RootElement, errores);
        }
        catch (JsonException ex)
        {
            throw new ContratoNoValidoException(archivo, [$"JSON mal formado: {Describir(ex)}"]);
        }
        if (errores.Count > 0) throw new ContratoNoValidoException(archivo, errores);

        var contrato = Deserializar(utf8, ContextoJson.Default.Contrato, archivo);
        errores.AddRange(ValidadorContrato.Validar(contrato));
        if (errores.Count > 0) throw new ContratoNoValidoException(archivo, errores);
        return contrato;
    }

    /// <summary>Los datos ficticios incrustados (para <c>--demo</c>), validados contra el contrato.</summary>
    public static DatosDemo CargarDemo(Contrato contrato) => CargarDemo(LeerRecurso(RecursoDemo), contrato);

    public static DatosDemo CargarDemo(ReadOnlyMemory<byte> utf8, Contrato contrato)
    {
        const string archivo = "demo.json";
        var demo = Deserializar(SinBom(utf8), ContextoJson.Default.DatosDemo, archivo);
        var errores = ValidadorDemo.Validar(demo, contrato);
        if (errores.Count > 0) throw new ContratoNoValidoException(archivo, errores);
        return demo;
    }

    internal static byte[] LeerRecurso(string nombre)
    {
        using var flujo = typeof(CargadorDiorama).Assembly.GetManifestResourceStream(nombre)
            ?? throw new InvalidOperationException($"Falta el recurso incrustado {nombre} (ver Atalaia.csproj)");
        using var copia = new MemoryStream((int)flujo.Length);
        flujo.CopyTo(copia);
        return copia.ToArray();
    }

    private static T Deserializar<T>(ReadOnlyMemory<byte> utf8, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> tipo, string archivo)
    {
        try
        {
            return JsonSerializer.Deserialize(utf8.Span, tipo) ?? throw new ContratoNoValidoException(archivo, ["El JSON está vacío (null)"]);
        }
        catch (JsonException ex)
        {
            throw new ContratoNoValidoException(archivo, [Describir(ex)]);
        }
    }

    // Los convertidores propios dan el mensaje sin la ruta; System.Text.Json solo se la pone a los suyos.
    private static string Describir(JsonException ex)
    {
        var mensaje = ex.Message;
        if (ex.Path is { } ruta && !mensaje.Contains("Path:", StringComparison.Ordinal))
            mensaje += ex.LineNumber is { } linea ? $" (en {ruta}, línea {linea + 1})" : $" (en {ruta})";
        return mensaje;
    }

    private static ReadOnlyMemory<byte> SinBom(ReadOnlyMemory<byte> utf8) =>
        utf8.Span.StartsWith(Encoding.UTF8.Preamble) ? utf8[Encoding.UTF8.Preamble.Length..] : utf8;
}

/// <summary>El contrato (o los datos de prueba) no se puede usar: lleva todos los errores encontrados.</summary>
public sealed class ContratoNoValidoException(string archivo, IReadOnlyList<string> errores) : Exception(Formatear(archivo, errores))
{
    private const int MaximoEnMensaje = 25;

    public string Archivo { get; } = archivo;

    public IReadOnlyList<string> Errores { get; } = errores;

    private static string Formatear(string archivo, IReadOnlyList<string> errores)
    {
        var sb = new StringBuilder($"{archivo} no es válido ({errores.Count} {(errores.Count == 1 ? "error" : "errores")}):");
        for (var i = 0; i < Math.Min(errores.Count, MaximoEnMensaje); i++) sb.Append($"\n  {i + 1}. {errores[i]}");
        if (errores.Count > MaximoEnMensaje) sb.Append($"\n  … y {errores.Count - MaximoEnMensaje} más");
        return sb.ToString();
    }
}

/// <summary>La forma de <c>demo.json</c> que comprueba gen.js (demoOk), más que cada sala exista en el contrato.</summary>
internal static partial class ValidadorDemo
{
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdEscenario();

    public static List<string> Validar(DatosDemo d, Contrato contrato)
    {
        var e = new List<string>();
        if (!d.Escenarios.ContainsKey(DatosDemo.EscenarioNormal)) e.Add("escenarios: falta normal");
        foreach (var n in d.Nombres)
            if (!d.Escenarios.ContainsKey(n.Id) || n.Nombre.Length == 0) e.Add($"nombre de escenario no válido: [{n.Id}, {n.Nombre}]");
        foreach (var (escenario, cuentas) in d.Escenarios.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (!IdEscenario().IsMatch(escenario)) e.Add($"id de escenario no válido: {escenario}");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < cuentas.Length; i++)
            {
                var c = cuentas[i];
                var q = $"{escenario}[{i}]";
                if (!ids.Add(c.Id)) e.Add($"{q}: id repetido {c.Id}");
                foreach (var (campo, texto) in new[] { ("id", c.Id), ("nombre", c.Nombre), ("plan", c.Plan), ("abrir", c.Abrir) })
                    if (texto.Length == 0) e.Add($"{q}: {campo} sin texto");
                var ocupante = c.App.Ocupante();
                if (!contrato.Habitaciones.TryGetValue(c.Sala, out var sala) || sala.Ocupante != ocupante)
                    e.Add($"{q}: la sala {c.Sala} no es de {ocupante} (ESQUEMA §8)");
                if (c.Limite is { } limite) Reloj(limite, $"{q}.limite", e);
                if (c.NotaUso is { Length: 0 }) e.Add($"{q}: notaUso sin texto");
                if (c.Gemini is false) e.Add($"{q}: gemini, si está, vale true");
                if (c.Error is { } error && (error.Texto.Length == 0 || error.Motivo.Length == 0)) e.Add($"{q}.error: texto y motivo, con texto");
                for (var j = 0; j < c.Sesiones.Length; j++)
                {
                    var s = c.Sesiones[j];
                    var qs = $"{q}.sesiones[{j}]";
                    if (s.Titulo.Length == 0) e.Add($"{qs}: titulo sin texto");
                    if (s.Hace < 0) e.Add($"{qs}: hace (minutos) no válido: {s.Hace}");
                    if (s.Pide is not null && s.Estado != EstadoSesion.Espera) e.Add($"{qs}: pide (permiso o pregunta) va solo con espera");
                }
                for (var j = 0; j < c.Uso.Length; j++)
                {
                    var u = c.Uso[j];
                    var qu = $"{q}.uso[{j}]";
                    if (u.Etiqueta.Length == 0) e.Add($"{qu}: etiqueta sin texto");
                    if (u.Valor is < 0 or > 100) e.Add($"{qu}: v es un entero de 0 a 100 o null");
                    if (u.Reinicio is { } reinicio) Reloj(reinicio, $"{qu}.reinicio", e);
                    if (u.SinEmpezar is { } sin && (!sin || u.Valor is not null || u.Reinicio is not null))
                        e.Add($"{qu}: sinEmpezar (true) va con v = null y sin reinicio");
                }
            }
        }
        return e;
    }

    private static void Reloj(ReinicioDemo r, string q, List<string> e)
    {
        if (r.Corto.Length == 0 || r.Exacto.Length == 0) e.Add($"{q}: corto y exacto, con texto");
        // FuenteDemo lo pasa a un instante: tiene que entenderlo.
        else if (PlazosDemo.Instante(r.Corto, DateTimeOffset.UnixEpoch, TimeZoneInfo.Utc) is null)
            e.Add($"{q}: plazo que no se entiende: «{r.Corto}» (se espera «1 h 40 min», «25 min», «14:21» o «lun 10:00»)");
    }
}
