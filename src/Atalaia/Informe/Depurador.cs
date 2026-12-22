using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Atalaia.Informe;

/// <summary>
/// Quita de un texto lo que dice de quién es, para que un registro se pueda enviar. Cambia cada cosa por una marca que vale
/// en todo el informe (<c>&lt;cuenta 1&gt;</c>, <c>&lt;id 2&gt;</c>, <c>&lt;ruta 3&gt;</c>): así se sigue el hilo sin saber
/// quién ni dónde. Se queda lo que sirve para entender un fallo: versiones, horas, tipos de excepción, líneas de código y las
/// carpetas de Atalaia, Claude y Antigravity.
/// <list type="number">
/// <item>Los secretos por su forma, antes que nada: cortados por otra marca ya no se reconocerían.</item>
/// <item>Los <see cref="DatosPersonales"/> del equipo, de más largo a más corto y escritos de cualquier manera: mayúsculas,
/// barras, URL codificada, sin tildes o con las tildes rotas.</item>
/// <item>Lo que quede con forma de dato: rutas, correos, servidores, direcciones, identificadores.</item>
/// </list>
/// Uno por informe: guarda la numeración. Si un texto no se puede depurar, no sale.
/// </summary>
/// <remarks>
/// Mientras trabaja, cada marca es un solo carácter de uso privado de Unicode: ninguna búsqueda puede romper una marca ya
/// puesta ni encontrar un dato dentro de ella. Se escriben al final.
/// </remarks>
public sealed partial class Depurador
{
    /// <summary>Lo que sale en lugar de un texto que no se ha podido depurar.</summary>
    public const string Retirado = "<texto retirado: no se ha podido depurar>";

    private const char Primera = '\uE000';
    private const char Ultima = '\uF8FF';

    // Las marcas, dentro de una clase de caracteres.
    private const string Marcas = @"\uE000-\uF8FF";

    // Las dos primeras marcas son raíces de ruta: las busca la expresión de las rutas.
    private const char DelUsuario = '\uE000';
    private const char DeOneDrive = '\uE001';
    private const char SinNumero = '\uE002';

    private const string Barra = @"(?:\\{1,4}|/{1,2}|%5C|%2F)";
    private const RegexOptions Opciones = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // De sobra para un registro entero; si no basta, el texto no sale (Limpiar).
    private const int Limite = 5000;

    // Nombres que tiene cualquiera: quitarlos no protege a nadie y dejaría el registro sin sentido.
    private static readonly HashSet<string> DeTodos = new(StringComparer.OrdinalIgnoreCase)
    {
        "claude", "claude code", "claude desktop", "anthropic", "google", "google ai", "gemini", "antigravity", "agy", "atalaia", "principal",
        "user", "users", "usuario", "usuarios", "admin", "administrator", "administrador", "windows", "system", "sistema", "workgroup",
        "desktop", "app", "code", "main", "error", "aviso", "info", "test", "null", "true", "false", "terminal", "onedrive",
    };

    private readonly ImmutableArray<(Regex Patron, Func<string> Marca)> _datos;
    private readonly List<string> _marcas = [];
    private readonly Dictionary<string, char> _porClave = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _cuantas = new(StringComparer.Ordinal);
    private readonly Lock _cerrojo = new();

    public Depurador(DatosPersonales datos)
    {
        Fija("%USERPROFILE%");
        Fija("%OneDrive%");
        Fija("<oculto>");

        var todos = new List<(string Dato, bool Ruta, Func<string> Marca)>();
        void Anadir(IEnumerable<string> valores, Func<string, string> marca, bool ruta = false)
        {
            foreach (var valor in valores)
            {
                var dato = valor.Trim().TrimEnd('\\', '/').Normalize(NormalizationForm.FormC);
                if (dato.Length == 0 || DeTodos.Contains(SinTildes(dato)) || !dato.Any(char.IsLetterOrDigit)) continue;
                if (todos.Exists(t => string.Equals(t.Dato, dato, StringComparison.OrdinalIgnoreCase))) continue;
                todos.Add((dato, ruta, () => marca(dato)));
            }
        }

        Anadir(datos.CarpetasDelUsuario, _ => DelUsuario.ToString(), ruta: true);
        Anadir(datos.CarpetasDeOneDrive, _ => DeOneDrive.ToString(), ruta: true);
        Anadir(datos.Sid, _ => Fija("<sid>"));
        Anadir(datos.Correos, c => Numerada("correo", c));
        Anadir(datos.Usuario, _ => Fija("<usuario>"));
        Anadir(datos.Equipo, _ => Fija("<equipo>"));
        Anadir(datos.Dominio, _ => Fija("<dominio>"));
        // «OneDrive - Empresa SL»: la empresa, también suelta.
        Anadir(datos.CarpetasDeOneDrive.Select(c => EmpresaDeOneDrive().Match(c)).Where(m => m.Success).Select(m => m.Groups[1].Value), _ => Fija("<empresa>"));
        for (var i = 0; i < datos.Cuentas.Length; i++)
        {
            var marca = $"<cuenta {i + 1}>";
            Anadir(datos.Cuentas[i], _ => Fija(marca));
        }
        _cuantas["cuenta"] = datos.Cuentas.Length;
        Anadir(datos.Sesiones, s => Numerada("sesión", s));

        _datos = [.. todos.OrderByDescending(t => t.Dato.Length).Select(t => (Patron(t.Dato, t.Ruta), t.Marca))];
    }

    /// <summary>El texto sin nada de lo que no puede salir. Limpiar dos veces da lo mismo que una.</summary>
    public string Limpiar(string? texto)
    {
        if (string.IsNullOrEmpty(texto)) return "";
        lock (_cerrojo)
        {
            try
            {
                var t = Invisibles().Replace(texto, "");
                t = DeUsoPrivado().Replace(t, "\uFFFD");
                // Las marcas de una limpieza anterior y el principio de cada línea del registro («ERROR [Uso]») no se tocan.
                t = YaPuestas().Replace(t, m => Fija(m.Value));

                t = Secretos().Replace(t, m => Numerada("clave", m.Value));
                t = ConNombreDeSecreto().Replace(t, m => m.Groups["antes"].Value + Numerada("clave", m.Groups["valor"].Value));
                t = Uuid().Replace(t, m => Numerada("id", m.Value.Replace("-", "")));
                t = ClaveLarga().Replace(t, m => Numerada("clave", m.Value));
                t = ClaveEnBase64().Replace(t, m => PareceClave(m.Value) ? Numerada("clave", m.Value) : m.Value);

                foreach (var (patron, marca) in _datos) t = patron.Replace(t, _ => marca());

                t = Direcciones().Replace(t, Direccion);
                t = Correos().Replace(t, m => Numerada("correo", m.Value));
                t = OtrosSid().Replace(t, m => Numerada("sid", m.Value));
                t = Mac().Replace(t, m => Numerada("mac", m.Value));
                t = Ipv4().Replace(t, m => EsIpQueSeCalla(m.Value) ? Numerada("ip", m.Value) : m.Value);
                t = Ipv6().Replace(t, m => EsIpv6QueSeCalla(m.Value) ? Numerada("ip", m.Value) : m.Value);
                t = Servidores().Replace(t, m => EsPublico(m.Value) || EsArchivo(m.Value) ? m.Value : Numerada("servidor", m.Value));
                t = RutasDeRed().Replace(t, m => Ocultar(m.Value));
                t = CarpetaDeProyecto().Replace(t, m => Numerada("ruta", m.Value));
                t = Rutas().Replace(t, Ruta);
                t = CuentaQueNoEsta().Replace(t, m => DeCuenta(m.Value));
                return Escribir(t);
            }
            catch (RegexMatchTimeoutException)
            {
                return Retirado;
            }
        }
    }

    // ───────────── las marcas ─────────────

    private string Numerada(string tipo, string valor)
    {
        var clave = tipo + "\n" + valor.ToUpperInvariant();
        if (_porClave.TryGetValue(clave, out var c)) return c.ToString();
        var n = _cuantas[tipo] = _cuantas.GetValueOrDefault(tipo) + 1;
        return Poner(clave, $"<{tipo} {n}>");
    }

    private string Fija(string marca) => _porClave.TryGetValue(marca, out var c) ? c.ToString() : Poner(marca, marca);

    private string Poner(string clave, string marca)
    {
        // Más de 6400 cosas distintas en un informe: las demás, sin número.
        if (Primera + _marcas.Count > Ultima) return SinNumero.ToString();
        var c = (char)(Primera + _marcas.Count);
        _marcas.Add(marca);
        _porClave[clave] = c;
        return c.ToString();
    }

    private string Escribir(string texto)
    {
        var escrito = new StringBuilder(texto.Length + 256);
        foreach (var c in texto)
        {
            if (c is >= Primera and <= Ultima) escrito.Append(_marcas[c - Primera]);
            else escrito.Append(c);
        }
        return escrito.ToString();
    }

    private static bool TieneMarca(string texto) => texto.AsSpan().ContainsAnyInRange(Primera, Ultima);

    // ───────────── los datos del equipo ─────────────

    /// <summary>
    /// La expresión que encuentra un dato escrito de cualquier manera. Como palabra entera: el usuario «ana» no está en
    /// «ventana». Si es muy corto, solo dentro de una ruta; en chino o japonés no hay espacios que lo separen.
    /// </summary>
    private static Regex Patron(string dato, bool ruta)
    {
        var p = new StringBuilder();
        var resto = dato;
        if (ruta && dato.Length > 2 && char.IsAsciiLetter(dato[0]) && dato[1] == ':')
        {
            // También como la escriben WSL y Git Bash (/mnt/c, /c).
            p.Append($@"(?:(?<![\p{{L}}\p{{N}}]){dato[0]}(?::|%3A)|(?<![\w/])(?:/mnt)?/{dato[0]}(?=/))");
            resto = dato[2..];
        }
        else if (!SinEspacios(dato[0]))
        {
            p.Append(dato.Count(char.IsLetterOrDigit) < 3
                ? @"(?<=[\\/]|%5C|%2F)"
                : @"(?:(?<![\p{L}\p{N}])|(?<=%[0-9A-F]{2})|(?<=\\[nrt]))");
        }
        var enBlanco = false;
        foreach (var r in resto.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(r))
            {
                if (!enBlanco) p.Append(@"(?:\s|%20|%2520|\+)+");
                enBlanco = true;
                continue;
            }
            enBlanco = false;
            p.Append(Caracter(r));
        }
        if (ruta) p.Append(@"(?![\p{L}\p{N}_~-])(?!\.[\p{L}\p{N}])");
        else if (!SinEspacios(dato[^1])) p.Append(@"(?![\p{L}\p{N}])");
        return new Regex(p.ToString(), Opciones, TimeSpan.FromMilliseconds(Limite));
    }

    private static string Caracter(Rune r)
    {
        var texto = r.ToString();
        if (texto is "\\" or "/") return Barra;
        if (r.IsAscii) return Rune.IsLetterOrDigit(r) ? texto : $"(?:{Regex.Escape(texto)}|%{r.Value:X2})";

        var utf8 = Encoding.UTF8.GetBytes(texto);
        var formas = new List<string>
        {
            Regex.Escape(texto),
            string.Concat(utf8.Select(b => $"%{b:X2}")),
            string.Concat(texto.Select(c => $@"\\u{(int)c:X4}")),
            // Leído con otra codificación: «PÃ©rez», «P?rez».
            Regex.Escape(Encoding.Latin1.GetString(utf8)),
            @"[\uFFFD?]{1,2}",
        };
        var sin = SinTildes(texto);
        if (sin.Length > 0 && sin != texto) formas.Add(Regex.Escape(sin) + @"\p{Mn}*");
        return $"(?:{string.Join('|', formas)})";
    }

    private static bool SinEspacios(char c) => c is >= '\u2E80' and < '\uE000' && !char.IsSurrogate(c);

    private static string SinTildes(string texto) =>
        string.Concat(texto.Normalize(NormalizationForm.FormD).Where(c => char.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));

    // ───────────── lo que tiene forma de dato ─────────────

    private static bool PareceClave(string texto) =>
        texto.Count(char.IsAsciiDigit) >= 4 && texto.Any(char.IsAsciiLetterUpper) && texto.Any(char.IsAsciiLetterLower);

    private static bool EsIpQueSeCalla(string ip) =>
        // Las que acaban en 0 son redes o versiones («1.2.0.0»); la del propio equipo es de todos.
        ip.Split('.').All(o => byte.TryParse(o, NumberStyles.None, CultureInfo.InvariantCulture, out _)) && !ip.EndsWith(".0", StringComparison.Ordinal)
        && !ip.StartsWith("127.", StringComparison.Ordinal);

    private static bool EsIpv6QueSeCalla(string ip) =>
        (ip.Contains("::", StringComparison.Ordinal) || ip.Count(c => c == ':') == 7) && IPAddress.TryParse(ip, out var d) && !IPAddress.IsLoopback(d)
        && !d.Equals(IPAddress.IPv6Any);

    private static readonly string[] Publicos =
    [
        "anthropic.com", "claude.ai", "claude.com", "google.com", "googleapis.com", "antigravity.google", "github.com", "githubusercontent.com",
        "microsoft.com", "windows.com", "live.com", "office.com", "nuget.org", "npmjs.org", "localhost",
    ];

    private static bool EsPublico(string servidor) =>
        Publicos.Any(p => servidor.Equals(p, StringComparison.OrdinalIgnoreCase) || servidor.EndsWith("." + p, StringComparison.OrdinalIgnoreCase));

    // «App.xaml.cs:35» no es un servidor.
    private static bool EsArchivo(string nombre) => Extension().Matches(nombre) is { Count: > 0 } e && e[^1].Index + e[^1].Length == nombre.Length;

    // Un enlace: sin usuario ni parámetros, y sin el servidor si no es de los de todos (el proxy de una empresa).
    private string Direccion(Match m)
    {
        var esquema = m.Groups["esquema"].Value;
        var entero = m.Groups["resto"].Value;
        var resto = entero.TrimEnd('.', ',', ';', ':', ')', ']', '!');
        var cola = entero[resto.Length..];
        if (esquema.Equals("file", StringComparison.OrdinalIgnoreCase))
            return resto.StartsWith('/') ? m.Value : Numerada("ruta", resto) + cola;

        var corte = resto.IndexOfAny(['?', '#']);
        var parametros = corte < 0 ? "" : "?" + Fija("<parámetros>");
        var sitio = corte < 0 ? resto : resto[..corte];
        if (esquema.Equals("claude", StringComparison.OrdinalIgnoreCase)) return $"{esquema}://{sitio}{parametros}{cola}";

        var barra = sitio.IndexOf('/');
        var servidor = barra < 0 ? sitio : sitio[..barra];
        var camino = barra < 0 ? "" : sitio[barra..];
        servidor = servidor[(servidor.LastIndexOf('@') + 1)..];
        var puerto = Puerto().Match(servidor).Value;
        servidor = servidor[..^puerto.Length];
        var conocido = EsPublico(servidor);
        // Una dirección numérica la decide la búsqueda de direcciones, que viene después.
        if (!conocido && !IPAddress.TryParse(servidor.Trim('[', ']'), out _)) servidor = Numerada("servidor", servidor);
        var seQueda = conocido && (servidor.Contains("anthropic", StringComparison.OrdinalIgnoreCase) || servidor.Contains("claude", StringComparison.OrdinalIgnoreCase)
            || (servidor.Equals("github.com", StringComparison.OrdinalIgnoreCase) && camino.StartsWith("/adrianblag/", StringComparison.OrdinalIgnoreCase)));
        return $"{esquema}://{servidor}{puerto}{(seQueda || camino.Length <= 1 ? camino : "/…")}{parametros}{cola}";
    }

    // ───────────── las rutas ─────────────

    // Bajo la carpeta del usuario, lo que es de las apps y no suyo: se queda, con sus nombres de archivo.
    private static readonly string[] DeLasApps =
    [
        @"AppData\Local\Atalaia", @"AppData\Local\Atalaia.App", @"AppData\Local\Atalaia.Prueba", @"AppData\Local\Claude-Data",
        @"AppData\Local\ClaudeProfiles", @"AppData\Local\AnthropicClaude", @"AppData\Local\Packages\Claude_pzs8sxrjxfjjc", @"AppData\Roaming\Claude",
        @"AppData\Local\agy", @"AppData\Local\Google\Gemini", @"AppData\Local\Programs\antigravity", @"AppData\Local\Microsoft\WindowsApps",
        @"AppData\Local\Microsoft\WinGet", @"AppData\Roaming\npm", @"scoop", @".local\bin", @".claude\sessions", @".claude\.credentials.json",
        @".claude\settings.json", @".claude.json", @".gemini\config", @"Downloads\Atalaia", @"Descargas\Atalaia", @"Atalaia",
    ];

    // Estas, solo ellas: lo que tengan dentro es del usuario.
    private static readonly string[] SinNadaDentro =
    [
        "AppData", @"AppData\Local", @"AppData\Local\Temp", @"AppData\Roaming", "Downloads", "Descargas", "Documents", "Documentos", "Desktop", "Escritorio",
        ".claude", ".gemini",
    ];

    private static readonly string[] DelSistema = ["Windows", "Program Files", "Program Files (x86)", "Archivos de programa", "ProgramData"];

    private string Ruta(Match m)
    {
        var raiz = m.Groups["raiz"].Value;
        var partes = TrozosDeRuta().Split(m.Groups["resto"].Value).Where(p => p.Length > 0).Select(p => p.Replace("%20", " ", StringComparison.Ordinal)).ToList();
        if (partes.Count == 0) return m.Value;

        var antes = "";
        IEnumerable<string>? dentro = raiz.ToUpperInvariant() switch
        {
            "\uE000" or "~" or "%USERPROFILE%" or "%HOMEPATH%" => partes,
            "%LOCALAPPDATA%" => ["AppData", "Local", .. partes],
            "%APPDATA%" => ["AppData", "Roaming", .. partes],
            "%TEMP%" or "%TMP%" => ["AppData", "Local", "Temp", .. partes],
            _ => null,
        };
        if (dentro is null && raiz.Length is 2 or 4 && char.IsAsciiLetter(raiz[0]))
        {
            if (DelSistema.Contains(partes[0], StringComparer.OrdinalIgnoreCase)) return m.Value;
            // La carpeta de otra persona del equipo.
            if (partes.Count > 1 && partes[0].ToUpperInvariant() is "USERS" or "USUARIOS")
            {
                antes = $@"{raiz}\{partes[0]}\{(TieneMarca(partes[1]) ? partes[1] : Numerada("otro usuario", partes[1]))}\";
                dentro = partes.Skip(2);
                if (partes.Count == 2) return antes[..^1];
            }
        }

        if (dentro is not null)
        {
            var relativa = string.Join('\\', dentro);
            var hayVuelta = partes.Contains("..");
            if (!hayVuelta && (DeLasApps.Any(d => Empieza(relativa, d)) || SinNadaDentro.Contains(relativa.TrimEnd('.', ' '), StringComparer.OrdinalIgnoreCase)))
                return CarpetaDeCuenta().Replace(antes.Length == 0 ? m.Value : antes + relativa, c => DeCuenta(c.Value));
        }
        return Ocultar(m.Value);
    }

    private static bool Empieza(string ruta, string carpeta) =>
        ruta.StartsWith(carpeta, StringComparison.OrdinalIgnoreCase)
        && (ruta.Length == carpeta.Length || !(char.IsLetterOrDigit(ruta[carpeta.Length]) || ruta[carpeta.Length] is '-' or '_' or '.'));

    /// <summary>
    /// Una ruta que es del usuario, por su marca. Sin comillas no se sabe dónde acaba («D:\Clientes\Mi cliente no existe»): se
    /// corta en la extensión del archivo o, si no hay, se quita todo. El nombre se queda si es de un programa o del código.
    /// </summary>
    private string Ocultar(string ruta)
    {
        var ultima = TrozosDeRuta().Matches(ruta) is { Count: > 0 } barras ? barras[^1].Index + barras[^1].Length : 0;
        var extension = Extension().Matches(ruta, ultima);
        var fin = extension.Count > 0 ? extension[^1].Index + extension[^1].Length : ruta.TrimEnd(' ', '.').Length;
        var nombre = ruta[Math.Min(ultima, fin)..fin];
        return Numerada("ruta", TrozosDeRuta().Replace(ruta[..fin], @"\")) + (DeLaApp().IsMatch(nombre) ? @"\" + nombre : "") + ruta[fin..];
    }

    private string DeCuenta(string nombre) => TieneMarca(nombre) ? nombre : Numerada("cuenta", nombre);

    // ───────────── las expresiones ─────────────

    // Lo que no se ve parte un nombre en dos sin que se note: los de formato, los de control y los colores de una terminal.
    [GeneratedRegex(@"\x1B\[[0-9;?]*[A-Za-z]|[\p{Cf}\p{Cc}-[\r\n\t]]", RegexOptions.CultureInvariant, Limite)]
    private static partial Regex Invisibles();

    [GeneratedRegex($"[{Marcas}]", RegexOptions.CultureInvariant, Limite)]
    private static partial Regex DeUsoPrivado();

    [GeneratedRegex(@"<(?:cuenta|id|correo|ruta|sesión|clave|servidor|ip|mac|sid|otro usuario) \d{1,5}>|<(?:usuario|equipo|dominio|empresa|sid|parámetros|oculto)>"
        + @"|(?<=^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3} )(?:INFO |AVISO|ERROR) \[\w{1,20}\]", RegexOptions.CultureInvariant | RegexOptions.Multiline, Limite)]
    private static partial Regex YaPuestas();

    [GeneratedRegex(@"-----BEGIN [A-Z ]+-----[\s\S]*?(?:-----END [A-Z ]+-----|\z)|\bsk-[\w-]{8,}|\bgh[oprsu]_\w{10,}|\bgithub_pat_\w{10,}|\bglpat-[\w-]{10,}"
        + @"|\bAIza[\w-]{10,}|\bya29\.[\w.-]+|\bGOCSPX-[\w-]+|\b1//[\w-]{20,}|\beyJ[\w-]{5,}(?:\.[\w-]+)*|\bAKIA[0-9A-Z]{12,}|\bxox[a-z]-[\w-]+"
        + @"|(?<=\b[Bb]earer\s+)[\w.~+/=-]{8,}|(?<=\b[Bb]asic\s+)(?=[A-Za-z+/]*[\d=])[\w+/=]{8,}", RegexOptions.CultureInvariant, Limite)]
    private static partial Regex Secretos();

    [GeneratedRegex(@"(?<antes>(?:password|passwd|pwd|contrase[ñn]a|secret|secreto|(?<!PublicKey)token|api[_-]?key|authorization|cookie|credential|session[_-]?key)[\\""']*\s*[:=]\s*[\\""']*)"
        + $@"(?<valor>(?!(?:Bearer|Basic)\s)[^\s\\""',;}}{Marcas}]{{4,}})", Opciones, Limite)]
    private static partial Regex ConNombreDeSecreto();

    [GeneratedRegex("(?<![0-9a-z])(?:[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[0-9a-f]{32})(?![0-9a-z])", Opciones, Limite)]
    private static partial Regex Uuid();

    // Un SID también es largo, pero se dice que lo es.
    [GeneratedRegex(@"(?<![\w-])(?!S-1-\d)(?=[\w-]*\d)(?=[\w-]*[a-z])[a-z0-9_-]{32,}", Opciones, Limite)]
    private static partial Regex ClaveLarga();

    [GeneratedRegex("(?<![A-Za-z0-9+/=])[A-Za-z0-9+/]{40,}={0,2}", RegexOptions.CultureInvariant, Limite)]
    private static partial Regex ClaveEnBase64();

    [GeneratedRegex(@"OneDrive - ([^\\/]+)", Opciones, Limite)]
    private static partial Regex EmpresaDeOneDrive();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])(?<esquema>[a-z][a-z0-9+.-]{1,20})://(?<resto>[^\s""'<>«»|]+)", Opciones, Limite)]
    private static partial Regex Direcciones();

    [GeneratedRegex(@":\d{1,5}$", RegexOptions.CultureInvariant, Limite)]
    private static partial Regex Puerto();

    [GeneratedRegex($@"(?<![\p{{L}}\p{{N}}._+{Marcas}-])[\p{{L}}\p{{N}}._+{Marcas}-]+(?:@|%40)[\p{{L}}\p{{N}}{Marcas}-]+(?:\.[\p{{L}}\p{{N}}{Marcas}-]+)*\.\p{{L}}{{2,}}", Opciones, Limite)]
    private static partial Regex Correos();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])S-1-\d+(?:-\d+){3,}", Opciones, Limite)]
    private static partial Regex OtrosSid();

    [GeneratedRegex("(?<![0-9a-f:-])[0-9a-f]{2}(?:[:-][0-9a-f]{2}){5}(?![0-9a-f:-])", Opciones, Limite)]
    private static partial Regex Mac();

    // Cuatro números con puntos detrás de «versión» o de una app son una versión.
    [GeneratedRegex(@"(?<![\d.])(?<!(?:versi[oó]n|Atalaia|Claude|Code|agy|Antigravity|Gemini|\bv)[""'\s:=_]{0,4})\d{1,3}(?:\.\d{1,3}){3}(?![\d.]*\d)", Opciones, Limite)]
    private static partial Regex Ipv4();

    [GeneratedRegex("(?<![0-9a-z:.])[0-9a-f]{0,4}(?::[0-9a-f]{0,4}){2,7}(?![0-9a-z:])", Opciones, Limite)]
    private static partial Regex Ipv6();

    // «Host desconocido. (proxy.empresa.local:8080)». Sin puerto, solo en minúsculas y con un final de los que hay: «System.Net» no lo es.
    [GeneratedRegex(@"(?<![\p{L}\p{N}._@/\\-])(?:(?:[\p{L}\p{N}-]+\.)+\p{L}{2,24}(?=:\d{2,5}(?!\d))"
        + @"|(?-i:(?:[a-z0-9-]+\.)+(?:com|net|org|es|eu|gal|cat|local|lan|corp|intranet|internal|home|io|dev|cloud|co|uk|fr|de|pt|it|us|mx|ar|edu|gob|gov|info))(?![\w.-]*\w)|(?<=\()(?!localhost:)[\p{L}\p{N}-]+(?=:\d{2,5}\)))", Opciones, Limite)]
    private static partial Regex Servidores();

    // Un trozo de ruta puede llevar espacios, pero no acabar en uno; un apóstrofo que cierra comillas no es suyo.
    // Y otra ruta que empieza no es un trozo de esta.
    private const string NoEmpiezaOtra = @"(?![\uE000\uE001]|%[A-Z]+%|(?<=\s)~[\\/])";
    private const string Trozo = $@"(?:{NoEmpiezaOtra}[^\\/:*?""<>|\r\n\t']|'(?![\s.,;:)\]}}]|$))";
    private const string UltimoTrozo = $@"(?:{NoEmpiezaOtra}[^\\/:*?""<>|\r\n\t',;()\[\]{{}}«»·→]|'(?![\s.,;:)\]}}]|$))";
    private const string RestoDeRuta = $@"(?:{Barra}{Trozo}{{1,255}}?(?<!\s)(?={Barra}))*(?:{Barra}{UltimoTrozo}*)?";

    [GeneratedRegex($@"(?<![\w:\\%{Marcas}])\\{{2,4}}[\w${Marcas}][\w.${Marcas}-]*{RestoDeRuta}", Opciones | RegexOptions.Multiline, Limite)]
    private static partial Regex RutasDeRed();

    [GeneratedRegex($@"(?:(?<raiz>(?<![\p{{L}}\p{{N}}])[a-z](?::|%3A)|[\uE000\uE001]|%(?:USERPROFILE|HOMEPATH|LOCALAPPDATA|APPDATA|TEMP|TMP|OneDrive\w*)%|(?<![\w~])~)(?={Barra})"
        + $@"|(?<raiz>(?<![\w.:/])/(?:home|Users|mnt/[a-z]|c)(?=/)))(?<resto>{RestoDeRuta})", Opciones | RegexOptions.Multiline, Limite)]
    private static partial Regex Rutas();

    [GeneratedRegex(Barra, Opciones, Limite)]
    private static partial Regex TrozosDeRuta();

    // Claude Code llama a la carpeta de cada proyecto como su ruta, con guiones: «C--Users-ana-Proyectos-tesis».
    [GeneratedRegex(@"(?<![\p{L}\p{N}])[a-z]--[^\s""'<>|\\/:]+", Opciones, Limite)]
    private static partial Regex CarpetaDeProyecto();

    [GeneratedRegex(@"\.(?:7z|asar|bak|bat|cmd|config|cs|csv|db|dll|docx?|exe|html?|ico|ini|jpe?g|jsx?|jsonl?|key|lnk|lock|log|md|msix|nupkg|pdb|pdf|png|pptx?|ps1|py|roto|sql"
        + @"|tmp|toml|tsx?|txt|xaml|xlsx?|xml|ya?ml|zip)(?![\p{L}\p{N}])", Opciones, Limite)]
    private static partial Regex Extension();

    [GeneratedRegex(@"^(?:[\w.-]+\.(?:cs|xaml|dll)|(?:Atalaia[\w.]*|claude|claude-desktop|agy|node|Antigravity|Gemini|Update|git|gh)\.exe"
        + @"|(?:ajustes|bandeja|uso|hooks|config|settings|claude_desktop_config|\.credentials|\.claude)\.json|registro(?:\.1)?\.log|bitacora\.jsonl|ultimo-fallo[\w-]*\.txt)$", Opciones, Limite)]
    private static partial Regex DeLaApp();

    // Dentro de lo que se queda, las carpetas con nombre de cuenta.
    [GeneratedRegex($@"(?<=ClaudeProfiles{Barra})[^\\/%""']+|(?<=Atalaia[^\\/]*{Barra}claude{Barra}claude-)[^\\/%""']+", Opciones, Limite)]
    private static partial Regex CarpetaDeCuenta();

    // Lo que el registro dice de una cuenta que ya no está en el equipo, y por eso no está entre los datos.
    [GeneratedRegex(@"(?<=(?<![\p{L}\p{N}])claude:)[^\s:;,()""'\\/→]+|(?<=Perfil nuevo de Claude: )[^\r\n]+|(?<=segundo plano en )[^:\r\n]+", Opciones, Limite)]
    private static partial Regex CuentaQueNoEsta();
}
