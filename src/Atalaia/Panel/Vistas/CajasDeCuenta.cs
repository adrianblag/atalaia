using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// «¿Cerrar … del todo?» (40-pantallas.js, <c>cerrarDelTodo()</c>): solo si la cuenta tiene sesiones trabajando o
/// esperándote, porque la app se cerrará sin su pregunta. Dice cuántas y cuáles; el foco empieza en «Cancelar», y Esc o un
/// clic fuera también cancelan.
/// </summary>
public sealed class CajaDeCierre : CajaFlotante
{
    private CajaDeCierre(string nombre) : base(Idiomas.Con(T.Cierre_Nombre, nombre), alerta: true)
    {
    }

    /// <summary>Las sesiones que se cortarían: trabajando o esperándote.</summary>
    public static IReadOnlyList<Sesion> AMedias(Cuenta c) =>
        [.. c.Sesiones.Where(s => s.Estado is EstadoSesion.Trabajando or EstadoSesion.Espera)];

    /// <summary>El botón que tiene el foco al abrirse («Cancelar»), para las pruebas.</summary>
    internal BotonPixel? Cancelar { get; private set; }

    /// <summary>El botón que cierra («Cerrar del todo»), para las pruebas.</summary>
    internal BotonPixel? Confirmar { get; private set; }

    public static CajaDeCierre Abrir(IAnfitrionDelPanel anfitrion, FrameworkElement ancla, Cuenta c, IReadOnlyList<Sesion> medias, Action cerrar)
    {
        var caja = Montar(anfitrion, ancla, new CajaDeCierre(c.Nombre));
        caja.Pintar(c, medias, cerrar);
        return caja;
    }

    private void Pintar(Cuenta c, IReadOnlyList<Sesion> medias, Action cerrar)
    {
        Caja.Children.Add(Titulo(Idiomas.Con(T.Cierre_Titulo, c.Nombre), "atencion"));
        Caja.Children.Add(Parrafo(Idiomas.Cuantos(medias.Count, T.Cierre_UnaSesion, T.Cierre_VariasSesiones)));
        var lista = new Pila();
        lista.ConMedida(Pila.HuecoProperty, "sesion-hueco");
        foreach (var s in medias) lista.Children.Add(FilaDe(c, s));
        var marco = new Border { Child = lista };
        marco.ConPincel(Border.BackgroundProperty, "tarjeta-fondo").ConPincel(Border.BorderBrushProperty, "tarjeta-marco");
        marco.Relleno("espaciado-4", "espaciado-2", "espaciado-4", "espaciado-2");
        marco.Loaded += (_, _) => marco.BorderThickness = new Thickness(Recursos.BuscarPixel(marco, "tarjeta-marco"));
        Caja.Children.Add(marco);

        var si = Botones.Peligro(T.Cierre_Boton);
        var no = Botones.Primario(T.Comun_Cancelar);
        si.Click += (_, _) =>
        {
            Cerrar();
            cerrar();
        };
        no.Click += (_, _) => Cerrar();
        Caja.Children.Add(FilaDeBotones(si, no));
        Confirmar = si;
        Cancelar = no;
        Enfocar(no);   // el foco empieza en lo seguro
    }

    private static UIElement FilaDe(Cuenta c, Sesion s)
    {
        var espera = s.Estado == EstadoSesion.Espera;
        var antigravity = c.App == AppDeCuenta.Antigravity;
        var color = espera ? "sesion-espera" : antigravity ? "sesion-antigravity" : "sesion-trabajando";
        var glifo = new GlifoPixel(espera ? "espera" : antigravity ? "arco" : "trabajando");
        glifo.Tinta(color);
        var titulo = Recursos.Texto(s.Titulo);
        var dice = espera ? s.Pide == Peticion.Pregunta ? T.Tarjeta_TePregunta : T.Tarjeta_PidePermiso : T.Cierre_Trabajando;
        var estado = Recursos.Texto(dice, "ficha", color: espera ? null : color);
        var fila = new Fila { Children = { glifo, titulo, estado } };
        Fila.SetEncoger(titulo, true);
        fila.ConMedida(Fila.HuecoProperty, "nombre-hueco").ConMedida(MinHeightProperty, "sesion-alto");
        AutomationProperties.SetName(fila, s.Titulo + ", " + dice);
        return fila;
    }
}

/// <summary>
/// «Añadir otra cuenta de Claude» (40-pantallas.js, <c>anadirCuenta()</c>): el nombre, que hace falta, y «Crear y abrir
/// Claude», que abre otra ventana de Claude para entrar con ella. Intro en el campo crea. Si algo falla, lo dice y la caja
/// sigue: si lo que ha fallado es abrir Claude, «Reintentar» lo abre sin crear otra.
/// </summary>
public sealed class CajaDeCuentaNueva : CajaFlotante
{
    private readonly Func<string, Task<CuentaAnadida>> _crear;
    private readonly TextBlock _aviso;
    private readonly BotonPixel _si = Botones.Primario(T.Nueva_Crear);
    private readonly BotonPixel _no = Botones.DeCaja(T.Comun_Cancelar);
    private Func<Task<CuentaAnadida>>? _abrir;

    private CajaDeCuentaNueva(Func<string, Task<CuentaAnadida>> crear) : base(T.Nueva_Titulo)
    {
        _crear = crear;
        _aviso = Parrafo("", "uso-ambar-texto");
        _aviso.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(_aviso, AutomationLiveSetting.Assertive);
    }

    /// <summary>El campo del nombre, para las pruebas.</summary>
    internal CampoPixel Campo { get; } = new() { MaxLength = 32, Ejemplo = T.Nueva_Ejemplo };

    /// <summary>El botón que crea (o abre otra vez), y lo que se avisa, para las pruebas.</summary>
    internal (BotonPixel Boton, TextBlock Aviso) Partes => (_si, _aviso);

    /// <param name="crear">Crea la cuenta con ese nombre y abre Claude.</param>
    public static CajaDeCuentaNueva Abrir(IAnfitrionDelPanel anfitrion, FrameworkElement ancla, Func<string, Task<CuentaAnadida>> crear)
    {
        var caja = Montar(anfitrion, ancla, new CajaDeCuentaNueva(crear));
        caja.Pintar();
        return caja;
    }

    /// <summary>Crear con lo escrito, como el botón (o, ya creada, volver a abrir Claude).</summary>
    internal async Task CrearAsync()
    {
        if (!_si.IsEnabled) return;
        var nombre = Atalaia.Ajustes.AjustesDeCuenta.NormalizarNombre(Campo.Text);
        if (_abrir is null && nombre is null)
        {
            Avisar(T.Nueva_FaltaElNombre);
            Campo.Focus();
            return;
        }
        // Abrir Claude tarda: mientras, la caja lo dice y no se puede crear dos veces.
        _aviso.Visibility = Visibility.Collapsed;
        _no.Focus();   // lo que se apaga pierde el foco
        _si.IsEnabled = Campo.IsEnabled = false;
        ((TextBlock)_si.Content).Text = T.Nueva_Abriendo;
        var r = await (_abrir is { } abrir ? abrir() : _crear(nombre!));
        if (Cerrada) return;
        if (r.Fallo is null)
        {
            Cerrar();
            return;
        }
        _abrir = r.Abrir;
        _si.IsEnabled = true;
        ((TextBlock)_si.Content).Text = _abrir is null ? T.Nueva_Crear : T.Comun_Reintentar;
        Campo.IsEnabled = _abrir is null;
        // Ya creada, no hay nada que cancelar.
        ((TextBlock)_no.Content).Text = _abrir is null ? T.Comun_Cancelar : T.Fallo_Cerrar;
        Avisar(r.Fallo);
        Enfocar(_abrir is null ? Campo : _si);
    }

    private void Avisar(string texto)
    {
        _aviso.Text = texto;
        _aviso.Visibility = Visibility.Visible;
    }

    private void Pintar()
    {
        Caja.Children.Add(Titulo(T.Nueva_Titulo));
        AutomationProperties.SetName(Campo, T.Nueva_Nombre);
        Campo.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            _ = CrearAsync();
        };
        var etiqueta = Recursos.Texto(T.Nueva_Nombre, color: "texto-suave", recortar: false);
        var fila = new Fila { Children = { etiqueta, Campo } };
        Fila.SetEstirar(Campo, true);
        Fila.SetEncoger(Campo, true);
        fila.ConMedida(Fila.HuecoProperty, "cabecera-hueco");
        Caja.Children.Add(fila);
        Caja.Children.Add(Parrafo(T.Nueva_Texto));
        Caja.Children.Add(Parrafo(T.Nueva_Consejo, "texto-suave"));
        Caja.Children.Add(_aviso);
        _si.Click += (_, _) => _ = CrearAsync();
        _no.Click += (_, _) => Cerrar();
        Caja.Children.Add(FilaDeBotones(_si, _no));
        Enfocar(Campo);
    }
}
