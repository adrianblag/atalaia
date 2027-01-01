using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Atalaia.Diorama;
using Atalaia.Mascotas;

namespace Atalaia.Motor;

/// <summary>
/// Los fotogramas del icono de la bandeja (ESQUEMA §11 y §17): la mascota elegida, con el gorro de la época, en el sitio
/// del Clawd de <c>tray.icons</c> (<see cref="Taller.Icono"/>). Cada píxel del icono es un píxel físico: no usan P. En
/// caché hasta que cambian la mascota o la época. Solo en el hilo de la interfaz.
/// </summary>
public sealed class IconosDelMotor
{
    private readonly Contrato _contrato;
    private readonly Dictionary<(int Tamano, Barra Barra, EstadoIcono Estado), AnimacionDeIcono> _cache = [];
    private readonly ImmutableArray<int> _disponibles;
    private MascotaMontada _mascota;
    private string? _epoca;

    internal IconosDelMotor(Contrato contrato, MascotaMontada mascota)
    {
        (_contrato, _mascota) = (contrato, mascota);
        var bandeja = contrato.Bandeja;
        _disponibles = [.. bandeja.Dibujados.Concat(bandeja.Derivados.Select(d => d.Tamano)).Distinct().Order()];
    }

    /// <summary>Ha cambiado la mascota o la época: todas las animaciones son otras.</summary>
    public event EventHandler? Cambio;

    internal void Poner(MascotaMontada mascota, string? epoca)
    {
        (_mascota, _epoca) = (mascota, epoca);
        _cache.Clear();
        Cambio?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Los tamaños que hay dibujados o derivados (16, 20, 24, 28, 32, 36, 40 y 48), de menor a mayor.</summary>
    public ImmutableArray<int> Disponibles => _disponibles;

    /// <summary>
    /// La animación del icono para un lado de <paramref name="tamano"/> píxeles físicos (el <c>SM_CXSMICON</c> de los
    /// ppp de la barra), una barra y un estado. Dentro va el mayor de los disponibles que quepa, con el margen
    /// transparente que sobre: la mitad, hacia abajo, a la izquierda y arriba (ESQUEMA §11). Por debajo de 16, el de 16
    /// recortado.
    /// </summary>
    public AnimacionDeIcono Animacion(int tamano, Barra barra, EstadoIcono estado)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tamano, 1);
        var clave = (tamano, barra, estado);
        if (!_cache.TryGetValue(clave, out var animacion))
        {
            animacion = Crear(tamano, barra, estado);
            _cache.Add(clave, animacion);
        }
        return animacion;
    }

    private AnimacionDeIcono Crear(int tamano, Barra barra, EstadoIcono estado)
    {
        var bandeja = _contrato.Bandeja;
        var elegido = _disponibles[0];
        foreach (var d in _disponibles)
            if (d <= tamano) elegido = d;
        var derivado = bandeja.Derivados.FirstOrDefault(d => d.Tamano == elegido);
        var lado = derivado?.Desde ?? elegido;
        var k = derivado?.Escala ?? 1;
        var margen = (derivado?.Margen ?? 0) + (tamano - elegido) / 2;   // con 15 o menos, negativo: se recorta
        var poseId = bandeja.Pose(lado, barra, estado)
            ?? throw new InvalidOperationException($"La bandeja no tiene la pose {lado}/{barra.ComoJson()}/{estado.ComoJson()}");
        var pose = _contrato.Poses[poseId];

        // Una imagen por fotograma de la pose (frames), solo de los que usa la secuencia.
        var imagenes = new byte[pose.Fotogramas.Length][];
        foreach (var f in pose.Secuencia.Distinct())
            imagenes[f] = Volcar(Taller.Icono(_contrato, _mascota, lado, barra, estado, f, _epoca), lado, k, margen, tamano);

        // Los pasos seguidos con la misma imagen van juntos (no cruzan el final del ciclo).
        var seq = pose.Secuencia;
        var msPaso = 1000.0 / pose.Fps;
        var fotogramas = ImmutableArray.CreateBuilder<FotogramaDeIcono>();
        var pasoAFotograma = new int[seq.Length];
        for (var i = 0; i < seq.Length;)
        {
            var j = i;
            while (j < seq.Length && seq[j] == seq[i]) pasoAFotograma[j++] = fotogramas.Count;
            fotogramas.Add(new FotogramaDeIcono(seq[i], TimeSpan.FromMilliseconds((j - i) * msPaso), imagenes[seq[i]]));
            i = j;
        }
        return new AnimacionDeIcono(tamano, barra, estado, pose, fotogramas.ToImmutable(), pasoAFotograma);
    }

    /// <summary>El búfer de base × base ampliado k veces, en un lienzo de tamaño × tamaño con su esquina en (margen, margen).</summary>
    private static byte[] Volcar(uint[] bufer, int lado, int k, int margen, int tamano)
    {
        var bytes = new byte[tamano * tamano * 4];
        for (var Y = 0; Y < tamano; Y++)
        {
            var y = Y - margen;
            if (y < 0 || y >= lado * k) continue;
            for (var X = 0; X < tamano; X++)
            {
                var x = X - margen;
                if (x < 0 || x >= lado * k) continue;
                var v = bufer[y / k * lado + x / k];
                var o = (Y * tamano + X) * 4;
                bytes[o] = (byte)v;
                bytes[o + 1] = (byte)(v >> 8);
                bytes[o + 2] = (byte)(v >> 16);
                bytes[o + 3] = (byte)(v >> 24);
            }
        }
        return bytes;
    }
}

/// <summary>
/// Un estado del icono a un tamaño y una barra: sus fotogramas en orden de reproducción, en bucle, y cuál se ve sin
/// movimiento. Los instantes se cuentan desde que empieza la animación (<see cref="IconoVivo"/> la empieza al entrar en
/// el estado).
/// </summary>
public sealed class AnimacionDeIcono
{
    private readonly Pose _pose;
    private readonly int[] _pasoAFotograma;

    internal AnimacionDeIcono(int tamano, Barra barra, EstadoIcono estado, Pose pose, ImmutableArray<FotogramaDeIcono> fotogramas, int[] pasoAFotograma)
    {
        Tamano = tamano;
        Barra = barra;
        Estado = estado;
        _pose = pose;
        Fotogramas = fotogramas;
        _pasoAFotograma = pasoAFotograma;
        Quieto = pasoAFotograma[pose.Quieto];
        Ciclo = TimeSpan.FromMilliseconds(TiempoDePose.Duracion(pose));
    }

    /// <summary>Lado del icono en píxeles físicos.</summary>
    public int Tamano { get; }

    public Barra Barra { get; }

    public EstadoIcono Estado { get; }

    /// <summary>En orden de reproducción, con su duración; los pasos seguidos con la misma imagen van en uno.</summary>
    public ImmutableArray<FotogramaDeIcono> Fotogramas { get; }

    /// <summary>El índice en <see cref="Fotogramas"/> del que se ve sin movimiento (el <c>still</c> de la pose).</summary>
    public int Quieto { get; }

    /// <summary>Lo que dura una vuelta entera.</summary>
    public TimeSpan Ciclo { get; }

    /// <summary>Si se anima: más de una imagen distinta.</summary>
    public bool Animado => Fotogramas.Length > 1 && !double.IsPositiveInfinity(TiempoDePose.Siguiente(_pose, 0, 0, true));

    /// <summary>El índice en <see cref="Fotogramas"/> que toca <paramref name="t"/> ms después de empezar. Sin movimiento, <see cref="Quieto"/>.</summary>
    public int FotogramaEn(double t, bool conMovimiento) =>
        conMovimiento ? _pasoAFotograma[TiempoDePose.Paso(_pose, 0, t, true)] : Quieto;

    /// <summary>El próximo instante (ms desde que empezó) en que cambia la imagen; <see cref="double.PositiveInfinity"/> si no cambia.</summary>
    public double ProximoCambio(double t, bool conMovimiento) => TiempoDePose.Siguiente(_pose, 0, t, conMovimiento);
}

/// <summary>Un fotograma del icono: su imagen BGRA (Tamano × Tamano, de arriba abajo, alfa 0 o 255) y cuánto dura.</summary>
public sealed class FotogramaDeIcono
{
    private readonly byte[] _bgra;

    internal FotogramaDeIcono(int imagen, TimeSpan duracion, byte[] bgra)
    {
        Imagen = imagen;
        Duracion = duracion;
        _bgra = bgra;
    }

    /// <summary>El fotograma de la pose del que sale: dos con la misma imagen son iguales píxel a píxel (comparten HICON).</summary>
    public int Imagen { get; }

    public TimeSpan Duracion { get; }

    /// <summary>
    /// Los píxeles: B, G, R, A por píxel, fila a fila de arriba abajo, sin relleno. Con alfa 0 o 255, premultiplicado
    /// o no da lo mismo.
    /// </summary>
    public ReadOnlySpan<byte> Bgra => _bgra;

    /// <summary>Copia los píxeles a la memoria de una DIB de 32 bits de arriba abajo (<c>CreateDIBSection</c> con alto negativo).</summary>
    public void CopiarA(nint destino) => Marshal.Copy(_bgra, 0, destino, _bgra.Length);
}
