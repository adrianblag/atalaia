using Atalaia.Ajustes;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Diorama;
using Atalaia.Motor;

namespace Atalaia.Tests.Motor;

/// <summary>
/// Las pruebas del motor crean hilos STA con WPF, cada uno con su ventana de mensajes: van aparte, sin correr a la vez
/// que las de otras carpetas, para no mover los contadores de objetos GDI y USER del proceso que miran otras pruebas.
/// </summary>
[CollectionDefinition(Nombre, DisableParallelization = true)]
public sealed class ColeccionDelMotor
{
    public const string Nombre = "Motor (WPF, aparte)";
}

/// <summary>Un reloj que solo avanza a mano: el instante en ms, la hora de pared desde <c>inicio</c> y una zona fija.</summary>
internal sealed class TiempoDePrueba(DateTimeOffset inicio, TimeZoneInfo? zona = null) : TimeProvider
{
    private long _ticks;

    public double Ms
    {
        get => _ticks / (double)TimeSpan.TicksPerMillisecond;
        set => _ticks = (long)Math.Round(value * TimeSpan.TicksPerMillisecond);
    }

    public override long GetTimestamp() => _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow() => inicio + TimeSpan.FromTicks(_ticks);

    public override TimeZoneInfo LocalTimeZone => zona ?? TimeZoneInfo.Utc;
}

/// <summary>
/// El temporizador falso del reloj: guarda la última espera (y, si sabe la hora, para cuándo) y vence cuando lo dice la
/// prueba.
/// </summary>
internal sealed class ProgramadorDePrueba : IProgramador
{
    private Action? _alVencer;

    /// <summary>La hora del reloj (ms), para saber <see cref="Para"/>.</summary>
    public Func<double>? Ahora { get; set; }

    public TimeSpan? Espera { get; private set; }

    /// <summary>El instante (ms del reloj) para el que está programado; null si no hay nada.</summary>
    public double? Para { get; private set; }

    public int Programaciones { get; private set; }

    public IProgramador Enganchar(Action alVencer)
    {
        _alVencer = alVencer;
        return this;
    }

    public void Programar(TimeSpan espera)
    {
        Espera = espera;
        Para = Ahora is { } ahora ? ahora() + espera.TotalMilliseconds : null;
        Programaciones++;
    }

    public void Cancelar()
    {
        Espera = null;
        Para = null;
    }

    public void Vencer()
    {
        Espera = null;
        Para = null;
        _alVencer!();
    }
}

/// <summary>Los ajustes de Windows de mentira: las animaciones se encienden y apagan a mano.</summary>
internal sealed class WindowsDePrueba(bool animaciones = true) : IAjustesDeWindows
{
    private bool _animaciones = animaciones;

    public bool AnimacionesEncendidas
    {
        get => _animaciones;
        set
        {
            if (_animaciones == value) return;
            _animaciones = value;
            AnimacionesCambiadas?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? AnimacionesCambiadas;

    public event EventHandler? HoraCambiada;

    public void CambiarHora() => HoraCambiada?.Invoke(this, EventArgs.Empty);
}

/// <summary>Un motor con el reloj, el temporizador y los ajustes de Windows de prueba. Se crea en un hilo STA.</summary>
internal sealed class MotorDePrueba : IDisposable
{
    private static readonly Lazy<Contrato> ContratoCargado = new(CargadorDiorama.CargarContrato);

    public MotorDePrueba(ModoAnimaciones modo = ModoAnimaciones.Siempre, DateTimeOffset? inicio = null, TimeZoneInfo? zona = null)
    {
        Tiempo = new TiempoDePrueba(inicio ?? new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero), zona);
        Opcion = new OpcionDeAnimaciones(modo);
        Programador.Ahora = () => Tiempo.Ms;
        Reloj = new RelojUnico(Contrato.HorarioCielo, Opcion, Windows, Tiempo, Programador.Enganchar);
        MotorDelDiorama = new MotorDelDiorama(Contrato, Reloj);
    }

    public static Contrato Contrato => ContratoCargado.Value;

    public TiempoDePrueba Tiempo { get; }

    public ProgramadorDePrueba Programador { get; } = new();

    public WindowsDePrueba Windows { get; } = new();

    public OpcionDeAnimaciones Opcion { get; }

    public RelojUnico Reloj { get; }

    public MotorDelDiorama MotorDelDiorama { get; }

    /// <summary>
    /// Avanza la hora hasta <paramref name="hasta"/> (ms), venciendo por el camino cada temporizador programado, en su
    /// momento y en orden.
    /// </summary>
    public void AvanzarHasta(double hasta)
    {
        while (Programador.Para is { } para && para <= hasta)
        {
            Tiempo.Ms = Math.Max(Tiempo.Ms, para);
            Programador.Vencer();
        }
        Tiempo.Ms = Math.Max(Tiempo.Ms, hasta);
    }

    /// <summary>Vence el temporizador <paramref name="adelanto"/> ms antes de su hora, como uno de verdad que se adelanta.</summary>
    public void VencerAntes(double adelanto)
    {
        if (Programador.Para is not { } para) throw new InvalidOperationException("No hay nada programado");
        Tiempo.Ms = para - adelanto;
        Programador.Vencer();
    }

    public void Dispose() => MotorDelDiorama.Dispose();
}

/// <summary>Las referencias de oro de <c>Motor/Oro</c> (las saca <c>generar.js</c> del motor JS del boceto).</summary>
internal static class Oro
{
    private static readonly Lazy<JsonDocument> Manifiesto = new(() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Carpeta(), "oro.json"))));

    public static JsonElement Raiz => Manifiesto.Value.RootElement;

    /// <summary>
    /// La carpeta Oro junto a este archivo fuente (las pruebas corren en la copia del repositorio). Si la compilación
    /// cambió las rutas de origen (determinista, en CI), la de junto al ensamblado, si el proyecto la copia ahí.
    /// </summary>
    public static string Carpeta([CallerFilePath] string aqui = "")
    {
        var junto = Path.Combine(Path.GetDirectoryName(aqui) ?? "", "Oro");
        return Directory.Exists(junto) ? junto : Path.Combine(AppContext.BaseDirectory, "Motor", "Oro");
    }

    /// <summary>Una escala que da esa P: 1 → 2, 1,25 → 3, 1,75 → 4.</summary>
    public static double Escala(int p) => p switch { 2 => 1.0, 3 => 1.25, 4 => 1.75, _ => throw new ArgumentOutOfRangeException(nameof(p)) };

    public static Tema LeerTema(string tema) => tema == "dark" ? Tema.Oscuro : Tema.Claro;

    public static Cielo LeerCielo(string cielo) => cielo switch { "dia" => Cielo.Dia, "atardecer" => Cielo.Atardecer, _ => Cielo.Noche };

    public static EstadoOcupante LeerOcupante(string estado) => estado switch
    {
        "trabajando" => EstadoOcupante.Trabajando,
        "espera" => EstadoOcupante.Espera,
        "libre" => EstadoOcupante.Libre,
        "terminado" => EstadoOcupante.Terminado,
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, null),
    };

    public static EstadoSala LeerSala(string room) => room switch
    {
        "cerrada" => EstadoSala.Cerrada,
        "durmiendo" => EstadoSala.Durmiendo,
        "activa" => EstadoSala.Activa,
        _ => EstadoSala.Limite,
    };

    /// <summary>Un PNG de oro en BGRA (alfa recto; con alfa 0 o 255 es igual que premultiplicado).</summary>
    public static Imagen Png(string relativa)
    {
        using var flujo = File.OpenRead(Path.Combine(Carpeta(), relativa));
        var marco = BitmapDecoder.Create(flujo, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        return Imagen.De(new FormatConvertedBitmap(marco, PixelFormats.Bgra32, null, 0));
    }
}

/// <summary>Píxeles BGRA32 como uint (0xAARRGGBB), fila a fila.</summary>
internal sealed record Imagen(int Ancho, int Alto, uint[] Pixeles)
{
    public static Imagen De(BitmapSource fuente)
    {
        var px = new uint[fuente.PixelWidth * fuente.PixelHeight];
        fuente.CopyPixels(px, fuente.PixelWidth * 4, 0);
        return new Imagen(fuente.PixelWidth, fuente.PixelHeight, px);
    }

    public static Imagen DeBgra(ReadOnlySpan<byte> bgra, int ancho, int alto)
    {
        var px = new uint[ancho * alto];
        for (var i = 0; i < px.Length; i++)
            px[i] = (uint)(bgra[i * 4] | bgra[i * 4 + 1] << 8 | bgra[i * 4 + 2] << 16 | bgra[i * 4 + 3] << 24);
        return new Imagen(ancho, alto, px);
    }

    /// <summary>Un trozo (de una tira de oro).</summary>
    public Imagen Recorte(int x, int y, int ancho, int alto)
    {
        var px = new uint[ancho * alto];
        for (var f = 0; f < alto; f++) Array.Copy(Pixeles, (y + f) * Ancho + x, px, f * ancho, ancho);
        return new Imagen(ancho, alto, px);
    }

    /// <summary>
    /// Null si son iguales píxel a píxel; si no, cuántos píxeles difieren y el primero. Guarda las dos imágenes en la
    /// carpeta temporal para mirarlas.
    /// </summary>
    public string? Diferencias(Imagen otra, string nombre)
    {
        if (otra.Ancho != Ancho || otra.Alto != Alto) return $"{nombre}: mide {otra.Ancho} × {otra.Alto} y se esperaba {Ancho} × {Alto}";
        int n = 0, primero = -1;
        for (var i = 0; i < Pixeles.Length; i++)
            if (Pixeles[i] != otra.Pixeles[i]) { n++; if (primero < 0) primero = i; }
        if (n == 0) return null;
        var carpeta = Path.Combine(Path.GetTempPath(), "atalaia-oro");
        Directory.CreateDirectory(carpeta);
        var limpio = string.Concat(nombre.Select(c => char.IsLetterOrDigit(c) || c is '-' or '.' ? c : '_'));
        Guardar(Path.Combine(carpeta, limpio + ".esperado.png"));
        otra.Guardar(Path.Combine(carpeta, limpio + ".obtenido.png"));
        return $"{nombre}: {n} píxeles distintos; el primero en ({primero % Ancho}, {primero / Ancho}): " +
               $"se esperaba #{Pixeles[primero]:X8} y sale #{otra.Pixeles[primero]:X8} (imágenes en {carpeta})";
    }

    public void Guardar(string archivo)
    {
        var fuente = BitmapSource.Create(Ancho, Alto, 96, 96, PixelFormats.Bgra32, null, Pixeles, Ancho * 4);
        var codificador = new PngBitmapEncoder();
        codificador.Frames.Add(BitmapFrame.Create(fuente));
        using var flujo = File.Create(archivo);
        codificador.Save(flujo);
    }
}
