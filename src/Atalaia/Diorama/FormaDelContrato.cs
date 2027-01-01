using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;

namespace Atalaia.Diorama;

/// <summary>
/// La forma de diorama.json (ESQUEMA §1; grupo A de <c>src/validar.js</c>), comprobada sobre el JSON crudo antes de
/// leerlo: campos desconocidos y obligatorios, sin null, el mismo tipo en cada ruta, arrays de un solo tipo, enteros,
/// ASCII y sin claves repetidas. Así los errores salen en español y con la ruta, como en gen.js.
/// El esquema es el de <c>src/formato.js</c> (REGISTROS, DICCIONARIOS, DECIMALES); los modelos de C# lo siguen.
/// </summary>
internal static class FormaDelContrato
{
    private static readonly string[] Parche = ["z?", "when?", "x", "y", "rows"];
    private static readonly string[] Capa = ["z", "when?", "pose", "x", "y"];
    private static readonly string[] Cuando = ["theme?", "sky?", "state?"];

    private static readonly string[] Trozo = ["x", "y", "rows"];

    // Las mascotas: las figuras, sus miniaturas y sus tallas de la bandeja, y el cuerpo del personaje a medida.
    private static readonly string[] DibujosDeMascota =
    [
        "mascots.figures.*", "mascots.figures.*.mini", "mascots.figures.*.sizes.*",
        "mascots.builder.body", "mascots.builder.body.mini", "mascots.builder.body.sizes.*",
    ];

    private static readonly FrozenSet<string> Diccionarios = new[]
    {
        "palettes", "palettes.*", "sprites", "poses", "occupants", "occupants.*.states", "rooms",
        "rooms.*.windows[].skies", "rooms.*.slots[].lights", "rooms.*.slots[].lights.*.lit",
        "composition.lightBySlotState", "tray.icons", "tray.icons.*", "tray.icons.*.*", "tray.barColors",
        "glyphs", "tokens.colors", "tokens.fonts", "tokens.sizes", "tokens.pixels", "tokens.motion",
        "seasons", "seasons.*.hats", "mascots.figures", "mascots.figures.*.drawn", "mascots.figures.*.sizes",
        "mascots.builder.inks", "mascots.builder.ramps", "mascots.builder.colors", "mascots.builder.colors.*", "mascots.builder.colorOrder",
        "mascots.builder.slots", "mascots.builder.slots.*.options", "mascots.builder.slots.*.options.*.sleeves", "mascots.builder.presets",
    }.Concat(DibujosDeMascota.SelectMany(d => new[] { d + ".hats", d + ".off", d + ".moves" })).ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenDictionary<string, string[]> Registros = CrearRegistros();

    // Números que pueden llevar decimales; los demás son enteros.
    private static readonly FrozenSet<string> Decimales = new[]
    {
        "pixel.table[].scale", "tokens.fonts.*.size", "tokens.fonts.*.lineHeight", "tokens.sizes.*", "tokens.contrast[].min",
    }.ToFrozenSet(StringComparer.Ordinal);

    private static FrozenDictionary<string, string[]> CrearRegistros()
    {
        var r = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [""] = ["version", "pixel", "palettes", "sprites", "poses", "occupants", "rooms", "composition", "sky", "tray", "seasons", "mascots", "glyphs", "tokens"],
            ["pixel"] = ["base", "rounding", "table"],
            ["pixel.table[]"] = ["scale", "p"],
            ["sprites.*"] = ["palette", "anchor", "rows"],
            ["poses.*"] = ["fps", "seq", "still", "once", "then?", "box", "origin", "frames"],
            ["poses.*.frames[][]"] = ["sprite", "x", "y"],
            ["occupants.*"] = ["palette", "states"],
            ["occupants.*.states.*[]"] = Capa,
            ["rooms.*"] = ["occupant", "size", "palette", "closedPalette", "back", "windows", "patches", "slots", "sleeper", "ambient", "badge"],
            ["rooms.*.back"] = Parche,
            ["rooms.*.windows[]"] = ["x", "y", "w", "h", "skies"],
            ["rooms.*.windows[].skies.*"] = Parche,
            ["rooms.*.patches[]"] = Parche,
            ["rooms.*.slots[]"] = ["x", "y", "litFromY", "lights"],
            ["rooms.*.slots[].lights.*"] = ["lit", "patches"],
            ["rooms.*.slots[].lights.*.patches[]"] = Parche,
            ["rooms.*.sleeper"] = ["x", "y", "layers"],
            ["rooms.*.sleeper.layers[]"] = Capa,
            ["rooms.*.ambient[]"] = Capa,
            ["rooms.*.badge"] = ["x", "y"],
            ["composition"] = ["roomStates", "slotStates", "priority", "maxVisible", "lights", "lightBySlotState", "lightEmptySlot", "lightClosed", "lightAsleep", "lightAtLimit", "badge"],
            ["composition.badge"] = ["board", "plus", "digits", "plusAt", "digitAt", "max"],
            ["sky"] = ["names", "dawn", "dusk", "months"],
            ["sky.dawn"] = ["before", "after"],
            ["sky.dusk"] = ["before", "after"],
            ["sky.months[]"] = ["sunrise", "sunset"],
            ["tray"] = ["drawn", "bars", "barColors", "states", "optionalStates", "icons", "derived"],
            ["tray.derived[]"] = ["size", "from", "scale", "pad"],
            ["glyphs.*"] = ["mono", "palette?", "box", "rows"],
            ["tokens"] = ["colors", "fonts", "sizes", "pixels", "motion", "contrast"],
            ["tokens.fonts.*"] = ["family", "fallback", "size", "weight", "lineHeight", "tabular"],
            ["tokens.motion.*"] = ["ms", "steps", "repeat"],
            ["tokens.contrast[]"] = ["fg", "bg", "min", "kind"],
            ["seasons.*"] = ["hats"],
            ["seasons.*.hats.*"] = ["sprite", "x", "y"],
            ["mascots"] = ["default", "order", "hat", "figures", "builder"],
            ["mascots.figures.*.drawn.*"] = ["drop", "rows"],
            ["mascots.builder"] = ["inks", "ramps", "colors", "colorOrder", "layers", "slots", "body", "presets"],
            ["mascots.builder.slots.*"] = ["order", "options"],
            ["mascots.builder.presets.*"] = ["skin", "hair", "hairColor", "face", "beard", "glasses", "hat", "hatColor", "top", "topColor", "bottom", "bottomColor", "extra", "extraColor"],
        };
        string[] pieza = ["body?", "behind?", "crown?", "front?"];
        const string opcion = "mascots.builder.slots.*.options.*";
        r[opcion] = [.. pieza, "shows?", "sleeves?", "mini"];
        r[opcion + ".mini"] = pieza;
        foreach (var p in pieza) r[$"{opcion}.{p.TrimEnd('?')}[]"] = r[$"{opcion}.mini.{p.TrimEnd('?')}[]"] = Trozo;
        foreach (var d in DibujosDeMascota)
        {
            string[] comunes = ["rows", "behind?", "over?", "front?", "eyes", "hats", "off?"];
            r[d] = d.EndsWith(".mini", StringComparison.Ordinal) || d.EndsWith(".sizes.*", StringComparison.Ordinal)
                ? [.. comunes, "moves?"]
                : [.. comunes, "palette?", "waist", "spyglass", "arms", "drawn?", "icon?", "mini", "sizes?"];
            r[d + ".eyes"] = ["closed", "tired", "happy"];
            r[d + ".arms"] = ["half", "up"];
            foreach (var t in (string[])["behind", "over", "front", "icon", "eyes.closed", "eyes.tired", "eyes.happy", "arms.half", "arms.up", "hats.*", "moves.*"])
                r[$"{d}.{t}[]"] = Trozo;
        }
        // Toda capa y todo parche admite «when» con la misma forma.
        foreach (var (ruta, campos) in r.ToArray())
            if (ReferenceEquals(campos, Parche) || ReferenceEquals(campos, Capa)) r[ruta + ".when"] = Cuando;
        return r.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Añade a <paramref name="errores"/> lo que no cumple la forma. Sin forma no tiene sentido validar lo demás.</summary>
    public static void Comprobar(JsonElement raiz, List<string> errores) =>
        Recorrer(raiz, "", "", new Dictionary<string, string>(StringComparer.Ordinal), errores);

    private static void Recorrer(JsonElement v, string ruta, string real, Dictionary<string, string> tipos, List<string> errores)
    {
        var donde = real.Length == 0 ? "la raíz" : real;
        var tipo = Tipo(v.ValueKind);
        if (v.ValueKind == JsonValueKind.Null)
        {
            errores.Add($"Valor null en {donde} (el contrato no admite null)");
            return;
        }
        if (tipos.TryGetValue(ruta, out var previo) && previo != tipo)
            errores.Add($"Campo polimórfico {ruta}: {previo} y {tipo} (en {donde})");
        else tipos[ruta] = tipo;

        switch (v.ValueKind)
        {
            case JsonValueKind.Number:
                if (!Decimales.Contains(ruta) && !v.TryGetInt32(out _))
                    errores.Add($"Se espera un entero en {donde}: {v.GetRawText()}");
                else if (!double.IsFinite(v.GetDouble()))
                    errores.Add($"Número no finito en {donde}");
                break;
            case JsonValueKind.String:
                if (v.GetString()!.Any(c => c is < ' ' or > '~'))
                    errores.Add($"Texto no ASCII en {donde}: {v.GetRawText()}");
                break;
            case JsonValueKind.Array:
                string? tipoElementos = null;
                var i = 0;
                foreach (var x in v.EnumerateArray())
                {
                    var t = Tipo(x.ValueKind);
                    if (tipoElementos is null) tipoElementos = t;
                    else if (t != tipoElementos) { errores.Add($"Array con tipos mezclados en {donde}: {tipoElementos} y {t}"); tipoElementos = t; }
                    Recorrer(x, ruta + "[]", string.Create(CultureInfo.InvariantCulture, $"{real}[{i}]"), tipos, errores);
                    i++;
                }
                break;
            case JsonValueKind.Object:
                var vistas = new HashSet<string>(StringComparer.Ordinal);
                foreach (var p in v.EnumerateObject())
                    if (!vistas.Add(p.Name)) errores.Add($"Clave repetida «{p.Name}» en {donde}");
                if (Diccionarios.Contains(ruta))
                {
                    foreach (var p in v.EnumerateObject()) Recorrer(p.Value, ruta + ".*", Unir(real, p.Name), tipos, errores);
                }
                else if (Registros.TryGetValue(ruta, out var campos))
                {
                    foreach (var p in v.EnumerateObject())
                    {
                        if (!campos.Any(c => c.TrimEnd('?') == p.Name)) errores.Add($"Campo desconocido «{p.Name}» en {donde}");
                        else Recorrer(p.Value, Unir(ruta, p.Name), Unir(real, p.Name), tipos, errores);
                    }
                    foreach (var c in campos)
                        if (!c.EndsWith('?') && !vistas.Contains(c)) errores.Add($"Falta el campo «{c}» en {donde}");
                }
                else errores.Add($"Objeto fuera del esquema en {donde} (ruta {ruta})");
                break;
        }
    }

    private static string Unir(string ruta, string clave) => ruta.Length == 0 ? clave : ruta + "." + clave;

    private static string Tipo(JsonValueKind k) => k switch
    {
        JsonValueKind.Object => "object",
        JsonValueKind.Array => "array",
        JsonValueKind.String => "string",
        JsonValueKind.Number => "number",
        JsonValueKind.True or JsonValueKind.False => "boolean",
        _ => "null",
    };
}
