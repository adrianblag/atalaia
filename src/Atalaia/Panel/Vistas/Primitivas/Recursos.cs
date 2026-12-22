using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Atalaia.Diorama;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>
/// Atajos para enganchar propiedades a los recursos de Apariencia (ESQUEMA §13): colores por tema, medidas por ventana y
/// fuentes. Todo va por referencia (<c>SetResourceReference</c>, el <c>DynamicResource</c> de XAML): al cambiar el tema o la
/// escala, los diccionarios cambian y cada propiedad se rehace sola. Ningún número de diseño se escribe a mano.
/// </summary>
public static class Recursos
{
    public static string Pincel(string id) => NombresDeRecurso.Pincel(id);

    public static string Medida(string id) => NombresDeRecurso.Medida(id);

    public static string Pixel(string id) => NombresDeRecurso.Pixel(id);

    /// <summary>Engancha una propiedad a un pincel del tema (id de <c>tokens.colors</c>).</summary>
    public static T ConPincel<T>(this T e, DependencyProperty p, string color) where T : DependencyObject
    {
        Poner(e, p, Pincel(color));
        return e;
    }

    /// <summary>Engancha una propiedad a una medida redondeada (id de <c>tokens.sizes</c>).</summary>
    public static T ConMedida<T>(this T e, DependencyProperty p, string medida) where T : DependencyObject
    {
        Poner(e, p, Medida(medida));
        return e;
    }

    /// <summary>Engancha una propiedad a una medida de pixel art en DIP (id de <c>tokens.pixels</c>).</summary>
    public static T ConPixel<T>(this T e, DependencyProperty p, string pixel) where T : DependencyObject
    {
        Poner(e, p, Pixel(pixel));
        return e;
    }

    /// <summary>El color del texto (<c>TextElement.Foreground</c>, heredado por los hijos).</summary>
    public static T Tinta<T>(this T e, string color) where T : DependencyObject => e.ConPincel(TextElement.ForegroundProperty, color);

    /// <summary>
    /// Una fuente de los tokens (<c>tokens.fonts</c>): familia, tamaño, peso, alto de línea y cifras. El alto de línea va
    /// con <c>BlockLineHeight</c>, el <c>line-height</c> exacto de CSS (ESQUEMA §13).
    /// </summary>
    public static T Fuente<T>(this T e, string fuente) where T : DependencyObject
    {
        Poner(e, TextElement.FontFamilyProperty, NombresDeRecurso.FuenteFamilia(fuente));
        Poner(e, TextElement.FontSizeProperty, NombresDeRecurso.FuenteTamano(fuente));
        Poner(e, TextElement.FontWeightProperty, NombresDeRecurso.FuentePeso(fuente));
        Poner(e, Typography.NumeralAlignmentProperty, NombresDeRecurso.FuenteCifras(fuente));
        if (e is TextBlock tb)
        {
            Poner(tb, TextBlock.LineHeightProperty, NombresDeRecurso.FuenteAltoLinea(fuente));
            tb.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        }
        return e;
    }

    private static void Poner(DependencyObject e, DependencyProperty p, string clave)
    {
        switch (e)
        {
            case FrameworkElement f: f.SetResourceReference(p, clave); break;
            case FrameworkContentElement c: c.SetResourceReference(p, clave); break;
            default: throw new ArgumentException("Solo elementos de WPF con recursos", nameof(e));
        }
    }

    /// <summary>Un texto con una fuente de los tokens y, si se da, un color; sin saltos y con puntos suspensivos si no cabe.</summary>
    public static TextBlock Texto(string texto, string fuente = "texto", string? color = null, bool recortar = true)
    {
        var tb = new TextoPixel { Text = texto, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };
        if (recortar) tb.TextTrimming = TextTrimming.CharacterEllipsis;
        tb.Fuente(fuente);
        if (color is not null) tb.Tinta(color);
        return tb;
    }

    /// <summary>Busca un pincel del tema ya resuelto (para pintar a mano, p. ej. en un <c>OnRender</c>).</summary>
    public static Brush? BuscarPincel(FrameworkElement e, string color) => e.TryFindResource(Pincel(color)) as Brush;

    /// <summary>Una medida ya resuelta en DIP, o 0 si aún no hay diccionario.</summary>
    public static double BuscarMedida(FrameworkElement e, string medida) => e.TryFindResource(Medida(medida)) is double d ? d : 0;

    /// <summary>Una medida de pixel art ya resuelta en DIP, o 0 si aún no hay diccionario.</summary>
    public static double BuscarPixel(FrameworkElement e, string pixel) => e.TryFindResource(Pixel(pixel)) is double d ? d : 0;
}
