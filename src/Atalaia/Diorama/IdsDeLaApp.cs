using System.Collections.Immutable;

namespace Atalaia.Diorama;

/// <summary>
/// Los ids que la app pide por nombre (ESQUEMA §2): si falta uno, la carga del contrato falla con su nombre.
/// Los tokens son los del contrato que usa la interfaz (de la barra de muestra del boceto, «muestra-*», solo las de primeros pasos).
/// Quien use un id nuevo en código o XAML lo añade aquí (y lo dice en su informe: el archivo es de base).
/// </summary>
public static class IdsDeLaApp
{
    /// <summary>El parpadeo, en bucle, de la miniatura de la cabecera y de «Esperando al navegador…» (la mascota la dibuja el taller).</summary>
    public const string PoseMini = "mini.parpadeo";

    public static ImmutableArray<string> Poses { get; } = [PoseMini];

    /// <summary>La tabla de ESQUEMA §12.</summary>
    public static ImmutableArray<string> Glifos { get; } =
    [
        "engranaje", "expandir", "puntos", "flecha", "chevron", "terminal", "trabajando", "arco", "espera", "libre", "terminado",
        "atencion", "critico", "reinicio", "claude", "antigravity", "gemini", "ficha-espera", "ficha-limite",
    ];

    public static ImmutableArray<string> Colores { get; } =
    [
        "barra-borde", "barra-pista", "boton-hover", "boton-primario-fondo", "boton-primario-hover",
        "boton-primario-texto", "boton-pulsado", "escena-marco", "espera-marco", "ficha-espera-fondo",
        "ficha-espera-texto", "ficha-limite-fondo", "ficha-limite-texto", "foco", "panel-borde", "panel-fondo",
        "sesion-antigravity", "sesion-espera", "sesion-espera-texto", "sesion-trabajando", "tarjeta-boton-hover",
        "tarjeta-boton-pulsado", "tarjeta-espera-boton-hover", "tarjeta-espera-boton-pulsado",
        "tarjeta-espera-fondo", "tarjeta-espera-hover", "tarjeta-fondo", "tarjeta-hover", "tarjeta-marco",
        "tarjeta-repisa", "texto", "texto-desactivado", "texto-suave", "texto-tenue", "uso-ambar-alto",
        "uso-ambar-bajo", "uso-ambar-medio", "uso-ambar-texto", "uso-madera-alto", "uso-madera-bajo",
        "uso-madera-medio", "uso-madera-texto", "uso-rojo-alto", "uso-rojo-bajo", "uso-rojo-medio", "uso-rojo-texto",
    ];

    public static ImmutableArray<string> Fuentes { get; } = ["cifra", "etiqueta", "ficha", "nombre", "reinicio", "texto", "titulo"];

    public static ImmutableArray<string> Medidas { get; } =
    [
        "ajuste-hueco", "aviso-alto", "aviso-relleno", "barra-min", "boton-icono", "boton-primario-alto",
        "boton-primario-relleno", "boton-tarjeta-alto", "boton-tarjeta-ancho", "cabecera-alto", "cabecera-hueco",
        "cabecera-relleno-derecha", "cabecera-relleno-izquierda", "campo-alto", "campo-ancho", "escena-hueco",
        "espaciado-1", "espaciado-2", "espaciado-3", "espaciado-4", "espaciado-6", "ficha-alto", "ficha-hueco",
        "ficha-relleno-derecha", "ficha-relleno-izquierda", "fila-nombre", "flotante-ancho", "flotante-hueco",
        "flotante-relleno", "indicador-hueco", "info-hueco", "lista-fila", "lista-relleno", "lista-relleno-abajo",
        "marca-alto", "menu-ancho-min", "menu-fila", "menu-hueco", "menu-icono", "menu-margen", "menu-pista",
        "menu-relleno", "menu-relleno-fila", "menu-separador", "miniatura-hueco", "muestra-barra-alto",
        "muestra-barra-boton-alto", "muestra-barra-boton-ancho-min", "nombre-hueco",
        "panel-alto-max", "panel-ancho", "panel-entrada-desplazamiento", "panel-margen", "panel-radio", "pildora-alto", "pildora-hueco",
        "pildora-relleno", "pista-alto", "primera-alto", "salita-nombre-alto", "sesion-alto", "sesion-hueco",
        "sesion-marcador", "sesion-relleno", "submenu-solape", "tarjeta-alza", "tarjeta-hueco",
        "tarjeta-relleno-abajo", "tarjeta-relleno-arriba", "tarjeta-relleno-derecha", "tarjeta-relleno-izquierda",
        "tecla-alto", "uso-arriba", "uso-fila", "uso-glifo-hueco", "uso-hueco", "uso-reinicio-ancho",
        "uso-valor-ancho",
    ];

    public static ImmutableArray<string> Pixeles { get; } =
    [
        "barra-alto", "barra-escalon", "control-marco", "escena-marco", "ficha-escalon", "foco-grosor",
        "interruptor-alto", "interruptor-ancho", "interruptor-mando", "punto", "punto-actual", "raya",
        "tarjeta-escalon", "tarjeta-marco", "tarjeta-repisa",
    ];

    public static ImmutableArray<string> Movimientos { get; } = ["boton", "espera-parpadeo", "interruptor", "panel-entrada"];
}
