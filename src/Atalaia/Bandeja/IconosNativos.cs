using System.ComponentModel;
using System.Runtime.InteropServices;
using Atalaia.Diorama;
using Atalaia.Motor;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.Bandeja;

/// <summary>
/// HICON desde BGRA: un DIB de 32 bits de arriba abajo y una máscara,
/// <c>CreateIconIndirect</c> y los dos bitmaps borrados al momento (el sistema los copia). El HICON se libera con
/// <c>DestroyIcon</c> al soltar su <see cref="DestroyIconSafeHandle"/>.
/// </summary>
internal static unsafe class FabricaDeIconos
{
    /// <summary>Un HICON de <paramref name="lado"/> × <paramref name="lado"/> px con esos píxeles BGRA (alfa sin premultiplicar).</summary>
    public static DestroyIconSafeHandle Crear(ReadOnlySpan<byte> bgra, int lado)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lado);
        if (bgra.Length != lado * lado * 4) throw new ArgumentException($"Se esperaban {lado} × {lado} píxeles BGRA", nameof(bgra));

        var cabecera = new BITMAPINFO();
        cabecera.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
        cabecera.bmiHeader.biWidth = lado;
        cabecera.bmiHeader.biHeight = -lado; // negativo: de arriba abajo, como el BGRA
        cabecera.bmiHeader.biPlanes = 1;
        cabecera.bmiHeader.biBitCount = 32;
        cabecera.bmiHeader.biCompression = 0; // BI_RGB

        using var color = PInvoke.CreateDIBSection(default, &cabecera, DIB_USAGE.DIB_RGB_COLORS, out var bits, null, 0);
        if (color.IsInvalid) throw new Win32Exception(Marshal.GetLastPInvokeError(), "CreateDIBSection ha fallado");
        var destino = new Span<byte>(bits, lado * lado * 4);
        bgra.CopyTo(destino);

        // La máscara AND, con 1 donde es transparente. Con alfa manda el alfa, pero si alguien pinta el icono sin él
        // (algunos caminos de DrawIconEx), una máscara vacía dejaría negro lo transparente.
        var paso = (lado + 15) / 16 * 2; // filas de un bit, alineadas a 16 bits
        Span<byte> mascara = stackalloc byte[paso * lado];
        mascara.Clear();
        for (var y = 0; y < lado; y++)
            for (var x = 0; x < lado; x++)
                if (destino[(y * lado + x) * 4 + 3] < 0x80) mascara[y * paso + x / 8] |= (byte)(0x80 >> (x % 8));

        HBITMAP hMascara;
        fixed (byte* m = mascara) hMascara = PInvoke.CreateBitmap(lado, lado, 1, 1, m);
        if (hMascara.IsNull) throw new Win32Exception(Marshal.GetLastPInvokeError(), "CreateBitmap ha fallado");
        try
        {
            var info = new ICONINFO { fIcon = true, hbmColor = (HBITMAP)color.DangerousGetHandle(), hbmMask = hMascara };
            var icono = PInvoke.CreateIconIndirect(in info);
            if (icono.IsInvalid)
            {
                var error = Marshal.GetLastPInvokeError();
                icono.Dispose();
                throw new Win32Exception(error, "CreateIconIndirect ha fallado");
            }
            return icono;
        }
        finally
        {
            PInvoke.DeleteObject(hMascara);
        }
    }

}

/// <summary>
/// Los HICON de un estado del icono a un tamaño y una barra: uno por imagen distinta. Los fotogramas del motor que
/// repiten imagen (<see cref="FotogramaDeIcono.Imagen"/>) son iguales píxel a píxel y comparten HICON.
/// </summary>
internal sealed class IconosDeUnEstado : IDisposable
{
    private readonly Dictionary<int, DestroyIconSafeHandle> _porImagen = [];

    public IconosDeUnEstado(AnimacionDeIcono animacion, int lado)
    {
        if (animacion.Tamano != lado)
            throw new ArgumentException($"La animación es de {animacion.Tamano} px y el icono mide {lado}", nameof(animacion));
        try
        {
            foreach (var f in animacion.Fotogramas)
                if (!_porImagen.ContainsKey(f.Imagen)) _porImagen.Add(f.Imagen, FabricaDeIconos.Crear(f.Bgra, lado));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Cuántos HICON tiene (las imágenes distintas).</summary>
    public int Imagenes => _porImagen.Count;

    public nint Hicon(FotogramaDeIcono fotograma) => _porImagen[fotograma.Imagen].DangerousGetHandle();

    public void Dispose()
    {
        foreach (var h in _porImagen.Values) h.Dispose();
        _porImagen.Clear();
    }
}

/// <summary>
/// La caché de HICON de un lado: un <see cref="IconosDeUnEstado"/> por barra y estado, hecho la primera vez que se
/// pide. Al cambiar de lado se hace otra y esta se suelta después de enseñar el icono nuevo.
/// </summary>
internal sealed class CacheDeIconos(IconosDelMotor fuente, int lado) : IDisposable
{
    private readonly Dictionary<(Barra, EstadoIcono), IconosDeUnEstado> _iconos = [];
    private bool _soltada;

    public int Lado { get; } = lado;

    /// <summary>Cuántos HICON tiene en total.</summary>
    public int Hicons => _iconos.Values.Sum(i => i.Imagenes);

    public IconosDeUnEstado De(Barra barra, EstadoIcono estado)
    {
        ObjectDisposedException.ThrowIf(_soltada, this);
        if (!_iconos.TryGetValue((barra, estado), out var iconos))
        {
            iconos = new IconosDeUnEstado(fuente.Animacion(Lado, barra, estado), Lado);
            _iconos[(barra, estado)] = iconos;
        }
        return iconos;
    }

    public void Dispose()
    {
        if (_soltada) return;
        _soltada = true;
        foreach (var i in _iconos.Values) i.Dispose();
        _iconos.Clear();
    }
}
