using System.Windows;
using System.Windows.Controls;
using Atalaia.Ajustes;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Instalacion;
using Atalaia.Panel.Ventana;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Xunit;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>La instalación en las vistas: la versión, el arranque y las confirmaciones.</summary>
public class VistasDeInstalacionTests
{
    private sealed class FuenteFija(params Cuenta[] cuentas) : IFuenteDeEstado
    {
        public Instantanea Instantanea { get; } = new([.. cuentas]);
        public event EventHandler<Instantanea>? Cambio { add { } remove { } }
        public void Dispose() { }
    }

    // El anfitrión mínimo: las capas van encima de la vista en la misma rejilla.
    private sealed class Anfitrion : IAnfitrionDelPanel
    {
        public Grid Raiz { get; } = new();
        public int Capas => Raiz.Children.Count - 1;
        public double AltoMaximo => 700;
        public event EventHandler? AltoMaximoCambiado { add { } remove { } }
        public event EventHandler<PanelMostradoEventArgs>? Mostrado { add { } remove { } }
        public event EventHandler? Ocultado { add { } remove { } }

        public Action PonerCapa(UIElement nodo, bool foco = true)
        {
            Raiz.Children.Add(nodo);
            return () => Raiz.Children.Remove(nodo);
        }

        public void CerrarCapas() { }
        public void AbrirVista(Action volver) { }
        public bool Volver() => false;
        public void Ocultar() { }
    }

    private static Cuenta Cuenta(params EstadoSesion[] sesiones) => new()
    {
        Id = "trabajo1",
        Nombre = "Claude · Trabajo 1",
        Plan = "Max",
        App = AppDeCuenta.Claude,
        Sala = "estudio",
        Abrir = "Abrir Claude",
        EstadoApp = EstadoApp.Abierta,
        Sesiones = [.. sesiones.Select((e, i) => new Sesion { Id = "s" + i, Titulo = "Sesión " + i, Estado = e, Desde = DateTimeOffset.UnixEpoch })],
    };

    private static (VistaPanel Vista, Anfitrion Anfitrion) Panel(AccionesDelPanel acciones, Cuenta cuenta, AlmacenDeAjustes? almacen = null, EntornoDeAjustes? entorno = null)
    {
        var anfitrion = new Anfitrion();
        var contrato = AyudasDeVistas.Contrato.Value;
        var vista = new VistaPanel(new FuenteFija(cuenta), acciones, new ArteDePrueba(contrato), contrato, anfitrion, almacen, entorno);
        anfitrion.Raiz.Children.Add(vista);
        AyudasDeVistas.Colocar(anfitrion.Raiz);
        return (vista, anfitrion);
    }

    private static List<string> Textos(DependencyObject d) =>
        [.. AyudasDeVistas.Descendientes<TextBlock>(d).Where(AyudasDeVistas.SeVe).Select(t => t.Text)];

    // ───── «Cerrar del todo» con sesiones a medias ─────

    [Fact]
    public void CerrarDelTodo_SinNadaAMedias_CierraYa() => HiloSta.Ejecutar(() =>
    {
        var cerradas = new List<string>();
        var c = Cuenta(EstadoSesion.Libre);
        var (vista, anfitrion) = Panel(new AccionesDelPanel { CerrarDelTodo = x => cerradas.Add(x.Id) }, c);
        vista.PedirCierre(c, vista.Engranaje);
        Assert.Equal(["trabajo1"], cerradas);
        Assert.Null(vista.CajaDeCierre);
        Assert.Equal(0, anfitrion.Capas);
    });

    [Theory]
    [InlineData(EstadoSesion.Trabajando)]
    [InlineData(EstadoSesion.Espera)]
    public void CerrarDelTodo_ConUnaTrabajandoOEsperandote_Pregunta(EstadoSesion estado) => HiloSta.Ejecutar(() =>
    {
        var cerradas = 0;
        var c = Cuenta(EstadoSesion.Libre, estado);
        var (vista, anfitrion) = Panel(new AccionesDelPanel { CerrarDelTodo = _ => cerradas++ }, c);

        // Cancelar no cierra nada.
        vista.PedirCierre(c, vista.Engranaje);
        anfitrion.Raiz.UpdateLayout();
        Assert.Equal((0, 1), (cerradas, anfitrion.Capas));
        var textos = Textos(vista.CajaDeCierre!);
        Assert.Contains("¿Cerrar Claude · Trabajo 1 del todo?", textos);
        Assert.Contains("Se interrumpirá esta sesión:", textos);
        Assert.Contains("Sesión 1", textos);
        Assert.DoesNotContain("Sesión 0", textos);
        AyudasDeVistas.Pulsar(vista.CajaDeCierre!.Cancelar!);
        Assert.Equal((0, 0), (cerradas, anfitrion.Capas));

        // Confirmar cierra una vez y quita la caja.
        vista.PedirCierre(c, vista.Engranaje);
        anfitrion.Raiz.UpdateLayout();
        AyudasDeVistas.Pulsar(vista.CajaDeCierre!.Confirmar!);
        Assert.Equal((1, 0), (cerradas, anfitrion.Capas));
    });

    [Fact]
    public void CerrarDelTodo_ConVarias_LasCuentaYLasEnumera() => HiloSta.Ejecutar(() =>
    {
        var c = Cuenta(EstadoSesion.Trabajando, EstadoSesion.Espera, EstadoSesion.Libre);
        var (vista, anfitrion) = Panel(new AccionesDelPanel { CerrarDelTodo = _ => { } }, c);
        vista.PedirCierre(c, vista.Engranaje);
        anfitrion.Raiz.UpdateLayout();
        var textos = Textos(vista.CajaDeCierre!);
        Assert.Contains("Se interrumpirán estas 2 sesiones:", textos);
        Assert.Contains("Sesión 0", textos);
        Assert.Contains("Sesión 1", textos);
    });

    private static (VistaAjustes Vista, EntornoDeAjustes Entorno, AlmacenDeAjustes Almacen) Ajustes(AccionesDelPanel acciones)
    {
        var almacen = new AlmacenDeAjustes(null);
        var entorno = new EntornoDeAjustes();
        var vista = new VistaAjustes(almacen, entorno, acciones, () => { });
        AyudasDeVistas.Colocar(vista);
        return (vista, entorno, almacen);
    }

    private static BotonPixel? Boton(DependencyObject d, string nombre) =>
        AyudasDeVistas.Descendientes<BotonPixel>(d).FirstOrDefault(b => AyudasDeVistas.SeVe(b)
            && (System.Windows.Automation.AutomationProperties.GetName(b) == nombre || b.Content as string == nombre));

    // ───── Arranque y versión ─────

    [Fact]
    public void ApagadoEnWindows_LoDiceYLlevaALaConfiguracion() => HiloSta.Ejecutar(() =>
    {
        var abiertas = 0;
        var (vista, entorno, almacen) = Ajustes(new AccionesDelPanel { AbrirAppsDeArranque = () => abiertas++ });
        using var _a = almacen;
        entorno.ArrancarConWindowsDisponible = true;
        entorno.ArranqueApagadoEnWindows = true;
        vista.UpdateLayout();
        bool Avisa() => Textos(vista).Any(t => t.Contains("apagado en Windows", StringComparison.Ordinal));
        // Con el ajuste quitado no hay nada que avisar.
        almacen.Cambiar(a => a with { General = a.General with { ArrancarConWindows = false } });
        vista.UpdateLayout();
        Assert.False(Avisa());
        almacen.Cambiar(a => a with { General = a.General with { ArrancarConWindows = true } });
        vista.UpdateLayout();
        Assert.True(Avisa());
        entorno.ArranqueApagadoEnWindows = false;
        vista.UpdateLayout();
        Assert.False(Avisa());
    });

    [Fact]
    public void LaFilaDeLaVersion_DiceEnQueEstaYOfreceLoQueToca() => HiloSta.Ejecutar(() =>
    {
        int buscar = 0, actualizar = 0;
        var (vista, entorno, almacen) = Ajustes(new AccionesDelPanel { BuscarVersion = () => buscar++, Actualizar = () => actualizar++ });
        using var _a = almacen;
        var version = "Atalaia " + VistaAjustes.Version;

        (string Texto, bool Busca, bool Actualiza) Con(FaseDeActualizacion fase, string? nueva = null, int progreso = 0)
        {
            entorno.Actualizacion = new(fase, nueva, progreso);
            vista.UpdateLayout();
            var texto = Textos(vista).Single(t => t.StartsWith(version, StringComparison.Ordinal));
            return (texto, Boton(vista, "Buscar una versión nueva") is not null,
                Boton(vista, "Actualizar a la " + nueva) is not null);
        }

        Assert.Equal((version, false, false), Con(FaseDeActualizacion.NoAplica));
        Assert.Equal((version, true, false), Con(FaseDeActualizacion.SinMirar));
        Assert.Equal((version + " · buscando…", false, false), Con(FaseDeActualizacion.Buscando));
        Assert.Equal((version + " · al día", true, false), Con(FaseDeActualizacion.AlDia));
        Assert.Equal((version + " · hay una nueva, la 1.0.1", false, true), Con(FaseDeActualizacion.Nueva, "1.0.1"));
        AyudasDeVistas.Pulsar(Boton(vista, "Actualizar a la 1.0.1")!);
        Assert.Equal((0, 1), (buscar, actualizar));
        Assert.Equal((version + " · descargando la 1.0.1, 40\u00a0%", false, false), Con(FaseDeActualizacion.Descargando, "1.0.1", 40));
        Assert.Equal((version + " · no se ha podido buscar", true, false), Con(FaseDeActualizacion.Fallo));
        Assert.Equal((version + " · no se ha podido actualizar", false, true), Con(FaseDeActualizacion.Fallo, "1.0.1"));
    });

    [Fact]
    public void LosMenus_SoloOfrecenActualizarSiHayUnaNueva()
    {
        string? nueva = null;
        var acciones = new AccionesDelPanel { Actualizar = () => { }, VersionNueva = () => nueva };
        List<string?> Engranaje() => [.. EntradasDeMenu.DelEngranaje(acciones, [], () => { }).Select(e => e.Limpio)];
        List<string?> Icono() => [.. EntradasDeMenu.DelIcono(acciones, [], null).Select(e => e.Limpio)];
        Assert.DoesNotContain(Engranaje().Concat(Icono()), t => t?.StartsWith("Actualizar", StringComparison.Ordinal) == true);
        nueva = "1.0.1";
        Assert.Contains("Actualizar a la 1.0.1", Engranaje());
        Assert.Contains("Actualizar a la 1.0.1", Icono());
    }

    // ───── La ventana grande ─────

    [Fact]
    public void Expandir_AbreLaVentanaGrandeYSinAccionNoSale() => HiloSta.Ejecutar(() =>
    {
        var veces = 0;
        var (vista, _) = Panel(new AccionesDelPanel { AbrirVentanaGrande = () => veces++ }, Cuenta(EstadoSesion.Libre));
        Assert.True(AyudasDeVistas.SeVe(vista.Expandir));
        AyudasDeVistas.Pulsar((BotonPixel)vista.Expandir);
        Assert.Equal(1, veces);
        Assert.Equal([vista.Expandir, vista.Engranaje], vista.FilasDeTeclado()[0]);
        var (sin, _) = Panel(new AccionesDelPanel(), Cuenta(EstadoSesion.Libre));
        Assert.False(AyudasDeVistas.SeVe(sin.Expandir));
        Assert.Equal([sin.Engranaje], sin.FilasDeTeclado()[0]);
    });

    [Fact]
    public void ElMenuDelIcono_OfreceLaVentanaGrandeConSuAtajo()
    {
        var acciones = new AccionesDelPanel { AbrirPanel = () => { }, AbrirVentanaGrande = () => { } };
        var suyo = new Atajo(ModificadoresAtajo.Ctrl | ModificadoresAtajo.Alt, 0x56);
        var entradas = EntradasDeMenu.DelIcono(acciones, [], Atajo.PorDefecto, suyo);
        Assert.Equal([("Abrir panel", "Win+Mayús+I"), ("Abrir ventana grande", "Ctrl+Alt+V")], entradas.Select(e => (e.Limpio!, e.Pista!)));
        Assert.DoesNotContain(EntradasDeMenu.DelIcono(new AccionesDelPanel { AbrirPanel = () => { } }, [], null), e => e.Limpio == "Abrir ventana grande");
    }

    // ───── Primeros pasos ─────

    [Fact]
    public void PrimerosPasos_ElDelArranqueSaleInstaladaYCambiaElAjuste() => HiloSta.Ejecutar(() =>
    {
        using var almacen = new AlmacenDeAjustes(null);
        var entorno = new EntornoDeAjustes { ArrancarConWindowsDisponible = true };
        var vista = new VistaPrimerosPasos(almacen, entorno, new AccionesDelPanel(), () => { });
        AyudasDeVistas.Colocar(vista);
        vista.Mostrar();
        AyudasDeVistas.Pulsar(vista.Siguiente);
        AyudasDeVistas.Pulsar(vista.Siguiente);
        vista.UpdateLayout();
        Assert.Equal("Siempre de guardia", vista.TituloDelPaso);
        var antes = almacen.Actuales.General.ArrancarConWindows;
        var interruptor = AyudasDeVistas.Descendientes<Interruptor>(vista).Single(AyudasDeVistas.SeVe);
        AyudasDeVistas.Patron<System.Windows.Automation.Provider.IToggleProvider>(interruptor, System.Windows.Automation.Peers.PatternInterface.Toggle).Toggle();
        Assert.Equal(!antes, almacen.Actuales.General.ArrancarConWindows);
    });
}
