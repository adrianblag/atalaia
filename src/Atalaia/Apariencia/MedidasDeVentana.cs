using System.Windows;
using System.Windows.Media;
using Atalaia.Diorama;

namespace Atalaia.Apariencia;

/// <summary>
/// El diccionario de medidas de una ventana (<c>Medida.*</c> y <c>Pixel.*</c>, ESQUEMA §13), a la escala del monitor
/// donde está y rehecho con <see cref="Window.DpiChanged"/>. Lo usan el panel y cualquier otra ventana de la interfaz
/// (el menú del icono): cada una a su escala, que con varios monitores puede ser distinta.
/// </summary>
public sealed class MedidasDeVentana
{
    private readonly Window _ventana;
    private readonly Tokens _tokens;
    private ResourceDictionary _diccionario;

    private MedidasDeVentana(Window ventana, Tokens tokens)
    {
        _ventana = ventana;
        _tokens = tokens;
        // Sin HWND todavía, GetDpi da el del sistema; SourceInitialized y DpiChanged lo corrigen.
        Actuales = MedidasRedondeadas.Calcular(tokens, VisualTreeHelper.GetDpi(ventana).DpiScaleX);
        _diccionario = RecursosDeTokens.Medidas(Actuales);
        ventana.Resources.MergedDictionaries.Add(_diccionario);
        ventana.SourceInitialized += (_, _) => Poner(VisualTreeHelper.GetDpi(ventana).DpiScaleX);
        ventana.DpiChanged += (_, e) => Poner(e.NewDpi.DpiScaleX);
    }

    /// <summary>Engancha las medidas a una ventana (una vez por ventana).</summary>
    public static MedidasDeVentana Enganchar(Window ventana, Tokens tokens) => new(ventana, tokens);

    /// <summary>Las medidas de ahora, con su escala y su P.</summary>
    public MedidasRedondeadas Actuales { get; private set; }

    /// <summary>Han cambiado la escala y el diccionario (después de DpiChanged).</summary>
    public event EventHandler? Cambio;

    private void Poner(double escala)
    {
        if (escala == Actuales.Escala) return;
        Actuales = MedidasRedondeadas.Calcular(_tokens, escala);
        var nuevo = RecursosDeTokens.Medidas(Actuales);
        var lista = _ventana.Resources.MergedDictionaries;
        var i = lista.IndexOf(_diccionario);
        if (i >= 0) lista[i] = nuevo;
        else lista.Add(nuevo);
        _diccionario = nuevo;
        Cambio?.Invoke(this, EventArgs.Empty);
    }
}
