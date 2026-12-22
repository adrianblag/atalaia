using System.Collections.Immutable;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>La ficha de estado de una tarjeta: solo «te espera» y «límite» (20-panel.js).</summary>
public enum FichaDeTarjeta { Ninguna, Espera, Limite }

/// <summary>Cómo se pinta una sesión o el indicador: el glifo y su color (las clases <c>work</c>, <c>ag</c>, <c>wait</c>, <c>free</c> y <c>done</c>).</summary>
public enum ClaseDeSesion { Trabajando, Antigravity, Espera, Libre, Terminada }

/// <summary>
/// Todo lo que enseña una tarjeta, ya escrito para un instante: el port de <c>tarjeta()</c> de pagina/20-panel.js sin
/// WPF (se prueba con los textos de demo.json). Dos modelos iguales pintan lo mismo: la tarjeta solo se rehace si cambia.
/// </summary>
public sealed record ModeloDeTarjeta
{
    public required Cuenta Cuenta { get; init; }
    public required FichaDeTarjeta Ficha { get; init; }
    public required bool Cerrada { get; init; }

    /// <summary>El texto de la ficha: «Te espera» o «Límite hasta las 14:21».</summary>
    public string? FichaTexto { get; init; }

    /// <summary>Tooltip de la ficha de límite: «En el límite: se puede volver a usar hoy a las 14:21».</summary>
    public string? FichaTooltip { get; init; }

    /// <summary>El indicador junto al nombre (trabajando o terminadas, con «×N»), si no hay ficha y la app no está cerrada.</summary>
    public IndicadorDeTarjeta? Indicador { get; init; }

    public ImmutableArray<ModeloDeSesion> Sesiones { get; init; } = [];

    /// <summary>Sin sesiones a la vista: «Claude Desktop cerrado», «En segundo plano · sin sesiones» o «Sin sesiones».</summary>
    public string? Linea { get; init; }

    /// <summary>
    /// Antigravity sin el complemento de sus conversaciones: en lugar de <see cref="Linea"/>, «Sesiones sin instalar» con
    /// un botón que lleva a su fila de Ajustes.
    /// </summary>
    public bool OfreceComplemento { get; init; }

    public ImmutableArray<ModeloDeUso> Uso { get; init; } = [];

    /// <summary>Lo que le falta a la cuenta (o lo que ha fallado), con el botón que la hace avanzar.</summary>
    public ModeloDePaso? Paso { get; init; }

    /// <summary>El aviso de dato viejo, en ámbar (texto y motivo).</summary>
    public (string Texto, string Motivo)? Aviso { get; init; }

    /// <summary>Nombre del botón del nombre para el Narrador: «Claude · Trabajo 1 (Claude Team). 2 trabajando, 1 terminada. Abrir…».</summary>
    public required string NombreAccesible { get; init; }

    /// <summary>Lo que se ve y el Narrador no tendría: el uso de cada ventana y el motivo de un error (<c>HelpText</c>).</summary>
    public required string Descripcion { get; init; }

    /// <summary>Tooltip de la tarjeta: «Abrir Claude Desktop con el perfil Trabajo 1 · Claude Team».</summary>
    public required string Tooltip { get; init; }

    /// <summary>
    /// ¿Pinta lo mismo que <paramref name="otro"/>? Compara lo que se ve, no la cuenta: una fuente que publica una
    /// instantánea nueva sin cambios no rehace la tarjeta (ni le quita el foco ni el ratón encima).
    /// </summary>
    public bool Equivale(ModeloDeTarjeta? otro) =>
        otro is not null && Cuenta.Id == otro.Cuenta.Id && Cuenta.Nombre == otro.Cuenta.Nombre && Cuenta.App == otro.Cuenta.App
        && Cuenta.Gemini == otro.Cuenta.Gemini && Ficha == otro.Ficha && Cerrada == otro.Cerrada && FichaTexto == otro.FichaTexto
        && FichaTooltip == otro.FichaTooltip && Indicador == otro.Indicador && Sesiones.SequenceEqual(otro.Sesiones) && Linea == otro.Linea
        && OfreceComplemento == otro.OfreceComplemento
        && Uso.SequenceEqual(otro.Uso) && Paso == otro.Paso && Aviso == otro.Aviso && NombreAccesible == otro.NombreAccesible
        && Descripcion == otro.Descripcion && Tooltip == otro.Tooltip;

    /// <summary>El orden de las sesiones en la tarjeta (el de <c>composition.priority</c>): espera, trabajando, terminado y libre.</summary>
    public static int Prioridad(EstadoSesion e) => e switch
    {
        EstadoSesion.Espera => 0,
        EstadoSesion.Trabajando => 1,
        EstadoSesion.Terminado => 2,
        _ => 3,
    };

    /// <summary>
    /// Los textos de un aviso de uso a esta hora, si la fuente dio sus instantes (los de demo.json vienen ya escritos):
    /// «Uso no disponible · se reintenta en 1 min» y «Actualizado hace 25 min», con su motivo (50-errores.js).
    /// </summary>
    public static ErrorDeUso ErrorAhora(ErrorDeUso e, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        if (e.Reintento is not { } reintento) return e;
        var causa = e.Causa is { Length: > 0 } c ? c : T.Uso_ErrorDesconocido;
        var proximo = reintento <= ahora ? T.Tiempo_Ahora : Textos.ALas(reintento, ahora, zona);
        return e.Tipo switch
        {
            TipoErrorUso.NoDisponible => e with
            {
                Motivo = Idiomas.Con(T.Uso_MotivoNoLeido, causa, proximo),
            },
            TipoErrorUso.Desactualizado when e.DatoDe is { } dato => e with
            {
                Texto = Idiomas.Con(e.SinRed ? T.Uso_ViejoSinConexion : "{0}",
                    ahora - dato < TimeSpan.FromMinutes(1) ? T.Uso_ActualizadoAhora : Idiomas.Con(T.Uso_Actualizado, Textos.Hace(dato, ahora))),
                Motivo = Idiomas.Con(T.Uso_MotivoViejo, Textos.ALas(dato, ahora, zona), causa, proximo),
            },
            _ => e,
        };
    }

    public static ModeloDeTarjeta De(Cuenta c, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var ag = c.App == AppDeCuenta.Antigravity;
        // Cerrada de verdad: sin app y sin sesiones (con la app cerrada solo puede haber sesiones de terminal).
        var cerrada = c.EstadoApp == EstadoApp.Cerrada && c.Sesiones.IsDefaultOrEmpty;

        var ficha = c.Tiene(EstadoSesion.Espera) ? FichaDeTarjeta.Espera : c.EnLimite ? FichaDeTarjeta.Limite : FichaDeTarjeta.Ninguna;

        IndicadorDeTarjeta? indicador = null;
        if (ficha == FichaDeTarjeta.Ninguna && !cerrada)
        {
            int w = c.Cuantas(EstadoSesion.Trabajando), t = c.Cuantas(EstadoSesion.Terminado);
            if (w > 0)
                indicador = new(ag ? "arco" : "trabajando", ag ? ClaseDeSesion.Antigravity : ClaseDeSesion.Trabajando, w,
                    ag ? Idiomas.Cuantos(w, T.Tarjeta_AgTrabajandoUna, T.Tarjeta_AgTrabajandoVarias)
                        : Idiomas.Cuantos(w, T.Tarjeta_SesionTrabajandoUna, T.Tarjeta_SesionTrabajandoVarias));
            else if (t > 0)
                indicador = new("terminado", ClaseDeSesion.Terminada, t, Idiomas.Cuantos(t, T.Tarjeta_SesionTerminadaUna, T.Tarjeta_SesionTerminadaVarias));
        }

        var sesiones = ImmutableArray<ModeloDeSesion>.Empty;
        string? linea = null;
        // Con la app cerrada solo quedan las de terminal (las de la app mueren con ella): esas se enseñan igual.
        if (!c.Sesiones.IsDefaultOrEmpty)
            sesiones = [.. c.Sesiones.Select((s, i) => (s, i)).OrderBy(x => Prioridad(x.s.Estado)).ThenBy(x => x.i)
                .Select(x => ModeloDeSesion.De(c, x.s, ahora))];
        else linea = cerrada ? Idiomas.Con(T.Tarjeta_AppCerrada, Textos.NombreDeApp(c.App))
            : c.EstadoApp == EstadoApp.SegundoPlano ? T.Tarjeta_SegundoPlano : T.Tarjeta_SinSesiones;

        var uso = c.Uso.IsDefault ? [] : c.Uso.Select(u => ModeloDeUso.De(u, ahora, zona)).ToImmutableArray();
        var error = c.Error is { } e0 ? ErrorAhora(e0, ahora, zona) : null;
        (string Texto, string Motivo)? aviso = error is { Tipo: TipoErrorUso.Desactualizado } viejo ? (viejo.Texto, viejo.Motivo) : null;
        var paso = ModeloDePaso.De(c with { Error = error });

        // Lo que se ve y el lector no tendría: el uso de cada ventana con su nivel y lo que falta o ha fallado.
        var dicho = paso is { } p ? (p.Texto, p.Motivo) : aviso;
        var descripcion = string.Join(". ", new[]
        {
            string.Join(" · ", uso.Select(u => u.Etiqueta + ": " + u.ValorAccesible + (u.ReinicioExacto is { } r ? ", " + Idiomas.Con(T.Uso_SeReinicia, r) : ""))),
            dicho is { } d ? d.Texto + (d.Motivo.Length > 0 ? ": " + d.Motivo : "") : "",
        }.Where(x => x.Length > 0));

        return new ModeloDeTarjeta
        {
            Cuenta = c,
            Ficha = ficha,
            Cerrada = cerrada,
            FichaTexto = ficha switch
            {
                FichaDeTarjeta.Espera => T.Tarjeta_TeEspera,
                FichaDeTarjeta.Limite => Textos.ConHasta(c.Limite!.Value, ahora, zona, T.Tarjeta_LimiteHastaLas, T.Tarjeta_LimiteHastaEl),
                _ => null,
            },
            FichaTooltip = ficha == FichaDeTarjeta.Limite ? Idiomas.Con(T.Tarjeta_EnElLimite, Textos.Exacto(c.Limite!.Value, ahora, zona)) : null,
            Indicador = indicador,
            Sesiones = sesiones,
            Linea = linea,
            OfreceComplemento = ag && c.Complemento == EstadoDelComplemento.SinInstalar && sesiones.IsDefaultOrEmpty,
            Uso = uso,
            Paso = paso,
            Aviso = aviso,
            NombreAccesible = $"{c.Nombre} ({c.Plan}). {Textos.Resumen(c, ahora, zona)}. {c.Abrir}",
            Descripcion = descripcion,
            Tooltip = c.Terminal ? T.Tarjeta_EnTerminalSinCuenta : c.Abrir + " · " + c.Plan,
        };
    }
}

/// <summary>El indicador corto junto al nombre: glifo, color, cuántas y su tooltip.</summary>
public sealed record IndicadorDeTarjeta(string Glifo, ClaseDeSesion Clase, int Cuantas, string Tooltip);

/// <summary>Una fila de sesión: glifo, color, título, lo de la derecha («12 min», «pide permiso», «libre», «terminó») y sus textos.</summary>
public sealed record ModeloDeSesion(string Id, string Glifo, ClaseDeSesion Clase, string Titulo, string Derecha, string Dice, string Tooltip, string NombreAccesible)
{
    public static ModeloDeSesion De(Cuenta c, Sesion s, DateTimeOffset ahora)
    {
        var ag = c.App == AppDeCuenta.Antigravity;
        var hace = Textos.Hace(s.Desde, ahora);
        var reciente = ahora - s.Desde < TimeSpan.FromMinutes(1);
        var (glifo, clase, derecha, dice) = s.Estado switch
        {
            EstadoSesion.Trabajando => (ag ? "arco" : "trabajando", ag ? ClaseDeSesion.Antigravity : ClaseDeSesion.Trabajando, hace,
                reciente ? T.Tarjeta_TrabajandoAhora : Idiomas.Con(T.Tarjeta_TrabajandoDesde, hace)),
            EstadoSesion.Espera when s.Pide == Peticion.Pregunta => ("espera", ClaseDeSesion.Espera, T.Tarjeta_TePregunta, T.Tarjeta_TePregunta),
            EstadoSesion.Espera => ("espera", ClaseDeSesion.Espera, T.Tarjeta_PidePermiso, T.Tarjeta_PidePermiso),
            EstadoSesion.Libre => ("libre", ClaseDeSesion.Libre, T.Tarjeta_Libre, T.Tarjeta_Libre),
            _ => ("terminado", ClaseDeSesion.Terminada, T.Tarjeta_Termino, reciente ? T.Tarjeta_TerminoAhora : Idiomas.Con(T.Tarjeta_TerminoHace, hace)),
        };
        // Otra versión de Claude Code que no dice su estado: el que se enseña es aproximado, y la tarjeta lo avisa.
        if (s.SinEstado)
        {
            if (s.Estado == EstadoSesion.Libre) (derecha, dice) = (T.Tarjeta_SinEstado, T.Tarjeta_SinEstado);
            dice = Idiomas.Con(T.Tarjeta_VersionSinEstado, dice);
        }
        // Antigravity no tiene enlace a una conversación: la de la app abre Antigravity, y la de agy trae su terminal.
        var ir = s.EnTerminal ? T.Tarjeta_TraerTerminal : ag ? T.Comun_AbrirAntigravity : Idiomas.Con(T.Tarjeta_AbrirSesionEn, c.Nombre);
        return new(s.Id, glifo, clase, s.Titulo, derecha, dice, $"{s.Titulo} · {dice} · {ir}", $"{s.Titulo}, {dice}. {(s.EnTerminal || ag ? ir : T.Tarjeta_AbrirSesion)}");
    }
}

/// <summary>
/// Una fila de uso: etiqueta, barra (fracción y nivel), cifra con su glifo, reinicio corto y los textos del tooltip y
/// del Narrador (<c>filaUso()</c> de la página).
/// </summary>
public sealed record ModeloDeUso(string Etiqueta, int? Porcentaje, bool SinEmpezar, string Cifra, string? GlifoNivel, string? ReinicioCorto,
    string? ReinicioExacto, string Tooltip, string ValorAccesible, string TextoAccesible)
{
    /// <summary>Sin dato: la cifra va en <c>texto-suave</c> y la barra, vacía.</summary>
    public bool SinDato => Porcentaje is null;

    public NivelDeUso Nivel => Porcentaje is int v ? BarraDeUso.NivelDe(v) : NivelDeUso.Madera;

    /// <summary>De 0 a 1 para la barra; null, sin relleno.</summary>
    public double? Fraccion => Porcentaje is int v && v > 0 ? Math.Clamp(v, 0, 100) / 100.0 : null;

    public static ModeloDeUso De(VentanaDeUso u, DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var v = u.Porcentaje;

        var corto = u.Reinicio is { } r ? Textos.ReinicioCorto(r, ahora, zona) : null;
        var exacto = u.Reinicio is { } r2 ? Textos.Exacto(r2, ahora, zona) : null;
        var rs = exacto is not null ? Idiomas.Con(T.Uso_SeReinicia, exacto) : u.SinEmpezar ? T.Uso_EmpiezaConElPrimerMensaje : "";
        var sinDato = u.SinEmpezar ? T.Uso_SinEmpezar : T.Uso_SinDatos;
        var valor = v is int a ? Idiomas.Con(a >= 90 ? T.Uso_ValorCritico : a >= 75 ? T.Uso_ValorAlto : T.Uso_Valor, a) : sinDato;
        var usado = v is int b ? Idiomas.Con(b >= 90 ? T.Uso_UsadoCritico : b >= 75 ? T.Uso_UsadoAlto : T.Uso_Usado, b) : sinDato;
        return new ModeloDeUso(
            u.Etiqueta, v, u.SinEmpezar,
            Cifra: v is int c ? Idiomas.Con(T.Uso_Cifra, c) : "—",
            GlifoNivel: v is int g ? (g >= 90 ? "critico" : g >= 75 ? "atencion" : null) : null,
            ReinicioCorto: corto,
            ReinicioExacto: exacto,
            Tooltip: $"{u.Etiqueta}: {(v is int t ? Idiomas.Con(T.Uso_Usado, t) : sinDato)}{(rs.Length > 0 ? " · " + rs : "")}",
            ValorAccesible: valor,
            TextoAccesible: usado + (rs.Length > 0 ? ", " + rs : ""));
    }
}

/// <summary>Lo que le falta a una cuenta, como lo enseñan su tarjeta y la aldea: el texto, el motivo, el glifo y el botón.</summary>
/// <param name="Boton">El rótulo; null si no hay nada que pulsar.</param>
/// <param name="NombreBoton">Para el Narrador, con el nombre de la cuenta detrás.</param>
public sealed record ModeloDePaso(PasoDeCuenta Paso, string Texto, string Motivo, string? Glifo, AccionDeCuenta Accion, string? Boton, string NombreBoton)
{
    /// <summary>Null si a la cuenta no le falta nada. «Leyendo el uso…», solo cuando de verdad se está leyendo.</summary>
    public static ModeloDePaso? De(Cuenta c) => De(c, c.Preparacion);

    /// <param name="p">Lo que le falta, si <paramref name="c"/> no lo dice (la cuenta de una ficha de Ajustes).</param>
    public static ModeloDePaso? De(Cuenta c, PreparacionDeCuenta p)
    {
        var leyendo = p.Paso == PasoDeCuenta.Leyendo && (c.Leyendo || c.SesionDeUso == SesionDeUso.Iniciada);
        return p.Acabada && !leyendo ? null
            : new(p.Paso, p.Texto, p.Motivo, p.Glifo, p.Accion, p.Boton, p.Boton is { } b ? Idiomas.Con(T.Cuenta_BotonDe, b, c.Nombre) : "");
    }
}
