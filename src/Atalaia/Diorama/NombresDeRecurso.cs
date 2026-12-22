using System.Text;

namespace Atalaia.Diorama;

/// <summary>
/// Claves de los ResourceDictionary que salen de los tokens (ESQUEMA §13): <c>texto-suave</c> → <c>Color.TextoSuave</c>.
/// Una sola regla para quien crea los diccionarios y para quien los usa en XAML.
/// </summary>
public static class NombresDeRecurso
{
    /// <summary>Pascal de un id: cada trozo separado por «-» o «.» empieza en mayúscula (<c>ficha-espera-fondo</c> → <c>FichaEsperaFondo</c>).</summary>
    public static string Pascal(string id)
    {
        var sb = new StringBuilder(id.Length);
        var mayuscula = true;
        foreach (var c in id)
        {
            if (c is '-' or '.') { mayuscula = true; continue; }
            sb.Append(mayuscula ? char.ToUpperInvariant(c) : c);
            mayuscula = false;
        }
        return sb.ToString();
    }

    /// <summary><c>Color.X</c> (Color), por tema.</summary>
    public static string Color(string id) => "Color." + Pascal(id);

    /// <summary><c>Brush.X</c> (SolidColorBrush), por tema.</summary>
    public static string Pincel(string id) => "Brush." + Pascal(id);

    /// <summary><c>Fuente.X.Familia</c> (FontFamily «Segoe UI Variable Text, Segoe UI»).</summary>
    public static string FuenteFamilia(string id) => $"Fuente.{Pascal(id)}.Familia";

    /// <summary><c>Fuente.X.Tamano</c> (Double, DIP).</summary>
    public static string FuenteTamano(string id) => $"Fuente.{Pascal(id)}.Tamano";

    /// <summary><c>Fuente.X.AltoLinea</c> (Double, DIP).</summary>
    public static string FuenteAltoLinea(string id) => $"Fuente.{Pascal(id)}.AltoLinea";

    /// <summary><c>Fuente.X.Peso</c> (FontWeight).</summary>
    public static string FuentePeso(string id) => $"Fuente.{Pascal(id)}.Peso";

    /// <summary><c>Fuente.X.Cifras</c> (FontNumeralAlignment: Tabular o Normal).</summary>
    public static string FuenteCifras(string id) => $"Fuente.{Pascal(id)}.Cifras";

    /// <summary><c>Medida.X</c> (Double, DIP ya redondeados a la escala de la ventana).</summary>
    public static string Medida(string id) => "Medida." + Pascal(id);

    /// <summary><c>Pixel.X</c> (Double, DIP: n × P / escala).</summary>
    public static string Pixel(string id) => "Pixel." + Pascal(id);

    /// <summary><c>Movimiento.X</c> (Duration, pasos y repeticiones).</summary>
    public static string Movimiento(string id) => "Movimiento." + Pascal(id);
}
