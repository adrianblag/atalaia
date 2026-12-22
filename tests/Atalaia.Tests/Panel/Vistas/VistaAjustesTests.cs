using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Xunit;
using Xunit.Abstractions;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>Ayudas de las vistas: lo de WPF va en <see cref="HiloSta"/>; lo que se pinta, solo si <see cref="RenderFueraDePantalla"/> funciona.</summary>
internal static class AyudasDeVistas
{
    public static readonly Lazy<Contrato> Contrato = new(CargadorDiorama.CargarContrato);

    /// <summary>Deja hechas las medidas y los colores de los tokens en <paramref name="e"/> y lo coloca a ese ancho.</summary>
    public static void Colocar(FrameworkElement e, double escala = 1, Tema tema = Tema.Claro, double ancho = 376)
    {
        e.Resources = RecursosDePrueba.Crear(Contrato.Value, tema, escala);
        ContextoDeVista.SetContrato(e, Contrato.Value);
        e.Measure(new Size(ancho, double.PositiveInfinity));
        e.Arrange(new Rect(0, 0, ancho, e.DesiredSize.Height));
        e.UpdateLayout();
    }

    public static void Pulsar(ButtonBase b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b));

    public static T Patron<T>(UIElement e, PatternInterface patron) where T : class =>
        (T)UIElementAutomationPeer.CreatePeerForElement(e).GetPattern(patron);

    /// <summary>Si se ve: él y todos los de encima visibles (IsVisible pide una ventana de verdad).</summary>
    public static bool SeVe(DependencyObject e)
    {
        for (var d = e; d is not null; d = VisualTreeHelper.GetParent(d))
            if (d is UIElement u && u.Visibility != Visibility.Visible) return false;
        return true;
    }

    public static IEnumerable<T> Descendientes<T>(DependencyObject d)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var h = VisualTreeHelper.GetChild(d, i);
            if (h is T t) yield return t;
            foreach (var x in Descendientes<T>(h)) yield return x;
        }
    }
}

public class VistaAjustesTests(ITestOutputHelper salida)
{
    private static readonly FichaDeCuenta[] Tres =
    [
        Ficha("trabajo1", "Claude · Trabajo 1", AppDeCuenta.Claude, "estudio"),
        Ficha("personal", "Claude · Personal", AppDeCuenta.Claude, "despacho"),
        Ficha("google", "Google AI Pro", AppDeCuenta.Antigravity, "espacio"),
    ];

    private static FichaDeCuenta Ficha(string id, string nombre, AppDeCuenta app, string sala) => new()
    {
        Id = id, App = app, Nombre = nombre, NombrePorDefecto = nombre, Sala = sala, Oculta = false, EstadoApp = EstadoApp.Abierta,
    };

    private static (VistaAjustes Vista, AlmacenDeAjustes Almacen, EntornoDeAjustes Entorno) Crear(AccionesDelPanel? acciones = null, double escala = 1, AjustesApp? iniciales = null)
    {
        var almacen = new AlmacenDeAjustes(null, iniciales: iniciales);
        var entorno = new EntornoDeAjustes { Cuentas = Tres };
        var vista = new VistaAjustes(almacen, entorno, acciones ?? new AccionesDelPanel(), () => { }, anadirCuenta: _ => { });
        AyudasDeVistas.Colocar(vista, escala);
        return (vista, almacen, entorno);
    }

    private static List<string> Textos(DependencyObject d) =>
        [.. AyudasDeVistas.Descendientes<TextBlock>(d).Where(AyudasDeVistas.SeVe).Select(t => t.Text)];

    [Theory]
    [InlineData("estudio", "Estudio")]
    [InlineData("espacio", "Espacio")]
    [InlineData("taller", "Taller")]
    public void Sala_DaElNombreDeLaPagina(string id, string nombre) => Assert.Equal(nombre, global::Atalaia.Panel.Vistas.Textos.Sala(id));

    [Fact]
    public void Ordenar_SigueLosAjustesYDejaLasNuevasDetras()
    {
        var ajustes = AjustesApp.PorDefecto with { PorCuenta = [new AjustesDeCuenta("google"), new AjustesDeCuenta("trabajo1")] };
        var orden = VistaAjustes.Ordenar(Tres, ajustes).Select(c => c.Id);
        Assert.Equal(["google", "trabajo1", "personal"], orden);
    }

    [Fact]
    public void Plegada_EnsenaLasCuentasYLoGeneralDeLaFase1() => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, _) = Crear();
        using var _a = almacen;
        Assert.Equal(["trabajo1", "personal", "google"], vista.Cuentas.Select(c => c.Id));
        Assert.All(vista.Cuentas, c => Assert.False(c.Abierta));
        var textos = Textos(vista);
        Assert.Contains("Cuentas", textos);
        Assert.Contains("Animaciones", textos);
        Assert.Contains("Abrir Atalaia", textos);
        Assert.Contains("Atajo", textos);
        Assert.Contains("Mayús", textos);
        Assert.Contains("Atalaia " + VistaAjustes.Version, textos);
        // Lo que aún no hace nada no se ofrece.
        Assert.DoesNotContain("Añadir cuenta de Claude…", textos);
        Assert.DoesNotContain("Arrancar con Windows", textos);
        Assert.DoesNotContain("Qué abre", textos);
        Assert.DoesNotContain("Ventana grande", textos);
        // La de Directory.Build.props, sin lo que le añade la compilación («1.1.0+…»)
        var entera = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(VistaAjustes).Assembly)!.InformationalVersion;
        Assert.Equal(entera.Split('+')[0], VistaAjustes.Version);
    });

    [Fact]
    public void ConSuAccionYConLaFase6_SeOfrecenAnadirYArrancar() => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, entorno) = Crear(new AccionesDelPanel { AnadirCuenta = _ => null! });
        using var _a = almacen;
        entorno.ArrancarConWindowsDisponible = true;
        vista.UpdateLayout();
        var textos = Textos(vista);
        Assert.Contains("Añadir cuenta de Claude…", textos);
        Assert.Contains("Arrancar con Windows", textos);
    });

    private static Interruptor Interruptor(DependencyObject vista, string nombre) =>
        AyudasDeVistas.Descendientes<Interruptor>(vista).First(i => AutomationProperties.GetName(i) == nombre && AyudasDeVistas.SeVe(i));

    [Fact]
    public void SegundoPlanoYConWindows_SoloDondeTocaYConLaNotaDeLoPendiente() => HiloSta.Ejecutar(() =>
    {
        var cambios = new List<(string, bool)>();
        var (vista, almacen, entorno) = Crear(new AccionesDelPanel { CambiarSegundoPlano = (id, v) => cambios.Add((id, v)) });
        using var _a = almacen;
        entorno.Cuentas = [Tres[0] with { SegundoPlano = false, SegundoPlanoPendiente = true }, Tres[1] with { SegundoPlano = true }, Tres[2]];
        entorno.ArrancarConWindowsDisponible = true;
        vista.Mostrar("trabajo1");
        vista.UpdateLayout();
        var textos = Textos(vista);
        Assert.Contains("Seguir en segundo plano al cerrar", textos);
        Assert.Contains("Se guarda cuando cierres Claude · Trabajo 1.", textos);
        Assert.Contains("Abrir con Windows, en segundo plano", textos);
        var segundo = Interruptor(vista, "Seguir en segundo plano al cerrar");
        Assert.Contains(vista.FilasDeTeclado(), f => f.Contains(segundo));
        AyudasDeVistas.Patron<IToggleProvider>(segundo, PatternInterface.Toggle).Toggle();
        Assert.Equal([("trabajo1", true)], cambios);
        AyudasDeVistas.Patron<IToggleProvider>(Interruptor(vista, "Abrir con Windows, en segundo plano"), PatternInterface.Toggle).Toggle();
        Assert.True(almacen.Actuales.De("trabajo1")?.ConWindows);

        // Antigravity: sin segundo plano (es cosa de Claude) y «Abrir con Windows» a secas.
        vista.Mostrar("google");
        vista.UpdateLayout();
        textos = Textos(vista);
        Assert.DoesNotContain("Seguir en segundo plano al cerrar", textos);
        Assert.Contains("Abrir con Windows", textos);
    });

    [Fact]
    public void OcultarIconos_SoloConLaBandejaDeWindows() => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, entorno) = Crear();
        using var _a = almacen;
        Assert.DoesNotContain("Ocultar los iconos de Claude y Google", Textos(vista));
        entorno.IconosDisponibles = true;
        vista.UpdateLayout();
        Assert.Contains("Ocultar los iconos de Claude y Google", Textos(vista));
        Assert.Contains("Claude, Antigravity y Gemini pasan a la flecha ^, junto al reloj.", Textos(vista));
        AyudasDeVistas.Patron<IToggleProvider>(Interruptor(vista, "Ocultar los iconos de Claude y Google"), PatternInterface.Toggle).Toggle();
        Assert.True(almacen.Actuales.General.OcultarIconos);
    });

    [Fact]
    public void PrimerosPasos_CuatroPasosYListoVuelve() => HiloSta.Ejecutar(() =>
    {
        using var almacen = new AlmacenDeAjustes(null);
        var entorno = new EntornoDeAjustes
        {
            Cuentas = [Tres[0] with { SegundoPlano = true, SesionDeUso = SesionDeUso.Iniciada }, Tres[1] with { SegundoPlano = true }, Tres[2]],
            IconosDisponibles = true,
        };
        var volver = 0;
        var vista = new VistaPrimerosPasos(almacen, entorno, new AccionesDelPanel { CambiarSegundoPlano = (_, _) => { } }, () => volver++);
        AyudasDeVistas.Colocar(vista);
        vista.Mostrar();
        var titulos = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            titulos.Add(vista.TituloDelPaso);
            Assert.Equal(i == 3 ? "Listo" : "Siguiente", ((TextBlock)vista.Siguiente.Content).Text);
            AyudasDeVistas.Pulsar(vista.Siguiente);
        }
        Assert.Equal(["Atalaia está junto al reloj", "Tus cuentas", "Claude, en segundo plano", "Menos iconos junto al reloj"], titulos);
        Assert.Equal(1, volver);

        // Sin segundo plano que cambiar ni bandeja de Windows (la demostración), solo los dos primeros.
        var corta = new VistaPrimerosPasos(almacen, entorno, new AccionesDelPanel(), () => volver++);
        entorno.IconosDisponibles = false;
        AyudasDeVistas.Colocar(corta);
        corta.Mostrar();
        AyudasDeVistas.Pulsar(corta.Siguiente);
        Assert.Equal("Listo", ((TextBlock)corta.Siguiente.Content).Text);
    });

    [Fact]
    public void LaCabecera_DespliegaUnaCuentaCadaVez() => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, _) = Crear();
        using var _a = almacen;
        var cabeceras = AyudasDeVistas.Descendientes<BotonPixel>(vista).Where(b => b.Desplegado is not null).ToList();
        Assert.Equal(3, cabeceras.Count);
        AyudasDeVistas.Pulsar(cabeceras[1]);
        Assert.Equal([false, true, false], vista.Cuentas.Select(c => c.Abierta));
        Assert.Equal(ExpandCollapseState.Expanded, AyudasDeVistas.Patron<IExpandCollapseProvider>(cabeceras[1], PatternInterface.ExpandCollapse).ExpandCollapseState);
        AyudasDeVistas.Pulsar(cabeceras[0]);
        Assert.Equal([true, false, false], vista.Cuentas.Select(c => c.Abierta));
        AyudasDeVistas.Pulsar(cabeceras[0]);
        Assert.All(vista.Cuentas, c => Assert.False(c.Abierta));
    });

    [Fact]
    public void LaCuentaAbierta_CambiaNombreOcultaYOrdenEnElAlmacen() => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, _) = Crear();
        using var _a = almacen;
        vista.Mostrar("personal");
        vista.UpdateLayout();
        Assert.Equal([false, true, false], vista.Cuentas.Select(c => c.Abierta));

        // Nombre: se aplica al salir del campo; el de por defecto se guarda como «ninguno».
        var campo = AyudasDeVistas.Descendientes<CampoPixel>(vista).Single(AyudasDeVistas.SeVe);
        Assert.Equal("Claude · Personal", campo.Text);
        campo.Text = "  Casa  ";
        campo.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, campo, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
        Assert.Equal("Casa", almacen.Actuales.De("personal")?.Nombre);
        campo.Text = "Claude · Personal";
        campo.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, campo, null) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
        Assert.Null(almacen.Actuales.De("personal")?.Nombre);

        // Mostrar en el panel: un interruptor que el Narrador alterna.
        var mostrar = AyudasDeVistas.Descendientes<Interruptor>(vista).First(AyudasDeVistas.SeVe);
        Assert.True(mostrar.Activo);
        AyudasDeVistas.Patron<IToggleProvider>(mostrar, PatternInterface.Toggle).Toggle();
        Assert.True(almacen.Actuales.De("personal")?.Oculta);
        Assert.Contains("oculta", Textos(vista));

        // Orden: baja una; en el último sitio, «Bajar» se desactiva.
        var bajar = AyudasDeVistas.Descendientes<BotonPixel>(vista).Single(b => AyudasDeVistas.SeVe(b) && AutomationProperties.GetName(b).StartsWith("Bajar", StringComparison.Ordinal));
        AyudasDeVistas.Pulsar(bajar);
        Assert.Equal(["trabajo1", "google", "personal"], vista.Cuentas.Select(c => c.Id));
        Assert.False(bajar.IsEnabled);
        Assert.Contains("3 de 3", Textos(vista));
    });

    [Fact]
    public void LoGeneral_VaAlAlmacenYEnsenaSusNotas() => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, entorno) = Crear();
        using var _a = almacen;
        var segmentos = AyudasDeVistas.Descendientes<Segmentos>(vista).Single(AyudasDeVistas.SeVe);
        Assert.Equal(1, segmentos.Elegido);
        entorno.AnimacionesDeWindows = false;
        Assert.Contains("En este PC, Windows tiene las animaciones desactivadas: no se moverá nada.", Textos(vista));
        AyudasDeVistas.Patron<ISelectionItemProvider>(segmentos.Opciones[2], PatternInterface.SelectionItem).Select();
        Assert.Equal(ModoAnimaciones.Nunca, almacen.Actuales.General.Animaciones);
        Assert.Contains("Sin movimiento, el estado se entiende igual.", Textos(vista));

        var terminado = AyudasDeVistas.Descendientes<Interruptor>(vista).Last(AyudasDeVistas.SeVe);
        AyudasDeVistas.Patron<IToggleProvider>(terminado, PatternInterface.Toggle).Toggle();
        Assert.False(almacen.Actuales.General.Terminado);

        entorno.AtajoOcupado = true;
        Assert.Contains("Otra app ya usa Win+Mayús+I. Ciérrala o elige otro.", Textos(vista));
    });

    private static BotonPixel Boton(VistaAjustes vista, string nombre) =>
        AyudasDeVistas.Descendientes<BotonPixel>(vista).Single(b => AyudasDeVistas.SeVe(b) && System.Windows.Automation.AutomationProperties.GetName(b) == nombre);

    [Fact]
    public void LaVentanaGrande_QueAbreYTemporada() => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, _) = Crear(new AccionesDelPanel { AbrirVentanaGrande = () => { } });
        using var _a = almacen;
        var queAbre = AyudasDeVistas.Descendientes<Segmentos>(vista).Last();
        Assert.Equal(1, queAbre.Elegido);
        Assert.Contains("Una vez, el panel; dos seguidas, la ventana grande.", Textos(vista));
        AyudasDeVistas.Patron<ISelectionItemProvider>(queAbre.Opciones[2], PatternInterface.SelectionItem).Select();
        Assert.Equal(QueAbre.Ventana, almacen.Actuales.General.QueAbre);
        Assert.Contains("El panel sale con un clic en el icono de la barra de tareas.", Textos(vista));

        var temporada = AyudasDeVistas.Descendientes<Interruptor>(vista).Last(AyudasDeVistas.SeVe);
        AyudasDeVistas.Patron<IToggleProvider>(temporada, PatternInterface.Toggle).Toggle();
        Assert.False(almacen.Actuales.General.Temporada);
        // Volver, tres cabeceras, animaciones, «terminado», el atajo, qué abre, el propio y la temporada
        Assert.Equal(10, vista.FilasDeTeclado().Count);
    });

    [Fact]
    public void ElAtajoPropio_SeEligeSeQuitaYNoRepiteElOtro() => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, entorno) = Crear(new AccionesDelPanel { AbrirVentanaGrande = () => { } });
        using var _a = almacen;
        var grabando = new List<bool>();
        vista.GrabandoCambiado += (_, si) => grabando.Add(si);
        Assert.Contains("Ninguno", Textos(vista));

        AyudasDeVistas.Pulsar(Boton(vista, "Elegir: Atajo propio de la ventana"));
        Assert.True(vista.Grabando);
        vista.ProponerAtajo(Atajo.PorDefecto);
        Assert.True(vista.Grabando);
        Assert.Contains("Ese atajo ya lo usa el otro. Elige otro.", Textos(vista));
        var suyo = new Atajo(ModificadoresAtajo.Win | ModificadoresAtajo.Shift, 0x4F);
        vista.ProponerAtajo(suyo);
        Assert.False(vista.Grabando);
        Assert.Equal((Atajo.PorDefecto, (Atajo?)suyo), (almacen.Actuales.General.Atajo, almacen.Actuales.General.AtajoDeVentana));
        Assert.Equal([true, false], grabando);
        entorno.AtajoDeVentanaOcupado = true;
        Assert.Contains("Otra app ya usa Win+Mayús+O. Ciérrala o elige otro.", Textos(vista));

        // El otro tampoco puede ser el de la ventana
        AyudasDeVistas.Pulsar(Boton(vista, "Cambiar: Atajo"));
        vista.ProponerAtajo(suyo);
        Assert.Contains("Ese atajo ya es el de la ventana. Elige otro.", Textos(vista));
        AyudasDeVistas.Pulsar(AyudasDeVistas.Descendientes<BotonPixel>(vista).Single(b => AyudasDeVistas.SeVe(b) && b.Content is TextBlock { Text: "Cancelar" }));
        Assert.Equal(Atajo.PorDefecto, almacen.Actuales.General.Atajo);

        AyudasDeVistas.Pulsar(Boton(vista, "Quitar: Atajo propio de la ventana"));
        Assert.Null(almacen.Actuales.General.AtajoDeVentana);
        Assert.Contains("Ninguno", Textos(vista));
    });

    [Fact]
    public void ElTeclado_RecorreLasFilasDeLaPagina() => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, _) = Crear();
        using var _a = almacen;
        // Volver, tres cabeceras, la opción elegida de animaciones, «Cambiar» y «terminado».
        Assert.Equal(7, vista.FilasDeTeclado().Count);
        vista.Mostrar("trabajo1");
        vista.UpdateLayout();
        // Más nombre, mostrar y el orden (solo «Bajar»: es la primera).
        var filas = vista.FilasDeTeclado();
        Assert.Equal(10, filas.Count);
        Assert.Single(filas[4]);
    });

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    public void LosControles_MidenPixelesFisicosEnteros(double escala) => HiloSta.Ejecutar(() =>
    {
        var (vista, almacen, _) = Crear(escala: escala);
        using var _a = almacen;
        vista.Mostrar("trabajo1");
        vista.UpdateLayout();
        var p = EscalaPixel.P(escala);
        var interruptor = AyudasDeVistas.Descendientes<Interruptor>(vista).First(AyudasDeVistas.SeVe);
        Assert.Equal(16 * p, interruptor.ActualWidth * escala, 6);
        Assert.Equal(8 * p, interruptor.ActualHeight * escala, 6);
        var campo = AyudasDeVistas.Descendientes<CampoPixel>(vista).First(AyudasDeVistas.SeVe);
        var segmentos = AyudasDeVistas.Descendientes<Segmentos>(vista).Single(AyudasDeVistas.SeVe);
        foreach (var v in new[] { campo.ActualWidth, campo.ActualHeight, segmentos.ActualHeight })
            Assert.Equal(Math.Round(v * escala), v * escala, 6);
    });

    [Fact]
    public void FueraDePantalla_PintaSiLaSondaPuede() => HiloSta.Ejecutar(() =>
    {
        if (!RenderFueraDePantalla.Funciona)
        {
            salida.WriteLine("Sonda: RenderTargetBitmap no pinta (¿sesión de Windows bloqueada?). No se compara lo pintado.");
            return;
        }
        var (vista, almacen, _) = Crear();
        using var _a = almacen;
        var w = (int)Math.Ceiling(vista.ActualWidth);
        var h = (int)Math.Ceiling(vista.ActualHeight);
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(vista);
        var px = new uint[w * h];
        rtb.CopyPixels(px, w * 4, 0);
        Assert.True(px.Count(x => x >> 24 != 0) > w * h / 4, "La vista de Ajustes debería pintar sus tarjetas");
    });
}

public class MenusTests
{
    private static Cuenta Cuenta(EstadoApp estado) => new()
    {
        Id = "trabajo1",
        Nombre = "Claude · Trabajo 1",
        Plan = "Max",
        App = AppDeCuenta.Claude,
        Sala = "estudio",
        Abrir = "Abrir Claude Desktop con el perfil Trabajo 1",
        EstadoApp = estado,
    };

    [Fact]
    public void SinSuAccion_LoDeFasesSiguientesNoSeOfrece()
    {
        var modelo = ModeloDeTarjeta.De(Cuenta(EstadoApp.Abierta), DateTimeOffset.UnixEpoch, TimeZoneInfo.Utc);
        var sin = EntradasDeMenu.DeCuenta(new AccionesDelPanel { AbrirCuenta = _ => { } }, modelo, null).Select(e => e.Limpio).ToList();
        Assert.DoesNotContain(sin, t => t is not null && (t.Contains("segundo plano", StringComparison.Ordinal) || t.Contains("Cerrar del todo", StringComparison.Ordinal) || t.Contains("Ajustes", StringComparison.Ordinal)));
        var acciones = new AccionesDelPanel { AbrirCuenta = _ => { }, CerrarDelTodo = _ => { } };
        var con = EntradasDeMenu.DeCuenta(acciones, modelo, () => { }, cerrarDelTodo: () => { }).Select(e => e.Limpio).ToList();
        Assert.Contains("Cerrar del todo", con);
        Assert.Contains("Ajustes de la cuenta", con);
        // Antigravity no escucha el fin de sesión de Windows: sin «Cerrar del todo» aunque se lo pasen.
        var antigravity = ModeloDeTarjeta.De(Cuenta(EstadoApp.Abierta) with { App = AppDeCuenta.Antigravity }, DateTimeOffset.UnixEpoch, TimeZoneInfo.Utc);
        Assert.DoesNotContain("Cerrar del todo", EntradasDeMenu.DeCuenta(acciones, antigravity, () => { }, cerrarDelTodo: () => { }).Select(e => e.Limpio));
    }

    [Fact]
    public void Colocar_NoSaleDeLaZona()
    {
        var p = MenuAbierto.Colocar(new Size(100, 50), new Size(400, 300), new Rect(0, 10, 20, 20), ModoDeMenu.Debajo, 8, 4);
        Assert.InRange(p.X, 8, 400 - 100 - 8);
        Assert.InRange(p.Y, 8, 300 - 50 - 8);
        var abajo = MenuAbierto.Colocar(new Size(100, 50), new Size(400, 300), new Rect(300, 280, 20, 20), ModoDeMenu.Debajo, 8, 4);
        Assert.InRange(abajo.Y, 8, 300 - 50 - 8);
    }
}
