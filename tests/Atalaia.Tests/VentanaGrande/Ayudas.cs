using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Ajustes;
using Atalaia.Aldea;
using Atalaia.Apariencia;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Historial;
using Atalaia.Motor;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Atalaia.Tests.Motor;
using Atalaia.Tests.Panel.Vistas;
using Atalaia.VentanaGrande;

namespace Atalaia.Tests.VentanaGrande;

/// <summary>La ventana grande con las cuentas del boceto, sin ventana: la barra de título y la aldea en un panel del tamaño pedido.</summary>
internal sealed class AldeaDePrueba : IDisposable
{
    /// <summary>El día y la hora del boceto: jueves 3 de diciembre de 2026, 12:41.</summary>
    public static readonly DateTimeOffset HoraDelBoceto = new(2026, 12, 3, 12, 41, 0, TimeSpan.Zero);

    private readonly MotorDePrueba _motor;
    private readonly double _escala;

    public AldeaDePrueba(int ancho, int alto, int cuentas = 4, Tema tema = Tema.Claro, Cielo cielo = Cielo.Dia, Epoca epoca = Epoca.Verano, string escenario = "normal", bool quieto = true, bool contrasteAlto = false, double escala = 1, bool aLaVista = true,
        Instantanea? foto = null, AccionesDelPanel? conAcciones = null)
    {
        _motor = new MotorDePrueba(quieto ? ModoAnimaciones.Nunca : ModoAnimaciones.Siempre, HoraDelBoceto, TimeZoneInfo.Utc);
        _motor.MotorDelDiorama.Tema = tema;
        Estado = new FuenteDemo(CargadorDiorama.CargarDemo(MotorDePrueba.Contrato), SynchronizationContext.Current!, _motor.Tiempo, cuentas);
        if (escenario != "normal") Estado.CambiarEscenario(escenario);
        HiloSta.Vaciar();
        Historial = new AlmacenDeHistorial(null, _motor.Tiempo);
        HistorialDeDemo.Sembrar(Historial, _motor.Tiempo);
        Ajustes = new AlmacenDeAjustes(null);
        var sistema = new ColoresDelSistema(new Rgb(0, 0, 0), new Rgb(255, 255, 255), new Rgb(26, 235, 255), new Rgb(0, 0, 0), new Rgb(63, 242, 63));
        Apariencia = new FuenteDeAparienciaFija(new EstadoDeApariencia(tema == Tema.Claro ? Atalaia.Diorama.Barra.Claro : Atalaia.Diorama.Barra.Oscuro, contrasteAlto, !quieto, contrasteAlto ? sistema : null));
        var acciones = conAcciones ?? new AccionesDelPanel { AbrirCuenta = c => Abiertas.Add(c.Id), AbrirSesion = (_, s) => Abiertas.Add(s.Titulo) };
        Aldea = new VistaDeAldea(new FuentesDeLaAldea(foto is null ? Estado : new FuenteQueCambia(foto), Historial, Ajustes, acciones, _motor.MotorDelDiorama, Apariencia) { Reloj = _motor.Tiempo, Zona = TimeZoneInfo.Utc })
        {
            EpocaFija = epoca, CieloFijo = cielo,
        };
        Barra = new BarraDeTitulo();
        ContextoDeVista.SetArte(Barra, _motor.MotorDelDiorama);
        ContextoDeVista.SetContrato(Barra, MotorDePrueba.Contrato);
        ContextoDeVista.SetTema(Barra, tema);
        Aldea.Refrescada += (_, _) => Barra.Poner(Estado.Instantanea.Cuentas);
        DockPanel.SetDock(Barra, Dock.Top);
        Raiz = new DockPanel { UseLayoutRounding = true, SnapsToDevicePixels = true, Children = { Barra, Aldea } };
        _escala = escala;
        VisualTreeHelper.SetRootDpi(Raiz, new DpiScale(escala, escala));
        var recursos = RecursosDePrueba.Crear(MotorDePrueba.Contrato, tema, escala);
        if (contrasteAlto) recursos.MergedDictionaries.Add(RecursosDeTokens.ColoresDeContrasteAlto(MotorDePrueba.Contrato.Tokens, sistema));
        Raiz.Resources = recursos;
        Medir(ancho, alto);
        Aldea.ALaVista = aLaVista;
        Barra.Poner(Estado.Instantanea.Cuentas);
        Asentar();
    }

    public DockPanel Raiz { get; }
    public VistaDeAldea Aldea { get; }
    public BarraDeTitulo Barra { get; }
    public FuenteDemo Estado { get; }
    public AlmacenDeHistorial Historial { get; }
    public AlmacenDeAjustes Ajustes { get; }
    public FuenteDeAparienciaFija Apariencia { get; }
    public MotorDePrueba Motor => _motor;
    public List<string> Abiertas { get; } = [];

    /// <summary>En DIP.</summary>
    public void Medir(int ancho, int alto)
    {
        (Raiz.Width, Raiz.Height) = (ancho, alto);
        Raiz.Measure(new Size(ancho, alto));
        Raiz.Arrange(new Rect(0, 0, ancho, alto));
        Raiz.UpdateLayout();
    }

    /// <summary>Espera a que la ladera pedida esté puesta y todo, colocado.</summary>
    public void Asentar()
    {
        Aldea.Refrescar();
        HiloSta.Bombear(() => Aldea.Lienzo.AlDia, TimeSpan.FromSeconds(10));
        HiloSta.Vaciar();
        Raiz.UpdateLayout();
    }

    public BitmapSource Foto()
    {
        var b = new RenderTargetBitmap((int)Math.Round(Raiz.Width * _escala), (int)Math.Round(Raiz.Height * _escala), 96 * _escala, 96 * _escala, PixelFormats.Pbgra32);
        b.Render(Raiz);
        b.Freeze();
        return b;
    }

    public void Guardar(string ruta)
    {
        var c = new PngBitmapEncoder { Frames = { BitmapFrame.Create(Foto()) } };
        using var f = File.Create(ruta);
        c.Save(f);
    }

    public void Dispose()
    {
        Aldea.Dispose();
        Historial.Dispose();
        Ajustes.Dispose();
        _motor.Dispose();
    }
}
