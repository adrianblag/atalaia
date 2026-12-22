using Atalaia.Idioma;

namespace Atalaia.Estado;

/// <summary>
/// Los textos de <c>--demo</c> (los de <c>demo.json</c>, que es del contrato y va en español, y los de las cuentas, sesiones
/// y bitácora de mentira) en el idioma de la app. Lo que no está aquí se enseña tal cual.
/// </summary>
internal static class TextosDeDemo
{
    public static string Dicho(string texto) => texto switch
    {
        "Revisión del artículo" => T.Demo_Revision,
        "Tabla de resultados" => T.Demo_TablaResultados,
        "Sección de robustez" => T.Demo_Robustez,
        "Botón destacado" => T.Demo_BotonDestacado,
        "Página de reservas" => T.Demo_Reservas,
        "Refactor del lector de datos" => T.Demo_Refactor,
        "Limpieza de datos" => T.Demo_Limpieza,
        "Gráficas del póster" => T.Demo_Graficas,
        "Script de calibrado" => T.Demo_Calibrado,
        "Inventario de muestras" => T.Demo_Inventario,
        "Prácticas de la semana 12" => T.Demo_Practicas,
        "Panel de sensores" => T.Demo_Sensores,
        "Pruebas de carga" => T.Demo_Carga,
        "Lista de la mudanza" => T.Demo_Mudanza,
        "Resumen del vídeo" => T.Demo_Video,
        "Claude · Trabajo 1" => T.Demo_Trabajo1,
        "Claude · Trabajo 2" => T.Demo_Trabajo2,
        "Claude · Laboratorio" => T.Demo_Laboratorio,
        "Claude · Docencia" => T.Demo_Docencia,
        "Claude · Proyectos" => T.Demo_Proyectos,
        "Google · Equipo" => T.Demo_Equipo,
        "Abrir Claude Desktop con el perfil Trabajo 1" => T.Demo_AbrirPerfilTrabajo1,
        "Abrir Claude Desktop con el perfil Trabajo 2" => T.Demo_AbrirPerfilTrabajo2,
        "Abrir Claude Desktop con el perfil Personal" => T.Demo_AbrirPerfilPersonal,
        "Abrir Claude con esta cuenta" => T.Demo_AbrirClaude,
        "Gemini semana" => T.Demo_GeminiSemana,
        "Claude y GPT: sin usar" => T.Demo_SinUsar,
        "No se ha podido leer el uso: el servicio no responde (error 503). Próximo intento a las 12:42; si sigue fallando, cada vez más espaciado (hasta 10 min)." => T.Demo_Error503,
        "Uso no disponible · se reintenta en 1 min" => T.Demo_SeReintenta,
        "Actualizado hace 25 min" => T.Demo_Actualizado,
        "Último dato de uso a las 12:16. Próximo intento a las 12:46." => T.Demo_UltimoDato,
        "Inicia sesión para ver el uso" => T.Demo_IniciaSesion,
        "El widget lee el uso con su propio inicio de sesión de Claude Code, que falta o ha caducado." => T.Demo_MotivoLogin,
        "articulo" => T.Demo_CarpetaArticulo,
        @"articulo\tex" => T.Demo_CarpetaArticuloTex,
        "web-grupo" => T.Demo_CarpetaWeb,
        "lector-datos" => T.Demo_CarpetaLector,
        "reservas" => T.Demo_CarpetaReservas,
        "encuesta" => T.Demo_CarpetaEncuesta,
        "poster-enero" => T.Demo_CarpetaPoster,
        "calibrado" => T.Demo_CarpetaCalibrado,
        "inventario" => T.Demo_CarpetaInventario,
        "clase-2" => T.Demo_CarpetaClase,
        "sensores-web" => T.Demo_CarpetaSensores,
        "Semana" => T.Uso_Semana,
        "Abrir Antigravity" => T.Comun_AbrirAntigravity,
        _ => texto,
    };
}
