using System.ComponentModel;
using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Atalaia.Diorama;

namespace Atalaia.Motor;

/// <summary>
/// La base de una sala y de una pose vivas: compone a 1 × en un búfer propio y lo amplía P veces, con vecino más
/// próximo, en un mapa sobre memoria compartida que se repinta en su sitio. Solo se vuelca lo que cambia (su
/// rectángulo) y, si nada cambia, nada. Sin reservas de memoria por fotograma. Solo en el hilo de la interfaz.
/// </summary>
/// <remarks>
/// El mapa es un <see cref="InteropBitmap"/> sobre una sección de memoria: se escribe en ella y se invalida el
/// rectángulo sucio, sin reservar nada (<c>WriteableBitmap.Lock</c> reserva un SafeHandle de WIC en cada llamada). Va a
/// 96 ppp, así que su tamaño natural no es el del arte: el tamaño en DIP lo dan <see cref="AnchoDip"/> y
/// <see cref="AltoDip"/> (<see cref="ArteVivo.Mostrar"/> se lo pone a su Image).
/// </remarks>
internal abstract class LienzoVivo : IArteVivo, IParticipanteDelReloj, INotifyPropertyChanged
{
    // Un valor que ningún píxel compuesto puede tener (ni opaco ni 0): obliga a volcarlo todo la primera vez.
    private const uint NuncaPintado = 1;

    // La sección vive lo que viva su mapa (WIC la lee mientras una Image lo muestre, aunque el lienzo ya se haya desechado).
    private static readonly ConditionalWeakTable<InteropBitmap, MemoryMappedFile> Secciones = new();

    private readonly IDisposable _alta;
    private uint[] _bufer = [];
    private uint[] _anterior = [];
    private int[] _fila = [];
    private InteropBitmap _mapa = null!;
    private MemoryMappedViewAccessor? _vista;
    private nint _pixeles;
    private int _paso;
    private bool _visible = true;
    private double _proximo = double.PositiveInfinity;
    private bool _desechado;

    protected LienzoVivo(MotorDelDiorama motor, int ancho, int alto, double escala, int? p)
    {
        Motor = motor;
        Preparar(ancho, alto, escala, p);
        motor.AspectoCambiado += AlCambiarAspecto;
        _alta = motor.Reloj.Registrar(this);
    }

    protected MotorDelDiorama Motor { get; }

    public ImageSource Imagen => _mapa;

    public int Ancho { get; private set; }

    public int Alto { get; private set; }

    public double Escala { get; private set; }

    public int P { get; private set; }

    public double AnchoDip => (double)Ancho * P / Escala;

    public double AltoDip => (double)Alto * P / Escala;

    public bool Visible
    {
        get => _visible;
        set
        {
            if (_visible == value || _desechado) return;
            _visible = value;
            // Lo que vuelve a verse se pinta al momento con lo de ahora (estado, tema, cielo y fotograma).
            if (value) Avanzar(Motor.Reloj.Ahora);
            Motor.Reloj.Reprogramar();
        }
    }

    public virtual bool SigueAlCielo => false;

    public double ProximoCambio => _proximo;

    /// <summary>
    /// Solo si cambia el mapa: con otra mascota o con gorro, la miniatura mide otra cosa (las habitaciones, hoy, todas lo mismo).
    /// <see cref="ArteVivo.Mostrar"/> lo sigue.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    public void Avanzar(double t)
    {
        if (_desechado) return;
        Ajustar();
        _proximo = Componer(t, _bufer);
        Volcar();
    }

    public void Dispose()
    {
        if (_desechado) return;
        _desechado = true;
        Motor.AspectoCambiado -= AlCambiarAspecto;
        _alta.Dispose();
        LiberarVista();
    }

    /// <summary>Pinta a 1 × en <paramref name="bufer"/> (Ancho × Alto, ya vacío o no) y devuelve el próximo cambio.</summary>
    protected abstract double Componer(double t, uint[] bufer);

    /// <summary>Justo antes de componer: el sitio para <see cref="CambiarTamano"/> si lo que toca pintar mide otra cosa.</summary>
    protected virtual void Ajustar()
    {
    }

    /// <summary>Algo de lo que se compone ha cambiado: si se ve, se repinta ya y se reprograma el reloj.</summary>
    protected void Repintar()
    {
        if (_desechado || !_visible) return;
        Avanzar(Motor.Reloj.Ahora);
        Motor.Reloj.Reprogramar();
    }

    /// <summary>Cambia el tamaño del arte: un mapa nuevo.</summary>
    protected void CambiarTamano(int ancho, int alto)
    {
        if (_desechado || (ancho == Ancho && alto == Alto)) return;
        Preparar(ancho, alto, Escala, P);
        Avisar();
    }

    private void Preparar(int ancho, int alto, double escala, int? p)
    {
        var nuevaP = p ?? EscalaPixel.P(escala);
        if (nuevaP < 1) throw new ArgumentOutOfRangeException(nameof(p), p, "P tiene que ser 1 o más");
        Ancho = ancho;
        Alto = alto;
        Escala = escala;
        P = nuevaP;
        _bufer = new uint[ancho * alto];
        _anterior = new uint[ancho * alto];
        Array.Fill(_anterior, NuncaPintado);
        _fila = new int[ancho * P];

        LiberarVista();
        _paso = ancho * P * 4;
        // Memoria del sistema, a cero (transparente) hasta el primer volcado, que lo escribe todo.
        var seccion = MemoryMappedFile.CreateNew(null, (long)_paso * alto * P);
        _vista = seccion.CreateViewAccessor();
        unsafe
        {
            byte* puntero = null;
            _vista.SafeMemoryMappedViewHandle.AcquirePointer(ref puntero);
            _pixeles = (nint)(puntero + _vista.PointerOffset);
        }
        _mapa = (InteropBitmap)Imaging.CreateBitmapSourceFromMemorySection(
            seccion.SafeMemoryMappedFileHandle.DangerousGetHandle(), ancho * P, alto * P, PixelFormats.Pbgra32, _paso, 0);
        Secciones.Add(_mapa, seccion);
    }

    /// <summary>Suelta la vista propia de la sección (el mapa sigue valiendo: WIC tiene la suya).</summary>
    private void LiberarVista()
    {
        if (_vista is null) return;
        _vista.SafeMemoryMappedViewHandle.ReleasePointer();
        _vista.Dispose();
        _vista = null;
        _pixeles = 0;
    }

    private void AlCambiarAspecto(object? sender, EventArgs e) => Repintar();

    private void Avisar()
    {
        PropertyChanged?.Invoke(this, ArgumentosImagen);
        PropertyChanged?.Invoke(this, ArgumentosAncho);
        PropertyChanged?.Invoke(this, ArgumentosAlto);
    }

    /// <summary>Vuelca al mapa, ampliado P veces, el rectángulo de lo que ha cambiado desde el último volcado.</summary>
    private void Volcar()
    {
        int ancho = Ancho, alto = Alto, p = P;
        int x0 = ancho, y0 = alto, x1 = -1, y1 = -1;
        for (var y = 0; y < alto; y++)
        {
            var o = y * ancho;
            for (var x = 0; x < ancho; x++)
            {
                if (_bufer[o + x] == _anterior[o + x]) continue;
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                y1 = y;
            }
        }
        if (x1 < 0) return;

        var anchoSucio = (x1 - x0 + 1) * p;
        var paso = _paso;
        var fondo = _pixeles;
        for (var y = y0; y <= y1; y++)
        {
            var o = y * ancho;
            var i = 0;
            for (var x = x0; x <= x1; x++)
            {
                var v = unchecked((int)_bufer[o + x]);
                for (var r = 0; r < p; r++) _fila[i++] = v;
            }
            for (var r = 0; r < p; r++)
                Marshal.Copy(_fila, 0, fondo + (y * p + r) * paso + x0 * p * 4, anchoSucio);
            Array.Copy(_bufer, o + x0, _anterior, o + x0, x1 - x0 + 1);
        }
        // El hilo de composición relee de la sección solo este rectángulo.
        _mapa.Invalidate(new Int32Rect(x0 * p, y0 * p, anchoSucio, (y1 - y0 + 1) * p));
    }

    private static readonly PropertyChangedEventArgs ArgumentosImagen = new(nameof(Imagen));
    private static readonly PropertyChangedEventArgs ArgumentosAncho = new(nameof(AnchoDip));
    private static readonly PropertyChangedEventArgs ArgumentosAlto = new(nameof(AltoDip));
}
