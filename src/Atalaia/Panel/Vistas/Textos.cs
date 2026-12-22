using Atalaia.Estado;
using Atalaia.Idioma;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// Los textos del panel a partir de los instantes del estado, como los escribe el boceto (pagina/20-panel.js y los datos
/// de demo.json): «12 min», «1 h 40 min», «jue 07:59», «hoy a las 14:21», «el jueves 10 de diciembre a las 07:59». Todo
/// en la zona horaria que se le da (la del equipo en la app; fija en las pruebas) y en el idioma de la app.
/// </summary>
public static class Textos
{
    /// <summary>El espacio duro de <c>hace()</c> en la página: «12 min» no se parte.</summary>
    public const char Duro = ' ';


    /// <summary>
    /// Hace cuánto (sesiones): «ahora» por debajo de un minuto, «12 min» y «1 h 05 min», con espacios duros. Los minutos
    /// se cuentan enteros hacia abajo, como <c>hace()</c> de la página.
    /// </summary>
    public static string Hace(TimeSpan t)
    {
        var m = (long)Math.Floor(t.TotalMinutes);
        if (m < 1) return T.Tiempo_Ahora;
        if (m < 60) return Idiomas.Con(T.Tiempo_HaceMin, m);
        return Idiomas.Con(T.Tiempo_HaceHorasMin, m / 60, m % 60);
    }

    /// <summary>Hace cuánto desde <paramref name="desde"/> hasta <paramref name="ahora"/>.</summary>
    public static string Hace(DateTimeOffset desde, DateTimeOffset ahora) => Hace(ahora - desde);

    /// <summary>
    /// Cuánto falta (cuenta atrás de un reinicio): «25 min», «1 h 40 min», «3 h 05 min». Los minutos se redondean hacia
    /// arriba (a falta de 30 s aún queda «1 min»); lo pasado es «ahora».
    /// </summary>
    public static string Falta(TimeSpan t)
    {
        if (t <= TimeSpan.Zero) return T.Tiempo_Ahora;
        var m = (long)Math.Ceiling(t.TotalMinutes);
        return m < 60 ? Idiomas.Con(T.Tiempo_Min, m) : Idiomas.Con(T.Tiempo_HorasMin, m / 60, m % 60);
    }

    /// <summary>
    /// Un reinicio en corto (la columna ⟲): la cuenta atrás si cae hoy o dentro de menos de 5 h (la ventana de 5 h que
    /// cruza la medianoche), y si no, el día y la hora: «jue 07:59».
    /// </summary>
    public static string ReinicioCorto(DateTimeOffset instante, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var (local, hoy) = (Local(instante, zona), Local(ahora, zona));
        return local.Date == hoy.Date || instante - ahora < TimeSpan.FromHours(5) ? Falta(instante - ahora) : DiaYHora(local);
    }

    /// <summary>El fin de un límite en corto: «14:21» si es hoy y «lun 10:00» si no (para <see cref="ConHasta"/>).</summary>
    public static string LimiteCorto(DateTimeOffset instante, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var (local, hoy) = (Local(instante, zona), Local(ahora, zona));
        return local.Date == hoy.Date ? HoraCorta(local) : DiaYHora(local);
    }

    /// <summary>La frase de un límite según acabe hoy («… hasta las {0}») u otro día («… hasta el {0}»).</summary>
    public static string ConHasta(DateTimeOffset limite, DateTimeOffset ahora, TimeZoneInfo zona, string hoy, string otroDia) =>
        Idiomas.Con(Local(limite, zona).Date == Local(ahora, zona).Date ? hoy : otroDia, LimiteCorto(limite, ahora, zona));

    /// <summary>El instante entero (tooltips y Narrador): «hoy a las 14:21», «mañana a las 07:59» o «el jueves 10 de diciembre a las 07:59».</summary>
    public static string Exacto(DateTimeOffset instante, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var (local, hoy) = (Local(instante, zona), Local(ahora, zona));
        if (local.Date == hoy.Date) return Idiomas.Con(T.Fecha_HoyALas, Hora(local));
        if (local.Date == hoy.Date.AddDays(1)) return Idiomas.Con(T.Fecha_MananaALas, Hora(local));
        var formato = Idiomas.Cultura.DateTimeFormat;
        return Idiomas.Con(T.Fecha_ElDiaALas, formato.DayNames[(int)local.DayOfWeek], local.Day, formato.MonthNames[local.Month - 1], Hora(local));
    }

    /// <summary>«a las 12:16» si es hoy; si no, el instante entero («mañana a las 07:59», «el jueves 10 de diciembre a las 07:59»).</summary>
    public static string ALas(DateTimeOffset instante, DateTimeOffset ahora, TimeZoneInfo zona) =>
        Local(instante, zona).Date == Local(ahora, zona).Date ? Idiomas.Con(T.Fecha_ALas, Hora(Local(instante, zona))) : Exacto(instante, ahora, zona);

    /// <summary>El nombre de la app de una cuenta, como en «Claude Desktop cerrado».</summary>
    public static string NombreDeApp(AppDeCuenta app) => app == AppDeCuenta.Antigravity ? "Antigravity" : "Claude Desktop";

    /// <summary>El nombre corto de una cuenta de Claude: «Trabajo 1» de «Claude · Trabajo 1».</summary>
    /// <summary>El nombre de una habitación (<c>SALAS</c> de 40-pantallas.js); las demás, con la primera en mayúscula.</summary>
    public static string Sala(string id) => id switch
    {
        "estudio" => T.Sala_Estudio,
        "despacho" => T.Sala_Despacho,
        "dormitorio" => T.Sala_Dormitorio,
        "espacio" => T.Sala_Espacio,
        "" => "",
        _ => char.ToUpperInvariant(id[0]) + id[1..],
    };

    public static string NombreCorto(string nombre) => nombre.StartsWith("Claude · ", StringComparison.Ordinal) ? nombre["Claude · ".Length..] : nombre;

    /// <summary>
    /// Lo que pasa en una cuenta en una frase (para el Narrador): «Claude Desktop cerrado», «En segundo plano, sin
    /// sesiones» o «1 sesión te espera, 1 trabajando, 1 libre» (<c>resumen()</c> de la página).
    /// </summary>
    public static string Resumen(Cuenta c, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        if (c.Sesiones.IsDefaultOrEmpty && c.EstadoApp == EstadoApp.Cerrada) return Idiomas.Con(T.Resumen_Cerrado, NombreDeApp(c.App));
        if (c.Sesiones.IsDefaultOrEmpty) return c.EstadoApp == EstadoApp.SegundoPlano ? T.Resumen_SegundoPlano : T.Resumen_SinSesiones;
        var partes = new List<string>(5);
        if (c.Limite is { } limite) partes.Add(ConHasta(limite, ahora, zona, T.Resumen_EnElLimiteHastaLas, T.Resumen_EnElLimiteHastaEl));
        int e = c.Cuantas(EstadoSesion.Espera), w = c.Cuantas(EstadoSesion.Trabajando), t = c.Cuantas(EstadoSesion.Terminado), l = c.Cuantas(EstadoSesion.Libre);
        if (e > 0) partes.Add(Idiomas.Cuantos(e, T.Resumen_EsperaUna, T.Resumen_EsperaVarias));
        if (w > 0) partes.Add(Idiomas.Con(T.Resumen_Trabajando, w));
        if (t > 0) partes.Add(Idiomas.Cuantos(t, T.Resumen_TerminadaUna, T.Resumen_TerminadaVarias));
        if (l > 0) partes.Add(Idiomas.Cuantos(l, T.Resumen_LibreUna, T.Resumen_LibreVarias));
        return string.Join(", ", partes);
    }

    private static DateTime Local(DateTimeOffset instante, TimeZoneInfo zona) => TimeZoneInfo.ConvertTime(instante, zona).DateTime;

    /// <summary>«07:59», o «7:59 AM» si Windows va de 12 en 12 y la app está en inglés (dentro de una frase).</summary>
    private static string Hora(DateTime local) =>
        Idiomas.DoceHoras ? local.ToString("h:mm tt", Idiomas.Cultura) : $"{local.Hour:00}:{local.Minute:00}";

    /// <summary>La hora en columnas y fichas, donde no hay sitio: con 12 horas, «7:59a» y «7:59p».</summary>
    internal static string HoraCorta(DateTime local) =>
        Idiomas.DoceHoras ? local.ToString("h:mm", Idiomas.Cultura) + (local.Hour < 12 ? "a" : "p") : Hora(local);

    /// <summary>«jue», «Thu».</summary>
    internal static string DiaDeLaSemanaCorto(DayOfWeek dia) => Idiomas.Cultura.DateTimeFormat.AbbreviatedDayNames[(int)dia];

    private static string DiaYHora(DateTime local) => Idiomas.Con(T.Fecha_DiaYHora, DiaDeLaSemanaCorto(local.DayOfWeek), HoraCorta(local));
}
