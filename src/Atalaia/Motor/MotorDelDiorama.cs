using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Mascotas;

namespace Atalaia.Motor;

/// <summary>
/// El motor del diorama en la app: hornea y compone el pixel art de <c>diorama.json</c> como <c>pagina/10-motor.js</c>,
/// con un reloj único para el panel y el icono. Da al panel las salas, la miniatura de la mascota y los glifos
/// (<see cref="IArteDelPanel"/>) y a la bandeja los fotogramas del icono (<see cref="Iconos"/>). Solo en el hilo de la
/// interfaz.
/// </summary>
public sealed class MotorDelDiorama : IArteDelPanel, IDisposable
{
    private readonly Dictionary<string, bool> _dependeDelCielo = [];
    private readonly Dictionary<(string Id, double Escala, int P, Tema Tema, uint Color), BitmapSource> _glifos = [];
    private readonly Dictionary<(string Id, double Escala, int P), Geometry> _geometrias = [];
    private Tema _tema;
    private string? _epoca;
    private (string Quien, Personaje? Personaje) _elegida;

    public MotorDelDiorama(Contrato contrato, RelojUnico reloj, Tema tema = Tema.Claro)
    {
        Contrato = contrato;
        Reloj = reloj;
        _tema = tema;
        Horno = new Horno(contrato);
        _elegida = (contrato.Mascotas.DeSerie, null);
        Mascota = Taller.Elegir(contrato, contrato.Mascotas.DeSerie);
        Iconos = new IconosDelMotor(contrato, Mascota);
    }

    public Contrato Contrato { get; }

    public RelojUnico Reloj { get; }

    /// <summary>Los fotogramas del icono de la bandeja.</summary>
    public IconosDelMotor Iconos { get; }

    /// <summary>
    /// El tema del panel (el de la barra, lo publica Apariencia). Al cambiarlo se repinta lo que se ve y sigue el tema;
    /// lo demás, al volver a verse.
    /// </summary>
    public Tema Tema
    {
        get => _tema;
        set
        {
            if (_tema == value) return;
            _tema = value;
            AspectoCambiado?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Quién hace la guardia: la de la cabecera, la bandeja y la torre de la aldea. La oficial, hasta <see cref="PonerMascota"/>.</summary>
    public MascotaMontada Mascota { get; private set; }

    /// <summary>
    /// La época de los gorros: una de <c>seasons</c> del contrato, o null. Con ella los llevan la mascota y, en sus
    /// habitaciones, Clawd y Arco. Una que no está en el contrato vale como null.
    /// </summary>
    public string? Epoca
    {
        get => _epoca;
        set
        {
            if (value is not null && !Contrato.Epocas.ContainsKey(value)) value = null;
            if (_epoca == value) return;
            _epoca = value;
            AlCambiarLaMascota();
        }
    }

    /// <summary>Cambia de mascota: una de <c>mascots.order</c> o, si no es ninguna, el <paramref name="personaje"/> a medida (<see cref="Taller.Elegir"/>).</summary>
    public void PonerMascota(string quien, Personaje? personaje = null)
    {
        if (_elegida == (quien, personaje)) return;
        _elegida = (quien, personaje);
        Mascota = Taller.Elegir(Contrato, quien, personaje);
        AlCambiarLaMascota();
    }

    private void AlCambiarLaMascota()
    {
        Iconos.Poner(Mascota, _epoca);
        AspectoCambiado?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ha cambiado el tema, la época o la mascota. En el hilo de la interfaz.</summary>
    public event EventHandler? AspectoCambiado;

    /// <summary>Lo que ocupan los píxeles horneados a 1 × (sprites y parches), en bytes.</summary>
    public long BytesHorneados => Horno.Bytes;

    internal Horno Horno { get; }

    public ISalaViva CrearSala(string sala, double escala, int? p = null) => CrearSala(sala, escala, p, null, null);

    /// <summary>Una sala con el tema o el cielo fijos (para capturas y vistas de muestra); null sigue al motor o a la hora.</summary>
    public ISalaViva CrearSala(string sala, double escala, int? p, Tema? tema, Cielo? cielo) =>
        new SalaViva(this, sala, escala, p, tema, cielo);

    public IArteVivo CrearMini(double escala) => new MiniViva(this, escala);

    public IMiradorVivo CrearMirador(double escala, double anchoDip, int altoDeArte, MascotaMontada mascota, Epoca epoca) =>
        new MiradorVivo(this, escala, Math.Max(1, (int)(anchoDip * escala + 0.01) / (EscalaPixel.P(escala) + 1)), altoDeArte, mascota, epoca);

    public BitmapSource Retrato(MascotaMontada mascota, PoseDeMascota pose, string? epoca, Tamano caja, (int X, int Y) pies, double escala)
    {
        var h = Horno.Hornear(Taller.Pose(mascota.Figura, pose, epoca), mascota.Colores);
        var fondo = new uint[caja.Ancho * caja.Alto];
        Horno.Estampar(fondo, caja.Ancho, caja.Alto, h, pies.X - h.AnclaX, pies.Y - h.AnclaY);
        var p = EscalaPixel.P(escala);
        var imagen = BitmapSource.Create(caja.Ancho * p, caja.Alto * p, 96 * escala, 96 * escala, PixelFormats.Pbgra32, null,
            Ampliar(new Horneado(caja.Ancho, caja.Alto, 0, 0, fondo), p), caja.Ancho * p * 4);
        imagen.Freeze();
        return imagen;
    }

    /// <summary>Una pose cualquiera en bucle, con su caja a P píxeles físicos por píxel y <paramref name="desde"/> en ms del reloj.</summary>
    public IArteVivo CrearPose(string pose, double escala, int? p = null, double desde = 0, Tema? tema = null) =>
        new PoseViva(this, pose, escala, p, desde, tema);

    public BitmapSource Glifo(string id, double escala, Tema tema)
    {
        var glifo = BuscarGlifo(id);
        if (glifo.Mono) throw new ArgumentException($"El glifo «{id}» es monocromo: va con un color o como geometría", nameof(id));
        return GlifoEnCache(id, escala, tema, 0, () => Horno.Hornear(glifo.Filas, Contrato.Paletas[glifo.Paleta!], tema, 0, 0));
    }

    public BitmapSource Glifo(string id, double escala, Color color)
    {
        var glifo = BuscarGlifo(id);
        if (!glifo.Mono) throw new ArgumentException($"El glifo «{id}» es de color: va con el tema", nameof(id));
        var bgra = 0xFF000000u | (uint)color.R << 16 | (uint)color.G << 8 | color.B;
        return GlifoEnCache(id, escala, Tema.Claro, bgra, () => HornearMono(glifo, bgra));
    }

    public Geometry GeometriaDeGlifo(string id, double escala)
    {
        var glifo = BuscarGlifo(id);
        if (!glifo.Mono) throw new ArgumentException($"El glifo «{id}» es de color: va como imagen", nameof(id));
        var p = EscalaPixel.P(escala);
        var clave = (id, escala, p);
        if (_geometrias.TryGetValue(clave, out var geometria)) return geometria;

        // Un rectángulo por tramo horizontal de #, como el SVG de la página, en múltiplos de P / escala DIP.
        var s = p / escala;
        var g = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var ctx = g.Open())
        {
            for (var y = 0; y < glifo.Filas.Length; y++)
            {
                var fila = glifo.Filas[y];
                for (var x = 0; x < fila.Length;)
                {
                    if (fila[x] != '#') { x++; continue; }
                    var x1 = x;
                    while (x1 < fila.Length && fila[x1] == '#') x1++;
                    ctx.BeginFigure(new Point(x * s, y * s), isFilled: true, isClosed: true);
                    ctx.LineTo(new Point(x1 * s, y * s), isStroked: false, isSmoothJoin: false);
                    ctx.LineTo(new Point(x1 * s, (y + 1) * s), isStroked: false, isSmoothJoin: false);
                    ctx.LineTo(new Point(x * s, (y + 1) * s), isStroked: false, isSmoothJoin: false);
                    x = x1;
                }
            }
        }
        g.Freeze();
        _geometrias.Add(clave, g);
        return g;
    }

    public Size TamanoDeGlifo(string id, double escala)
    {
        var caja = BuscarGlifo(id).Caja;
        return new Size(EscalaPixel.ArteEnDip(caja.Ancho, escala), EscalaPixel.ArteEnDip(caja.Alto, escala));
    }

    public void Dispose() => Reloj.Dispose();

    /// <summary>Si la habitación puede depender del cielo (en caché: se mira una vez por habitación).</summary>
    internal bool DependeDelCielo(string sala)
    {
        if (!_dependeDelCielo.TryGetValue(sala, out var depende))
        {
            depende = Compositor.DependeDelCielo(Contrato, sala);
            _dependeDelCielo.Add(sala, depende);
        }
        return depende;
    }

    /// <summary>El glifo mono horneado a 1 ×: el # del color dado y el punto, transparente.</summary>
    internal static Horneado HornearMono(Glifo glifo, uint bgra)
    {
        int ancho = glifo.Caja.Ancho, alto = glifo.Caja.Alto;
        var pixeles = new uint[ancho * alto];
        for (var y = 0; y < alto; y++)
            for (var x = 0; x < ancho; x++)
                if (glifo.Filas[y][x] == '#') pixeles[y * ancho + x] = bgra;
        return new Horneado(ancho, alto, 0, 0, pixeles);
    }

    /// <summary>Amplía una imagen a 1 × P veces con vecino más próximo (filas de arriba abajo, sin relleno).</summary>
    internal static int[] Ampliar(Horneado h, int p)
    {
        int ancho = h.Ancho * p, alto = h.Alto * p;
        var pixeles = new int[ancho * alto];
        for (var y = 0; y < alto; y++)
            for (var x = 0; x < ancho; x++)
                pixeles[y * ancho + x] = unchecked((int)h.Pixeles[y / p * h.Ancho + x / p]);
        return pixeles;
    }

    private Glifo BuscarGlifo(string id) =>
        Contrato.Glifos.TryGetValue(id, out var glifo) ? glifo
            : throw new ArgumentException($"No hay ningún glifo «{id}» en el contrato", nameof(id));

    private BitmapSource GlifoEnCache(string id, double escala, Tema tema, uint color, Func<Horneado> hornear)
    {
        var p = EscalaPixel.P(escala);
        var clave = (id, escala, p, tema, color);
        if (_glifos.TryGetValue(clave, out var imagen)) return imagen;
        var h = hornear();
        imagen = BitmapSource.Create(h.Ancho * p, h.Alto * p, 96 * escala, 96 * escala, PixelFormats.Pbgra32, null, Ampliar(h, p), h.Ancho * p * 4);
        imagen.Freeze();
        _glifos.Add(clave, imagen);
        return imagen;
    }
}

/// <summary>Ayudas para enseñar arte vivo en WPF.</summary>
public static class ArteVivo
{
    /// <summary>
    /// Pone el arte en la <paramref name="imagen"/>: su <c>Source</c> y su tamaño en DIP, vecino más próximo, y su
    /// <see cref="IArteVivo.Visible"/> siguiendo a <c>IsVisibleChanged</c> (el panel oculto no anima). Al desechar lo
    /// devuelto, se suelta (el arte no se desecha).
    /// </summary>
    public static IDisposable Mostrar(this IArteVivo arte, System.Windows.Controls.Image imagen)
    {
        void Poner()
        {
            imagen.Source = arte.Imagen;
            imagen.Width = arte.AnchoDip;
            imagen.Height = arte.AltoDip;
        }
        void AlVer(object sender, DependencyPropertyChangedEventArgs e) => arte.Visible = (bool)e.NewValue;
        void AlCambiar(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Poner();

        Poner();
        imagen.Stretch = Stretch.Fill;
        imagen.SnapsToDevicePixels = true;
        RenderOptions.SetBitmapScalingMode(imagen, BitmapScalingMode.NearestNeighbor);
        arte.Visible = imagen.IsVisible;
        imagen.IsVisibleChanged += AlVer;
        var avisos = arte as System.ComponentModel.INotifyPropertyChanged;
        if (avisos is not null) avisos.PropertyChanged += AlCambiar;
        return new Soltar(() =>
        {
            imagen.IsVisibleChanged -= AlVer;
            if (avisos is not null) avisos.PropertyChanged -= AlCambiar;
        });
    }

    private sealed class Soltar(Action accion) : IDisposable
    {
        private Action? _accion = accion;

        public void Dispose()
        {
            _accion?.Invoke();
            _accion = null;
        }
    }
}
