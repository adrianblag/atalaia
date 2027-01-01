using System.Collections.Immutable;
using Atalaia.Diorama;
using Atalaia.Informe;

namespace Atalaia.Ajustes;

// Los ajustes de la app (Ajustes del panel), inmutables: cada cambio es un AjustesApp nuevo que el almacén guarda
// en ajustes.json y avisa (AlmacenDeAjustes). Lo que no está en el archivo vale lo de por defecto.
// Las operaciones (ConNombre, Mover…) devuelven ajustes nuevos y no tocan el disco: se usan dentro de
// AlmacenDeAjustes.Cambiar, que es quien guarda.

/// <summary>
/// Cuándo se mueve el pixel art (ESQUEMA §13): siempre, lo que diga Windows o nunca. Es el ajuste guardado y lo que lee
/// el reloj único del motor (<c>IOpcionDeAnimaciones</c>): un solo enum para los dos.
/// </summary>
public enum ModoAnimaciones
{
    Siempre,

    /// <summary>Lo que diga Windows (<c>SPI_GETCLIENTAREAANIMATION</c>). Es el valor por defecto.</summary>
    ComoWindows,

    Nunca,
}

/// <summary>Qué abre el atajo (Ajustes, «Qué abre»).</summary>
public enum QueAbre
{
    /// <summary>El panel, una vez o las que sean.</summary>
    Panel,

    /// <summary>Una vez, el panel; dos seguidas, la ventana grande. Es lo de fábrica.</summary>
    LosDos,

    /// <summary>La ventana grande: la abre, la trae al frente o, si ya está delante, la cierra.</summary>
    Ventana,
}

/// <summary>En qué idioma habla la app (Ajustes, «Idioma»).</summary>
public enum IdiomaElegido
{
    /// <summary>El de Windows: español, o inglés si es cualquier otro. Es lo de fábrica.</summary>
    Windows,

    Espanol,
    Ingles,
}

/// <summary>Ajustes › General.</summary>
public sealed record AjustesGenerales
{
    public static AjustesGenerales PorDefecto { get; } = new();

    public ModoAnimaciones Animaciones { get; init; } = ModoAnimaciones.ComoWindows;

    /// <summary>El idioma de la app. Al cambiarlo, Atalaia se vuelve a abrir.</summary>
    public IdiomaElegido Idioma { get; init; }

    /// <summary>Marcar en el icono lo que termine (<c>general.terminado</c>, ESQUEMA §11). Encendido por defecto.</summary>
    public bool Terminado { get; init; } = true;

    /// <summary>El atajo que abre y cierra el panel. Si otra app lo tiene, la bandeja lo dice y Ajustes lo enseña.</summary>
    public Atajo Atajo { get; init; } = Atajo.PorDefecto;

    /// <summary>Qué abre <see cref="Atajo"/>.</summary>
    public QueAbre QueAbre { get; init; } = QueAbre.LosDos;

    /// <summary>Un atajo solo para la ventana grande, además del otro. Null, sin él (lo de fábrica).</summary>
    public Atajo? AtajoDeVentana { get; init; }

    /// <summary>La aldea sigue las épocas del año (nieve, luces de Navidad, flores u hojas secas). Encendido por defecto.</summary>
    public bool Temporada { get; init; } = true;

    /// <summary>
    /// Quién hace la guardia: una de <c>mascots.order</c> del contrato o <see cref="AMedida"/>. Null, la oficial (lo de
    /// fábrica); también vale por ella una que ya no exista.
    /// </summary>
    public string? Mascota { get; init; }

    /// <summary>El personaje a medida, aunque ahora haga la guardia otra. Null hasta que se crea.</summary>
    public Personaje? Personaje { get; init; }

    /// <summary>
    /// Ya sabe que se puede elegir mascota: ha abierto su pantalla, ha cerrado el aviso o ha empezado con una versión que ya la
    /// tenía. A quien viene de antes se lo dice el panel, una vez.
    /// </summary>
    public bool MascotaVista { get; init; }

    /// <summary>El valor de <see cref="Mascota"/> para el personaje a medida.</summary>
    public const string AMedida = "medida";

    /// <summary>Arrancar Atalaia al iniciar sesión en Windows. Apagado por defecto.</summary>
    public bool ArrancarConWindows { get; init; }

    /// <summary>
    /// Mandar los iconos de Claude, Antigravity y Gemini a la flecha de ocultos (<c>IsPromoted = 0</c> en
    /// <c>NotifyIconSettings</c>). Apagado hasta que el usuario lo enciende (primeros pasos o Ajustes): es su registro.
    /// </summary>
    public bool OcultarIconos { get; init; }

    /// <summary>Por dónde se envió el último informe de «Algo va mal»: se ofrece la primera.</summary>
    public ViaDeEnvio ViaDeEnvio { get; init; }

    /// <summary>Los primeros pasos ya se han enseñado (salen solos una vez; luego, desde Ajustes).</summary>
    public bool PrimerosPasos { get; init; }
}

/// <summary>Dónde estaba la ventana grande al cerrarla, en píxeles de pantalla, sin contar que estuviera maximizada.</summary>
public sealed record SitioDeVentana(int X, int Y, int Ancho, int Alto, bool Maximizada);

/// <summary>
/// Lo que el usuario ha cambiado de una cuenta, por su <see cref="Id"/> (el de <c>Estado.Cuenta.Id</c>).
/// Null en <see cref="Nombre"/> o <see cref="Sala"/> es «lo de por defecto», que decide quien descubre la cuenta.
/// </summary>
public sealed record AjustesDeCuenta(string Id)
{
    /// <summary>Lo más largo que se guarda de un nombre (el campo de Ajustes no deja escribir más).</summary>
    public const int LargoMaximoNombre = 32;

    /// <summary>El nombre que ha puesto el usuario («Claude · Trabajo 1»); null, el de por defecto.</summary>
    public string? Nombre { get; init; }

    /// <summary>La habitación elegida (un id de <c>rooms</c> de su ocupante); null, la de por defecto.</summary>
    public string? Sala { get; init; }

    /// <summary>Su casa en la aldea de la ventana grande; null hasta la primera vez que se abre.</summary>
    public int? Casa { get; init; }

    /// <summary>No sale en el panel ni cuenta para el icono. En Ajustes sigue, marcada como oculta.</summary>
    public bool Oculta { get; init; }

    /// <summary>
    /// Abrir la app de la cuenta cuando Windows arranca Atalaia (Claude, oculta con <c>--startup</c>). Apagado por
    /// defecto.
    /// </summary>
    public bool ConWindows { get; init; }

    /// <summary>
    /// Claude: el «Seguir en segundo plano al cerrar» (<c>menuBarEnabled</c>) que el usuario ha pedido y aún no está
    /// escrito en el perfil, porque su instancia estaba abierta. Null si no hay nada pendiente.
    /// </summary>
    public bool? SegundoPlano { get; init; }

    /// <summary>
    /// Un nombre como se guarda: sin espacios a los lados ni caracteres de control, y como mucho
    /// <see cref="LargoMaximoNombre"/> caracteres. Vacío, null (el de por defecto).
    /// </summary>
    public static string? NormalizarNombre(string? nombre)
    {
        if (nombre is null) return null;
        Span<char> buffer = stackalloc char[Math.Min(nombre.Length, 256)];
        var n = 0;
        foreach (var c in nombre.AsSpan(0, Math.Min(nombre.Length, 256)))
            buffer[n++] = char.IsControl(c) ? ' ' : c;
        var limpio = buffer[..n].Trim();
        if (limpio.Length > LargoMaximoNombre)
            limpio = limpio[..(char.IsHighSurrogate(limpio[LargoMaximoNombre - 1]) ? LargoMaximoNombre - 1 : LargoMaximoNombre)].TrimEnd();
        return limpio.IsEmpty ? null : limpio.ToString();
    }
}

/// <summary>Todos los ajustes de la app.</summary>
public sealed record AjustesApp
{
    public static AjustesApp PorDefecto { get; } = new();

    public AjustesGenerales General { get; init; } = AjustesGenerales.PorDefecto;

    /// <summary>Dónde estaba la ventana grande; null si no se ha abierto nunca.</summary>
    public SitioDeVentana? Ventana { get; init; }

    /// <summary>
    /// Las cuentas, en el orden del panel. Las descubiertas que aún no están se añaden al final
    /// (<see cref="Incluir"/>). Se conservan también las de perfiles que ya no se ven: si vuelven, vuelven como estaban.
    /// </summary>
    public ImmutableArray<AjustesDeCuenta> PorCuenta { get; init; } = [];

    /// <summary>Los ajustes de una cuenta, o null si nunca se ha guardado nada de ella.</summary>
    public AjustesDeCuenta? De(string id)
    {
        foreach (var c in PorCuenta)
            if (c.Id == id) return c;
        return null;
    }

    /// <summary>Añade al final, en ese orden, las cuentas que aún no tienen ajustes.</summary>
    public AjustesApp Incluir(IEnumerable<AjustesDeCuenta> cuentas)
    {
        var lista = PorCuenta.ToBuilder();
        foreach (var c in cuentas)
            if (IndiceEn(lista, c.Id) < 0) lista.Add(c);
        return lista.Count == PorCuenta.Length ? this : this with { PorCuenta = lista.ToImmutable() };
    }

    public AjustesApp ConNombre(string id, string? nombre) =>
        Con(id, c => c with { Nombre = AjustesDeCuenta.NormalizarNombre(nombre) });

    public AjustesApp ConSala(string id, string? sala) =>
        Con(id, c => c with { Sala = string.IsNullOrWhiteSpace(sala) ? null : sala });

    public AjustesApp ConCasa(string id, int casa) => Con(id, c => c with { Casa = casa });

    public AjustesApp ConOculta(string id, bool oculta) => Con(id, c => c with { Oculta = oculta });

    public AjustesApp ConWindows(string id, bool abrir) => Con(id, c => c with { ConWindows = abrir });

    /// <summary>El segundo plano pendiente de escribir en el perfil (null: nada pendiente).</summary>
    public AjustesApp ConSegundoPlano(string id, bool? pendiente) => Con(id, c => c with { SegundoPlano = pendiente });

    /// <summary>
    /// Sube (desplazamiento negativo) o baja la cuenta en el orden, contando solo las de <paramref name="entre"/>
    /// (las que se ven en Ajustes; sin él, todas). No pasa de los extremos. Una cuenta de <paramref name="entre"/> sin
    /// ajustes los recibe, para que su sitio quede guardado.
    /// </summary>
    public AjustesApp Mover(string id, int desplazamiento, IEnumerable<string>? entre = null)
    {
        var lista = PorCuenta.ToBuilder();
        HashSet<string>? visibles = null;
        if (entre is not null)
        {
            visibles = new HashSet<string>(StringComparer.Ordinal);
            foreach (var v in entre)
            {
                visibles.Add(v);
                if (IndiceEn(lista, v) < 0) lista.Add(new AjustesDeCuenta(v));
            }
        }
        if (IndiceEn(lista, id) < 0) lista.Add(new AjustesDeCuenta(id));

        // Las posiciones (en la lista entera) de las que cuentan, y dónde está la que se mueve entre ellas.
        var posiciones = new List<int>();
        for (var i = 0; i < lista.Count; i++)
            if (visibles is null || visibles.Contains(lista[i].Id) || lista[i].Id == id) posiciones.Add(i);
        var desde = posiciones.FindIndex(i => lista[i].Id == id);
        var hasta = Math.Clamp(desde + desplazamiento, 0, posiciones.Count - 1);
        if (hasta != desde)
        {
            // Se desplazan las de en medio un hueco y la cuenta cae en el sitio de destino; las demás no se mueven.
            var movida = lista[posiciones[desde]];
            var paso = hasta > desde ? 1 : -1;
            for (var k = desde; k != hasta; k += paso) lista[posiciones[k]] = lista[posiciones[k + paso]];
            lista[posiciones[hasta]] = movida;
        }
        var nueva = lista.ToImmutable();
        return nueva.SequenceEqual(PorCuenta) ? this : this with { PorCuenta = nueva };
    }

    /// <summary>
    /// Pone las cuentas de <paramref name="primero"/> delante, en su orden guardado, y las demás detrás (las de perfiles
    /// que ya no están). Así lo que se ve en Ajustes es el principio de la lista.
    /// </summary>
    public AjustesApp DelanteLasDe(IEnumerable<string> primero)
    {
        var ids = primero as ISet<string> ?? new HashSet<string>(primero, StringComparer.Ordinal);
        var nueva = PorCuenta.Where(c => ids.Contains(c.Id)).Concat(PorCuenta.Where(c => !ids.Contains(c.Id))).ToImmutableArray();
        return nueva.SequenceEqual(PorCuenta) ? this : this with { PorCuenta = nueva };
    }

    public bool Equals(AjustesApp? otro) =>
        otro is not null && General == otro.General && Ventana == otro.Ventana && PorCuenta.SequenceEqual(otro.PorCuenta);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(General);
        hash.Add(Ventana);
        foreach (var c in PorCuenta) hash.Add(c);
        return hash.ToHashCode();
    }

    private AjustesApp Con(string id, Func<AjustesDeCuenta, AjustesDeCuenta> cambio)
    {
        var i = IndiceEn(PorCuenta, id);
        var antes = i < 0 ? new AjustesDeCuenta(id) : PorCuenta[i];
        var despues = cambio(antes);
        if (i >= 0 && despues == antes) return this;
        return this with { PorCuenta = i < 0 ? PorCuenta.Add(despues) : PorCuenta.SetItem(i, despues) };
    }

    private static int IndiceEn(IReadOnlyList<AjustesDeCuenta> lista, string id)
    {
        for (var i = 0; i < lista.Count; i++)
            if (lista[i].Id == id) return i;
        return -1;
    }
}

/// <summary>Un cambio de ajustes: cómo estaban y cómo están.</summary>
public sealed class CambioDeAjustes(AjustesApp antes, AjustesApp ahora) : EventArgs
{
    public AjustesApp Antes { get; } = antes;

    public AjustesApp Ahora { get; } = ahora;

    /// <summary>¿Ha cambiado algo de General? (la bandeja, por ejemplo, solo vuelve a registrar el atajo si cambió).</summary>
    public bool CambioGeneral => Antes.General != Ahora.General;
}
