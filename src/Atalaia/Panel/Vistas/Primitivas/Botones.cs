using System.Windows;
using System.Windows.Controls;

namespace Atalaia.Panel.Vistas.Primitivas;

/// <summary>
/// Cada clase de botón de la página como un <see cref="BotonPixel"/> con sus tokens (20-panel.css y 40-pantallas.css):
/// tamaño, relleno, fuente y colores por estado. Todo por referencia a los recursos de Apariencia.
/// </summary>
public static class Botones
{
    /// <summary>Lo común: el escalón de las esquinas y el anillo de foco.</summary>
    private static BotonPixel Base(BotonPixel b, bool escalonado = true)
    {
        if (escalonado) b.ConPixel(BotonPixel.EscalonProperty, "ficha-escalon");
        b.ConPixel(BotonPixel.GrosorFocoProperty, "foco-grosor").ConPincel(BotonPixel.ColorFocoProperty, "foco");
        return b;
    }

    /// <summary><c>.ibtn</c>: el engranaje y el «volver» (cuadrado de <c>boton-icono</c>), en <c>texto-suave</c>.</summary>
    public static BotonPixel Icono(object contenido, string nombre)
    {
        var b = Base(new BotonPixel { Content = contenido, ToolTip = nombre, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch });
        System.Windows.Automation.AutomationProperties.SetName(b, nombre);
        b.ConMedida(FrameworkElement.WidthProperty, "boton-icono").ConMedida(FrameworkElement.HeightProperty, "boton-icono");
        b.ConPincel(BotonPixel.FondoEncimaProperty, "boton-hover").ConPincel(BotonPixel.FondoPulsadoProperty, "boton-pulsado");
        b.ConPincel(BotonPixel.TintaProperty, "texto-suave").ConPincel(BotonPixel.TintaEncimaProperty, "texto");
        return b;
    }

    /// <summary><c>.tbtn</c>: los botones de la fila del nombre (Gemini, «⋯») y del orden en Ajustes, en <c>texto-tenue</c>.</summary>
    public static BotonPixel DeTarjeta(object contenido, bool espera = false)
    {
        var b = Base(new BotonPixel { Content = contenido, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch });
        b.ConMedida(FrameworkElement.WidthProperty, "boton-tarjeta-ancho").ConMedida(FrameworkElement.HeightProperty, "boton-tarjeta-alto");
        ColoresDeTarjeta(b, espera);
        b.ConPincel(BotonPixel.TintaProperty, "texto-tenue").ConPincel(BotonPixel.TintaEncimaProperty, "texto")
            .ConPincel(BotonPixel.TintaDesactivadaProperty, "texto-desactivado");
        return b;
    }

    /// <summary>Hover y pulsado de lo que va dentro de una tarjeta: de su fondo, o del amarillo de la que te espera.</summary>
    public static void ColoresDeTarjeta(BotonPixel b, bool espera)
    {
        b.ConPincel(BotonPixel.FondoEncimaProperty, espera ? "tarjeta-espera-boton-hover" : "tarjeta-boton-hover");
        b.ConPincel(BotonPixel.FondoPulsadoProperty, espera ? "tarjeta-espera-boton-pulsado" : "tarjeta-boton-pulsado");
    }

    /// <summary><c>.pildora</c>: «N te espera» y «N en el límite» de la cabecera.</summary>
    public static BotonPixel Pildora(object contenido, bool limite)
    {
        var b = Base(new BotonPixel { Content = contenido, SubrayarEncima = true });
        b.ConMedida(FrameworkElement.HeightProperty, "pildora-alto").Relleno("pildora-relleno", null, "pildora-relleno");
        b.Fuente("ficha");
        b.ConPincel(BotonPixel.FondoProperty, limite ? "ficha-limite-fondo" : "ficha-espera-fondo");
        b.ConPincel(BotonPixel.TintaProperty, limite ? "ficha-limite-texto" : "ficha-espera-texto");
        return b;
    }

    /// <summary><c>.bprim</c>: el botón principal («Iniciar sesión», «Abrir Antigravity»).</summary>
    public static BotonPixel Primario(string texto)
    {
        var b = Base(new BotonPixel { Content = Recursos.Texto(texto, "ficha", recortar: false) });
        b.ConMedida(FrameworkElement.HeightProperty, "boton-primario-alto").Relleno("boton-primario-relleno", null, "boton-primario-relleno");
        b.ConPincel(BotonPixel.FondoProperty, "boton-primario-fondo").ConPincel(BotonPixel.FondoEncimaProperty, "boton-primario-hover");
        b.ConPincel(BotonPixel.TintaProperty, "boton-primario-texto");
        return b;
    }

    /// <summary><c>.pantalla-boton</c>: un botón de caja flotante («Cancelar»): marco de un píxel de arte en <c>texto-tenue</c>.</summary>
    public static BotonPixel DeCaja(string texto)
    {
        var b = Base(new BotonPixel { Content = Recursos.Texto(texto, "ficha", recortar: false) });
        b.ConMedida(FrameworkElement.HeightProperty, "boton-primario-alto").Relleno("boton-primario-relleno", null, "boton-primario-relleno");
        b.ConPixel(BotonPixel.GrosorMarcoProperty, "control-marco").ConPincel(BotonPixel.MarcoProperty, "texto-tenue");
        b.ConPincel(BotonPixel.FondoProperty, "panel-fondo").ConPincel(BotonPixel.FondoEncimaProperty, "boton-hover")
            .ConPincel(BotonPixel.FondoPulsadoProperty, "boton-pulsado");
        b.ConPincel(BotonPixel.TintaProperty, "texto");
        return b;
    }

    /// <summary><c>.pantalla-boton.pantalla-peligro</c>: el de caja que hace algo que no se deshace («Cerrar del todo»), en rojo.</summary>
    public static BotonPixel Peligro(string texto)
    {
        var b = DeCaja(texto);
        b.ConPincel(BotonPixel.TintaProperty, "uso-rojo-texto");
        return b;
    }

    /// <summary><c>.s</c>: una fila de sesión (esquinas rectas; el anillo de foco, escalonado).</summary>
    public static BotonPixel Sesion(object contenido, bool espera)
    {
        var b = Base(new BotonPixel { Content = contenido, HorizontalContentAlignment = HorizontalAlignment.Stretch }, escalonado: false);
        b.ConMedida(FrameworkElement.HeightProperty, "sesion-alto").Relleno("sesion-relleno", null, "sesion-relleno");
        ColoresDeTarjeta(b, espera);
        return b;
    }

    /// <summary><c>.pantalla-enlace</c>: un enlace de Ajustes («Cambiar», «Añadir cuenta de Claude…»), subrayado al pasar.</summary>
    public static BotonPixel Enlace(string texto)
    {
        var b = Base(new BotonPixel { Content = Recursos.Texto(texto, "ficha", recortar: false), SubrayarEncima = true });
        b.ConMedida(FrameworkElement.HeightProperty, "boton-primario-alto").Relleno("espaciado-2", null, "espaciado-2");
        b.ConPincel(BotonPixel.TintaProperty, "boton-primario-fondo").ConPincel(BotonPixel.TintaPulsadaProperty, "boton-primario-hover");
        return b;
    }

    /// <summary>El nombre de la cuenta (<c>.acc</c>): sin fondo ni anillo; su foco se ve en el marco de la tarjeta.</summary>
    public static BotonPixel Nombre(string texto)
    {
        var t = Recursos.Texto(texto, "nombre");
        var b = new BotonPixel { Content = t, HorizontalContentAlignment = HorizontalAlignment.Left };
        return b;
    }

    /// <summary>Un glifo dentro de un botón: ocupa el botón y se centra él solo, en píxel entero; sin nombre propio.</summary>
    public static GlifoPixel Glifo(string id) => new(id);

    /// <summary>Un glifo seguido de un texto, con el hueco de un token (píldoras, fichas, avisos).</summary>
    public static Fila GlifoYTexto(string glifo, TextBlock texto, string hueco)
    {
        var f = new Fila();
        f.ConMedida(Fila.HuecoProperty, hueco);
        f.Children.Add(new GlifoPixel(glifo));
        f.Children.Add(texto);
        return f;
    }
}
