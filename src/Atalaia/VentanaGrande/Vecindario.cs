using Atalaia.Ajustes;
using Atalaia.Aldea;
using Atalaia.Estado;
using Atalaia.Motor;

namespace Atalaia.VentanaGrande;

/// <summary>De las cuentas de la app a las vecinas de la aldea. Sin interfaz: se prueba solo.</summary>
internal static class Vecindario
{
    private const int LargoDelCorto = 18;

    public static EstadoDeCasa EstadoDe(Cuenta c) =>
        c.Tiene(EstadoSesion.Espera) ? EstadoDeCasa.Espera
        : c.EnLimite ? EstadoDeCasa.Limite
        : c.Tiene(EstadoSesion.Trabajando) ? EstadoDeCasa.Trabajando
        : !c.Sesiones.IsDefaultOrEmpty ? EstadoDeCasa.Libre
        : c.EstadoApp == EstadoApp.Cerrada ? EstadoDeCasa.Cerrada
        : EstadoDeCasa.Duerme;

    /// <summary>El nombre para el letrero y las gráficas: «Trabajo 1» de «Claude · Trabajo 1», «Google» de «Google AI Pro».</summary>
    public static string Corto(string nombre)
    {
        var corte = nombre.IndexOf(" · ", StringComparison.Ordinal);
        var corto = corte >= 0 && corte + 3 < nombre.Length ? nombre[(corte + 3)..] : nombre.StartsWith("Google", StringComparison.Ordinal) ? "Google" : nombre;
        return corto.Length <= LargoDelCorto ? corto : corto[..(LargoDelCorto - 1)].TrimEnd() + "…";
    }

    /// <param name="casa">Qué casa de <see cref="DisenoDeCasa.Todas"/> es la suya.</param>
    public static Vecina De(Cuenta c, int casa, Func<DateTimeOffset, double> instante)
    {
        var sesiones = c.Sesiones.IsDefault ? 0 : c.Sesiones.Length;
        var luces = sesiones > 0 || c.EstadoApp == EstadoApp.Abierta ? LucesDeCasa.Encendidas : c.EstadoApp == EstadoApp.SegundoPlano ? LucesDeCasa.Tenues : LucesDeCasa.Apagadas;
        // Con la app cerrada y sesiones en una terminal hay alguien en casa
        var sala = EstadoDeSala.De(sesiones > 0 && c.EstadoApp == EstadoApp.Cerrada ? c with { EstadoApp = EstadoApp.Abierta } : c, instante);
        return new Vecina(c.Id, Corto(c.Nombre), DisenoDeCasa.Todas[casa % DisenoDeCasa.Todas.Count], EstadoDe(c), luces, c.Cuantas(EstadoSesion.Trabajando), sesiones,
            c.App == AppDeCuenta.Antigravity, c.Sala, sala, c.Tiene(EstadoSesion.Terminado));
    }

    /// <summary>
    /// Da casa a las cuentas que aún no la tienen: la primera libre de las suyas (los observatorios son de las de Google) y,
    /// si no quedan, la que menos se repita. Queda guardada: no cambia al reordenar ni al añadir otras.
    /// </summary>
    public static AjustesApp RepartirCasas(AjustesApp ajustes, IEnumerable<Cuenta> cuentas)
    {
        var veces = new int[DisenoDeCasa.Todas.Count];
        foreach (var a in ajustes.PorCuenta)
            if (a.Casa is int casa) veces[casa % veces.Length]++;
        foreach (var c in cuentas)
        {
            if (c.Terminal || ajustes.De(c.Id)?.Casa is not null) continue;
            var suyas = Enumerable.Range(0, veces.Length).Where(i => DisenoDeCasa.Todas[i].Tipo == TipoDeCasa.Cupula == (c.App == AppDeCuenta.Antigravity));
            var elegida = suyas.MinBy(i => veces[i]);
            veces[elegida]++;
            ajustes = ajustes.ConCasa(c.Id, elegida);
        }
        return ajustes;
    }
}

/// <summary>
/// La gaviota que lleva las cartas: un vuelo por sesión que termina, uno detrás de otro. Tras el último, se queda posada
/// donde llegó.
/// </summary>
internal sealed class Cartero
{
    private readonly HashSet<(string Sesion, DateTimeOffset Desde)> _llevadas = [];
    private readonly Queue<(string Cuenta, string Sesion)> _cola = new();
    private (string Cuenta, double Sale)? _vuelo;

    /// <summary>Mira qué sesiones han terminado. Las que dejan de estarlo antes de su vuelo ya no vuelan.</summary>
    public void Mirar(IEnumerable<Cuenta> cuentas)
    {
        var ahora = new HashSet<(string, DateTimeOffset)>();
        var terminadas = cuentas.Where(c => !c.Terminal && !c.Sesiones.IsDefault)
            .SelectMany(c => c.Sesiones.Where(s => s.Estado == EstadoSesion.Terminado).Select(s => (Cuenta: c.Id, s.Id, s.Desde))).OrderBy(x => x.Desde).ToList();
        foreach (var (cuenta, sesion, desde) in terminadas)
        {
            ahora.Add((sesion, desde));
            if (!_llevadas.Contains((sesion, desde))) _cola.Enqueue((cuenta, sesion));
        }
        _llevadas.Clear();
        _llevadas.UnionWith(ahora);
        var siguen = _cola.Where(x => terminadas.Exists(t => t.Id == x.Sesion)).ToList();
        _cola.Clear();
        foreach (var x in siguen) _cola.Enqueue(x);
        UltimaTerminada = terminadas.Count > 0 ? terminadas[^1].Cuenta : null;
    }

    /// <summary>La cuenta de la última que ha terminado y aún no has visto.</summary>
    public string? UltimaTerminada { get; private set; }

    /// <summary>El vuelo en el instante <paramref name="t"/>. Sin movimiento, uno quieto mientras quede algo terminado.</summary>
    public Vuelo? En(double t, bool quieto)
    {
        if (quieto)
        {
            _cola.Clear();
            return UltimaTerminada is { } id ? new Vuelo(id, 2400) : null;
        }
        if ((_vuelo is not { } v || t - v.Sale > EscenaDeAldea.MiradaAlVuelo) && _cola.TryDequeue(out var x)) _vuelo = (x.Cuenta, t);
        return _vuelo is { } w ? new Vuelo(w.Cuenta, Math.Max(0, t - w.Sale)) : null;
    }
}
