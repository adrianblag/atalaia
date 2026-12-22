using System.Buffers;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Atalaia.Comun;
using Atalaia.Estado;
using Atalaia.Idioma;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Atalaia.Cuentas;

/// <summary>Una cuenta encontrada en el equipo, antes de aplicarle los ajustes.</summary>
public sealed record CuentaDescubierta
{
    /// <summary>Id estable: <c>claude</c> (perfil por defecto), <c>claude:&lt;perfil&gt;</c> o <c>google</c>.</summary>
    public required string Id { get; init; }

    public required AppDeCuenta App { get; init; }

    /// <summary>El nombre si el usuario no ha puesto otro («Claude · Trabajo 2»).</summary>
    public required string NombrePorDefecto { get; init; }

    /// <summary>El plan que se sabe sin leer el uso: «Claude» o «Google AI».</summary>
    public required string Plan { get; init; }

    /// <summary>La carpeta del perfil con nombre (como está en disco); null en el por defecto y en Google.</summary>
    public string? Perfil { get; init; }

    /// <summary>Google: si está Gemini (la tarjeta lleva «Abrir Gemini»).</summary>
    public bool Gemini { get; init; }

    /// <summary>Google: el ejecutable de Antigravity.</summary>
    public string? Ejecutable { get; init; }

    /// <summary>
    /// Claude: la cuenta del perfil (<c>config.json</c> › <c>lastKnownAccountUuid</c>), para filtrar sesiones y avisar si
    /// el inicio de sesión de uso es de otra cuenta (fases 2 y 3). Null si el perfil no ha iniciado sesión.
    /// No sale en <see cref="ToString"/>: no va al registro.
    /// </summary>
    public string? CuentaUuid { get; init; }

    /// <summary>
    /// Claude: la carpeta de datos del perfil (donde están su <c>config.json</c> y su <c>claude_desktop_config.json</c>). Null
    /// si está <see cref="SinEstrenar"/>.
    /// </summary>
    public string? Carpeta { get; init; }

    /// <summary>Claude: está instalado y no se ha abierto nunca (solo el perfil por defecto).</summary>
    public bool SinEstrenar { get; init; }

    /// <summary>
    /// Claude: «Seguir en segundo plano al cerrar» (<c>preferences.menuBarEnabled</c>) como está ahora en el perfil; null
    /// si no se puede leer.
    /// </summary>
    public bool? SegundoPlano { get; init; }

    private bool PrintMembers(StringBuilder texto)
    {
        texto.Append($"Id = {Id}, App = {App}, Perfil = {Perfil}, Gemini = {Gemini}, ConCuenta = {CuentaUuid is not null}, SegundoPlano = {SegundoPlano}, SinEstrenar = {SinEstrenar}");
        return true;
    }
}

/// <summary>
/// Lo que hay en el equipo: las cuentas, en su orden por defecto (Claude, el perfil por defecto y luego los demás por
/// nombre, y Google), y las apps instaladas, también las que no dan ninguna.
/// </summary>
public sealed record Descubrimiento(ImmutableArray<CuentaDescubierta> Cuentas, AppsDelEquipo Apps);

/// <summary>De dónde salen las cuentas (en las pruebas, un doble).</summary>
public interface IDescubridorDeCuentas
{
    Descubrimiento Descubrir();
}

/// <summary>
/// Busca las cuentas del equipo: los perfiles de Claude Desktop (si está instalado) con la cuenta de cada uno, y
/// Antigravity con Gemini (Google AI). Barato: dos listados de carpetas y, por perfil, un <c>config.json</c> pequeño que
/// solo se vuelve a leer si cambia; las claves de desinstalación, solo si una app no está en su sitio de siempre.
/// </summary>
/// <param name="instalada">Dónde está una app según Windows: su nombre y su exe → la ruta (<see cref="AppsInstaladas.Buscar"/>).</param>
public sealed class DescubridorDeCuentas(RutasDeClaude rutas, string? programasDelUsuario = null, string? programas = null, Func<bool>? claudeInstalado = null,
    Func<string, string, string?>? instalada = null) : IDescubridorDeCuentas
{
    private readonly Func<string, string, string?> _instalada = instalada ?? AppsInstaladas.Buscar;
    private readonly string _programasDelUsuario = programasDelUsuario ?? Path.Combine(rutas.CarpetaLocal, "Programs");
    private readonly string _programas = programas ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    private readonly Func<bool> _claudeInstalado = claudeInstalado ?? ClaudeEstaInstalado;
    private readonly Dictionary<string, (DateTime Escrito, long Largo, string? Uuid)> _cuentas = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (DateTime Escrito, long Largo, bool? Valor)> _segundoPlano = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _cerrojo = new();

    public Descubrimiento Descubrir()
    {
        var cuentas = ImmutableArray.CreateBuilder<CuentaDescubierta>();
        var claude = _claudeInstalado() ? InstalacionDeClaude.Actual : ClaudeClasico() ? InstalacionDeClaude.Clasica : InstalacionDeClaude.No;
        if (claude == InstalacionDeClaude.Actual)
        {
            // También sin estrenar: una persona nueva ve su cuenta y qué le falta, no un panel vacío.
            cuentas.Add(Claude(RutasDeClaude.IdPorDefecto, null, rutas.PerfilPorDefecto()));
            foreach (var (perfil, carpeta) in PerfilesConNombre())
                cuentas.Add(Claude(RutasDeClaude.IdDePerfil(perfil), perfil, carpeta));
        }

        var antigravity = new[] { Path.Combine(_programasDelUsuario, "antigravity", "Antigravity.exe"), Path.Combine(_programas, "Antigravity", "Antigravity.exe") }
            .FirstOrDefault(File.Exists) ?? _instalada("Antigravity", "Antigravity.exe");
        var gemini = RutaDeGemini(rutas.CarpetaLocal, _instalada) is not null;
        if (antigravity is not null)
        {
            cuentas.Add(new CuentaDescubierta
            {
                Id = "google",
                App = AppDeCuenta.Antigravity,
                NombrePorDefecto = "Google AI",
                Plan = "Google AI",
                Ejecutable = antigravity,
                Gemini = gemini,
            });
        }
        return new Descubrimiento(cuentas.ToImmutable(), new AppsDelEquipo(claude, antigravity is not null, gemini));
    }

    /// <summary>
    /// El lanzador de Gemini, que elige la versión vigente (<c>app-x.y.z</c>) y, si ya está abierta, la trae: en su sitio de
    /// siempre o donde diga Windows. Null si no está instalado.
    /// </summary>
    public static string? RutaDeGemini(string carpetaLocal, Func<string, string, string?>? instalada = null)
    {
        var deSiempre = Path.Combine(carpetaLocal, "Google", "Gemini", "Gemini.exe");
        return File.Exists(deSiempre) ? deSiempre : (instalada ?? AppsInstaladas.Buscar)("Gemini", "Gemini.exe");
    }

    /// <summary>
    /// El nombre por defecto de un perfil: «Claude · » y la carpeta con la primera letra en mayúscula, los guiones como
    /// espacios y un espacio antes de la cifra final (<c>trabajo2</c> → «Trabajo 2»). El perfil por defecto, «Principal».
    /// </summary>
    public static string NombreDePerfil(string? carpeta)
    {
        if (carpeta is null) return T.Cuentas_Principal;
        var texto = new StringBuilder();
        for (var i = 0; i < carpeta.Length; i++)
        {
            var c = carpeta[i] is '-' or '_' ? ' ' : carpeta[i];
            if (char.IsDigit(c) && i > 0 && char.IsLetter(carpeta[i - 1])) texto.Append(' ');
            texto.Append(c);
        }
        var nombre = string.Join(' ', texto.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (nombre.Length == 0) nombre = carpeta;
        return "Claude · " + char.ToUpper(nombre[0], System.Globalization.CultureInfo.CurrentCulture) + nombre[1..];
    }

    private CuentaDescubierta Claude(string id, string? perfil, string? carpeta) => new()
    {
        Id = id,
        App = AppDeCuenta.Claude,
        NombrePorDefecto = NombreDePerfil(perfil),
        Plan = "Claude",
        Perfil = perfil,
        CuentaUuid = carpeta is null ? null : CuentaDe(Path.Combine(carpeta, "config.json")),
        Carpeta = carpeta,
        SegundoPlano = carpeta is null ? null : SegundoPlanoDe(carpeta),
        SinEstrenar = carpeta is null,
    };

    // El Claude Desktop del instalador antiguo (Squirrel): %LOCALAPPDATA%\AnthropicClaude\app-<versión>\claude.exe. Al
    // desinstalarlo puede quedar la carpeta: cuenta solo si está el programa.
    private bool ClaudeClasico()
    {
        try
        {
            var raiz = Path.Combine(rutas.CarpetaLocal, "AnthropicClaude");
            return Directory.Exists(raiz) && Directory.EnumerateDirectories(raiz, "app-*").Any(c => File.Exists(Path.Combine(c, "claude.exe")));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Como la cuenta: solo se vuelve a leer si el archivo cambia de fecha o de tamaño (la app lo reescribe a menudo).
    private bool? SegundoPlanoDe(string carpeta)
    {
        try
        {
            var info = new FileInfo(Path.Combine(carpeta, ConfigDePerfil.Archivo));
            var clave = info.Exists ? (info.LastWriteTimeUtc, info.Length) : (DateTime.MinValue, -1L);
            lock (_cerrojo)
            {
                if (_segundoPlano.TryGetValue(carpeta, out var c) && c.Escrito == clave.Item1 && c.Largo == clave.Item2) return c.Valor;
            }
            var valor = ConfigDePerfil.LeerSegundoPlano(carpeta);
            lock (_cerrojo) _segundoPlano[carpeta] = (clave.Item1, clave.Item2, valor);
            return valor;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Los perfiles con nombre de las dos rutas, juntos por nombre (sin distinguir mayúsculas), en orden. Una carpeta es
    // un perfil si la app ya la ha usado (tiene su config.json); si está en las dos rutas, vale la que lo tenga
    // (primero la del paquete, que es donde escribe la app).
    private IEnumerable<(string Perfil, string Carpeta)> PerfilesConNombre()
    {
        var perfiles = new SortedDictionary<string, (string Perfil, string Carpeta)>(StringComparer.OrdinalIgnoreCase);
        foreach (var raiz in new[] { rutas.PerfilesDelPaquete, rutas.PerfilesReales })
        {
            IEnumerable<string> carpetas;
            try { carpetas = Directory.Exists(raiz) ? Directory.EnumerateDirectories(raiz) : []; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            foreach (var carpeta in carpetas)
            {
                var nombre = Path.GetFileName(carpeta);
                if (perfiles.ContainsKey(nombre) || !EsPerfil(carpeta)) continue;
                perfiles[nombre] = (nombre, carpeta);
            }
        }
        return perfiles.Values;
    }

    private static bool EsPerfil(string carpeta) =>
        File.Exists(Path.Combine(carpeta, "config.json")) || File.Exists(Path.Combine(carpeta, "claude_desktop_config.json"));

    // La cuenta de un perfil, con caché por fecha y tamaño del archivo (la app lo reescribe a menudo, pero no cambia de
    // cuenta casi nunca).
    private string? CuentaDe(string config)
    {
        try
        {
            var info = new FileInfo(config);
            if (!info.Exists) return null;
            lock (_cerrojo)
            {
                if (_cuentas.TryGetValue(config, out var c) && c.Escrito == info.LastWriteTimeUtc && c.Largo == info.Length) return c.Uuid;
            }
            var uuid = LectorDeConfigClaude.CuentaDelPerfil(config);
            lock (_cerrojo) _cuentas[config] = (info.LastWriteTimeUtc, info.Length, uuid);
            return uuid;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool ClaudeEstaInstalado()
    {
        // La app pide Windows 10 o posterior; la comprobación es para el analizador de plataformas.
        if (!OperatingSystem.IsWindowsVersionAtLeast(8)) return true;
        uint cuantos = 0, largo = 0;
        var error = PInvoke.GetPackagesByPackageFamily(RutasDeClaude.FamiliaDelPaquete, ref cuantos, default, ref largo, default);
        // Con búferes vacíos, si hay paquetes contesta ERROR_INSUFFICIENT_BUFFER y dice cuántos.
        if (error == WIN32_ERROR.ERROR_INSUFFICIENT_BUFFER || error == WIN32_ERROR.ERROR_SUCCESS) return cuantos > 0;
        Registro.Aviso("Cuentas", $"No se ha podido saber si Claude Desktop está instalado ({error}); se da por instalado");
        return true;
    }
}

/// <summary>
/// Lee del <c>config.json</c> de un perfil de Claude Desktop solo <c>lastKnownAccountUuid</c>. Ese archivo guarda también
/// los tokens de la sesión (<c>oauth:tokenCache*</c>): se recorre con <see cref="Utf8JsonReader"/> en el primer nivel,
/// saltando los demás valores sin convertirlos nunca en texto, se para al encontrar el campo y el búfer se borra al acabar.
/// </summary>
public static class LectorDeConfigClaude
{
    private const int TamanoMaximo = 4 * 1024 * 1024;

    /// <summary>El UUID de la cuenta del perfil, o null si no lo tiene o el archivo no se puede leer.</summary>
    public static string? CuentaDelPerfil(string config)
    {
        byte[]? bufer = null;
        var leidos = 0;
        try
        {
            // La app lo reescribe mientras está abierta: se comparte todo para no estorbarla.
            using var flujo = new FileStream(config, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
            if (flujo.Length is 0 or > TamanoMaximo) return null;
            bufer = ArrayPool<byte>.Shared.Rent((int)flujo.Length);
            int n;
            while (leidos < bufer.Length && (n = flujo.Read(bufer, leidos, bufer.Length - leidos)) > 0) leidos += n;
            return CuentaDelPerfil(bufer.AsSpan(0, leidos));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (bufer is not null)
            {
                CryptographicOperations.ZeroMemory(bufer.AsSpan(0, leidos));
                ArrayPool<byte>.Shared.Return(bufer);
            }
        }
    }

    /// <summary>Lo mismo, sobre los bytes del archivo.</summary>
    public static string? CuentaDelPerfil(ReadOnlySpan<byte> json)
    {
        try
        {
            var lector = new Utf8JsonReader(json, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (!lector.Read() || lector.TokenType != JsonTokenType.StartObject) return null;
            while (lector.Read() && lector.TokenType == JsonTokenType.PropertyName)
            {
                var esLaCuenta = lector.ValueTextEquals("lastKnownAccountUuid"u8);
                if (!lector.Read()) return null;
                if (esLaCuenta)
                    return lector.TokenType == JsonTokenType.String && Guid.TryParse(lector.GetString(), out var uuid) ? uuid.ToString("D") : null;
                // Cualquier otro valor (también los tokens) se salta sin leerlo.
                if (!lector.TrySkip()) return null;
            }
            return null;
        }
        catch (JsonException)
        {
            // A medio escribir o roto: se vuelve a probar cuando cambie.
            return null;
        }
    }
}
