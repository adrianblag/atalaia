using System.Windows;
using System.Windows.Input;
using Atalaia.Diorama;
using Atalaia.Motor;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>
/// Lo que cada elemento de las vistas hereda de su raíz (el panel o una ventana de menú): el arte del motor, el tema y
/// si hay movimiento. Son propiedades adjuntas heredables: basta con ponerlas una vez arriba, y un cambio llega a todos.
/// </summary>
public static class ContextoDeVista
{
    /// <summary>El arte del motor (salas, mini Clawd y glifos). Sin él, los glifos no pintan nada.</summary>
    public static readonly DependencyProperty ArteProperty = DependencyProperty.RegisterAttached(
        "Arte", typeof(IArteDelPanel), typeof(ContextoDeVista),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>El contrato del diorama: medidas de movimiento, glifos y habitaciones.</summary>
    public static readonly DependencyProperty ContratoProperty = DependencyProperty.RegisterAttached(
        "Contrato", typeof(Contrato), typeof(ContextoDeVista),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>El tema del panel (el de la barra): los glifos de color lo usan para elegir su paleta.</summary>
    public static readonly DependencyProperty TemaProperty = DependencyProperty.RegisterAttached(
        "Tema", typeof(Tema), typeof(ContextoDeVista),
        new FrameworkPropertyMetadata(Tema.Claro, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Si la interfaz se mueve (ESQUEMA §13, «Movimiento»): transiciones de color, el parpadeo de «te espera» y el mando de
    /// los interruptores. Es el ajuste «Animaciones» ya resuelto (con «Como Windows», lo que diga Windows).
    /// </summary>
    public static readonly DependencyProperty ConMovimientoProperty = DependencyProperty.RegisterAttached(
        "ConMovimiento", typeof(bool), typeof(ContextoDeVista),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.Inherits));

    public static IArteDelPanel? GetArte(DependencyObject d) => (IArteDelPanel?)d.GetValue(ArteProperty);

    public static void SetArte(DependencyObject d, IArteDelPanel? valor) => d.SetValue(ArteProperty, valor);

    public static Contrato? GetContrato(DependencyObject d) => (Contrato?)d.GetValue(ContratoProperty);

    public static void SetContrato(DependencyObject d, Contrato? valor) => d.SetValue(ContratoProperty, valor);

    public static Tema GetTema(DependencyObject d) => (Tema)d.GetValue(TemaProperty);

    public static void SetTema(DependencyObject d, Tema valor) => d.SetValue(TemaProperty, valor);

    public static bool GetConMovimiento(DependencyObject d) => (bool)d.GetValue(ConMovimientoProperty);

    public static void SetConMovimiento(DependencyObject d, bool valor) => d.SetValue(ConMovimientoProperty, valor);
}

/// <summary>
/// La última entrada fue de teclado o de puntero. El foco solo se pinta si llegó con el teclado (como
/// <c>:focus-visible</c> en la página): con el ratón, un botón pulsado no enseña el anillo.
/// </summary>
public static class EntradaReciente
{
    private static bool _iniciado;

    /// <summary>¿La última entrada (pulsación o clic) fue de teclado?</summary>
    public static bool EsTeclado { get; private set; }

    /// <summary>Empieza a escuchar (una vez por proceso, en el hilo de la interfaz).</summary>
    public static void Iniciar()
    {
        if (_iniciado) return;
        _iniciado = true;
        InputManager.Current.PreNotifyInput += (_, e) =>
        {
            switch (e.StagingItem.Input)
            {
                case KeyEventArgs k when k.RoutedEvent == Keyboard.PreviewKeyDownEvent:
                    EsTeclado = true;
                    break;
                case MouseButtonEventArgs m when m.RoutedEvent == Mouse.PreviewMouseDownEvent:
                case StylusDownEventArgs:
                case TouchEventArgs:
                    EsTeclado = false;
                    break;
            }
        };
    }

    /// <summary>Para las pruebas y las escenas fijas: fuerza el origen de la última entrada.</summary>
    internal static void Forzar(bool teclado) => EsTeclado = teclado;
}
