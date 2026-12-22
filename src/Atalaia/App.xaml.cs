using System.Windows;
using System.Windows.Threading;
using Atalaia.Arranque;
using Atalaia.Comun;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Informe;
using Atalaia.Tuberia;

namespace Atalaia;

// La app vive en la bandeja y no tiene ventana principal: se cierra solo con Shutdown() (ShutdownMode en App.xaml).
// Program crea App ya con el contrato cargado y validado, y con la instancia única reclamada.
// Cada área crea sus piezas en su App.<Área>.cs; aquí va el orden del arranque y de la salida, y en App.Cableado.cs
// lo que une las piezas (LEEME.md, «Arranque y salida»).
public partial class App : Application
{
    private readonly InstanciaUnica? _instancia;
    private bool _desmontada;
    private bool _saliendo;

    internal App(Opciones opciones, InstanciaUnica? instancia, Contrato contrato, DatosDemo? demo)
    {
        Opciones = opciones;
        Contrato = contrato;
        Demo = demo;
        _instancia = instancia;
        if (instancia is not null)
        {
            instancia.MostrarPanelPedido += AlPedirPanel;
            instancia.SalirPedido += (_, _) => Dispatcher.InvokeAsync(() => Salir("lo pide el desinstalador"));
        }
        DispatcherUnhandledException += AlFallarLaInterfaz;
        // Cerrar sesión o apagar: WPF llama a Shutdown y la salida va por OnExit, como las demás.
        SessionEnding += (_, e) =>
        {
            Registro.Info("App", $"Windows cierra la sesión ({e.ReasonSessionEnding}): se sale");
            _saliendo = true; // un fallo a partir de aquí no vuelve a abrir la app
        };
    }

    /// <summary>La app en marcha (WPF solo admite una por proceso).</summary>
    public static App Actual => (App)Current;

    internal Opciones Opciones { get; }

    /// <summary>Lo que apunta los fallos y dice si hay uno sin enseñar (<c>HayPendiente</c>). Null en las pruebas.</summary>
    internal Fallos? Fallos { get; init; }

    /// <summary>El diorama: pixel art, colores, medidas y movimiento (validado al arrancar).</summary>
    public Contrato Contrato { get; }

    /// <summary>Los datos ficticios de <c>demo.json</c>, solo con <c>--demo</c>.</summary>
    public DatosDemo? Demo { get; }

    /// <summary>
    /// De dónde sale el estado (cuentas, sesiones, uso): con <c>--demo</c>, de demo.json; si no, la fuente de Cuentas.
    /// Está desde <see cref="IniciarCuentas"/>, antes que el panel y la bandeja.
    /// </summary>
    public IFuenteDeEstado FuenteDeEstado { get; private set; } = null!;

    /// <summary>La tubería de la app (por ella otra instancia pide el panel; el hook de Antigravity deja archivos). Null si no se pudo abrir.</summary>
    internal ServidorTuberia? Tuberia => _instancia?.Servidor;

    /// <summary>Otra instancia ha pedido el panel (se abrió la app con esta ya abierta). Llega en el hilo de la interfaz.</summary>
    public event EventHandler? MostrarPanelPedido;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var hiloInterfaz = new DispatcherSynchronizationContext(Dispatcher);

        // El orden importa: cada paso usa lo de los anteriores y nada lee un valor provisional.
        IniciarAjustes(hiloInterfaz);   // lo guardado: animaciones, atajo, «terminado», cuentas
        IniciarApariencia();            // la única ventana que oye los ajustes de Windows, y los recursos del tema
        IniciarMotor();                 // el reloj único ya con el ajuste de animaciones y las de Windows
        IniciarCuentas(hiloInterfaz);   // el estado (demo.json o el real) y el abridor de apps
        IniciarSesiones();              // el registro de sesiones de Claude Code, hacia las cuentas
        IniciarConversaciones();        // las conversaciones de Antigravity (la carpeta del hook) y su complemento
        IniciarUso();                   // el uso de cada cuenta (Claude Code de la app y agy), hacia las cuentas
        IniciarHistorial();             // lo que se guarda para la ventana grande: el uso y la bitácora
        IniciarIconosDeOtrasApps();     // los iconos de las otras apps en la bandeja de Windows (Ajustes y primeros pasos)
        IniciarInstalacion();           // el arranque con Windows y las versiones nuevas
        _cierreSinContar = Fallos?.HayPendiente == true; // uno nuevo cerraría esta: basta con mirarlo al empezar
        IniciarPanel();                 // la ventana, la vista y el menú del icono
        if (!IniciarBandeja())
        {
            // Sin icono no habría forma de abrir el panel ni de salir: la app no se queda abierta a ciegas, y lo dice.
            Reapertura.Lanzar(Environment.GetCommandLineArgs().Skip(1), Reapertura.ArgumentoDeAviso);
            Shutdown(Program.SalidaError);
            return;
        }
        Cablear();
        Registro.Info("Arranque", "Listo: icono en la bandeja y panel preparado");
        // Recién instalada no hay nada a la vista salvo un icono, quizá en la flecha: se enseña el panel (y los primeros pasos).
        if (Opciones.RecienInstalada) Dispatcher.InvokeAsync(() => PanelFlotante.Mostrar(), DispatcherPriority.ApplicationIdle);
        // Con BeginInvoke: InvokeAsync guarda la excepción en su tarea y no saltaría.
        if (Opciones.FalloDePrueba)
            Dispatcher.BeginInvoke(new Action(() => throw new InvalidOperationException("Fallo de prueba (--fallo=ahora)")), DispatcherPriority.ApplicationIdle);
    }

    /// <summary>
    /// Un fallo en el hilo de la interfaz: se apunta, se sale en orden y se vuelve a abrir. No se sigue como si nada: tras una
    /// excepción que nadie esperaba no se sabe qué ha quedado a medias, y WPF puede repetirla en cada fotograma. Volver a abrir
    /// son uno o dos segundos y no se pierde nada: todo lo que enseña la app sale del disco y de Windows. Si se repite
    /// (<see cref="Fallos.Maximo"/>), se queda cerrada y un cuadro de Windows ofrece contarlo.
    /// </summary>
    private void AlFallarLaInterfaz(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Registro.Error("App", "Excepción sin capturar en el hilo de la interfaz", e.Exception);
        if (Fallos is null) return;
        e.Handled = true;
        if (_saliendo) return;
        var reabrir = Fallos.Apuntar("la interfaz", e.Exception);
        Reapertura.Lanzar(Environment.GetCommandLineArgs().Skip(1), reabrir ? Reapertura.Argumento : Reapertura.ArgumentoDeAviso);
        // La salida puede atascarse en lo mismo que ha fallado, y la nueva está esperando.
        new Thread(() =>
        {
            Thread.Sleep(TimeSpan.FromSeconds(10));
            Registro.Error("App", "La salida se ha atascado: se corta");
            Registro.Cerrar();
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }) { IsBackground = true, Name = "Salida" }.Start();
        Salir(reabrir ? "un fallo; se vuelve a abrir" : "un fallo que se repite; no se vuelve a abrir", Program.SalidaError);
    }

    /// <summary>
    /// Sale de la app: el menú, <c>WM_CLOSE</c> a la ventana de la bandeja y el cierre de sesión de Windows acaban
    /// todos en <see cref="OnExit"/>, que desmonta en orden.
    /// </summary>
    internal void Salir(string motivo, int codigo = Program.SalidaBien)
    {
        // Una vez: al salir, WPF cierra las ventanas y alguna puede volver a pedirlo.
        if (_saliendo) return;
        _saliendo = true;
        Registro.Info("App", $"Salir: {motivo}");
        Shutdown(codigo);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _saliendo = true;
        Desmontar();
        base.OnExit(e);
    }

    /// <summary>
    /// La salida en orden, una sola vez y cada paso aunque falle el anterior: primero lo que ve el usuario (el icono y el
    /// panel), luego lo que trabaja por detrás (sondeos de cuentas y procesos), luego lo que hay que guardar (los
    /// ajustes pendientes) y al final el motor y la ventana de los ajustes de Windows, que los demás usaban.
    /// </summary>
    private void Desmontar()
    {
        if (_desmontada) return;
        _desmontada = true;
        Paso("quitar el icono", QuitarBandeja);
        Paso("cerrar la ventana grande", CerrarVentanaGrande);
        Paso("cerrar el panel", CerrarPanel);
        Paso("parar las versiones", PararInstalacion);
        Paso("parar las sesiones", PararSesiones);
        Paso("parar las conversaciones", PararConversaciones);
        Paso("parar el uso", PararUso);
        Paso("parar cuentas y procesos", PararCuentas);
        Paso("escribir el historial", GuardarHistorial);
        Paso("escribir los ajustes", GuardarAjustes);
        Paso("soltar el motor", SoltarMotor);
        Paso("soltar la apariencia", SoltarApariencia);
        Registro.Info("App", "Salida en orden");

        static void Paso(string nombre, Action hacer)
        {
            try
            {
                hacer();
            }
            catch (Exception ex)
            {
                Registro.Error("App", $"Al salir, «{nombre}» ha fallado", ex);
            }
        }
    }

    private void AlPedirPanel(object? sender, EventArgs e) =>
        // Llega en un hilo de la tubería: se encola en el de la interfaz sin esperar a que lo atienda.
        Dispatcher.InvokeAsync(() => MostrarPanelPedido?.Invoke(this, EventArgs.Empty));
}
