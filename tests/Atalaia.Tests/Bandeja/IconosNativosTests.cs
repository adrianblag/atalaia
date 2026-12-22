using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Atalaia.Bandeja;
using Atalaia.Diorama;
using Atalaia.Tests.Motor;
using Windows.Win32.UI.Shell;
using static Atalaia.Bandeja.IconoNativo;

namespace Atalaia.Tests.Bandeja;

public class IconosNativosTests
{
    [Fact]
    public void Las_estructuras_de_Shell_NotifyIcon_miden_lo_de_64_bits()
    {
        Assert.True(Environment.Is64BitProcess);
        Assert.Equal(976, Unsafe.SizeOf<NOTIFYICONDATAW>());
        Assert.Equal(40, Unsafe.SizeOf<NOTIFYICONIDENTIFIER>());
        Assert.Equal(976, Marshal.SizeOf<NOTIFYICONDATAW>());
        // Las generadas por CsWin32 para x64 (CsWin32PlatformTarget): los campos donde el empaquetado de 32 bits los
        // movería.
        Assert.Equal(32, (int)Marshal.OffsetOf<NOTIFYICONDATAW>(nameof(NOTIFYICONDATAW.hIcon)));
        Assert.Equal(952, (int)Marshal.OffsetOf<NOTIFYICONDATAW>(nameof(NOTIFYICONDATAW.guidItem)));
        Assert.Equal(968, (int)Marshal.OffsetOf<NOTIFYICONDATAW>(nameof(NOTIFYICONDATAW.hBalloonIcon)));
        Assert.Equal(20, (int)Marshal.OffsetOf<NOTIFYICONIDENTIFIER>(nameof(NOTIFYICONIDENTIFIER.guidItem)));
    }

    [Fact]
    public void El_texto_se_corta_a_lo_que_cabe_con_su_nulo()
    {
        var datos = new NOTIFYICONDATAW();
        PonerTexto(ref datos, new string('a', 300));
        Assert.Equal(new string('a', 127), LeerTexto(ref datos));
        PonerTexto(ref datos, "hola");
        Assert.Equal("hola", LeerTexto(ref datos));
        PonerTexto(ref datos, "");
        Assert.Equal("", LeerTexto(ref datos));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(17)]
    [InlineData(24)]
    [InlineData(48)]
    public void El_HICON_tiene_el_lado_y_los_pixeles_pedidos(int lado)
    {
        // Mitad de arriba opaca (un color), mitad de abajo transparente.
        var bgra = Pixeles.Liso(lado, 0x11, 0x22, 0x33);
        for (var i = lado / 2 * lado * 4; i < bgra.Length; i += 4) bgra[i] = bgra[i + 1] = bgra[i + 2] = bgra[i + 3] = 0;

        using var icono = FabricaDeIconos.Crear(bgra, lado);
        Assert.False(icono.IsInvalid);
        var imagen = new FormatConvertedBitmap(
            Imaging.CreateBitmapSourceFromHIcon(icono.DangerousGetHandle(), Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()),
            System.Windows.Media.PixelFormats.Bgra32, null, 0);
        Assert.Equal(lado, imagen.PixelWidth);
        Assert.Equal(lado, imagen.PixelHeight);
        var leidos = new byte[lado * lado * 4];
        imagen.CopyPixels(leidos, lado * 4, 0);
        Assert.Equal([0x11, 0x22, 0x33, 0xFF], leidos[..4]);
        Assert.Equal(0, leidos[^1]); // transparente
    }

    [Fact]
    public void Los_fotogramas_que_repiten_imagen_comparten_HICON()
    {
        using var m = new MotorDePrueba();
        var animacion = m.MotorDelDiorama.Iconos.Animacion(20, Barra.Oscuro, EstadoIcono.Espera);
        var f = animacion.Fotogramas;
        using var espera = new IconosDeUnEstado(animacion, 20);
        Assert.Equal(2, espera.Imagenes);
        Assert.Equal(espera.Hicon(f[0]), espera.Hicon(f[2]));
        Assert.Equal(espera.Hicon(f[0]), espera.Hicon(f[4]));
        Assert.NotEqual(espera.Hicon(f[0]), espera.Hicon(f[1]));
        Assert.Throws<ArgumentException>(() => new IconosDeUnEstado(animacion, 24));
    }
}

/// <summary>
/// Las pruebas que cuentan objetos GDI y USER (del proceso entero) o registran atajos globales: van solas, sin ninguna
/// otra prueba en paralelo, después de las que sí lo van.
/// </summary>
[CollectionDefinition(Nombre, DisableParallelization = true)]
public class SinParalelo
{
    public const string Nombre = "Bandeja · sin paralelo";
}

[Collection(SinParalelo.Nombre)]
public class FugasDeIconosTests
{
    private static readonly int[] Lados = [16, 17, 20, 24, 28, 30, 32, 48];

    [Fact]
    public void Crear_y_soltar_HICON_no_deja_objetos_GDI_ni_USER()
    {
        byte color = 0;
        ObjetosDelSistema.SinFugas(() =>
        {
            color++;
            foreach (var lado in Lados) FabricaDeIconos.Crear(Pixeles.Liso(lado, color, 2, 3), lado).Dispose();
        }, vueltas: 100);
    }

    [Fact]
    public void Las_caches_sueltan_todo()
    {
        using var m = new MotorDePrueba();
        var fuente = m.MotorDelDiorama.Iconos;
        ObjetosDelSistema.SinFugas(() =>
        {
            foreach (var lado in new[] { 24, 32 })
            {
                using var cache = new CacheDeIconos(fuente, lado);
                foreach (var barra in new[] { Barra.Claro, Barra.Oscuro })
                    foreach (var estado in Enum.GetValues<EstadoIcono>())
                        cache.De(barra, estado);
                Assert.Equal(2 * (1 + 5 + 2 + 1 + 1), cache.Hicons);
            }
        }, vueltas: 15);
    }

    // El icono entero se mide con una sola ventana: crear y soltar HwndSource mueve las cuentas por su cuenta (WPF
    // crea y suelta objetos USER a destiempo, también sin nada nuestro dentro). Que la ventana y sus iconos se
    // destruyen al soltarse se comprueba aparte, handle a handle.
    [Fact]
    public void El_icono_no_deja_nada_al_cambiar_de_escala_de_barra_ni_de_estado() => HiloSta.Ejecutar(() =>
    {
        using var banco = new Banco(DatosDePrueba.Trabajando());
        ObjetosDelSistema.SinFugas(() =>
        {
            foreach (var ppp in new uint[] { 120, 144, 168, 192, 96 })
            {
                banco.Ppp = ppp;
                banco.Enviar(Windows.Win32.PInvoke.WM_DISPLAYCHANGE, 32, 0);
            }
            banco.ColorDeLaBarra.Cambiar(Barra.Claro);
            banco.Cambiar(DatosDePrueba.Esperando());
            banco.AvanzarHasta(banco.Ahora + 10_000);
            banco.ColorDeLaBarra.Cambiar(Barra.Oscuro);
            banco.Cambiar(DatosDePrueba.Trabajando());
            banco.Area.Olvidar();
            banco.Enviar(banco.Icono.Ventana.MensajeBarraCreada);
            banco.AvanzarHasta(banco.Ahora + 10_000);
        }, vueltas: 10);
    });

    [Fact]
    public void Al_soltarse_destruye_su_ventana_y_todos_sus_iconos() => HiloSta.Ejecutar(() =>
    {
        var banco = new Banco(DatosDePrueba.Trabajando());
        nint ventana = banco.Icono.Ventana.Hwnd;
        var iconos = new List<nint>();
        void Apuntar(EstadoIcono estado, int imagenes)
        {
            for (var i = 0; i < imagenes; i++) iconos.Add(banco.Icono.HiconDe(estado, i));
        }
        Apuntar(EstadoIcono.Trabajando, 5);
        banco.ColorDeLaBarra.Cambiar(Barra.Claro);
        Apuntar(EstadoIcono.Trabajando, 5);
        banco.Cambiar(DatosDePrueba.Esperando());
        Apuntar(EstadoIcono.Espera, 2);
        iconos = [.. iconos.Distinct()];
        Assert.Equal(12, iconos.Count);
        Assert.True(IsWindow(ventana));
        Assert.All(iconos, h => Assert.True(EsIcono(h)));

        banco.Dispose();
        Assert.False(IsWindow(ventana));
        Assert.All(iconos, h => Assert.False(EsIcono(h)));
    });

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint ventana);

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO
    {
        public int fIcon;
        public uint xHotspot;
        public uint yHotspot;
        public nint hbmMask;
        public nint hbmColor;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetIconInfo(nint hicon, out ICONINFO info);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(nint objeto);

    /// <summary>Si el handle es un icono vivo (los handles USER llevan un contador de reutilización: uno destruido no vuelve a valer).</summary>
    private static bool EsIcono(nint hicon)
    {
        if (!GetIconInfo(hicon, out var info)) return false;
        // GetIconInfo da copias de los mapas de bits: se borran.
        DeleteObject(info.hbmColor);
        DeleteObject(info.hbmMask);
        return true;
    }
}
