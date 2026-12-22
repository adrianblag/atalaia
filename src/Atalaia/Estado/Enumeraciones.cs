using System.Text.Json.Serialization;
using Atalaia.Diorama;
using Atalaia.Diorama.Json;

namespace Atalaia.Estado;

// Los valores cerrados del estado de la app. Son los de demo.json (la cabecera de pagina/20-panel.js); los
// convertidores solo hacen falta para leer demo.json, y sus nombres JSON están en Diorama/Json/Convertidores.cs.

/// <summary>La app de una cuenta: <c>claude</c> (Claude Desktop) o <c>antigravity</c>.</summary>
[JsonConverter(typeof(ConvertidorAppDeCuenta))]
public enum AppDeCuenta { Claude, Antigravity }

/// <summary>Cómo está la app de una cuenta: <c>abierta</c>, <c>segundo</c> (en segundo plano, sin ventanas) o <c>cerrada</c>.</summary>
[JsonConverter(typeof(ConvertidorEstadoApp))]
public enum EstadoApp { Abierta, SegundoPlano, Cerrada }

/// <summary>
/// El estado de una sesión, que es el de su ocupante en un hueco (ESQUEMA §9): <c>trabajando</c>, <c>espera</c>
/// (te espera: pide permiso o pregunta), <c>libre</c> o <c>terminado</c>.
/// </summary>
[JsonConverter(typeof(ConvertidorEstadoSesion))]
public enum EstadoSesion { Trabajando, Espera, Libre, Terminado }

/// <summary>Qué pide una sesión que te espera: <c>permiso</c> o <c>pregunta</c>.</summary>
[JsonConverter(typeof(ConvertidorPeticion))]
public enum Peticion { Permiso, Pregunta }

/// <summary>
/// Por qué no hay uso al día: <c>uso</c> (no se ha podido leer), <c>viejo</c> (el último dato es antiguo),
/// <c>login</c> (falta el permiso con el que se lee), <c>otra</c> (el permiso es de otra cuenta), <c>caducado</c> (hay que
/// renovarlo), <c>programa</c> (falta el programa que lo lee: Claude Code o agy) o <c>plan</c> (el servicio no da límites
/// para ese plan). Solo los dos primeros son fallos: los demás no se reintentan seguido y no dicen cuándo.
/// </summary>
[JsonConverter(typeof(ConvertidorTipoErrorUso))]
public enum TipoErrorUso { NoDisponible, Desactualizado, SinSesion, OtraCuenta, Caducado, SinPrograma, PlanSinUso }

/// <summary>En qué está un «Dar permiso»: esperando a que se entre en el navegador, o cómo ha acabado mal.</summary>
public enum PuntoDelInicio { Esperando, OtraCuenta, Fallo }

/// <summary>
/// Cuánto dura una ventana de uso: 5 h, una semana u otra cosa. Es un dato y no se deduce de la etiqueta, que cambia con el
/// idioma y con el modelo («Gemini 5 h», «Opus week»).
/// </summary>
public enum DuracionDeVentana { Otra, CincoHoras, Semana }

/// <summary>
/// Qué Claude Desktop hay: ninguno, solo el clásico (el instalador antiguo, en <c>%LOCALAPPDATA%\AnthropicClaude</c>, que
/// Atalaia no sabe llevar: hace falta la versión actual) o el actual (el paquete de Windows).
/// </summary>
public enum InstalacionDeClaude { No, Clasica, Actual }

/// <summary>
/// El permiso para leer el uso de una cuenta: la sesión de Claude Code propia de Atalaia (Claude) o la de agy (Google).
/// <c>Iniciada</c> es que está guardada, aunque haya caducado o sea de otra cuenta: se puede retirar. <c>Desconocida</c>
/// mientras no se ha mirado (y en <c>--demo</c>).
/// </summary>
public enum SesionDeUso { Desconocida, Falta, Iniciada }

/// <summary>
/// El complemento de Antigravity (el plugin con el hook que avisa de cada conversación): <c>NoAplica</c> en las cuentas
/// de Claude, mientras no se ha mirado y en <c>--demo</c>.
/// </summary>
public enum EstadoDelComplemento { NoAplica, SinInstalar, Instalado }

public static class ExtensionesDeEstado
{
    /// <summary>El estado del ocupante en su hueco: los cuatro de sesión son estados de hueco.</summary>
    public static EstadoOcupante ComoOcupante(this EstadoSesion estado) => estado switch
    {
        EstadoSesion.Trabajando => EstadoOcupante.Trabajando,
        EstadoSesion.Espera => EstadoOcupante.Espera,
        EstadoSesion.Libre => EstadoOcupante.Libre,
        EstadoSesion.Terminado => EstadoOcupante.Terminado,
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, null),
    };

    /// <summary>
    /// El ocupante de las habitaciones de una app (ESQUEMA §8): Claude → <c>clawd</c>, Antigravity → <c>arco</c>.
    /// La habitación de una cuenta es un ajuste, entre las de su ocupante (<see cref="Contrato.HabitacionesDe"/>).
    /// </summary>
    public static string Ocupante(this AppDeCuenta app) => app switch
    {
        AppDeCuenta.Claude => "clawd",
        AppDeCuenta.Antigravity => "arco",
        _ => throw new ArgumentOutOfRangeException(nameof(app), app, null),
    };
}
