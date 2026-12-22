using Atalaia.Estado;
using static Atalaia.Estado.TextosDeDemo;

namespace Atalaia.Historial;

/// <summary>El historial de <c>--demo</c>: el mismo del boceto (<c>design/ventana/base/datos.js</c>), donde son las 12:41.</summary>
internal static class HistorialDeDemo
{
    // Por cuenta: la ventana de 5 h cada media hora en las últimas 24 h, y la semanal al acabar cada uno de los últimos 14 días
    private static readonly (string Cuenta, int[] Corta, int[] Semana)[] Curvas =
    [
        ("trabajo1", [6, 13, 18, 21, 24, 30, 32, 37, 43, 48, 0, 0, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 6, 11, 15, 23, 30, 33, 39, 52, 60, 71, 6, 14, 27, 33, 37, 51, 62],
            [12, 25, 39, 44, 58, 63, 70, 4, 9, 13, 19, 24, 30, 34]),
        ("trabajo2", [1, 3, 4, 7, 9, 12, 13, 15, 18, 18, 19, 22, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3, 9, 11, 13, 16, 20, 22, 25, 27, 31, 35, 2, 3, 5, 6, 7, 9, 10, 12, 2, 8, 12, 18],
            [30, 38, 47, 52, 66, 71, 80, 88, 91, 2, 4, 6, 7, 9]),
        ("personal", [6, 16, 25, 34, 43, 53, 59, 63, 69, 78, 82, 7, 15, 23, 32, 39, 43, 52, 54, 58, 64, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            [5, 11, 18, 26, 40, 55, 61, 3, 8, 15, 22, 30, 36, 41]),
        ("google", [0, 2, 2, 3, 4, 5, 6, 6, 7, 9, 10, 10, 11, 12, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 5, 6, 9, 11, 12, 14, 15, 17, 19, 21, 21, 24, 26, 1, 1, 1, 2, 2],
            [2, 3, 3, 8, 12, 14, 15, 1, 1, 3, 5, 5, 8, 9]),
        ("laboratorio", [9, 17, 23, 30, 37, 47, 55, 62, 66, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 5, 10, 12, 14, 18, 24, 28, 33, 35, 40, 11, 19, 30, 36, 47, 52, 59, 71, 78, 91, 5, 15, 23, 33, 46, 61, 68, 78],
            [20, 33, 41, 55, 62, 74, 86, 90, 11, 19, 28, 37, 48, 57]),
        ("docencia", [2, 4, 6, 7, 7, 9, 11, 12, 14, 15, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 7, 10, 12, 14, 17, 17, 19, 20, 2, 6, 9, 10, 15, 19, 23, 27],
            [8, 8, 15, 21, 30, 30, 34, 2, 6, 9, 9, 14, 18, 22]),
        ("proyectos", [2, 3, 4, 5, 6, 8, 10, 11, 14, 15, 16, 17, 18, 19, 21, 23, 25, 26, 28, 30, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
            [40, 44, 52, 52, 60, 3, 3, 5, 9, 9, 12, 12, 15, 15]),
        ("equipo", [4, 8, 14, 20, 24, 26, 30, 35, 40, 46, 53, 58, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 4, 7, 10, 12, 14, 15, 19, 22, 24, 25, 27, 31, 33, 6, 12, 17, 23, 26, 33, 37, 44],
            [6, 10, 17, 25, 31, 38, 40, 4, 7, 12, 18, 23, 27, 31]),
    ];

    private static readonly (bool Ayer, TimeOnly Hora, string Cuenta, TipoDeApunte Tipo, string? Titulo)[] Apuntes =
    [
        (false, new(12, 40), "trabajo1", TipoDeApunte.Terminada, "Tabla de resultados"),
        (false, new(12, 39), "trabajo2", TipoDeApunte.Espera, "Página de reservas"),
        (false, new(12, 37), "docencia", TipoDeApunte.Terminada, "Prácticas de la semana 12"),
        (false, new(12, 36), "google", TipoDeApunte.Empieza, "Refactor del lector de datos"),
        (false, new(12, 34), "trabajo2", TipoDeApunte.Libre, "Botón destacado"),
        (false, new(12, 20), "trabajo1", TipoDeApunte.Empieza, "Sección de robustez"),
        (false, new(12, 1), "laboratorio", TipoDeApunte.Empieza, "Gráficas del póster"),
        (false, new(11, 58), "equipo", TipoDeApunte.Empieza, "Panel de sensores"),
        (false, new(11, 52), "trabajo1", TipoDeApunte.Empieza, "Revisión del artículo"),
        (false, new(11, 47), "laboratorio", TipoDeApunte.Uso, null),
        (false, new(10, 46), "trabajo2", TipoDeApunte.Reinicio, null),
        (false, new(10, 41), "trabajo2", TipoDeApunte.Respondida, "Página de reservas"),
        (false, new(10, 15), "trabajo1", TipoDeApunte.Empieza, "Tabla de resultados"),
        (false, new(9, 21), "trabajo1", TipoDeApunte.Reinicio, null),
        (false, new(8, 58), "personal", TipoDeApunte.SegundoPlano, null),
        (false, new(8, 40), "laboratorio", TipoDeApunte.Empieza, "Script de calibrado"),
        (true, new(23, 52), "personal", TipoDeApunte.Terminada, "Lista de la mudanza"),
        (true, new(23, 10), "personal", TipoDeApunte.Uso, null),
        (true, new(21, 34), "google", TipoDeApunte.Terminada, "Resumen del vídeo"),
    ];

    public static void Sembrar(AlmacenDeHistorial historial, TimeProvider reloj)
    {
        var ahora = reloj.GetUtcNow();
        historial.Sembrar(
            Apuntes.Select(a => new Apunte(ahora - (PlazosDemo.HoraDelDemo.ToTimeSpan() - a.Hora.ToTimeSpan()) - TimeSpan.FromDays(a.Ayer ? 1 : 0), a.Cuenta, a.Tipo)
            {
                Sesion = a.Titulo is null ? null : Dicho(a.Titulo),
                Titulo = a.Titulo is null ? null : Dicho(a.Titulo),
                Pide = a.Tipo == TipoDeApunte.Espera ? Peticion.Permiso : null,
                Ventana = a.Tipo is TipoDeApunte.Uso or TipoDeApunte.Reinicio ? SerieDeUso.Corta : null,
                Porcentaje = a.Tipo == TipoDeApunte.Uso ? 75 : null,
            }),
            Curvas.SelectMany(c =>
                c.Corta.Select((v, i) => (c.Cuenta, SerieDeUso.Corta, ahora - CurvaDeUso.Hueco * (c.Corta.Length - 1 - i), v)).Concat(
                c.Semana.Select((v, i) => (c.Cuenta, SerieDeUso.Semana, ahora - TimeSpan.FromDays(c.Semana.Length - 1 - i), v)))));
    }
}
