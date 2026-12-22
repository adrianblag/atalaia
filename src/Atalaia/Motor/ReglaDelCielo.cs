using Atalaia.Diorama;

namespace Atalaia.Motor;

/// <summary>
/// El cielo por la hora local (ESQUEMA §10), el port de <c>cielo()</c> y <c>solDel()</c> de <c>pagina/10-motor.js</c>.
/// No depende del tema. La zona horaria se recibe (la del <see cref="TimeProvider"/>) para poder probarla.
/// </summary>
public static class ReglaDelCielo
{
    /// <summary>Lo que se busca hacia delante el próximo cambio: dos días, en pasos de un minuto.</summary>
    private const int MinutosBuscados = 2 * 24 * 60;

    /// <summary>El cielo en un instante, con la hora local de <paramref name="zona"/>.</summary>
    public static Cielo En(HorarioDelCielo horario, DateTimeOffset instante, TimeZoneInfo zona)
    {
        var (sale, pone) = SolDelDia(horario, instante, zona);
        var local = TimeZoneInfo.ConvertTime(instante, zona);
        // Minuto local en hora estándar: la tabla no lleva horario de verano.
        var min = local.Hour * 60 + local.Minute - (zona.IsDaylightSavingTime(instante) ? 60 : 0);
        if (min < sale - horario.Alba.Antes || min >= pone + horario.Ocaso.Despues) return Cielo.Noche;
        if (min < sale + horario.Alba.Despues || min >= pone - horario.Ocaso.Antes) return Cielo.Atardecer;
        return Cielo.Dia;
    }

    /// <summary>
    /// El primer minuto en punto después de <paramref name="instante"/> con otro cielo, o null si no cambia en dos días.
    /// El minuto local es entero, así que el cambio llega como mucho un minuto tarde (la página sondea cada minuto).
    /// </summary>
    public static DateTimeOffset? ProximoCambio(HorarioDelCielo horario, DateTimeOffset instante, TimeZoneInfo zona)
    {
        var ahora = En(horario, instante, zona);
        // El siguiente minuto en punto (en UTC coincide con el local: las zonas van por minutos enteros).
        var paso = instante.AddTicks(-(instante.UtcTicks % TimeSpan.TicksPerMinute)).AddMinutes(1);
        for (var i = 0; i < MinutosBuscados; i++, paso = paso.AddMinutes(1))
            if (En(horario, paso, zona) != ahora) return paso;
        return null;
    }

    /// <summary>
    /// Salida y puesta del sol del día (minutos desde las 00:00, en hora estándar y sin redondear): interpolación lineal
    /// entre el día 15 más reciente no posterior y el siguiente, con el tiempo real transcurrido, como la página.
    /// </summary>
    internal static (double Sale, double Pone) SolDelDia(HorarioDelCielo horario, DateTimeOffset instante, TimeZoneInfo zona)
    {
        var local = TimeZoneInfo.ConvertTime(instante, zona);
        var a = Medianoche(local.Year, local.Month, zona);
        if (instante < a) a = Medianoche(local.Year, local.Month - 1, zona);
        var mesA = TimeZoneInfo.ConvertTime(a, zona);
        var b = Medianoche(mesA.Year, mesA.Month + 1, zona);
        var f = (instante - a).TotalMilliseconds / (b - a).TotalMilliseconds;
        var m0 = horario.Meses[mesA.Month - 1];
        var m1 = horario.Meses[TimeZoneInfo.ConvertTime(b, zona).Month - 1];
        double Minutos(TimeOnly h) => h.Hour * 60 + h.Minute;
        return (Minutos(m0.Salida) + (Minutos(m1.Salida) - Minutos(m0.Salida)) * f,
                Minutos(m0.Puesta) + (Minutos(m1.Puesta) - Minutos(m0.Puesta)) * f);
    }

    /// <summary>Las 00:00 locales del día 15 del mes dado (el mes puede salirse de 1-12, como en <c>new Date(y, m, 15)</c>).</summary>
    private static DateTimeOffset Medianoche(int anio, int mes, TimeZoneInfo zona)
    {
        var primero = new DateTime(anio, 1, 1).AddMonths(mes - 1);
        var local = new DateTime(primero.Year, primero.Month, 15, 0, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zona.GetUtcOffset(local));
    }
}
