using System.Globalization;
using Atalaia.Idioma;
using Windows.Win32;

namespace Atalaia.Ajustes;

/// <summary>
/// Los modificadores de un atajo. Valen lo mismo que <c>MOD_ALT</c>, <c>MOD_CONTROL</c>, <c>MOD_SHIFT</c> y
/// <c>MOD_WIN</c> de <c>RegisterHotKey</c>, para que la bandeja los pase tal cual.
/// </summary>
[Flags]
public enum ModificadoresAtajo
{
    Ninguno = 0,
    Alt = 0x1,
    Ctrl = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>
/// Un atajo de teclado global: modificadores y una tecla virtual (<c>VK_*</c>, la de <c>RegisterHotKey</c> y la que da
/// <c>KeyInterop.VirtualKeyFromKey</c>). En ajustes.json se guarda como texto fijo, en inglés y sin depender del
/// teclado («Win+Shift+I»); <see cref="Teclas"/> da los nombres que se enseñan («Win», «Mayús», «I»).
/// </summary>
public readonly record struct Atajo(ModificadoresAtajo Modificadores, int Tecla)
{
    /// <summary>Win+Mayús+I, el del panel por defecto.</summary>
    public static Atajo PorDefecto { get; } = new(ModificadoresAtajo.Win | ModificadoresAtajo.Shift, 0x49);

    // Orden fijo, el de Windows: Win, Ctrl, Alt, Mayús y la tecla.
    private static readonly (ModificadoresAtajo Mod, string Texto, Func<string> Visto)[] Mods =
    [
        (ModificadoresAtajo.Win, "Win", () => "Win"),
        (ModificadoresAtajo.Ctrl, "Ctrl", () => "Ctrl"),
        (ModificadoresAtajo.Alt, "Alt", () => "Alt"),
        (ModificadoresAtajo.Shift, "Shift", () => T.Tecla_Mayus),
    ];

    // Teclas con nombre (las letras, cifras, F1-F24 y el teclado numérico van aparte). Texto guardado y nombre visto.
    private static readonly Dictionary<int, (string Texto, Func<string> Visto)> Nombres = new()
    {
        [0x08] = ("Backspace", () => T.Tecla_Retroceso),
        [0x09] = ("Tab", () => "Tab"),
        [0x0D] = ("Enter", () => T.Tecla_Intro),
        [0x13] = ("Pause", () => T.Tecla_Pausa),
        [0x1B] = ("Esc", () => "Esc"),
        [0x20] = ("Space", () => T.Tecla_Espacio),
        [0x21] = ("PageUp", () => T.Tecla_RePag),
        [0x22] = ("PageDown", () => T.Tecla_AvPag),
        [0x23] = ("End", () => T.Tecla_Fin),
        [0x24] = ("Home", () => T.Tecla_Inicio),
        [0x25] = ("Left", () => "←"),
        [0x26] = ("Up", () => "↑"),
        [0x27] = ("Right", () => "→"),
        [0x28] = ("Down", () => "↓"),
        [0x2C] = ("PrintScreen", () => T.Tecla_ImpPnt),
        [0x2D] = ("Insert", () => "Insert"),
        [0x2E] = ("Delete", () => T.Tecla_Supr),
        [0x6A] = ("Multiply", () => "Num *"),
        [0x6B] = ("Add", () => "Num +"),
        [0x6D] = ("Subtract", () => "Num -"),
        [0x6E] = ("Decimal", () => "Num ."),
        [0x6F] = ("Divide", () => "Num /"),
    };

    /// <summary>Un atajo que se puede registrar: con algún modificador y una tecla que no sea un modificador.</summary>
    public bool EsValido => (Modificadores & ~(ModificadoresAtajo.Win | ModificadoresAtajo.Ctrl | ModificadoresAtajo.Alt | ModificadoresAtajo.Shift)) == 0
        && Modificadores != ModificadoresAtajo.Ninguno && Tecla is > 0 and < 0xFF && !EsModificador(Tecla);

    /// <summary>Lo que se enseña, tecla a tecla: «Win», «Mayús», «I». Una tecla sin nombre sale con su carácter en el teclado actual.</summary>
    public IReadOnlyList<string> Teclas
    {
        get
        {
            var teclas = new List<string>(5);
            foreach (var (mod, _, visto) in Mods)
                if (Modificadores.HasFlag(mod)) teclas.Add(visto());
            teclas.Add(NombreVisto(Tecla));
            return teclas;
        }
    }

    /// <summary>El texto que se guarda: «Win+Shift+I». Es el mismo en todos los teclados e idiomas.</summary>
    public override string ToString()
    {
        var partes = new List<string>(5);
        foreach (var (mod, texto, _) in Mods)
            if (Modificadores.HasFlag(mod)) partes.Add(texto);
        partes.Add(NombreGuardado(Tecla));
        return string.Join('+', partes);
    }

    /// <summary>Lee el texto de <see cref="ToString"/> (sin distinguir mayúsculas; «Control» y «Windows» también valen).</summary>
    public static bool TryParse(string? texto, out Atajo atajo)
    {
        atajo = default;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var partes = texto.Split('+', StringSplitOptions.TrimEntries);
        if (partes.Length < 2 || partes.Any(p => p.Length == 0)) return false;

        var mods = ModificadoresAtajo.Ninguno;
        foreach (var p in partes.AsSpan(0, partes.Length - 1))
        {
            var mod = p.ToUpperInvariant() switch
            {
                "WIN" or "WINDOWS" => ModificadoresAtajo.Win,
                "CTRL" or "CONTROL" => ModificadoresAtajo.Ctrl,
                "ALT" => ModificadoresAtajo.Alt,
                "SHIFT" => ModificadoresAtajo.Shift,
                _ => ModificadoresAtajo.Ninguno,
            };
            if (mod == ModificadoresAtajo.Ninguno || mods.HasFlag(mod)) return false;
            mods |= mod;
        }
        if (!TeclaDeTexto(partes[^1], out var tecla)) return false;
        var leido = new Atajo(mods, tecla);
        if (!leido.EsValido) return false;
        atajo = leido;
        return true;
    }

    // Las teclas modificadoras (Mayús, Ctrl, Alt y Win, con sus lados) no pueden ser la tecla del atajo.
    private static bool EsModificador(int vk) => vk is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);

    private static string NombreGuardado(int vk) => vk switch
    {
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x60 and <= 0x69 => "NumPad" + (vk - 0x60).ToString(CultureInfo.InvariantCulture),
        >= 0x70 and <= 0x87 => "F" + (vk - 0x6F).ToString(CultureInfo.InvariantCulture),
        _ when Nombres.TryGetValue(vk, out var n) => n.Texto,
        // El resto (las teclas OEM: «,», «ñ»…) cambia con el teclado: se guarda su código.
        _ => "0x" + vk.ToString("X2", CultureInfo.InvariantCulture),
    };

    private static string NombreVisto(int vk)
    {
        switch (vk)
        {
            case >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A: return ((char)vk).ToString();
            case >= 0x60 and <= 0x69: return "Num " + (vk - 0x60).ToString(CultureInfo.InvariantCulture);
            case >= 0x70 and <= 0x87: return "F" + (vk - 0x6F).ToString(CultureInfo.InvariantCulture);
        }
        if (Nombres.TryGetValue(vk, out var n)) return n.Visto();
        // Una tecla OEM se enseña con el carácter que da en el teclado de ahora (la «Ñ» de un teclado español).
        var caracter = vk is > 0 and < 0xFF ? PInvoke.MapVirtualKey((uint)vk, Windows.Win32.UI.Input.KeyboardAndMouse.MAP_VIRTUAL_KEY_TYPE.MAPVK_VK_TO_CHAR) & 0xFFFF : 0;
        return caracter is > 0x20 and not (>= 0xD800 and <= 0xDFFF)
            ? char.ToUpper((char)caracter, CultureInfo.CurrentCulture).ToString()
            : "0x" + vk.ToString("X2", CultureInfo.InvariantCulture);
    }

    private static bool TeclaDeTexto(string texto, out int vk)
    {
        vk = 0;
        if (texto.Length == 1 && char.IsAsciiLetterOrDigit(texto[0]))
        {
            vk = char.ToUpperInvariant(texto[0]);
            return true;
        }
        if (texto.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return int.TryParse(texto.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out vk) && vk is > 0 and < 0xFF;
        if (texto.Length is 2 or 3 && (texto[0] is 'F' or 'f') && int.TryParse(texto.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var f) && f is >= 1 and <= 24)
        {
            vk = 0x6F + f;
            return true;
        }
        if (texto.StartsWith("NumPad", StringComparison.OrdinalIgnoreCase) && texto.Length == 7 && char.IsAsciiDigit(texto[6]))
        {
            vk = 0x60 + (texto[6] - '0');
            return true;
        }
        foreach (var (codigo, nombre) in Nombres)
        {
            if (!string.Equals(nombre.Texto, texto, StringComparison.OrdinalIgnoreCase)) continue;
            vk = codigo;
            return true;
        }
        return false;
    }
}
