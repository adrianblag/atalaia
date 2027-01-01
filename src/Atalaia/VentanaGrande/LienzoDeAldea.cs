using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Aldea;
using Atalaia.Comun;
using Atalaia.Diorama;
using Atalaia.Mascotas;
using Atalaia.Motor;

namespace Atalaia.VentanaGrande;

/// <summary>Lo que mide un píxel de arte y uno de interfaz en una ventana.</summary>
/// <param name="P">Píxeles de pantalla por píxel de arte.</param>
internal readonly record struct PixelDeAldea(int P, double Escala)
{
    // Lo menos en lo que se lee todo: el boceto a 1120 × 720
    private const int AnchoJusto = 373, AltoJusto = 222;

    /// <summary>DIP por píxel de arte.</summary>
    public double Arte => P / Escala;

    /// <summary>DIP por píxel de interfaz (gráficas y glifos).</summary>
    public double Interfaz => Math.Max(1, Azar.Redondo(2 * Escala)) / Escala;

    /// <summary>
    /// Para una ventana de ese tamaño (en píxeles de pantalla): 3 DIP, uno más si sobra sitio y uno menos si falta y aún
    /// se lee (pantallas pequeñas con la escala alta).
    /// </summary>
    public static PixelDeAldea Para(double ancho, double alto, double escala)
    {
        var de3 = Azar.Redondo(3 * escala);
        var p = Math.Min(de3 + 1, Math.Max(de3, (int)Math.Floor(Math.Min(ancho / 480, alto / 300))));
        if ((ancho / p < AnchoJusto || alto / p < AltoJusto) && p > 1 && (p - 1) / escala >= 2.5) p--;
        return new PixelDeAldea(p, escala);
    }
}

/// <summary>Todo lo que decide cómo se pinta la ladera: si algo cambia, se vuelve a pintar.</summary>
internal sealed record Encargo(int Ancho, int Alto, PixelDeAldea Pixel, IReadOnlyList<Vecina> Vecinas, Cielo Hora, Tema Tema, Epoca Epoca, bool Quieto, MascotaMontada Mascota)
{
    public bool Equals(Encargo? otro) => otro is not null && Ancho == otro.Ancho && Alto == otro.Alto && Pixel == otro.Pixel && Hora == otro.Hora
        && Tema == otro.Tema && Epoca == otro.Epoca && Quieto == otro.Quieto && ReferenceEquals(Mascota, otro.Mascota) && Vecinas.SequenceEqual(otro.Vecinas);

    public override int GetHashCode() => HashCode.Combine(Ancho, Alto, Pixel, Vecinas.Count, Hora, Tema, Epoca, Quieto);
}

/// <summary>
/// La aldea en pantalla: pinta la ladera en otro hilo, los fotogramas en el de la interfaz y vuelca solo lo que cambia. Va
/// en losetas a un píxel por píxel de arte; las amplía WPF, con vecino más próximo y a un número entero de píxeles.
/// </summary>
internal sealed class LienzoDeAldea : FrameworkElement, IParticipanteDelReloj, IDisposable
{
    /// <summary>Diez fotogramas por segundo, como el boceto.</summary>
    private const double Paso = 100;

    // WPF recompone entero cada dibujo en el que cambie algo, aunque sea un punto. Sin tarjeta gráfica (por Escritorio
    // remoto) eso es casi todo el gasto: en losetas, solo se recomponen las que cambian
    private const int Lado = 64;

    private readonly MotorDelDiorama _motor;
    private readonly Func<Mirada, PixelDeAldea, (int W, int H)> _letrero;
    private readonly IDisposable _alta;
    private Encargo? _pedido;
    private Encargo? _puesto;
    private bool _pintando;
    private readonly List<Loseta> _losetas = [];
    private PixelDeAldea _pixel;
    private (int W, int H) _medida;
    private uint[] _anterior = [];
    private bool _visible;
    private bool _soltado;
    private double _proximo = double.PositiveInfinity;

    /// <param name="letrero">Lo que mide el letrero de la torre, en píxeles de arte.</param>
    public LienzoDeAldea(MotorDelDiorama motor, Func<Mirada, PixelDeAldea, (int W, int H)> letrero)
    {
        _motor = motor;
        _letrero = letrero;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        // Sin suavizar los bordes: a media altura de un píxel (al desplazarse) se verían las juntas
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        IsHitTestVisible = false;
        _alta = motor.Reloj.Registrar(this);
    }

    /// <summary>La escena que se ve; null hasta que se pinta la primera.</summary>
    public EscenaDeAldea? Escena { get; private set; }

    /// <summary>La madera del tablón, del alto de la ventana.</summary>
    public BitmapSource? Tablon { get; private set; }

    public Encargo? Puesto => _puesto;

    /// <summary>Lo último que se ha pedido ya está a la vista.</summary>
    public bool AlDia => _puesto is not null && _puesto.Equals(_pedido);

    /// <summary>Lo que cambia de un fotograma a otro (el vuelo, el saludo, la casa elegida).</summary>
    public Func<double, Momento>? Momento { get; set; }

    /// <summary>Hay una escena nueva a la vista: toca colocar los carteles.</summary>
    public event EventHandler? EscenaPuesta;

    /// <summary>Se ha pintado un fotograma (a quién mira el vigía puede haber cambiado).</summary>
    public event EventHandler? Pintado;

    /// <summary>Cuánto tardó la última ladera, en ms (diagnóstico).</summary>
    public double MsDeLaLadera { get; private set; }

    /// <summary>Las losetas que cambiaron en el último fotograma, y las que hay.</summary>
    internal (int Cambiadas, int Todas) Losetas { get; private set; }

    public bool Visible
    {
        get => _visible && _puesto is not null;
        set
        {
            if (_visible == value || _soltado) return;
            _visible = value;
            if (value) Repintar();
            _motor.Reloj.Reprogramar();
        }
    }

    // El cielo lo mira la vista, que rehace el encargo: así cambian a la vez la escena y los carteles
    public bool SigueAlCielo => false;

    public double ProximoCambio => _proximo;

    /// <summary>Pide la ladera de un encargo. La que se ve sigue hasta que está la nueva; si llegan varios, se pinta el último.</summary>
    public void Pedir(Encargo encargo)
    {
        if (_soltado || encargo.Equals(_pedido)) return;
        _pedido = encargo;
        if (!_pintando) _ = PintarAsync();
    }

    /// <summary>Lo mismo, pero espera: la primera vez, para no enseñar la ventana vacía, y en las pruebas.</summary>
    public void PintarYa(Encargo encargo)
    {
        if (_soltado) return;
        _pedido = encargo;
        var (escena, tablon) = Hacer(encargo);
        Poner(encargo, escena, tablon);
    }

    private async Task PintarAsync()
    {
        _pintando = true;
        try
        {
            while (!_soltado && _pedido is { } encargo && !encargo.Equals(_puesto))
            {
                var (escena, tablon) = await Task.Run(() => Hacer(encargo));
                if (_soltado) return;
                // Si entretanto ha cambiado el tamaño, este ya no vale; si solo ha cambiado una cuenta, se enseña igual
                if (_pedido is { } p && (p.Ancho != encargo.Ancho || p.Alto != encargo.Alto || p.Pixel != encargo.Pixel)) continue;
                Poner(encargo, escena, tablon);
            }
        }
        catch (Exception ex)
        {
            Registro.Error("Ventana", "No se ha podido pintar la aldea", ex);
        }
        finally
        {
            _pintando = false;
        }
    }

    // Con su propio horno: el del motor es solo del hilo de la interfaz
    private (EscenaDeAldea Escena, BitmapSource Tablon) Hacer(Encargo e)
    {
        var empieza = System.Diagnostics.Stopwatch.GetTimestamp();
        var horno = new Horno(_motor.Contrato);
        var arte = new Dibujos(horno, e.Hora, e.Tema, e.Epoca, e.Quieto, e.Mascota);
        var escena = new EscenaDeAldea(horno, arte,
            new Trazado(e.Ancho, e.Alto, e.Vecinas, e.Pixel.Arte, e.Pixel.Interfaz), m => _letrero(m, e.Pixel));
        escena.PintarFijo();
        var tablon = new Lienzo(escena.Trazado.AnchoDelTablon, e.Alto);
        arte.Tablon(tablon);
        var madera = Piezas.EnMapa(tablon);
        MsDeLaLadera = System.Diagnostics.Stopwatch.GetElapsedTime(empieza).TotalMilliseconds;
        return (escena, madera);
    }

    private void Poner(Encargo encargo, EscenaDeAldea escena, BitmapSource tablon)
    {
        (_puesto, Escena, Tablon) = (encargo, escena, tablon);
        if (_medida != (escena.Trazado.W0, escena.Trazado.H) || _pixel != encargo.Pixel) Enlosar(escena.Trazado.W0, escena.Trazado.H, encargo.Pixel);
        Pintar(_motor.Reloj.Ahora);
        InvalidateMeasure();
        EscenaPuesta?.Invoke(this, EventArgs.Empty);
        _motor.Reloj.Reprogramar();
    }

    /// <summary>Algo del momento ha cambiado (la casa elegida, el saludo): se repinta ya.</summary>
    public void Repintar()
    {
        if (_soltado || Escena is null) return;
        Pintar(_motor.Reloj.Ahora);
        _motor.Reloj.Reprogramar();
    }

    public void Avanzar(double t) => Pintar(t);

    private void Pintar(double t)
    {
        if (Escena is not { } escena || _puesto is not { } puesto) return;
        escena.PintarVivo(Momento?.Invoke(t) ?? new Momento(t));
        // Sin movimiento no hay fotogramas: solo cambia al cambiar algo
        _proximo = puesto.Quieto ? double.PositiveInfinity : t + Paso;
        Volcar(escena.Vivo);
        Pintado?.Invoke(this, EventArgs.Empty);
    }

    private void Enlosar(int w, int h, PixelDeAldea px)
    {
        Desenlosar();
        (_medida, _pixel, _anterior) = ((w, h), px, new uint[w * h]);
        for (var y = 0; y < h; y += Lado)
        {
            for (var x = 0; x < w; x += Lado)
            {
                int lw = Math.Min(Lado, w - x), lh = Math.Min(Lado, h - y);
                var mapa = new WriteableBitmap(lw, lh, 96, 96, PixelFormats.Pbgra32, null);
                var dibujo = new DrawingVisual();
                using (var dc = dibujo.RenderOpen()) dc.DrawImage(mapa, new Rect(x * px.Arte, y * px.Arte, lw * px.Arte, lh * px.Arte));
                _losetas.Add(new Loseta(mapa, dibujo, x, y));
                AddVisualChild(dibujo);
            }
        }
    }

    private void Desenlosar()
    {
        foreach (var l in _losetas) RemoveVisualChild(l.Dibujo);
        _losetas.Clear();
    }

    private void Volcar(Lienzo L)
    {
        var cambiadas = 0;
        foreach (var (mapa, _, X, Y) in _losetas)
        {
            int w = mapa.PixelWidth, h = mapa.PixelHeight, x0 = w, x1 = -1, y0 = h, y1 = -1;
            for (var y = 0; y < h; y++)
            {
                var fila = (Y + y) * L.W + X;
                ReadOnlySpan<uint> nueva = L.Px.AsSpan(fila, w), vieja = _anterior.AsSpan(fila, w);
                var a = nueva.CommonPrefixLength(vieja);
                if (a == w) continue;
                var b = w - 1;
                while (nueva[b] == vieja[b]) b--;
                (x0, x1, y0, y1) = (Math.Min(x0, a), Math.Max(x1, b), Math.Min(y0, y), y);
            }
            if (x1 < 0) continue;
            cambiadas++;
            mapa.WritePixels(new Int32Rect(X + x0, Y + y0, x1 - x0 + 1, y1 - y0 + 1), L.Px, L.W * 4, x0, y0);
        }
        Losetas = (cambiadas, _losetas.Count);
        L.Px.CopyTo(_anterior, 0);
    }

    protected override int VisualChildrenCount => _losetas.Count;

    protected override Visual GetVisualChild(int index) => _losetas[index].Dibujo;

    protected override Size MeasureOverride(Size disponible) => Tamano;

    protected override Size ArrangeOverride(Size final) => Tamano;

    private Size Tamano => _losetas.Count == 0 ? default : new Size(_medida.W * _pixel.Arte, _medida.H * _pixel.Arte);

    public void Dispose()
    {
        if (_soltado) return;
        _soltado = true;
        _alta.Dispose();
        Desenlosar();
        Escena = null;
    }

    private sealed record Loseta(WriteableBitmap Mapa, DrawingVisual Dibujo, int X, int Y);
}
