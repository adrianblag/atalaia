namespace Atalaia.Estado;

/// <summary>
/// Lo que la ventana grande enseña de cada sesión y <c>demo.json</c> no trae (es del panel): su carpeta y cuándo
/// empezó. Los mismos datos que el boceto (<c>design/ventana/base/datos.js</c>), donde son las 12:41.
/// </summary>
internal static class DetallesDeDemo
{
    private static readonly Dictionary<string, (string Carpeta, TimeOnly Empezo)> Sesiones = new(StringComparer.Ordinal)
    {
        ["Revisión del artículo"] = ("articulo", new(11, 52)),
        ["Tabla de resultados"] = ("articulo", new(10, 15)),
        ["Sección de robustez"] = (@"articulo\tex", new(12, 20)),
        ["Botón destacado"] = ("web-grupo", new(9, 48)),
        ["Página de reservas"] = ("reservas", new(10, 36)),
        ["Refactor del lector de datos"] = ("lector-datos", new(12, 36)),
        ["Limpieza de datos"] = ("encuesta", new(9, 5)),
        ["Gráficas del póster"] = ("poster-enero", new(12, 1)),
        ["Script de calibrado"] = ("calibrado", new(8, 40)),
        ["Inventario de muestras"] = ("inventario", new(8, 12)),
        ["Prácticas de la semana 12"] = ("clase-2", new(11, 10)),
        ["Panel de sensores"] = ("sensores-web", new(11, 58)),
        ["Pruebas de carga"] = ("sensores-web", new(11, 20)),
    };

    public static string? Carpeta(string titulo) => Sesiones.TryGetValue(titulo, out var s) ? s.Carpeta : null;

    /// <summary>Cuánto hace que empezó.</summary>
    public static TimeSpan? Empezo(string titulo) => Sesiones.TryGetValue(titulo, out var s) ? PlazosDemo.HoraDelDemo - s.Empezo : null;
}
