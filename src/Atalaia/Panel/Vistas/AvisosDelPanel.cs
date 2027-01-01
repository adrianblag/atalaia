using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// Un recuadro con un texto y sus botones, con el marco de una tarjeta: lo común de <see cref="TarjetaSinCuentas"/> y
/// <see cref="AvisoDeFallo"/>. Los botones bajan de línea si no caben.
/// </summary>
public abstract class Recuadro : UserControl
{
    private readonly FormaEscalonada _marco = new() { Pasos = 2 };

    protected Recuadro()
    {
        Focusable = false;
        IsTabStop = false;
        Cuerpo.ConMedida(Pila.HuecoProperty, "espaciado-3");
        _marco.Child = Cuerpo;
        _marco.ConPincel(FormaEscalonada.FondoProperty, "tarjeta-fondo").ConPincel(FormaEscalonada.MarcoProperty, "tarjeta-marco")
            .ConPixel(FormaEscalonada.EscalonProperty, "tarjeta-escalon").ConPixel(FormaEscalonada.GrosorProperty, "tarjeta-marco")
            .ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "flotante-relleno").ConMedida(FormaEscalonada.RellenoArribaProperty, "espaciado-4")
            .ConMedida(FormaEscalonada.RellenoDerechoProperty, "flotante-relleno").ConMedida(FormaEscalonada.RellenoAbajoProperty, "espaciado-4");
        Content = _marco;
    }

    /// <summary>Los botones, en orden (una fila para el teclado).</summary>
    internal IReadOnlyList<BotonPixel> Botones { get; private set; } = [];

    protected Pila Cuerpo { get; } = new();

    protected static TextBlock Texto(string texto, string fuente = "texto", string? color = null)
    {
        var t = Recursos.Texto(texto, fuente, color, recortar: false);
        t.TextWrapping = TextWrapping.Wrap;
        return t;
    }

    protected void PonerBotones(IReadOnlyList<BotonPixel> botones)
    {
        Botones = botones;
        if (botones.Count == 0) return;
        var fila = new WrapPanel();
        foreach (var b in botones)
        {
            b.Margen(null, null, "espaciado-3", "espaciado-2");
            fila.Children.Add(b);
        }
        // El hueco de debajo de la última línea lo pone ya el recuadro.
        fila.Margen(null, null, null, "espaciado-2", negativo: true);
        Cuerpo.Children.Add(fila);
    }
}

/// <summary>
/// Lo que se enseña donde irían las cuentas cuando no hay ninguna (<see cref="EquipoSinCuentas"/>): en el panel y en los
/// primeros pasos. Se quita sola en cuanto aparece una.
/// </summary>
public sealed class TarjetaSinCuentas(PasosDeCuenta pasos) : Recuadro
{
    // Lo que tarda en saberse si buscar otra vez ha encontrado algo.
    private static readonly TimeSpan Busqueda = TimeSpan.FromSeconds(2);

    private EquipoSinCuentas? _puesto;
    private DispatcherTimer? _buscando;

    /// <summary>Lo que contesta «Volver a buscar» (para las pruebas).</summary>
    internal TextBlock? Respuesta { get; private set; }

    public void Poner(EquipoSinCuentas equipo)
    {
        if (equipo == _puesto) return;
        _puesto = equipo;
        _buscando?.Stop();
        Cuerpo.Children.Clear();
        Cuerpo.Children.Add(Texto(equipo.Titulo, "nombre"));
        Cuerpo.Children.Add(Texto(equipo.Texto, color: "texto-suave"));
        AutomationProperties.SetName(this, equipo.Titulo);
        var respuesta = Texto("", color: "texto-suave");
        respuesta.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(respuesta, AutomationLiveSetting.Polite);
        Respuesta = respuesta;
        var botones = new List<BotonPixel>();
        foreach (var (accion, rotulo) in equipo.Botones)
        {
            if (!pasos.Puede(accion)) continue;
            var b = botones.Count == 0 ? Primitivas.Botones.Primario(rotulo) : Primitivas.Botones.DeCaja(rotulo);
            b.Click += (_, _) =>
            {
                pasos.Hacer(accion, b);
                if (accion == AccionDeCuenta.VolverABuscar) Buscar(respuesta);
            };
            botones.Add(b);
        }
        PonerBotones(botones);
        Cuerpo.Children.Add(respuesta);
    }

    // Si encuentra algo, esta tarjeta desaparece o cambia; si no, hay que decirlo.
    private void Buscar(TextBlock respuesta)
    {
        _buscando?.Stop();
        respuesta.Text = T.Equipo_Buscando;
        respuesta.Visibility = Visibility.Visible;
        _buscando = new DispatcherTimer { Interval = Busqueda };
        _buscando.Tick += (_, _) =>
        {
            _buscando?.Stop();
            respuesta.Text = T.Equipo_SigueSinNada;
        };
        _buscando.Start();
    }
}

/// <summary>
/// «No se ha podido abrir…»: lo que un clic no ha conseguido, con «Reintentar» y, si hay quien la abra, «Algo va mal». Sale
/// en el panel, encima de lo que se vea, y en la aldea.
/// </summary>
public sealed class AvisoDeFallo : Recuadro
{
    private readonly AccionesDelPanel _acciones;

    public AvisoDeFallo(AccionesDelPanel acciones)
    {
        _acciones = acciones;
        Visibility = Visibility.Collapsed;
    }

    /// <summary>Lo que se avisa ahora; null si nada.</summary>
    public FalloDeApertura? Fallo { get; private set; }

    /// <summary>Avisa de <paramref name="fallo"/>; con null, se quita.</summary>
    public void Poner(FalloDeApertura? fallo)
    {
        Fallo = fallo;
        Cuerpo.Children.Clear();
        PonerBotones([]);
        Visibility = fallo is null ? Visibility.Collapsed : Visibility.Visible;
        if (fallo is null) return;
        var texto = Texto(fallo.Texto);
        AutomationProperties.SetLiveSetting(texto, AutomationLiveSetting.Assertive);
        var linea = new Fila { Children = { new GlifoPixel("atencion"), texto } };
        Fila.SetEncoger(texto, true);
        linea.ConMedida(Fila.HuecoProperty, "indicador-hueco").Tinta("uso-ambar-texto");
        if (fallo.Detalle is { Length: > 0 } detalle) linea.ToolTip = detalle;
        Cuerpo.Children.Add(linea);
        var botones = new List<BotonPixel>();
        Boton(Primitivas.Botones.Primario(T.Comun_Reintentar), fallo.Reintentar);
        if (_acciones.AlgoVaMal is { } mal) Boton(Primitivas.Botones.DeCaja(T.Fallo_AlgoVaMal), () => mal(fallo.Entero));
        Boton(Primitivas.Botones.DeCaja(T.Fallo_Cerrar), () => { });
        PonerBotones(botones);

        // Cualquiera lo quita: si reintentar vuelve a fallar, sale otro.
        void Boton(BotonPixel b, Action hacer)
        {
            b.Click += (_, _) =>
            {
                Poner(null);
                hacer();
            };
            botones.Add(b);
        }
    }
}

/// <summary>
/// «Moucho se encarga ahora de la guardia»: una vez, a quien ya usaba Atalaia cuando la mascota era Clawd y no se podía elegir.
/// </summary>
public sealed class AvisoDeMascota : Recuadro
{
    private readonly AlmacenDeAjustes _almacen;

    /// <param name="elegir">Abre la pantalla de las mascotas.</param>
    /// <param name="alQuitarse">Se ha quitado con su botón, que tenía el foco.</param>
    public AvisoDeMascota(AlmacenDeAjustes almacen, Action elegir, Action alQuitarse)
    {
        _almacen = almacen;
        Visibility = Visibility.Collapsed;
        Cuerpo.Children.Add(Texto(T.MascotaNueva_Texto));
        var (abrir, dejar) = (Primitivas.Botones.Primario(T.MascotaNueva_Elegir), Primitivas.Botones.DeCaja(T.MascotaNueva_Dejar));
        abrir.Click += (_, _) => elegir();
        dejar.Click += (_, _) =>
        {
            almacen.Cambiar(a => a with { General = a.General with { MascotaVista = true } });
            Mirar(conLasTarjetas: true);
            alQuitarse();
        };
        PonerBotones([abrir, dejar]);
    }

    /// <summary>Sale o se quita, según si ya se ha visto. Solo encima de las tarjetas.</summary>
    public void Mirar(bool conLasTarjetas) => Visibility = conLasTarjetas && _almacen.Actuales.General is { PrimerosPasos: true, MascotaVista: false, Mascota: null } ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>
/// «Atalaia se cerró por un fallo y se ha vuelto a abrir»: en lo alto del panel y de la aldea hasta que la persona lo cuenta o
/// lo descarta. No abre nada ni se queda con el foco.
/// </summary>
public sealed class AvisoDeCierre : Recuadro
{
    private readonly AccionesDelPanel _acciones;

    public AvisoDeCierre(AccionesDelPanel acciones)
    {
        _acciones = acciones;
        Visibility = Visibility.Collapsed;
    }

    /// <summary>Sale o se quita, según si ya se ha dicho.</summary>
    public void Mirar()
    {
        var hay = _acciones.CierreSinContar?.Invoke() == true;
        if (hay == (Visibility == Visibility.Visible)) return;
        Visibility = hay ? Visibility.Visible : Visibility.Collapsed;
        Cuerpo.Children.Clear();
        PonerBotones([]);
        if (!hay) return;
        var texto = Texto(T.Reabierta_Texto);
        AutomationProperties.SetLiveSetting(texto, AutomationLiveSetting.Polite);
        Cuerpo.Children.Add(texto);
        var botones = new List<BotonPixel>();
        if (_acciones.AlgoVaMal is { } mal) Boton(Primitivas.Botones.Primario(T.Reabierta_Contarlo), () => mal(T.Reabierta_Texto));
        Boton(Primitivas.Botones.DeCaja(T.Reabierta_Descartar), () => { });
        PonerBotones(botones);

        void Boton(BotonPixel b, Action hacer)
        {
            b.Click += (_, _) =>
            {
                _acciones.DescartarCierre?.Invoke();
                Mirar();
                hacer();
            };
            botones.Add(b);
        }
    }
}
