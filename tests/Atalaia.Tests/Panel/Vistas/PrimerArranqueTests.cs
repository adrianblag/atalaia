using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Atalaia.Ajustes;
using Atalaia.Estado;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Atalaia.Tests.Motor;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>
/// Lo que ve una persona que estrena Atalaia: el panel sin cuentas, los primeros pasos, el permiso para leer el uso, otra
/// cuenta de Claude y lo que no se ha podido abrir.
/// </summary>
[Collection(ColeccionDelMotor.Nombre)]
public class PrimerArranqueTests
{
    private static readonly AppsDelEquipo Nada = new(InstalacionDeClaude.No, false, false);
    private static readonly AppsDelEquipo ConClaude = new(InstalacionDeClaude.Actual, false, false);

    private static Cuenta Claude(string id = "claude", string nombre = "Claude") => new()
    {
        Id = id, Nombre = nombre, Plan = "", App = AppDeCuenta.Claude, Sala = "estudio", Abrir = "Abrir Claude", EstadoApp = EstadoApp.Abierta,
        Error = new ErrorDeUso(TipoErrorUso.SinSesion, "Falta tu permiso", "Hace falta."), SesionDeUso = SesionDeUso.Falta,
    };

    private static Cuenta Lista(Cuenta c) => c with { Error = null, SesionDeUso = SesionDeUso.Iniciada, Uso = [new VentanaDeUso { Etiqueta = "5 h", Porcentaje = 7 }] };

    // ───── Sin cuentas ─────

    [Fact]
    public void SinNadaInstalado_ElPanelOfreceDescargarYVolverABuscar_YSeQuitaSolo() => HiloSta.Ejecutar(() =>
    {
        var hecho = new List<string>();
        using var p = new PanelDePrueba(new AccionesDelPanel { Descargar = a => hecho.Add("descargar " + a), VolverABuscar = () => hecho.Add("buscar"), AbrirCuenta = _ => { } }, [], Nada);
        p.Mostrar();
        Assert.Contains("No encuentro Claude ni Antigravity", p.Textos());
        // Con el teclado se llega a los tres.
        var teclado = p.Vista.FilasDeTeclado().SelectMany(f => f).ToList();
        Assert.All(p.Vista.Avisos.SinCuentas.Botones, b => Assert.Contains(b, teclado));
        Assert.True(p.Vista.Avisos.SinCuentas.Botones[0].IsKeyboardFocused);
        p.Pulsar("Descargar Claude");
        p.Pulsar("Descargar Antigravity");
        p.Pulsar("Volver a buscar");
        Assert.Equal(["descargar Claude", "descargar Antigravity", "buscar"], hecho);

        // Aparece Claude: la tarjeta de sin cuentas deja su sitio a la de la cuenta.
        p.Poner(Claude() with { SinEstrenar = true, Error = null, SesionDeUso = SesionDeUso.Falta });
        Assert.DoesNotContain("No encuentro Claude ni Antigravity", p.Textos());
        Assert.Contains("Aún no lo has abierto", p.Textos());
        Assert.True(p.HayBoton("Abrir Claude"));
    });

    [Fact]
    public void SoloConGemini_SeAbreYSeDiceQueNoCuenta() => HiloSta.Ejecutar(() =>
    {
        var abierto = 0;
        using var p = new PanelDePrueba(new AccionesDelPanel { AbrirGemini = () => abierto++, Descargar = _ => { } }, [], Nada with { Gemini = true });
        p.Pulsar("Abrir Gemini");
        Assert.Equal(1, abierto);
        Assert.True(p.HayBoton("Descargar Claude"));
    });

    // ───── Primeros pasos ─────

    [Fact]
    public void PrimerosPasos_SiElPanelSeOcultaSiguenDondeEstaban_YSoloQuedanVistosAlAcabar() => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel(), [Claude()], ConClaude, primerosPasos: false);
        p.Mostrar();
        Assert.True(p.Vista.PrimerosPasosAbiertos);
        p.Pulsar("Siguiente");
        Assert.Equal("Tus cuentas", p.Vista.PrimerosPasos!.TituloDelPaso);

        p.Ocultar();
        Assert.False(p.Almacen.Actuales.General.PrimerosPasos);
        Assert.True(p.Vista.PrimerosPasosAMedias);
        p.Mostrar();
        Assert.True(p.Vista.PrimerosPasosAbiertos);
        Assert.Equal("Tus cuentas", p.Vista.PrimerosPasos.TituloDelPaso);

        p.Escape();
        Assert.False(p.Vista.PrimerosPasosAbiertos);
        Assert.True(p.Almacen.Actuales.General.PrimerosPasos);
        p.Ocultar();
        p.Mostrar();
        Assert.False(p.Vista.PrimerosPasosAbiertos);
    });

    [Theory]
    [InlineData("Saltar")]
    [InlineData("Listo")]
    public void PrimerosPasos_ConSaltarOListoQuedanVistos(string boton) => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel(), [Claude()], ConClaude, primerosPasos: false);
        p.Mostrar();
        if (boton == "Listo") p.Pulsar("Siguiente");
        p.Pulsar(boton);
        Assert.False(p.Vista.PrimerosPasosAbiertos);
        Assert.True(p.Almacen.Actuales.General.PrimerosPasos);
    });

    [Fact]
    public void PrimerosPasos_QuienYaLosVioNoLosVuelveAVer() => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel(), [Claude()], ConClaude, primerosPasos: true);
        p.Mostrar();
        Assert.False(p.Vista.PrimerosPasosAbiertos);
    });

    [Fact]
    public void PrimerosPasos_ElNombreSeCambiaEnLaFila() => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel(), [Claude(), Claude("claude:dos", "Claude dos")], ConClaude, primerosPasos: false);
        p.Mostrar();
        p.Pulsar("Siguiente");
        var campos = AyudasDeVistas.Descendientes<CampoPixel>(p.Vista).Where(AyudasDeVistas.SeVe).ToList();
        Assert.Equal(["Claude", "Claude dos"], campos.Select(c => c.Text));
        Assert.Equal("Nombre de Claude", AutomationProperties.GetName(campos[0]));

        // Intro guarda.
        campos[0].Focus();
        campos[0].Text = "Personal";
        Tecla(campos[0], Key.Enter);
        Assert.Equal("Personal", p.Almacen.Actuales.De("claude")?.Nombre);

        // Salir del campo también; vacío, se queda el de antes.
        campos[1].Focus();
        campos[1].Text = "Trabajo";
        campos[0].Focus();
        p.Asentar();
        Assert.Equal("Trabajo", p.Almacen.Actuales.De("claude:dos")?.Nombre);
        campos[0].Text = "  ";
        campos[1].Focus();
        p.Asentar();
        Assert.Equal(("Personal", "Personal"), (p.Almacen.Actuales.De("claude")?.Nombre, campos[0].Text));

        // Llega un cambio de estado mientras se escribe: ni se pierde lo escrito ni el foco.
        campos[1].Text = "A medio escr";
        p.Poner(Lista(Claude()), Claude("claude:dos", "Claude dos"));
        Assert.True(campos[1].IsKeyboardFocused);
        Assert.Equal("A medio escr", campos[1].Text);
        Assert.Contains("Todo listo", p.Textos());
    });

    [Fact]
    public void PrimerosPasos_ConElAtajoOcupadoSeEligeOtro_YAlVolverSiguen() => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel(), [Claude()], ConClaude, e => e.AtajoOcupado = true, primerosPasos: false);
        p.Mostrar();
        Assert.Contains("Lo usa otra app", p.Textos());
        p.Pulsar("Elegir otro");
        Assert.True(p.Vista.AjustesAbiertos);
        p.Escape();   // deja de grabar
        if (p.Vista.AjustesAbiertos) p.Escape();
        Assert.True(p.Vista.PrimerosPasosAbiertos);
        Assert.False(p.Almacen.Actuales.General.PrimerosPasos);
        p.Entorno.AtajoOcupado = false;
        p.Asentar();
        Assert.DoesNotContain("Lo usa otra app", p.Textos());
    });

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(null, true)]   // aún no se sabe: se enseña cómo sacarlo
    public void PrimerosPasos_ElIconoEnLaFlecha(bool? aLaVista, bool seEnsena) => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel { WidgetALaVista = () => aLaVista, PonerWidgetALaVista = () => false }, [Claude()], ConClaude, primerosPasos: false);
        p.Mostrar();
        Assert.Equal(seEnsena, p.HayBoton("Dejarlo a la vista"));
        if (!seEnsena) return;
        const string no = "Windows no ha dejado ponerlo. Arrástralo tú desde la flecha ^.";
        Assert.DoesNotContain(no, p.Textos());
        p.Pulsar("Dejarlo a la vista");
        Assert.Contains(no, p.Textos());
    });

    [Fact]
    public void PrimerosPasos_ElArranqueBloqueadoSeDice() => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel(), [Claude()], ConClaude, e => (e.ArrancarConWindowsDisponible, e.ArranqueBloqueado) = (true, true), primerosPasos: false);
        p.Almacen.Cambiar(a => a with { General = a.General with { ArrancarConWindows = false } });
        p.Mostrar();
        p.Pulsar("Siguiente");
        p.Pulsar("Siguiente");
        Assert.Equal("Siempre de guardia", p.Vista.PrimerosPasos!.TituloDelPaso);
        Assert.Contains(Atalaia.Idioma.T.Ajustes_ArranqueBloqueado, p.Textos());
    });

    [Fact]
    public void PrimerosPasos_SinCuentasEsLaMismaTarjeta() => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel { Descargar = _ => { }, VolverABuscar = () => { }, IniciarSesionDeUso = _ => null! }, [], Nada, primerosPasos: false);
        p.Mostrar();
        p.Pulsar("Siguiente");
        Assert.Contains("No encuentro Claude ni Antigravity", p.Textos());
        p.Poner(Claude());
        Assert.DoesNotContain("No encuentro Claude ni Antigravity", p.Textos());
        Assert.True(p.HayBoton("Dar permiso"));
    });

    // ───── El permiso ─────

    [Fact]
    public void Permiso_AntesDePrometerElNavegadorDiceLoQueFalta() => HiloSta.Ejecutar(() =>
    {
        var abiertas = new List<string>();
        var iniciadas = 0;
        var acciones = new AccionesDelPanel { AbrirCuenta = c => abiertas.Add(c.Id), IniciarSesionDeUso = _ => { iniciadas++; return Task.FromResult(new InicioDeSesionDeUso(FinDeInicio.Iniciada)); } };
        using var p = new PanelDePrueba(acciones, [Claude() with { SinEntrar = true }], ConClaude);
        p.Vista.AbrirInicioDeSesion("claude", p.Vista.Engranaje);
        p.Asentar();
        var caja = p.Vista.CajaDeInicio!;
        Assert.Equal("falta", caja.Estado);
        Assert.False(p.HayBoton("Abrir el navegador", caja));
        p.Pulsar("Abrir Claude", caja);
        Assert.Equal(["claude"], abiertas);
        Assert.Equal(0, iniciadas);

        // Ha entrado: la misma caja ofrece ya el navegador.
        p.Poner(Claude());
        Assert.Equal("inicio", caja.Estado);
        p.Pulsar("Abrir el navegador", caja);
        Assert.Equal((1, 0), (iniciadas, p.Capas));
    });

    [Fact]
    public void Permiso_DiceConQueCuentaYEsperaConElEnlaceYElCodigo() => HiloSta.Ejecutar(() =>
    {
        var fin = new TaskCompletionSource<InicioDeSesionDeUso>();
        var copia = CopiaDeEnlace.AunNo;
        var codigos = new List<string>();
        var acciones = new AccionesDelPanel
        {
            IniciarSesionDeUso = _ => fin.Task, CorreoDeLaCuenta = _ => "ana@example.com", CopiarEnlaceDelInicio = _ => copia,
            EnviarCodigoDelInicio = (_, c) => { codigos.Add(c); return c.Length > 3; },
        };
        using var p = new PanelDePrueba(acciones, [Claude()], ConClaude);
        p.Pulsar("Dar permiso");
        var caja = p.Vista.CajaDeInicio!;
        Assert.Equal("inicio", caja.Estado);
        Assert.Contains(p.Textos(caja), t => t.Contains("Entra con ana@example.com.", StringComparison.Ordinal));
        p.Pulsar("Abrir el navegador", caja);
        Assert.Equal("espera", caja.Estado);
        Assert.Contains("Esperando a que entres en el navegador…", p.Textos(caja));

        p.Pulsar("Copiar el enlace", caja);
        Assert.Equal("El enlace aún no está listo. Prueba en unos segundos.", caja.Respuesta!.Text);
        copia = CopiaDeEnlace.Copiado;
        p.Pulsar("Copiar el enlace", caja);
        Assert.Equal("Enlace copiado: pégalo en el navegador.", caja.Respuesta.Text);

        caja.Codigo!.Text = "no";
        p.Pulsar("Enviar", caja);
        Assert.Equal(("no", "Eso no parece el código. Cópialo entero de la página."), (caja.Codigo.Text, caja.Respuesta.Text));
        caja.Codigo.Text = "codigo#de-ejemplo";
        Tecla(caja.Codigo, Key.Enter);
        // Una vez mandado no se queda a la vista.
        Assert.Equal("", caja.Codigo.Text);
        Assert.Equal(["no", "codigo#de-ejemplo"], codigos);

        fin.SetResult(new InicioDeSesionDeUso(FinDeInicio.Iniciada));
        HiloSta.Bombear(() => p.Capas == 0, TimeSpan.FromSeconds(5));
        Assert.Equal(0, p.Capas);
    });

    [Fact]
    public void Permiso_SigueAunqueSeCierreElPanel_YLaTarjetaLoDiceYLoCancela() => HiloSta.Ejecutar(() =>
    {
        var fin = new TaskCompletionSource<InicioDeSesionDeUso>();
        var canceladas = new List<string>();
        var acciones = new AccionesDelPanel { IniciarSesionDeUso = _ => fin.Task, CancelarInicio = id => { canceladas.Add(id); fin.TrySetResult(new InicioDeSesionDeUso(FinDeInicio.Cancelado)); } };
        using var p = new PanelDePrueba(acciones, [Claude()], ConClaude);
        p.Pulsar("Dar permiso");
        p.Pulsar("Abrir el navegador");
        p.Ocultar();
        Assert.Empty(canceladas);

        var esperando = Claude() with { Inicio = new InicioDePermiso(PuntoDelInicio.Esperando) };
        p.Poner(esperando);
        p.Mostrar();
        Assert.Contains("Esperando a que entres en el navegador…", p.Textos());
        // La caja, abierta otra vez, se une a esa espera.
        p.Vista.AbrirInicioDeSesion("claude", p.Vista.Engranaje);
        p.Asentar();
        Assert.Equal("espera", p.Vista.CajaDeInicio!.Estado);
        p.Escape();
        Assert.Empty(canceladas);
        p.Pulsar("Cancelar");
        Assert.Equal(["claude"], canceladas);
    });

    [Fact]
    public void Permiso_ElFalloSeVeEnLaTarjetaYReintentarEmpiezaYa() => HiloSta.Ejecutar(() =>
    {
        var veces = 0;
        var fines = new Queue<InicioDeSesionDeUso>([new(FinDeInicio.Fallo, "No ha contestado nadie."), new(FinDeInicio.OtraCuenta)]);
        var acciones = new AccionesDelPanel { IniciarSesionDeUso = _ => { veces++; return Task.FromResult(fines.Dequeue()); } };
        using var p = new PanelDePrueba(acciones, [Claude() with { Inicio = new InicioDePermiso(PuntoDelInicio.Fallo, "No ha contestado nadie.") }], ConClaude);
        p.Pulsar("Reintentar");
        var caja = p.Vista.CajaDeInicio!;
        Assert.Equal((1, "fallo"), (veces, caja.Estado));
        Assert.Contains("No ha contestado nadie.", p.Textos(caja));
        p.Pulsar("Reintentar", caja);
        Assert.Equal((2, "otra"), (veces, caja.Estado));
    });

    [Fact]
    public void Permiso_CaducadoSeRenuevaYDicePorQue() => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel { IniciarSesionDeUso = _ => new TaskCompletionSource<InicioDeSesionDeUso>().Task },
            [Claude() with { Error = new ErrorDeUso(TipoErrorUso.Caducado, Atalaia.Idioma.T.Cuota_Caducado, Atalaia.Idioma.T.Cuota_CaducadoMotivo), SesionDeUso = SesionDeUso.Iniciada }], ConClaude);
        Assert.Contains(p.Textos(), t => t.Contains("ha caducado", StringComparison.Ordinal) && t.Contains("cada mes", StringComparison.Ordinal));
        p.Pulsar("Renovar");
        Assert.Equal("inicio", p.Vista.CajaDeInicio!.Estado);
    });

    [Fact]
    public void Permiso_DesdeLaAldeaSaleBajoSuTarjeta() => HiloSta.Ejecutar(() =>
    {
        using var p = new PanelDePrueba(new AccionesDelPanel { IniciarSesionDeUso = _ => new TaskCompletionSource<InicioDeSesionDeUso>().Task }, [Lista(Claude()), Claude("claude:dos", "Trabajo")], ConClaude);
        p.Mostrar();
        p.Vista.DarPermiso("claude:dos");
        p.Asentar();
        Assert.Equal(1, p.Capas);
        Assert.Contains("Trabajo", p.Textos(p.Vista.CajaDeInicio!));
    });

    // ───── La tarjeta ─────

    [Fact]
    public void Tarjeta_ElUsoQueNoSeLeeDiceLaCausaYSeReintenta() => HiloSta.Ejecutar(() =>
    {
        var leidas = new List<string>();
        var c = Claude() with { Error = new ErrorDeUso(TipoErrorUso.NoDisponible, "x", "y") { SinRed = true }, SesionDeUso = SesionDeUso.Iniciada };
        using var p = new PanelDePrueba(new AccionesDelPanel { Releer = leidas.Add }, [c], ConClaude);
        Assert.Contains("Uso no disponible: sin conexión", p.Textos());
        p.Pulsar("Reintentar");
        Assert.Equal(["claude"], leidas);
        // Un plan sin uso no se arregla reintentando.
        p.Poner(c with { Error = new ErrorDeUso(TipoErrorUso.PlanSinUso, "x", "y") });
        Assert.False(p.HayBoton("Reintentar"));
    });

    // ───── Lo que no se abre ─────

    [Fact]
    public void Fallo_AlAbrirSeAvisaYSeReintenta_YAlgoVaMalSoloConSuAccion() => HiloSta.Ejecutar(() =>
    {
        var otra = 0;
        var fallo = new FalloDeApertura("No se ha podido abrir Claude", "0x80070002", () => otra++);
        using (var p = new PanelDePrueba(new AccionesDelPanel(), [Claude()], ConClaude))
        {
            p.Vista.Avisar(fallo);
            p.Asentar();
            Assert.Contains("No se ha podido abrir Claude", p.Textos());
            Assert.False(p.HayBoton("Algo va mal"));
            p.Pulsar("Reintentar");
            Assert.Equal(1, otra);
            Assert.Null(p.Vista.Avisos.Fallo.Fallo);
        }
        string? contado = null;
        using (var p = new PanelDePrueba(new AccionesDelPanel { AlgoVaMal = t => contado = t }, [Claude()], ConClaude))
        {
            p.Vista.Avisar(fallo);
            p.Asentar();
            Assert.All(p.Vista.Avisos.Fallo.Botones, b => Assert.Contains(b, p.Vista.FilasDeTeclado().SelectMany(f => f)));
            p.Pulsar("Algo va mal");
            Assert.Contains("No se ha podido abrir Claude", contado, StringComparison.Ordinal);
            Assert.Contains("0x80070002", contado, StringComparison.Ordinal);
        }
    });

    // ───── Otra cuenta ─────

    [Fact]
    public void OtraCuenta_PideElNombreYSiClaudeNoSeAbreSoloReintentaAbrirlo() => HiloSta.Ejecutar(() =>
    {
        var creadas = new List<string>();
        var abiertas = 0;
        Task<CuentaAnadida> Abrir()
        {
            abiertas++;
            return Task.FromResult(new CuentaAnadida());
        }
        using var p = new PanelDePrueba(new AccionesDelPanel { AnadirCuenta = n => { creadas.Add(n); return Task.FromResult(new CuentaAnadida("Claude no se ha abierto.", Abrir)); } }, [Claude()], ConClaude);
        p.Vista.AbrirCuentaNueva(p.Vista.Engranaje);
        p.Asentar();
        var caja = p.Vista.CajaDeCuentaNueva!;
        Assert.True(caja.Campo.IsKeyboardFocused);
        p.Pulsar("Crear y abrir Claude", caja);
        Assert.Empty(creadas);
        Assert.Contains("Ponle un nombre, para distinguirla.", p.Textos(caja));

        caja.Campo.Text = " Trabajo ";
        Tecla(caja.Campo, Key.Enter);
        p.Asentar();
        Assert.Equal(["Trabajo"], creadas);
        Assert.Contains("Claude no se ha abierto.", p.Textos(caja));
        p.Pulsar("Reintentar", caja);
        Assert.Equal((1, 1, 0), (creadas.Count, abiertas, p.Capas));
    });

    [Fact]
    public void OtraCuenta_NoSeOfreceSinClaude() => HiloSta.Ejecutar(() =>
    {
        var google = Claude("google", "Antigravity") with { App = AppDeCuenta.Antigravity, Error = null };
        using var p = new PanelDePrueba(new AccionesDelPanel { AnadirCuenta = _ => null!, Descargar = _ => { } }, [google], Nada with { Antigravity = true }, primerosPasos: false);
        p.Mostrar();
        p.Pulsar("Siguiente");
        Assert.False(p.HayBoton("Añadir otra"));
        Assert.Contains("No está en este equipo", p.Textos());
        p.Escape();
        p.Vista.AbrirAjustes();
        p.Asentar();
        Assert.DoesNotContain("Añadir cuenta de Claude…", p.Textos());
        Assert.True(p.HayBoton("Descargar"));
    });

    // ───── Ajustes ─────

    [Fact]
    public void Ajustes_ElPermisoSePuedeRetirarAunqueFalleLaLectura() => HiloSta.Ejecutar(() =>
    {
        var retiradas = new List<string>();
        var acciones = new AccionesDelPanel { CerrarSesionDeUso = retiradas.Add, IniciarSesionDeUso = _ => null!, Releer = _ => { } };
        var c = Claude() with { SesionDeUso = SesionDeUso.Iniciada };
        foreach (var tipo in new[] { TipoErrorUso.NoDisponible, TipoErrorUso.Caducado, TipoErrorUso.OtraCuenta, TipoErrorUso.PlanSinUso })
        {
            using var p = new PanelDePrueba(acciones, [c with { Error = new ErrorDeUso(tipo, "x", "y") }], ConClaude);
            p.Vista.AbrirAjustes("claude");
            p.Asentar();
            p.Pulsar("Retirar");
        }
        Assert.Equal(4, retiradas.Count);
    });

    private static void Tecla(UIElement e, Key tecla) =>
        e.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(e)!, 0, tecla) { RoutedEvent = Keyboard.KeyDownEvent });
}
