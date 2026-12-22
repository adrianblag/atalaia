using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Serialization;
using Atalaia.Diorama.Json;

namespace Atalaia.Diorama;

/// <summary>Un color opaco <c>#RRGGBB</c>: el contrato no lleva alfa (ESQUEMA §4).</summary>
[JsonConverter(typeof(ConvertidorRgb))]
public readonly record struct Rgb(byte R, byte G, byte B)
{
    /// <summary>El píxel en BGRA32 (como lo quiere <c>BitmapSource.Create</c>), opaco.</summary>
    public uint Bgra32 => 0xFF000000u | (uint)R << 16 | (uint)G << 8 | B;

    public System.Windows.Media.Color ComoColor() => System.Windows.Media.Color.FromRgb(R, G, B);

    public static bool TryParse(ReadOnlySpan<char> texto, out Rgb color)
    {
        color = default;
        if (texto.Length != 7 || texto[0] != '#') return false;
        const NumberStyles hex = NumberStyles.AllowHexSpecifier;
        if (!byte.TryParse(texto[1..3], hex, CultureInfo.InvariantCulture, out var r)
            || !byte.TryParse(texto[3..5], hex, CultureInfo.InvariantCulture, out var g)
            || !byte.TryParse(texto[5..7], hex, CultureInfo.InvariantCulture, out var b)) return false;
        color = new Rgb(r, g, b);
        return true;
    }

    public static Rgb Parse(string texto) =>
        TryParse(texto, out var color) ? color : throw new FormatException($"Color no válido: «{texto}» (se espera #RRGGBB)");

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>
/// Un color del contrato: <c>["#RRGGBB"]</c> (igual en los dos temas) o <c>["#claro", "#oscuro"]</c>.
/// En la paleta <c>bandeja</c> el par es de barra, no de tema (ESQUEMA §11): por eso hay <see cref="De(Barra)"/>.
/// </summary>
[JsonConverter(typeof(ConvertidorColorPar))]
public readonly record struct ColorPar(Rgb Claro, Rgb Oscuro, bool EsPar)
{
    public static ColorPar Uno(Rgb color) => new(color, color, EsPar: false);

    public static ColorPar Par(Rgb claro, Rgb oscuro) => new(claro, oscuro, EsPar: true);

    public Rgb De(Tema tema) => tema == Tema.Oscuro ? Oscuro : Claro;

    public Rgb De(Barra barra) => barra == Barra.Oscuro ? Oscuro : Claro;

    public override string ToString() => EsPar ? $"[{Claro}, {Oscuro}]" : $"[{Claro}]";
}

/// <summary>
/// Una paleta: un color por carácter (una letra o cifra; el punto es transparente y no va en ninguna).
/// Se busca por índice de carácter, sin diccionario, porque el motor la consulta en cada píxel al hornear.
/// </summary>
[JsonConverter(typeof(ConvertidorPaleta))]
public sealed class Paleta
{
    private readonly ColorPar[] _colores = new ColorPar[128];
    private readonly bool[] _tiene = new bool[128];

    internal Paleta(IEnumerable<KeyValuePair<char, ColorPar>> colores)
    {
        var caracteres = ImmutableArray.CreateBuilder<char>();
        foreach (var (caracter, color) in colores)
        {
            if (!EsCaracterValido(caracter)) throw new ArgumentException($"Carácter de paleta no válido: «{caracter}»", nameof(colores));
            if (_tiene[caracter]) throw new ArgumentException($"Carácter repetido en la paleta: «{caracter}»", nameof(colores));
            _colores[caracter] = color;
            _tiene[caracter] = true;
            caracteres.Add(caracter);
        }
        caracteres.Sort();
        Caracteres = caracteres.ToImmutable();
    }

    /// <summary>Los caracteres con color, en orden ordinal.</summary>
    public ImmutableArray<char> Caracteres { get; }

    public int Cantidad => Caracteres.Length;

    public bool Contiene(char caracter) => caracter < 128 && _tiene[caracter];

    public bool TryGetColor(char caracter, out ColorPar color)
    {
        if (Contiene(caracter)) { color = _colores[caracter]; return true; }
        color = default;
        return false;
    }

    public ColorPar this[char caracter] =>
        TryGetColor(caracter, out var color) ? color : throw new KeyNotFoundException($"La paleta no tiene color para «{caracter}»");

    /// <summary>Letra o cifra ASCII: lo que admite el contrato como carácter de paleta.</summary>
    public static bool EsCaracterValido(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9');
}
