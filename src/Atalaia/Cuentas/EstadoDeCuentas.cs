using System.Collections.Immutable;
using Atalaia.Abrir;
using Atalaia.Ajustes;
using Atalaia.Conversaciones;
using Atalaia.Cuota;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Procesos;
using Atalaia.Sesiones;

namespace Atalaia.Cuentas;

/// <summary>
/// Una fila de Ajustes › Cuentas: cada cuenta descubierta, también las ocultas, en el orden del panel y con sus
/// ajustes ya aplicados. El panel enseña <see cref="Instantanea"/>; Ajustes, estas fichas.
/// </summary>
public sealed record FichaDeCuenta
{
    public required string Id { get; init; }

    public required AppDeCuenta App { get; init; }

    /// <summary>El nombre que se ve (el del usuario o el de por defecto).</summary>
    public required string Nombre { get; init; }

    public required string NombrePorDefecto { get; init; }

    /// <summary>La habitación que se ve: la elegida si es de su ocupante, si no la de por defecto.</summary>
    public required string Sala { get; init; }

    public required bool Oculta { get; init; }

    public required EstadoApp EstadoApp { get; init; }

    /// <summary>En qué punto está la cuenta y qué la hace avanzar: lo mismo que dice su tarjeta.</summary>
    public PreparacionDeCuenta Preparacion { get; init; } = PreparacionDeCuenta.Lista;

    /// <summary>El permiso para leer el uso: guardado, se puede retirar.</summary>
    public SesionDeUso SesionDeUso { get; init; }

    /// <summary>Antigravity: el complemento de sus conversaciones (la fila «Sesiones»).</summary>
    public EstadoDelComplemento Complemento { get; init; }

    /// <summary>
    /// Claude: «Seguir en segundo plano al cerrar» como se ve en Ajustes: lo pendiente si lo hay, si no lo del perfil
    /// (null si no se puede leer). Null en Antigravity.
    /// </summary>
    public bool? SegundoPlano { get; init; }

    /// <summary>Claude: hay un segundo plano pedido que se escribirá cuando se cierre su instancia.</summary>
    public bool SegundoPlanoPendiente { get; init; }

    /// <summary>Abrir con Windows (cuando Windows arranca Atalaia).</summary>
    public bool ConWindows { get; init; }
}

/// <summary>Las sesiones de cada cuenta (por id) y las de la fila «Terminal», en orden de entrada.</summary>
public sealed record SesionesRepartidas(ImmutableDictionary<string, ImmutableArray<Sesion>> PorCuenta, ImmutableArray<Sesion> Terminal)
{
    public static SesionesRepartidas Ninguna { get; } = new(ImmutableDictionary<string, ImmutableArray<Sesion>>.Empty, []);
}

/// <summary>
/// De lo descubierto, lo que hay en marcha y los ajustes, al estado del panel. Todo puro: la fuente lo llama en cada
/// sondeo y con cada cambio de ajustes, y las pruebas, con datos hechos a mano.
/// </summary>
public static class EstadoDeCuentas
{
    /// <summary>
    /// Cómo está la app de cada cuenta: abierta (con alguna ventana a la vista), en segundo plano (el proceso
    /// principal vive, sin ventanas) o cerrada (sin proceso). Claude, por perfil (<c>--user-data-dir</c>; sin él, el
    /// por defecto); Google, por Antigravity. Las cuentas que no salen aquí están cerradas.
    /// </summary>
    public static ImmutableDictionary<string, EstadoApp> EstadosDeApp(FotoDeProcesos foto, RutasDeClaude rutas)
    {
        var estados = ImmutableDictionary.CreateBuilder<string, EstadoApp>(StringComparer.Ordinal);
        foreach (var p in foto.Procesos)
        {
            var id = p.Tipo switch
            {
                TipoDeProceso.ClaudeApp => rutas.IdDeCarpetaDeDatos(p.DirectorioDeDatos),
                TipoDeProceso.Antigravity => "google",
                _ => null,
            };
            if (id is null) continue;
            var estado = p.ConVentana ? EstadoApp.Abierta : EstadoApp.SegundoPlano;
            // Si hay varios (el que pasa los argumentos a la instancia abierta vive un momento), manda el que tiene ventana.
            if (!estados.TryGetValue(id, out var antes) || antes == EstadoApp.SegundoPlano) estados[id] = estado;
        }
        return estados.ToImmutable();
    }

    /// <summary>El id de la fila «Terminal» (no es una cuenta: no tiene ajustes ni sale en Ajustes).</summary>
    public const string IdTerminal = "terminal";

    /// <summary>
    /// A qué cuenta va cada sesión (docs/como-funciona.md, «Claude»): la del perfil de su ejecutable
    /// (<c>…\Claude-Data\…\claude-code\…</c> o <c>…\ClaudeProfiles\&lt;nombre&gt;\claude-code\…</c>); la de Claude Code suelto
    /// (también el de npm, scoop o winget, esté donde esté), a la cuenta de Claude cuyo perfil es de la misma cuenta que su
    /// inicio de sesión (<c>.claude.json</c>) y, si no hay ninguna, a la fila «Terminal». Las de un perfil que no está entre
    /// las cuentas no van a ninguna parte: o se descubrirá enseguida, o la app corre con una carpeta que Atalaia no lleva. Las
    /// que no son de la app (sin <c>local_…</c>) corren en una terminal. Las conversaciones de Antigravity van a la cuenta de
    /// Google, después; las de <c>agy</c> corren en una terminal.
    /// </summary>
    public static SesionesRepartidas Repartir(FotoDeSesiones foto, ImmutableArray<CuentaDescubierta> descubiertas, RutasDeClaude rutas, FotoDeConversaciones? conversaciones = null)
    {
        var google = conversaciones is { Conversaciones.IsDefaultOrEmpty: false } ? descubiertas.FirstOrDefault(d => d.App == AppDeCuenta.Antigravity)?.Id : null;
        if (foto.Sesiones.IsDefaultOrEmpty && google is null) return SesionesRepartidas.Ninguna;
        var porCuenta = new Dictionary<string, ImmutableArray<Sesion>.Builder>(StringComparer.Ordinal);
        var terminal = ImmutableArray.CreateBuilder<Sesion>();
        foreach (var s in foto.Sesiones)
        {
            // Una carpeta «claude-code» no basta: npm y scoop también la llaman así.
            var carpeta = s.Ejecutable is null ? null : ClasificadorDeProcesos.CarpetaDeClaudeCode(s.Ejecutable);
            var perfil = carpeta is null ? null : rutas.IdDeCarpetaDeDatos(carpeta);
            if (perfil is null && carpeta is not null && s.IdDeApp is not null) continue;
            var id = perfil ?? (s.CuentaDelCli is { } uuid
                ? descubiertas.FirstOrDefault(d => d.App == AppDeCuenta.Claude && string.Equals(d.CuentaUuid, uuid, StringComparison.OrdinalIgnoreCase))?.Id
                : null);
            var sesion = new Sesion
            {
                Id = s.Clave,
                Titulo = s.Titulo,
                Estado = s.Estado,
                Desde = s.Desde,
                Pide = s.Pide,
                IdDeApp = s.IdDeApp,
                EnTerminal = s.IdDeApp is null,
                Pid = s.Pid,
                SinEstado = s.SinEstado,
                Carpeta = s.Carpeta,
                Empezo = s.Empezo,
            };
            if (id is not null && descubiertas.Any(d => d.Id == id))
            {
                if (!porCuenta.TryGetValue(id, out var lista)) porCuenta[id] = lista = ImmutableArray.CreateBuilder<Sesion>();
                lista.Add(sesion);
            }
            else if (perfil is null) terminal.Add(sesion);
        }
        if (google is not null)
        {
            if (!porCuenta.TryGetValue(google, out var lista)) porCuenta[google] = lista = ImmutableArray.CreateBuilder<Sesion>();
            foreach (var c in conversaciones!.Conversaciones)
            {
                lista.Add(new Sesion
                {
                    Id = c.Clave,
                    Titulo = c.Titulo,
                    Estado = c.Estado,
                    Desde = c.Desde,
                    EnTerminal = c.Origen == OrigenDeConversacion.Agy,
                    Pid = c.Pid > 0 ? c.Pid : null,
                });
            }
        }
        return new SesionesRepartidas(porCuenta.ToImmutableDictionary(p => p.Key, p => p.Value.ToImmutable(), StringComparer.Ordinal), terminal.ToImmutable());
    }

    /// <summary>
    /// Los ajustes que les faltan a las cuentas descubiertas, en orden de descubrimiento, cada una con su habitación por
    /// defecto ya elegida: la primera de su ocupante (en orden ordinal) que no tenga otra cuenta; si están todas, la
    /// primera. Así su sitio y su habitación quedan guardados aunque luego aparezcan otras.
    /// </summary>
    public static ImmutableArray<AjustesDeCuenta> AjustesQueFaltan(ImmutableArray<CuentaDescubierta> descubiertas, AjustesApp ajustes, Func<string, ImmutableArray<string>> habitacionesDe)
    {
        var usadas = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in descubiertas)
            if (ajustes.De(d.Id) is { } a) usadas.Add(SalaDe(d, a, habitacionesDe));

        var faltan = ImmutableArray.CreateBuilder<AjustesDeCuenta>();
        foreach (var d in descubiertas)
        {
            if (ajustes.De(d.Id) is not null) continue;
            var salas = habitacionesDe(d.App.Ocupante());
            var sala = salas.FirstOrDefault(s => !usadas.Contains(s)) ?? salas.FirstOrDefault();
            if (sala is not null) usadas.Add(sala);
            faltan.Add(new AjustesDeCuenta(d.Id) { Sala = sala });
        }
        return faltan.ToImmutable();
    }

    /// <summary>
    /// El estado del panel (las cuentas que no están ocultas) y las fichas de Ajustes (todas), en el orden de los
    /// ajustes; las que aún no tienen ajustes, al final, en orden de descubrimiento. Cada cuenta con sus sesiones y, si
    /// hay sesiones sueltas sin cuenta, la fila «Terminal» al final. Con su uso, si se sabe: las barras, el límite, el plan
    /// que dice el servicio («Claude Team»), la nota, el aviso y la sesión de uso. Las de Antigravity, con
    /// <paramref name="complemento"/>. Y las apps del equipo, para cuando no hay cuentas.
    /// </summary>
    public static (Instantanea Estado, ImmutableArray<FichaDeCuenta> Fichas) Construir(
        ImmutableArray<CuentaDescubierta> descubiertas, IReadOnlyDictionary<string, EstadoApp> estados, AjustesApp ajustes,
        Func<string, ImmutableArray<string>> habitacionesDe, SesionesRepartidas? sesiones = null, FotoDeUso? uso = null,
        EstadoDelComplemento complemento = EstadoDelComplemento.NoAplica, AppsDelEquipo? apps = null)
    {
        sesiones ??= SesionesRepartidas.Ninguna;
        uso ??= FotoDeUso.Vacia;
        var posicion = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < ajustes.PorCuenta.Length; i++) posicion.TryAdd(ajustes.PorCuenta[i].Id, i);
        var ordenadas = descubiertas
            .Select((d, i) => (d, Orden: posicion.TryGetValue(d.Id, out var p) ? p : ajustes.PorCuenta.Length + i))
            .OrderBy(x => x.Orden)
            .Select(x => x.d);

        var cuentas = ImmutableArray.CreateBuilder<Cuenta>();
        var fichas = ImmutableArray.CreateBuilder<FichaDeCuenta>();
        foreach (var d in ordenadas)
        {
            var a = ajustes.De(d.Id);
            var nombre = a?.Nombre ?? d.NombrePorDefecto;
            var sala = SalaDe(d, a, habitacionesDe);
            var estadoApp = estados.TryGetValue(d.Id, out var e) ? e : EstadoApp.Cerrada;
            var oculta = a?.Oculta ?? false;
            var suyo = uso.PorCuenta.GetValueOrDefault(d.Id);
            var cuenta = new Cuenta
            {
                Id = d.Id,
                Nombre = nombre,
                Plan = suyo?.Plan ?? d.Plan,
                App = d.App,
                Sala = sala,
                Abrir = d.App == AppDeCuenta.Claude ? Idiomas.Con(T.Cuentas_AbrirClaude, Corto(nombre)) : T.Comun_AbrirAntigravity,
                EstadoApp = estadoApp,
                SinEstrenar = d.SinEstrenar,
                SinEntrar = d.App == AppDeCuenta.Claude && !d.SinEstrenar && d.CuentaUuid is null,
                Gemini = d.Gemini,
                Sesiones = sesiones.PorCuenta.TryGetValue(d.Id, out var suyas) ? suyas : [],
                Uso = suyo?.Ventanas ?? [],
                Limite = suyo?.Limite,
                NotaUso = suyo?.Nota,
                Error = suyo?.Error,
                SesionDeUso = suyo?.Sesion ?? SesionDeUso.Desconocida,
                Inicio = suyo?.Inicio,
                Leyendo = suyo?.Leyendo ?? false,
                Complemento = d.App == AppDeCuenta.Antigravity ? complemento : EstadoDelComplemento.NoAplica,
            };
            fichas.Add(new FichaDeCuenta
            {
                Id = d.Id,
                App = d.App,
                Nombre = nombre,
                NombrePorDefecto = d.NombrePorDefecto,
                Sala = sala,
                Oculta = oculta,
                EstadoApp = estadoApp,
                Preparacion = cuenta.Preparacion,
                SesionDeUso = cuenta.SesionDeUso,
                Complemento = cuenta.Complemento,
                SegundoPlano = d.App == AppDeCuenta.Claude ? a?.SegundoPlano ?? d.SegundoPlano : null,
                SegundoPlanoPendiente = d.App == AppDeCuenta.Claude && a?.SegundoPlano is { } p && p != d.SegundoPlano,
                ConWindows = a?.ConWindows ?? false,
            });
            if (!oculta) cuentas.Add(cuenta);
        }
        if (!sesiones.Terminal.IsDefaultOrEmpty)
        {
            cuentas.Add(new Cuenta
            {
                Id = IdTerminal,
                Nombre = "Terminal",
                Plan = "Claude Code",
                App = AppDeCuenta.Claude,
                Sala = "",
                Abrir = T.Cuentas_TraerTerminal,
                EstadoApp = EstadoApp.Abierta,
                Sesiones = sesiones.Terminal,
                Terminal = true,
            });
        }
        return (new Instantanea(cuentas.ToImmutable()) { Apps = apps }, fichas.ToImmutable());
    }

    /// <summary>
    /// Qué hay que abrir para una cuenta. Claude: si su instancia está viva, con el mismo <c>--user-data-dir</c> que
    /// lleva (Electron reconoce su instancia por esa ruta, escrita igual); si no, el perfil por defecto sin él y los
    /// demás con <see cref="RutasDeClaude.RutaParaAbrir"/>. Google: Antigravity. Null si la cuenta no existe.
    /// </summary>
    public static DestinoDeApertura? Destino(string id, ImmutableArray<CuentaDescubierta> descubiertas, FotoDeProcesos foto, RutasDeClaude rutas)
    {
        var d = descubiertas.FirstOrDefault(c => c.Id == id);
        if (d is null) return null;
        if (d.App == AppDeCuenta.Antigravity)
            return d.Ejecutable is null ? null : new DestinoDeApertura(AppDeCuenta.Antigravity, null, d.Ejecutable);

        var viva = foto.Procesos
            .Where(p => p.Tipo == TipoDeProceso.ClaudeApp && rutas.IdDeCarpetaDeDatos(p.DirectorioDeDatos) == id)
            .OrderByDescending(p => p.ConVentana).ThenBy(p => p.Inicio)
            .FirstOrDefault();
        var carpeta = viva is not null
            ? (string.IsNullOrWhiteSpace(viva.DirectorioDeDatos) ? null : viva.DirectorioDeDatos)
            : d.Perfil is null ? null : rutas.RutaParaAbrir(d.Perfil);
        return new DestinoDeApertura(AppDeCuenta.Claude, carpeta, null);
    }

    /// <summary>¿Dicen lo mismo? (los records con listas comparan las listas por referencia, no por contenido).</summary>
    public static bool Iguales(Instantanea a, Instantanea b) =>
        a.Apps == b.Apps && a.Cuentas.Length == b.Cuentas.Length && a.Cuentas.Zip(b.Cuentas).All(p => Iguales(p.First, p.Second));

    private static bool Iguales(Cuenta a, Cuenta b) =>
        a with { Sesiones = [], Uso = [] } == b with { Sesiones = [], Uso = [] }
        && a.Sesiones.SequenceEqual(b.Sesiones) && a.Uso.SequenceEqual(b.Uso);

    /// <summary>«Claude · Trabajo 1» → «Trabajo 1» (como el «corto» del boceto).</summary>
    public static string Corto(string nombre) => nombre.StartsWith("Claude · ", StringComparison.Ordinal) && nombre.Length > 9 ? nombre[9..] : nombre;

    // La habitación que se ve: la guardada si sigue en el contrato y es de su ocupante; si no, la primera de su
    // ocupante en orden ordinal (ESQUEMA §2 y §8).
    private static string SalaDe(CuentaDescubierta d, AjustesDeCuenta? a, Func<string, ImmutableArray<string>> habitacionesDe)
    {
        var salas = habitacionesDe(d.App.Ocupante());
        if (a?.Sala is { } s && salas.Contains(s)) return s;
        return salas.FirstOrDefault() ?? a?.Sala ?? "";
    }
}
