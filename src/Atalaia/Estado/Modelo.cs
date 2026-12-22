using System.Collections.Immutable;

namespace Atalaia.Estado;

// El estado de la app: lo que se ve en el panel y en el icono. Tiene la forma de demo.json (la cabecera de
// pagina/20-panel.js), con los instantes como DateTimeOffset en vez de textos: el panel los escribe («1 h 40 min»,
// «lun 10:00», «hoy a las 14:21») según la hora a la que los enseña.
// Todo es inmutable: cada cambio es una Instantanea nueva, que la fuente publica entera (FuenteDeEstado).
// Ojo: los records con ImmutableArray comparan las listas por referencia, no por contenido.

/// <summary>El estado de la app en un momento: las cuentas, en el orden del panel.</summary>
public sealed record Instantanea(ImmutableArray<Cuenta> Cuentas)
{
    /// <summary>Sin cuentas: lo que hay antes de la primera lectura.</summary>
    public static Instantanea Vacia { get; } = new(ImmutableArray<Cuenta>.Empty);

    /// <summary>
    /// Qué apps hay en el equipo, también las que no dan ninguna cuenta (Gemini solo, Claude clásico): con ellas, un panel
    /// sin cuentas dice qué falta. Null mientras no se ha mirado y en <c>--demo</c>.
    /// </summary>
    public AppsDelEquipo? Apps { get; init; }

    public Cuenta? Buscar(string id)
    {
        foreach (var c in Cuentas)
            if (c.Id == id) return c;
        return null;
    }
}

/// <summary>Las apps instaladas en el equipo.</summary>
/// <param name="Claude">Claude Desktop y, si está, cuál: con el clásico no se puede (no da cuentas).</param>
public sealed record AppsDelEquipo(InstalacionDeClaude Claude, bool Antigravity, bool Gemini);

/// <summary>Una cuenta: un perfil de Claude Desktop o de Antigravity, con su app, sus sesiones y su uso.</summary>
public sealed record Cuenta
{
    /// <summary>Id estable de la cuenta (para ajustes y menús).</summary>
    public required string Id { get; init; }

    /// <summary>Nombre visible («Claude · Trabajo 1»).</summary>
    public required string Nombre { get; init; }

    /// <summary>Plan («Max 5×», «Pro», «Google AI Pro»).</summary>
    public required string Plan { get; init; }

    public required AppDeCuenta App { get; init; }

    /// <summary>Id de la habitación: un ajuste, entre las de su ocupante (<see cref="ExtensionesDeEstado.Ocupante"/>).</summary>
    public required string Sala { get; init; }

    /// <summary>Texto del botón de abrir la app.</summary>
    public required string Abrir { get; init; }

    public required EstadoApp EstadoApp { get; init; }

    /// <summary>Claude está instalado, pero aún no se ha abierto nunca: no hay ni carpeta de datos ni cuenta iniciada.</summary>
    public bool SinEstrenar { get; init; }

    /// <summary>Claude: abierto alguna vez, pero sin entrar con ninguna cuenta.</summary>
    public bool SinEntrar { get; init; }

    /// <summary>Si la cuenta está en el límite: hasta cuándo. Null si no lo está.</summary>
    public DateTimeOffset? Limite { get; init; }

    /// <summary>Las sesiones, en orden de entrada (el motor elige cuáles se ven, ESQUEMA §9).</summary>
    public ImmutableArray<Sesion> Sesiones { get; init; } = [];

    /// <summary>El uso por ventana («5 h», «Semana»…), en el orden del panel.</summary>
    public ImmutableArray<VentanaDeUso> Uso { get; init; } = [];

    /// <summary>Nota bajo el uso («Claude y GPT: sin usar»).</summary>
    public string? NotaUso { get; init; }

    /// <summary>Si el uso no está al día, por qué.</summary>
    public ErrorDeUso? Error { get; init; }

    /// <summary>Si la tarjeta lleva el botón «Abrir Gemini» (Google AI Pro).</summary>
    public bool Gemini { get; init; }

    /// <summary>El permiso con el que se lee el uso (con él guardado, Ajustes ofrece retirarlo).</summary>
    public SesionDeUso SesionDeUso { get; init; }

    /// <summary>El «Dar permiso» en marcha o el último, si acabó mal; null si no hay nada que decir.</summary>
    public InicioDePermiso? Inicio { get; init; }

    /// <summary>Se está leyendo el uso porque se ha pedido (al dar permiso o con «Reintentar»).</summary>
    public bool Leyendo { get; init; }

    /// <summary>En qué punto está la cuenta y qué la hace avanzar.</summary>
    public PreparacionDeCuenta Preparacion => PreparacionDeCuenta.De(this);

    /// <summary>Antigravity: si está el complemento que avisa de sus conversaciones (sin él, la tarjeta ofrece instalarlo).</summary>
    public EstadoDelComplemento Complemento { get; init; }

    /// <summary>
    /// La fila «Terminal»: las sesiones de Claude Code suelto cuya cuenta no es la de ninguna tarjeta. No tiene app,
    /// habitación, uso ni «⋯»; va al final y solo si tiene sesiones.
    /// </summary>
    public bool Terminal { get; init; }

    public bool EnLimite => Limite is not null;

    /// <summary>En el límite, la ventana de uso que está llena; null si no se sabe cuál.</summary>
    public VentanaDeUso? Tope => EnLimite && !Uso.IsDefaultOrEmpty ? Uso.FirstOrDefault(u => u.Porcentaje >= 100) : null;

    /// <summary>¿Alguna sesión en ese estado?</summary>
    public bool Tiene(EstadoSesion estado)
    {
        foreach (var s in Sesiones)
            if (s.Estado == estado) return true;
        return false;
    }

    /// <summary>Cuántas sesiones hay en ese estado.</summary>
    public int Cuantas(EstadoSesion estado)
    {
        var n = 0;
        foreach (var s in Sesiones)
            if (s.Estado == estado) n++;
        return n;
    }
}

/// <summary>Una sesión de la app de una cuenta.</summary>
public sealed record Sesion
{
    /// <summary>
    /// Id estable de la sesión: el motor le asocia su <c>desde</c> por id y no por posición (ESQUEMA §6), así que
    /// no cambia mientras la sesión exista.
    /// </summary>
    public required string Id { get; init; }

    public required string Titulo { get; init; }

    public required EstadoSesion Estado { get; init; }

    /// <summary>Desde cuándo está en ese estado (el «hace» del panel y el <c>desde</c> de su pose).</summary>
    public required DateTimeOffset Desde { get; init; }

    /// <summary>Qué pide, si te espera. Null en los demás estados.</summary>
    public Peticion? Pide { get; init; }

    /// <summary>El id de la sesión en Claude Desktop (<c>local_…</c>) para ir a ella; null si no se sabe.</summary>
    public string? IdDeApp { get; init; }

    /// <summary>Corre en una terminal (Claude Code suelto o lanzado a mano), no en la app: ir a ella es traer su ventana.</summary>
    public bool EnTerminal { get; init; }

    /// <summary>El proceso de la sesión (para traer su terminal); null si no se sabe.</summary>
    public int? Pid { get; init; }

    /// <summary>El registro no dice su estado (otra versión de Claude Code): la tarjeta lo avisa.</summary>
    public bool SinEstado { get; init; }

    /// <summary>El nombre de la carpeta en la que trabaja, sin la ruta (la ventana grande la enseña); null si no se sabe.</summary>
    public string? Carpeta { get; init; }

    /// <summary>Cuándo empezó la sesión; null si no se sabe (las conversaciones de Antigravity).</summary>
    public DateTimeOffset? Empezo { get; init; }
}

/// <summary>El uso de una ventana («5 h», «Semana», «Gemini 5 h»…).</summary>
public sealed record VentanaDeUso
{
    public required string Etiqueta { get; init; }

    public DuracionDeVentana Duracion { get; init; }

    /// <summary>Porcentaje usado, de 0 a 100. Null si no se sabe (sin datos o sin empezar).</summary>
    public int? Porcentaje { get; init; }

    /// <summary>Cuándo se reinicia la ventana. Null si no se sabe o si no ha empezado.</summary>
    public DateTimeOffset? Reinicio { get; init; }

    /// <summary>La ventana no ha empezado: empieza con el primer mensaje (va sin porcentaje ni reinicio).</summary>
    public bool SinEmpezar { get; init; }

    /// <summary>¿Es la ventana de 5 h? («5 h», «Gemini 5 h»).</summary>
    public bool EsCorta => Duracion == DuracionDeVentana.CincoHoras;

    /// <summary>¿Es una semanal? («Semana», «Opus semana»).</summary>
    public bool EsSemanal => Duracion == DuracionDeVentana.Semana;
}

/// <summary>
/// Por qué el uso de una cuenta no está al día: el tipo, el texto corto de la tarjeta y el motivo del tooltip. La fuente
/// real da además los instantes (<see cref="DatoDe"/>, <see cref="Reintento"/>) y la <see cref="Causa"/>: con ellos el
/// panel escribe los textos a la hora a la que los enseña («Actualizado hace 25 min», «se reintenta en 1 min»).
/// </summary>
public sealed record ErrorDeUso(TipoErrorUso Tipo, string Texto, string Motivo)
{
    /// <summary>Cuándo se leyó el último dato que se enseña (el «viejo»).</summary>
    public DateTimeOffset? DatoDe { get; init; }

    /// <summary>Cuándo se vuelve a intentar.</summary>
    public DateTimeOffset? Reintento { get; init; }

    /// <summary>Por qué ha fallado la última lectura («el servicio de uso no responde»).</summary>
    public string? Causa { get; init; }

    /// <summary>Ha fallado porque el equipo no tiene conexión.</summary>
    public bool SinRed { get; init; }
}

/// <summary>Un «Dar permiso»: en qué está y, si ha fallado, por qué (la frase para la pantalla).</summary>
public sealed record InicioDePermiso(PuntoDelInicio Punto, string? Causa = null);
