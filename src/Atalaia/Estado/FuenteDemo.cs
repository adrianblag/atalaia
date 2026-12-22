using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Atalaia.Diorama;
using static Atalaia.Estado.TextosDeDemo;

namespace Atalaia.Estado;

/// <summary>
/// La fuente de <c>--demo</c>: el estado sale de un escenario de <c>demo.json</c> (<c>normal</c> al empezar).
/// Los instantes se cuentan desde que se elige el escenario: una sesión de «hace 12 min» entró en su estado hace
/// 12 minutos, y un reinicio de «1 h 40 min» llega dentro de 1 h 40 min. Luego el tiempo corre como en la app:
/// los «hace» crecen y los reinicios se acercan.
/// </summary>
public sealed class FuenteDemo : FuenteDeEstado
{
    private readonly DatosDemo _datos;
    private readonly TimeProvider _reloj;
    private readonly int _cuentas;
    private string _escenario = DatosDemo.EscenarioNormal;

    /// <param name="cuentas">Cuántas cuentas: las cuatro de <c>demo.json</c>, menos o hasta ocho (<see cref="VecinasDeDemo"/>).</param>
    public FuenteDemo(DatosDemo datos, SynchronizationContext hiloInterfaz, TimeProvider? reloj = null, int cuentas = VecinasDeDemo.DeSiempre)
        : base(Convertir(datos, DatosDemo.EscenarioNormal, reloj ?? TimeProvider.System, cuentas), hiloInterfaz)
    {
        _cuentas = cuentas;
        _datos = datos;
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <summary>Los escenarios que se ofrecen (id y nombre), como en el boceto.</summary>
    public ImmutableArray<NombreEscenario> Escenarios => _datos.Nombres;

    /// <summary>El escenario elegido.</summary>
    public string Escenario => Volatile.Read(ref _escenario);

    /// <summary>Cambia de escenario (uno desconocido es <c>normal</c>) y publica su estado, con los instantes desde ahora.</summary>
    public void CambiarEscenario(string id)
    {
        id = _datos.Escenarios.ContainsKey(id) ? id : DatosDemo.EscenarioNormal;
        Volatile.Write(ref _escenario, id);
        Publicar(Convertir(_datos, id, _reloj, _cuentas));
    }

    internal static Instantanea Convertir(DatosDemo datos, string escenario, TimeProvider reloj, int cuentas = VecinasDeDemo.DeSiempre)
    {
        var ahora = reloj.GetUtcNow();
        var zona = reloj.LocalTimeZone;
        DateTimeOffset? Instante(ReinicioDemo? r) =>
            r is null ? null : PlazosDemo.Instante(r.Corto, ahora, zona) ?? throw new FormatException($"Plazo de demo.json no válido: «{r.Corto}»");

        var suyas = datos.Escenario(escenario).Select(c => new Cuenta
        {
            Id = c.Id,
            Nombre = Dicho(c.Nombre),
            Plan = c.Plan,
            App = c.App,
            Sala = c.Sala,
            Abrir = Dicho(c.Abrir),
            EstadoApp = c.EstadoApp,
            Limite = Instante(c.Limite),
            // El id lleva el escenario: al cambiar de escenario, las sesiones son otras.
            Sesiones = [.. c.Sesiones.Select((s, i) => new Sesion
            {
                Id = $"{escenario}.{c.Id}.{i}",
                Titulo = Dicho(s.Titulo),
                Estado = s.Estado,
                Desde = ahora - TimeSpan.FromMinutes(s.Hace),
                Pide = s.Pide,
                Carpeta = DetallesDeDemo.Carpeta(s.Titulo) is { } carpeta ? Dicho(carpeta) : null,
                Empezo = DetallesDeDemo.Empezo(s.Titulo) is { } hace ? ahora - hace : null,
            })],
            Uso = [.. c.Uso.Select(u => new VentanaDeUso
            {
                Etiqueta = Dicho(u.Etiqueta),
                Duracion = DuracionDe(u.Etiqueta),
                Porcentaje = u.Valor,
                Reinicio = Instante(u.Reinicio),
                SinEmpezar = u.SinEmpezar == true,
            })],
            NotaUso = c.NotaUso is { } nota ? Dicho(nota) : null,
            Error = c.Error is { } e ? new ErrorDeUso(e.Tipo, Dicho(e.Texto), Dicho(e.Motivo)) : null,
            Gemini = c.Gemini == true,
        });
        return new Instantanea([.. suyas.Take(cuentas), .. VecinasDeDemo.Todas(reloj, cerradas: escenario == "cerrado").Take(cuentas - VecinasDeDemo.DeSiempre)]);
    }

    /// <summary>La duración de una ventana de demo.json, que solo trae la etiqueta (siempre en español: antes de traducirla).</summary>
    internal static DuracionDeVentana DuracionDe(string etiqueta) =>
        etiqueta.EndsWith("5 h", StringComparison.Ordinal) ? DuracionDeVentana.CincoHoras
        : etiqueta.EndsWith("semana", StringComparison.OrdinalIgnoreCase) ? DuracionDeVentana.Semana
        : DuracionDeVentana.Otra;
}

/// <summary>
/// Los plazos de <c>demo.json</c> (el campo <c>corto</c> de un reinicio o de un límite) como instantes:
/// «1 h 40 min» o «25 min» (dentro de ese tiempo), «14:21» (una hora de hoy en el día del demo) y «lun 10:00»
/// (el próximo lunes a esa hora; nunca hoy, que el panel escribiría como cuenta atrás).
/// </summary>
internal static partial class PlazosDemo
{
    /// <summary>
    /// La hora a la que están escritos los datos del demo: sus «hoy a las 14:21» van con «1 h 40 min». Una hora de
    /// hoy («14:21») se pasa a un plazo desde esta hora, para que cuadre con los reinicios de la misma cuenta.
    /// </summary>
    public static readonly TimeOnly HoraDelDemo = new(12, 41);

    // En el orden de DayOfWeek, sin tildes («mié» y «sáb» se leen sin ellas).
    private static readonly string[] Dias = ["dom", "lun", "mar", "mie", "jue", "vie", "sab"];

    [GeneratedRegex(@"^(?:(?<h>\d{1,3}) h (?<m>\d{2}) min|(?<min>\d{1,4}) min)$", RegexOptions.CultureInvariant)]
    private static partial Regex Dentro();

    [GeneratedRegex(@"^(?:(?<dia>\p{L}{3}) )?(?<hh>\d{1,2}):(?<mm>\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex DiaYHora();

    /// <summary>El instante de un plazo, contado desde <paramref name="ahora"/>; null si el texto no es un plazo.</summary>
    public static DateTimeOffset? Instante(string corto, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        if (Dentro().Match(corto) is { Success: true } d)
        {
            if (d.Groups["min"].Success) return ahora + TimeSpan.FromMinutes(int.Parse(d.Groups["min"].ValueSpan));
            int h = int.Parse(d.Groups["h"].ValueSpan), min = int.Parse(d.Groups["m"].ValueSpan);
            return min > 59 ? null : ahora + new TimeSpan(h, min, 0);
        }
        if (DiaYHora().Match(corto) is not { Success: true } m) return null;
        int hh = int.Parse(m.Groups["hh"].ValueSpan), mm = int.Parse(m.Groups["mm"].ValueSpan);
        if (hh > 23 || mm > 59) return null;
        var hora = new TimeOnly(hh, mm);
        if (!m.Groups["dia"].Success) return ahora + (hora.ToTimeSpan() - HoraDelDemo.ToTimeSpan());

        var dia = Array.IndexOf(Dias, m.Groups["dia"].Value.Replace('á', 'a').Replace('é', 'e'));
        if (dia < 0) return null;
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(ahora, zona).DateTime);
        for (var i = 1; i <= 7; i++)
        {
            var fecha = hoy.AddDays(i);
            if ((int)fecha.DayOfWeek != dia) continue;
            var local = fecha.ToDateTime(hora);
            return new DateTimeOffset(local, zona.GetUtcOffset(local));
        }
        return null;
    }
}
