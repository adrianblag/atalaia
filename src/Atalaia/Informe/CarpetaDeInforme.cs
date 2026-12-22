using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Unicode;
using Atalaia.Comun;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Atalaia.Informe;

/// <summary>
/// La carpeta de un informe: <c>Descargas\Atalaia\informe AAAA-MM-DD HH.MM</c> o, si ahí no se puede escribir,
/// <c>%USERPROFILE%\Atalaia\…</c>. A la vista, porque la persona la va a abrir y porque la abre su Claude, que es una app
/// empaquetada: lo que escribiese bajo <c>%LOCALAPPDATA%</c> o <c>%TEMP%</c>, Windows lo desviaría a otro sitio.
/// </summary>
internal sealed class CarpetaDeInforme
{
    public const string Guia = "CLAUDE.md";
    public const string Problemas = "problemas-conocidos.md";
    public const string Basico = "informe-basico.md";
    public const string Equipo = "equipo.json";
    public const string RegistroDepurado = "registro.txt";
    public const string UltimoFallo = "ultimo-fallo.txt";

    /// <summary>El que escribe el agente.</summary>
    public const string DelAgente = "informe.md";

    public const string Zip = "atalaia-informe.zip";

    /// <summary>El archivo que dice que la carpeta la ha hecho Atalaia, y cuándo. Sin él no se borra nada.</summary>
    internal const string Marca = ".atalaia-informe";

    private const string PrincipioDeLaMarca = "Carpeta de un informe de Atalaia · ";

    public static readonly TimeSpan Caducidad = TimeSpan.FromDays(30);

    // Lo que va en el ZIP: lo que cuenta algo del fallo. La guía es la misma para todos.
    private static readonly string[] ParaEnviar = [DelAgente, Basico, UltimoFallo, RegistroDepurado, Equipo];

    // Ninguno pasa de 300 KB; más, es que alguien ha metido otra cosa.
    private const long MaximoPorArchivo = 1024 * 1024;

    private CarpetaDeInforme(string ruta) => Ruta = ruta;

    public string Ruta { get; }

    /// <summary>Dónde pueden ir los informes, por orden.</summary>
    public static ImmutableArray<string> RaicesDelUsuario() => Raices(
        Descargas(),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        [Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Path.GetTempPath()]);

    /// <param name="desviadas">Las que Windows desvía a las apps empaquetadas.</param>
    internal static ImmutableArray<string> Raices(string? descargas, string usuario, IEnumerable<string> desviadas) =>
    [
        .. new[] { descargas, usuario }
            .Where(r => r is not null && Path.IsPathFullyQualified(r) && !desviadas.Any(d => Dentro(r, d)))
            .Select(r => Path.Combine(r!, Identidad.Nombre)),
    ];

    /// <summary>Hace la carpeta en la primera raíz que se deje; null si en ninguna.</summary>
    public static CarpetaDeInforme? Crear(IEnumerable<string> raices, DateTimeOffset ahora)
    {
        foreach (var raiz in raices)
        {
            try
            {
                var nombre = "informe " + ahora.ToString("yyyy-MM-dd HH.mm", CultureInfo.InvariantCulture);
                var ruta = Path.Combine(raiz, nombre);
                for (var n = 2; Path.Exists(ruta); n++) ruta = Path.Combine(raiz, $"{nombre} ({n})");
                Directory.CreateDirectory(ruta);
                var carpeta = new CarpetaDeInforme(ruta);
                carpeta.Marcar(ahora);
                return carpeta;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // Descargas en una unidad que no está, o protegida contra programas desconocidos: se prueba la siguiente.
                Registro.Aviso("Informe", "No se puede escribir en una de las carpetas del informe: " + ex.GetType().Name);
            }
        }
        return null;
    }

    private void Marcar(DateTimeOffset hecha)
    {
        Escribir(Marca, PrincipioDeLaMarca + hecha.ToString("O", CultureInfo.InvariantCulture));
        File.SetAttributes(Path.Combine(Ruta, Marca), FileAttributes.Hidden);
    }

    public void Escribir(string nombre, string texto) => File.WriteAllText(Path.Combine(Ruta, nombre), texto);

    /// <summary>
    /// Hace <see cref="Zip"/> y devuelve su ruta. Solo entran los archivos de la lista, y depurados otra vez: por la carpeta ha
    /// pasado un agente, que puede haber escrito en cualquiera o haber puesto un enlace a otro sitio.
    /// </summary>
    public string Empaquetar(Func<string, string> limpiar)
    {
        var destino = Path.Combine(Ruta, Zip);
        var temporal = destino + ".tmp";
        using (var zip = new ZipArchive(File.Create(temporal), ZipArchiveMode.Create))
        {
            foreach (var nombre in ParaEnviar)
            {
                if (Leer(nombre, MaximoPorArchivo) is not { } texto) continue;
                using var entrada = zip.CreateEntry(nombre).Open();
                entrada.Write(Encoding.UTF8.GetBytes(limpiar(texto)));
            }
        }
        File.Move(temporal, destino, overwrite: true);
        return destino;
    }

    /// <summary>El texto de un archivo de la carpeta, como mucho <paramref name="maximo"/> bytes; null si no está o no se puede leer.</summary>
    public string? Leer(string nombre, long maximo)
    {
        try
        {
            var info = new FileInfo(Path.Combine(Ruta, nombre));
            // Un enlace lleva a un archivo de otro sitio. LinkTarget no confunde los de OneDrive, que también son especiales.
            if (!info.Exists || info.LinkTarget is not null || new DirectoryInfo(Ruta).LinkTarget is not null) return null;
            using var flujo = info.Open(FileMode.Open, FileAccess.Read, FileShare.Read);
            var bytes = new byte[Math.Min(flujo.Length, maximo)];
            flujo.ReadExactly(bytes);
            var texto = Descodificar(bytes);
            return flujo.Length <= maximo ? texto : texto[..(texto.LastIndexOf('\n') + 1)] + "\n[…]\n";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Borra los informes de hace más de <see cref="Caducidad"/>.</summary>
    public static void BorrarViejos(IEnumerable<string> raices, DateTimeOffset ahora) => Borrar(raices, hecha => ahora - hecha > Caducidad);

    /// <summary>Borra todos los informes (al desinstalar).</summary>
    public static void BorrarTodo(IEnumerable<string> raices) => Borrar(raices, _ => true);

    private static void Borrar(IEnumerable<string> raices, Func<DateTimeOffset, bool> cual)
    {
        foreach (var raiz in raices)
        {
            Probar(() =>
            {
                if (!Directory.Exists(raiz)) return;
                foreach (var ruta in Directory.GetDirectories(raiz, "informe *")) Probar(() => BorrarUna(ruta, cual));
                BorrarSiVacia(raiz);
            });
        }

        // Cada carpeta por su lado: una en uso no puede dejar las demás sin borrar.
        static void Probar(Action borrar)
        {
            try
            {
                borrar();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Registro.Aviso("Informe", "No se han podido borrar informes viejos: " + ex.GetType().Name);
            }
        }
    }

    // Solo las carpetas con la marca, y dentro solo los archivos que hace Atalaia: si alguien ha guardado ahí algo suyo, se queda.
    private static void BorrarUna(string ruta, Func<DateTimeOffset, bool> cual)
    {
        if (new DirectoryInfo(ruta).LinkTarget is not null || FechaDeLaMarca(ruta) is not { } hecha || !cual(hecha)) return;
        // Los permisos que se le den a Claude Code en la carpeta los apunta él aquí.
        var ajustes = Path.Combine(ruta, ".claude");
        if (new DirectoryInfo(ajustes) is { Exists: true, LinkTarget: null })
        {
            File.Delete(Path.Combine(ajustes, "settings.local.json"));
            BorrarSiVacia(ajustes);
        }
        // La marca, la última: si algo falla a medias, la próxima vez se acaba.
        foreach (var nombre in (string[])[.. ParaEnviar, Guia, Problemas, Zip, Zip + ".tmp"]) File.Delete(Path.Combine(ruta, nombre));
        if (!Directory.EnumerateFileSystemEntries(ruta).All(e => Path.GetFileName(e) == Marca)) return;
        File.Delete(Path.Combine(ruta, Marca));
        try
        {
            Directory.Delete(ruta);
        }
        catch (IOException)
        {
            // Una sesión de Claude Code sigue abierta en ella: con la marca otra vez, se quitará en otra ocasión.
            new CarpetaDeInforme(ruta).Marcar(hecha);
            throw;
        }
    }

    private static void BorrarSiVacia(string carpeta)
    {
        if (!Directory.EnumerateFileSystemEntries(carpeta).Any()) Directory.Delete(carpeta);
    }

    private static DateTimeOffset? FechaDeLaMarca(string ruta)
    {
        var marca = Path.Combine(ruta, Marca);
        return File.Exists(marca) && File.ReadLines(marca).FirstOrDefault() is { } linea && linea.StartsWith(PrincipioDeLaMarca, StringComparison.Ordinal)
            && DateTimeOffset.TryParse(linea.AsSpan(PrincipioDeLaMarca.Length), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var hecha) ? hecha : null;
    }

    // Lo que escribe un agente puede venir de la terminal, que no siempre escribe en UTF-8.
    private static string Descodificar(byte[] bytes)
    {
        if (bytes is [0xFF, 0xFE, ..]) return Encoding.Unicode.GetString(bytes.AsSpan(2));
        if (bytes is [0xFE, 0xFF, ..]) return Encoding.BigEndianUnicode.GetString(bytes.AsSpan(2));
        var sinMarca = bytes is [0xEF, 0xBB, 0xBF, ..] ? bytes.AsSpan(3) : bytes;
        // El tope puede cortar una letra por la mitad: se quita.
        for (var n = 0; n < 4 && n <= sinMarca.Length; n++)
            if (Utf8.IsValid(sinMarca[..^n])) return Encoding.UTF8.GetString(sinMarca[..^n]);
        return Encoding.Latin1.GetString(sinMarca);
    }

    private static bool Dentro(string ruta, string carpeta) =>
        carpeta.Length > 0 && (Path.TrimEndingDirectorySeparator(ruta) + '\\').StartsWith(Path.TrimEndingDirectorySeparator(carpeta) + '\\', StringComparison.OrdinalIgnoreCase);

    internal static string? Descargas()
    {
        var resultado = PInvoke.SHGetKnownFolderPath(PInvoke.FOLDERID_Downloads, KNOWN_FOLDER_FLAG.KF_FLAG_DEFAULT, null, out var ruta);
        // Con DangerousGetHandle: el ToString de un SafeHandle dice el nombre de su clase.
        using (ruta) return resultado.Succeeded ? Marshal.PtrToStringUni(ruta.DangerousGetHandle()) : null;
    }
}
