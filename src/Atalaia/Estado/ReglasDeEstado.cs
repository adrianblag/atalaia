using Atalaia.Diorama;

namespace Atalaia.Estado;

/// <summary>Reglas que salen del estado: la del icono de la bandeja y la de «terminado».</summary>
public static class ReglasDeEstado
{
    /// <summary>
    /// El estado del icono (ESQUEMA §11; port de <c>Panel.estadoIcono</c> en <c>pagina/20-panel.js</c>), el primero que
    /// se cumpla: <c>espera</c> si alguna sesión te espera; <c>limite</c> si alguna cuenta está en el límite;
    /// <c>trabajando</c> si alguna sesión trabaja (las de una app cerrada no cuentan); <c>terminado</c> si
    /// <paramref name="terminado"/> (la opción <c>general.terminado</c>, encendida por defecto) y alguna sesión ha
    /// terminado después de <paramref name="panelAbiertoEn"/>, la última vez que se abrió el panel (null: cualquiera);
    /// si no, <c>reposo</c>.
    /// </summary>
    public static EstadoIcono EstadoDelIcono(IEnumerable<Cuenta> cuentas, bool terminado = true, DateTimeOffset? panelAbiertoEn = null)
    {
        ArgumentNullException.ThrowIfNull(cuentas);
        bool espera = false, limite = false, trabajando = false, terminadas = false;
        foreach (var c in cuentas)
        {
            limite |= c.EnLimite;
            foreach (var s in c.Sesiones)
                switch (s.Estado)
                {
                    case EstadoSesion.Espera:
                        espera = true;
                        break;
                    case EstadoSesion.Trabajando when c.EstadoApp != EstadoApp.Cerrada:
                        trabajando = true;
                        break;
                    case EstadoSesion.Terminado when terminado && (panelAbiertoEn is null || s.Desde > panelAbiertoEn):
                        terminadas = true;
                        break;
                }
        }
        return espera ? EstadoIcono.Espera
            : limite ? EstadoIcono.Limite
            : trabajando ? EstadoIcono.Trabajando
            : terminadas ? EstadoIcono.Terminado
            : EstadoIcono.Reposo;
    }

    /// <summary>
    /// El estado que se enseña, con «terminado» (sesiones de Claude Code y conversaciones de Antigravity): una sesión que
    /// pasa de trabajando a libre ha terminado, y lo sigue estando mientras siga libre en el mismo turno (el mismo
    /// «desde») y no se haya visto: el panel se ha cerrado después de que terminara (<paramref name="vistoHasta"/>, la
    /// última vez que se cerró). Visto, pasa a libre. Lo que ya estaba libre al empezar a vigilar es libre.
    /// </summary>
    /// <param name="antes">Lo que se enseñaba de esa sesión en la vuelta anterior (null si es nueva).</param>
    /// <param name="estado">Lo que dice ahora su origen (trabajando, te espera o libre).</param>
    public static (EstadoSesion Estado, DateTimeOffset Desde) Seguir((EstadoSesion Estado, DateTimeOffset Desde)? antes, EstadoSesion estado, DateTimeOffset desde, DateTimeOffset vistoHasta)
    {
        if (estado != EstadoSesion.Libre || antes is not { } a) return (estado, desde);
        var terminada = a.Estado == EstadoSesion.Trabajando
            || (a.Estado == EstadoSesion.Terminado && a.Desde == desde);
        return terminada && desde > vistoHasta ? (EstadoSesion.Terminado, desde) : (EstadoSesion.Libre, desde);
    }

    /// <inheritdoc cref="EstadoDelIcono(IEnumerable{Cuenta}, bool, DateTimeOffset?)"/>
    public static EstadoIcono EstadoDelIcono(this Instantanea instantanea, bool terminado = true, DateTimeOffset? panelAbiertoEn = null) =>
        EstadoDelIcono(instantanea.Cuentas, terminado, panelAbiertoEn);
}
