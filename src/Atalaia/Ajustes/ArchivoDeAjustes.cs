using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Atalaia.Diorama;
using Atalaia.Informe;

namespace Atalaia.Ajustes;

// ajustes.json tal cual está en disco. Es un archivo de la app, pero a mano también se toca: por eso se lee con
// manga ancha (campos desconocidos, comentarios y comas finales se aceptan; un valor que no vale se queda en el de
// por defecto, campo a campo) y se escribe siempre entero, con sangría y en orden fijo.
//
// {
//   "version": 1,
//   "general": { "animaciones": "windows", "terminado": true, "atajo": "Win+Shift+I", "arrancarConWindows": false,
//                "ocultarIconos": true, "primerosPasos": true, "queAbre": "dos", "atajoVentana": "Win+Shift+O", "temporada": true,
//                "mascota": "medida", "mascotaVista": true, "personaje": { "skin": "melocoton", "hair": "corto", "hairColor": "castano", … },
//                "idioma": "windows", "viaDeEnvio": "correo" },
//   "ventana": { "x": 240, "y": 66, "ancho": 1440, "alto": 900, "maximizada": false },
//   "cuentas": [ { "id": "claude", "nombre": "Claude · Trabajo 1", "sala": "estudio", "oculta": false,
//                  "conWindows": false, "segundoPlano": true, "casa": 0 } ]
// }

internal sealed class ArchivoAjustes
{
    /// <summary>Sube si cambia el formato de forma incompatible (para migrar al leer).</summary>
    public const int VersionActual = 1;

    [JsonPropertyName("version")] public int? Version { get; set; }

    [JsonPropertyName("general")] public ArchivoGeneral? General { get; set; }

    [JsonPropertyName("ventana")] public ArchivoVentana? Ventana { get; set; }

    [JsonPropertyName("cuentas")] public List<ArchivoCuenta?>? Cuentas { get; set; }

    public static ArchivoAjustes De(AjustesApp ajustes) => new()
    {
        Version = VersionActual,
        General = new ArchivoGeneral
        {
            Animaciones = NombreDe(ajustes.General.Animaciones),
            Terminado = ajustes.General.Terminado,
            Atajo = ajustes.General.Atajo.ToString(),
            ArrancarConWindows = ajustes.General.ArrancarConWindows,
            OcultarIconos = ajustes.General.OcultarIconos,
            PrimerosPasos = ajustes.General.PrimerosPasos,
            QueAbre = NombreDe(ajustes.General.QueAbre),
            AtajoDeVentana = ajustes.General.AtajoDeVentana?.ToString(),
            Temporada = ajustes.General.Temporada,
            Mascota = ajustes.General.Mascota,
            MascotaVista = ajustes.General.MascotaVista,
            Personaje = ajustes.General.Personaje is { } p ? ComoJson(p) : null,
            Idioma = NombreDe(ajustes.General.Idioma),
            ViaDeEnvio = JsonNamingPolicy.CamelCase.ConvertName(ajustes.General.ViaDeEnvio.ToString()),
        },
        Ventana = ajustes.Ventana is { } v ? new ArchivoVentana { X = v.X, Y = v.Y, Ancho = v.Ancho, Alto = v.Alto, Maximizada = v.Maximizada } : null,
        Cuentas = [.. ajustes.PorCuenta.Select(c => new ArchivoCuenta
        {
            Id = c.Id, Nombre = c.Nombre, Sala = c.Sala, Oculta = c.Oculta, ConWindows = c.ConWindows, SegundoPlano = c.SegundoPlano, Casa = c.Casa,
        })],
    };

    private static JsonElement ComoJson(Personaje p)
    {
        var d = Personaje.Apartados.ToDictionary(a => a, p.De);
        foreach (var gama in Personaje.Gamas) d[ClaveDeColor(gama)] = p.ColorDe(gama);
        return JsonSerializer.SerializeToElement(d, ContextoJsonAjustes.Default.DictionaryStringString);
    }

    // Una pieza que falta, que ya no existe o que no es un texto no es un error: el creador pone la primera (Creador.Ajustar)
    private static Personaje? ComoPersonaje(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        var p = Personaje.Vacio;
        foreach (var a in Personaje.Apartados) p = p.Con(a, Texto(a));
        foreach (var gama in Personaje.Gamas) p = p.ConColor(gama, Texto(ClaveDeColor(gama)));
        return p;

        string Texto(string clave) => e.TryGetProperty(clave, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    }

    private static string ClaveDeColor(string gama) => gama == "skin" ? gama : gama + "Color";

    /// <summary>Los ajustes que dice el archivo; lo que falta o no vale, por defecto. Los avisos dicen qué se ha descartado.</summary>
    public AjustesApp ComoAjustes(List<string> avisos)
    {
        var porDefecto = AjustesGenerales.PorDefecto;
        var general = porDefecto;
        if (General is { } g)
        {
            var animaciones = porDefecto.Animaciones;
            if (g.Animaciones is { } a && !AnimacionesDe(a, out animaciones))
            {
                avisos.Add($"animaciones «{a}» no vale");
                animaciones = porDefecto.Animaciones;
            }
            var atajo = porDefecto.Atajo;
            if (g.Atajo is { } t && !Atajo.TryParse(t, out atajo))
            {
                avisos.Add($"atajo «{t}» no vale");
                atajo = porDefecto.Atajo;
            }
            var queAbre = porDefecto.QueAbre;
            if (g.QueAbre is { } q && !QueAbreDe(q, out queAbre))
            {
                avisos.Add($"queAbre «{q}» no vale");
                queAbre = porDefecto.QueAbre;
            }
            var idioma = porDefecto.Idioma;
            if (g.Idioma is { } i && !IdiomaDe(i, out idioma))
            {
                avisos.Add($"idioma «{i}» no vale");
                idioma = porDefecto.Idioma;
            }
            Atajo? propio = null;
            if (g.AtajoDeVentana is { Length: > 0 } w)
            {
                if (!Atajo.TryParse(w, out var suyo)) avisos.Add($"atajoVentana «{w}» no vale");
                else if (suyo == atajo) avisos.Add($"atajoVentana «{w}» es el mismo que atajo");
                else propio = suyo;
            }
            general = new AjustesGenerales
            {
                Animaciones = animaciones,
                Terminado = g.Terminado ?? porDefecto.Terminado,
                Atajo = atajo,
                ArrancarConWindows = g.ArrancarConWindows ?? porDefecto.ArrancarConWindows,
                OcultarIconos = g.OcultarIconos ?? porDefecto.OcultarIconos,
                PrimerosPasos = g.PrimerosPasos ?? porDefecto.PrimerosPasos,
                QueAbre = queAbre,
                AtajoDeVentana = propio,
                Temporada = g.Temporada ?? porDefecto.Temporada,
                Mascota = g.Mascota is { Length: > 0 } m ? m : null,
                MascotaVista = g.MascotaVista ?? porDefecto.MascotaVista,
                Personaje = g.Personaje is { } p ? ComoPersonaje(p) : null,
                Idioma = idioma,
                // Una que no vale, por la de siempre: solo es cuál se ofrece primero.
                ViaDeEnvio = Enum.TryParse(g.ViaDeEnvio, ignoreCase: true, out ViaDeEnvio via) && Enum.IsDefined(via) ? via : porDefecto.ViaDeEnvio,
            };
        }

        var cuentas = ImmutableArray.CreateBuilder<AjustesDeCuenta>();
        var vistas = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in Cuentas ?? [])
        {
            if (c?.Id is not { Length: > 0 } id || !vistas.Add(id))
            {
                avisos.Add("una cuenta sin id o repetida");
                continue;
            }
            cuentas.Add(new AjustesDeCuenta(id)
            {
                Nombre = AjustesDeCuenta.NormalizarNombre(c.Nombre),
                Sala = string.IsNullOrWhiteSpace(c.Sala) ? null : c.Sala,
                Oculta = c.Oculta ?? false,
                ConWindows = c.ConWindows ?? false,
                SegundoPlano = c.SegundoPlano,
                Casa = c.Casa is >= 0 and < 1000 ? c.Casa : null,
            });
        }
        var sitio = Ventana is { X: { } x, Y: { } y, Ancho: > 0 and { } ancho, Alto: > 0 and { } alto } s ? new SitioDeVentana(x, y, ancho, alto, s.Maximizada ?? false) : null;
        return new AjustesApp { General = general, Ventana = sitio, PorCuenta = cuentas.ToImmutable() };
    }

    internal static string NombreDe(QueAbre que) => que switch
    {
        QueAbre.Panel => "panel",
        QueAbre.LosDos => "dos",
        QueAbre.Ventana => "ventana",
        _ => throw new ArgumentOutOfRangeException(nameof(que), que, null),
    };

    internal static bool QueAbreDe(string texto, out QueAbre que)
    {
        foreach (var q in Enum.GetValues<QueAbre>())
        {
            if (!string.Equals(NombreDe(q), texto, StringComparison.OrdinalIgnoreCase)) continue;
            que = q;
            return true;
        }
        que = default;
        return false;
    }

    private static string NombreDe(IdiomaElegido idioma) => idioma switch
    {
        IdiomaElegido.Espanol => "es",
        IdiomaElegido.Ingles => "en",
        _ => "windows",
    };

    /// <summary>También lo lee <c>Program</c>, antes de que exista el almacén de ajustes (<c>--idioma=en</c>).</summary>
    internal static bool IdiomaDe(string texto, out IdiomaElegido idioma)
    {
        foreach (var i in Enum.GetValues<IdiomaElegido>())
        {
            if (!string.Equals(NombreDe(i), texto, StringComparison.OrdinalIgnoreCase)) continue;
            idioma = i;
            return true;
        }
        idioma = default;
        return false;
    }

    internal static string NombreDe(ModoAnimaciones modo) => modo switch
    {
        ModoAnimaciones.Siempre => "siempre",
        ModoAnimaciones.ComoWindows => "windows",
        ModoAnimaciones.Nunca => "nunca",
        _ => throw new ArgumentOutOfRangeException(nameof(modo), modo, null),
    };

    internal static bool AnimacionesDe(string texto, out ModoAnimaciones modo)
    {
        foreach (var m in Enum.GetValues<ModoAnimaciones>())
        {
            if (!string.Equals(NombreDe(m), texto, StringComparison.OrdinalIgnoreCase)) continue;
            modo = m;
            return true;
        }
        modo = default;
        return false;
    }
}

internal sealed class ArchivoGeneral
{
    [JsonPropertyName("animaciones")] public string? Animaciones { get; set; }

    [JsonPropertyName("terminado")] public bool? Terminado { get; set; }

    [JsonPropertyName("atajo")] public string? Atajo { get; set; }

    [JsonPropertyName("arrancarConWindows")] public bool? ArrancarConWindows { get; set; }

    [JsonPropertyName("ocultarIconos")] public bool? OcultarIconos { get; set; }

    [JsonPropertyName("primerosPasos")] public bool? PrimerosPasos { get; set; }

    [JsonPropertyName("queAbre")] public string? QueAbre { get; set; }

    [JsonPropertyName("atajoVentana")] public string? AtajoDeVentana { get; set; }

    [JsonPropertyName("temporada")] public bool? Temporada { get; set; }

    [JsonPropertyName("mascota")] public string? Mascota { get; set; }

    [JsonPropertyName("mascotaVista")] public bool? MascotaVista { get; set; }

    /// <summary>
    /// Con los nombres del contrato (<c>hair</c>, <c>hairColor</c>…). Sin tipo: lo que otra versión le añada, sea lo que sea, no
    /// puede estropear el archivo entero.
    /// </summary>
    [JsonPropertyName("personaje")] public JsonElement? Personaje { get; set; }

    [JsonPropertyName("idioma")] public string? Idioma { get; set; }

    [JsonPropertyName("viaDeEnvio")] public string? ViaDeEnvio { get; set; }
}

internal sealed class ArchivoVentana
{
    [JsonPropertyName("x")] public int? X { get; set; }

    [JsonPropertyName("y")] public int? Y { get; set; }

    [JsonPropertyName("ancho")] public int? Ancho { get; set; }

    [JsonPropertyName("alto")] public int? Alto { get; set; }

    [JsonPropertyName("maximizada")] public bool? Maximizada { get; set; }
}

internal sealed class ArchivoCuenta
{
    [JsonPropertyName("id")] public string? Id { get; set; }

    [JsonPropertyName("nombre")] public string? Nombre { get; set; }

    [JsonPropertyName("sala")] public string? Sala { get; set; }

    [JsonPropertyName("oculta")] public bool? Oculta { get; set; }

    [JsonPropertyName("conWindows")] public bool? ConWindows { get; set; }

    [JsonPropertyName("segundoPlano")] public bool? SegundoPlano { get; set; }

    [JsonPropertyName("casa")] public int? Casa { get; set; }
}

// Sin reflexión (LEEME.md, «Convenciones»). Indulgente al leer, porque es un archivo que se puede tocar a mano y que
// una versión más nueva puede ampliar; los null de más no se escriben.
[JsonSourceGenerationOptions(
    WriteIndented = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ArchivoAjustes))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class ContextoJsonAjustes : JsonSerializerContext
{
}
