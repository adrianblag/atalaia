using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Atalaia.Comun;
using Atalaia.Estado;
using Atalaia.Idioma;

namespace Atalaia.Conversaciones;

/// <summary>Cómo acabó instalar o quitar el complemento: bien, o el texto que se le enseña al usuario.</summary>
public readonly record struct ResultadoDelComplemento(bool Bien, string? Fallo)
{
    public static ResultadoDelComplemento Hecho { get; } = new(true, null);
}

/// <summary>
/// El complemento de Antigravity: la carpeta <c>~/.gemini/config/plugins/atalaia/</c> con
/// <c>plugin.json</c>, <c>hooks.json</c> (sin <c>$schema</c>) y una copia de <c>Atalaia.Hook.exe</c>. La app y
/// <c>agy</c> cargan los plugins de esa carpeta (la app, sin reiniciarse). Solo se instala o se quita cuando el usuario
/// lo pide; al arrancar, si está instalado, se pone al día con el hook de esta versión de la app. Un <c>hooks.json</c> sin un
/// exe que funcione haría fallar cada paso del agente: si falta (el antivirus) o no arranca (AppLocker), se quita.
/// </summary>
public sealed class ComplementoDeAntigravity
{
    /// <summary>El nombre de la carpeta del plugin (y su <c>name</c>): es lo que el usuario ve en Antigravity.</summary>
    public const string Nombre = Identidad.Complemento;

    /// <summary>Los eventos que escucha: bastan para trabajando y libre, y cada uno de más cuesta un proceso.</summary>
    public static readonly string[] Eventos = ["SessionStart", "PreInvocation", "Stop"];

    /// <summary>Lo que tarda el hook (unos 60 ms) y bastante margen: el agente lo espera, pero nunca más de esto.</summary>
    public const int Timeout = 5;

    /// <summary>El ejecutable del hook. En la app publicada va entero en este archivo; al compilar en local, con su .dll y sus .json al lado.</summary>
    public const string Hook = "Atalaia.Hook.exe";

    private const string Patron = "Atalaia.Hook.*";

    private readonly string _plugins;
    private readonly string _origen;
    private readonly string _version;
    private readonly Func<string, bool> _arranca;
    private readonly Lock _cerrojo = new();
    private EstadoDelComplemento _estado = EstadoDelComplemento.NoAplica;

    /// <param name="plugins">La carpeta de plugins de Antigravity (<see cref="CarpetaDePlugins"/>).</param>
    /// <param name="origen">Dónde están los archivos del hook de la app (<see cref="OrigenDeLaApp"/>).</param>
    /// <param name="arranca">Si el hook de esa ruta arranca y contesta (en las pruebas, un doble).</param>
    public ComplementoDeAntigravity(string plugins, string origen, string version = "0", Func<string, bool>? arranca = null)
    {
        _plugins = plugins;
        _origen = origen;
        _version = version;
        _arranca = arranca ?? Arranca;
    }

    /// <summary><c>%USERPROFILE%\.gemini\config\plugins</c>.</summary>
    public static string CarpetaDePlugins => Identidad.CarpetaDeComplementos;

    /// <summary>La carpeta <c>hook</c> junto al ejecutable de la app (la llena la compilación).</summary>
    public static string OrigenDeLaApp => Path.Combine(AppContext.BaseDirectory, "hook");

    /// <summary>La carpeta del plugin.</summary>
    public string Carpeta => Path.Combine(_plugins, Nombre);

    /// <summary>Lo último que se ha mirado.</summary>
    public EstadoDelComplemento Estado
    {
        get { lock (_cerrojo) return _estado; }
    }

    /// <summary>Ha cambiado <see cref="Estado"/>. Llega en el hilo que lo ha mirado.</summary>
    public event EventHandler<EstadoDelComplemento>? Cambio;

    /// <summary>
    /// Mira si está instalado (el <c>hooks.json</c> y el hook en su carpeta) y avisa si ha cambiado. Barato: dos
    /// <c>File.Exists</c>. Con <paramref name="ponerAlDia"/>, si está instalado y difiere de lo de esta versión, lo
    /// reescribe.
    /// </summary>
    public EstadoDelComplemento Mirar(bool ponerAlDia = false)
    {
        var (hooks, hook) = (Path.Combine(Carpeta, "hooks.json"), Path.Combine(Carpeta, Hook));
        var instalado = File.Exists(hooks);
        if (instalado && !File.Exists(hook))
        {
            Registro.Aviso("Antigravity", "Falta el ejecutable del complemento (¿el antivirus?): se quita su hooks.json");
            Borrar(hooks);
            instalado = false;
        }
        if (instalado && ponerAlDia)
        {
            try
            {
                if (Escribir(soloSiCambia: true))
                {
                    instalado = _arranca(hook);
                    if (!instalado) Borrar(hooks);
                    Registro.Info("Antigravity", instalado ? "Complemento puesto al día con esta versión" : "El complemento de esta versión no arranca: quitado");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Registro.Aviso("Antigravity", "No se ha podido poner al día el complemento: " + ex.GetType().Name);
            }
        }
        return Poner(instalado ? EstadoDelComplemento.Instalado : EstadoDelComplemento.SinInstalar);
    }

    /// <summary>
    /// Lo instala (o lo repara): primero el hook, luego <c>hooks.json</c> y al final <c>plugin.json</c>, que lo marca como
    /// plugin. Después lo ejecuta una vez: si no arranca, lo quita y lo dice. Basta con que exista <c>~/.gemini</c>: hasta que
    /// alguien instala un plugin, Antigravity no crea lo demás.
    /// </summary>
    public ResultadoDelComplemento Instalar()
    {
        if (!Directory.Exists(Path.GetDirectoryName(Path.GetDirectoryName(_plugins)))) return new(false, T.Antigravity_SinConfiguracion);
        if (!File.Exists(Path.Combine(_origen, Hook))) return new(false, T.Antigravity_FaltaHook);
        try
        {
            Escribir(soloSiCambia: false);
            if (!_arranca(Path.Combine(Carpeta, Hook)))
            {
                BorrarComplemento(Nombre);
                Mirar();
                return new(false, T.Antigravity_HookBloqueado);
            }
            Registro.Info("Antigravity", "Complemento instalado en " + Carpeta);
            Mirar();
            return ResultadoDelComplemento.Hecho;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Antigravity", "No se ha podido instalar el complemento: " + ex.GetType().Name);
            Mirar();
            return new(false, Idiomas.Con(T.Antigravity_NoSeEscribe, Carpeta));
        }
    }

    /// <summary>Lo quita: borra su carpeta (y la de datos vacía que crea Antigravity para cada plugin).</summary>
    public ResultadoDelComplemento Quitar()
    {
        try
        {
            BorrarComplemento(Nombre);
            Registro.Info("Antigravity", "Complemento quitado");
            Mirar();
            return ResultadoDelComplemento.Hecho;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Antigravity", "No se ha podido quitar el complemento: " + ex.GetType().Name);
            Mirar();
            return new(false, Idiomas.Con(T.Antigravity_NoSeBorra, Carpeta));
        }
    }

    // Sin entrada, el hook contesta «{}» y no apunta nada. Si no acaba a tiempo (Windows recién arrancado, el antivirus
    // mirándolo por primera vez) se da por bueno: ha arrancado.
    private static bool Arranca(string exe)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, WorkingDirectory = Path.GetDirectoryName(exe),
            })!;
            p.StandardInput.Close();
            if (!p.WaitForExit(TimeSpan.FromSeconds(10)))
            {
                p.Kill();
                Registro.Aviso("Antigravity", "El hook tarda en contestar; se da por bueno");
                return true;
            }
            if (p.ExitCode == 0 && p.StandardOutput.ReadToEnd().Trim() == "{}") return true;
            Registro.Aviso("Antigravity", $"El hook no contesta como debe (salida {p.ExitCode})");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            Registro.Aviso("Antigravity", $"El hook no arranca: {ex.Message}");
        }
        return false;
    }

    private static void Borrar(string ruta)
    {
        try { File.Delete(ruta); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Antigravity", $"No se ha podido borrar {Path.GetFileName(ruta)}: {ex.GetType().Name}");
        }
    }

    private void BorrarComplemento(string nombre)
    {
        var carpeta = Path.Combine(_plugins, nombre);
        for (var intento = 0; ; intento++)
        {
            try
            {
                if (Directory.Exists(carpeta)) Directory.Delete(carpeta, recursive: true);
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && intento < 5)
            {
                // El agente puede estar ejecutando el hook en este momento: dura unos 60 ms.
                Thread.Sleep(100);
            }
        }
        var gemini = Path.GetDirectoryName(Path.GetDirectoryName(_plugins));
        if (gemini is null) return;
        foreach (var producto in new[] { "antigravity", "antigravity-cli" })
            BorrarSiVacia(Path.Combine(gemini, producto, "plugin_data", nombre));
    }

    /// <summary>El <c>hooks.json</c>: un hook con nombre por evento, con el exe por su ruta relativa con <c>.\</c> (<c>cmd</c> no busca en la carpeta actual).</summary>
    public static byte[] HooksJson()
    {
        using var flujo = new MemoryStream();
        using (var w = new Utf8JsonWriter(flujo, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteStartObject(Nombre);
            foreach (var evento in Eventos)
            {
                w.WriteStartArray(evento);
                w.WriteStartObject();
                w.WriteString("type", "command");
                w.WriteString("command", @".\" + Hook + " " + evento);
                w.WriteNumber("timeout", Timeout);
                w.WriteEndObject();
                w.WriteEndArray();
            }
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return flujo.ToArray();
    }

    /// <summary>El <c>plugin.json</c>: lo que el usuario ve del plugin en Antigravity.</summary>
    public static byte[] PluginJson(string version)
    {
        using var flujo = new MemoryStream();
        using (var w = new Utf8JsonWriter(flujo, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteString("name", Nombre);
            w.WriteString("displayName", Identidad.Nombre);
            w.WriteString("version", version);
            w.WriteString("description", T.Antigravity_Descripcion);
            w.WriteEndObject();
        }
        return flujo.ToArray();
    }

    private EstadoDelComplemento Poner(EstadoDelComplemento estado)
    {
        lock (_cerrojo)
        {
            if (_estado == estado) return estado;
            _estado = estado;
        }
        Cambio?.Invoke(this, estado);
        return estado;
    }

    // Escribe lo que falte o difiera. Devuelve si ha escrito algo.
    private bool Escribir(bool soloSiCambia)
    {
        Directory.CreateDirectory(Carpeta);
        var escrito = false;
        var delHook = Directory.GetFiles(_origen, Patron);
        foreach (var archivo in delHook)
            escrito |= Poner(Path.Combine(Carpeta, Path.GetFileName(archivo)), File.ReadAllBytes(archivo), soloSiCambia);
        // Hasta la 1.1.0 el hook necesitaba una .dll y dos .json. Si alguno está en uso, se borra en otro arranque.
        foreach (var viejo in Directory.GetFiles(Carpeta, Patron).ExceptBy(delHook.Select(Path.GetFileName), Path.GetFileName, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                File.Delete(viejo);
                escrito = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        escrito |= Poner(Path.Combine(Carpeta, "hooks.json"), HooksJson(), soloSiCambia);
        escrito |= Poner(Path.Combine(Carpeta, "plugin.json"), PluginJson(_version), soloSiCambia);
        return escrito;
    }

    // Atómico: al lado y renombrado. El exe puede estar ejecutándose (unos 60 ms): se reintenta.
    private static bool Poner(string ruta, byte[] contenido, bool soloSiCambia)
    {
        if (soloSiCambia && File.Exists(ruta) && File.ReadAllBytes(ruta).AsSpan().SequenceEqual(contenido)) return false;
        var temporal = ruta + ".tmp";
        File.WriteAllBytes(temporal, contenido);
        try
        {
            for (var intento = 0; ; intento++)
            {
                try
                {
                    File.Move(temporal, ruta, overwrite: true);
                    return true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && intento < 10)
                {
                    Thread.Sleep(50);
                }
            }
        }
        finally
        {
            if (File.Exists(temporal)) File.Delete(temporal);
        }
    }

    private static void BorrarSiVacia(string carpeta)
    {
        try
        {
            if (Directory.Exists(carpeta) && !Directory.EnumerateFileSystemEntries(carpeta).Any()) Directory.Delete(carpeta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
