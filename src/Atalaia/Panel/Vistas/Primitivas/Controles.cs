using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Atalaia.Panel.Vistas.Primitivas;

// Los controles de Ajustes (40-pantallas.css, «Controles»): interruptor, campo de texto, segmentos y teclas del atajo,
// con los marcos de un píxel de arte de la página. Colores y medidas, solo de los recursos.

/// <summary>
/// La repisa de las tarjetas de Ajustes y de las teclas del atajo (<c>.pantalla-repisa</c>, <c>.pantalla-tecla</c>): la
/// forma escalonada del hijo, bajada <see cref="Bajada"/> DIP y pintada debajo. Ocupa el alto del hijo más la bajada
/// (el <c>margin-bottom</c> de la tarjeta).
/// </summary>
public sealed class Repisa : Decorator
{
    public static readonly DependencyProperty PincelProperty = DependencyProperty.Register(
        nameof(Pincel), typeof(Brush), typeof(Repisa), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EscalonProperty = DependencyProperty.Register(
        nameof(Escalon), typeof(double), typeof(Repisa), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PasosProperty = DependencyProperty.Register(
        nameof(Pasos), typeof(int), typeof(Repisa), new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BajadaProperty = DependencyProperty.Register(
        nameof(Bajada), typeof(double), typeof(Repisa), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Pincel { get => (Brush?)GetValue(PincelProperty); set => SetValue(PincelProperty, value); }

    public double Escalon { get => (double)GetValue(EscalonProperty); set => SetValue(EscalonProperty, value); }

    public int Pasos { get => (int)GetValue(PasosProperty); set => SetValue(PasosProperty, value); }

    public double Bajada { get => (double)GetValue(BajadaProperty); set => SetValue(BajadaProperty, value); }

    protected override Size MeasureOverride(Size c)
    {
        if (Child is null) return new Size(0, Bajada);
        Child.Measure(new Size(c.Width, Math.Max(0, c.Height - Bajada)));
        return new Size(Child.DesiredSize.Width, Child.DesiredSize.Height + Bajada);
    }

    protected override Size ArrangeOverride(Size s)
    {
        Child?.Arrange(new Rect(0, 0, s.Width, Math.Max(0, s.Height - Bajada)));
        return s;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Pincel is null || Bajada <= 0) return;
        var r = new Rect(0, Bajada, RenderSize.Width, Math.Max(0, RenderSize.Height - Bajada));
        if (Escalonado.Forma(r, Escalon, Pasos) is { } g) dc.DrawGeometry(Pincel, null, g);
    }
}

/// <summary>
/// El interruptor (<c>.pantalla-interruptor</c>, <c>role="switch"</c>): 16 × 8 píxeles de arte con marco y un mando de
/// 4 × 4 que cruza en los saltos del movimiento <c>interruptor</c>. Encendido, del color del botón principal. Está dentro
/// de una tarjeta: apagado, su fondo es el de la tarjeta. El Narrador lo lee como un botón de alternancia.
/// </summary>
public sealed class Interruptor : BotonPixel
{
    public static readonly DependencyProperty ActivoProperty = DependencyProperty.Register(
        nameof(Activo), typeof(bool), typeof(Interruptor), new FrameworkPropertyMetadata(false, (d, e) => ((Interruptor)d).AlCambiarActivo((bool)e.OldValue, (bool)e.NewValue)));

    // Dónde está el mando: 0, apagado; 1, encendido. Se anima a saltos.
    private static readonly DependencyProperty PosicionProperty = DependencyProperty.Register(
        "Posicion", typeof(double), typeof(Interruptor), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public Interruptor()
    {
        ConTransicion = false;
        this.ConPixel(WidthProperty, "interruptor-ancho").ConPixel(HeightProperty, "interruptor-alto");
        this.ConPixel(EscalonProperty, "ficha-escalon").ConPixel(GrosorMarcoProperty, "control-marco");
        this.ConPixel(GrosorFocoProperty, "foco-grosor").ConPincel(ColorFocoProperty, "foco");
        PonerColores();
    }

    public bool Activo { get => (bool)GetValue(ActivoProperty); set => SetValue(ActivoProperty, value); }

    /// <summary>Lo ha cambiado el usuario (clic, Espacio o el Narrador). No salta al ponerlo desde el código.</summary>
    public event EventHandler<bool>? Cambiado;

    protected override void OnClick()
    {
        base.OnClick();
        Activo = !Activo;
        Cambiado?.Invoke(this, Activo);
    }

    private void AlCambiarActivo(bool antes, bool ahora)
    {
        PonerColores();
        var destino = ahora ? 1.0 : 0.0;
        var m = IsLoaded && Movimientos.Duracion(this, "interruptor") > TimeSpan.Zero ? Movimientos.De(this, "interruptor") : null;
        if (m is null || m.Pasos <= 0)
        {
            BeginAnimation(PosicionProperty, null);
            SetValue(PosicionProperty, destino);
        }
        else
        {
            // Como steps(n) de CSS: se queda donde estaba y salta al final de cada tramo.
            var desde = (double)GetValue(PosicionProperty);
            var a = new DoubleAnimationUsingKeyFrames { Duration = m.Duracion, FillBehavior = FillBehavior.HoldEnd };
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(desde, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            for (var k = 1; k <= m.Pasos; k++)
                a.KeyFrames.Add(new DiscreteDoubleKeyFrame(desde + (destino - desde) * k / m.Pasos, KeyTime.FromTimeSpan(m.Duracion * k / m.Pasos)));
            SetValue(PosicionProperty, destino);
            BeginAnimation(PosicionProperty, a, HandoffBehavior.SnapshotAndReplace);
        }
        if (UIElementAutomationPeer.FromElement(this) is ParDeInterruptor par)
            par.RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty, Estado(antes), Estado(ahora));
    }

    private void PonerColores()
    {
        if (Activo)
        {
            this.ConPincel(MarcoProperty, "boton-primario-fondo").ConPincel(MarcoEncimaProperty, "boton-primario-hover");
            this.ConPincel(FondoProperty, "boton-primario-fondo").ConPincel(FondoEncimaProperty, "boton-primario-hover");
        }
        else
        {
            this.ConPincel(MarcoProperty, "texto-tenue");
            ClearValue(MarcoEncimaProperty);
            this.ConPincel(FondoProperty, "tarjeta-fondo").ConPincel(FondoEncimaProperty, "boton-hover");
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var mando = Recursos.BuscarPixel(this, "interruptor-mando");
        if (mando <= 0) return;
        // Apagado, a (alto − mando) / 2 del borde; encendido, a lo mismo del otro lado: siempre en píxeles de arte.
        double desde = (RenderSize.Height - mando) / 2, hasta = RenderSize.Width - mando - desde;
        var x = desde + (hasta - desde) * (double)GetValue(PosicionProperty);
        var color = Activo ? "boton-primario-texto" : IsMouseOver && IsEnabled ? "texto" : "texto-suave";
        if (Recursos.BuscarPincel(this, color) is { } pincel) dc.DrawRectangle(pincel, null, new Rect(x, desde, mando, mando));
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ParDeInterruptor(this);

    private static ToggleState Estado(bool activo) => activo ? ToggleState.On : ToggleState.Off;

    private sealed class ParDeInterruptor(Interruptor interruptor) : ButtonAutomationPeer(interruptor), IToggleProvider
    {
        public ToggleState ToggleState => Estado(interruptor.Activo);

        public void Toggle()
        {
            if (interruptor.IsEnabled) interruptor.OnClick();
        }

        // Se alterna, no se invoca (como el ToggleSwitch de Windows).
        public override object GetPattern(PatternInterface patron) =>
            patron == PatternInterface.Toggle ? this : patron == PatternInterface.Invoke ? null! : base.GetPattern(patron);

        protected override string GetLocalizedControlTypeCore() => "interruptor";
    }
}

/// <summary>
/// El campo de texto (<c>.pantalla-campo</c>): hundido, con el fondo del panel y un marco de un píxel de arte que se
/// aclara al pasar y toma el color del foco al escribir. Mide <see cref="AnchoBase"/> si cabe (<c>flex: 0 1 campo-ancho</c>).
/// </summary>
public sealed class CampoPixel : TextBox
{
    public static readonly DependencyProperty AnchoBaseProperty = DependencyProperty.Register(
        nameof(AnchoBase), typeof(double), typeof(CampoPixel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private readonly bool _variasLineas;
    private FormaEscalonada? _forma;
    private TextBlock? _ejemplo;

    static CampoPixel()
    {
        // Sin estilo del sistema: la forma escalonada y, dentro, el texto.
        DefaultStyleKeyProperty.OverrideMetadata(typeof(CampoPixel), new FrameworkPropertyMetadata(typeof(CampoPixel)));
        var forma = new FrameworkElementFactory(typeof(FormaEscalonada), "PART_Forma");
        var texto = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        texto.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        texto.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        texto.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        texto.SetValue(FocusableProperty, false);
        // El ejemplo, en gris y en el sitio del texto (que deja 2 DIP a cada lado).
        var ejemplo = new FrameworkElementFactory(typeof(TextBlock), "PART_Ejemplo");
        ejemplo.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        ejemplo.SetValue(MarginProperty, new Thickness(2, 0, 2, 0));
        ejemplo.SetValue(IsHitTestVisibleProperty, false);
        ejemplo.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        var hueco = new FrameworkElementFactory(typeof(Grid), "PART_Hueco");
        hueco.AppendChild(texto);
        hueco.AppendChild(ejemplo);
        forma.AppendChild(hueco);
        var plantilla = new ControlTemplate(typeof(CampoPixel)) { VisualTree = forma };
        plantilla.Seal();
        TemplateProperty.OverrideMetadata(typeof(CampoPixel), new FrameworkPropertyMetadata(plantilla));
        FocusVisualStyleProperty.OverrideMetadata(typeof(CampoPixel), new FrameworkPropertyMetadata(null));
    }

    public CampoPixel() : this(variasLineas: false) { }

    /// <param name="variasLineas">Todo el ancho, el texto partido en líneas e Intro escribe una; si no cabe, con su barra.</param>
    public CampoPixel(bool variasLineas)
    {
        _variasLineas = variasLineas;
        BorderThickness = new Thickness(0);
        Background = Brushes.Transparent;
        SelectionOpacity = 1;
        this.Fuente("texto").ConPincel(ForegroundProperty, "texto").ConPincel(CaretBrushProperty, "texto");
        this.ConPincel(SelectionBrushProperty, "boton-primario-fondo").ConPincel(SelectionTextBrushProperty, "boton-primario-texto");
        if (variasLineas)
        {
            TextWrapping = TextWrapping.Wrap;
            AcceptsReturn = true;
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        }
        else this.ConMedida(HeightProperty, "campo-alto").ConMedida(AnchoBaseProperty, "campo-ancho");
    }

    public double AnchoBase { get => (double)GetValue(AnchoBaseProperty); set => SetValue(AnchoBaseProperty, value); }

    /// <summary>Lo que se ve en gris mientras está vacío. El Narrador lo tiene como ayuda del campo.</summary>
    public string Ejemplo
    {
        get;
        set
        {
            field = value;
            AutomationProperties.SetHelpText(this, value);
            PonerEjemplo();
        }
    } = "";

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _forma = GetTemplateChild("PART_Forma") as FormaEscalonada;
        _ejemplo = GetTemplateChild("PART_Ejemplo") as TextBlock;
        _ejemplo?.Tinta("texto-suave");
        PonerEjemplo();
        if (_forma is null) return;
        _forma.Pasos = 1;
        _forma.ConPixel(FormaEscalonada.EscalonProperty, "ficha-escalon").ConPixel(FormaEscalonada.GrosorProperty, "control-marco")
            .ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "espaciado-3").ConMedida(FormaEscalonada.RellenoDerechoProperty, "espaciado-3")
            .ConPincel(FormaEscalonada.FondoProperty, "panel-fondo");
        PonerMarco();
        if (!_variasLineas) return;
        _forma.ConMedida(FormaEscalonada.RellenoArribaProperty, "espaciado-2").ConMedida(FormaEscalonada.RellenoAbajoProperty, "espaciado-2");
        if (_ejemplo is not null) (_ejemplo.TextWrapping, _ejemplo.VerticalAlignment) = (TextWrapping.Wrap, VerticalAlignment.Top);
        if (GetTemplateChild("PART_ContentHost") is not ScrollViewer vista || GetTemplateChild("PART_Hueco") is not Grid hueco) return;
        vista.VerticalAlignment = VerticalAlignment.Stretch;
        // En el relleno de la derecha: no le quita sitio al texto.
        hueco.Children.Add(new BarraFina(vista, "texto-tenue") { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -5, 0) });
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == IsMouseOverProperty || e.Property == IsKeyboardFocusWithinProperty) PonerMarco();
        else if (e.Property == TextProperty) PonerEjemplo();
    }

    private void PonerEjemplo()
    {
        if (_ejemplo is null) return;
        _ejemplo.Text = Ejemplo;
        _ejemplo.Visibility = Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PonerMarco() =>
        _forma?.ConPincel(FormaEscalonada.MarcoProperty, IsKeyboardFocusWithin ? "foco" : IsMouseOver ? "texto-suave" : "texto-tenue");

    protected override Size MeasureOverride(Size c)
    {
        var s = base.MeasureOverride(c);
        return AnchoBase > 0 ? new Size(Math.Min(AnchoBase, c.Width), s.Height) : s;
    }
}

/// <summary>
/// Opciones en segmentos (<c>.pantalla-segmentos</c>, un grupo de radio): un marco de control con un botón por opción; la
/// elegida, del color del botón principal. Solo la elegida está en el orden del tabulador; ←/→ (o ↑/↓) eligen la de al
/// lado (<c>radios()</c> de la página).
/// </summary>
public sealed class Segmentos : FormaEscalonada
{
    private readonly List<Segmento> _opciones = [];
    private int _elegido = -1;

    public Segmentos(IReadOnlyList<string> textos)
    {
        Pasos = 1;
        this.ConPixel(EscalonProperty, "ficha-escalon").ConPixel(GrosorProperty, "control-marco")
            .ConPincel(MarcoProperty, "texto-tenue").ConPincel(FondoProperty, "tarjeta-fondo").ConMedida(HeightProperty, "campo-alto");
        var fila = new Fila();
        for (var i = 0; i < textos.Count; i++)
        {
            var b = new Segmento(this, i, textos.Count) { Content = Recursos.Texto(textos[i], "ficha", recortar: false), ConTransicion = false };
            b.Relleno("espaciado-4", null, "espaciado-4").ConPixel(BotonPixel.EscalonProperty, "ficha-escalon");
            b.ConPixel(BotonPixel.GrosorFocoProperty, "foco-grosor").ConPincel(BotonPixel.ColorFocoProperty, "foco");
            AutomationProperties.SetName(b, textos[i]);
            var indice = i;
            b.Click += (_, _) => Elegir(indice, enfocar: false, avisar: true);
            _opciones.Add(b);
            fila.Children.Add(b);
        }
        Child = fila;
        PreviewKeyDown += AlPulsarTecla;
    }

    /// <summary>Los botones, en orden.</summary>
    public IReadOnlyList<BotonPixel> Opciones => _opciones;

    /// <summary>La opción elegida. Ponerla desde el código no avisa.</summary>
    public int Elegido
    {
        get => _elegido;
        set => Elegir(value, enfocar: false, avisar: false);
    }

    public BotonPixel? BotonElegido => _elegido >= 0 ? _opciones[_elegido] : null;

    /// <summary>El usuario ha elegido otra opción.</summary>
    public event EventHandler<int>? Cambiado;

    private void Elegir(int i, bool enfocar, bool avisar)
    {
        if (i < 0 || i >= _opciones.Count) return;
        var antes = _elegido;
        _elegido = i;
        for (var k = 0; k < _opciones.Count; k++) _opciones[k].Poner(k == i);
        if (enfocar)
        {
            _opciones[i].Focus();
            _opciones[i].MostrarFoco(true);
        }
        if (avisar && antes != i) Cambiado?.Invoke(this, i);
    }

    private void AlPulsarTecla(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        var d = e.Key switch { Key.Right or Key.Down => 1, Key.Left or Key.Up => -1, _ => 0 };
        var i = _opciones.FindIndex(b => b.IsKeyboardFocused);
        if (d == 0 || i < 0) return;
        e.Handled = true;
        Elegir((i + d + _opciones.Count) % _opciones.Count, enfocar: true, avisar: true);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ParDeGrupo(this);

    private sealed class Segmento(Segmentos grupo, int indice, int total) : BotonPixel
    {
        public Segmentos Grupo { get; } = grupo;

        public int Indice { get; } = indice;

        public int Total { get; } = total;

        public bool Elegido { get; private set; }

        public void Poner(bool elegido)
        {
            var cambia = Elegido != elegido;
            Elegido = elegido;
            IsTabStop = elegido;
            if (elegido)
            {
                this.ConPincel(FondoProperty, "boton-primario-fondo").ConPincel(FondoEncimaProperty, "boton-primario-fondo");
                this.ConPincel(TintaProperty, "boton-primario-texto").ConPincel(TintaEncimaProperty, "boton-primario-texto");
            }
            else
            {
                ClearValue(FondoProperty);
                this.ConPincel(FondoEncimaProperty, "boton-hover").ConPincel(TintaProperty, "texto-suave").ConPincel(TintaEncimaProperty, "texto");
            }
            if (cambia && UIElementAutomationPeer.FromElement(this) is ParDeSegmento par)
                par.RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, !elegido, elegido);
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new ParDeSegmento(this);

        private sealed class ParDeSegmento(Segmento s) : ButtonAutomationPeer(s), ISelectionItemProvider
        {
            public bool IsSelected => s.Elegido;

            public IRawElementProviderSimple? SelectionContainer =>
                CreatePeerForElement(s.Grupo) is { } p ? ProviderFromPeer(p) : null;

            public void Select() => s.Grupo.Elegir(s.Indice, enfocar: false, avisar: true);

            public void AddToSelection() => Select();

            // Un grupo de radio no se queda sin elegida.
            public void RemoveFromSelection() { }

            public override object GetPattern(PatternInterface patron) =>
                patron == PatternInterface.SelectionItem ? this : patron == PatternInterface.Invoke ? null! : base.GetPattern(patron);

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.RadioButton;

            protected override int GetPositionInSetCore() => s.Indice + 1;

            protected override int GetSizeOfSetCore() => s.Total;
        }
    }
}

/// <summary>Un grupo con nombre para el Narrador (<c>role="group"</c> con su etiqueta): el orden, el atajo, una sección.</summary>
public sealed class Grupo : Decorator
{
    public Grupo(UIElement hijo, string nombre)
    {
        Child = hijo;
        AutomationProperties.SetName(this, nombre);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ParDeGrupo(this);
}

internal sealed class ParDeGrupo(FrameworkElement elemento) : FrameworkElementAutomationPeer(elemento)
{
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

    protected override bool IsControlElementCore() => true;
}

/// <summary>Las teclas del atajo (<c>.pantalla-tecla</c>).</summary>
public static class Teclas
{
    /// <summary>Una tecla: marco y fondo de tarjeta, repisa debajo, el nombre centrado y como mínimo cuadrada.</summary>
    public static FrameworkElement Tecla(string texto)
    {
        var t = Recursos.Texto(texto, "ficha", recortar: false);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        var forma = new FormaEscalonada { Pasos = 1, Child = t };
        forma.ConPixel(FormaEscalonada.EscalonProperty, "ficha-escalon").ConPixel(FormaEscalonada.GrosorProperty, "tarjeta-marco")
            .ConPincel(FormaEscalonada.MarcoProperty, "tarjeta-marco").ConPincel(FormaEscalonada.FondoProperty, "tarjeta-fondo")
            .ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "espaciado-2").ConMedida(FormaEscalonada.RellenoDerechoProperty, "espaciado-2")
            .ConMedida(FrameworkElement.HeightProperty, "tecla-alto").ConMedida(FrameworkElement.MinWidthProperty, "tecla-alto");
        var repisa = new Repisa { Pasos = 1, Child = forma };
        repisa.ConPixel(Repisa.EscalonProperty, "ficha-escalon").ConPixel(Repisa.BajadaProperty, "tarjeta-repisa").ConPincel(Repisa.PincelProperty, "tarjeta-repisa");
        return repisa.Tinta("texto");
    }
}
