using Atalaia.Aldea;
using Atalaia.Estado;
using Atalaia.Historial;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.VentanaGrande;

// Lo que dicen los carteles y el tablón, ya en palabras. Sin interfaz: la vista solo lo pinta, y solo si ha cambiado.

/// <summary>De qué color va el estado de una cuenta.</summary>
internal enum TonoDeEstado { Espera, Limite, Claude, Antigravity, Suave }

/// <summary>El estado de una cuenta en dos palabras. «Te espera» y «Límite» van en ficha; los demás, en letra.</summary>
internal sealed record EstadoDicho(string Texto, string? Glifo, TonoDeEstado Tono)
{
    public static EstadoDicho De(Cuenta c, bool corto, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        int n = c.Cuantas(EstadoSesion.Espera), t = c.Cuantas(EstadoSesion.Trabajando);
        switch (Vecindario.EstadoDe(c))
        {
            case EstadoDeCasa.Espera: return new(n > 1 ? Idiomas.Con(T.Aldea_TeEsperan, n) : T.Aldea_TeEspera, "ficha-espera", TonoDeEstado.Espera);
            case EstadoDeCasa.Limite:
                var l = c.Limite!.Value;
                return new(corto ? Idiomas.Con(T.Aldea_LimiteCorto, Textos.LimiteCorto(l, ahora, zona)) : Textos.ConHasta(l, ahora, zona, T.Tarjeta_LimiteHastaLas, T.Tarjeta_LimiteHastaEl), "ficha-limite", TonoDeEstado.Limite);
            case EstadoDeCasa.Trabajando:
                var ag = c.App == AppDeCuenta.Antigravity;
                return new(t > 1 ? Idiomas.Con(T.Aldea_TrabajandoVarias, t) : T.Aldea_Trabajando, ag ? "arco" : "trabajando", ag ? TonoDeEstado.Antigravity : TonoDeEstado.Claude);
            case EstadoDeCasa.Libre: return new(T.Aldea_Libre, "libre", TonoDeEstado.Suave);
            case EstadoDeCasa.Duerme: return new(c.EstadoApp == EstadoApp.SegundoPlano ? T.Aldea_SegundoPlano : T.Aldea_Abierta, null, TonoDeEstado.Suave);
            default: return new(T.Aldea_Cerrada, null, TonoDeEstado.Suave);
        }
    }

    /// <summary>Lo mismo dentro de una frase, para el Narrador.</summary>
    public static string Hablado(Cuenta c, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        int n = c.Cuantas(EstadoSesion.Espera), t = c.Cuantas(EstadoSesion.Trabajando);
        return Vecindario.EstadoDe(c) switch
        {
            EstadoDeCasa.Espera => n > 1 ? Idiomas.Con(T.Aldea_DichoEsperanVarias, n) : T.Aldea_DichoTeEspera,
            EstadoDeCasa.Limite => Textos.ConHasta(c.Limite!.Value, ahora, zona, T.Resumen_EnElLimiteHastaLas, T.Resumen_EnElLimiteHastaEl),
            EstadoDeCasa.Trabajando => Idiomas.Cuantos(t, T.Tarjeta_SesionTrabajandoUna, T.Tarjeta_SesionTrabajandoVarias),
            EstadoDeCasa.Libre => T.Aldea_DichoLibre,
            EstadoDeCasa.Duerme => c.EstadoApp == EstadoApp.SegundoPlano ? T.Aldea_DichoSegundoPlano : T.Aldea_DichoAbierta,
            _ => T.Aldea_DichoCerrada,
        };
    }
}

/// <summary>Un renglón de sesión.</summary>
/// <param name="Tinta">El color de su glifo.</param>
/// <param name="Derecha">«12 min», «pide permiso», «libre».</param>
/// <param name="Detalle">Su segunda línea; null, sin ella.</param>
/// <param name="Mas">Cuántas sesiones más hay detrás («+2»), en el cartel bajo.</param>
internal sealed record Renglon(string Id, string Glifo, string Tinta, string Titulo, string Derecha, string? Detalle, bool Espera, bool Pasado, int Mas, string Tooltip, string Accesible)
{
    public static Renglon De(Cuenta c, Sesion s, bool detalle, int mas, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var m = ModeloDeSesion.De(c, s, ahora);
        return new(s.Id, m.Glifo, TarjetaDeCuenta.ColorDeClase(m.Clase), s.Titulo, m.Derecha, detalle ? DetalleDe(c, s, true, ahora, zona) : null,
            s.Estado == EstadoSesion.Espera, false, mas, m.Tooltip + "\n" + DetalleDe(c, s, true, ahora, zona), m.NombreAccesible);
    }

    /// <summary>Dónde y desde cuándo: «articulo · desde las 11:52». Lo que no se sabe no se dice.</summary>
    public static string DetalleDe(Cuenta c, Sesion s, bool conHora, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var partes = new List<string>(2);
        if (s.Carpeta is { Length: > 0 } carpeta && !string.Equals(carpeta, s.Titulo, StringComparison.OrdinalIgnoreCase)) partes.Add(carpeta);
        if (conHora && s.Empezo is { } empezo) partes.Add(Idiomas.Con(Frases.Local(empezo, zona).Date == Frases.Local(ahora, zona).Date ? T.Aldea_DesdeLas : T.Aldea_DesdeEl, Frases.Cuando(empezo, ahora, zona)));
        if (partes.Count > 0) return string.Join(" · ", partes);
        return s.EnTerminal ? T.Aldea_EnTerminal : c.App == AppDeCuenta.Antigravity ? T.Aldea_EnAntigravity : T.Aldea_EnClaude;
    }
}

/// <summary>Todo lo que dice el cartel de una casa.</summary>
internal sealed record ModeloDeCartel(string Id, string Nombre, Reparto Reparto, bool Amplio, CartelDeParcela Sitio, EstadoDicho Estado, string? SinSesiones, string? Otras,
    bool ConReinicio, int AltoDeGrafica, string Accesible)
{
    public required IReadOnlyList<Renglon> Sesiones { get; init; }

    /// <summary>Lo último que pasó en la cuenta: llena el cartel de quien tiene pocas sesiones.</summary>
    public required IReadOnlyList<Renglon> Antes { get; init; }

    public required IReadOnlyList<ModeloDeUso> Uso { get; init; }

    public required int?[] Dia { get; init; }

    public bool Equals(ModeloDeCartel? o) => o is not null && Id == o.Id && Nombre == o.Nombre && Reparto == o.Reparto && Amplio == o.Amplio && Sitio == o.Sitio && Estado == o.Estado
        && SinSesiones == o.SinSesiones && Otras == o.Otras && ConReinicio == o.ConReinicio && AltoDeGrafica == o.AltoDeGrafica && Accesible == o.Accesible
        && Sesiones.SequenceEqual(o.Sesiones) && Antes.SequenceEqual(o.Antes) && Uso.SequenceEqual(o.Uso) && Dia.SequenceEqual(o.Dia);

    public override int GetHashCode() => HashCode.Combine(Id, Nombre, Estado, Accesible);

    /// <param name="pui">DIP por píxel de interfaz: lo que ocupa la gráfica.</param>
    public static ModeloDeCartel De(Cuenta c, Trazado trazado, Parcela parcela, AlmacenDeHistorial historial, double pui, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var t = parcela.Cartel;
        var orden = Orden(c);
        var uso = UsoCorto(c, ahora, zona);
        var fila = trazado.Reparto == Reparto.Fila;
        var bajo = trazado.Reparto == Reparto.Bajo;
        var caben = bajo ? Math.Min(1, orden.Count) : Math.Min(t.Sesiones, orden.Count);
        IReadOnlyList<Renglon> sesiones, antes = [];
        if (bajo) sesiones = [.. orden.Take(1).Select(s => Renglon.De(c, s, false, orden.Count - 1, ahora, zona))];
        else
            sesiones = [.. orden.Take(caben).Select(s =>
            {
                var r = Renglon.De(c, s, true, 0, ahora, zona);
                return t.Junto ? r with { Detalle = r.Derecha + " · " + Renglon.DetalleDe(c, s, false, ahora, zona), Derecha = "" } : r;
            })];
        if (fila && caben == orden.Count)
        {
            var sobra = Math.Max(0, (int)Math.Floor((t.Hueco - (t.AltoDeGrafica > 0 ? 24 + t.AltoDeGrafica * pui : 0) - 4) / Trazado.AltoDeSesion));
            var titulos = orden.Select(s => s.Titulo).ToHashSet(StringComparer.Ordinal);
            antes = [.. Frases.DelUltimoAlPrimero(historial.Bitacora)
                // «Pide permiso» solo vale mientras espera, y entonces ya está arriba
                .Where(a => a.Cuenta == c.Id && a.Tipo != TipoDeApunte.Espera && (a.Titulo is null || !titulos.Contains(a.Titulo))).Take(Math.Min(sobra, orden.Count > 0 ? 1 : 2))
                .Select(a => new Renglon("", Frases.Glifo(a.Tipo), "texto-tenue", Frases.ConMayuscula(Frases.De(a, a.Titulo, zona)), Frases.CuandoCorto(a.Instante, ahora, zona), null, false, true, 0, "", ""))];
        }
        var estado = Vecindario.EstadoDe(c);
        return new ModeloDeCartel(c.Id, c.Nombre, trazado.Reparto, trazado.Amplio, t,
            EstadoDicho.De(c, corto: trazado.Reparto != Reparto.AlLado || t.Css < 250, ahora, zona),
            orden.Count > 0 ? null : estado == EstadoDeCasa.Duerme && c.EstadoApp == EstadoApp.SegundoPlano ? T.Aldea_Durmiendo : T.Aldea_SinSesiones,
            !bajo && caben < orden.Count ? Idiomas.Cuantos(orden.Count - caben, T.Aldea_UnaSesionMas, T.Aldea_SesionesMas) : null,
            ConReinicio: bajo ? trazado.Amplio : t.Css >= (fila ? 236 : 230),
            AltoDeGrafica: t.AltoDeGrafica > (fila ? 8 : 0) ? t.AltoDeGrafica : 0,
            $"{c.Nombre}: {EstadoDicho.Hablado(c, ahora, zona)}{(orden.Count > 0 ? ". " + orden[0].Titulo : "")}. {string.Join(", ", uso.Select(u => u.Etiqueta + " " + u.ValorAccesible))}")
        {
            Sesiones = sesiones,
            Antes = antes,
            Uso = uso,
            Dia = historial.UltimoDia(c.Id, SerieDeUso.Corta),
        };
    }

    public static IReadOnlyList<Sesion> Orden(Cuenta c) =>
        c.Sesiones.IsDefaultOrEmpty ? [] : [.. c.Sesiones.OrderBy(s => ModeloDeTarjeta.Prioridad(s.Estado))];

    /// <summary>Las dos ventanas de una cuenta, con la etiqueta corta: la primera de 5 h y la primera semanal. Sin dato, un guion.</summary>
    public static IReadOnlyList<ModeloDeUso> UsoCorto(Cuenta c, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var todas = c.Uso.IsDefault ? [] : c.Uso;
        var corta = todas.FirstOrDefault(u => u.EsCorta) ?? new VentanaDeUso { Etiqueta = T.Uso_5h, Duracion = DuracionDeVentana.CincoHoras };
        var semana = todas.FirstOrDefault(u => u.EsSemanal) ?? new VentanaDeUso { Etiqueta = T.Uso_Semana, Duracion = DuracionDeVentana.Semana };
        return [ModeloDeUso.De(corta, ahora, zona) with { Etiqueta = T.Uso_5h }, ModeloDeUso.De(semana, ahora, zona) with { Etiqueta = T.Uso_SemanaCorta }];
    }
}

/// <summary>Las frases de la bitácora y de las fechas.</summary>
internal static class Frases
{

    public static IEnumerable<Apunte> DelUltimoAlPrimero(System.Collections.Immutable.ImmutableList<Apunte> bitacora)
    {
        for (var i = bitacora.Count - 1; i >= 0; i--) yield return bitacora[i];
    }

    public static DateTime Local(DateTimeOffset t, TimeZoneInfo zona) => TimeZoneInfo.ConvertTime(t, zona).DateTime;

    public static string Hora(DateTimeOffset t, TimeZoneInfo zona) => Textos.HoraCorta(Local(t, zona));

    // En español, Windows abrevia septiembre como «sept»: tres letras, como los demás meses
    public static string DiaCorto(DateTime dia) => Idiomas.Con(T.Fecha_DiaCorto, dia.Day, Idiomas.Cultura.DateTimeFormat.AbbreviatedMonthNames[dia.Month - 1][..3]);

    /// <summary>«11:52» si es hoy; si no, «lun 11:52» o, de hace más de una semana, «3 dic».</summary>
    public static string Cuando(DateTimeOffset t, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var (dia, hoy) = (Local(t, zona).Date, Local(ahora, zona).Date);
        return dia == hoy ? Hora(t, zona) : (hoy - dia).TotalDays < 7 ? Idiomas.Con(T.Fecha_DiaYHora, Textos.DiaDeLaSemanaCorto(dia.DayOfWeek), Hora(t, zona)) : DiaCorto(dia);
    }

    /// <summary>«11:52», «ayer», «lun» o «3 dic».</summary>
    public static string CuandoCorto(DateTimeOffset t, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var (dia, hoy) = (Local(t, zona).Date, Local(ahora, zona).Date);
        return (hoy - dia).TotalDays switch { <= 0 => Hora(t, zona), 1 => T.Fecha_AyerCorto, < 7 => Textos.DiaDeLaSemanaCorto(dia.DayOfWeek), _ => DiaCorto(dia) };
    }

    /// <summary>El rótulo de un día de la bitácora: «Ayer», «Lunes» o «Lunes 30 nov».</summary>
    public static string Dia(DateTime dia, DateTime hoy)
    {
        var nombre = ConMayuscula(Idiomas.Cultura.DateTimeFormat.DayNames[(int)dia.DayOfWeek]);
        return (hoy - dia).TotalDays switch
        {
            1 => T.Fecha_Ayer,
            > 1 and < 7 => nombre,
            _ => Idiomas.Con(T.Fecha_DiaLargo, nombre, DiaCorto(dia)),
        };
    }

    public static string De(Apunte a, string? titulo, TimeZoneInfo zona)
    {
        var x = titulo is { Length: > 0 } ? Idiomas.Con(T.Bitacora_Cita, titulo) : T.Bitacora_UnaSesion;
        var semana = a.Ventana == SerieDeUso.Semana;
        switch (a.Tipo)
        {
            case TipoDeApunte.Empieza: return Idiomas.Con(T.Bitacora_Empezo, x);
            case TipoDeApunte.Espera: return Idiomas.Con(a.Pide == Peticion.Pregunta ? T.Bitacora_TePregunta : T.Bitacora_PidePermiso, x);
            case TipoDeApunte.Respondida: return Idiomas.Con(T.Bitacora_Respondiste, x);
            case TipoDeApunte.Terminada: return Idiomas.Con(T.Bitacora_Termino, x);
            case TipoDeApunte.Libre: return titulo is { Length: > 0 } ? Idiomas.Con(T.Bitacora_QuedoLibre, x) : T.Bitacora_UnaQuedoLibre;
            case TipoDeApunte.Limite:
                var llego = a.Ventana == SerieDeUso.Corta ? T.Bitacora_Limite5h : semana ? T.Bitacora_LimiteSemana : T.Bitacora_Limite;
                return a.Hasta is { } h
                    ? Idiomas.Con(Local(h, zona).Date == Local(a.Instante, zona).Date ? T.Bitacora_SigueALas : T.Bitacora_SigueEl, llego, Cuando(h, a.Instante, zona))
                    : llego;
            case TipoDeApunte.Uso: return Idiomas.Con(semana ? T.Bitacora_UsoSemana : T.Bitacora_Uso5h, a.Porcentaje);
            case TipoDeApunte.Reinicio: return semana ? T.Bitacora_ReinicioSemana : T.Bitacora_Reinicio5h;
            case TipoDeApunte.SegundoPlano: return T.Bitacora_SegundoPlano;
            default: return T.Bitacora_Cerrada;
        }
    }

    public static string ConMayuscula(string t) => t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t[1..];

    public static string Glifo(TipoDeApunte tipo) => tipo switch
    {
        TipoDeApunte.Empieza => "trabajando",
        TipoDeApunte.Espera => "espera",
        TipoDeApunte.Respondida or TipoDeApunte.Terminada => "terminado",
        TipoDeApunte.Reinicio => "reinicio",
        TipoDeApunte.Uso => "atencion",
        TipoDeApunte.Limite => "critico",
        _ => "libre",
    };

    public static string Tinta(TipoDeApunte tipo) => tipo switch
    {
        TipoDeApunte.Empieza => "sesion-trabajando",
        TipoDeApunte.Espera => "sesion-espera",
        TipoDeApunte.Uso => "uso-ambar-texto",
        TipoDeApunte.Limite => "uso-rojo-texto",
        _ => "texto-tenue",
    };

    /// <summary>El resumen de la barra de título: «3 agentes trabajando · 1 te espera».</summary>
    public static string Resumen(IEnumerable<Cuenta> cuentas)
    {
        int t = 0, e = 0;
        foreach (var c in cuentas) (t, e) = (t + c.Cuantas(EstadoSesion.Trabajando), e + c.Cuantas(EstadoSesion.Espera));
        return (t > 0 ? Idiomas.Cuantos(t, T.Barra_AgenteTrabajandoUno, T.Barra_AgenteTrabajandoVarios) : T.Barra_NadieTrabajando)
            + (e > 0 ? " · " + Idiomas.Cuantos(e, T.Barra_TeEsperaUno, T.Barra_TeEsperaVarios) : "");
    }
}
