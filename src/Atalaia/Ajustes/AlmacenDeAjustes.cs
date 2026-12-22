using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Atalaia.Comun;

namespace Atalaia.Ajustes;

/// <summary>
/// Los ajustes de la app y su archivo, <c>%LOCALAPPDATA%\Atalaia\ajustes.json</c>.
/// <list type="bullet">
/// <item><see cref="Actuales"/> se lee desde cualquier hilo; <see cref="Cambiar"/> aplica un cambio al momento.</item>
/// <item>El archivo se escribe aparte, sin parar a quien cambia: en un hilo del grupo, de uno en uno y siempre con lo
/// último (diez cambios seguidos se quedan en una o dos escrituras). Cada escritura es atómica: un temporal en la misma
/// carpeta, volcado a disco y renombrado encima, así que un corte de luz deja el archivo de antes o el nuevo, nunca uno
/// a medias.</item>
/// <item><see cref="Cambio"/> avisa de cada cambio, en orden y en el hilo de avisos (el de la interfaz, en la app).</item>
/// </list>
/// </summary>
public sealed class AlmacenDeAjustes : IDisposable
{
    /// <summary>Lo más grande que se lee: un ajustes.json de verdad ocupa unos pocos KiB.</summary>
    private const long TamanoMaximo = 1024 * 1024;

    private static readonly ContextoJsonAjustes Contexto = new(new JsonSerializerOptions
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Que se lea tal cual a mano («Claude · Trabajo 1», «Win+Shift+I»), sin · ni +: el archivo no va
        // nunca dentro de una página, que es contra lo que protege el escape por defecto.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    private readonly string? _ruta;
    private readonly SynchronizationContext? _hiloAvisos;
    private readonly Lock _cerrojo = new();
    private AjustesApp _actuales;
    private long _version;
    private long _guardada;
    private Task _escritura = Task.CompletedTask;
    private bool _cerrado;
    // El archivo está, pero no se ha dejado leer: antes de escribir encima se guarda una copia.
    private bool _sinLeer;

    /// <param name="ruta">El archivo; null para unos ajustes solo en memoria (pruebas y <c>--demo</c>), que no se guardan.</param>
    /// <param name="hiloAvisos">Dónde llega <see cref="Cambio"/>; sin él, en el hilo que hizo el cambio.</param>
    /// <param name="iniciales">Con <paramref name="ruta"/> null, los ajustes de partida.</param>
    public AlmacenDeAjustes(string? ruta, SynchronizationContext? hiloAvisos = null, AjustesApp? iniciales = null)
    {
        _ruta = ruta;
        _hiloAvisos = hiloAvisos;
        _actuales = ruta is null ? iniciales ?? AjustesApp.PorDefecto : Leer(ruta, out _sinLeer);
    }

    public static string RutaPorDefecto => Path.Combine(RutasApp.CarpetaDatos, "ajustes.json");

    /// <summary>El archivo de estos ajustes, o null si solo están en memoria.</summary>
    public string? Ruta => _ruta;

    public AjustesApp Actuales => Volatile.Read(ref _actuales);

    /// <summary>Ha cambiado algo. Llega en orden, en el hilo de avisos (o en el del cambio, si no hay).</summary>
    public event EventHandler<CambioDeAjustes>? Cambio;

    /// <summary>
    /// Aplica un cambio (<c>a =&gt; a.ConNombre(id, "…")</c>, <c>a =&gt; a with { General = … }</c>): si los ajustes
    /// cambian, quedan en <see cref="Actuales"/> al momento, se programa la escritura y se avisa. Devuelve si cambiaron.
    /// Vale desde cualquier hilo; <paramref name="cambio"/> no debe tardar (se aplica con el cerrojo cogido).
    /// </summary>
    public bool Cambiar(Func<AjustesApp, AjustesApp> cambio)
    {
        ArgumentNullException.ThrowIfNull(cambio);
        CambioDeAjustes aviso;
        lock (_cerrojo)
        {
            if (_cerrado) return false;
            var antes = _actuales;
            var ahora = cambio(antes) ?? throw new InvalidOperationException("El cambio de ajustes devolvió null");
            if (ahora.Equals(antes)) return false;
            Volatile.Write(ref _actuales, ahora);
            _version++;
            if (_ruta is not null)
                _escritura = _escritura.ContinueWith(static (_, almacen) => ((AlmacenDeAjustes)almacen!).Escribir(), this,
                    CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            aviso = new CambioDeAjustes(antes, ahora);
            // Con hilo de avisos, se encola aquí dentro: así los avisos salen en el orden de los cambios.
            _hiloAvisos?.Post(static estado =>
            {
                var (almacen, cambio) = ((AlmacenDeAjustes, CambioDeAjustes))estado!;
                almacen.Cambio?.Invoke(almacen, cambio);
            }, (this, aviso));
        }
        if (_hiloAvisos is null) Cambio?.Invoke(this, aviso);
        return true;
    }

    /// <summary>Espera a que lo cambiado hasta ahora esté en disco.</summary>
    public Task VaciarAsync()
    {
        lock (_cerrojo) return _escritura;
    }

    /// <summary>Deja de aceptar cambios y espera (como mucho dos segundos) a que se escriba lo pendiente.</summary>
    public void Dispose()
    {
        Task pendiente;
        lock (_cerrojo)
        {
            if (_cerrado) return;
            _cerrado = true;
            pendiente = _escritura;
        }
        try { pendiente.Wait(TimeSpan.FromSeconds(2)); }
        catch (AggregateException) { }
    }

    /// <summary>
    /// Lee un ajustes.json. Sin archivo, los de por defecto. Si no es JSON o no tiene la forma, también, y el archivo se
    /// copia a <c>ajustes.json.roto</c> para poder ver qué pasó (el siguiente cambio escribe uno bueno). Si otro programa lo
    /// tiene cogido (el antivirus o una copia de seguridad, al arrancar Windows), se reintenta alrededor de un segundo.
    /// </summary>
    public static AjustesApp Leer(string ruta) => Leer(ruta, out _);

    private static AjustesApp Leer(string ruta, out bool sinLeer)
    {
        sinLeer = false;
        BorrarTemporales(ruta);
        byte[] bytes;
        for (var intento = 1; ; intento++)
        {
            try
            {
                var info = new FileInfo(ruta);
                if (!info.Exists) return AjustesApp.PorDefecto;
                if (info.Length > TamanoMaximo) throw new InvalidDataException($"ocupa {info.Length} bytes");
                bytes = File.ReadAllBytes(ruta);
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && intento < 8)
            {
                Thread.Sleep(35 * intento);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Registro.Aviso("Ajustes", $"No se ha podido leer ajustes.json; se usan los de por defecto: {ex.Message}");
                sinLeer = true;
                return AjustesApp.PorDefecto;
            }
        }

        try
        {
            var archivo = JsonSerializer.Deserialize(bytes, Contexto.ArchivoAjustes) ?? throw new JsonException("el archivo es null");
            var avisos = new List<string>();
            var ajustes = archivo.ComoAjustes(avisos);
            if (avisos.Count > 0) Registro.Aviso("Ajustes", "ajustes.json: se ignora " + string.Join("; ", avisos));
            return ajustes;
        }
        catch (JsonException ex)
        {
            Registro.Aviso("Ajustes", $"ajustes.json no vale (línea {ex.LineNumber + 1}); se usan los de por defecto y se guarda una copia en ajustes.json.roto");
            try { File.Copy(ruta, ruta + ".roto", overwrite: true); }
            catch (Exception copia) when (copia is IOException or UnauthorizedAccessException) { }
            return AjustesApp.PorDefecto;
        }
    }

    /// <summary>Los bytes que se guardan para unos ajustes (UTF-8 sin BOM, con sangría).</summary>
    internal static byte[] Serializar(AjustesApp ajustes) =>
        JsonSerializer.SerializeToUtf8Bytes(ArchivoAjustes.De(ajustes), Contexto.ArchivoAjustes);

    /// <summary>
    /// Escribe el archivo entero de forma atómica: temporal en la misma carpeta (mismo volumen, así que renombrar es
    /// atómico), volcado a disco antes de renombrar, y renombrado encima del bueno. Si otro tiene abierto el archivo
    /// (un antivirus, el indexador), Windows no deja reemplazarlo: se reintenta durante algo menos de un segundo.
    /// </summary>
    internal static void EscribirAtomico(string ruta, ReadOnlySpan<byte> contenido)
    {
        var carpeta = Path.GetDirectoryName(Path.GetFullPath(ruta))!;
        Directory.CreateDirectory(carpeta);
        var temporal = Path.Combine(carpeta, $".{Path.GetFileName(ruta)}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var flujo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                flujo.Write(contenido);
                flujo.Flush(flushToDisk: true);
            }
            for (var intento = 1; ; intento++)
            {
                try
                {
                    File.Move(temporal, ruta, overwrite: true);
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && intento < 8)
                {
                    Thread.Sleep(25 * intento);
                }
            }
        }
        finally
        {
            // Si algo falló antes de renombrar, que no quede el temporal.
            try { File.Delete(temporal); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private void Escribir()
    {
        AjustesApp ajustes;
        long version;
        lock (_cerrojo)
        {
            if (_guardada == _version) return;
            ajustes = _actuales;
            version = _version;
        }
        try
        {
            if (_sinLeer)
            {
                // Los de verdad siguen ahí: sin su copia no se escribe (se queda para el siguiente cambio).
                if (File.Exists(_ruta)) File.Copy(_ruta, _ruta + ".antes", overwrite: true);
                _sinLeer = false;
                Registro.Aviso("Ajustes", "Los ajustes que no se pudieron leer quedan en ajustes.json.antes");
            }
            EscribirAtomico(_ruta!, Serializar(ajustes));
            lock (_cerrojo) _guardada = Math.Max(_guardada, version);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Se queda en memoria: el siguiente cambio lo vuelve a intentar.
            Registro.Error("Ajustes", "No se han podido guardar los ajustes", ex);
        }
    }

    // Los temporales de una escritura que se cortó (la app se cerró a medias): no valen para nada.
    private static void BorrarTemporales(string ruta)
    {
        try
        {
            var carpeta = Path.GetDirectoryName(Path.GetFullPath(ruta));
            if (carpeta is null || !Directory.Exists(carpeta)) return;
            foreach (var viejo in Directory.EnumerateFiles(carpeta, $".{Path.GetFileName(ruta)}.*.tmp"))
                File.Delete(viejo);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
