using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Atalaia.Apariencia;
using Atalaia.Diorama;

namespace Atalaia.Tests.Apariencia;

public class RecursosDeTokensTests
{
    private static readonly Tokens Tokens = CargadorDiorama.CargarContrato().Tokens;

    // Unos colores de contraste alto inventados, todos distintos, para saber de dónde sale cada uno.
    internal static readonly ColoresDelSistema Sistema = new(
        Ventana: new Rgb(0, 0, 0), TextoVentana: new Rgb(255, 255, 255), Resaltado: new Rgb(26, 235, 255),
        TextoResaltado: new Rgb(1, 2, 3), TextoGris: new Rgb(63, 242, 63));

    [Fact]
    public void Colores_de_cada_tema_con_sus_claves()
    {
        HiloSta.Ejecutar(() =>
        {
            var claro = RecursosDeTokens.Colores(Tokens, Tema.Claro);
            var oscuro = RecursosDeTokens.Colores(Tokens, Tema.Oscuro);
            Assert.Equal(2 * Tokens.Colores.Count, claro.Count);
            Assert.Equal(claro.Count, oscuro.Count);
            foreach (var (id, par) in Tokens.Colores)
            {
                Assert.Equal(par.Claro.ComoColor(), (Color)claro[NombresDeRecurso.Color(id)]);
                Assert.Equal(par.Oscuro.ComoColor(), (Color)oscuro[NombresDeRecurso.Color(id)]);
                var pincel = Assert.IsType<SolidColorBrush>(oscuro[NombresDeRecurso.Pincel(id)]);
                Assert.True(pincel.IsFrozen);
                Assert.Equal(par.Oscuro.ComoColor(), pincel.Color);
            }
            // Un valor conocido del contrato: ESQUEMA §13 (ficha-espera-fondo = [#F4C04E, #FFD97C]).
            Assert.Equal(Color.FromRgb(0xF4, 0xC0, 0x4E), (Color)claro["Color.FichaEsperaFondo"]);
            Assert.Equal(Color.FromRgb(0xFF, 0xD9, 0x7C), (Color)oscuro["Color.FichaEsperaFondo"]);
        });
    }

    [Fact]
    public void Fuentes_y_movimiento_salen_del_contrato()
    {
        HiloSta.Ejecutar(() =>
        {
            var d = RecursosDeTokens.Fijos(Tokens);
            foreach (var (id, f) in Tokens.Fuentes)
            {
                Assert.Equal($"{f.Familia}, {f.Respaldo}", ((FontFamily)d[NombresDeRecurso.FuenteFamilia(id)]).Source);
                Assert.Equal(f.Tamano, (double)d[NombresDeRecurso.FuenteTamano(id)]);
                Assert.Equal(f.AltoLinea, (double)d[NombresDeRecurso.FuenteAltoLinea(id)]);
                Assert.Equal(f.Peso, ((FontWeight)d[NombresDeRecurso.FuentePeso(id)]).ToOpenTypeWeight());
                Assert.Equal(f.Tabular ? FontNumeralAlignment.Tabular : FontNumeralAlignment.Normal, (FontNumeralAlignment)d[NombresDeRecurso.FuenteCifras(id)]);
            }
            Assert.Equal("Segoe UI Variable Display, Segoe UI", ((FontFamily)d["Fuente.Titulo.Familia"]).Source);
            // espera-parpadeo: 1200 ms, en 1 salto, 3 veces (ESQUEMA §13).
            Assert.Equal(new Duration(TimeSpan.FromMilliseconds(1200)), (Duration)d["Movimiento.EsperaParpadeo"]);
            Assert.Equal(1, (int)d["Movimiento.EsperaParpadeo.Pasos"]);
            Assert.Equal(new RepeatBehavior(3), (RepeatBehavior)d["Movimiento.EsperaParpadeo.Repeticiones"]);
            Assert.Equal(0, (int)d["Movimiento.Boton.Pasos"]);
            Assert.IsType<KeySpline>(d[RecursosDeTokens.ClaveCurva]);
        });
    }

    [Theory]
    [InlineData(1.0, 2)]
    [InlineData(1.25, 3)]
    [InlineData(1.5, 3)]
    [InlineData(1.75, 4)]
    public void Medidas_redondeadas_a_pixeles_fisicos_una_a_una(double escala, int p)
    {
        HiloSta.Ejecutar(() =>
        {
            var d = RecursosDeTokens.Medidas(Tokens, escala);
            Assert.Equal(Tokens.Medidas.Count + Tokens.Pixeles.Count, d.Count);
            foreach (var (id, dip) in Tokens.Medidas)
            {
                var valor = (double)d[NombresDeRecurso.Medida(id)];
                // Cae en un píxel físico entero, con los medios hacia arriba.
                Assert.Equal(Math.Round(dip * escala, MidpointRounding.AwayFromZero), valor * escala, 9);
            }
            foreach (var (id, n) in Tokens.Pixeles) Assert.Equal(n * p, (double)d[NombresDeRecurso.Pixel(id)] * escala, 9);
            // ESQUEMA §13: 10 DIP a 125 % son 13 px (UseLayoutRounding daría 12).
            if (escala == 1.25) Assert.Equal(13, (double)d["Medida.AvisoRelleno"] * escala, 9);
        });
    }
}

public class ContrasteAltoTests
{
    private static readonly Tokens Tokens = CargadorDiorama.CargarContrato().Tokens;

    [Fact]
    public void Cada_par_comprobado_cae_en_un_par_del_sistema()
    {
        // Lo que un tema de contraste de Windows garantiza: texto de ventana sobre ventana (y al revés) y texto de
        // resalte sobre resalte. El resalte sobre la ventana, solo para glifos (el foco).
        var pares = new HashSet<(PapelEnContrasteAlto, PapelEnContrasteAlto)>
        {
            (PapelEnContrasteAlto.Texto, PapelEnContrasteAlto.Fondo),
            (PapelEnContrasteAlto.Fondo, PapelEnContrasteAlto.Texto),
            (PapelEnContrasteAlto.TextoSobreResalte, PapelEnContrasteAlto.Resalte),
        };
        Assert.NotEmpty(Tokens.Contraste);
        foreach (var par in Tokens.Contraste)
        {
            var papel = (PaletaDeContrasteAlto.Papel(par.Frente), PaletaDeContrasteAlto.Papel(par.Fondo));
            var vale = pares.Contains(papel)
                || (par.Tipo == TipoContraste.Glifo && papel == (PapelEnContrasteAlto.Resalte, PapelEnContrasteAlto.Fondo));
            Assert.True(vale, $"{par.Frente} sobre {par.Fondo} ({par.Tipo}) queda como {papel} con contraste alto");
        }
    }

    [Theory]
    [InlineData("panel-fondo", PapelEnContrasteAlto.Fondo)]
    [InlineData("tarjeta-espera-hover", PapelEnContrasteAlto.Fondo)]
    [InlineData("barra-pista", PapelEnContrasteAlto.Fondo)]
    [InlineData("texto", PapelEnContrasteAlto.Texto)]
    [InlineData("panel-borde", PapelEnContrasteAlto.Texto)]
    [InlineData("uso-rojo-medio", PapelEnContrasteAlto.Texto)]
    [InlineData("texto-desactivado", PapelEnContrasteAlto.Desactivado)]
    [InlineData("foco", PapelEnContrasteAlto.Resalte)]
    [InlineData("ficha-limite-fondo", PapelEnContrasteAlto.Resalte)]
    [InlineData("ficha-limite-texto", PapelEnContrasteAlto.TextoSobreResalte)]
    [InlineData("boton-primario-fondo", PapelEnContrasteAlto.Texto)]
    [InlineData("boton-primario-texto", PapelEnContrasteAlto.Fondo)]
    public void Papel_de_algunos_colores(string id, PapelEnContrasteAlto papel)
    {
        Assert.True(Tokens.Colores.ContainsKey(id), id);
        Assert.Equal(papel, PaletaDeContrasteAlto.Papel(id));
    }

    [Fact]
    public void El_diccionario_de_contraste_alto_usa_solo_colores_del_sistema()
    {
        HiloSta.Ejecutar(() =>
        {
            var s = RecursosDeTokensTests.Sistema;
            var permitidos = new[] { s.Ventana, s.TextoVentana, s.Resaltado, s.TextoResaltado, s.TextoGris }.Select(c => c.ComoColor()).ToHashSet();
            var d = RecursosDeTokens.ColoresDeContrasteAlto(Tokens, s);
            Assert.Equal(2 * Tokens.Colores.Count, d.Count);
            foreach (var id in Tokens.Colores.Keys) Assert.Contains((Color)d[NombresDeRecurso.Color(id)], permitidos);
            Assert.Equal(s.Ventana.ComoColor(), ((SolidColorBrush)d["Brush.PanelFondo"]).Color);
            Assert.Equal(s.TextoVentana.ComoColor(), ((SolidColorBrush)d["Brush.Texto"]).Color);
        });
    }
}

public class TemaDeLaAppTests
{
    private static readonly Tokens Tokens = CargadorDiorama.CargarContrato().Tokens;

    private static Color ColorDe(ResourceDictionary d, string clave) => ((SolidColorBrush)d[clave]).Color;

    [Fact]
    public void Cambia_los_colores_en_caliente_y_avisa()
    {
        HiloSta.Ejecutar(() =>
        {
            var fuente = new FuenteDeAparienciaFija(EstadoDeApariencia.PorDefecto);
            var app = new ResourceDictionary();
            using var tema = new TemaDeLaApp(Tokens, fuente, app);
            var avisos = 0;
            tema.ColoresCambiados += (_, _) => avisos++;
            Assert.Equal(Tokens.Colores["panel-fondo"].Oscuro.ComoColor(), ColorDe(app, "Brush.PanelFondo"));
            Assert.Equal(13.0, (double)app["Fuente.Nombre.Tamano"]);

            fuente.Cambiar(EstadoDeApariencia.PorDefecto with { Barra = Barra.Claro });
            Assert.Equal(Tokens.Colores["panel-fondo"].Claro.ComoColor(), ColorDe(app, "Brush.PanelFondo"));
            Assert.Equal(Tokens.Colores["panel-borde"].Claro, tema.Color("panel-borde"));
            Assert.Equal(1, avisos);

            // Solo cambian las animaciones de Windows: los colores no se tocan.
            fuente.Cambiar(fuente.Actual with { AnimacionesDeWindows = false });
            Assert.Equal(1, avisos);

            // El tamaño del texto: crece la letra, hasta lo que cabe, y no el alto de línea ni los colores.
            fuente.Cambiar(fuente.Actual with { EscalaDeTexto = 1.1 });
            Assert.Equal(13 * 1.1, (double)app["Fuente.Nombre.Tamano"], 6);
            fuente.Cambiar(fuente.Actual with { EscalaDeTexto = 2.25 });
            Assert.Equal(13 * RecursosDeTokens.LetraMaxima, (double)app["Fuente.Nombre.Tamano"], 6);
            Assert.Equal(20.0, (double)app["Fuente.Nombre.AltoLinea"]);
            fuente.Cambiar(fuente.Actual with { EscalaDeTexto = 1 });
            Assert.Equal(13.0, (double)app["Fuente.Nombre.Tamano"]);
            Assert.Equal(1, avisos);

            var sistema = RecursosDeTokensTests.Sistema;
            fuente.Cambiar(fuente.Actual with { ContrasteAlto = true, ColoresDelSistema = sistema });
            Assert.Equal(sistema.Ventana.ComoColor(), ColorDe(app, "Brush.PanelFondo"));
            Assert.Equal(sistema.TextoVentana, tema.Color("panel-borde"));
            Assert.Equal(2, avisos);

            // Otro tema de contraste: cambian sus colores aunque siga el contraste alto.
            var otro = sistema with { Ventana = new Rgb(255, 250, 239) };
            fuente.Cambiar(fuente.Actual with { ColoresDelSistema = otro });
            Assert.Equal(otro.Ventana.ComoColor(), ColorDe(app, "Brush.PanelFondo"));
            Assert.Equal(3, avisos);

            // Sigue habiendo un solo diccionario de colores y uno de fijos.
            Assert.Equal(2, app.MergedDictionaries.Count);
        });
    }

    [Fact]
    public void Un_DynamicResource_se_entera_del_cambio()
    {
        HiloSta.Ejecutar(() =>
        {
            var fuente = new FuenteDeAparienciaFija(EstadoDeApariencia.PorDefecto);
            var borde = new System.Windows.Controls.Border();
            using var tema = new TemaDeLaApp(Tokens, fuente, borde.Resources);
            borde.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "Brush.PanelFondo");
            Assert.Equal(Tokens.Colores["panel-fondo"].Oscuro.ComoColor(), ((SolidColorBrush)borde.Background).Color);
            fuente.Cambiar(EstadoDeApariencia.PorDefecto with { Barra = Barra.Claro });
            Assert.Equal(Tokens.Colores["panel-fondo"].Claro.ComoColor(), ((SolidColorBrush)borde.Background).Color);
        });
    }
}

public class DetectorDeAparienciaTests
{
    private sealed class LectorDePrueba : ILectorDeApariencia
    {
        public EstadoDeApariencia Estado { get; set; } = EstadoDeApariencia.PorDefecto;

        public int Lecturas { get; private set; }

        public EstadoDeApariencia Leer()
        {
            Lecturas++;
            return Estado;
        }
    }

    [Fact]
    public void Relee_con_WM_SETTINGCHANGE_y_avisa_solo_si_cambia()
    {
        HiloSta.Ejecutar(() =>
        {
            var lector = new LectorDePrueba();
            using var detector = new DetectorDeApariencia(lector);
            var cambios = new List<CambioDeApariencia>();
            detector.Cambio += (_, e) => cambios.Add(e);
            Assert.Equal(Barra.Oscuro, detector.Actual.Barra);

            // Lo que manda Windows al cambiar el color de la barra: WM_SETTINGCHANGE con «ImmersiveColorSet».
            lector.Estado = EstadoDeApariencia.PorDefecto with { Barra = Barra.Claro };
            Mensajes.Enviar(detector.Hwnd, 0x001A, "ImmersiveColorSet");
            var cambio = Assert.Single(cambios);
            Assert.True(cambio.CambiaLaBarra);
            Assert.True(cambio.CambianLosColores);
            Assert.Equal(Tema.Claro, detector.Actual.Tema);

            // Otro aviso sin cambios: relee, pero no avisa.
            var lecturas = lector.Lecturas;
            Mensajes.Enviar(detector.Hwnd, 0x001A, null);
            Mensajes.Enviar(detector.Hwnd, 0x0015, null); // WM_SYSCOLORCHANGE
            Assert.Equal(lecturas + 2, lector.Lecturas);
            Assert.Single(cambios);
        });
    }

    [Fact]
    public void Avisa_del_cambio_de_hora_sin_releer_la_apariencia() => HiloSta.Ejecutar(() =>
    {
        // La misma ventana oye WM_TIMECHANGE: el reloj del motor lo usa para el cielo.
        var lector = new LectorDePrueba();
        using var detector = new DetectorDeApariencia(lector);
        var horas = 0;
        detector.HoraCambiada += (_, _) => horas++;
        var lecturas = lector.Lecturas;
        Mensajes.Enviar(detector.Hwnd, 0x001E, null); // WM_TIMECHANGE
        Assert.Equal(1, horas);
        Assert.Equal(lecturas, lector.Lecturas);
    });

    [Fact]
    public void Lee_el_sistema_de_verdad()
    {
        // Solo que se puede leer sin fallar y es coherente: el valor depende del equipo.
        HiloSta.Ejecutar(() =>
        {
            using var detector = new DetectorDeApariencia();
            var a = detector.Actual;
            Assert.Equal(a.ContrasteAlto, a.ColoresDelSistema is not null);
            Assert.Equal(a.Barra == Barra.Claro ? Tema.Claro : Tema.Oscuro, a.Tema);
        });
    }
}

// SendMessage con una cadena en lParam, como la difusión de WM_SETTINGCHANGE.
internal static class Mensajes
{
    public static void Enviar(IntPtr hwnd, uint mensaje, string? texto)
    {
        var p = texto is null ? IntPtr.Zero : System.Runtime.InteropServices.Marshal.StringToHGlobalUni(texto);
        try { SendMessageW(hwnd, mensaje, IntPtr.Zero, p); }
        finally { if (p != IntPtr.Zero) System.Runtime.InteropServices.Marshal.FreeHGlobal(p); }
    }

    // DllImport y no LibraryImport: el proyecto de pruebas no admite código no seguro.
#pragma warning disable SYSLIB1054
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessageW(IntPtr hwnd, uint mensaje, IntPtr wParam, IntPtr lParam);
#pragma warning restore SYSLIB1054
}
