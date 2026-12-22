using System.IO;
using System.Text.RegularExpressions;
using Atalaia.Estado;

namespace Atalaia.Sesiones;

/// <summary>Lo que dice un registro de su estado, ya en los términos del panel (sin «terminado», que sale de los cambios).</summary>
/// <param name="SinEstado">El registro no trae un <c>status</c> conocido: la tarjeta lo avisa (el estado sale del respaldo o es «libre»).</param>
public readonly record struct EstadoLeido(EstadoSesion Estado, Peticion? Pide, DateTimeOffset Desde, bool SinEstado);

/// <summary>
/// Reglas puras sobre los registros: qué estado dicen, cuándo una sesión «ha terminado» y qué se enseña de ella.
/// </summary>
public static partial class EstadoDeRegistro
{
    /// <summary>
    /// El estado de un registro: <c>busy</c> y <c>shell</c> → trabajando; <c>waiting</c> → te
    /// espera, con <c>waitingFor</c> diciendo si es un permiso (<c>permission prompt</c>) o una pregunta (lo demás:
    /// <c>input needed</c>, <c>dialog open</c>); <c>idle</c> → libre. Sin <c>status</c> conocido, el <c>tempo</c> del
    /// clasificador (<c>active</c>, <c>blocked</c>, <c>idle</c>) y, si tampoco, libre; en los dos casos con
    /// <see cref="EstadoLeido.SinEstado"/>. El «desde» es <c>statusUpdatedAt</c> (o <c>updatedAt</c>, o
    /// <c>startedAt</c>), nunca después de <paramref name="ahora"/>.
    /// </summary>
    public static EstadoLeido Leer(RegistroDeSesion r, DateTimeOffset ahora)
    {
        var desde = Instante(r.StatusUpdatedAt) ?? Instante(r.UpdatedAt) ?? Instante(r.StartedAt) ?? ahora;
        if (desde > ahora) desde = ahora;
        var conocido = Estado(r.Status);
        var sinEstado = conocido is null;
        var estado = conocido ?? r.Tempo?.ToLowerInvariant() switch
        {
            "active" => EstadoSesion.Trabajando,
            "blocked" => EstadoSesion.Espera,
            _ => EstadoSesion.Libre,
        };
        Peticion? pide = estado == EstadoSesion.Espera
            ? r.WaitingFor is { } w && w.Contains("permission", StringComparison.OrdinalIgnoreCase) ? Peticion.Permiso : Peticion.Pregunta
            : null;
        return new EstadoLeido(estado, pide, desde, sinEstado);
    }

    /// <summary>El estado que se enseña, con «terminado» (<see cref="ReglasDeEstado.Seguir"/>).</summary>
    /// <param name="antes">Lo que se enseñaba de esa sesión en la vuelta anterior (null si es nueva).</param>
    public static (EstadoSesion Estado, DateTimeOffset Desde) Seguir((EstadoSesion Estado, DateTimeOffset Desde)? antes, EstadoLeido ahora, DateTimeOffset vistoHasta) =>
        ReglasDeEstado.Seguir(antes, ahora.Estado, ahora.Desde, vistoHasta);

    /// <summary>
    /// ¿Se enseña? Las sesiones de trabajo de Claude Code (<c>interactive</c>, <c>bg</c> o sin <c>kind</c>): no los
    /// procesos de servicio (<c>daemon</c>, <c>daemon-worker</c>) ni los de reserva (<c>spare</c>).
    /// </summary>
    public static bool SeEnsena(RegistroDeSesion r) =>
        !r.Spare && !(r.Kind?.StartsWith("daemon", StringComparison.OrdinalIgnoreCase) ?? false);

    /// <summary>El id de la sesión en Claude Desktop, si vale para un enlace (<c>^local_[A-Za-z0-9-]{1,64}$</c>, el que acepta la app).</summary>
    public static string? IdDeApp(string? hostSessionId) => hostSessionId is { } h && IdLocal().IsMatch(h) ? h : null;

    /// <summary>El título: el nombre de la sesión; si no tiene, la carpeta en la que trabaja; si tampoco, «Claude Code».</summary>
    public static string Titulo(RegistroDeSesion r)
    {
        if (!string.IsNullOrWhiteSpace(r.Nombre)) return Limpio(r.Nombre);
        return Carpeta(r) ?? "Claude Code";
    }

    /// <summary>El nombre de la carpeta en la que trabaja, sin la ruta; null si no se sabe.</summary>
    public static string? Carpeta(RegistroDeSesion r)
    {
        if (string.IsNullOrWhiteSpace(r.Cwd)) return null;
        var carpeta = Path.GetFileName(Path.TrimEndingDirectorySeparator(r.Cwd.Trim()));
        return carpeta.Length > 0 ? Limpio(carpeta) : null;
    }

    private static EstadoSesion? Estado(string? status) => status?.ToLowerInvariant() switch
    {
        "busy" or "shell" => EstadoSesion.Trabajando,
        "waiting" => EstadoSesion.Espera,
        "idle" => EstadoSesion.Libre,
        _ => null,
    };

    // ms desde 1970 → instante; null si no viene o no tiene sentido (antes de 2020 o pasado 2200).
    private static DateTimeOffset? Instante(long? ms) =>
        ms is long v && v > 1_577_836_800_000 && v < 7_258_118_400_000 ? DateTimeOffset.FromUnixTimeMilliseconds(v) : null;

    // Una línea: sin saltos ni caracteres de control, y sin espacios de sobra.
    private static string Limpio(string texto)
    {
        Span<char> bufer = texto.Length <= 256 ? stackalloc char[texto.Length] : new char[texto.Length];
        var n = 0;
        var espacio = false;
        foreach (var c in texto.Trim())
        {
            var blanco = char.IsWhiteSpace(c) || char.IsControl(c);
            if (blanco && espacio) continue;
            bufer[n++] = blanco ? ' ' : c;
            espacio = blanco;
        }
        return n == 0 ? "Claude Code" : bufer[..n].ToString();
    }

    [GeneratedRegex("^local_[A-Za-z0-9-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdLocal();
}
