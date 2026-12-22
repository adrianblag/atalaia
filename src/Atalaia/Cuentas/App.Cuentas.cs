using System.Collections.Immutable;
using Atalaia.Abrir;
using Atalaia.Ajustes;
using Atalaia.Comun;
using Atalaia.Cuentas;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas;

namespace Atalaia;

// Cuentas: los ajustes guardados, la fuente de estado real (o la de demo.json) y el abridor de apps.
public partial class App
{
    /// <summary>
    /// Los ajustes guardados (<c>%LOCALAPPDATA%\Atalaia\ajustes.json</c>). Avisa de los cambios en el hilo de la
    /// interfaz. Con <c>--demo</c>, en memoria: lo general sale de lo guardado y las cuentas empiezan sin ajustes (los
    /// ids de demo.json podrían coincidir con los reales); se puede tocar todo y no se escribe nada. Está desde
    /// <see cref="IniciarAjustes"/>, lo primero del arranque.
    /// </summary>
    public AlmacenDeAjustes AlmacenDeAjustes { get; private set; } = null!;

    /// <summary>
    /// Abre la app de una cuenta o Gemini (<see cref="AbridorDeApps.AbrirCuentaAsync"/>). Cuando se ha abierto avisa
    /// con <see cref="AbridorDeApps.Abierta"/>, en el hilo de la interfaz: ahí se oculta el panel. Con <c>--demo</c> las
    /// cuentas son de mentira y no abre nada (lo apunta en el registro).
    /// </summary>
    public AbridorDeApps AbridorDeApps { get; private set; } = null!;

    /// <summary>
    /// La fuente real (null con <c>--demo</c>). El panel le dice si está a la vista (<see cref="FuenteDeCuentas.PanelVisible"/>:
    /// sondea cada 2 s en vez de cada 10 s); Ajustes › Cuentas lee <see cref="FuenteDeCuentas.Fichas"/>, también las ocultas.
    /// </summary>
    public FuenteDeCuentas? FuenteDeCuentas { get; private set; }

    /// <summary>La fuente de <c>--demo</c> con los ajustes aplicados (null sin <c>--demo</c>).</summary>
    public CuentasDeDemo? CuentasDeDemo { get; private set; }

    /// <summary>Cierra del todo la app de una cuenta de Claude (como al cerrar la sesión de Windows). Null con <c>--demo</c>.</summary>
    public CerradorDeApps? CerradorDeApps { get; private set; }

    private RutasDeClaude _rutas = null!;

    private void IniciarAjustes(SynchronizationContext hiloInterfaz)
    {
        AlmacenDeAjustes = Demo is null
            ? new AlmacenDeAjustes(AlmacenDeAjustes.RutaPorDefecto, hiloInterfaz)
            : new AlmacenDeAjustes(null, hiloInterfaz, AlmacenDeAjustes.Leer(AlmacenDeAjustes.RutaPorDefecto) with { PorCuenta = [] });
    }

    private void IniciarCuentas(SynchronizationContext hiloInterfaz)
    {
        var rutas = _rutas = RutasDeClaude.DelUsuario;
        string? Gemini() => DescubridorDeCuentas.RutaDeGemini(rutas.CarpetaLocal);

        if (Demo is not null)
        {
            CuentasDeDemo = new CuentasDeDemo(new FuenteDemo(Demo, hiloInterfaz, cuentas: Opciones.CuentasDeDemo), AlmacenDeAjustes, hiloInterfaz);
            FuenteDeEstado = CuentasDeDemo;
            AbridorDeApps = new AbridorDeApps(_ => null, rutas.Alias, Gemini, hiloInterfaz);
            return;
        }

        try
        {
            var real = new FuenteDeCuentas(hiloInterfaz, AlmacenDeAjustes, Contrato.HabitacionesDe, rutas);
            AbridorDeApps = new AbridorDeApps(real.Destino, rutas.Alias, Gemini, hiloInterfaz);
            // Tras abrir una app, unos sondeos seguidos para que el panel y el icono vean el cambio enseguida.
            AbridorDeApps.Abierta += (_, _) => real.SondearPronto();
            CerradorDeApps = new CerradorDeApps(new ProcesosDeWindows());
            if (Opciones.Inicio) real.PrimeraFoto += (_, fichas) => AbrirConWindows(fichas);
            // Con las cuentas ya puestas: si no, al llegar moverían la fila.
            if (Opciones.TrasIdioma is not null) real.PrimeraFoto += (_, _) => EnsenarIdioma();
            real.Iniciar();
            FuenteDeCuentas = real;
            FuenteDeEstado = real;
        }
        catch (Exception ex)
        {
            // Sin fuente real la app sigue (con el panel vacío) y el fallo queda en el registro.
            Registro.Error("Cuentas", "No se ha podido crear la fuente de estado", ex);
            FuenteDeEstado = new FuenteFija(Instantanea.Vacia, hiloInterfaz);
            AbridorDeApps ??= new AbridorDeApps(_ => null, rutas.Alias, Gemini, hiloInterfaz);
        }
    }

    /// <summary>
    /// <c>--inicio</c>: abre las cuentas marcadas «Abrir con Windows» que estén cerradas, una tras otra y con un respiro
    /// entre ellas (cada Claude arranca siete procesos): Claude oculta (<c>--startup</c>), Antigravity como siempre.
    /// </summary>
    private async void AbrirConWindows(ImmutableArray<FichaDeCuenta> fichas)
    {
        var marcadas = fichas.Where(f => f.ConWindows && f.EstadoApp == EstadoApp.Cerrada).ToList();
        Registro.Info("Cuentas", $"Arranque con Windows: {marcadas.Count} cuentas que abrir");
        foreach (var f in marcadas)
        {
            try
            {
                var r = await (f.App == AppDeCuenta.Claude ? AbridorDeApps.AbrirEnSegundoPlanoAsync(f.Id) : AbridorDeApps.AbrirCuentaAsync(f.Id));
                Registro.Info("Cuentas", $"Arranque con Windows: {f.Id} → {r}");
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
            catch (Exception ex)
            {
                Registro.Error("Cuentas", $"Arranque con Windows: {f.Id} no se ha podido abrir", ex);
            }
        }
    }

    /// <summary>
    /// «Cerrar del todo» (la confirmación ya la ha pedido el panel si hacía falta): el proceso principal de su app recibe
    /// el fin de sesión de Windows y sale ordenada. Si no sale, queda en el registro.
    /// </summary>
    private async void CerrarDelTodo(Cuenta c)
    {
        if (CerradorDeApps is not { } cerrador || FuenteDeCuentas is not { } cuentas) return;
        try
        {
            if (cuentas.ProcesoPrincipal(c.Id) is not { } p)
            {
                Registro.Info("Abrir", $"{c.Id}: cerrar del todo, pero ya estaba cerrada");
                return;
            }
            await cerrador.CerrarAsync(c.Id, p.Pid, p.Inicio);
        }
        catch (Exception ex)
        {
            Registro.Error("Abrir", $"{c.Id}: no se ha podido cerrar del todo", ex);
        }
        finally
        {
            cuentas.SondearPronto();
        }
    }

    /// <summary>
    /// «Añadir una cuenta de Claude»: crea el perfil, le pone el nombre si no es el que saldría solo, abre Claude con él
    /// (para iniciar sesión) y la busca ya para que salga en el panel. Dice qué ha fallado: si solo ha sido abrir Claude, se
    /// puede repetir sin crear otra.
    /// </summary>
    private async Task<CuentaAnadida> AnadirCuentaAsync(string nombre)
    {
        if (FuenteDeCuentas is not { } cuentas) return new CuentaAnadida(T.Cuentas_SinReales);
        string? carpeta;
        try
        {
            carpeta = CreadorDePerfiles.Crear(_rutas, nombre);
        }
        catch (Exception ex)
        {
            Registro.Error("Cuentas", "No se ha podido crear el perfil nuevo", ex);
            return new CuentaAnadida(Idiomas.Con(T.Cuentas_NoSeCrea, ex.GetType().Name));
        }
        if (carpeta is null) return new CuentaAnadida(T.Cuentas_NombreNoVale);
        var id = RutasDeClaude.IdDePerfil(carpeta);
        if (AjustesDeCuenta.NormalizarNombre("Claude · " + nombre) is { } elegido && elegido != DescubridorDeCuentas.NombreDePerfil(carpeta))
            AlmacenDeAjustes.Cambiar(a => a.Incluir([new AjustesDeCuenta(id)]).ConNombre(id, elegido));
        cuentas.BuscarYa();
        return await AbrirNuevaAsync();

        async Task<CuentaAnadida> AbrirNuevaAsync()
        {
            var r = await AbridorDeApps.AbrirPerfilNuevoAsync(id, _rutas.RutaParaAbrir(carpeta));
            return r.Hecho ? new CuentaAnadida() : new CuentaAnadida(Idiomas.Con(T.Nueva_NoSeAbre, r.Motivo ?? T.Abrir_NoArranca), AbrirNuevaAsync);
        }
    }

    /// <summary>Para los sondeos de cuentas y procesos (o la demo).</summary>
    private void PararCuentas() => FuenteDeEstado?.Dispose();

    /// <summary>Escribe lo que quede pendiente en ajustes.json (con <c>--demo</c>, nada).</summary>
    private void GuardarAjustes() => AlmacenDeAjustes?.Dispose();
}
