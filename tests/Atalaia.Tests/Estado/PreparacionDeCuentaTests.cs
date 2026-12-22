using Atalaia.Estado;

namespace Atalaia.Tests.Estado;

/// <summary>Qué le falta a cada cuenta: el punto, el botón y lo que hace, en el mismo sitio para todas las vistas.</summary>
public sealed class PreparacionDeCuentaTests
{
    private static Cuenta Cuenta(AppDeCuenta app = AppDeCuenta.Claude) =>
        new() { Id = "x", Nombre = "Ana", Plan = "", App = app, Sala = "", Abrir = "", EstadoApp = EstadoApp.Abierta };

    private static ErrorDeUso Error(TipoErrorUso tipo) => new(tipo, "texto", "motivo");

    private static void Es(Cuenta c, PasoDeCuenta paso, AccionDeCuenta accion, string? boton, string? glifo)
    {
        var p = c.Preparacion;
        Assert.Equal((paso, accion, boton, glifo), (p.Paso, p.Accion, p.Boton, p.Glifo));
        Assert.NotEqual("", p.Texto);
    }

    [Fact]
    public void Claude_avanza_paso_a_paso()
    {
        var c = Cuenta() with { SinEstrenar = true };
        Es(c, PasoDeCuenta.SinEstrenar, AccionDeCuenta.AbrirApp, "Abrir Claude", null);
        // Recién abierto, sin cuenta todavía: ni Claude Code ni el permiso importan aún.
        c = c with { SinEstrenar = false, SinEntrar = true, Error = Error(TipoErrorUso.SinPrograma) };
        Es(c, PasoDeCuenta.SinEntrar, AccionDeCuenta.AbrirApp, "Abrir Claude", null);
        c = c with { SinEntrar = false };
        Es(c, PasoDeCuenta.SinCode, AccionDeCuenta.AbrirApp, "Abrir Claude", "atencion");
        c = c with { Error = Error(TipoErrorUso.SinSesion), SesionDeUso = SesionDeUso.Falta };
        Es(c, PasoDeCuenta.SinPermiso, AccionDeCuenta.DarPermiso, "Dar permiso", null);
        c = c with { Inicio = new InicioDePermiso(PuntoDelInicio.Esperando) };
        Es(c, PasoDeCuenta.Entrando, AccionDeCuenta.Cancelar, "Cancelar", null);
        c = c with { Inicio = null, Error = null, SesionDeUso = SesionDeUso.Iniciada, Leyendo = true };
        Es(c, PasoDeCuenta.Leyendo, AccionDeCuenta.Ninguna, null, null);
        c = c with { Leyendo = false, Uso = [new VentanaDeUso { Etiqueta = "5 h", Porcentaje = 3 }] };
        Es(c, PasoDeCuenta.Lista, AccionDeCuenta.Ninguna, null, "terminado");
        Assert.True(c.Preparacion.Acabada);
    }

    [Fact]
    public void Lo_que_sale_mal_dice_como_seguir()
    {
        var c = Cuenta() with { SesionDeUso = SesionDeUso.Iniciada };
        Es(c with { Inicio = new InicioDePermiso(PuntoDelInicio.OtraCuenta) }, PasoDeCuenta.OtraCuenta, AccionDeCuenta.DarPermiso, "Reintentar", "atencion");
        Es(c with { Inicio = new InicioDePermiso(PuntoDelInicio.Fallo, "sin respuesta") }, PasoDeCuenta.InicioFallido, AccionDeCuenta.DarPermiso, "Reintentar", "atencion");
        Es(c with { Error = Error(TipoErrorUso.OtraCuenta) }, PasoDeCuenta.OtraCuenta, AccionDeCuenta.DarPermiso, "Dar permiso", "atencion");
        Es(c with { Error = Error(TipoErrorUso.Caducado) }, PasoDeCuenta.Caducado, AccionDeCuenta.DarPermiso, "Renovar", "atencion");
        Es(c with { Error = Error(TipoErrorUso.PlanSinUso) }, PasoDeCuenta.PlanSinUso, AccionDeCuenta.Ninguna, null, null);
        Es(c with { Error = Error(TipoErrorUso.NoDisponible) with { SinRed = true } }, PasoDeCuenta.SinConexion, AccionDeCuenta.Releer, "Reintentar", "atencion");
        // La causa, a la vista; el detalle técnico se queda en el motivo.
        var raro = c with { Error = Error(TipoErrorUso.NoDisponible) with { Causa = "Claude Code no responde (exit 1)" } };
        Es(raro, PasoDeCuenta.SinUso, AccionDeCuenta.Releer, "Reintentar", "atencion");
        Assert.Equal("Uso no disponible: Claude Code no responde", raro.Preparacion.Texto);
    }

    [Fact]
    public void Un_dato_viejo_es_un_dato() =>
        Assert.True((Cuenta() with { Uso = [new VentanaDeUso { Etiqueta = "5 h" }], Error = Error(TipoErrorUso.Desactualizado) }).Preparacion.Acabada);

    [Fact]
    public void Con_el_permiso_ya_dado_no_hace_falta_entrar_en_Claude() =>
        Assert.NotEqual(PasoDeCuenta.SinEntrar, (Cuenta() with { SinEntrar = true, SesionDeUso = SesionDeUso.Iniciada }).Preparacion.Paso);

    [Fact]
    public void Antigravity_no_pide_permiso_usa_su_sesion()
    {
        var c = Cuenta(AppDeCuenta.Antigravity);
        Es(c with { Error = Error(TipoErrorUso.SinPrograma) }, PasoDeCuenta.SinCode, AccionDeCuenta.DescargarAntigravity, "Descargar", "atencion");
        Es(c with { Error = Error(TipoErrorUso.SinSesion) }, PasoDeCuenta.SinEntrar, AccionDeCuenta.AbrirApp, "Abrir Antigravity", null);
        // Sin ventanas pero con su nota ya está leído.
        Assert.Equal(PasoDeCuenta.Lista, (c with { NotaUso = "sin usar" }).Preparacion.Paso);
    }

    [Theory]
    [InlineData(InstalacionDeClaude.No, PasoDeCuenta.NoInstalada)]
    [InlineData(InstalacionDeClaude.Clasica, PasoDeCuenta.ClaudeAntiguo)]
    [InlineData(InstalacionDeClaude.Actual, null)]
    public void Lo_que_falta_de_Claude_en_el_equipo(InstalacionDeClaude claude, PasoDeCuenta? paso)
    {
        var p = PreparacionDeCuenta.DeClaude(new AppsDelEquipo(claude, true, false));
        Assert.Equal((paso, paso is null ? null : AccionDeCuenta.DescargarClaude), (p?.Paso, p?.Accion));
        Assert.Null(PreparacionDeCuenta.DeClaude(null));
    }

    private static AccionDeCuenta[] Botones(InstalacionDeClaude claude, bool antigravity = false, bool gemini = false) =>
        [.. EquipoSinCuentas.De(false, new AppsDelEquipo(claude, antigravity, gemini))!.Botones.Select(b => b.Accion)];

    [Fact]
    public void Un_equipo_sin_cuentas_dice_que_hacer_segun_lo_que_haya()
    {
        Assert.Null(EquipoSinCuentas.De(true, new AppsDelEquipo(InstalacionDeClaude.No, false, false)));
        Assert.Empty(EquipoSinCuentas.De(false, null)!.Botones);
        Assert.Equal([AccionDeCuenta.DescargarClaude, AccionDeCuenta.DescargarAntigravity, AccionDeCuenta.VolverABuscar], Botones(InstalacionDeClaude.No));
        Assert.Equal(AccionDeCuenta.AbrirGemini, Botones(InstalacionDeClaude.No, gemini: true)[0]);
        Assert.Equal([AccionDeCuenta.DescargarClaude, AccionDeCuenta.VolverABuscar], Botones(InstalacionDeClaude.Clasica));
        // Con una app de las que dan cuentas, si no se ve ninguna es que están ocultas.
        Assert.Equal([AccionDeCuenta.AbrirAjustes], Botones(InstalacionDeClaude.Actual));
        Assert.Equal([AccionDeCuenta.AbrirAjustes], Botones(InstalacionDeClaude.No, antigravity: true));
        // Dos iguales no rehacen la tarjeta.
        Assert.Equal(EquipoSinCuentas.De(false, new AppsDelEquipo(InstalacionDeClaude.No, false, false)), EquipoSinCuentas.De(false, new AppsDelEquipo(InstalacionDeClaude.No, false, false)));
    }
}
