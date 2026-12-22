using System.Text.Json.Serialization;
using Atalaia.Diorama.Json;

namespace Atalaia.Diorama;

// Los conjuntos cerrados del contrato. Cada enum lleva su tabla explícita de nombres JSON (Json/Convertidores.cs),
// que sirve también para las claves de diccionario; ComoJson() da el nombre del JSON (para mensajes y registros).

/// <summary><c>z</c> de capas y parches: <c>back</c> (detrás del ocupante) o <c>front</c> (delante).</summary>
[JsonConverter(typeof(ConvertidorPlano))]
public enum Plano { Detras, Delante }

/// <summary>Tema de la app: <c>light</c> o <c>dark</c> (en <c>when.theme</c> y en los pares de color).</summary>
[JsonConverter(typeof(ConvertidorTema))]
public enum Tema { Claro, Oscuro }

/// <summary>Color de la barra de tareas, que elige los iconos de la bandeja: <c>claro</c> u <c>oscuro</c> (ESQUEMA §11).</summary>
[JsonConverter(typeof(ConvertidorBarra))]
public enum Barra { Claro, Oscuro }

/// <summary>Cielo de la hora (ESQUEMA §10): <c>dia</c>, <c>atardecer</c> o <c>noche</c>.</summary>
[JsonConverter(typeof(ConvertidorCielo))]
public enum Cielo { Dia, Atardecer, Noche }

/// <summary>Estado de una habitación (ESQUEMA §9).</summary>
[JsonConverter(typeof(ConvertidorEstadoSala))]
public enum EstadoSala { Cerrada, Durmiendo, Activa, Limite }

/// <summary>
/// Estado de un ocupante (ESQUEMA §7). Los cuatro primeros son los de hueco (las sesiones); <c>durmiendo</c> va en el
/// durmiente y <c>limite</c>, en los huecos de una habitación en el límite.
/// </summary>
[JsonConverter(typeof(ConvertidorEstadoOcupante))]
public enum EstadoOcupante { Trabajando, Espera, Libre, Terminado, Durmiendo, Limite }

/// <summary>Nivel de luz de un hueco (ESQUEMA §8).</summary>
[JsonConverter(typeof(ConvertidorLuz))]
public enum Luz { Fria, Ambar, Tenue, Apagada }

/// <summary>Estado del icono de la bandeja (ESQUEMA §11), de más a menos prioridad: espera, limite, trabajando, terminado, reposo.</summary>
[JsonConverter(typeof(ConvertidorEstadoIcono))]
public enum EstadoIcono { Reposo, Trabajando, Espera, Limite, Terminado }

/// <summary>Clase de un par de contraste: <c>texto</c> (4,5:1) o <c>glifo</c> (3:1).</summary>
[JsonConverter(typeof(ConvertidorTipoContraste))]
public enum TipoContraste { Texto, Glifo }

public static class NombresJson
{
    public static string ComoJson(this Plano v) => Tablas.Plano.Nombre(v);
    public static string ComoJson(this Tema v) => Tablas.Tema.Nombre(v);
    public static string ComoJson(this Barra v) => Tablas.Barra.Nombre(v);
    public static string ComoJson(this Cielo v) => Tablas.Cielo.Nombre(v);
    public static string ComoJson(this EstadoSala v) => Tablas.EstadoSala.Nombre(v);
    public static string ComoJson(this EstadoOcupante v) => Tablas.EstadoOcupante.Nombre(v);
    public static string ComoJson(this Luz v) => Tablas.Luz.Nombre(v);
    public static string ComoJson(this EstadoIcono v) => Tablas.EstadoIcono.Nombre(v);
    public static string ComoJson(this TipoContraste v) => Tablas.TipoContraste.Nombre(v);
    public static string ComoJson(this Estado.AppDeCuenta v) => Tablas.AppDeCuenta.Nombre(v);
    public static string ComoJson(this Estado.EstadoApp v) => Tablas.EstadoApp.Nombre(v);
    public static string ComoJson(this Estado.EstadoSesion v) => Tablas.EstadoSesion.Nombre(v);
    public static string ComoJson(this Estado.Peticion v) => Tablas.Peticion.Nombre(v);
    public static string ComoJson(this Estado.TipoErrorUso v) => Tablas.TipoErrorUso.Nombre(v);

    /// <summary>¿Es un estado de hueco (el de una sesión): trabajando, espera, libre o terminado?</summary>
    public static bool EsDeHueco(this EstadoOcupante v) =>
        v is EstadoOcupante.Trabajando or EstadoOcupante.Espera or EstadoOcupante.Libre or EstadoOcupante.Terminado;
}
