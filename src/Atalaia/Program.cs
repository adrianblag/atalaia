using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Arranque;
using Atalaia.Comun;
using Atalaia.Diorama;
using Atalaia.Idioma;
using Atalaia.Informe;
using Atalaia.Instalacion;
using Velopack;

namespace Atalaia;

// Punto de entrada propio. App.xaml va como Page para que este sea el único Main (Velopack tiene que ir primero).
internal static class Program
{
    public const int SalidaBien = 0;
    public const int SalidaError = 1;

    // La única instancia, ya reclamada: solo ella se vuelve a abrir si un fallo la cierra.
    // Null hasta que se sabe.
    private static bool? _esLaPrimera;

    // Este proceso solo enseña el aviso de que no puede seguir abierta: si falla él, se acaba ahí.
    private static bool _avisando;

    [STAThread]
    private static int Main(string[] args)
    {
        // Lo primero: los ganchos de instalación arrancan la app con argumentos propios y salen dentro de Run().
        var reciente = false;
        VelopackApp.Build()
            .OnFirstRun(_ => reciente = true)
            .OnBeforeUninstallFastCallback(_ => Desinstalacion.Hacer())
            .Run();

        // Cuanto antes: un fallo al arrancar es justo el que no deja abrir el panel para contarlo.
        var fallos = new Fallos(RutasApp.CarpetaDatos, RutasApp.ArchivoRegistro, DatosDelEquipo.VersionDeAtalaia, Registro.Volcar);
        AppDomain.CurrentDomain.UnhandledException += AlCaerse;
        void AlCaerse(object sender, UnhandledExceptionEventArgs e) => Program.AlCaerse(fallos, args, e.ExceptionObject as Exception);
        // Una tarea que falla sin que nadie la espere no cierra la app: solo se apunta.
        TaskScheduler.UnobservedTaskException += (_, e) => Registro.Error("App", "Ha fallado una tarea que nadie esperaba", e.Exception);

        // La app instalada arranca con su carpeta «current» como carpeta de trabajo: la heredaría lo que abra, y Velopack
        // cierra lo que la tenga en uso al actualizar.
        Environment.CurrentDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var opciones = Opciones.Leer(args) with { RecienInstalada = reciente };
        try
        {
            if (opciones.AvisoDeFallo is { } caida)
            {
                _avisando = true;
                AvisarDelFallo(opciones, fallos, caida);
                return SalidaError;
            }
            return Arrancar(opciones, fallos, args);
        }
        finally
        {
            Registro.Cerrar();
        }
    }

    // Un fallo fuera del hilo de la interfaz, o en él antes de que haya app: el proceso termina al volver de aquí. Los de la
    // interfaz los atiende App.
    private static void AlCaerse(Fallos fallos, string[] args, Exception? ex)
    {
        var reabrir = !_avisando && fallos.Apuntar("fuera de la interfaz", ex);
        Registro.Iniciar(RutasApp.ArchivoRegistro);
        Registro.Error("App", "Un fallo cierra la app", ex);
        // Si ya había una abierta, esa sigue: no hay nada que volver a abrir ni que decir.
        if (!_avisando && _esLaPrimera != false) Reapertura.Lanzar(args, reabrir && _esLaPrimera == true ? Reapertura.Argumento : Reapertura.ArgumentoDeAviso);
        Registro.Cerrar();
    }

    // Todo lo que hace este proceso. Lo que sabe de las cuentas sale de los archivos: la app no está.
    private static void AvisarDelFallo(Opciones opciones, Fallos fallos, int caida)
    {
        Reapertura.EsperarA(caida);
        var via = ViaDeEnvio.Correo;
        var ajustes = AjustesApp.PorDefecto;
        try
        {
            Registro.Iniciar(RutasApp.ArchivoRegistro);
            Registro.Info("Arranque", "Atalaia no se vuelve a abrir: se enseña el aviso");
            Idiomas.Poner(opciones.Idioma ?? IdiomaElegido.Windows);
            ajustes = AlmacenDeAjustes.Leer(AlmacenDeAjustes.RutaPorDefecto);
            via = ajustes.General.ViaDeEnvio;
            Idiomas.Poner(opciones.Idioma ?? ajustes.General.Idioma);
        }
        catch (Exception ex)
        {
            // Puede ser lo que falla: se sigue sin ellos.
            Registro.Error("Arranque", "No se han podido leer los ajustes para el aviso", ex);
        }
        // Se cuenta aquí: al volver a abrirse, el panel no lo repite.
        fallos.Descartar();
        try
        {
            var preparador = new PreparadorDeInformes(new EntradasDelInforme { Foto = () => App.FotoDelEquipo(ajustes, []), VolcarRegistro = Registro.Volcar });
            var cuadro = new CuadroDeFallo(preparador, SalidasDelInforme.DeWindows, CuadroDeFallo.Preguntar);
            EnEsteHilo(() => cuadro.MostrarAsync(via));
        }
        catch (Exception ex)
        {
            Registro.Error("Arranque", "El aviso del fallo también ha fallado", ex);
            CuadroDeFallo.LoMinimo();
        }
    }

    // El portapapeles y los cuadros quieren este hilo, que es STA: lo que sigue a cada espera vuelve a él.
    private static void EnEsteHilo(Func<Task> hacer)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var marco = new DispatcherFrame();
        var tarea = hacer();
        tarea.ContinueWith(_ => marco.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
        Dispatcher.PushFrame(marco);
        tarea.GetAwaiter().GetResult();
    }

    private static int Arrancar(Opciones opciones, Fallos fallos, string[] args)
    {
        if ((opciones.TrasFallo ?? opciones.TrasIdioma) is { } anterior) Reapertura.EsperarA(anterior);
        // El de Windows hasta que se puedan leer los ajustes: un fallo de aquí a allí también se dice en su idioma.
        Idiomas.Poner(opciones.Idioma ?? IdiomaElegido.Windows);
        using var instancia = InstanciaUnica.Reclamar();
        Registro.Iniciar(RutasApp.ArchivoRegistro);
        Registro.Info("Arranque", $"Atalaia {typeof(Program).Assembly.GetName().Version}"
            + (opciones.Demo ? " con --demo" : "")
            + (opciones.TrasFallo is null ? "" : ", abierta otra vez tras un fallo")
            + (opciones.TrasIdioma is null ? "" : ", abierta otra vez en otro idioma")
            + (opciones.Ignorados.IsEmpty ? "" : $"; {opciones.Ignorados.Length} argumentos ignorados"));

        _esLaPrimera = instancia.EsLaPrimera;
        if (!instancia.EsLaPrimera)
        {
            // Ya hay una abierta: se le pide que enseñe el panel y esta se va.
            var avisada = instancia.AvisarALaPrimera(TimeSpan.FromSeconds(3));
            Registro.Info("Arranque", avisada ? "Ya había una instancia: avisada, esta sale" : "Ya había una instancia, pero no contesta");
            return avisada ? SalidaBien : SalidaError;
        }

        Idiomas.Poner(opciones.Idioma ?? AlmacenDeAjustes.Leer(AlmacenDeAjustes.RutaPorDefecto).General.Idioma);

        Contrato contrato;
        DatosDemo? demo = null;
        try
        {
            contrato = CargadorDiorama.CargarContrato();
            if (opciones.Demo) demo = CargadorDiorama.CargarDemo(contrato);
        }
        catch (ContratoNoValidoException ex)
        {
            // Falla pronto y a la vista: sin contrato no hay nada que pintar, ni ahora ni al volver a abrirla.
            Registro.Error("Diorama", ex.Message);
            Console.Error.WriteLine(ex.Message);
            fallos.Apuntar("el arranque", ex);
            Reapertura.Lanzar(args, Reapertura.ArgumentoDeAviso);
            return SalidaError;
        }
        Registro.Info("Diorama", $"Contrato v{contrato.Version} cargado y validado: {contrato.Habitaciones.Count} habitaciones, "
            + $"{contrato.Poses.Count} poses, {contrato.Glifos.Count} glifos" + (demo is null ? "" : $"; demo con {demo.Escenarios.Count} escenarios"));

        var app = new App(opciones, instancia, contrato, demo) { Fallos = fallos };
        app.InitializeComponent();
        return app.Run();
    }
}
