using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>
/// Un <see cref="TextBlock"/> con la línea de base donde la pone Chrome: la mitad de lo que sobra del alto de línea
/// encima del ascenso, (alto − (ascenso + descenso) × tamaño) / 2 + ascenso × tamaño, en un píxel físico entero. WPF, con
/// <c>BlockLineHeight</c>, la pone en alto × ascenso / (ascenso + descenso): con «nombre» (13/20) caía un píxel más
/// abajo que en el boceto; con 12/16 coinciden. La diferencia se corrige moviendo el texto píxeles físicos enteros
/// (sin tocar la maqueta; <c>BaselineOffset</c> no cambia dónde se pinta la línea).
/// </summary>
public sealed class TextoPixel : TextBlock
{
    private static readonly ConcurrentDictionary<(string, FontStyle, FontWeight, FontStretch), (double Ascenso, double Descenso)?> Metricas = new();

    // TextBlock sella OnPropertyChanged: se añade un aviso a los metadatos de las propiedades de la fuente.
    static TextoPixel()
    {
        foreach (var p in new[] { FontFamilyProperty, FontSizeProperty, FontWeightProperty, FontStyleProperty, FontStretchProperty, LineHeightProperty })
            p.OverrideMetadata(typeof(TextoPixel), new FrameworkPropertyMetadata((d, _) => ((TextoPixel)d).Recolocar()));
    }

    // El texto se coloca donde caiga, sin redondear su ancho, como en Chrome: una cifra alineada a la derecha («62 %»)
    // empieza en el mismo píxel que en la página. Los glifos y los fondos siguen en píxeles enteros.
    public TextoPixel() => UseLayoutRounding = false;

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Recolocar();
    }

    /// <summary>
    /// Cuántos píxeles físicos hay que subir (negativo) o bajar el texto de WPF para que su línea de base caiga donde
    /// la pone Chrome, a una escala. Null si la fuente no está o no hay alto de línea.
    /// </summary>
    public static int? Correccion(FontFamily familia, FontStyle estilo, FontWeight peso, FontStretch anchura, double tamano, double altoDeLinea, double escala)
    {
        if (double.IsNaN(altoDeLinea) || altoDeLinea <= 0 || Medir(familia, estilo, peso, anchura) is not { } m) return null;
        var chrome = (altoDeLinea - (m.Ascenso + m.Descenso) * tamano) / 2 + m.Ascenso * tamano;
        var wpf = altoDeLinea * m.Ascenso / (m.Ascenso + m.Descenso);
        return (int)(Math.Round(chrome * escala, MidpointRounding.AwayFromZero) - Math.Round(wpf * escala, MidpointRounding.AwayFromZero));
    }

    private void Recolocar()
    {
        var escala = VisualTreeHelper.GetDpi(this).DpiScaleY;
        var px = Correccion(FontFamily, FontStyle, FontWeight, FontStretch, FontSize, LineHeight, escala) ?? 0;
        if (px == 0) ClearValue(RenderTransformProperty);
        else RenderTransform = new TranslateTransform(0, px / escala);
    }

    // El ascenso y el descenso (en em) de la primera familia de la lista que esté instalada: la que se usará.
    private static (double Ascenso, double Descenso)? Medir(FontFamily familia, FontStyle estilo, FontWeight peso, FontStretch anchura) =>
        Metricas.GetOrAdd((familia.Source, estilo, peso, anchura), _ =>
        {
            foreach (var nombre in familia.Source.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                if (new Typeface(new FontFamily(nombre), estilo, peso, anchura).TryGetGlyphTypeface(out var g))
                    return (g.Baseline, g.Height - g.Baseline);
            return null;
        });
}
