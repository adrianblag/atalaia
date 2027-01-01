using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Motor;
using Atalaia.Panel.Ventana;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Atalaia.Aldea;
using Atalaia.Tests.Motor;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>Una fuente de estado que publica lo que se le ponga.</summary>
internal sealed class FuenteQueCambia(Instantanea inicial) : IFuenteDeEstado
{
    private Instantanea _ahora = inicial;

    public Instantanea Instantanea
    {
        get => _ahora;
        set { _ahora = value; Cambio?.Invoke(this, value); }
    }

    public event EventHandler<Instantanea>? Cambio;

    public void Dispose()
    {
    }
}

/// <summary>
/// El panel entero sin su ventana: la vista, sus capas y lo que hace la ventana al mostrarse, ocultarse y con Esc. Cuelga de
/// una ventana de solo mensajes, que no sale en ningún sitio: con ella hay foco, <c>IsVisible</c> y <c>Loaded</c>.
/// </summary>
internal sealed class PanelDePrueba : IAnfitrionDelPanel, IDisposable
{
    private readonly HwndSource _fuente;
    private readonly double _escala;
    private readonly PilaDeCapas _capas;
    private readonly MotorDePrueba _motor;

    public PanelDePrueba(AccionesDelPanel acciones, IReadOnlyList<Cuenta> cuentas, AppsDelEquipo? apps = null, Action<EntornoDeAjustes>? entorno = null,
        bool primerosPasos = true, Tema tema = Tema.Claro, int alto = 700, double escala = 1, DateTimeOffset? ahora = null)
    {
        _escala = escala;
        var contrato = MotorDePrueba.Contrato;
        _motor = new MotorDePrueba(ModoAnimaciones.Nunca, ahora ?? new DateTimeOffset(2026, 12, 3, 12, 41, 0, TimeSpan.Zero), TimeZoneInfo.Utc);
        _motor.MotorDelDiorama.Tema = tema;
        _motor.MotorDelDiorama.Epoca = Epocas.De(DateOnly.FromDateTime(_motor.Tiempo.GetUtcNow().DateTime)).ConGorros(contrato);
        Almacen.Cambiar(a => a with { General = a.General with { PrimerosPasos = primerosPasos, MascotaVista = true } });
        Estado = new FuenteQueCambia(new Instantanea([.. cuentas]) { Apps = apps });
        Entorno.Apps = apps;
        Entorno.Cuentas = [.. cuentas.Where(c => !c.Terminal).Select(Ficha)];
        entorno?.Invoke(Entorno);
        AltoMaximo = alto;
        Raiz.Resources = RecursosDePrueba.Crear(contrato, tema, escala);
        ContextoDeVista.SetTema(Raiz, tema);
        ContextoDeVista.SetContrato(Raiz, contrato);
        ContextoDeVista.SetArte(Raiz, _motor.MotorDelDiorama);
        Raiz.SetResourceReference(TextElement.ForegroundProperty, NombresDeRecurso.Pincel("texto"));
        _capas = new PilaDeCapas(Raiz, Raiz);
        Vista = new VistaPanel(Estado, acciones, _motor.MotorDelDiorama, contrato, this, Almacen, Entorno, _motor.Tiempo, TimeZoneInfo.Utc) { Width = 360, VerticalAlignment = VerticalAlignment.Top };
        ContextoDeVista.SetTema(Vista, tema);
        Raiz.Children.Add(Vista);
        VisualTreeHelper.SetRootDpi(Raiz, new DpiScale(escala, escala));
        _fuente = new HwndSource(new HwndSourceParameters("panel-de-prueba") { ParentWindow = new IntPtr(-3), WindowStyle = 0, Width = 360, Height = alto })
        {
            RootVisual = Raiz, SizeToContent = SizeToContent.Manual,
        };
        // La ventana le pone la escala de esta pantalla; las pruebas, la suya.
        VisualTreeHelper.SetRootDpi(Raiz, new DpiScale(escala, escala));
        Medir();
        Asentar();
    }

    public Grid Raiz { get; } = new() { Width = 360, UseLayoutRounding = true, SnapsToDevicePixels = true };

    public VistaPanel Vista { get; }

    public AlmacenDeAjustes Almacen { get; } = new(null);

    public EntornoDeAjustes Entorno { get; } = new();

    public FuenteQueCambia Estado { get; }

    public double AltoMaximo { get; }

    public int Capas => _capas.Capas;

    public event EventHandler? AltoMaximoCambiado { add { } remove { } }

    public event EventHandler<PanelMostradoEventArgs>? Mostrado;

    public event EventHandler? Ocultado;

    public static FichaDeCuenta Ficha(Cuenta c) => new()
    {
        Id = c.Id, App = c.App, Nombre = c.Nombre, NombrePorDefecto = c.Nombre, Sala = c.Sala, Oculta = false, EstadoApp = c.EstadoApp, Preparacion = c.Preparacion,
        SesionDeUso = c.SesionDeUso, Complemento = c.Complemento, SegundoPlano = c.App == AppDeCuenta.Claude ? true : null,
    };

    /// <summary>Publica las cuentas como lo hace la app: las tarjetas y las fichas.</summary>
    public void Poner(params Cuenta[] cuentas)
    {
        Entorno.Cuentas = [.. cuentas.Select(Ficha)];
        Estado.Instantanea = Estado.Instantanea with { Cuentas = [.. cuentas] };
        Asentar();
    }

    public void Mostrar()
    {
        Mostrado?.Invoke(this, new PanelMostradoEventArgs(DateTimeOffset.UtcNow));
        Asentar();
    }

    /// <summary>Como la ventana: fuera capas y vista, y avisa.</summary>
    public void Ocultar()
    {
        _capas.Vaciar();
        Ocultado?.Invoke(this, EventArgs.Empty);
        Asentar();
    }

    public void Escape()
    {
        if (!_capas.Escape()) Ocultar();
        Asentar();
    }

    public Action PonerCapa(UIElement nodo, bool foco = true) => _capas.Poner(nodo, foco);

    public void CerrarCapas() => _capas.CerrarCapas();

    public void AbrirVista(Action volver) => _capas.AbrirVista(volver);

    public bool Volver() => _capas.Volver();

    /// <summary>Pasa el tiempo; si con él cambia la época, el motor se entera y la vista también, como en la app.</summary>
    public void Pasar(TimeSpan cuanto)
    {
        _motor.Tiempo.Ms += cuanto.TotalMilliseconds;
        _motor.MotorDelDiorama.Epoca = Epocas.De(DateOnly.FromDateTime(_motor.Tiempo.GetUtcNow().DateTime)).ConGorros(MotorDePrueba.Contrato);
        Vista.MirarLaEpoca();
        Asentar();
    }

    public void Asentar()
    {
        HiloSta.Vaciar();
        Medir();
        HiloSta.Vaciar();
    }

    // A 360 de ancho sea cual sea la escala de esta pantalla, que es la de la ventana.
    private void Medir()
    {
        Raiz.Measure(new Size(360, AltoMaximo));
        Raiz.Arrange(new Rect(0, 0, 360, AltoMaximo));
        Raiz.UpdateLayout();
    }

    public List<string> Textos(DependencyObject? de = null) =>
        [.. AyudasDeVistas.Descendientes<TextBlock>(de ?? Raiz).Where(AyudasDeVistas.SeVe).Select(t => t.Text)];

    /// <summary>El botón a la vista con ese rótulo.</summary>
    public BotonPixel Boton(string rotulo, DependencyObject? de = null) =>
        AyudasDeVistas.Descendientes<BotonPixel>(de ?? Raiz).First(b => AyudasDeVistas.SeVe(b) && Rotulo(b) == rotulo);

    public bool HayBoton(string rotulo, DependencyObject? de = null) =>
        AyudasDeVistas.Descendientes<BotonPixel>(de ?? Raiz).Any(b => AyudasDeVistas.SeVe(b) && Rotulo(b) == rotulo);

    private static string? Rotulo(BotonPixel b) => b.Content is TextBlock t ? t.Text : b.Content as string;

    public void Pulsar(string rotulo, DependencyObject? de = null)
    {
        AyudasDeVistas.Pulsar(Boton(rotulo, de));
        Asentar();
    }

    public BitmapSource Foto()
    {
        var alto = Capas > 0 ? Raiz.ActualHeight : Vista.ActualHeight;
        var fondo = new DrawingVisual();
        using (var dc = fondo.RenderOpen()) dc.DrawRectangle((Brush)Raiz.FindResource(NombresDeRecurso.Pincel("panel-fondo")), null, new Rect(0, 0, 360, alto));
        var b = new RenderTargetBitmap((int)(360 * _escala), (int)Math.Ceiling(alto * _escala), 96 * _escala, 96 * _escala, PixelFormats.Pbgra32);
        b.Render(fondo);
        b.Render(Raiz);
        b.Freeze();
        return b;
    }

    public void Guardar(string ruta)
    {
        using var f = File.Create(ruta);
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(Foto()) } }.Save(f);
    }

    public void Dispose()
    {
        _fuente.Dispose();
        Almacen.Dispose();
        _motor.Dispose();
    }
}
