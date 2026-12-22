using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Atalaia.Comun;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.System.Registry;

namespace Atalaia.Bandeja;

/// <summary>De quién es una entrada de <c>NotifyIconSettings</c>.</summary>
public enum DuenoDelIcono { Otro, Claude, Antigravity, Gemini, Widget }

/// <summary>Una entrada de <c>HKCU\Control Panel\NotifyIconSettings</c>: su clave, el exe, el GUID y <c>IsPromoted</c> (null si no está).</summary>
public sealed record EntradaDeIcono(string Id, string? Ruta, Guid? Guid, int? Promovido);

/// <summary>Leer y escribir <c>NotifyIconSettings</c> (en las pruebas, un doble en memoria).</summary>
public interface IRegistroDeIconos
{
    IReadOnlyList<EntradaDeIcono> Leer();

    /// <summary>Pone <c>IsPromoted</c> de la entrada (null: lo quita). False si no se ha podido.</summary>
    bool Poner(string id, int? promovido);
}

/// <summary>
/// Los iconos de las otras apps en la bandeja (docs/como-funciona.md, «La bandeja»): con
/// «Ocultar los iconos de Claude y Google» encendido, <c>IsPromoted = 0</c> en las entradas de Claude (una por versión), Antigravity y el
/// lanzador de Gemini, que pasan a la flecha de ocultos; apagado, cada una vuelve a lo que tenía. El icono del widget se
/// deja a la vista (<c>IsPromoted = 1</c>) solo cuando el usuario lo pide en los primeros pasos. El Explorador lo aplica
/// en caliente. Lo que había antes de tocar cada entrada se guarda en <c>bandeja.json</c>, para devolverlo (también al
/// desinstalar). Una entrada que el usuario ha cambiado después a mano no se toca al devolver.
/// </summary>
public sealed class IconosDeOtrasApps : IDisposable
{
    private readonly IRegistroDeIconos _registro;
    private readonly string _respaldo;
    private readonly string _rutaPropia;
    private readonly Guid _guidPropio;
    private readonly Lock _cerrojo = new();
    private VigilanteDelRegistro? _vigilante;
    private volatile bool _ocultar;

    /// <param name="respaldo">El archivo con lo que había antes (<c>%LOCALAPPDATA%\Atalaia\bandeja.json</c>).</param>
    /// <param name="rutaPropia">El exe del widget y su GUID de icono (<see cref="GuidDelIcono"/>): su entrada es la que lleva uno de los dos.</param>
    public IconosDeOtrasApps(IRegistroDeIconos registro, string respaldo, string rutaPropia, Guid guidPropio)
    {
        _registro = registro;
        _respaldo = respaldo;
        _rutaPropia = GuidDelIcono.Normalizar(rutaPropia);
        _guidPropio = guidPropio;
    }

    /// <summary>Los de verdad, para este exe.</summary>
    public static IconosDeOtrasApps DeWindows() =>
        new(new RegistroDeWindows(), Path.Combine(RutasApp.CarpetaDatos, "bandeja.json"), Environment.ProcessPath ?? "", GuidDelIcono.DeEsteExe());

    /// <summary>De quién es una entrada, por su exe (o, la del widget, por su GUID).</summary>
    public static DuenoDelIcono DeQuien(EntradaDeIcono e, string rutaPropia, Guid guidPropio)
    {
        if (e.Guid == guidPropio) return DuenoDelIcono.Widget;
        if (e.Ruta is not { Length: > 0 } ruta) return DuenoDelIcono.Otro;
        ruta = ruta.Replace('/', '\\');
        // Las hay que no son una ruta: Windows abrevia algunas carpetas («{6D809377-…}\App\app.exe») y quedan restos rotos.
        if (rutaPropia.Length > 0 && Path.IsPathFullyQualified(ruta) && !ruta.Contains('\0')
            && string.Equals(GuidDelIcono.Normalizar(ruta), rutaPropia, StringComparison.Ordinal)) return DuenoDelIcono.Widget;
        var nombre = Path.GetFileName(ruta);
        var carpeta = Path.GetDirectoryName(ruta) ?? "";
        // {ProgramFiles}\WindowsApps\Claude_<versión>_x64__pzs8sxrjxfjjc\app\claude.exe
        if (nombre.Equals("claude.exe", StringComparison.OrdinalIgnoreCase)
            && ruta.Contains(@"\WindowsApps\Claude_", StringComparison.OrdinalIgnoreCase)
            && Path.GetFileName(carpeta).Equals("app", StringComparison.OrdinalIgnoreCase)) return DuenoDelIcono.Claude;
        // En la carpeta que sea: su instalador deja elegirla.
        if (nombre.Equals("Antigravity.exe", StringComparison.OrdinalIgnoreCase)) return DuenoDelIcono.Antigravity;
        // %LOCALAPPDATA%\Google\Gemini\app-<versión>\GeminiAppLauncher.exe
        if (nombre.Equals("GeminiAppLauncher.exe", StringComparison.OrdinalIgnoreCase)
            && ruta.Contains(@"\Google\Gemini\app-", StringComparison.OrdinalIgnoreCase)) return DuenoDelIcono.Gemini;
        return DuenoDelIcono.Otro;
    }

    /// <summary>
    /// Enciende o apaga «Ocultar los iconos de Claude y Google» y lo aplica ya. Encendido, vigila el registro para tratar las entradas nuevas
    /// (una versión nueva de Claude crea la suya). Desde cualquier hilo.
    /// </summary>
    public void Ocultar(bool ocultar)
    {
        _ocultar = ocultar;
        Aplicar();
        if (ocultar && _vigilante is null && _registro is RegistroDeWindows)
            _vigilante = VigilanteDelRegistro.Crear(() => { if (_ocultar) Aplicar(); });
    }

    /// <summary>Si el icono del widget está a la vista (su entrada tiene <c>IsPromoted = 1</c>). Null si aún no tiene entrada.</summary>
    public bool? WidgetALaVista()
    {
        var propia = _registro.Leer().FirstOrDefault(e => DeQuien(e, _rutaPropia, _guidPropio) == DuenoDelIcono.Widget);
        return propia is null ? null : propia.Promovido == 1;
    }

    /// <summary>Deja el icono del widget a la vista (el botón de los primeros pasos). False si no se ha podido.</summary>
    public bool PonerWidgetALaVista()
    {
        lock (_cerrojo)
        {
            var propias = _registro.Leer().Where(e => DeQuien(e, _rutaPropia, _guidPropio) == DuenoDelIcono.Widget).ToList();
            if (propias.Count == 0) return false;
            var respaldo = LeerRespaldo();
            var hecho = true;
            foreach (var e in propias.Where(e => e.Promovido != 1))
            {
                respaldo.Antes.TryAdd(e.Id, e.Promovido);
                hecho &= _registro.Poner(e.Id, 1);
            }
            GuardarRespaldo(respaldo);
            Registro.Info("Bandeja", $"Icono del widget a la vista ({(hecho ? "hecho" : "falló")})");
            return hecho;
        }
    }

    /// <summary>Lo aplica según el ajuste de ahora: oculta las entradas de las otras apps, o devuelve lo que tenían.</summary>
    internal void Aplicar()
    {
        lock (_cerrojo)
        {
            var entradas = _registro.Leer();
            var respaldo = LeerRespaldo();
            int cambiadas = 0, fallos = 0;
            if (_ocultar)
            {
                foreach (var e in entradas)
                {
                    if (DeQuien(e, _rutaPropia, _guidPropio) is DuenoDelIcono.Otro or DuenoDelIcono.Widget || e.Promovido == 0) continue;
                    respaldo.Antes.TryAdd(e.Id, e.Promovido);
                    if (_registro.Poner(e.Id, 0)) cambiadas++;
                    else fallos++;
                }
            }
            else
            {
                var porId = entradas.ToDictionary(e => e.Id, StringComparer.Ordinal);
                foreach (var (id, antes) in respaldo.Antes.ToList())
                {
                    if (!porId.TryGetValue(id, out var e))
                    {
                        respaldo.Antes.Remove(id);   // la entrada ya no está
                        continue;
                    }
                    var dueno = DeQuien(e, _rutaPropia, _guidPropio);
                    if (dueno is DuenoDelIcono.Otro or DuenoDelIcono.Widget) continue;
                    // Solo si sigue como la dejó el widget: si el usuario la ha cambiado, manda él.
                    if (e.Promovido == 0)
                    {
                        if (_registro.Poner(id, antes)) cambiadas++;
                        else
                        {
                            fallos++;
                            continue;
                        }
                    }
                    respaldo.Antes.Remove(id);
                }
            }
            GuardarRespaldo(respaldo);
            if (cambiadas > 0 || fallos > 0)
                Registro.Info("Bandeja", $"Iconos de las otras apps {(_ocultar ? "a la flecha" : "como estaban")}: {cambiadas} entradas{(fallos > 0 ? $", {fallos} sin poder" : "")}");
        }
    }

    public void Dispose() => _vigilante?.Dispose();

    private RespaldoDeIconos LeerRespaldo()
    {
        try
        {
            if (File.Exists(_respaldo))
                return JsonSerializer.Deserialize(File.ReadAllBytes(_respaldo), ContextoJsonBandeja.Default.RespaldoDeIconos) ?? new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Registro.Aviso("Bandeja", $"bandeja.json no se puede leer ({ex.GetType().Name}); se empieza de nuevo");
        }
        return new();
    }

    private void GuardarRespaldo(RespaldoDeIconos respaldo)
    {
        try
        {
            if (respaldo.Antes.Count == 0)
            {
                File.Delete(_respaldo);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(_respaldo)!);
            var temporal = _respaldo + ".tmp";
            File.WriteAllBytes(temporal, JsonSerializer.SerializeToUtf8Bytes(respaldo, ContextoJsonBandeja.Default.RespaldoDeIconos));
            File.Move(temporal, _respaldo, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Bandeja", $"bandeja.json no se puede escribir ({ex.GetType().Name})");
        }
    }

    /// <summary>El registro de verdad: <c>HKCU\Control Panel\NotifyIconSettings\&lt;id&gt;</c>.</summary>
    internal sealed class RegistroDeWindows : IRegistroDeIconos
    {
        public const string Clave = @"Control Panel\NotifyIconSettings";

        public IReadOnlyList<EntradaDeIcono> Leer()
        {
            var entradas = new List<EntradaDeIcono>();
            try
            {
                using var raiz = Registry.CurrentUser.OpenSubKey(Clave);
                if (raiz is null) return entradas;
                foreach (var id in raiz.GetSubKeyNames())
                {
                    using var k = raiz.OpenSubKey(id);
                    if (k is null) continue;
                    var guid = k.GetValue("IconGuid") is string g && Guid.TryParse(g, out var gg) ? gg : (Guid?)null;
                    var promovido = k.GetValue("IsPromoted") is int p ? p : (int?)null;
                    entradas.Add(new EntradaDeIcono(id, k.GetValue("ExecutablePath") as string, guid, promovido));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                Registro.Aviso("Bandeja", $"NotifyIconSettings no se puede leer ({ex.GetType().Name})");
            }
            return entradas;
        }

        public bool Poner(string id, int? promovido)
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Clave + "\\" + id, writable: true);
                if (k is null) return false;
                if (promovido is { } v) k.SetValue("IsPromoted", v, RegistryValueKind.DWord);
                else k.DeleteValue("IsPromoted", throwOnMissingValue: false);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                Registro.Aviso("Bandeja", $"IsPromoted de {id} no se puede escribir ({ex.GetType().Name})");
                return false;
            }
        }
    }

    /// <summary>
    /// Avisa (2 s después del último cambio) cuando aparece o desaparece una entrada de <c>NotifyIconSettings</c>:
    /// <c>RegNotifyChangeKeyValue</c> asíncrono y sin atarse a un hilo, con una espera del grupo de hilos. Solo cambios de
    /// nombre (entradas nuevas), no los de valores, que el Explorador escribe a menudo.
    /// </summary>
    private sealed class VigilanteDelRegistro : IDisposable
    {
        private readonly RegistryKey _clave;
        private readonly AutoResetEvent _aviso = new(false);
        private readonly Timer _calma;
        private RegisteredWaitHandle? _espera;

        private VigilanteDelRegistro(RegistryKey clave, Action alCambiar)
        {
            _clave = clave;
            _calma = new Timer(_ =>
            {
                // En un hilo del grupo, una excepción sin coger cierra la app.
                try { alCambiar(); }
                catch (Exception ex) { Registro.Error("Bandeja", "No se han podido repasar los iconos de las otras apps", ex); }
            }, null, Timeout.Infinite, Timeout.Infinite);
        }

        public static VigilanteDelRegistro? Crear(Action alCambiar)
        {
            var clave = Registry.CurrentUser.OpenSubKey(RegistroDeWindows.Clave);
            if (clave is null) return null;
            var v = new VigilanteDelRegistro(clave, alCambiar);
            if (!v.Armar())
            {
                v.Dispose();
                return null;
            }
            v._espera = ThreadPool.RegisterWaitForSingleObject(v._aviso, (_, _) =>
            {
                try
                {
                    v._calma.Change(TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);
                    v.Armar();
                }
                catch (ObjectDisposedException) { }   // el aviso llega mientras se cierra
            }, null, Timeout.Infinite, executeOnlyOnce: false);
            return v;
        }

        private bool Armar()
        {
            var r = PInvoke.RegNotifyChangeKeyValue(_clave.Handle, true,
                REG_NOTIFY_FILTER.REG_NOTIFY_CHANGE_NAME | REG_NOTIFY_FILTER.REG_NOTIFY_THREAD_AGNOSTIC, _aviso.SafeWaitHandle, true);
            if (r == 0) return true;
            Registro.Aviso("Bandeja", $"No se puede vigilar NotifyIconSettings ({r})");
            return false;
        }

        public void Dispose()
        {
            _espera?.Unregister(null);
            _calma.Dispose();
            _clave.Dispose();
            _aviso.Dispose();
        }
    }
}

/// <summary><c>bandeja.json</c>: el <c>IsPromoted</c> que tenía cada entrada antes de que el widget la tocase (null: no estaba).</summary>
internal sealed class RespaldoDeIconos
{
    [JsonPropertyName("antes")] public Dictionary<string, int?> Antes { get; set; } = new(StringComparer.Ordinal);
}

[JsonSourceGenerationOptions(WriteIndented = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip)]
[JsonSerializable(typeof(RespaldoDeIconos))]
internal sealed partial class ContextoJsonBandeja : JsonSerializerContext
{
}
