using System.Runtime.InteropServices;
using Atalaia.Ajustes;
using Atalaia.Bandeja;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Tests.Motor;
using Windows.Win32;
using static Atalaia.Tests.Bandeja.DatosDePrueba;

namespace Atalaia.Tests.Bandeja;

/// <summary>
/// El icono entero con un área de notificación de mentira (nada llega a la bandeja de verdad), los fotogramas del motor,
/// el reloj único con una hora y un temporizador que avanzan a mano, y la ventana de mensajes real, a la que se le
/// mandan los mensajes que mandaría Windows. Va en un hilo STA. El icono se crea a los 100 s del reloj.
/// </summary>
internal sealed class Banco : IDisposable
{
    public Banco(Instantanea? inicial = null, Barra barra = Barra.Oscuro, uint ppp = 96, int fallosAlAnadir = 0)
    {
        Fuente = new FuenteFija(inicial ?? Con(), SynchronizationContext.Current!);
        ColorDeLaBarra = new BarraDePrueba(barra);
        Ppp = ppp;
        Area = new AreaDePrueba { FallosAlAnadir = fallosAlAnadir };
        Motor.Tiempo.Ms = 100_000;
        Icono = new IconoDeLaBandeja(Fuente, Motor.MotorDelDiorama.Iconos, Motor.Reloj, ColorDeLaBarra, _ => Area, () => Ppp,
            avisosDelSistema: false, () => Puntero);
    }

    public FuenteFija Fuente { get; }

    /// <summary>El motor: los fotogramas del contrato y el reloj único, con su hora y su temporizador de prueba.</summary>
    public MotorDePrueba Motor { get; } = new();

    /// <summary>La hora del reloj, en ms.</summary>
    public double Ahora => Motor.Tiempo.Ms;

    /// <summary>Para cuándo está programado el reloj (ms); null si no hay nada que animar.</summary>
    public double? Programado => Motor.Programador.Para;

    public void AvanzarHasta(double ms) => Motor.AvanzarHasta(ms);

    /// <summary>La animación que enseña el icono: su lado, barra y estado.</summary>
    public (int Lado, Barra Barra, EstadoIcono Estado) Animacion =>
        (Icono.Vivo.Animacion.Tamano, Icono.Vivo.Animacion.Barra, Icono.Vivo.Animacion.Estado);

    public BarraDePrueba ColorDeLaBarra { get; }

    public AreaDePrueba Area { get; }

    public uint Ppp { get; set; }

    /// <summary>Dónde está el puntero (null: GetCursorPos falla, como con el escritorio bloqueado).</summary>
    public System.Drawing.Point? Puntero { get; set; } = new(960, 540);

    public IconoDeLaBandeja Icono { get; }

    public nint Enviar(uint mensaje, nint wParam = 0, nint lParam = 0) => Icono.Ventana.Simular(mensaje, wParam, lParam);

    /// <summary>Un aviso del icono como los de la versión 4: el evento en LOWORD(lParam) y el punto en wParam.</summary>
    public void AvisoDelIcono(uint evento, int x = 0, int y = 0) =>
        Enviar(VentanaDeMensajes.MensajeDelIcono, (nint)(((y & 0xFFFF) << 16) | (x & 0xFFFF)), (nint)((1 << 16) | (int)evento));

    /// <summary>Lo que manda Windows cuando cambia <c>GUID_SESSION_DISPLAY_STATUS</c>.</summary>
    public void Pantalla(EstadoDePantalla estado)
    {
        var datos = Marshal.AllocHGlobal(24);
        try
        {
            Marshal.Copy(PInvoke.GUID_SESSION_DISPLAY_STATUS.ToByteArray(), 0, datos, 16);
            Marshal.WriteInt32(datos, 16, 4);
            Marshal.WriteInt32(datos, 20, (int)estado);
            Enviar(PInvoke.WM_POWERBROADCAST, (nint)PInvoke.PBT_POWERSETTINGCHANGE, datos);
        }
        finally
        {
            Marshal.FreeHGlobal(datos);
        }
    }

    public void Cambiar(Instantanea nueva)
    {
        Fuente.Cambiar(nueva);
        HiloSta.Vaciar();
    }

    public void Dispose()
    {
        Icono.Dispose();
        Fuente.Dispose();
        Motor.Dispose();
    }
}

/// <summary>
/// Con los ritmos del contrato: «trabajando», cuatro imágenes de 250 ms y la quinta 3,5 s (la quieta); «espera», dos
/// imágenes que se alternan (0, 1, 0, 1) y la primera 2 s más. El reloj del motor programa cada cambio 1 ms después
/// de la frontera, como la página, para caer ya dentro del fotograma nuevo.
/// </summary>
public class IconoDeLaBandejaTests
{
    private const double P = 250;

    private const uint WTS_SESSION_LOCK = 7, WTS_SESSION_UNLOCK = 8, WM_CLOSE = 0x10;

    [Fact]
    public void Se_pone_con_su_estado_su_texto_y_su_tamano() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        Assert.Equal(["añadir"], b.Area.Llamadas);
        Assert.True(b.Icono.EnLaBandeja);
        Assert.Equal(EstadoIcono.Trabajando, b.Icono.Estado);
        Assert.Equal("Atalaia\nTrabajando: Trabajo 1", b.Area.Texto);
        Assert.Equal(16, b.Icono.Lado);
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Trabajando, 0), b.Area.Hicon);
        Assert.Equal(b.Ahora + P + 1, b.Programado);
        Assert.Equal((16, Barra.Oscuro, EstadoIcono.Trabajando), b.Animacion);
        Assert.Equal(GuidDelIcono.DeEsteExe(), b.Icono.Guid);
    });

    [Fact]
    public void Anima_al_ritmo_de_los_fotogramas_y_solo_cambia_lo_que_cambia() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        var t0 = b.Ahora;
        b.AvanzarHasta(t0 + P * 3 + P / 2);
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Trabajando, 3), b.Area.Hicon);
        b.AvanzarHasta(t0 + 4501);
        // Cambia a 250, 500, 750, 1000 y 4500 ms: cinco veces, solo la imagen.
        Assert.Equal(5, b.Area.Modificaciones);
        Assert.All(b.Area.Llamadas.Skip(1), l => Assert.Equal("modificar:icono", l));
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Trabajando, 0), b.Area.Hicon);
        Assert.Equal(t0 + 4751, b.Programado);
    });

    [Fact]
    public void En_espera_no_pide_reloj_para_los_fotogramas_iguales_ni_al_dar_la_vuelta() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Esperando());
        var t0 = b.Ahora;
        b.AvanzarHasta(t0 + 1001);
        Assert.Equal(4, b.Area.Modificaciones);
        // El último fotograma y el primero son la misma imagen: el siguiente cambio es a los 3,25 s.
        Assert.Equal(t0 + 3251, b.Programado);
    });

    [Fact]
    public void Un_aviso_adelantado_cuenta_como_llegado() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        var t0 = b.Ahora;
        b.Motor.VencerAntes(3);
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Trabajando, 1), b.Area.Hicon);
        Assert.Equal(t0 + P * 2 + 1, b.Programado);
    });

    [Fact]
    public void Al_cambiar_de_estado_empieza_su_animacion_y_su_texto() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco();
        Assert.Equal(EstadoIcono.Reposo, b.Icono.Estado);
        Assert.Equal("Atalaia · sin actividad", b.Area.Texto);
        Assert.Null(b.Programado); // un solo fotograma: sin reloj

        b.AvanzarHasta(b.Ahora + 7000);
        b.Cambiar(Esperando());
        Assert.Equal(EstadoIcono.Espera, b.Icono.Estado);
        Assert.Equal("modificar:icono:texto", b.Area.Llamadas[^1]);
        Assert.Equal("Atalaia\nTe espera: Trabajo 1", b.Area.Texto);
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Espera, 0), b.Area.Hicon);
        Assert.Equal(b.Ahora + P + 1, b.Programado);

        // El mismo estado con otro texto: no vuelve a empezar la animación.
        b.AvanzarHasta(b.Ahora + P + P / 2);
        b.Cambiar(Con(Una("Claude · Trabajo 1", sesiones: (EstadoSesion.Espera, T0)), Una("Claude · Trabajo 2", sesiones: (EstadoSesion.Espera, T0))));
        Assert.Equal("modificar:texto", b.Area.Llamadas[^1]);
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Espera, 1), b.Area.Hicon);
    });

    [Fact]
    public void Sin_animaciones_se_queda_en_su_fotograma_quieto() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        b.Motor.Opcion.Modo = ModoAnimaciones.Nunca;
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Trabajando, 4), b.Area.Hicon);
        Assert.Null(b.Programado);
        b.Motor.Opcion.Modo = ModoAnimaciones.Siempre;
        Assert.NotNull(b.Programado);
    });

    [Fact]
    public void Se_para_con_la_sesion_bloqueada_o_la_pantalla_apagada_y_sigue_al_volver() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        b.Enviar(PInvoke.WM_WTSSESSION_CHANGE, (nint)WTS_SESSION_LOCK);
        Assert.True(b.Icono.Pausado);
        Assert.Null(b.Programado);
        var cambios = b.Area.Modificaciones;
        b.AvanzarHasta(b.Ahora + 5 * 60_000);
        Assert.Equal(cambios, b.Area.Modificaciones);
        b.Enviar(PInvoke.WM_WTSSESSION_CHANGE, (nint)WTS_SESSION_UNLOCK);
        Assert.False(b.Icono.Pausado);
        Assert.NotNull(b.Programado);

        b.Pantalla(EstadoDePantalla.Apagada);
        Assert.True(b.Icono.Pausado);
        Assert.Null(b.Programado);
        b.Pantalla(EstadoDePantalla.Atenuada); // atenuada aún se ve: sigue
        Assert.False(b.Icono.Pausado);
        Assert.NotNull(b.Programado);
        b.Pantalla(EstadoDePantalla.Encendida);
        Assert.False(b.Icono.Pausado);
    });

    // Al registrarse, Windows avisa enseguida del estado de la pantalla; si se apagó por inactividad, la sesión sigue
    // abierta y el registro lo decía como «sesión bloqueada o pantalla apagada». Ahora dice el motivo de verdad.
    [Fact]
    public void Dice_por_que_se_para_la_animacion() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        Assert.Null(b.Icono.MotivoDePausa);
        b.Pantalla(EstadoDePantalla.Apagada);
        Assert.Equal("pantalla apagada", b.Icono.MotivoDePausa);
        b.Enviar(PInvoke.WM_WTSSESSION_CHANGE, (nint)WTS_SESSION_LOCK);
        Assert.Equal("sesión bloqueada y pantalla apagada", b.Icono.MotivoDePausa);
        b.Pantalla(EstadoDePantalla.Encendida);
        Assert.Equal("sesión bloqueada", b.Icono.MotivoDePausa);
        b.Enviar(PInvoke.WM_WTSSESSION_CHANGE, (nint)WTS_SESSION_UNLOCK);
        Assert.Null(b.Icono.MotivoDePausa);
    });

    [Fact]
    public void Vuelve_a_ponerse_cuando_se_reinicia_el_Explorador() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Esperando());
        b.Area.Olvidar();
        b.Enviar(b.Icono.Ventana.MensajeBarraCreada);
        Assert.Equal("añadir", b.Area.Llamadas[^1]);
        Assert.True(b.Area.Puesto);
        Assert.Equal("Atalaia\nTe espera: Trabajo 1", b.Area.Texto);
        b.AvanzarHasta(b.Ahora + P + 1);
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Espera, 1), b.Area.Hicon);
    });

    [Fact]
    public void Si_modificar_falla_lo_vuelve_a_poner() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        b.Area.FallarAlModificar = true;
        b.AvanzarHasta(b.Ahora + P + 1);
        Assert.Equal(["añadir", "modificar:icono", "añadir:falla", "quitar", "añadir"], b.Area.Llamadas);
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Trabajando, 1), b.Area.Hicon);
        Assert.True(b.Icono.EnLaBandeja);
    });

    [Fact]
    public void Si_el_Explorador_aun_no_esta_reintenta_hasta_ponerlo() => HiloSta.Ejecutar(() =>
    {
        var antes = IconoDeLaBandeja.EsperaInicialDeReintento;
        IconoDeLaBandeja.EsperaInicialDeReintento = TimeSpan.FromMilliseconds(10);
        try
        {
            using var b = new Banco(Trabajando(), fallosAlAnadir: 5);
            Assert.False(b.Icono.EnLaBandeja);
            Assert.Null(b.Programado); // sin icono, sin animación
            Assert.True(HiloSta.Bombear(() => b.Icono.EnLaBandeja, TimeSpan.FromSeconds(10)));
            Assert.Equal(["añadir:falla", "quitar", "añadir:falla", "añadir:falla", "quitar", "añadir:falla", "añadir:falla", "quitar", "añadir"], b.Area.Llamadas);
            Assert.NotNull(b.Programado);
        }
        finally
        {
            IconoDeLaBandeja.EsperaInicialDeReintento = antes;
        }
    });

    [Fact]
    public void Los_clics_el_teclado_el_menu_y_el_atajo_llegan() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco();
        var paneles = new List<OrigenDelPedido>();
        var menus = new List<PedidoDeMenu>();
        b.Icono.PanelPedido += (_, e) => paneles.Add(e.Origen);
        b.Icono.MenuPedido += (_, e) => menus.Add(e);

        b.AvisoDelIcono(PInvoke.NIN_SELECT, 1800, 1050);
        // Intro manda NIN_KEYSELECT dos veces seguidas: cuenta una.
        b.AvisoDelIcono(PInvoke.NIN_SELECT | PInvoke.NINF_KEY);
        b.AvisoDelIcono(PInvoke.NIN_SELECT | PInvoke.NINF_KEY);
        Thread.Sleep(350);
        b.AvisoDelIcono(PInvoke.NIN_SELECT | PInvoke.NINF_KEY);
        b.Enviar(PInvoke.WM_HOTKEY, 1);
        b.Enviar(PInvoke.WM_HOTKEY, 3); // no es el nuestro
        Assert.Equal([OrigenDelPedido.Raton, OrigenDelPedido.Teclado, OrigenDelPedido.Teclado, OrigenDelPedido.Atajo], paneles);

        // Con el ratón, el punto es el del puntero (a un píxel, por redondeos); con el teclado (Mayús+F10 o la tecla de
        // menú), la esquina del icono, lejos del puntero.
        b.Puntero = new(1800, 1050);
        b.AvisoDelIcono(PInvoke.WM_CONTEXTMENU, 1801, 1049);
        Assert.Equal((1801, 1049, false), (menus[^1].X, menus[^1].Y, menus[^1].Teclado));
        b.AvisoDelIcono(PInvoke.WM_CONTEXTMENU, 1790, 1040);
        Assert.True(menus[^1].Teclado);
        b.AvisoDelIcono(PInvoke.WM_CONTEXTMENU, -31000, -31000);
        Assert.Equal((-31000, -31000, true), (menus[^1].X, menus[^1].Y, menus[^1].Teclado));
        // Sin puntero (escritorio bloqueado): teclado.
        b.Puntero = null;
        b.AvisoDelIcono(PInvoke.WM_CONTEXTMENU, 1800, 1050);
        Assert.True(menus[^1].Teclado);
    });

    [Fact]
    public void El_atajo_de_la_ventana_y_el_doble_clic_llegan_aparte() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco();
        var pedidos = new List<string>();
        b.Icono.PanelPedido += (_, e) => pedidos.Add(e.DobleClic ? "doble" : e.Origen.ToString());
        b.Icono.VentanaPedida += (_, _) => pedidos.Add("ventana");
        b.AvisoDelIcono(PInvoke.NIN_SELECT);
        b.AvisoDelIcono(PInvoke.WM_LBUTTONDBLCLK);
        b.Enviar(PInvoke.WM_HOTKEY, 2);
        Assert.Equal(["Raton", "doble", "ventana"], pedidos);
    });

    [Fact]
    public void Avisa_al_pararse_y_al_volver() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco();
        var pausas = new List<bool>();
        b.Icono.PausaCambiada += (_, _) => pausas.Add(b.Icono.Pausado);
        b.Pantalla(EstadoDePantalla.Apagada);
        b.Pantalla(EstadoDePantalla.Encendida);
        Assert.Equal([true, false], pausas);
    });

    [Fact]
    public void WM_CLOSE_pide_el_cierre_sin_cerrar_la_ventana() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco();
        var cierres = 0;
        b.Icono.CierrePedido += (_, _) => cierres++;
        Assert.Equal(0, b.Enviar(WM_CLOSE));
        Assert.Equal(1, cierres);
        Assert.True(b.Icono.EnLaBandeja);
    });

    [Fact]
    public void Al_soltarse_quita_el_icono() => HiloSta.Ejecutar(() =>
    {
        var b = new Banco(Trabajando());
        b.Dispose();
        Assert.Equal("quitar", b.Area.Llamadas[^1]);
        Assert.False(b.Area.Puesto);
        Assert.False(b.Icono.EnLaBandeja);
        Assert.Null(b.Icono.RectanguloDelIcono());
        b.Dispose(); // dos veces no pasa nada
    });

    [Fact]
    public void QuitarYa_quita_el_icono_aunque_no_se_suelte() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco();
        b.Icono.QuitarYa();
        Assert.Equal("quitar", b.Area.Llamadas[^1]);
        Assert.False(b.Area.Puesto);
    });

    [Theory]
    [InlineData(144u, 24)]
    [InlineData(106u, 17)]
    [InlineData(192u, 32)]
    public void Cambia_de_tamano_con_los_ppp_de_la_barra(uint ppp, int lado) => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        b.AvanzarHasta(b.Ahora + P * 2 + 1);
        b.Ppp = ppp;
        b.Enviar(PInvoke.WM_DISPLAYCHANGE, 32);
        Assert.Equal(lado, b.Icono.Lado);
        Assert.Equal((lado, Barra.Oscuro, EstadoIcono.Trabajando), b.Animacion);
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Trabajando, 2), b.Area.Hicon);
        Assert.Equal("modificar:icono", b.Area.Llamadas[^1]);
        // Sin cambio de ppp no se rehace nada.
        var llamadas = b.Area.Llamadas.Count;
        b.Enviar(PInvoke.WM_DPICHANGED);
        Assert.Equal(llamadas, b.Area.Llamadas.Count);
    });

    [Fact]
    public void Cambia_de_iconos_con_la_barra() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        var oscuro = b.Area.Hicon;
        b.ColorDeLaBarra.Cambiar(Barra.Claro);
        Assert.NotEqual(oscuro, b.Area.Hicon);
        Assert.Equal(b.Icono.HiconDe(EstadoIcono.Trabajando, 0), b.Area.Hicon);
        Assert.Equal((16, Barra.Claro, EstadoIcono.Trabajando), b.Animacion);
    });

    [Fact]
    public void Cambia_de_iconos_con_la_mascota_y_con_la_epoca() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Trabajando());
        foreach (var cambio in (Action[])[() => b.Motor.MotorDelDiorama.PonerMascota("clawd"), () => b.Motor.MotorDelDiorama.Epoca = "navidad"])
        {
            var antes = b.Area.Hicon;
            cambio();
            Assert.NotEqual(antes, b.Area.Hicon);
            Assert.Equal(b.Icono.HiconDe(EstadoIcono.Trabajando, 0), b.Area.Hicon);
            Assert.Equal("modificar:icono", b.Area.Llamadas[^1]);
        }
        Assert.Equal((16, Barra.Oscuro, EstadoIcono.Trabajando), b.Animacion);
    });

    [Fact]
    public void Terminado_se_va_al_abrir_el_panel_o_sin_la_opcion() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco(Con(Una("Claude · A", sesiones: (EstadoSesion.Terminado, T0))));
        Assert.Equal(EstadoIcono.Terminado, b.Icono.Estado);
        Assert.Equal("Atalaia\nTerminado: A", b.Area.Texto);
        b.Icono.PanelAbiertoEn = T0.AddMinutes(1);
        Assert.Equal(EstadoIcono.Reposo, b.Icono.Estado);
        Assert.Equal("Atalaia · sin actividad", b.Area.Texto);
        b.Icono.PanelAbiertoEn = null;
        Assert.Equal(EstadoIcono.Terminado, b.Icono.Estado);
        b.Icono.Terminado = false;
        Assert.Equal(EstadoIcono.Reposo, b.Icono.Estado);
    });
}

/// <summary>Registra atajos de verdad: una combinación que nadie usa y solo unos milisegundos.</summary>
[Collection(SinParalelo.Nombre)]
public class AtajoTests
{
    private static readonly Atajo Rara =
        new(ModificadoresAtajo.Win | ModificadoresAtajo.Ctrl | ModificadoresAtajo.Alt | ModificadoresAtajo.Shift, 0x87); // F24

    [Fact]
    public void Se_registra_y_si_otro_lo_tiene_dice_que_esta_ocupado() => HiloSta.Ejecutar(() =>
    {
        using var primero = new Banco();
        using var segundo = new Banco();
        Assert.Equal(EstadoDelAtajo.Registrado, primero.Icono.PonerAtajo(Rara));
        Assert.Equal(EstadoDelAtajo.Ocupado, segundo.Icono.PonerAtajo(Rara));
        Assert.Equal(Rara, segundo.Icono.Atajo);
        Assert.Equal(EstadoDelAtajo.SinAtajo, primero.Icono.PonerAtajo(null));
        Assert.Equal(EstadoDelAtajo.Registrado, segundo.Icono.PonerAtajo(Rara));
    });

    [Fact]
    public void Los_dos_atajos_conviven_pero_no_con_la_misma_combinacion() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco();
        var otra = Rara with { Tecla = 0x86 }; // F23
        Assert.Equal((EstadoDelAtajo.Registrado, EstadoDelAtajo.Registrado), (b.Icono.PonerAtajo(Rara), b.Icono.PonerAtajoDeVentana(otra)));
        Assert.Equal((Rara, otra), (b.Icono.Atajo, b.Icono.AtajoDeVentana));
        Assert.NotEqual(EstadoDelAtajo.Registrado, b.Icono.PonerAtajoDeVentana(Rara));
        Assert.Equal(EstadoDelAtajo.SinAtajo, b.Icono.PonerAtajoDeVentana(null));
    });

    [Fact]
    public void Una_combinacion_que_no_vale_no_se_registra() => HiloSta.Ejecutar(() =>
    {
        using var b = new Banco();
        Assert.Equal(EstadoDelAtajo.NoValido, b.Icono.PonerAtajo(new Atajo(ModificadoresAtajo.Ninguno, 0x49)));
        Assert.Equal(EstadoDelAtajo.NoValido, b.Icono.EstadoDelAtajo);
    });

    [Fact]
    public void Al_soltarse_suelta_el_atajo() => HiloSta.Ejecutar(() =>
    {
        using (var primero = new Banco()) Assert.Equal(EstadoDelAtajo.Registrado, primero.Icono.PonerAtajo(Rara));
        using var segundo = new Banco();
        Assert.Equal(EstadoDelAtajo.Registrado, segundo.Icono.PonerAtajo(Rara));
    });
}
