using System.IO;
using Atalaia.Ajustes;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas;
using Atalaia.Tests.Idioma;
using Atalaia.Tests.VentanaGrande;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>Cada cosa que puede ver una persona nueva en el panel, con cuentas inventadas: para ver que cabe y para las capturas.</summary>
internal static class EscenasDelPrimerArranque
{
    private static readonly AppsDelEquipo ConTodo = new(InstalacionDeClaude.Actual, true, false);

    /// <summary>Monta cada escena y se la da a <paramref name="mirar"/>, con su nombre.</summary>
    public static void Todas(Action<string, PanelDePrueba> mirar, Tema tema = Tema.Claro, double escala = 1)
    {
        void Escena(string nombre, Action<PanelDePrueba> preparar, Cuenta[] cuentas, AppsDelEquipo? apps, bool pasos = false, Action<EntornoDeAjustes>? entorno = null,
            bool? aLaVista = true, TaskCompletionSource<InicioDeSesionDeUso>? fin = null)
        {
            using var p = new PanelDePrueba(Acciones(aLaVista, fin), cuentas, apps, e =>
            {
                (e.ArrancarConWindowsDisponible, e.IconosDisponibles) = (true, true);
                entorno?.Invoke(e);
            }, primerosPasos: !pasos, tema: tema, escala: escala);
            p.Mostrar();
            preparar(p);
            p.Asentar();
            mirar(nombre, p);
        }
        void Pasos(PanelDePrueba p, int cuantos)
        {
            for (var i = 0; i < cuantos; i++) p.Pulsar(T.Pasos_Siguiente);
        }
        var nada = new AppsDelEquipo(InstalacionDeClaude.No, false, false);
        Escena("sin-buscando", _ => { }, [], null);
        Escena("sin-nada", p => p.Pulsar(T.Equipo_VolverABuscar), [], nada);
        Escena("sin-gemini", _ => { }, [], nada with { Gemini = true });
        Escena("sin-antiguo", _ => { }, [], nada with { Claude = InstalacionDeClaude.Clasica });
        Escena("sin-ocultas", _ => { }, [], ConTodo);

        var base_ = Cuenta("claude", T.Nueva_Ejemplo);
        var google = Cuenta("google", "Antigravity") with { App = AppDeCuenta.Antigravity, Sala = "espacio" };
        Cuenta Con(TipoErrorUso tipo, string texto, string motivo, Cuenta? de = null) => (de ?? base_) with { SesionDeUso = SesionDeUso.Iniciada, Error = new ErrorDeUso(tipo, texto, motivo) };
        var sinPermiso = Con(TipoErrorUso.SinSesion, T.Cuota_SinSesion, T.Cuota_SinSesionMotivo) with { SesionDeUso = SesionDeUso.Falta };
        Cuenta[] estados =
        [
            base_ with { SinEstrenar = true, EstadoApp = EstadoApp.Cerrada },
            base_ with { SinEntrar = true },
            Con(TipoErrorUso.SinPrograma, T.Cuota_SinPrograma, T.Cuota_SinProgramaMotivo) with { SesionDeUso = SesionDeUso.Falta },
            sinPermiso,
            sinPermiso with { Inicio = new InicioDePermiso(PuntoDelInicio.Esperando) },
            sinPermiso with { Inicio = new InicioDePermiso(PuntoDelInicio.Fallo, Idiomas.Con(T.Cuota_InicioSinRespuesta, 10)) },
            sinPermiso with { Inicio = new InicioDePermiso(PuntoDelInicio.OtraCuenta) },
            base_ with { SesionDeUso = SesionDeUso.Iniciada, Leyendo = true },
            Con(TipoErrorUso.OtraCuenta, T.Cuota_OtraCuenta, T.Cuota_OtraCuentaMotivo),
            Con(TipoErrorUso.Caducado, T.Cuota_Caducado, T.Cuota_CaducadoMotivo),
            Con(TipoErrorUso.PlanSinUso, T.Cuota_PlanSinUso, T.Cuota_PlanSinUsoMotivo),
            Con(TipoErrorUso.NoDisponible, T.Cuota_NoDisponible, T.Cuota_CausaSinRed) with { Error = new ErrorDeUso(TipoErrorUso.NoDisponible, T.Cuota_NoDisponible, "") { SinRed = true } },
            Con(TipoErrorUso.NoDisponible, T.Cuota_NoDisponible, "") with { Error = new ErrorDeUso(TipoErrorUso.NoDisponible, T.Cuota_NoDisponible, "") { Causa = Idiomas.Con(T.Cuota_CausaSinRespuesta, "Claude Code", 60) } },
            Con(TipoErrorUso.SinPrograma, T.Cuota_SinProgramaGoogle, T.Cuota_SinProgramaGoogleMotivo, google),
            Con(TipoErrorUso.SinSesion, T.Cuota_SinSesionGoogle, T.Cuota_SinSesionGoogleMotivo, google) with { SesionDeUso = SesionDeUso.Falta },
            Lista(base_),
        ];
        estados = [.. estados.Select((c, i) => c with { Id = "c" + i, Nombre = c.App == AppDeCuenta.Claude ? "Claude · " + T.Nueva_Ejemplo : c.Nombre })];
        for (var i = 0; i < estados.Length; i += 4) Escena($"tarjetas-{i / 4 + 1}", _ => { }, estados[i..(i + 4)], ConTodo);
        Escena("ajustes-uso", p =>
        {
            p.Vista.AbrirAjustes("c9");
            p.Asentar();
        }, estados[8..12], ConTodo);
        Escena("ajustes-sin-claude", p => p.Vista.AbrirAjustes(), [Lista(google)], nada with { Antigravity = true });
        Escena("fallo", p => p.Vista.Avisar(new FalloDeApertura(Idiomas.Con(T.Fallo_NoSeAbre, "Claude"), null, () => { })), [sinPermiso], ConTodo);

        Cuenta[] varias = [sinPermiso, estados[1] with { Nombre = "Claude · Personal" }, estados[13], Lista(base_) with { Id = "z" }];
        Escena("pasos-1", _ => { }, varias, ConTodo, pasos: true);
        Escena("pasos-1-flecha", p => p.Pulsar(T.Pasos_DejarALaVista), varias, ConTodo, pasos: true, entorno: e => e.AtajoOcupado = true, aLaVista: null);
        Escena("pasos-2", p => Pasos(p, 1), varias, ConTodo, pasos: true);
        Escena("pasos-2-sin", p => Pasos(p, 1), [], nada, pasos: true);
        Escena("pasos-2-antigravity", p => Pasos(p, 1), [Lista(google)], nada with { Antigravity = true }, pasos: true);
        Escena("pasos-3", p =>
        {
            p.Almacen.Cambiar(a => a with { General = a.General with { ArrancarConWindows = true } });
            Pasos(p, 2);
        }, varias, ConTodo, pasos: true, entorno: e => e.ArranqueApagadoEnWindows = true);
        Escena("pasos-3-bloqueado", p =>
        {
            p.Almacen.Cambiar(a => a with { General = a.General with { ArrancarConWindows = false } });
            Pasos(p, 2);
        }, varias, ConTodo, pasos: true, entorno: e => e.ArranqueBloqueado = true);
        Escena("pasos-4", p => Pasos(p, 3), varias, ConTodo, pasos: true);
        Escena("pasos-5", p => Pasos(p, 4), varias, ConTodo, pasos: true);

        void Caja(string nombre, Cuenta c, Action<PanelDePrueba>? luego = null, TaskCompletionSource<InicioDeSesionDeUso>? fin = null) => Escena("caja-" + nombre, p =>
        {
            p.Vista.AbrirInicioDeSesion(c.Id, p.Vista.Tarjetas.First().Filas.Last().Last());
            p.Asentar();
            luego?.Invoke(p);
        }, [c], ConTodo, fin: fin);
        Caja("falta", estados[1]);
        Caja("inicio", sinPermiso);
        Caja("caducado", estados[9]);
        Caja("espera", sinPermiso, p =>
        {
            p.Pulsar(T.Permiso_AbrirNavegador);
            p.Pulsar(T.Permiso_Enviar);
        });
        var fallo = new TaskCompletionSource<InicioDeSesionDeUso>();
        fallo.SetResult(new InicioDeSesionDeUso(FinDeInicio.Fallo, Idiomas.Con(T.Cuota_InicioSinRespuesta, 10)));
        Caja("fallo", sinPermiso, p => p.Pulsar(T.Permiso_AbrirNavegador), fallo);
        var otra = new TaskCompletionSource<InicioDeSesionDeUso>();
        otra.SetResult(new InicioDeSesionDeUso(FinDeInicio.OtraCuenta));
        Caja("otra", sinPermiso, p => p.Pulsar(T.Permiso_AbrirNavegador), otra);
        Escena("caja-nueva", p => p.Vista.AbrirCuentaNueva(p.Vista.Engranaje), [Lista(base_)], ConTodo);
        Escena("caja-nueva-fallo", p =>
        {
            p.Vista.AbrirCuentaNueva(p.Vista.Engranaje);
            p.Vista.CajaDeCuentaNueva!.Campo.Text = T.Nueva_Ejemplo;
            p.Asentar();
            p.Pulsar(T.Nueva_Crear, p.Vista.CajaDeCuentaNueva);
        }, [Lista(base_)], ConTodo);
    }

    /// <summary>Lo mismo en la ventana grande: sin cuentas, con una a la que le falta el permiso, esperando y con un aviso.</summary>
    public static void DeLaAldea(Action<string, AldeaDePrueba> mirar, Tema tema = Tema.Claro)
    {
        void Escena(string nombre, Cuenta[] cuentas, AppsDelEquipo apps, Action<AldeaDePrueba>? preparar = null)
        {
            using var a = new AldeaDePrueba(1280, 720, tema: tema, foto: new Instantanea([.. cuentas]) { Apps = apps }, conAcciones: Acciones(true, null));
            preparar?.Invoke(a);
            a.Asentar();
            mirar(nombre, a);
        }
        var c = Cuenta("claude", T.Nueva_Ejemplo) with { SesionDeUso = SesionDeUso.Falta, Error = new ErrorDeUso(TipoErrorUso.SinSesion, T.Cuota_SinSesion, T.Cuota_SinSesionMotivo) };
        Escena("aldea-sin", [], new AppsDelEquipo(InstalacionDeClaude.No, false, false));
        Escena("aldea-permiso", [c], ConTodo, a => a.Aldea.Elegir("claude"));
        Escena("aldea-espera", [c with { Inicio = new InicioDePermiso(PuntoDelInicio.Esperando) }], ConTodo, a => a.Aldea.Elegir("claude"));
        Escena("aldea-fallo", [c], ConTodo, a => a.Aldea.Avisar(new FalloDeApertura(Idiomas.Con(T.Fallo_NoSeAbre, "Claude"), null, () => { })));
    }

    private static Cuenta Cuenta(string id, string nombre) => new()
    {
        Id = id, Nombre = nombre, Plan = "", App = AppDeCuenta.Claude, Sala = "estudio", Abrir = T.Comun_AbrirClaude, EstadoApp = EstadoApp.Abierta,
    };

    private static Cuenta Lista(Cuenta c) => c with
    {
        SesionDeUso = SesionDeUso.Iniciada, Plan = "Pro",
        Uso = [new VentanaDeUso { Etiqueta = "5 h", Porcentaje = 38, Duracion = DuracionDeVentana.CincoHoras }, new VentanaDeUso { Etiqueta = "Semana", Porcentaje = 61, Duracion = DuracionDeVentana.Semana }],
    };

    private static AccionesDelPanel Acciones(bool? aLaVista, TaskCompletionSource<InicioDeSesionDeUso>? fin)
    {
        static Task<CuentaAnadida> NoSeAbre() => Task.FromResult(new CuentaAnadida(Idiomas.Con(T.Nueva_NoSeAbre, "0x80070002"), NoSeAbre));
        return new AccionesDelPanel
        {
            AbrirPanel = () => { }, AbrirVentanaGrande = () => { }, AbrirCuenta = _ => { }, AbrirGemini = () => { }, Descargar = _ => { }, VolverABuscar = () => { },
            Releer = _ => { }, AlgoVaMal = _ => { }, CerrarSesionDeUso = _ => { }, CambiarSegundoPlano = (_, _) => { }, AbrirAppsDeArranque = () => { },
            IniciarSesionDeUso = _ => (fin ?? new TaskCompletionSource<InicioDeSesionDeUso>()).Task, CancelarInicio = _ => { },
            CopiarEnlaceDelInicio = _ => CopiaDeEnlace.Copiado, EnviarCodigoDelInicio = (_, _) => false, CorreoDeLaCuenta = _ => "ana@example.com",
            AnadirCuenta = _ => NoSeAbre(), WidgetALaVista = () => aLaVista, PonerWidgetALaVista = () => false, AbrirAjustesDeLaBarra = () => { },
        };
    }
}

/// <summary>
/// Capturas de esas escenas: <c>PANEL_CAPTURAS</c> = la carpeta donde dejarlas, <c>PANEL_ESCALA</c> = en % (100 si no se
/// dice) y <c>PANEL_CUALES</c> = el principio de su nombre. Sin la primera, no hace nada.
/// </summary>
[Collection(CambiaElIdioma.Nombre)]
public sealed class CapturasDelPrimerArranqueTests
{
    [Fact]
    public void Capturas()
    {
        if (Environment.GetEnvironmentVariable("PANEL_CAPTURAS") is not { Length: > 0 } carpeta) return;
        var escala = int.TryParse(Environment.GetEnvironmentVariable("PANEL_ESCALA"), out var e) ? e / 100.0 : 1;
        var cuales = Environment.GetEnvironmentVariable("PANEL_CUALES") ?? "";
        Directory.CreateDirectory(carpeta);
        try
        {
            foreach (var (idioma, sufijo) in ((IdiomaElegido, string)[])[(IdiomaElegido.Espanol, "es"), (IdiomaElegido.Ingles, "en")])
            {
                Idiomas.Poner(idioma, formatos: System.Globalization.CultureInfo.GetCultureInfo(sufijo == "es" ? "es-ES" : "en-US"));
                foreach (var tema in (Tema[])[Tema.Claro, Tema.Oscuro])
                {
                    string? Ruta(string nombre) => nombre.StartsWith(cuales, StringComparison.Ordinal) ? Path.Combine(carpeta, $"{nombre}-{sufijo}-{(tema == Tema.Claro ? "claro" : "oscuro")}.png") : null;
                    void Panel(string nombre, PanelDePrueba p) { if (Ruta(nombre) is { } ruta) p.Guardar(ruta); }
                    void Aldea(string nombre, AldeaDePrueba a) { if (Ruta(nombre) is { } ruta) a.Guardar(ruta); }
                    HiloSta.Ejecutar(() => EscenasDelPrimerArranque.Todas(Panel, tema, escala));
                    HiloSta.Ejecutar(() => EscenasDeAlgoVaMal.Todas(Panel, tema, escala));
                    HiloSta.Ejecutar(() => EscenasDeMascotas.Todas(Panel, tema, escala));
                    if (escala != 1) continue;
                    HiloSta.Ejecutar(() => EscenasDelPrimerArranque.DeLaAldea(Aldea, tema));
                    HiloSta.Ejecutar(() => EscenasDeAlgoVaMal.DeLaAldea(Aldea, tema));
                }
            }
        }
        finally { IdiomaDeLasPruebas.Poner(); }
    }
}
