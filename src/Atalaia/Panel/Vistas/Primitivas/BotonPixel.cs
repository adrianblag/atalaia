using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>
/// El botón de la interfaz: un <see cref="Button"/> (teclado, clic y Narrador de serie) que pinta él mismo su fondo
/// escalonado, su marco y su anillo de foco, con los colores de cada estado (normal, encima, pulsado y desactivado). Los
/// cambios de color pasan con el movimiento <c>boton</c>. El anillo sale solo con el foco de teclado (<c>:focus-visible</c>).
/// Los estilos de cada clase de botón de la página (<c>.ibtn</c>, <c>.tbtn</c>, <c>.pildora</c>, <c>.bprim</c>, <c>.s</c>,
/// enlaces, segmentos…) están en <see cref="Botones"/>.
/// </summary>
public class BotonPixel : Button
{
    public static readonly DependencyProperty FondoProperty = Color(nameof(Fondo));
    public static readonly DependencyProperty FondoEncimaProperty = Color(nameof(FondoEncima));
    public static readonly DependencyProperty FondoPulsadoProperty = Color(nameof(FondoPulsado));
    public static readonly DependencyProperty TintaProperty = Color(nameof(Tinta));
    public static readonly DependencyProperty TintaEncimaProperty = Color(nameof(TintaEncima));
    public static readonly DependencyProperty TintaPulsadaProperty = Color(nameof(TintaPulsada));
    public static readonly DependencyProperty TintaDesactivadaProperty = Color(nameof(TintaDesactivada));
    public static readonly DependencyProperty MarcoProperty = Color(nameof(Marco));
    public static readonly DependencyProperty MarcoEncimaProperty = Color(nameof(MarcoEncima));

    /// <summary>Grosor del marco en DIP (<c>Pixel.ControlMarco</c>); 0, sin marco.</summary>
    public static readonly DependencyProperty GrosorMarcoProperty = DependencyProperty.Register(
        nameof(GrosorMarco), typeof(double), typeof(BotonPixel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Lado del escalón de las esquinas en DIP (<c>Pixel.FichaEscalon</c>); 0, esquinas rectas (filas de sesión).</summary>
    public static readonly DependencyProperty EscalonProperty = DependencyProperty.Register(
        nameof(Escalon), typeof(double), typeof(BotonPixel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Grosor del anillo de foco en DIP (<c>Pixel.FocoGrosor</c>); 0, sin anillo (la tarjeta pinta su marco).</summary>
    public static readonly DependencyProperty GrosorFocoProperty = DependencyProperty.Register(
        nameof(GrosorFoco), typeof(double), typeof(BotonPixel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ColorFocoProperty = DependencyProperty.Register(
        nameof(ColorFoco), typeof(Brush), typeof(BotonPixel), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Subraya los textos del botón con el ratón encima (píldoras y enlaces).</summary>
    public static readonly DependencyProperty SubrayarEncimaProperty = DependencyProperty.Register(
        nameof(SubrayarEncima), typeof(bool), typeof(BotonPixel), new FrameworkPropertyMetadata(false, (d, _) => ((BotonPixel)d).Actualizar()));

    private static readonly DependencyPropertyKey FocoVisiblePropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(FocoVisible), typeof(bool), typeof(BotonPixel), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Tiene el foco y llegó con el teclado: se pinta el anillo (o, en la tarjeta, su marco).</summary>
    public static readonly DependencyProperty FocoVisibleProperty = FocoVisiblePropertyKey.DependencyProperty;

    private readonly ColorAnimado _fondo = new(), _marco = new(), _tinta = new();
    private bool _pintado, _subrayado;

    static BotonPixel()
    {
        // Sin estilo del tema del sistema: la plantilla es solo el contenido con su relleno; el resto lo pinta OnRender.
        DefaultStyleKeyProperty.OverrideMetadata(typeof(BotonPixel), new FrameworkPropertyMetadata(typeof(BotonPixel)));
        var contenido = new FrameworkElementFactory(typeof(ContentPresenter));
        contenido.SetValue(MarginProperty, new TemplateBindingExtension(PaddingProperty));
        contenido.SetValue(HorizontalAlignmentProperty, new TemplateBindingExtension(HorizontalContentAlignmentProperty));
        contenido.SetValue(VerticalAlignmentProperty, new TemplateBindingExtension(VerticalContentAlignmentProperty));
        contenido.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        var plantilla = new ControlTemplate(typeof(BotonPixel)) { VisualTree = contenido };
        plantilla.Seal();
        TemplateProperty.OverrideMetadata(typeof(BotonPixel), new FrameworkPropertyMetadata(plantilla));
        FocusVisualStyleProperty.OverrideMetadata(typeof(BotonPixel), new FrameworkPropertyMetadata(null));
        HorizontalContentAlignmentProperty.OverrideMetadata(typeof(BotonPixel), new FrameworkPropertyMetadata(HorizontalAlignment.Center));
        VerticalContentAlignmentProperty.OverrideMetadata(typeof(BotonPixel), new FrameworkPropertyMetadata(VerticalAlignment.Center));
    }

    public BotonPixel() => EntradaReciente.Iniciar();

    public Brush? Fondo { get => (Brush?)GetValue(FondoProperty); set => SetValue(FondoProperty, value); }
    public Brush? FondoEncima { get => (Brush?)GetValue(FondoEncimaProperty); set => SetValue(FondoEncimaProperty, value); }
    public Brush? FondoPulsado { get => (Brush?)GetValue(FondoPulsadoProperty); set => SetValue(FondoPulsadoProperty, value); }
    public Brush? Tinta { get => (Brush?)GetValue(TintaProperty); set => SetValue(TintaProperty, value); }
    public Brush? TintaEncima { get => (Brush?)GetValue(TintaEncimaProperty); set => SetValue(TintaEncimaProperty, value); }
    public Brush? TintaPulsada { get => (Brush?)GetValue(TintaPulsadaProperty); set => SetValue(TintaPulsadaProperty, value); }
    public Brush? TintaDesactivada { get => (Brush?)GetValue(TintaDesactivadaProperty); set => SetValue(TintaDesactivadaProperty, value); }
    public Brush? Marco { get => (Brush?)GetValue(MarcoProperty); set => SetValue(MarcoProperty, value); }
    public Brush? MarcoEncima { get => (Brush?)GetValue(MarcoEncimaProperty); set => SetValue(MarcoEncimaProperty, value); }
    public double GrosorMarco { get => (double)GetValue(GrosorMarcoProperty); set => SetValue(GrosorMarcoProperty, value); }
    public double Escalon { get => (double)GetValue(EscalonProperty); set => SetValue(EscalonProperty, value); }
    public double GrosorFoco { get => (double)GetValue(GrosorFocoProperty); set => SetValue(GrosorFocoProperty, value); }
    public Brush? ColorFoco { get => (Brush?)GetValue(ColorFocoProperty); set => SetValue(ColorFocoProperty, value); }
    public bool SubrayarEncima { get => (bool)GetValue(SubrayarEncimaProperty); set => SetValue(SubrayarEncimaProperty, value); }
    public bool FocoVisible => (bool)GetValue(FocoVisibleProperty);

    /// <summary>Fuerza el estado «encima» (las escenas fijas de las pruebas y la fila elegida de un menú).</summary>
    public bool? EncimaForzado
    {
        get => _encimaForzado;
        set { _encimaForzado = value; Actualizar(); }
    }

    private bool? _encimaForzado;
    private bool? _desplegado;

    /// <summary>
    /// Si abre un menú, si está abierto (<c>aria-haspopup</c> y <c>aria-expanded</c> del engranaje y del «⋯»): el
    /// Narrador dice «contraído» o «expandido». Null si no abre ninguno.
    /// </summary>
    public bool? Desplegado
    {
        get => _desplegado;
        set
        {
            if (_desplegado == value) return;
            var antes = _desplegado;
            _desplegado = value;
            if (UIElementAutomationPeer.FromElement(this) is ParDeBoton par) par.Avisar(antes, value);
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ParDeBoton(this);

    private sealed class ParDeBoton(BotonPixel boton) : ButtonAutomationPeer(boton), IExpandCollapseProvider
    {
        public override object GetPattern(PatternInterface patron) =>
            patron == PatternInterface.ExpandCollapse && boton._desplegado is not null ? this : base.GetPattern(patron);

        public ExpandCollapseState ExpandCollapseState => Estado(boton._desplegado);

        public void Expand()
        {
            if (boton._desplegado == false) ((IInvokeProvider)this).Invoke();
        }

        // Se cierra con Esc o eligiendo; desde aquí no hay nada que cerrar.
        public void Collapse() { }

        internal void Avisar(bool? antes, bool? ahora) =>
            RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, Estado(antes), Estado(ahora));

        private static ExpandCollapseState Estado(bool? v) => v == true ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;
    }

    private static DependencyProperty Color(string nombre) => DependencyProperty.Register(
        nombre, typeof(Brush), typeof(BotonPixel), new FrameworkPropertyMetadata(null, (d, _) => ((BotonPixel)d).Actualizar()));

    /// <summary>Ha cambiado <see cref="FocoVisible"/> (la tarjeta pinta su marco con el color del foco).</summary>
    public event EventHandler? FocoVisibleCambiado;

    /// <summary>Ha cambiado el ratón encima o el pulsado (la tarjeta sube o baja con su nombre).</summary>
    public event EventHandler? EstadoCambiado;

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == IsMouseOverProperty || e.Property == IsPressedProperty || e.Property == IsEnabledProperty)
        {
            Actualizar();
            EstadoCambiado?.Invoke(this, EventArgs.Empty);
        }
        else if (e.Property == FocoVisibleProperty) FocoVisibleCambiado?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (ReferenceEquals(e.NewFocus, this)) SetValue(FocoVisiblePropertyKey, EntradaReciente.EsTeclado);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        SetValue(FocoVisiblePropertyKey, false);
    }

    /// <summary>Enseña el anillo aunque el foco no llegue del teclado (menús abiertos con el teclado, escenas fijas).</summary>
    public void MostrarFoco(bool visible = true) => SetValue(FocoVisiblePropertyKey, visible && IsKeyboardFocused);

    /// <summary>
    /// Si los colores pasan con el movimiento <c>boton</c>, como los botones del panel. Las filas de los menús y los
    /// controles de Ajustes cambian de golpe, como en la página (40-pantallas.css no les pone transición).
    /// </summary>
    public bool ConTransicion { get; set; } = true;

    private bool Encima => _encimaForzado ?? IsMouseOver;

    private void Actualizar()
    {
        var duracion = _pintado && ConTransicion ? Movimientos.Boton(this) : TimeSpan.Zero;
        var pulsado = IsPressed && IsEnabled;
        var encima = Encima && IsEnabled;
        var fondo = pulsado ? FondoPulsado ?? FondoEncima ?? Fondo : encima ? FondoEncima ?? Fondo : Fondo;
        var marco = encima || pulsado ? MarcoEncima ?? Marco : Marco;
        _fondo.Ir(ColorAnimado.De(fondo), duracion);
        _marco.Ir(ColorAnimado.De(marco), duracion);
        var tinta = !IsEnabled ? TintaDesactivada ?? Tinta : pulsado ? TintaPulsada ?? TintaEncima ?? Tinta : encima ? TintaEncima ?? Tinta : Tinta;
        if (tinta is null) ClearValue(ForegroundProperty);
        else
        {
            _tinta.Ir(ColorAnimado.De(tinta), duracion);
            if (!ReferenceEquals(Foreground, _tinta.Pincel)) Foreground = _tinta.Pincel;
        }
        var subrayar = SubrayarEncima && encima;
        if (subrayar != _subrayado)
        {
            _subrayado = subrayar;
            foreach (var t in Textos(this)) t.TextDecorations = subrayar ? TextDecorations.Underline : null;
        }
        InvalidateVisual();
    }

    private static IEnumerable<TextBlock> Textos(DependencyObject d)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var h = VisualTreeHelper.GetChild(d, i);
            if (h is TextBlock t) yield return t;
            foreach (var x in Textos(h)) yield return x;
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        _pintado = true;
        var r = new Rect(RenderSize);
        if (GrosorMarco > 0 && Marco is not null && Escalonado.Marco(r, Escalon, 1, GrosorMarco) is { } marco) dc.DrawGeometry(_marco.Pincel, null, marco);
        var forma = GrosorMarco > 0 ? Escalonado.Forma(Escalonado.Dentro(r, GrosorMarco), Escalon, 0) : Escalonado.Forma(r, Escalon, Escalon > 0 ? 1 : 0);
        if (forma is not null) dc.DrawGeometry(_fondo.Pincel, null, forma);
        if (FocoVisible && GrosorFoco > 0 && ColorFoco is not null && Escalonado.Anillo(r, GrosorFoco) is { } anillo) dc.DrawGeometry(ColorFoco, null, anillo);
    }
}
