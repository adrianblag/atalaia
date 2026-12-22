using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Channels;

namespace Atalaia.Cuota;

/// <summary>Lo que hay que ejecutar: programa, argumentos, carpeta, variables que se añaden, entrada y tiempo límite.</summary>
public sealed record OrdenDeProceso(string Programa, IReadOnlyList<string> Argumentos, string Carpeta)
{
    /// <summary>Variables que se añaden al entorno limpio.</summary>
    public IReadOnlyDictionary<string, string> Entorno { get; init; } = new Dictionary<string, string>();

    /// <summary>Lo que se escribe en la entrada, que luego se cierra (null: se cierra vacía).</summary>
    public string? Entrada { get; init; }

    /// <summary>
    /// Las líneas que se le escriben mientras corre: con ellas la entrada queda abierta hasta que se acaben o acabe él. Son
    /// lo que pide por la terminal (el código del inicio de sesión).
    /// </summary>
    public ChannelReader<string>? EntradaViva { get; init; }

    /// <summary>Recibe lo que escribe, a trozos, mientras corre. En un hilo del grupo.</summary>
    public Action<string>? AlEscribir { get; init; }

    public TimeSpan Limite { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Al pasarse del tiempo o cancelar, ¿se mata también a los hijos? Sí para agy (deja su servidor en marcha); no para
    /// el inicio de sesión, que abre el navegador del usuario y podría ser hijo suyo.
    /// </summary>
    public bool MatarArbol { get; init; } = true;
}

/// <summary>Cómo acabó: código de salida, lo que escribió y cuánto tardó.</summary>
public sealed record SalidaDeProceso(int Codigo, string Salida, string Errores, TimeSpan Duracion);

/// <summary>No acabó a tiempo (y se ha matado).</summary>
public sealed class TiempoAgotadoException(string programa, TimeSpan limite)
    : Exception($"{Path.GetFileName(programa)} no ha contestado en {limite.TotalSeconds:F0} s");

/// <summary>Ejecuta un programa de consola (en las pruebas, un doble).</summary>
public interface IEjecutorDeProcesos
{
    /// <summary>
    /// Lo ejecuta sin ventana y espera a que acabe. <see cref="TiempoAgotadoException"/> si se pasa del límite,
    /// <see cref="OperationCanceledException"/> si se cancela (en los dos casos queda muerto) y
    /// <see cref="Win32Exception"/> o <see cref="IOException"/> si no se puede lanzar.
    /// </summary>
    Task<SalidaDeProceso> EjecutarAsync(OrdenDeProceso orden, CancellationToken cancelar = default);
}

/// <summary>
/// El ejecutor real. El entorno se limpia de lo que cambiaría a quién habla el programa: las variables <c>CLAUDE*</c>,
/// <c>ANTHROPIC*</c> y <c>AGY_*</c> (si la app se lanza desde una sesión de Claude Code, las heredaría, y con ellas otra
/// URL y otra autenticación), menos las de certificados y proxy, que en una empresa hacen falta para llegar. Si no se dice
/// ningún proxy y Windows tiene uno fijo, se le pasa. La salida se lee en UTF-8 y con un tope, por si un programa se desboca.
/// </summary>
public sealed class EjecutorDeProcesos : IEjecutorDeProcesos
{
    private const int TopeDeSalida = 1024 * 1024;

    /// <summary>
    /// Lo que se espera a que se cierre la salida después de que el proceso acabe. Un hijo que sigue vivo (el servidor de
    /// agy, el navegador que abre el inicio de sesión) puede haber heredado la tubería y no cerrarla nunca.
    /// </summary>
    private static readonly TimeSpan TrasSalir = TimeSpan.FromSeconds(2);

    // Las de red de Claude Code: dicen cómo llegar, no a quién se habla ni con qué cuenta.
    private static readonly string[] DeRed =
        ["CLAUDE_CODE_CERT_STORE", "CLAUDE_CODE_CLIENT_CERT", "CLAUDE_CODE_CLIENT_KEY", "CLAUDE_CODE_CLIENT_KEY_PASSPHRASE", "CLAUDE_CODE_PROXY_RESOLVES_HOSTS"];

    /// <summary>¿Se quita esta variable del entorno heredado?</summary>
    public static bool SeQuita(string variable) =>
        (variable.StartsWith("CLAUDE", StringComparison.OrdinalIgnoreCase)
            || variable.StartsWith("ANTHROPIC", StringComparison.OrdinalIgnoreCase)
            || variable.StartsWith("AGY_", StringComparison.OrdinalIgnoreCase))
        && !DeRed.Contains(variable, StringComparer.OrdinalIgnoreCase);

    /// <summary>Deja el entorno heredado como lo necesita el programa: limpio y con el proxy de Windows si no se dice otro.</summary>
    internal static void Preparar(IDictionary<string, string?> entorno, Func<string?> proxy)
    {
        foreach (var clave in entorno.Keys.Where(SeQuita).ToList()) entorno.Remove(clave);
        if (!string.IsNullOrEmpty(entorno.TryGetValue("HTTPS_PROXY", out var puesto) ? puesto : null) || proxy() is not { } deWindows) return;
        entorno["HTTPS_PROXY"] = deWindows;
        // agy habla con un servidor suyo en el propio equipo: por el proxy no llegaría.
        if (!entorno.ContainsKey("NO_PROXY")) entorno["NO_PROXY"] = "localhost,127.0.0.1,::1";
    }

    public async Task<SalidaDeProceso> EjecutarAsync(OrdenDeProceso orden, CancellationToken cancelar = default)
    {
        var inicio = new ProcessStartInfo(orden.Programa)
        {
            WorkingDirectory = orden.Carpeta,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
            StandardInputEncoding = new UTF8Encoding(false),
        };
        foreach (var a in orden.Argumentos) inicio.ArgumentList.Add(a);
        Preparar(inicio.Environment, ProxyDeWindows.Fijo);
        foreach (var (clave, valor) in orden.Entorno) inicio.Environment[clave] = valor;

        var reloj = Stopwatch.StartNew();
        using var proceso = new Process { StartInfo = inicio };
        proceso.Start();
        // Cancelar lo mata en el acto, en el hilo que cancela (al salir de la app no queda nada esperando).
        await using var alCancelar = cancelar.Register(() => Matar(proceso, orden.MatarArbol));
        StringBuilder salida = new(), errores = new();
        var lecturas = Task.WhenAll(Leer(proceso.StandardOutput, salida, orden.AlEscribir), Leer(proceso.StandardError, errores, orden.AlEscribir));
        using var alAcabar = CancellationTokenSource.CreateLinkedTokenSource(cancelar);
        var dictado = Task.CompletedTask;
        try
        {
            if (orden.Entrada is { } entrada) await proceso.StandardInput.WriteLineAsync(entrada.AsMemory(), cancelar).ConfigureAwait(false);
            if (orden.EntradaViva is { } viva) dictado = Dictar(proceso.StandardInput, viva, alAcabar.Token);
            else proceso.StandardInput.Close();
        }
        catch (IOException)
        {
            // Ya ha salido: lo que diga queda en su salida.
        }
        catch (OperationCanceledException)
        {
            Matar(proceso, orden.MatarArbol);
            throw;
        }

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelar);
        limite.CancelAfter(orden.Limite);
        try
        {
            await proceso.WaitForExitAsync(limite.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Matar(proceso, orden.MatarArbol);
            if (cancelar.IsCancellationRequested) throw;
            throw new TiempoAgotadoException(orden.Programa, orden.Limite);
        }
        finally
        {
            alAcabar.Cancel();
            await dictado.ConfigureAwait(false);
        }
        if (await Task.WhenAny(lecturas, Task.Delay(TrasSalir, cancelar)).ConfigureAwait(false) != lecturas)
        {
            cancelar.ThrowIfCancellationRequested();
            // Algún hijo tiene la tubería: se mata si es de los que se matan; si no (el navegador), se deja leyendo.
            if (orden.MatarArbol) Matar(proceso, arbol: true);
        }
        string Texto(StringBuilder b)
        {
            lock (b) return b.ToString();
        }
        return new SalidaDeProceso(proceso.ExitCode, Texto(salida), Texto(errores), reloj.Elapsed);
    }

    private static void Matar(Process proceso, bool arbol)
    {
        try
        {
            proceso.Kill(arbol);
            proceso.WaitForExit(2000);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException or AggregateException)
        {
            // Ya había salido, o (AggregateException) alguno de sus hijos no se ha dejado cerrar: el suyo está cerrado.
        }
    }

    // Cada línea en cuanto llega, y al acabarse cierra la entrada: un programa que la escuche puede no salir hasta entonces.
    private static async Task Dictar(StreamWriter entrada, ChannelReader<string> lineas, CancellationToken cancelar)
    {
        try
        {
            await foreach (var linea in lineas.ReadAllAsync(cancelar).ConfigureAwait(false))
            {
                await entrada.WriteAsync((linea + "\n").AsMemory(), cancelar).ConfigureAwait(false);
                await entrada.FlushAsync(cancelar).ConfigureAwait(false);
            }
            entrada.Close();
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // Ya ha salido.
        }
    }

    // Hasta el tope; lo demás se lee y se tira (si no, el programa se quedaría bloqueado escribiendo). Acaba sin error
    // cuando se cierra la tubería, también si la cierra el Dispose del proceso con un hijo que la tenía abierta.
    private static async Task Leer(StreamReader lector, StringBuilder texto, Action<string>? alEscribir)
    {
        var bufer = new char[4096];
        try
        {
            int n;
            while ((n = await lector.ReadAsync(bufer).ConfigureAwait(false)) > 0)
            {
                lock (texto)
                    if (texto.Length < TopeDeSalida) texto.Append(bufer, 0, Math.Min(n, TopeDeSalida - texto.Length));
                alEscribir?.Invoke(new string(bufer, 0, n));
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
        }
    }
}
