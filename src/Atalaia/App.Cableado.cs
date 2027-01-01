using Atalaia.Abrir;
using Atalaia.Ajustes;
using Atalaia.Apariencia;
using Atalaia.Arranque;
using Atalaia.Bandeja;
using Atalaia.Comun;
using Atalaia.Cuota;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Instalacion;
using Atalaia.Motor;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia;

// Las fronteras entre áreas (LEEME.md, «Dónde se cablea cada frontera»). Cada área define lo que necesita de las demás
// (una interfaz, un delegado, un evento) y aquí se conecta con la pieza real. Todo en el hilo de la interfaz.
public partial class App
{
    private AccionesDelPanel _acciones = null!;
    private bool _grabandoAtajo;

    /// <summary>
    /// Lo que hace cada clic del panel y de los menús. Lo que es de fases siguientes (los terminales) se queda sin delegado
    /// y no se ofrece. La sesión de uso, solo con el vigilante del uso; lo que toca perfiles, procesos o el registro (segundo
    /// plano, cerrar del todo, añadir cuenta, los iconos), solo con las cuentas reales.
    /// </summary>
    private AccionesDelPanel CrearAcciones() => _acciones = new AccionesDelPanel
    {
        // La fila «Terminal» no tiene app: su nombre trae la terminal de su primera sesión.
        AbrirCuenta = c => Abrir(() => c.Terminal && c.Sesiones.FirstOrDefault(s => s.Pid is not null)?.Pid is int pid
            ? AbridorDeApps.TraerTerminalAsync(pid)
            : AbridorDeApps.AbrirCuentaAsync(c.Id), NombreDeApp(c)),
        // Una sesión de la app: el enlace, con el perfil de su cuenta. Una de terminal: su ventana.
        AbrirSesion = (c, s) => Abrir(() =>
            s.EnTerminal && s.Pid is int pid ? AbridorDeApps.TraerTerminalAsync(pid)
            : s.IdDeApp is { } id ? AbridorDeApps.AbrirSesionAsync(c.Id, id, s.Estado == EstadoSesion.Espera)
            : AbridorDeApps.AbrirCuentaAsync(c.Id), s.EnTerminal ? T.Fallo_Terminal : NombreDeApp(c)),
        AbrirGemini = () => Abrir(AbridorDeApps.AbrirGeminiAsync, "Gemini"),
        AbrirEnSegundoPlano = FuenteDeCuentas is null ? null : c => Abrir(() => AbridorDeApps.AbrirEnSegundoPlanoAsync(c.Id), NombreDeApp(c)),
        Descargar = app => AbrirPagina(app == AppDeCuenta.Claude ? DescargaDeClaude : DescargaDeAntigravity, T.Fallo_Navegador),
        VolverABuscar = FuenteDeCuentas is not { } fuente ? null : fuente.BuscarYa,
        CerrarDelTodo = CerradorDeApps is null ? null : CerrarDelTodo,
        AnadirCuenta = FuenteDeCuentas is null ? null : AnadirCuentaAsync,
        // Se apunta como pendiente: la fuente de cuentas lo escribe en cuanto su instancia está cerrada.
        CambiarSegundoPlano = FuenteDeCuentas is null ? null : (id, valor) =>
            AlmacenDeAjustes.Cambiar(a => a.Incluir([new AjustesDeCuenta(id)]).ConSegundoPlano(id, valor)),
        WidgetALaVista = IconosDeOtrasApps is { } iconos ? iconos.WidgetALaVista : null,
        PonerWidgetALaVista = IconosDeOtrasApps is { } paraPoner ? paraPoner.PonerWidgetALaVista : null,
        AbrirAjustesDeLaBarra = Demo is not null ? null : () => AbrirPagina("ms-settings:taskbar", T.Fallo_Configuracion),
        AbrirAppsDeArranque = ArranqueDeWindows is null ? null : () => AbrirPagina("ms-settings:startupapps", T.Fallo_Configuracion),
        BuscarVersion = Actualizador is null ? null : () => _ = Actualizador.BuscarAsync(),
        Actualizar = Actualizador is null ? null : () => _ = Actualizador.ActualizarAsync(),
        VersionNueva = () => Actualizador?.Situacion is { Fase: FaseDeActualizacion.Nueva, Nueva: { } nueva } ? nueva : null,
        CambiarComplemento = Complemento is null ? null : async instalar => (await CambiarComplementoAsync(instalar)).Fallo,
        IniciarSesionDeUso = VigilanteDeUso is null ? null : IniciarSesionDeUsoAsync,
        CancelarInicio = VigilanteDeUso is null ? null : VigilanteDeUso.CancelarInicio,
        CopiarEnlaceDelInicio = VigilanteDeUso is null ? null : CopiarEnlaceDelInicio,
        EnviarCodigoDelInicio = VigilanteDeUso is null ? null : VigilanteDeUso.EnviarCodigo,
        CorreoDeLaCuenta = VigilanteDeUso is null ? null : VigilanteDeUso.Correo,
        Releer = VigilanteDeUso is null ? null : VigilanteDeUso.LeerYa,
        CerrarSesionDeUso = VigilanteDeUso is not { } uso ? null : id =>
            uso.CerrarSesionAsync(id).ContinueWith(t => Registro.Error("Uso", $"{id}: no se ha podido retirar el permiso para leer el uso", t.Exception),
                CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default),
        AbrirPanel = () => PanelFlotante.Mostrar(),
        AbrirVentanaGrande = AbrirVentanaGrande,
        AbrirAjustes = () =>
        {
            PanelFlotante.Mostrar();
            VistaPanel.AbrirAjustes();
        },
        Informe = CrearAccionesDelInforme(),
        AlgoVaMal = texto =>
        {
            PanelFlotante.Mostrar();
            VistaPanel.AbrirAlgoVaMal(texto);
        },
        CierreSinContar = () => _cierreSinContar,
        DescartarCierre = DescartarCierre,
        CambiarIdioma = Demo is not null ? null : CambiarIdioma,
        Salir = () => Salir("menú"),
    };

    // Los textos se eligen al arrancar: si van a cambiar, se vuelve a abrir. Es una salida como otra cualquiera, no un fallo.
    private async void CambiarIdioma(IdiomaElegido idioma)
    {
        AlmacenDeAjustes.Cambiar(a => a with { General = a.General with { Idioma = idioma } });
        if (Idiomas.SaleEnIngles(idioma) == Idiomas.EnIngles) return;
        try
        {
            await AlmacenDeAjustes.VaciarAsync(); // la nueva lo lee del disco
        }
        catch (Exception ex)
        {
            Registro.Error("Ajustes", "No se ha podido guardar el idioma", ex);
            return;
        }
        if (Reapertura.Lanzar(Environment.GetCommandLineArgs().Skip(1), Reapertura.ArgumentoDeIdioma)) Salir("otro idioma; se vuelve a abrir");
    }

    // La que se ha vuelto a abrir sigue donde se cambió.
    private void EnsenarIdioma()
    {
        PanelFlotante.Mostrar();
        VistaPanel.AbrirAjustes();
        VistaPanel.Ajustes?.MostrarIdioma();
    }

    private void Cablear()
    {
        var icono = IconoBandeja!;
        var panel = PanelFlotante;
        var reloj = MotorDelDiorama.Reloj;

        // Ajustes → bandeja: «terminado» y los atajos, con su estado en Ajustes. Mientras se graba uno nuevo, la bandeja
        // suelta los registrados para que la combinación llegue a la vista.
        AplicarGenerales(AlmacenDeAjustes.Actuales.General, antes: null);
        AlmacenDeAjustes.Cambio += (_, e) =>
        {
            if (e.CambioGeneral) AplicarGenerales(e.Ahora.General, e.Antes.General);
        };
        VistaPanel.GrabandoAtajo += (_, grabando) =>
        {
            _grabandoAtajo = grabando;
            PonerAtajos(grabando ? null : AlmacenDeAjustes.Actuales.General);
        };

        // Apariencia → motor y vistas. El movimiento ya resuelto (ajuste + Windows) es el del reloj: nadie más lo calcula.
        ContextoDeVista.SetTema(VistaPanel, AparienciaDelSistema.Actual.Tema);
        ContextoDeVista.SetConMovimiento(VistaPanel, reloj.ConMovimiento);
        EntornoDeAjustes.AnimacionesDeWindows = AparienciaDelSistema.Actual.AnimacionesDeWindows;
        AparienciaDelSistema.Cambio += (_, e) =>
        {
            MotorDelDiorama.Tema = e.Actual.Tema;
            ContextoDeVista.SetTema(VistaPanel, e.Actual.Tema);
            EntornoDeAjustes.AnimacionesDeWindows = e.Actual.AnimacionesDeWindows;
        };
        reloj.MovimientoCambiado += (_, _) => ContextoDeVista.SetConMovimiento(VistaPanel, reloj.ConMovimiento);

        // Bandeja → panel y ventana grande: el icono, los atajos y la pausa (App.VentanaGrande.cs).
        CablearVentanaGrande();
        icono.MenuPedido += (_, e) =>
        {
            // Cada atajo se enseña junto a lo que abre, y solo si es nuestro: si lo tiene otra app, no abriría nada.
            var atajo = icono.EstadoDelAtajo == EstadoDelAtajo.Registrado ? icono.Atajo : null;
            var propio = icono.EstadoDelAtajoDeVentana == EstadoDelAtajo.Registrado ? icono.AtajoDeVentana : null;
            var deLaVentana = AlmacenDeAjustes.Actuales.General.QueAbre == QueAbre.Ventana;
            MenuDelIcono.Abrir(e.X, e.Y, e.Teclado,
                EntradasDeMenu.DelIcono(_acciones, FuenteDeEstado.Instantanea.Cuentas, deLaVentana ? null : atajo, propio ?? (deLaVentana ? atajo : null)));
        };
        icono.CierrePedido += (_, _) => Salir("WM_CLOSE a la ventana de la bandeja");
        panel.CierrePedido += (_, _) => Salir("WM_CLOSE a la ventana del panel");
        MostrarPanelPedido += (_, _) => panel.Mostrar();

        // Panel → bandeja y cuentas: la última apertura para «terminado», y el ritmo de los sondeos (2 s a la vista, 10 s oculto).
        // Panel → sesiones y conversaciones: el sondeo de respaldo y, al cerrarlo, lo que había terminado ya se ha visto
        // (pasa a libre). Panel → complemento: al abrirlo se mira si sigue instalado.
        panel.Mostrado += (_, e) =>
        {
            icono.PanelAbiertoEn = e.Instante;
            PonerLaMascota();
            PonerRitmo();
            // Por si el complemento se ha quitado o puesto a mano (dos File.Exists, fuera del hilo de la interfaz).
            if (Complemento is { } complemento) Task.Run(() => complemento.Mirar());
            VigilanteDeUso?.PanelAbierto();
        };
        panel.Ocultado += (_, _) =>
        {
            PonerRitmo();
            DarPorVistas();
        };
        // Abrir → panel: se oculta cuando la app ya tiene el primer plano, no antes (AbridorDeApps). Abierta en segundo
        // plano no tiene ventana: el panel se queda.
        AbridorDeApps.Abierta += (_, e) => { if (!e.EnSegundoPlano) panel.Ocultar(); };

        // Cuentas → Ajustes › Cuentas: todas las descubiertas, también las ocultas.
        if (FuenteDeCuentas is { } real)
        {
            EntornoDeAjustes.Cuentas = real.Fichas;
            real.FichasCambiadas += (_, _) => EntornoDeAjustes.Cuentas = real.Fichas;
        }
        else if (CuentasDeDemo is { } demo)
        {
            EntornoDeAjustes.Cuentas = demo.Fichas;
            demo.FichasCambiadas += (_, _) => EntornoDeAjustes.Cuentas = demo.Fichas;
        }
        // Las apps del equipo → Ajustes y primeros pasos: qué decir si falta Claude o es el antiguo.
        EntornoDeAjustes.Apps = FuenteDeEstado.Instantanea.Apps;
        FuenteDeEstado.Cambio += (_, _) => EntornoDeAjustes.Apps = FuenteDeEstado.Instantanea.Apps;
        CablearInstalacion();
        EntornoDeAjustes.IconosDisponibles = IconosDeOtrasApps is not null;
    }

    /// <summary>Pide el permiso para leer el uso (o se une al que ya se pide). En el hilo de la interfaz.</summary>
    private async Task<InicioDeSesionDeUso> IniciarSesionDeUsoAsync(string id)
    {
        var r = await VigilanteDeUso!.IniciarSesionAsync(id);
        // Al pasar al navegador el panel se ha ocultado: con los primeros pasos a medias, vuelve a salir donde estaba.
        if (r.Tipo == TipoDeInicio.Iniciada && VistaPanel.PrimerosPasosAMedias) PanelFlotante.Mostrar();
        return r.Tipo switch
        {
            TipoDeInicio.Iniciada => new InicioDeSesionDeUso(FinDeInicio.Iniciada),
            TipoDeInicio.OtraCuenta => new InicioDeSesionDeUso(FinDeInicio.OtraCuenta),
            TipoDeInicio.Cancelado => new InicioDeSesionDeUso(FinDeInicio.Cancelado),
            _ => new InicioDeSesionDeUso(FinDeInicio.Fallo, r.Causa),
        };
    }

    // El enlace es un secreto de un solo uso: fuera del historial del portapapeles, de su copia en la nube y del registro.
    private CopiaDeEnlace CopiarEnlaceDelInicio(string id)
    {
        if (VigilanteDeUso?.EnlaceDelInicio(id) is not { } enlace) return CopiaDeEnlace.AunNo;
        try
        {
            var datos = new System.Windows.DataObject();
            datos.SetText(enlace);
            datos.SetData("ExcludeClipboardContentFromMonitorProcessing", new System.IO.MemoryStream(new byte[4]));
            System.Windows.Clipboard.SetDataObject(datos, copy: true);
            return CopiaDeEnlace.Copiado;
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            // Otra app tiene el portapapeles abierto. Solo el código del error: nunca lo que se copiaba.
            Registro.Aviso("Uso", $"{id}: no se ha podido copiar el enlace (0x{ex.HResult:X8})");
            return CopiaDeEnlace.Fallo;
        }
    }

    private void AplicarGenerales(AjustesGenerales ahora, AjustesGenerales? antes)
    {
        var icono = IconoBandeja!;
        icono.Terminado = ahora.Terminado;
        PonerLaMascota();
        if (!_grabandoAtajo && (antes is null || ahora.Atajo != antes.Atajo || ahora.AtajoDeVentana != antes.AtajoDeVentana)) PonerAtajos(ahora);
        if (ahora.OcultarIconos != antes?.OcultarIconos) OcultarIconos(ahora.OcultarIconos);
        if (ahora.ArrancarConWindows != antes?.ArrancarConWindows) AplicarArranque(ahora.ArrancarConWindows);
    }

    // Las páginas oficiales de descarga.
    private const string DescargaDeClaude = "https://claude.com/download";
    private const string DescargaDeAntigravity = "https://antigravity.google/download";

    // Una página de Configuración o de la web. <paramref name="que"/>: lo que no se ha podido abrir, si falla.
    private void AbrirPagina(string pagina, string que)
    {
        try
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(pagina) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Registro.Error("Abrir", $"No se ha podido abrir {pagina}", ex);
            Avisar(new FalloDeApertura(Idiomas.Con(T.Fallo_NoSeAbre, que), ex.Message, () => AbrirPagina(pagina, que)));
        }
    }

    // Los dos se sueltan antes de poner ninguno: así pueden cambiarse el uno por el otro. Null, sin atajos
    private void PonerAtajos(AjustesGenerales? general)
    {
        var icono = IconoBandeja!;
        icono.PonerAtajoDeVentana(null);
        var estado = icono.PonerAtajo(general?.Atajo);
        EntornoDeAjustes.AtajoOcupado = estado == EstadoDelAtajo.Ocupado;
        EntornoDeAjustes.AtajoDeVentanaOcupado = icono.PonerAtajoDeVentana(general?.AtajoDeVentana) == EstadoDelAtajo.Ocupado;
    }

    private static string NombreDeApp(Cuenta c) => c.Terminal ? T.Fallo_Terminal : c.App == AppDeCuenta.Claude ? "Claude" : "Antigravity";

    /// <summary>
    /// Abre algo y, si no se puede, lo dice donde está el usuario, con «Reintentar». El porqué ya queda en el registro
    /// (<see cref="AbridorDeApps"/>). En el hilo de la interfaz.
    /// </summary>
    private async void Abrir(Func<Task<ResultadoDeApertura>> apertura, string que)
    {
        string? motivo;
        try
        {
            var r = await apertura();
            if (r.Hecho) return;
            motivo = r.Motivo;
        }
        catch (Exception ex)
        {
            Registro.Error("Abrir", $"{que}: no se ha podido abrir", ex);
            motivo = ex.Message;
        }
        Avisar(new FalloDeApertura(Idiomas.Con(T.Fallo_NoSeAbre, que), motivo, () => Abrir(apertura, que)));
    }

    // En la aldea si es la que se está usando; si no, en el panel (que se abre, si se pidió desde el menú del icono).
    private void Avisar(FalloDeApertura fallo)
    {
        if (AldeaAbierta is { ALaVista: true } aldea && !PanelFlotante.IsVisible)
        {
            aldea.Avisar(fallo);
            return;
        }
        PanelFlotante.Mostrar();
        VistaPanel.Avisar(fallo);
    }

    /// <summary>El ajuste «Animaciones» guardado, como lo lee el reloj único.</summary>
    private sealed class OpcionDeAjustes : IOpcionDeAnimaciones
    {
        private readonly AlmacenDeAjustes _ajustes;

        public OpcionDeAjustes(AlmacenDeAjustes ajustes)
        {
            _ajustes = ajustes;
            _ajustes.Cambio += (_, e) =>
            {
                if (e.Antes.General.Animaciones != e.Ahora.General.Animaciones) Cambio?.Invoke(this, EventArgs.Empty);
            };
        }

        public ModoAnimaciones Modo => _ajustes.Actuales.General.Animaciones;

        public event EventHandler? Cambio;
    }

    /// <summary>Lo que el reloj único mira de Windows (animaciones y hora), de la ventana de Apariencia.</summary>
    private sealed class WindowsDeApariencia : IAjustesDeWindows
    {
        private readonly IFuenteDeApariencia _apariencia;

        public WindowsDeApariencia(IFuenteDeApariencia apariencia)
        {
            _apariencia = apariencia;
            _apariencia.Cambio += (_, e) =>
            {
                if (e.Anterior.AnimacionesDeWindows != e.Actual.AnimacionesDeWindows) AnimacionesCambiadas?.Invoke(this, EventArgs.Empty);
            };
            _apariencia.HoraCambiada += (_, _) => HoraCambiada?.Invoke(this, EventArgs.Empty);
        }

        public bool AnimacionesEncendidas => _apariencia.Actual.AnimacionesDeWindows;

        public event EventHandler? AnimacionesCambiadas;

        public event EventHandler? HoraCambiada;
    }

    /// <summary>El color de la barra para la bandeja, de la ventana de Apariencia.</summary>
    private sealed class BarraDeApariencia : IColorDeBarra
    {
        private readonly IFuenteDeApariencia _apariencia;

        public BarraDeApariencia(IFuenteDeApariencia apariencia)
        {
            _apariencia = apariencia;
            _apariencia.Cambio += (_, e) =>
            {
                if (e.CambiaLaBarra) Cambio?.Invoke(this, EventArgs.Empty);
            };
        }

        public Barra Barra => _apariencia.Actual.Barra;

        public event EventHandler? Cambio;
    }
}
