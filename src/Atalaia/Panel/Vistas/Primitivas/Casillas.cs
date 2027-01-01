using System.Collections.Immutable;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Diorama;
using Atalaia.Mascotas;
using WpfPanel = System.Windows.Controls.Panel;

namespace Atalaia.Panel.Vistas.Primitivas;

// Lo que usa la pantalla «Mascota» de Ajustes: casillas de las que se elige una, la cuadrícula que las reparte, el retrato de
// una mascota y la muestra de un color.

/// <summary>
/// Una opción de una <see cref="Cuadricula"/>: la elegida lleva el marco del color principal. Se elige con un clic, Intro o
/// Espacio (las flechas solo mueven el foco, que elegir cambia algo). El Narrador la lee como un botón de opción.
/// </summary>
public class Casilla : BotonPixel
{
    private readonly string _marco;

    /// <param name="marco">El color del marco sin elegir.</param>
    public Casilla(string nombre, string marco = "tarjeta-marco")
    {
        _marco = marco;
        ConTransicion = false;
        AutomationProperties.SetName(this, nombre);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        this.ConPixel(EscalonProperty, "ficha-escalon").ConPixel(GrosorFocoProperty, "foco-grosor").ConPincel(ColorFocoProperty, "foco");
        this.ConPixel(GrosorMarcoProperty, "control-marco");
        Poner(false);
    }

    /// <summary>Cuál es de las que hay, para el Narrador.</summary>
    public int Indice { get; init; }

    public int Total { get; init; } = 1;

    public bool Elegida { get; private set; }

    public void Poner(bool elegida)
    {
        var cambia = Elegida != elegida;
        Elegida = elegida;
        this.ConPincel(MarcoProperty, elegida ? "boton-primario-fondo" : _marco).ConPincel(MarcoEncimaProperty, elegida ? "boton-primario-fondo" : "texto-tenue");
        this.ConPincel(FondoProperty, elegida ? "boton-hover" : "tarjeta-fondo").ConPincel(FondoEncimaProperty, "boton-hover");
        if (cambia && UIElementAutomationPeer.FromElement(this) is ParDeCasilla par)
            par.RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, !elegida, elegida);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ParDeCasilla(this);

    private sealed class ParDeCasilla(Casilla c) : ButtonAutomationPeer(c), ISelectionItemProvider
    {
        public bool IsSelected => c.Elegida;

        public IRawElementProviderSimple? SelectionContainer => null;

        public void Select()
        {
            if (c.IsEnabled) c.OnClick();
        }

        public void AddToSelection() => Select();

        // Siempre hay una elegida.
        public void RemoveFromSelection() { }

        public override object GetPattern(PatternInterface patron) =>
            patron == PatternInterface.SelectionItem ? this : patron == PatternInterface.Invoke ? null! : base.GetPattern(patron);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.RadioButton;

        protected override int GetPositionInSetCore() => c.Indice + 1;

        protected override int GetSizeOfSetCore() => c.Total;
    }
}

/// <summary>Un color para elegir: su tono, con la luz arriba y la sombra abajo como en los dibujos.</summary>
public sealed class CasillaDeColor : Casilla
{
    private readonly SolidColorBrush[] _tonos;

    /// <param name="tonos">El tono, su luz y su sombra, como en el contrato.</param>
    public CasillaDeColor(string nombre, ImmutableArray<Rgb> tonos) : base(nombre, "panel-fondo")
    {
        ToolTip = nombre;
        _tonos = [.. tonos.Take(3).Select(c =>
        {
            var pincel = new SolidColorBrush(c.ComoColor());
            pincel.Freeze();
            return pincel;
        })];
        this.ConMedida(HeightProperty, "campo-alto");
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var raya = Recursos.BuscarPixel(this, "raya");
        if (raya <= 0) return;
        var r = new Rect(RenderSize);
        r.Inflate(-2 * raya, -2 * raya);
        if (r.IsEmpty) return;
        dc.DrawRectangle(_tonos[0], null, r);
        dc.DrawRectangle(_tonos[1], null, r with { Height = raya });
        dc.DrawRectangle(_tonos[2], null, new Rect(r.Left, r.Bottom - raya, r.Width, raya));
    }
}

/// <summary>
/// Una mascota quieta, a la escala de la ventana, en una caja fija de píxeles de arte. Es decorado: el nombre lo lleva la
/// casilla que la contiene.
/// </summary>
public sealed class RetratoDeMascota : FrameworkElement
{
    private readonly Tamano _caja;
    private readonly int _centro, _pies;
    private BitmapSource? _imagen;
    private double _escala;

    static RetratoDeMascota()
    {
        RenderOptions.BitmapScalingModeProperty.OverrideMetadata(typeof(RetratoDeMascota), new FrameworkPropertyMetadata(BitmapScalingMode.NearestNeighbor));
        IsHitTestVisibleProperty.OverrideMetadata(typeof(RetratoDeMascota), new UIPropertyMetadata(false));
    }

    /// <param name="centro">Dónde va el centro del cuerpo: la bandera, el brazo o el farol piden más sitio a un lado.</param>
    /// <param name="pies">A qué altura de la caja caen los pies; más abajo que ella, se ve de cerca (null, abajo del todo).</param>
    public RetratoDeMascota(Tamano caja, int centro, int? pies = null) => (_caja, _centro, _pies) = (caja, centro, pies ?? caja.Alto);

    public MascotaMontada? Mascota { get; private set; }

    public PoseDeMascota Pose { get; private set; }

    /// <summary>La época del gorro, o null.</summary>
    public string? Epoca { get; private set; }

    public void Poner(MascotaMontada mascota, string? epoca, PoseDeMascota pose = PoseDeMascota.Base)
    {
        if (ReferenceEquals(mascota, Mascota) && epoca == Epoca && pose == Pose) return;
        (Mascota, Epoca, Pose, _imagen) = (mascota, epoca, pose, null);
        InvalidateVisual();
    }

    private double Escala => VisualTreeHelper.GetDpi(this).DpiScaleX;

    protected override Size MeasureOverride(Size disponible) => new(EscalaPixel.ArteEnDip(_caja.Ancho, Escala), EscalaPixel.ArteEnDip(_caja.Alto, Escala));

    protected override void OnDpiChanged(DpiScale antes, DpiScale ahora)
    {
        base.OnDpiChanged(antes, ahora);
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Mascota is not { } mascota || ContextoDeVista.GetArte(this) is not { } arte) return;
        var escala = Escala;
        if (_imagen is null || escala != _escala) (_imagen, _escala) = (arte.Retrato(mascota, Pose, Epoca, _caja, (_centro, _pies), escala), escala);
        // En medio y desde un píxel físico entero, como los glifos
        double w = EscalaPixel.ArteEnDip(_caja.Ancho, escala), h = EscalaPixel.ArteEnDip(_caja.Alto, escala);
        dc.DrawImage(_imagen, new Rect(EscalaPixel.Redondear((RenderSize.Width - w) / 2, escala), EscalaPixel.Redondear((RenderSize.Height - h) / 2, escala), w, h));
    }
}

/// <summary>
/// Casillas iguales en filas: tantas por fila como quepan (hasta <see cref="Maximo"/>), repartidas a lo ancho. El ancho
/// mínimo es el de la que más pide: con la letra grande de Windows, menos por fila.
/// </summary>
public sealed class Cuadricula : WpfPanel
{
    public static readonly DependencyProperty HuecoProperty = DependencyProperty.Register(
        nameof(Hueco), typeof(double), typeof(Cuadricula), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Hueco { get => (double)GetValue(HuecoProperty); set => SetValue(HuecoProperty, value); }

    /// <summary>Cuántas por fila como mucho.</summary>
    public int Maximo { get; init; } = int.MaxValue;

    /// <summary>Cuántas hay en cada fila.</summary>
    public int Columnas { get; private set; } = 1;

    /// <summary>Las casillas por filas, para el teclado.</summary>
    public IEnumerable<IReadOnlyList<Control>> Filas => InternalChildren.OfType<Control>().Chunk(Columnas);

    protected override Size MeasureOverride(Size disponible)
    {
        var n = InternalChildren.Count;
        if (n == 0) return default;
        double minimo = 0, alto = 0;
        foreach (UIElement h in InternalChildren)
        {
            h.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            minimo = Math.Max(minimo, h.DesiredSize.Width);
        }
        var ancho = double.IsInfinity(disponible.Width) ? n * (minimo + Hueco) - Hueco : disponible.Width;
        var paso = minimo + Hueco;
        Columnas = paso > 0 ? Math.Clamp((int)((ancho + Hueco + 0.01) / paso), 1, Maximo) : Math.Min(n, Maximo);
        var celda = Math.Max(0, (ancho - Hueco * (Columnas - 1)) / Columnas);
        foreach (UIElement h in InternalChildren)
        {
            h.Measure(new Size(celda, double.PositiveInfinity));
            alto = Math.Max(alto, h.DesiredSize.Height);
        }
        var filas = (n + Columnas - 1) / Columnas;
        return new Size(ancho, filas * (alto + Hueco) - Hueco);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var n = InternalChildren.Count;
        if (n == 0) return final;
        var filas = (n + Columnas - 1) / Columnas;
        double ancho = Math.Max(0, (final.Width - Hueco * (Columnas - 1)) / Columnas), alto = Math.Max(0, (final.Height - Hueco * (filas - 1)) / filas);
        for (var i = 0; i < n; i++)
            InternalChildren[i].Arrange(new Rect(i % Columnas * (ancho + Hueco), i / Columnas * (alto + Hueco), ancho, alto));
        return final;
    }
}
