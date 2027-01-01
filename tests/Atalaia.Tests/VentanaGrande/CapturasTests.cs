using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Ajustes;
using Atalaia.Aldea;
using Atalaia.Apariencia;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Motor;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Atalaia.Tests.Idioma;
using Atalaia.Tests.Motor;
using Atalaia.Tests.Estado;
using Atalaia.Tests.Panel.Vistas;
using Xunit.Abstractions;

namespace Atalaia.Tests.VentanaGrande;

/// <summary>
/// Capturas de la vista para compararlas a ojo con el boceto: <c>ALDEA_CAPTURAS</c> = la carpeta donde dejarlas y
/// <c>ALDEA_CUALES</c> = qué, una por espacio: <c>ancho x alto [x escala en %] - cuentas - tema - hora - época - escenario - elegida</c>, o
/// <c>panel-dark</c> y <c>ajustes-light</c> (y <c>-sin</c>, sin atajo propio), o <c>foto-dark</c> y <c>foto-light</c>, el panel del README. Si en
/// la carpeta está la del boceto con el mismo nombre (<c>boc-….png</c>), deja también <c>dif-….png</c> con lo que cambia en
/// negro. <c>mascotas-light</c> y <c>creador-dark</c> son la galería y el creador. <c>ALDEA_IDIOMA=en</c> las hace en inglés. Sin las variables, no hace nada.
/// </summary>
[Collection(CambiaElIdioma.Nombre)]
public sealed class CapturasTests(ITestOutputHelper salida)
{
    [Fact]
    public void Capturas()
    {
        if (Environment.GetEnvironmentVariable("ALDEA_CAPTURAS") is not { Length: > 0 } carpeta) return;
        if (Environment.GetEnvironmentVariable("ALDEA_IDIOMA") == "en") Idiomas.Poner(IdiomaElegido.Ingles, formatos: System.Globalization.CultureInfo.GetCultureInfo("en-US"));
        try { Todas(carpeta); }
        finally { IdiomaDeLasPruebas.Poner(); }
    }

    private void Todas(string carpeta)
    {
        foreach (var cual in (Environment.GetEnvironmentVariable("ALDEA_CUALES") ?? "1920x1032-4-light-dia-verano-normal-").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = cual.Split('-');
            if (p[0] == "foto")
            {
                HiloSta.Ejecutar(() => DelPanelConArte(carpeta, cual, p[1] == "dark" ? Tema.Oscuro : Tema.Claro));
                continue;
            }
            if (p[0] is "mascotas" or "creador")
            {
                HiloSta.Ejecutar(() => DeLasMascotas(carpeta, cual, p[0] == "creador", p[1] == "dark" ? Tema.Oscuro : Tema.Claro));
                continue;
            }
            if (p[0] is "panel" or "ajustes")
            {
                HiloSta.Ejecutar(() => DelPanel(carpeta, cual, p[0] == "ajustes", p[1] == "dark" ? Tema.Oscuro : Tema.Claro));
                continue;
            }
            var medida = p[0].Split('x');
            HiloSta.Ejecutar(() =>
            {
                using var a = new AldeaDePrueba(int.Parse(medida[0]), int.Parse(medida[1]), int.Parse(p[1]), p[2] == "dark" ? Tema.Oscuro : Tema.Claro,
                    p[3] switch { "noche" => Cielo.Noche, "atardecer" => Cielo.Atardecer, _ => Cielo.Dia },
                    p[4] switch { "navidad" => Epoca.Navidad, "invierno" => Epoca.Invierno, "primavera" => Epoca.Primavera, "otono" => Epoca.Otono, _ => Epoca.Verano },
                    p[5], contrasteAlto: p.Contains("contraste"), escala: medida.Length > 2 ? int.Parse(medida[2]) / 100.0 : 1);
                if (p.Length > 6 && p[6].Length > 0 && p[6] != "contraste") a.Aldea.Elegir(p[6]);
                a.Asentar();
                a.Guardar(Path.Combine(carpeta, "app-" + cual + ".png"));
                if (File.Exists(Path.Combine(carpeta, "boc-" + cual + ".png"))) Comparar(carpeta, cual);
            });
        }
    }

    // El panel entero con los datos de ejemplo y las habitaciones pintadas, al doble: la imagen del README
    private static void DelPanelConArte(string carpeta, string cual, Tema tema)
    {
        var demo = new FuenteDemo(CargadorDiorama.CargarDemo(MotorDePrueba.Contrato), SynchronizationContext.Current!, new RelojFijo(AldeaDePrueba.HoraDelBoceto));
        using var panel = new PanelDePrueba(new AccionesDelPanel { AbrirVentanaGrande = () => { } }, demo.Instantanea.Cuentas, tema: tema, alto: 1000, escala: 2);
        panel.Guardar(Path.Combine(carpeta, "app-" + cual + ".png"));
    }

    // La galería de mascotas o el creador, al doble, de día en claro y de noche en oscuro: la otra imagen del README
    private static void DeLasMascotas(string carpeta, string cual, bool creador, Tema tema)
    {
        var ahora = new DateTimeOffset(2026, 7, 3, tema == Tema.Claro ? 12 : 22, 41, 0, TimeSpan.Zero);
        using var panel = new PanelDePrueba(new AccionesDelPanel { AbrirVentanaGrande = () => { } }, [AlgoVaMalDePrueba.Personal], tema: tema, alto: 1000, escala: 2, ahora: ahora);
        panel.Mostrar();
        panel.Vista.AbrirMascotas();
        if (creador)
        {
            var B = MotorDePrueba.Contrato.Mascotas.Creador;
            panel.Almacen.Cambiar(a => a with
            {
                General = a.General with
                {
                    Personaje = B.DeSerie[Creador.Inicio] with { Piel = "canela", Pelo = "mono", ColorDelPelo = "rosa", Cara = "pecas", Gafas = "redondas", Ropa = "peto", ColorDeLaRopa = "amarillo", Accesorio = "bufanda" },
                },
            });
            panel.Vista.Mascotas!.Elegir(AjustesGenerales.AMedida);
            panel.Asentar();
            panel.Pulsar(T.Creador_Pelo, panel.Vista.Mascotas);
        }
        panel.Asentar();
        panel.Guardar(Path.Combine(carpeta, "app-" + cual + ".png"));
    }

    // El panel (su cabecera) o Ajustes, con lo de la ventana grande
    private static void DelPanel(string carpeta, string cual, bool ajustes, Tema tema)
    {
        var contrato = MotorDePrueba.Contrato;
        using var almacen = new AlmacenDeAjustes(null);
        almacen.Cambiar(a => a with { General = a.General with { AtajoDeVentana = cual.EndsWith("sin", StringComparison.Ordinal) ? null : new Atajo(ModificadoresAtajo.Win | ModificadoresAtajo.Shift, 0x4F) } });
        var acciones = new AccionesDelPanel { AbrirVentanaGrande = () => { } };
        var estado = new FuenteDemo(CargadorDiorama.CargarDemo(contrato), SynchronizationContext.Current!);
        System.Windows.FrameworkElement v = ajustes ? new VistaAjustes(almacen, new EntornoDeAjustes(), acciones, () => { })
            : new VistaPanel(estado, acciones, new ArteDePrueba(contrato), contrato, null, almacen);
        ContextoDeVista.SetArte(v, new ArteDePrueba(contrato));
        ContextoDeVista.SetTema(v, tema);
        var caja = new System.Windows.Controls.Border { Child = v };
        caja.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, NombresDeRecurso.Pincel("panel-fondo"));
        caja.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, NombresDeRecurso.Pincel("texto"));
        caja.Resources = RecursosDePrueba.Crear(contrato, tema, 1);
        ContextoDeVista.SetContrato(v, contrato);
        caja.Measure(new(400, double.PositiveInfinity));
        caja.Arrange(new(0, 0, 400, caja.DesiredSize.Height));
        caja.UpdateLayout();
        var b = new RenderTargetBitmap(400, (int)caja.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        b.Render(caja);
        using var f = File.Create(Path.Combine(carpeta, "app-" + cual + ".png"));
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(b) } }.Save(f);
    }

    private void Comparar(string carpeta, string cual)
    {
        var (a, w, h) = Leer("app-");
        var (b, w2, h2) = Leer("boc-");
        if ((w, h) != (w2, h2))
        {
            salida.WriteLine($"{cual}: miden {w}x{h} y {w2}x{h2}");
            return;
        }
        var n = 0;
        for (var i = 0; i < a.Length; i += 4)
        {
            var d = Math.Max(Math.Abs(a[i] - b[i]), Math.Max(Math.Abs(a[i + 1] - b[i + 1]), Math.Abs(a[i + 2] - b[i + 2])));
            if (d > 24) n++;
            for (var k = 0; k < 3; k++) a[i + k] = d > 24 ? (byte)0 : (byte)(200 + a[i + k] / 5);
        }
        salida.WriteLine($"{cual}: cambian {n} píxeles ({100.0 * n / (w * h):0.00} %)");
        var c = new PngBitmapEncoder { Frames = { BitmapFrame.Create(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, a, w * 4)) } };
        using var f = File.Create(Path.Combine(carpeta, "dif-" + cual + ".png"));
        c.Save(f);

        (byte[], int, int) Leer(string cuya)
        {
            var i = new FormatConvertedBitmap(BitmapFrame.Create(new Uri(Path.Combine(carpeta, cuya + cual + ".png")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgr32, null, 0);
            var px = new byte[i.PixelWidth * i.PixelHeight * 4];
            i.CopyPixels(px, i.PixelWidth * 4, 0);
            return (px, i.PixelWidth, i.PixelHeight);
        }
    }
}
