using System.Collections.Immutable;
using Atalaia.Idioma;

namespace Atalaia.Estado;

/// <summary>
/// En qué punto está una cuenta, de no tener ni la app a enseñar su uso. Los seis primeros van en orden, y cada uno tiene
/// algo que lo hace avanzar; detrás de <c>Lista</c>, los que acaban en un problema.
/// </summary>
public enum PasoDeCuenta
{
    NoInstalada, SinEstrenar, SinEntrar, SinCode, SinPermiso, Entrando,
    Leyendo, Lista,
    ClaudeAntiguo, OtraCuenta, InicioFallido, Caducado, PlanSinUso, SinConexion, SinUso,
}

/// <summary>Lo que hace avanzar una cuenta, o un equipo sin ninguna.</summary>
public enum AccionDeCuenta { Ninguna, AbrirApp, DarPermiso, Cancelar, Releer, DescargarClaude, DescargarAntigravity, AbrirGemini, VolverABuscar, AbrirAjustes }

/// <summary>
/// Qué le falta a una cuenta: el texto, el motivo y el botón, los mismos en los primeros pasos, la tarjeta, la aldea y
/// Ajustes. Es un cálculo puro sobre el estado; de hacer lo que pide el botón se encarga cada vista.
/// </summary>
/// <param name="Texto">Qué pasa, corto: «Falta tu permiso para leer el uso».</param>
/// <param name="Motivo">Por qué y qué hacer (tooltip y Narrador).</param>
/// <param name="Boton">El rótulo del botón; null si no hay nada que pulsar.</param>
public sealed record PreparacionDeCuenta(PasoDeCuenta Paso, string Texto, string Motivo = "", AccionDeCuenta Accion = AccionDeCuenta.Ninguna, string? Boton = null)
{
    public static PreparacionDeCuenta Lista => new(PasoDeCuenta.Lista, T.Cuenta_Lista);

    /// <summary>Ya no le falta nada (o se está leyendo): no hay nada que decir fuera de los primeros pasos y Ajustes.</summary>
    public bool Acabada => Paso is PasoDeCuenta.Lista or PasoDeCuenta.Leyendo;

    /// <summary>
    /// El glifo que la acompaña: la marca de hecho, la de atención en los problemas, o ninguno si solo falta un paso o no hay
    /// nada que arreglar (un plan que no da el uso).
    /// </summary>
    public string? Glifo => Paso switch
    {
        PasoDeCuenta.Lista => "terminado",
        PasoDeCuenta.PlanSinUso => null,
        PasoDeCuenta.SinCode or > PasoDeCuenta.Lista => "atencion",
        _ => null,
    };

    public static PreparacionDeCuenta De(Cuenta c)
    {
        if (c.Terminal) return Lista;
        var claude = c.App == AppDeCuenta.Claude;
        var abrir = claude ? T.Comun_AbrirClaude : T.Comun_AbrirAntigravity;
        if (c.Inicio?.Punto == PuntoDelInicio.Esperando)
            return new(PasoDeCuenta.Entrando, T.Cuenta_Esperando, T.Cuenta_EsperandoMotivo, AccionDeCuenta.Cancelar, T.Comun_Cancelar);
        if (c.SinEstrenar) return new(PasoDeCuenta.SinEstrenar, T.Cuenta_SinEstrenar, T.Cuenta_SinEstrenarMotivo, AccionDeCuenta.AbrirApp, abrir);
        // Con el permiso ya dado, el uso se lee igual: no hace falta entrar.
        if (c.SinEntrar && c.SesionDeUso != SesionDeUso.Iniciada)
            return new(PasoDeCuenta.SinEntrar, T.Cuenta_SinEntrar, T.Cuenta_SinEntrarMotivo, AccionDeCuenta.AbrirApp, abrir);
        if (c.Leyendo) return new(PasoDeCuenta.Leyendo, T.Cuenta_Leyendo);
        if (c.Inicio is { } inicio)
        {
            return inicio.Punto == PuntoDelInicio.OtraCuenta
                ? new(PasoDeCuenta.OtraCuenta, T.Cuota_EntrasteConOtra, T.Cuota_EntrasteConOtraMotivo, AccionDeCuenta.DarPermiso, T.Comun_Reintentar)
                : new(PasoDeCuenta.InicioFallido, inicio.Causa ?? T.Cuota_InicioFallido, "", AccionDeCuenta.DarPermiso, T.Comun_Reintentar);
        }
        return c.Error switch
        {
            { Tipo: TipoErrorUso.SinPrograma } e => claude
                ? new(PasoDeCuenta.SinCode, e.Texto, e.Motivo, AccionDeCuenta.AbrirApp, abrir)
                : new(PasoDeCuenta.SinCode, e.Texto, e.Motivo, AccionDeCuenta.DescargarAntigravity, T.Cuenta_Descargar),
            { Tipo: TipoErrorUso.SinSesion } e => claude
                ? new(PasoDeCuenta.SinPermiso, e.Texto, e.Motivo, AccionDeCuenta.DarPermiso, T.Cuenta_DarPermiso)
                : new(PasoDeCuenta.SinEntrar, e.Texto, e.Motivo, AccionDeCuenta.AbrirApp, abrir),
            { Tipo: TipoErrorUso.OtraCuenta } e => new(PasoDeCuenta.OtraCuenta, e.Texto, e.Motivo, AccionDeCuenta.DarPermiso, T.Cuenta_DarPermiso),
            { Tipo: TipoErrorUso.Caducado } e => new(PasoDeCuenta.Caducado, e.Texto, e.Motivo, AccionDeCuenta.DarPermiso, T.Cuenta_Renovar),
            { Tipo: TipoErrorUso.PlanSinUso } e => new(PasoDeCuenta.PlanSinUso, e.Texto, e.Motivo),
            { Tipo: TipoErrorUso.NoDisponible, SinRed: true } e => new(PasoDeCuenta.SinConexion, T.Cuenta_SinConexion, e.Motivo, AccionDeCuenta.Releer, T.Comun_Reintentar),
            { Tipo: TipoErrorUso.NoDisponible } e =>
                new(PasoDeCuenta.SinUso, e.Causa is { } causa ? Idiomas.Con(T.Cuenta_SinUso, Corta(causa)) : e.Texto, e.Motivo, AccionDeCuenta.Releer, T.Comun_Reintentar),
            null when c.Uso.IsDefaultOrEmpty && c.NotaUso is null => new(PasoDeCuenta.Leyendo, T.Cuenta_Leyendo),
            // Un dato viejo sigue siendo un dato: la tarjeta dice de cuándo es.
            _ => Lista,
        };
    }

    /// <summary>
    /// Lo que le falta a Claude en el equipo cuando no da ninguna cuenta: instalarlo o, si es el clásico, la versión actual.
    /// Null si está o si aún no se ha mirado.
    /// </summary>
    public static PreparacionDeCuenta? DeClaude(AppsDelEquipo? apps) => apps?.Claude switch
    {
        InstalacionDeClaude.No => new(PasoDeCuenta.NoInstalada, T.Cuenta_NoInstalada, "", AccionDeCuenta.DescargarClaude, T.Cuenta_Descargar),
        InstalacionDeClaude.Clasica => new(PasoDeCuenta.ClaudeAntiguo, T.Equipo_ClaudeAntiguo, T.Equipo_ClaudeAntiguoTexto, AccionDeCuenta.DescargarClaude, T.Cuenta_Descargar),
        _ => null,
    };

    // Lo que el programa añade entre paréntesis (su mensaje, a menudo en inglés) se queda en el motivo.
    private static string Corta(string causa) => causa.IndexOf(" (", StringComparison.Ordinal) is > 0 and var i ? causa[..i] : causa;
}

/// <summary>Qué decir cuando no hay ninguna cuenta a la vista, según las apps que haya. Lo mismo en el panel, los primeros pasos y la aldea.</summary>
public sealed record EquipoSinCuentas(string Titulo, string Texto, ImmutableArray<(AccionDeCuenta Accion, string Boton)> Botones)
{
    /// <summary>Null si hay alguna cuenta (la fila «Terminal» no lo es).</summary>
    public static EquipoSinCuentas? De(Instantanea estado) => De(estado.Cuentas.Any(c => !c.Terminal), estado.Apps);

    /// <param name="hayCuentas">Si hay alguna cuenta a la vista.</param>
    /// <param name="deAhora">Las apps del equipo; null si aún no se han mirado.</param>
    public static EquipoSinCuentas? De(bool hayCuentas, AppsDelEquipo? deAhora)
    {
        if (hayCuentas) return null;
        if (deAhora is not { } apps) return new(T.Equipo_Buscando, T.Equipo_BuscandoTexto, []);
        // Una app de las que dan cuentas da siempre una: si no se ve ninguna, es que están ocultas.
        if (apps.Claude == InstalacionDeClaude.Actual || apps.Antigravity)
            return new(T.Equipo_Ocultas, T.Equipo_OcultasTexto, [(AccionDeCuenta.AbrirAjustes, T.Equipo_AbrirAjustes)]);
        var claude = (AccionDeCuenta.DescargarClaude, T.Equipo_DescargarClaude);
        var buscar = (AccionDeCuenta.VolverABuscar, T.Equipo_VolverABuscar);
        if (apps.Claude == InstalacionDeClaude.Clasica) return new(T.Equipo_ClaudeAntiguo, T.Equipo_ClaudeAntiguoTexto, [claude, buscar]);
        var antigravity = (AccionDeCuenta.DescargarAntigravity, T.Equipo_DescargarAntigravity);
        return apps.Gemini
            ? new(T.Equipo_Nada, T.Equipo_SoloGemini, [(AccionDeCuenta.AbrirGemini, T.Tarjeta_AbrirGemini), claude, antigravity, buscar])
            : new(T.Equipo_Nada, T.Equipo_NadaTexto, [claude, antigravity, buscar]);
    }

    public bool Equals(EquipoSinCuentas? otro) =>
        otro is not null && Titulo == otro.Titulo && Texto == otro.Texto && Botones.SequenceEqual(otro.Botones);

    public override int GetHashCode() => HashCode.Combine(Titulo, Texto);
}
