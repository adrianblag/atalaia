using System.Collections.Immutable;
using System.Text;
using Atalaia.Idioma;

namespace Atalaia.Informe;

/// <summary>Por dónde se envía el informe. Atalaia solo abre un borrador: lo envía la persona.</summary>
public enum ViaDeEnvio
{
    /// <summary>La app de correo de Windows (<c>mailto:</c>).</summary>
    Correo,
    Gmail,

    /// <summary>Outlook en el navegador, con una cuenta personal.</summary>
    Outlook,

    /// <summary>Outlook en el navegador, con una cuenta del trabajo o de la escuela.</summary>
    OutlookDeEmpresa,

    /// <summary>Una incidencia nueva en el repositorio. Es pública.</summary>
    GitHub,
}

/// <summary>Lo que se cuenta en el correo. Todo depurado ya.</summary>
public sealed record ContenidoDelEnvio
{
    public string? QueHaPasado { get; init; }

    public required string Version { get; init; }

    public required string Windows { get; init; }

    public string? Resumen { get; init; }

    public string? CausaProbable { get; init; }

    /// <summary>El último cierre por un fallo, en pocas líneas.</summary>
    public string? UltimoCierre { get; init; }

    /// <summary>Los últimos avisos del registro, de lo más viejo a lo más nuevo.</summary>
    public ImmutableArray<string> Errores { get; init; } = [];

    /// <summary>Hay un ZIP en el portapapeles: el correo empieza diciendo que se pegue.</summary>
    public bool ConZip { get; init; }
}

/// <summary>Un borrador listo para abrir.</summary>
/// <param name="Enlace">Lo que se abre: <c>mailto:</c> o una dirección del navegador.</param>
/// <param name="Recortado">No cabía todo en el enlace: lo que falta está en el ZIP y en <see cref="Envio.Cuerpo"/>.</param>
public sealed record Borrador(string Asunto, string Cuerpo, string Enlace, bool Recortado);

/// <summary>
/// El correo del informe y los enlaces que lo abren ya escrito. Un enlace no puede adjuntar archivos y tiene un largo
/// máximo, que se mide ya codificado (una tilde ocupa seis caracteres): el cuerpo se basta solo y, si no cabe, se recorta por
/// párrafos, de lo menos a lo más importante. No abre nada.
/// </summary>
/// <remarks>
/// Ni Google ni Microsoft documentan los enlaces de sus páginas; son los que usa todo el mundo. Gmail: <c>to</c>, <c>su</c> y
/// <c>body</c>, con <c>view=cm</c> o, en las versiones nuevas, <c>tf=cm</c>: van los dos. Outlook: <c>/deeplink/compose</c> con
/// <c>to</c>, <c>subject</c> y <c>body</c>. Los espacios, como <c>%20</c>: Outlook deja los «+» tal cual. GitHub sí lo
/// documenta: el repositorio solo admite incidencias con plantilla (<c>.github/ISSUE_TEMPLATE/problema.yml</c>), y cada dato
/// va en el campo que tiene su <c>id</c>.
/// </remarks>
public static class Envio
{
    public const string Direccion = "contacto@adrianblanco.es";

    /// <summary>Lo más largo que abren bien Windows y Outlook con <c>mailto:</c>.</summary>
    public const int MaximoDelCorreo = 1800;

    /// <summary>Lo que aguanta una página que antes pide iniciar sesión y vuelve a codificar la dirección.</summary>
    public const int MaximoDeLaWeb = 3500;

    private const string Repositorio = "https://github.com/adrianblag/atalaia";
    private const string Gmail = "https://mail.google.com/mail/?";
    private const string Outlook = "https://outlook.live.com/mail/0/deeplink/compose?";
    private const string OutlookDeEmpresa = "https://outlook.office.com/mail/deeplink/compose?";
    private const string Incidencia = Repositorio + "/issues/new?";
    private const string Correo = $"mailto:{Direccion}?";
    private const string Salto = "\r\n";
    private const int LargoDelAsunto = 60;

    // Menos que esto de un párrafo no dice nada: se quita entero.
    private const int LoMinimo = 40;

    /// <summary>Una vía, como se llama en sus botones.</summary>
    public static string Nombre(ViaDeEnvio via) => via switch
    {
        ViaDeEnvio.Correo => T.Via_Correo,
        ViaDeEnvio.OutlookDeEmpresa => T.Via_OutlookDeEmpresa,
        ViaDeEnvio.GitHub => T.Via_GitHub,
        _ => via.ToString(),
    };

    public static string Asunto(ContenidoDelEnvio c)
    {
        var primera = (c.QueHaPasado ?? "").Trim().Split('\n')[0].Trim();
        return primera.Length == 0 ? Idiomas.Con(T.Informe_AsuntoSinMas, c.Version)
            : Idiomas.Con(T.Informe_Asunto, c.Version, InformeBasico.Acortar(SinAngulos(primera), LargoDelAsunto));
    }

    /// <summary>El cuerpo entero, para copiarlo. Sin lo del ZIP: el texto lo quita del portapapeles.</summary>
    public static string Cuerpo(ContenidoDelEnvio c) => Escribir(Bloques(c));

    /// <summary>El borrador para una vía, recortado a lo que cabe en su enlace.</summary>
    /// <param name="maximo">Si tiene que ser más corto que de costumbre.</param>
    public static Borrador Preparar(ContenidoDelEnvio c, ViaDeEnvio via, int? maximo = null)
    {
        var asunto = Asunto(c);
        var bloques = Bloques(c);
        maximo ??= via == ViaDeEnvio.Correo ? MaximoDelCorreo : MaximoDeLaWeb;
        var recortado = false;
        // El ZIP lleva datos del equipo, y una incidencia la lee cualquiera.
        string Texto() => Escribir(bloques, conZip: c.ConZip && via != ViaDeEnvio.GitHub);
        string Enlace() => via == ViaDeEnvio.GitHub ? EnlaceDeIncidencia(c, asunto, bloques) : EnlaceDeCorreo(via, asunto, Texto());
        bool Cabe() => Enlace().Length <= maximo;

        for (var i = bloques.Count - 1; i >= 0 && !Cabe(); i--)
        {
            var b = bloques[i];
            if (b.Titulo is null) continue;
            recortado = true;
            while (b.Parrafos.Count > (b.DelRegistro ? 0 : 1) && !Cabe()) b.Parrafos.RemoveAt(b.DelRegistro ? 0 : b.Parrafos.Count - 1);
            if (b.Parrafos.Count == 0 || Cabe()) continue;
            var entero = b.Parrafos[0];
            var (cabe, noCabe) = (0, entero.Length);
            while (noCabe - cabe > 1)
            {
                var mitad = (cabe + noCabe) / 2;
                b.Parrafos[0] = InformeBasico.Acortar(entero, mitad);
                if (Cabe()) cabe = mitad;
                else noCabe = mitad;
            }
            if (cabe >= LoMinimo || (i == 0 && cabe > 0)) b.Parrafos[0] = InformeBasico.Acortar(entero, cabe);
            else b.Parrafos.Clear();
        }
        return new Borrador(asunto, Texto(), Enlace(), recortado);
    }

    /// <summary>¿Es uno de los que se hacen aquí? Es lo único que la app abre al enviar un informe.</summary>
    public static bool EsSuyo(string enlace) =>
        ((string[])[Correo, Gmail, Outlook, OutlookDeEmpresa, Incidencia]).Any(p => enlace.StartsWith(p, StringComparison.Ordinal));

    private static string EnlaceDeCorreo(ViaDeEnvio via, string asunto, string cuerpo)
    {
        var (a, c, para) = (Uri.EscapeDataString(asunto), Uri.EscapeDataString(cuerpo), Uri.EscapeDataString(Direccion));
        return via switch
        {
            ViaDeEnvio.Correo => $"{Correo}subject={a}&body={c}",
            ViaDeEnvio.Gmail => $"{Gmail}view=cm&fs=1&tf=cm&to={para}&su={a}&body={c}",
            ViaDeEnvio.Outlook => $"{Outlook}to={para}&subject={a}&body={c}",
            ViaDeEnvio.OutlookDeEmpresa => $"{OutlookDeEmpresa}to={para}&subject={a}&body={c}",
            _ => throw new ArgumentOutOfRangeException(nameof(via), via, null),
        };
    }

    private static string EnlaceDeIncidencia(ContenidoDelEnvio c, string asunto, List<Bloque> bloques)
    {
        var enlace = new StringBuilder($"{Incidencia}template=problema.yml&title={Uri.EscapeDataString(asunto)}");
        // Sin explicación, el campo se queda vacío: es obligatorio, y así GitHub la pide.
        if (!string.IsNullOrWhiteSpace(c.QueHaPasado)) Campo("que", string.Join(Salto, bloques[0].Parrafos));
        Campo("version", bloques[1].Parrafos[0]);
        Campo("informe", Escribir(bloques.Skip(2), enMarkdown: true));
        return enlace.ToString();

        void Campo(string id, string valor)
        {
            if (valor.Length > 0) enlace.Append('&').Append(id).Append('=').Append(Uri.EscapeDataString(valor));
        }
    }

    // ───────────── el cuerpo ─────────────

    /// <param name="DelRegistro">Si no caben, sus líneas se quitan enteras y las más viejas primero.</param>
    private sealed record Bloque(string? Titulo, List<string> Parrafos, bool EsCodigo = false, bool DelRegistro = false);

    // Por importancia, que es también el orden en que se leen. La versión y el Windows, sin título, no se recortan.
    private static List<Bloque> Bloques(ContenidoDelEnvio c) =>
    [
        new(T.Informe_QueHaPasado, Parrafos(string.IsNullOrWhiteSpace(c.QueHaPasado) ? T.Informe_SinExplicacion : c.QueHaPasado)),
        new(null, [$"Atalaia {c.Version} · {c.Windows}"]),
        new(T.Informe_Resumen, Parrafos(c.Resumen)),
        new(T.Informe_CausaProbable, Parrafos(c.CausaProbable)),
        new(T.Informe_UltimoCierre, Parrafos(c.UltimoCierre), EsCodigo: true),
        new(T.Informe_UltimosErrores, [.. c.Errores.Select(SinAngulos)], EsCodigo: true, DelRegistro: true),
    ];

    private static List<string> Parrafos(string? texto) =>
        [.. SinAngulos(texto ?? "").ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    // «<cuenta 1>» sería una etiqueta en Outlook y en GitHub, y no se vería.
    private static string SinAngulos(string texto) => texto.Replace('<', '[').Replace('>', ']');

    private static string Escribir(IEnumerable<Bloque> bloques, bool conZip = false, bool enMarkdown = false)
    {
        var t = new StringBuilder();
        if (conZip) t.Append(T.Informe_PegaElZip).Append(Salto).Append(Salto);
        foreach (var b in bloques)
        {
            if (b.Parrafos.Count == 0) continue;
            var valla = enMarkdown && b.EsCodigo ? "```" + Salto : "";
            if (b.Titulo is not null) t.Append(b.Titulo).Append(':').Append(Salto);
            t.Append(valla);
            foreach (var p in b.Parrafos) t.Append(p).Append(Salto);
            t.Append(valla).Append(Salto);
        }
        return t.ToString().TrimEnd();
    }
}
