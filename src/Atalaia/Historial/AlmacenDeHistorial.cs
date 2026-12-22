using System.Collections.Immutable;
using System.IO;
using System.Text.Json;
using Atalaia.Ajustes;
using Atalaia.Comun;
using Atalaia.Estado;

namespace Atalaia.Historial;

/// <summary>
/// El historial de la ventana grande: el uso de cada cuenta (14 días) y la bitácora (30 días). Se guarda solo en este
/// equipo, junto a los ajustes, desde que se instala; no sale nunca de él ni lleva nada de lo que se dice en las
/// conversaciones. Se usa en el hilo de la interfaz; a disco se escribe en otro.
/// </summary>
/// <remarks>
/// <c>bitacora.jsonl</c> crece por el final, un apunte por línea, y se rehace al abrir si algo ha caducado.
/// <c>uso.json</c> se escribe entero como mucho cada <see cref="CadaCuantoSeGuarda"/> y al salir.
/// </remarks>
public sealed class AlmacenDeHistorial : IDisposable
{
    public static readonly TimeSpan CaducidadDeLaBitacora = TimeSpan.FromDays(30);

    /// <summary>Lo mismo de la misma sesión en menos de esto no llena la bitácora: queda lo último.</summary>
    public static readonly TimeSpan Repetido = TimeSpan.FromMinutes(10);

    internal static readonly TimeSpan CadaCuantoSeGuarda = TimeSpan.FromMinutes(5);

    /// <summary>Ni con meses de uso intenso se llega; es un seguro contra un bucle.</summary>
    internal const int MaximoDeApuntes = 5000;

    private const long TamanoMaximo = 4 * 1024 * 1024;

    private readonly string? _carpeta;
    private readonly TimeProvider _reloj;
    private readonly Dictionary<(string Cuenta, SerieDeUso Serie), CurvaDeUso> _uso = [];
    private readonly Dictionary<string, Cuenta> _antes = new(StringComparer.Ordinal);
    private ImmutableList<Apunte> _bitacora = [];
    private Task _escritura = Task.CompletedTask;
    private DateTimeOffset _guardado;
    private bool _usoSinGuardar;
    private bool _cerrado;

    /// <param name="carpeta">Dónde se guarda; null, solo en memoria (<c>--demo</c>).</param>
    public AlmacenDeHistorial(string? carpeta, TimeProvider? reloj = null)
    {
        _carpeta = carpeta;
        _reloj = reloj ?? TimeProvider.System;
        _guardado = _reloj.GetUtcNow();
        if (carpeta is null) return;
        LeerBitacora();
        LeerUso();
    }

    private string RutaDeLaBitacora => Path.Combine(_carpeta!, "bitacora.jsonl");

    private string RutaDelUso => Path.Combine(_carpeta!, "uso.json");

    /// <summary>La bitácora, de lo más antiguo a lo último.</summary>
    public ImmutableList<Apunte> Bitacora => _bitacora;

    /// <summary>Hay apuntes nuevos o ha cambiado una curva.</summary>
    public event EventHandler? Cambio;

    /// <summary>Las últimas 24 h de una ventana: 49 puntos, de media en media hora; null donde no se sabe.</summary>
    public int?[] UltimoDia(string cuenta, SerieDeUso serie) =>
        _uso.TryGetValue((cuenta, serie), out var c) ? c.UltimoDia(_reloj.GetUtcNow()) : new int?[CurvaDeUso.PuntosDelDia];

    /// <summary>El uso al acabar cada uno de los últimos 14 días; null donde no se sabe.</summary>
    public int?[] UltimosDias(string cuenta, SerieDeUso serie) =>
        _uso.TryGetValue((cuenta, serie), out var c) ? c.UltimosDias(_reloj.GetUtcNow(), _reloj.LocalTimeZone) : new int?[CurvaDeUso.Dias];

    /// <summary>
    /// Apunta lo que cambia con una instantánea. Se llama con cada una, y de vez en cuando con la misma para que la
    /// curva no tenga huecos mientras nada cambia.
    /// </summary>
    public void Mirar(Instantanea instantanea)
    {
        if (_cerrado) return;
        var ahora = _reloj.GetUtcNow();
        var nuevos = new List<Apunte>();
        var cambia = false;
        foreach (var c in instantanea.Cuentas)
        {
            nuevos.AddRange(ReglasDeBitacora.Comparar(_antes.GetValueOrDefault(c.Id), c, ahora));
            _antes[c.Id] = c;
            // Un dato viejo ya se apuntó a su hora
            if (c.Error is not null || c.Uso.IsDefault) continue;
            foreach (var serie in (ReadOnlySpan<SerieDeUso>)[SerieDeUso.Corta, SerieDeUso.Semana])
            {
                var u = c.Uso.FirstOrDefault(x => serie == SerieDeUso.Corta ? x.EsCorta : x.EsSemanal);
                if (u is null || (u.SinEmpezar ? 0 : u.Porcentaje) is not int valor) continue;
                if (!_uso.TryGetValue((c.Id, serie), out var curva)) _uso[(c.Id, serie)] = curva = new CurvaDeUso();
                // Al llegar al tope lo que cuenta es el límite: el aviso del 90 % sobraría
                if (ReglasDeBitacora.ComparaUso(c.Id, serie, curva.Ultimo, curva.Reinicio, valor, u.Reinicio, ahora) is { } a
                    && !(a.Tipo == TipoDeApunte.Uso && c.EnLimite)) nuevos.Add(a);
                cambia |= curva.Poner(ahora, valor, u.Reinicio);
            }
        }
        _usoSinGuardar |= cambia;
        var apuntados = nuevos.Where(Apuntar).ToList();
        if (apuntados.Count > 0) Anadir(apuntados);
        if (_usoSinGuardar && ahora - _guardado >= CadaCuantoSeGuarda) GuardarUso(ahora);
        if (cambia || apuntados.Count > 0) Cambio?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Llena el historial de golpe, sin disco (los datos de <c>--demo</c>).</summary>
    internal void Sembrar(IEnumerable<Apunte> bitacora, IEnumerable<(string Cuenta, SerieDeUso Serie, DateTimeOffset Instante, int Valor)> uso)
    {
        _bitacora = [.. bitacora.OrderBy(a => a.Instante)];
        foreach (var (cuenta, serie, t, valor) in uso)
        {
            if (!_uso.TryGetValue((cuenta, serie), out var c)) _uso[(cuenta, serie)] = c = new CurvaDeUso();
            c.Poner(t, valor, null);
        }
        Cambio?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Pone un apunte en su sitio por hora. False si ya constaba.</summary>
    private bool Apuntar(Apunte a)
    {
        var limite = _reloj.GetUtcNow() - CaducidadDeLaBitacora;
        if (a.Instante < limite) return false;
        for (var i = _bitacora.Count - 1; i >= 0; i--)
        {
            var b = _bitacora[i];
            if (b.Tipo != a.Tipo || b.Cuenta != a.Cuenta || b.Sesion != a.Sesion || b.Ventana != a.Ventana) continue;
            // Cada sesión empieza una vez, y cada límite se apunta una vez aunque se reabra Atalaia
            if (a.Tipo == TipoDeApunte.Empieza) return false;
            if (a.Tipo == TipoDeApunte.Limite && a.Hasta is { } h && b.Hasta is { } g && (h - g).Duration() < TimeSpan.FromMinutes(10)) return false;
            if (a == b) return false;
            if ((a.Instante - b.Instante).Duration() < Repetido) _bitacora = _bitacora.RemoveAt(i);
            break;
        }
        var sitio = _bitacora.Count;
        while (sitio > 0 && _bitacora[sitio - 1].Instante > a.Instante) sitio--;
        _bitacora = _bitacora.Insert(sitio, a);
        while (_bitacora.Count > 0 && (_bitacora[0].Instante < limite || _bitacora.Count > MaximoDeApuntes)) _bitacora = _bitacora.RemoveAt(0);
        return true;
    }

    private void LeerBitacora()
    {
        var bytes = LeerArchivo(RutaDeLaBitacora);
        if (bytes is null) return;
        int lineas = 0, resto = 0;
        foreach (var rango in bytes.AsSpan().Split((byte)'\n'))
        {
            var linea = bytes.AsSpan()[rango].Trim(" \r\t\0"u8);
            if (linea.IsEmpty) continue;
            lineas++;
            if (LineaDeBitacora.Leer(linea) is not { } a) resto++;
            else Apuntar(a);
        }
        if (resto > 0) Registro.Aviso("Historial", $"bitacora.jsonl: se ignoran {resto} de {lineas} líneas");
        // Con algo caducado, repetido o roto, se rehace: así el archivo no crece sin fin
        if (lineas != _bitacora.Count)
        {
            var todo = _bitacora;
            Encolar("rehacer la bitácora", () => AlmacenDeAjustes.EscribirAtomico(RutaDeLaBitacora, Lineas(todo)));
        }
    }

    private void LeerUso()
    {
        var bytes = LeerArchivo(RutaDelUso);
        if (bytes is null) return;
        try
        {
            var ahora = _reloj.GetUtcNow();
            foreach (var (cuenta, series) in JsonSerializer.Deserialize(bytes, ContextoJsonHistorial.Compacto.ArchivoDeUso)?.Cuentas ?? [])
                foreach (var (nombre, disco) in series ?? [])
                {
                    if (disco is null || nombre is not ("5h" or "semana")) continue;
                    var curva = CurvaDeUso.Leer(disco);
                    if (!curva.Caducar(ahora)) _uso[(cuenta, nombre == "5h" ? SerieDeUso.Corta : SerieDeUso.Semana)] = curva;
                }
        }
        catch (JsonException ex)
        {
            Registro.Aviso("Historial", $"uso.json no vale (línea {ex.LineNumber + 1}): las gráficas empiezan de cero");
        }
    }

    private static byte[]? LeerArchivo(string ruta)
    {
        try
        {
            var info = new FileInfo(ruta);
            if (!info.Exists) return null;
            if (info.Length <= TamanoMaximo) return File.ReadAllBytes(ruta);
            Registro.Aviso("Historial", $"{info.Name} ocupa {info.Length} bytes: no se lee");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Historial", $"No se ha podido leer {Path.GetFileName(ruta)}: {ex.Message}");
        }
        return null;
    }

    private static byte[] Lineas(IEnumerable<Apunte> apuntes)
    {
        using var m = new MemoryStream();
        foreach (var a in apuntes)
        {
            m.Write(LineaDeBitacora.Escribir(a));
            m.WriteByte((byte)'\n');
        }
        return m.ToArray();
    }

    private void Anadir(List<Apunte> apuntes)
    {
        if (_carpeta is null) return;
        var bytes = Lineas(apuntes);
        Encolar("apuntar en la bitácora", () =>
        {
            Directory.CreateDirectory(_carpeta);
            using var flujo = new FileStream(RutaDeLaBitacora, FileMode.Append, FileAccess.Write, FileShare.Read);
            flujo.Write(bytes);
        });
    }

    private void GuardarUso(DateTimeOffset ahora)
    {
        (_guardado, _usoSinGuardar) = (ahora, false);
        if (_carpeta is null) return;
        foreach (var clave in _uso.Where(p => p.Value.Caducar(ahora)).Select(p => p.Key).ToList()) _uso.Remove(clave);
        var archivo = new ArchivoDeUso
        {
            Version = ArchivoDeUso.VersionActual,
            Cuentas = _uso.GroupBy(p => p.Key.Cuenta).ToDictionary(g => g.Key,
                g => g.ToDictionary(p => p.Key.Serie == SerieDeUso.Corta ? "5h" : "semana", p => p.Value.Guardar())),
        };
        Encolar("guardar el uso", () => AlmacenDeAjustes.EscribirAtomico(RutaDelUso, JsonSerializer.SerializeToUtf8Bytes(archivo, ContextoJsonHistorial.Compacto.ArchivoDeUso)));
    }

    // Una escritura detrás de otra, fuera del hilo de la interfaz. Si falla, se dice y se sigue: es solo el historial
    private void Encolar(string que, Action escribir) => _escritura = _escritura.ContinueWith(_ =>
    {
        try
        {
            escribir();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Historial", $"No se ha podido {que}: {ex.Message}");
        }
    }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

    /// <summary>Espera a lo que quede por escribir (las pruebas).</summary>
    internal Task VaciarAsync() => _escritura;

    /// <summary>Lo que se espera al cerrar a que acabe de escribir: la salida de la app no puede quedarse aquí.</summary>
    internal TimeSpan EsperaAlCerrar { get; init; } = TimeSpan.FromSeconds(2);

    public void Dispose()
    {
        if (_cerrado) return;
        _cerrado = true;
        if (_usoSinGuardar) GuardarUso(_reloj.GetUtcNow());
        _escritura.Wait(EsperaAlCerrar);
    }
}
