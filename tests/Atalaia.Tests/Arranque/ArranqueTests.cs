using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows;
using Atalaia.Arranque;
using Atalaia.Comun;
using Atalaia.Diorama;
using Atalaia.Tuberia;

namespace Atalaia.Tests.Arranque;

public class InstanciaUnicaTests
{
    // Nombres propios de cada prueba: nunca el mutex ni la tubería de la app abierta.
    private static (string Mutex, string Tuberia) Nombres()
    {
        var id = Guid.NewGuid().ToString("N");
        return ($@"Local\Atalaia.Pruebas.{id}", $"Atalaia.Pruebas.{id}");
    }

    [Fact]
    public void El_mutex_es_por_usuario_y_sesion()
    {
        var sid = NombreTuberia.SidDelUsuarioActual();
        Assert.Equal($@"Local\Atalaia.{sid}", InstanciaUnica.NombreMutex(sid));
    }

    [Fact]
    public async Task La_segunda_avisa_a_la_primera_y_esta_pide_el_panel()
    {
        var (mutex, tuberia) = Nombres();
        using var primera = InstanciaUnica.Reclamar(mutex, tuberia);
        Assert.True(primera.EsLaPrimera);
        Assert.NotNull(primera.Servidor);
        var pedido = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        primera.MostrarPanelPedido += (_, _) => pedido.TrySetResult();

        using (var segunda = InstanciaUnica.Reclamar(mutex, tuberia))
        {
            Assert.False(segunda.EsLaPrimera);
            Assert.Null(segunda.Servidor);
            Assert.True(segunda.AvisarALaPrimera(TimeSpan.FromSeconds(2)));
        }

        await pedido.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Al_cerrar_la_primera_la_siguiente_es_primera()
    {
        var (mutex, tuberia) = Nombres();
        InstanciaUnica.Reclamar(mutex, tuberia).Dispose();
        using var otra = InstanciaUnica.Reclamar(mutex, tuberia);
        Assert.True(otra.EsLaPrimera);
    }

    [Fact]
    public void Si_la_primera_no_contesta_la_segunda_no_se_queda_esperando()
    {
        var (mutex, tuberia) = Nombres();
        using var sinTuberia = new Mutex(false, mutex);
        using var segunda = InstanciaUnica.Reclamar(mutex, tuberia);
        Assert.False(segunda.EsLaPrimera);
        Assert.False(segunda.AvisarALaPrimera(TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public void Si_el_mutex_no_se_deja_tocar_ya_hay_otra()
    {
        // Como el de una instancia abierta como administrador.
        var (mutex, tuberia) = Nombres();
        var permisos = new MutexSecurity();
        using (var yo = WindowsIdentity.GetCurrent()) permisos.AddAccessRule(new MutexAccessRule(yo.User!, MutexRights.FullControl, AccessControlType.Deny));
        using var deOtro = MutexAcl.Create(initiallyOwned: false, mutex, out _, permisos);
        using var segunda = InstanciaUnica.Reclamar(mutex, tuberia);
        Assert.False(segunda.EsLaPrimera);
        Assert.False(segunda.AvisarALaPrimera(TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public void La_misma_carpeta_con_el_nombre_corto()
    {
        Assert.True(Identidad.MismaCarpeta(@"C:\Windows\", @"c:\windows"));
        Assert.False(Identidad.MismaCarpeta(@"C:\Windows", @"C:\Windows\System32"));
        // Si el disco no guarda nombres cortos, no hay nada que probar.
        if (System.IO.Directory.Exists(@"C:\PROGRA~1"))
            Assert.True(Identidad.MismaCarpeta(@"C:\PROGRA~1\", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)));
    }

    [Fact]
    public void La_primera_no_se_avisa_a_si_misma()
    {
        var (mutex, tuberia) = Nombres();
        using var primera = InstanciaUnica.Reclamar(mutex, tuberia);
        Assert.Throws<InvalidOperationException>(() => primera.AvisarALaPrimera(TimeSpan.Zero));
    }
}

public class ReaperturaTests
{
    [Fact]
    public void Se_abre_con_lo_mismo_menos_lo_de_una_sola_vez() => Assert.Equal(["--idioma=en", "--demo", "--tras-fallo=42"],
        Reapertura.Argumentos(["--idioma=en", "--INICIO", "--demo", "--tras-fallo=7", "--fallo=ahora"], 42));

    [Fact]
    public void Tras_cambiar_el_idioma_manda_el_guardado() => Assert.Equal(["--demo", "--tras-idioma=42"],
        Reapertura.Argumentos(["--idioma=en", "--demo", "--tras-idioma=7"], 42, Reapertura.ArgumentoDeIdioma));

    [Fact]
    public void El_aviso_de_que_no_se_abre_mas_solo_lleva_el_idioma() => Assert.Equal(["--idioma=en", "--aviso-de-fallo=42"],
        Reapertura.Argumentos(["--idioma=en", "--demo", "--tras-fallo=7", "--inicio"], 42, Reapertura.ArgumentoDeAviso));

    [Fact]
    public void La_nueva_sabe_por_que_se_abre()
    {
        var o = Opciones.Leer(["--tras-idioma=42"]);
        Assert.Equal((42, null, null), (o.TrasIdioma, o.TrasFallo, o.AvisoDeFallo));
        o = Opciones.Leer(["--aviso-de-fallo=42"]);
        Assert.Equal((null, null, 42), (o.TrasIdioma, o.TrasFallo, o.AvisoDeFallo));
        Assert.Empty(o.Ignorados);
    }

    [Fact]
    public void La_nueva_sabe_a_quien_espera()
    {
        var o = Opciones.Leer(["--tras-fallo=42"]);
        Assert.Equal(42, o.TrasFallo);
        Assert.Empty(o.Ignorados);
        Assert.Null(Opciones.Leer(["--tras-fallo=-1"]).TrasFallo);
        Assert.Null(Opciones.Leer(["--tras-fallo=x"]).TrasFallo);
    }

    [Fact]
    public void El_fallo_de_prueba_no_existe_en_la_app_de_verdad()
    {
        var o = Opciones.Leer(["--fallo=ahora"]);
        Assert.Equal(Atalaia.Comun.Identidad.EsDePrueba, o.FalloDePrueba);
        Assert.Equal(!Atalaia.Comun.Identidad.EsDePrueba, o.Ignorados.Contains("--fallo=ahora"));
    }

    [Fact]
    public void No_espera_a_uno_que_ya_no_esta_ni_a_si_misma_ni_a_otra_app()
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        Reapertura.EsperarA(int.MaxValue);
        Reapertura.EsperarA(Environment.ProcessId);
        Reapertura.EsperarA(4); // el del sistema: vive siempre y es de otro
        Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(5));
    }
}

public class OpcionesTests
{
    [Fact]
    public void Demo_y_desconocidos()
    {
        Assert.False(Opciones.Leer([]).Demo);
        Assert.True(Opciones.Leer(["--demo"]).Demo);
        Assert.True(Opciones.Leer(["--DEMO"]).Demo);
        Assert.False(Opciones.Leer(["--demo"]).Inicio);
        Assert.True(Opciones.Leer([Opciones.ArgumentoDeInicio]).Inicio);
        Assert.Empty(Opciones.Leer(["--inicio", "--demo"]).Ignorados);
        Assert.Equal((true, 8), (Opciones.Leer(["--demo=8"]).Demo, Opciones.Leer(["--demo=8"]).CuentasDeDemo));
        Assert.Equal((false, "--demo=9"), (Opciones.Leer(["--demo=9"]).Demo, Opciones.Leer(["--demo=9"]).Ignorados.Single()));
        var o = Opciones.Leer(["--veloapp-install", "--demo", "x"]);
        Assert.True(o.Demo);
        Assert.Equal(["--veloapp-install", "x"], o.Ignorados.AsEnumerable());
    }
}

public class AppTests
{
    [Fact]
    public void App_xaml_carga_como_Page()
    {
        // Sin ApplicationDefinition, InitializeComponent tiene que seguir cargando App.xaml (y sus recursos).
        var contrato = CargadorDiorama.CargarContrato();
        Exception? error = null;
        ShutdownMode? modo = null;
        var hilo = new Thread(() =>
        {
            try
            {
                var app = new App(Opciones.PorDefecto, instancia: null, contrato, demo: null);
                app.InitializeComponent();
                modo = app.ShutdownMode;
                Assert.Same(contrato, App.Actual.Contrato);
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
        hilo.Join();
        Assert.Null(error);
        Assert.Equal(ShutdownMode.OnExplicitShutdown, modo);
    }
}
