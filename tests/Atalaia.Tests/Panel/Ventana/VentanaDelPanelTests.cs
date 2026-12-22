using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using Atalaia.Apariencia;
using Atalaia.Diorama;
using Atalaia.Panel.Ventana;
using Atalaia.Tests.Apariencia;

namespace Atalaia.Tests.Panel.Ventana;

// Sin enseñar ninguna ventana: lo que se ve (posición en pantalla, foco, entrada, ClearType) lo comprueba el exe de
// prueba de «ventana» (ver el informe).
public class PilaDeCapasTests
{
    private static (PilaDeCapas Pila, Grid Capas) Nueva()
    {
        var capas = new Grid();
        var raiz = new Grid { Children = { capas } };
        return (new PilaDeCapas(capas, raiz), capas);
    }

    [Fact]
    public void Las_capas_se_apilan_y_Esc_quita_la_ultima()
    {
        HiloSta.Ejecutar(() =>
        {
            var (pila, capas) = Nueva();
            var menu = new Border();
            var submenu = new Border();
            var quitarMenu = pila.Poner(menu, foco: true);
            pila.Poner(submenu, foco: false);
            Assert.Equal([menu, submenu], capas.Children.Cast<UIElement>());
            Assert.True(pila.Escape());
            Assert.Equal([menu], capas.Children.Cast<UIElement>());
            quitarMenu();
            quitarMenu();   // dos veces no rompe nada
            Assert.Empty(capas.Children);
            Assert.False(pila.Escape());
        });
    }

    [Fact]
    public void Esc_quita_las_capas_antes_de_volver_de_la_vista()
    {
        HiloSta.Ejecutar(() =>
        {
            var (pila, _) = Nueva();
            var vueltas = 0;
            pila.AbrirVista(() => vueltas++);
            pila.Poner(new Border(), foco: true);
            Assert.True(pila.Escape());
            Assert.Equal(0, vueltas);
            Assert.True(pila.HayVista);
            Assert.True(pila.Escape());
            Assert.Equal(1, vueltas);
            Assert.False(pila.HayVista);
            Assert.False(pila.Escape());
        });
    }

    [Fact]
    public void Abrir_otra_vista_vuelve_de_la_anterior_y_vaciar_lo_quita_todo()
    {
        HiloSta.Ejecutar(() =>
        {
            var (pila, capas) = Nueva();
            var vueltas = new List<string>();
            pila.AbrirVista(() => vueltas.Add("ajustes"));
            pila.AbrirVista(() => vueltas.Add("otra"));
            Assert.Equal(["ajustes"], vueltas);
            pila.Poner(new Border(), foco: true);
            pila.Vaciar();
            Assert.Equal(["ajustes", "otra"], vueltas);
            Assert.Empty(capas.Children);
            Assert.Equal(0, pila.Capas);
            Assert.False(pila.HayVista);
        });
    }
}

public class VentanaDelPanelTests
{
    private static readonly Tokens Tokens = CargadorDiorama.CargarContrato().Tokens;

    private static VentanaDelPanel Nueva(ResourceDictionary? recursos = null)
    {
        var tema = new TemaDeLaApp(Tokens, new FuenteDeAparienciaFija(EstadoDeApariencia.PorDefecto), recursos ?? new ResourceDictionary());
        return new VentanaDelPanel(Tokens, tema, rectanguloDelIcono: null, hayMovimiento: () => false);
    }

    [Fact]
    public void Ventana_de_sistema_sin_marco_ni_capas_fuera_de_Alt_Tab()
    {
        HiloSta.Ejecutar(() =>
        {
            var v = Nueva();
            try
            {
                Assert.Equal(WindowStyle.None, v.WindowStyle);
                Assert.False(v.AllowsTransparency);   // ClearType y DWM
                Assert.True(v.ShowInTaskbar);   // sin la ventana dueña oculta de WPF; fuera de la barra por WS_EX_TOOLWINDOW
                Assert.True(v.Topmost);
                Assert.Equal(ResizeMode.NoResize, v.ResizeMode);
                Assert.Equal(SizeToContent.Height, v.SizeToContent);
                Assert.Equal("Atalaia", AutomationProperties.GetName(v));
                Assert.True(AutomationProperties.GetIsDialog(v));
                Assert.NotNull(System.Windows.Shell.WindowChrome.GetWindowChrome(v));
                v.Preparar();   // crea el HWND sin enseñarlo
                Assert.False(v.IsVisible);
                var estilo = ObtenerEstiloExtendido(new WindowInteropHelper(v).Handle);
                Assert.NotEqual(0, estilo & 0x80);        // WS_EX_TOOLWINDOW
                Assert.Equal(0, estilo & 0x40000);        // sin WS_EX_APPWINDOW
                Assert.Equal(0, estilo & 0x80000);        // sin WS_EX_LAYERED (solo durante la entrada)
                Assert.Equal(nint.Zero, Dueno(new WindowInteropHelper(v).Handle, 4));   // GW_OWNER: sin dueño
            }
            finally { v.CerrarDelTodo(); }
        });
    }

    [Fact]
    public void Las_medidas_de_la_ventana_salen_de_los_tokens()
    {
        HiloSta.Ejecutar(() =>
        {
            var v = Nueva();
            try
            {
                var escala = v.Medidas.Actuales.Escala;
                Assert.Equal(EscalaPixel.Redondear(Tokens.Medidas["panel-ancho"], escala), (double)v.FindResource("Medida.PanelAncho"));
                Assert.Equal(EscalaPixel.UnidadesPEnDip(Tokens.Pixeles["raya"], escala), (double)v.FindResource("Pixel.Raya"));
            }
            finally { v.CerrarDelTodo(); }
        });
    }

    [Fact]
    public void Esc_con_el_panel_oculto_quita_capas_y_vista_sin_mostrar_nada()
    {
        HiloSta.Ejecutar(() =>
        {
            var v = Nueva();
            try
            {
                v.Contenido = new TextBlock { Text = "contenido" };
                var vueltas = 0;
                v.AbrirVista(() => vueltas++);
                var quitar = v.PonerCapa(new Border());
                Assert.Equal(1, v.Capas);
                v.Escape();
                Assert.Equal(0, v.Capas);
                v.Escape();
                Assert.Equal(1, vueltas);
                Assert.False(v.HayVistaAbierta);
                v.Escape();   // nada que quitar: cerraría el panel, que ya está oculto
                Assert.False(v.IsVisible);
                quitar();
                Assert.False(v.Volver());
                Assert.Null(v.UltimaApertura);
            }
            finally { v.CerrarDelTodo(); }
        });
    }

    [Fact]
    public void WM_CLOSE_de_fuera_pide_salir_sin_destruir_el_panel()
    {
        HiloSta.Ejecutar(() =>
        {
            var v = Nueva();
            try
            {
                v.Preparar();
                var hwnd = new WindowInteropHelper(v).Handle;
                var pedidos = 0;
                v.CierrePedido += (_, _) => pedidos++;
                EnviarMensaje(hwnd, 0x0010, 0, 0);   // WM_CLOSE, como taskkill
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                Assert.Equal(1, pedidos);
                Assert.True(EsVentana(hwnd));
                EnviarMensaje(hwnd, 0x0112, 0xF060, 0);   // WM_SYSCOMMAND SC_CLOSE (Alt+F4): solo oculta
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                Assert.Equal(1, pedidos);
                Assert.True(EsVentana(hwnd));
                v.CerrarDelTodo();
                Assert.False(EsVentana(hwnd));
            }
            finally { v.CerrarDelTodo(); }
        });
    }

#pragma warning disable SYSLIB1054 // el proyecto de pruebas no admite código no seguro (LibraryImport lo pide)
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int ObtenerEstiloExtendido(IntPtr hwnd, int indice = -20);
#pragma warning restore SYSLIB1054

#pragma warning disable SYSLIB1054 // el proyecto de pruebas no admite código no seguro (LibraryImport lo pide)
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint EnviarMensaje(nint hwnd, uint mensaje, nint wParam, nint lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindow")]
    private static extern nint Dueno(nint hwnd, uint relacion);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "IsWindow")]
    private static extern bool EsVentana(nint hwnd);
#pragma warning restore SYSLIB1054
}
