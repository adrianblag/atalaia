using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Motor;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// «Permiso para leer el uso» (40-pantallas.js, <c>login()</c>): una caja flotante bajo el botón que la abre. Sus estados:
/// <list type="bullet">
/// <item>falta: antes de prometer el navegador, el paso que le falta a la cuenta (abrir Claude, entrar…) con su botón;</item>
/// <item>inicio: qué va a pasar y con qué cuenta hay que entrar, con «Abrir el navegador»;</item>
/// <item>espera: «Esperando a que entres en el navegador…» y, debajo, el enlace para copiar y el campo del código;</item>
/// <item>otra o fallo: qué ha pasado, en ámbar, con «Reintentar».</item>
/// </list>
/// Al acabar bien se cierra sola. Lo normal es que el panel se oculte al pasar al navegador: la caja se va con él y la
/// espera sigue en la tarjeta (solo «Cancelar» la para); abierta otra vez, se une a ella. Ni el enlace ni el código se
/// enseñan ni se apuntan: son secretos de un solo uso.
/// </summary>
public sealed class CajaDeInicioDeSesion : CajaFlotante
{
    private readonly string _id;
    private readonly AccionesDelPanel _acciones;
    private readonly Func<string, (Cuenta Cuenta, PreparacionDeCuenta Preparacion)?> _cuenta;
    private readonly PasosDeCuenta _pasos;
    private ModeloDePaso? _falta;
    private bool _esperando;
    private IArteVivo? _mini;
    private IDisposable? _miniMostrado;

    private CajaDeInicioDeSesion(string id, AccionesDelPanel acciones, Func<string, (Cuenta, PreparacionDeCuenta)?> cuenta) : base(T.Permiso_Titulo)
    {
        _id = id;
        _acciones = acciones;
        _cuenta = cuenta;
        _pasos = new PasosDeCuenta(acciones);
    }

    /// <summary>El estado que se ve (para las pruebas).</summary>
    internal string Estado { get; private set; } = "";

    /// <summary>El botón que tiene el foco al pintar cada estado.</summary>
    internal BotonPixel? Principal { get; private set; }

    /// <summary>El campo del código, mientras se espera (para las pruebas).</summary>
    internal CampoPixel? Codigo { get; private set; }

    /// <summary>«Copiar el enlace» y «Enviar», mientras se espera (para las pruebas).</summary>
    internal (BotonPixel Copiar, BotonPixel Enviar)? DeLaEspera { get; private set; }

    /// <summary>Lo que ha pasado con el enlace o el código (para las pruebas).</summary>
    internal TextBlock? Respuesta { get; private set; }

    /// <summary>
    /// La abre bajo <paramref name="ancla"/>. Si ya se está esperando al navegador, enseña esa espera; si viene de un fallo
    /// («Reintentar»), empieza otra sin volver a preguntar.
    /// </summary>
    /// <param name="cuenta">La cuenta de ese id y lo que le falta ahora, o null si ya no está.</param>
    public static CajaDeInicioDeSesion Abrir(IAnfitrionDelPanel anfitrion, FrameworkElement ancla, string id, AccionesDelPanel acciones,
        Func<string, (Cuenta Cuenta, PreparacionDeCuenta Preparacion)?> cuenta)
    {
        var caja = Montar(anfitrion, ancla, new CajaDeInicioDeSesion(id, acciones, cuenta));
        if (cuenta(id)?.Preparacion.Paso == PasoDeCuenta.InicioFallido) _ = caja.EsperarAsync();
        else
        {
            caja.Actualizar();
            if (caja.Principal is { } foco) caja.Enfocar(foco);
        }
        return caja;
    }

    /// <summary>Ha cambiado el estado de la cuenta: quizá ya no le falta el paso de antes, o ya se espera al navegador.</summary>
    public void Actualizar()
    {
        if (Cerrada || _esperando) return;
        if (_cuenta(_id) is not var (c, p))
        {
            Cerrar();
            return;
        }
        if (p.Paso == PasoDeCuenta.Entrando)
        {
            _ = EsperarAsync();
            return;
        }
        if (Estado is "otra" or "fallo") return;
        // Sin Claude Code o sin haber entrado en Claude, el navegador no se abriría o el permiso no se sabría de quién es.
        var falta = p.Paso is PasoDeCuenta.SinEstrenar or PasoDeCuenta.SinEntrar or PasoDeCuenta.SinCode ? ModeloDePaso.De(c, p) : null;
        var estado = falta is null ? "inicio" : "falta";
        if (estado == Estado && falta == _falta) return;
        _falta = falta;
        Estado = estado;
        Pintar();
    }

    // Se va con el panel al pasar al navegador: ya no se pinta, pero la espera sigue.
    protected override void AlCerrarse() => Soltar();

    private void Soltar()
    {
        _miniMostrado?.Dispose();
        _miniMostrado = null;
        _mini?.Dispose();
        _mini = null;
    }

    private void Pintar(string? aviso = null)
    {
        var ahora = _cuenta(_id);
        var c = ahora?.Cuenta;
        var conFoco = IsKeyboardFocusWithin;
        Soltar();
        Caja.Children.Clear();
        (Codigo, DeLaEspera, Respuesta) = (null, null, null);
        Caja.Children.Add(Titulo(T.Permiso_Titulo));
        var nombre = Recursos.Texto(c?.Nombre ?? "", color: "texto-suave");
        var sub = new Fila { Children = { new GlifoPixel(c?.App == AppDeCuenta.Antigravity ? "antigravity" : "claude"), nombre } };
        Fila.SetEncoger(nombre, true);
        sub.ConMedida(Fila.HuecoProperty, "nombre-hueco");
        // Pegada al título (margin-top: -espaciado-3 en la página).
        sub.Margen(null, "espaciado-3", null, null, negativo: true);
        Caja.Children.Add(sub);

        var cancelar = Botones.DeCaja(T.Comun_Cancelar);
        var foco = cancelar;
        switch (Estado)
        {
            case "espera":
                PintarEspera();
                cancelar.Click += (_, _) =>
                {
                    _acciones.CancelarInicio?.Invoke(_id);
                    Cerrar();
                };
                Caja.Children.Add(FilaDeBotones(cancelar));
                break;
            case "falta" when _falta is { } falta && c is not null:
                Caja.Children.Add(Aviso(T.Permiso_Antes));
                Caja.Children.Add(Parrafo(falta.Motivo.Length > 0 ? falta.Motivo : falta.Texto));
                cancelar.Click += (_, _) => Cerrar();
                if (_pasos.Boton(falta, c) is { } avanzar) Caja.Children.Add(FilaDeBotones(foco = avanzar, cancelar));
                else Caja.Children.Add(FilaDeBotones(cancelar));
                break;
            default:
                if (aviso is not null) Caja.Children.Add(Aviso(aviso));
                // Con el permiso caducado o de otra cuenta, primero por qué se pide otra vez.
                else if (ahora?.Preparacion is { Paso: PasoDeCuenta.Caducado or PasoDeCuenta.OtraCuenta } p)
                    Caja.Children.Add(Parrafo(p.Paso == PasoDeCuenta.Caducado ? p.Texto + "." : p.Motivo));
                Caja.Children.Add(Parrafo(T.Permiso_SeAbrira + " " + ConQueCuenta()));
                if (aviso is null) Caja.Children.Add(Parrafo(T.Permiso_SoloPara, "texto-suave"));
                foco = Botones.Primario(aviso is null ? T.Permiso_AbrirNavegador : T.Comun_Reintentar);
                foco.Click += (_, _) => _ = EsperarAsync();
                cancelar.Click += (_, _) => Cerrar();
                Caja.Children.Add(FilaDeBotones(foco, cancelar));
                break;
        }
        Principal = foco;
        if (conFoco) Enfocar(foco);
        if (aviso is not null && UIElementAutomationPeer.CreatePeerForElement(this) is { } par)
            par.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, aviso, "inicio-de-sesion");
    }

    private string ConQueCuenta() =>
        _acciones.CorreoDeLaCuenta?.Invoke(_id) is { Length: > 0 } correo ? Idiomas.Con(T.Permiso_EntraCon, correo) : T.Permiso_EntraConLaDeSiempre;

    private void PintarEspera()
    {
        var esperando = Parrafo(T.Cuenta_Esperando);
        var mini = new ImagenMuda();
        var fila = new Fila { Children = { mini, esperando } };
        Fila.SetEncoger(esperando, true);
        fila.ConMedida(Fila.HuecoProperty, "cabecera-hueco").ConMedida(MinHeightProperty, "menu-fila");
        AutomationProperties.SetLiveSetting(esperando, AutomationLiveSetting.Polite);
        Caja.Children.Add(fila);
        if (ContextoDeVista.GetArte(this) is { } arte)
        {
            _mini = arte.CrearMiniClawd(VisualTreeHelper.GetDpi(this).DpiScaleX);
            _miniMostrado = _mini.Mostrar(mini);
        }
        Caja.Children.Add(Parrafo(ConQueCuenta() + " " + T.Permiso_PuedesCerrar, "texto-suave"));
        if (_acciones.CopiarEnlaceDelInicio is not { } copiar || _acciones.EnviarCodigoDelInicio is not { } enviar) return;

        var respuesta = Parrafo("", "texto-suave");
        respuesta.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(respuesta, AutomationLiveSetting.Polite);
        void Decir(string texto, bool mal = false)
        {
            respuesta.Text = texto;
            respuesta.Tinta(mal ? "uso-ambar-texto" : "texto-suave");
            respuesta.Visibility = Visibility.Visible;
            if (UIElementAutomationPeer.CreatePeerForElement(this) is { } par)
                par.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, texto, "inicio-de-sesion");
        }

        var enlace = Botones.DeCaja(T.Permiso_CopiarEnlace);
        enlace.Click += (_, _) =>
        {
            var copia = copiar(_id);
            Decir(copia switch
            {
                CopiaDeEnlace.Copiado => T.Permiso_Copiado,
                CopiaDeEnlace.AunNo => T.Permiso_EnlaceAunNo,
                _ => T.Permiso_NoSeCopia,
            }, mal: copia == CopiaDeEnlace.Fallo);
        };
        var pregunta = Parrafo(T.Permiso_NoSeHaAbierto);
        Fila.SetEstirar(pregunta, true);
        Fila.SetEncoger(pregunta, true);
        var deEnlace = new Fila { Children = { pregunta, enlace } };
        deEnlace.ConMedida(Fila.HuecoProperty, "espaciado-4");
        Caja.Children.Add(deEnlace);

        Caja.Children.Add(Parrafo(T.Permiso_Codigo));
        var campo = new CampoPixel { MaxLength = 4096, Ejemplo = T.Permiso_CodigoEjemplo };
        AutomationProperties.SetName(campo, T.Permiso_CodigoNombre);
        var mandar = Botones.DeCaja(T.Permiso_Enviar);
        void Enviar()
        {
            var vale = enviar(_id, campo.Text);
            // Tal cual se manda, se borra: el código no se queda a la vista.
            if (vale) campo.Clear();
            Decir(vale ? T.Permiso_CodigoEnviado : T.Permiso_CodigoNoVale, mal: !vale);
            if (!vale) campo.Focus();
        }
        mandar.Click += (_, _) => Enviar();
        campo.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Enviar();
        };
        Fila.SetEstirar(campo, true);
        Fila.SetEncoger(campo, true);
        var deCodigo = new Fila { Children = { campo, mandar } };
        deCodigo.ConMedida(Fila.HuecoProperty, "espaciado-4");
        deCodigo.Margen(null, "espaciado-2", null, null, negativo: true);
        Caja.Children.Add(deCodigo);
        Caja.Children.Add(respuesta);
        (Codigo, DeLaEspera, Respuesta) = (campo, (enlace, mandar), respuesta);
    }

    private static Fila Aviso(string aviso)
    {
        var texto = Parrafo(aviso, "uso-ambar-texto");
        var alerta = new Fila { Children = { new GlifoPixel("atencion"), texto } };
        Fila.SetEncoger(texto, true);
        alerta.ConMedida(Fila.HuecoProperty, "indicador-hueco").Tinta("uso-ambar-texto");
        AutomationProperties.SetLiveSetting(texto, AutomationLiveSetting.Assertive);
        return alerta;
    }

    private async Task EsperarAsync()
    {
        if (_esperando || _acciones.IniciarSesionDeUso is not { } iniciar) return;
        _esperando = true;
        Estado = "espera";
        Pintar();
        if (Principal is { } foco) Enfocar(foco);
        var r = await iniciar(_id);
        _esperando = false;
        if (Cerrada) return;
        switch (r.Fin)
        {
            case FinDeInicio.Iniciada or FinDeInicio.Cancelado:
                Cerrar();
                break;
            case FinDeInicio.OtraCuenta:
                Estado = "otra";
                Pintar(T.Cuota_EntrasteConOtra);
                break;
            default:
                Estado = "fallo";
                Pintar(r.Texto ?? T.Cuota_InicioFallido);
                break;
        }
        if (!Cerrada && Principal is { } otro) Enfocar(otro);
    }
}
