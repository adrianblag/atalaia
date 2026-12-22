using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Atalaia.Comun;
using Atalaia.Estado;
using Atalaia.Idioma;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Atalaia.Abrir;

/// <summary>
/// Qué abrir para una cuenta. Claude: la carpeta de su perfil (<c>--user-data-dir</c>), o null para el perfil por
/// defecto, que se abre sin ella como desde Inicio. Antigravity: su ejecutable.
/// </summary>
public sealed record DestinoDeApertura(AppDeCuenta App, string? DirectorioDeDatos, string? Ejecutable);

/// <summary>Cómo fue: si se pidió bien a Windows, por dónde, cuánto tardó y, si falló, por qué (para el registro y un aviso).</summary>
public sealed record ResultadoDeApertura(bool Hecho, string Via, TimeSpan Tardanza, int? Pid = null, string? Motivo = null);

/// <summary>Se ha abierto (o traído al frente) la app de una cuenta, o Gemini: el panel ya se puede ocultar.</summary>
public sealed class AperturaHecha(string? cuenta, ResultadoDeApertura resultado, bool enSegundoPlano = false) : EventArgs
{
    /// <summary>El id de la cuenta; null si fue Gemini.</summary>
    public string? Cuenta { get; } = cuenta;

    public ResultadoDeApertura Resultado { get; } = resultado;

    /// <summary>Se ha abierto oculta (<c>--startup</c>): no hay ventana que enseñar y el panel se queda.</summary>
    public bool EnSegundoPlano { get; } = enSegundoPlano;
}

/// <summary>
/// Abre la app de cada cuenta y la trae al frente (docs/como-funciona.md, «Claude»):
/// <list type="bullet">
/// <item>Claude Desktop, con <c>IApplicationActivationManager</c> y el AUMID del paquete; el perfil por defecto sin
/// <c>--user-data-dir</c>. Electron tiene una instancia por carpeta: si la del perfil ya está abierta, el proceso nuevo le
/// pasa los argumentos y sale, y ella enseña su ventana (también si estaba en segundo plano). Si la activación falla,
/// el alias <c>claude-desktop.exe</c>.</item>
/// <item>Antigravity y Gemini, con <c>UseShellExecute</c> desde su propia carpeta (nunca la de Atalaia, que
/// Velopack sustituye al actualizar); los dos son de instancia única y traen su ventana.</item>
/// <item>Antes de abrir, <c>AllowSetForegroundWindow(ASFW_ANY)</c>: el panel está en primer plano porque el usuario acaba
/// de pulsarlo, y cede ese derecho a la app. Por eso el panel se oculta después (<see cref="Abierta"/>), no antes.</item>
/// </list>
/// Activar puede tardar un segundo o más si la app arranca: se hace fuera del hilo de la interfaz.
/// </summary>
public sealed class AbridorDeApps
{
    private readonly Func<string, DestinoDeApertura?> _destino;
    private readonly string _alias;
    private readonly Func<string?> _gemini;
    private readonly SynchronizationContext? _hiloAvisos;

    /// <param name="destino">Qué abrir para cada id de cuenta (lo da la fuente de cuentas; null si no existe).</param>
    /// <param name="alias">El alias <c>claude-desktop.exe</c>.</param>
    /// <param name="gemini">El lanzador de Gemini, o null si no está; se pregunta cada vez (puede instalarse con Atalaia abierta).</param>
    /// <param name="hiloAvisos">Dónde llega <see cref="Abierta"/> (el hilo de la interfaz); sin él, en el de la apertura.</param>
    public AbridorDeApps(Func<string, DestinoDeApertura?> destino, string alias, Func<string?> gemini, SynchronizationContext? hiloAvisos = null)
    {
        _destino = destino;
        _alias = alias;
        _gemini = gemini;
        _hiloAvisos = hiloAvisos;
    }

    /// <summary>Se ha pedido a Windows abrir una app y ha ido bien. Llega en el hilo de avisos: ahí se oculta el panel.</summary>
    public event EventHandler<AperturaHecha>? Abierta;

    /// <summary>Abre (o trae) la app de una cuenta.</summary>
    public Task<ResultadoDeApertura> AbrirCuentaAsync(string id)
    {
        var destino = _destino(id);
        if (destino is null)
        {
            // Una cuenta de la demostración, o una que ya no está (se ha borrado el perfil).
            Registro.Aviso("Abrir", $"{id}: no está en este equipo; no se abre nada");
            return Task.FromResult(new ResultadoDeApertura(false, "ninguna", TimeSpan.Zero, Motivo: T.Abrir_SinCuenta));
        }
        // Se cede el primer plano ya, en el hilo del clic: es quien lo tiene.
        PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
        return Task.Run(() => Avisar(id, destino.App == AppDeCuenta.Claude ? AbrirClaude(destino.DirectorioDeDatos) : AbrirEjecutable(destino.Ejecutable)));
    }

    /// <summary>
    /// Abre la app de una cuenta de Claude en segundo plano: activa su perfil con <c>--startup</c>, que arranca sin enseñar
    /// la ventana si el perfil tiene sesión y el segundo plano encendido. Si ya está abierta,
    /// no hace nada (la app ignora un <c>--startup</c> de más).
    /// </summary>
    public Task<ResultadoDeApertura> AbrirEnSegundoPlanoAsync(string id)
    {
        if (_destino(id) is not { App: AppDeCuenta.Claude } destino)
        {
            Registro.Aviso("Abrir", $"{id}: no es una cuenta de Claude de este equipo; no se abre en segundo plano");
            return Task.FromResult(new ResultadoDeApertura(false, "ninguna", TimeSpan.Zero, Motivo: T.Abrir_SinCuenta));
        }
        return Task.Run(() => Avisar(id, AbrirClaude(destino.DirectorioDeDatos, oculta: true), enSegundoPlano: true));
    }

    /// <summary>
    /// Abre Claude con un perfil recién creado (<see cref="Cuentas.RutasDeClaude.RutaParaAbrir"/>), antes de que la fuente
    /// de cuentas lo haya descubierto: para iniciar sesión en él.
    /// </summary>
    public Task<ResultadoDeApertura> AbrirPerfilNuevoAsync(string id, string directorioDeDatos)
    {
        PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
        return Task.Run(() => Avisar(id, AbrirClaude(directorioDeDatos)));
    }

    /// <summary>
    /// Va a una sesión de Claude Desktop: activa la app con el perfil de la cuenta y el enlace
    /// <c>claude://code/continue?session=local_…</c>, o <c>…/needs-input?session=…</c> si la sesión te espera. Un enlace
    /// abierto por el sistema iría siempre al perfil por defecto: por eso lo pasa el widget, con el <c>--user-data-dir</c>
    /// de la instancia. Si el id no es válido, abre la cuenta.
    /// </summary>
    public Task<ResultadoDeApertura> AbrirSesionAsync(string cuenta, string idDeApp, bool teEspera)
    {
        if (EnlaceDeSesion(idDeApp, teEspera) is not { } enlace)
        {
            Registro.Aviso("Abrir", $"{cuenta}: id de sesión no válido; se abre la cuenta");
            return AbrirCuentaAsync(cuenta);
        }
        var destino = _destino(cuenta);
        if (destino is not { App: AppDeCuenta.Claude })
        {
            Registro.Aviso("Abrir", $"{cuenta}: no está en este equipo; no se abre la sesión");
            return Task.FromResult(new ResultadoDeApertura(false, "ninguna", TimeSpan.Zero, Motivo: T.Abrir_SinCuenta));
        }
        PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
        return Task.Run(() => Avisar(cuenta, AbrirClaude(destino.DirectorioDeDatos, enlace)));
    }

    /// <summary>
    /// Abre una sesión nueva de Code en la app de una cuenta, con el texto y la carpeta que diga el enlace
    /// (<c>claude://code/new?…</c>). El texto llega como borrador: lo envía la persona.
    /// </summary>
    /// <param name="cuenta">El id de una cuenta de Claude.</param>
    public Task<ResultadoDeApertura> AbrirEnlaceDeCodeAsync(string cuenta, string enlace)
    {
        if (!EsEnlaceDeCode(enlace)) throw new ArgumentException("No es un enlace para una sesión nueva de Code", nameof(enlace));
        if (_destino(cuenta) is not { App: AppDeCuenta.Claude } destino)
        {
            Registro.Aviso("Abrir", $"{cuenta}: no es una cuenta de Claude de este equipo; no se abre la sesión nueva");
            return Task.FromResult(new ResultadoDeApertura(false, "ninguna", TimeSpan.Zero, Motivo: T.Abrir_SinCuenta));
        }
        PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
        return Task.Run(() => Avisar(cuenta, AbrirClaude(destino.DirectorioDeDatos, enlace)));
    }

    /// <summary>¿Es de una sesión nueva, y codificado? Va a una línea de órdenes: sin espacios, comillas ni barras invertidas.</summary>
    internal static bool EsEnlaceDeCode(string enlace)
    {
        const string Principio = "claude://code/new?";
        if (!enlace.StartsWith(Principio, StringComparison.Ordinal) || enlace.Length > 8000) return false;
        foreach (var c in enlace.AsSpan(Principio.Length))
            if (!char.IsAsciiLetterOrDigit(c) && !"-._~%=&+".Contains(c)) return false;
        return true;
    }

    /// <summary>Trae al frente la terminal de una sesión de Claude Code que no es de la app (<see cref="VentanaDeTerminal"/>).</summary>
    public Task<ResultadoDeApertura> TraerTerminalAsync(int pid) => Task.Run(() =>
    {
        var reloj = Stopwatch.StartNew();
        var hecho = VentanaDeTerminal.Traer(pid);
        var resultado = new ResultadoDeApertura(hecho, "terminal", reloj.Elapsed, pid, hecho ? null : T.Abrir_SinVentana);
        if (!hecho) return resultado;
        return Avisar(null, resultado, "terminal");
    });

    /// <summary>
    /// El enlace a una sesión: <c>claude://code/continue?session=local_…</c> o, si te espera,
    /// <c>claude://code/needs-input?session=local_…</c>. Null si el id no es el de una sesión local de la app
    /// (<c>^local_[A-Za-z0-9-]{1,64}$</c>): así nada de fuera llega a la línea de órdenes.
    /// </summary>
    public static string? EnlaceDeSesion(string? idDeApp, bool teEspera)
    {
        if (idDeApp is null || !idDeApp.StartsWith("local_", StringComparison.Ordinal) || idDeApp.Length is < 7 or > 70) return null;
        foreach (var c in idDeApp.AsSpan(6))
            if (!char.IsAsciiLetterOrDigit(c) && c != '-') return null;
        return $"claude://code/{(teEspera ? "needs-input" : "continue")}?session={idDeApp}";
    }

    /// <summary>Abre (o trae) Gemini.</summary>
    public Task<ResultadoDeApertura> AbrirGeminiAsync()
    {
        PInvoke.AllowSetForegroundWindow(PInvoke.ASFW_ANY);
        return Task.Run(() => Avisar(null, AbrirEjecutable(_gemini())));
    }

    /// <summary>Los argumentos con los que se activa Claude Desktop para un perfil (vacío: el por defecto).</summary>
    public static string ArgumentosDeClaude(string? directorioDeDatos, bool oculta = false)
    {
        var startup = oculta ? "--startup" : "";
        if (string.IsNullOrWhiteSpace(directorioDeDatos)) return startup;
        // Sin barra final: «\"» al final escaparía la comilla (reglas de CommandLineToArgvW).
        var ruta = directorioDeDatos.Trim().TrimEnd('\\');
        if (ruta.Contains('"')) throw new ArgumentException("Una ruta de perfil no puede llevar comillas", nameof(directorioDeDatos));
        return (startup + $" --user-data-dir=\"{ruta}\"").TrimStart();
    }

    /// <summary>
    /// Activa Claude Desktop con los argumentos de un perfil. Devuelve el PID del proceso que creó Windows (si la
    /// instancia ya estaba, es uno que le pasa los argumentos y sale enseguida: el estado se sigue mirando en los procesos).
    /// </summary>
    internal static uint ActivarClaude(string argumentos)
    {
        var gestor = (IApplicationActivationManager)new ApplicationActivationManager();
        try
        {
            gestor.ActivateApplication(Cuentas.RutasDeClaude.IdDeAplicacion, argumentos, ACTIVATEOPTIONS.AO_NONE, out var pid);
            return pid;
        }
        finally
        {
            Marshal.ReleaseComObject(gestor);
        }
    }

    private ResultadoDeApertura AbrirClaude(string? directorioDeDatos, string? enlace = null, bool oculta = false)
    {
        var reloj = Stopwatch.StartNew();
        string argumentos;
        try
        {
            argumentos = ArgumentosDeClaude(directorioDeDatos, oculta);
            // El enlace va detrás, entre comillas (como lo pasa Windows al abrir un claude://: «-- "%1"»).
            if (enlace is not null) argumentos = (argumentos + " \"" + enlace + "\"").TrimStart();
        }
        catch (ArgumentException ex)
        {
            return new ResultadoDeApertura(false, "ninguna", reloj.Elapsed, Motivo: ex.Message);
        }
        try
        {
            var pid = ActivarClaude(argumentos);
            return new ResultadoDeApertura(true, "activación", reloj.Elapsed, (int)pid);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            Registro.Aviso("Abrir", $"La activación de Claude Desktop falló (0x{ex.HResult:X8}); se prueba con el alias");
        }

        // Respaldo: el alias de ejecución, con los mismos argumentos (ArgumentList los entrecomilla bien).
        try
        {
            var info = new ProcessStartInfo(_alias) { UseShellExecute = false, WorkingDirectory = CarpetaNeutra(_alias) };
            if (oculta) info.ArgumentList.Add("--startup");
            if (!string.IsNullOrWhiteSpace(directorioDeDatos)) info.ArgumentList.Add("--user-data-dir=" + directorioDeDatos.Trim().TrimEnd('\\'));
            if (enlace is not null) info.ArgumentList.Add(enlace);
            using var proceso = Process.Start(info);
            return new ResultadoDeApertura(proceso is not null, "alias", reloj.Elapsed, proceso?.Id, proceso is null ? T.Abrir_NoArranca : null);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            return new ResultadoDeApertura(false, "alias", reloj.Elapsed, Motivo: Idiomas.Con(T.Abrir_NoSePuede, "Claude", ex.Message));
        }
    }

    private static ResultadoDeApertura AbrirEjecutable(string? ejecutable)
    {
        var reloj = Stopwatch.StartNew();
        if (ejecutable is null || !File.Exists(ejecutable))
            return new ResultadoDeApertura(false, "shell", reloj.Elapsed, Motivo: T.Abrir_NoInstalada);
        try
        {
            using var proceso = Process.Start(new ProcessStartInfo(ejecutable) { UseShellExecute = true, WorkingDirectory = CarpetaNeutra(ejecutable) });
            return new ResultadoDeApertura(true, "shell", reloj.Elapsed, proceso?.Id);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return new ResultadoDeApertura(false, "shell", reloj.Elapsed, Motivo: Idiomas.Con(T.Abrir_NoSePuede, Path.GetFileNameWithoutExtension(ejecutable), ex.Message));
        }
    }

    // La carpeta de trabajo de la app que se abre: la suya, como desde su acceso directo del menú Inicio. Nunca la de
    // Atalaia (la heredaría y la dejaría en uso).
    private static string CarpetaNeutra(string ejecutable) =>
        Path.GetDirectoryName(ejecutable) is { Length: > 0 } carpeta && Directory.Exists(carpeta)
            ? carpeta
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private ResultadoDeApertura Avisar(string? cuenta, ResultadoDeApertura resultado, string? que = null, bool enSegundoPlano = false)
    {
        que ??= cuenta ?? "gemini";
        if (resultado.Hecho) Registro.Info("Abrir", $"{que}: abierta por {resultado.Via} en {resultado.Tardanza.TotalMilliseconds:F0} ms");
        else Registro.Aviso("Abrir", $"{que}: no se ha podido abrir ({resultado.Via}): {resultado.Motivo}");
        if (!resultado.Hecho) return resultado;
        var aviso = new AperturaHecha(cuenta, resultado, enSegundoPlano);
        if (_hiloAvisos is null) Abierta?.Invoke(this, aviso);
        else _hiloAvisos.Post(static estado =>
        {
            var (abridor, aviso) = ((AbridorDeApps, AperturaHecha))estado!;
            abridor.Abierta?.Invoke(abridor, aviso);
        }, (this, aviso));
        return resultado;
    }
}
