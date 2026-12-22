using static Atalaia.Estado.TextosDeDemo;

namespace Atalaia.Estado;

/// <summary>
/// Cuatro cuentas ficticias más que las de <c>demo.json</c>, para ver la ventana grande con ocho (<c>--demo=8</c>). Las
/// mismas que el boceto (<c>design/ventana/base/datos.js</c>).
/// </summary>
internal static class VecinasDeDemo
{
    /// <summary>Las de <c>demo.json</c>.</summary>
    public const int DeSiempre = 4;

    /// <param name="cerradas">Con todas las apps cerradas (el escenario «cerrado»).</param>
    public static IEnumerable<Cuenta> Todas(TimeProvider reloj, bool cerradas = false)
    {
        var ahora = reloj.GetUtcNow();
        yield return De("laboratorio", "Claude · Laboratorio", "Claude Team", "despacho", EstadoApp.Abierta, (78, "52 min"), (57, "vie 08:00"),
            ("Limpieza de datos", EstadoSesion.Trabajando, 41), ("Gráficas del póster", EstadoSesion.Trabajando, 8), ("Script de calibrado", EstadoSesion.Libre, 26), ("Inventario de muestras", EstadoSesion.Libre, 58));
        yield return De("docencia", "Claude · Docencia", "Claude Pro", "estudio", EstadoApp.Abierta, (27, "2 h 20 min"), (22, "mié 09:30"), ("Prácticas de la semana 12", EstadoSesion.Terminado, 4));
        yield return De("proyectos", "Claude · Proyectos", "Claude Max", "dormitorio", EstadoApp.Cerrada, (null, ""), (15, "dom 18:00"));
        yield return De("equipo", "Google · Equipo", "Google AI Ultra", "espacio", EstadoApp.Abierta, (44, "1 h 08 min"), (31, "sáb 12:00"), ("Panel de sensores", EstadoSesion.Trabajando, 17), ("Pruebas de carga", EstadoSesion.Libre, 33));

        Cuenta De(string id, string nombre, string plan, string sala, EstadoApp app, (int? V, string R) corta, (int? V, string R) semana, params (string Titulo, EstadoSesion Estado, int Hace)[] sesiones)
        {
            var google = sala == "espacio";
            return new Cuenta
            {
                Id = id, Nombre = Dicho(nombre), Plan = plan, App = google ? AppDeCuenta.Antigravity : AppDeCuenta.Claude, Sala = sala, EstadoApp = cerradas ? EstadoApp.Cerrada : app,
                Abrir = Dicho(google ? "Abrir Antigravity" : "Abrir Claude con esta cuenta"),
                Sesiones = cerradas ? [] : [.. sesiones.Select((s, i) => new Sesion
                {
                    Id = $"normal.{id}.{i}", Titulo = Dicho(s.Titulo), Estado = s.Estado, Desde = ahora - TimeSpan.FromMinutes(s.Hace),
                    Carpeta = DetallesDeDemo.Carpeta(s.Titulo) is { } carpeta ? Dicho(carpeta) : null,
                    Empezo = DetallesDeDemo.Empezo(s.Titulo) is { } hace ? ahora - hace : null,
                })],
                Uso = [Ventana(google ? "Gemini 5 h" : "5 h", corta), Ventana(google ? "Gemini semana" : "Semana", semana)],
            };
        }

        VentanaDeUso Ventana(string etiqueta, (int? V, string R) u) => new()
        {
            Etiqueta = Dicho(etiqueta), Duracion = FuenteDemo.DuracionDe(etiqueta), Porcentaje = u.V, SinEmpezar = u.V is null, Reinicio = u.V is null ? null : PlazosDemo.Instante(u.R, ahora, reloj.LocalTimeZone),
        };
    }
}
