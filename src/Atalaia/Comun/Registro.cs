using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.AccessControl;
using System.Text;
using System.Threading.Channels;

namespace Atalaia.Comun;

/// <summary>
/// Registro de la app (<c>registro.log</c> en <see cref="RutasApp.CarpetaDatos"/>). Escribir no bloquea nunca:
/// las líneas se encolan y las escribe un hilo aparte. Sin <see cref="Iniciar"/> (pruebas) solo van a Debug.
/// Nada de secretos, tokens ni contenidos de mensajes: solo qué pasó.
/// </summary>
internal static class Registro
{
    private const long TamanoMaximo = 1024 * 1024;

    private static EscritorDeRegistro? _escritor;

    public static void Iniciar(string archivo) => _escritor ??= new EscritorDeRegistro(archivo, TamanoMaximo);

    public static void Info(string area, string texto) => Anotar("INFO ", area, texto, null);

    public static void Aviso(string area, string texto) => Anotar("AVISO", area, texto, null);

    public static void Error(string area, string texto, Exception? ex = null) => Anotar("ERROR", area, texto, ex);

    /// <summary>
    /// Escribe ya, en este hilo, lo que quede en la cola: para cuando la app se cae y no habrá otra ocasión. Espera como
    /// mucho dos segundos a quien esté escribiendo.
    /// </summary>
    public static void Volcar() => _escritor?.Volcar(TimeSpan.FromSeconds(2));

    /// <summary>Vacía la cola antes de salir; espera como mucho dos segundos.</summary>
    public static void Cerrar() => Interlocked.Exchange(ref _escritor, null)?.Cerrar(TimeSpan.FromSeconds(2));

    private static void Anotar(string nivel, string area, string texto, Exception? ex)
    {
        var linea = string.Create(CultureInfo.InvariantCulture,
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {nivel} [{area}] {texto}{(ex is null ? "" : " · " + ex)}");
        Debug.WriteLine(linea);
        _escritor?.Anotar(linea);
    }

    /// <summary>
    /// Abre el archivo solo para añadir: Windows pone cada escritura al final. Con <see cref="FileMode.Append"/> cada proceso
    /// recuerda dónde iba, y la app pisaría lo que apuntan las segundas instancias al avisarla.
    /// </summary>
    internal static FileStream Abrir(string archivo) => new FileInfo(archivo).Create(FileMode.OpenOrCreate,
        FileSystemRights.AppendData | FileSystemRights.ReadAttributes | FileSystemRights.Synchronize,
        FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.None, null);

    /// <summary>Si el archivo pasa de <paramref name="maximo"/> bytes, lo deja como <c>.1.log</c> (sustituye al anterior).</summary>
    internal static void Rotar(string archivo, long maximo)
    {
        var info = new FileInfo(archivo);
        if (info.Exists && info.Length > maximo) File.Move(archivo, Path.ChangeExtension(archivo, ".1.log"), overwrite: true);
    }
}

/// <summary>
/// Quien escribe el registro. Un fallo (el disco lleno, el antivirus con el archivo cogido) no lo acaba: lo que no se ha
/// podido escribir espera al siguiente intento. La cola tiene un tope: si no hay forma de escribir, se pierde lo más
/// antiguo, y se dice cuánto. Se rota al pasar del máximo, también con la app abierta (puede seguir así semanas).
/// </summary>
internal sealed class EscritorDeRegistro
{
    private const int LineasEnCola = 2000;
    private const int TamanoDeTanda = 64 * 1024;

    private readonly string _archivo;
    private readonly long _maximo;
    private readonly TimeSpan _reintento;
    private readonly Channel<string> _cola;
    private readonly Lock _cerrojo = new();
    // Lo que se ha sacado de la cola y aún no está en el disco.
    private readonly StringBuilder _tanda = new();
    private FileStream? _flujo;
    private long _rotarAl;
    private int _perdidas;
    private bool _cerrado;

    /// <param name="maximo">Los bytes a partir de los que se rota.</param>
    /// <param name="reintento">Lo que se espera tras un fallo (5 s).</param>
    public EscritorDeRegistro(string archivo, long maximo, TimeSpan? reintento = null)
    {
        _archivo = archivo;
        _maximo = _rotarAl = maximo;
        _reintento = reintento ?? TimeSpan.FromSeconds(5);
        _cola = Channel.CreateBounded<string>(new BoundedChannelOptions(LineasEnCola) { FullMode = BoundedChannelFullMode.DropOldest }, _ => Interlocked.Increment(ref _perdidas));
        _ = Task.Run(EscribirAsync);
    }

    public void Anotar(string linea) => _cola.Writer.TryWrite(linea);

    /// <summary>Escribe, en este hilo, todo lo que haya. False si no se ha podido: se vuelve a probar solo.</summary>
    public bool Volcar(TimeSpan espera)
    {
        if (Intentar(espera)) return true;
        // Lo pendiente ya no está en la cola: quien la vigila no se enteraría hasta la línea siguiente.
        _ = ReintentarAsync();
        return false;
    }

    private bool Intentar(TimeSpan espera)
    {
        if (!_cerrojo.TryEnter(espera)) return false;
        try
        {
            while (!_cerrado && Llenar())
            {
                Escribir(Encoding.UTF8.GetBytes(_tanda.ToString()));
                _tanda.Clear();
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sin registro en disco la app sigue: Debug ya tiene cada línea.
            Debug.WriteLine($"Registro sin disco: {ex.Message}");
            Soltar();
            return false;
        }
        finally
        {
            _cerrojo.Exit();
        }
    }

    public void Cerrar(TimeSpan espera)
    {
        _cola.Writer.TryComplete();
        Intentar(espera);
        if (!_cerrojo.TryEnter(espera)) return;
        try
        {
            _cerrado = true;
            Soltar();
        }
        finally
        {
            _cerrojo.Exit();
        }
    }

    private async Task EscribirAsync()
    {
        do
        {
            if (!Intentar(Timeout.InfiniteTimeSpan)) await ReintentarAsync().ConfigureAwait(false);
        }
        while (await _cola.Reader.WaitToReadAsync().ConfigureAwait(false));
    }

    // Hasta que se escriba o se cierre.
    private async Task ReintentarAsync()
    {
        do await Task.Delay(_reintento).ConfigureAwait(false);
        while (!Intentar(Timeout.InfiniteTimeSpan));
    }

    // Pone en la tanda lo que haya en la cola, si la anterior ya está escrita. False si no hay nada.
    private bool Llenar()
    {
        if (_tanda.Length > 0) return true;
        if (Interlocked.Exchange(ref _perdidas, 0) is > 0 and var perdidas) _tanda.AppendLine($"(faltan {perdidas} líneas: no se podía escribir)");
        while (_tanda.Length < TamanoDeTanda && _cola.Reader.TryRead(out var linea)) _tanda.AppendLine(linea);
        return _tanda.Length > 0;
    }

    private void Escribir(byte[] bytes)
    {
        if (_flujo is null) Directory.CreateDirectory(Path.GetDirectoryName(_archivo)!);
        _flujo ??= Registro.Abrir(_archivo);
        if (_flujo.Length > _rotarAl)
        {
            var largo = _flujo.Length;
            Soltar();
            try
            {
                Registro.Rotar(_archivo, _maximo);
                _rotarAl = _maximo;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Alguien lo tiene cogido: se sigue en el mismo y se vuelve a probar cuando crezca otro tanto.
                _rotarAl = largo + _maximo;
            }
            _flujo = Registro.Abrir(_archivo);
        }
        _flujo.Write(bytes);
        _flujo.Flush();
    }

    private void Soltar()
    {
        var flujo = _flujo;
        _flujo = null;
        // Al cerrarlo intenta escribir lo que le quede: con el disco lleno, vuelve a fallar.
        try { flujo?.Dispose(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
