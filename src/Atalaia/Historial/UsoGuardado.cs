using System.Text.Json.Serialization;

namespace Atalaia.Historial;

/// <summary>
/// El uso de una ventana en huecos de media hora: el último porcentaje visto en cada uno, o nada si la app no estaba
/// abierta o no se pudo leer. Lo que no se sabe se queda en blanco: no se inventa.
/// </summary>
internal sealed class CurvaDeUso
{
    public static readonly TimeSpan Hueco = TimeSpan.FromMinutes(30);

    /// <summary>Lo que se guarda: 14 días enteros, más el de hoy.</summary>
    public const int Maximo = 15 * 48;

    /// <summary>Puntos de la gráfica de 24 h: uno por media hora, y el de ahora.</summary>
    public const int PuntosDelDia = 49;

    public const int Dias = 14;

    private const int SinDato = -1;

    private readonly List<int> _valores = [];
    private long _primero;

    /// <summary>El último porcentaje visto y cuándo se reiniciaba entonces: con ellos se sabe si pasa de un tope o si se ha reiniciado.</summary>
    public int? Ultimo { get; private set; }

    public DateTimeOffset? Reinicio { get; private set; }

    public bool Vacia => _valores.Count == 0;

    private static long HuecoDe(DateTimeOffset t) => t.UtcTicks / Hueco.Ticks;

    /// <summary>Apunta un porcentaje. True si ha cambiado algo de lo guardado.</summary>
    public bool Poner(DateTimeOffset ahora, int valor, DateTimeOffset? reinicio)
    {
        valor = Math.Clamp(valor, 0, 100);
        var cambia = Ultimo != valor || Reinicio != reinicio;
        (Ultimo, Reinicio) = (valor, reinicio);
        var hueco = HuecoDe(ahora);
        if (_valores.Count == 0) _primero = hueco;
        // El reloj del equipo se ha atrasado: lo que quedaba «en el futuro» no vale.
        if (hueco < _primero) (_primero, cambia) = (hueco, Vaciar());
        while (hueco - _primero >= _valores.Count)
        {
            if (hueco - _primero - _valores.Count >= Maximo) (_primero, _) = (hueco, Vaciar());
            _valores.Add(SinDato);
            cambia = true;
        }
        if (hueco - _primero < _valores.Count - 1) _valores.RemoveRange((int)(hueco - _primero) + 1, _valores.Count - 1 - (int)(hueco - _primero));
        if (_valores[^1] != valor) (_valores[^1], cambia) = (valor, true);
        if (_valores.Count > Maximo)
        {
            _primero += _valores.Count - Maximo;
            _valores.RemoveRange(0, _valores.Count - Maximo);
        }
        return cambia;
    }

    private bool Vaciar()
    {
        _valores.Clear();
        return true;
    }

    private int? En(long hueco) => hueco >= _primero && hueco - _primero < _valores.Count && _valores[(int)(hueco - _primero)] is >= 0 and var v ? v : null;

    /// <summary>Las últimas 24 h, de media en media hora; el último punto es ahora.</summary>
    public int?[] UltimoDia(DateTimeOffset ahora)
    {
        var fin = HuecoDe(ahora);
        return [.. Enumerable.Range(0, PuntosDelDia).Select(i => En(fin - PuntosDelDia + 1 + i))];
    }

    /// <summary>El uso al acabar cada uno de los últimos 14 días (el de hoy, el de ahora), en la zona del equipo.</summary>
    public int?[] UltimosDias(DateTimeOffset ahora, TimeZoneInfo zona)
    {
        var dias = new int?[Dias];
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(ahora, zona).DateTime);
        for (var i = 0; i < _valores.Count; i++)
        {
            if (_valores[i] < 0) continue;
            var t = new DateTimeOffset((_primero + i) * Hueco.Ticks, TimeSpan.Zero);
            var hace = hoy.DayNumber - DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(t, zona).DateTime).DayNumber;
            if (hace is >= 0 and < Dias) dias[Dias - 1 - hace] = _valores[i];
        }
        return dias;
    }

    /// <summary>Quita lo de hace más de 14 días. True si no queda nada.</summary>
    public bool Caducar(DateTimeOffset ahora)
    {
        var sobran = (int)Math.Clamp(HuecoDe(ahora) - Maximo + 1 - _primero, 0, _valores.Count);
        _valores.RemoveRange(0, sobran);
        _primero += sobran;
        return _valores.Count == 0;
    }

    public CurvaEnDisco Guardar() => new() { Primero = _primero, Valores = [.. _valores], Ultimo = Ultimo, Reinicio = Reinicio?.ToUnixTimeMilliseconds() };

    public static CurvaDeUso Leer(CurvaEnDisco d)
    {
        var c = new CurvaDeUso { Ultimo = d.Ultimo is >= 0 and <= 100 ? d.Ultimo : null };
        if (d.Reinicio is long r and > 0 and < 253_402_300_800_000) c.Reinicio = DateTimeOffset.FromUnixTimeMilliseconds(r);
        if (d.Valores is not { Length: > 0 } v || d.Primero < 0) return c;
        c._primero = d.Primero + Math.Max(0, v.Length - Maximo);
        c._valores.AddRange(v.Skip(v.Length - Maximo).Select(x => x is >= 0 and <= 100 ? x : SinDato));
        return c;
    }
}

/// <summary><c>uso.json</c>: las curvas de cada cuenta. <c>primero</c> es el número de media hora (UTC) del primer valor; −1, sin dato.</summary>
internal sealed class ArchivoDeUso
{
    public const int VersionActual = 1;

    [JsonPropertyName("version")] public int? Version { get; set; }

    [JsonPropertyName("cuentas")] public Dictionary<string, Dictionary<string, CurvaEnDisco>>? Cuentas { get; set; }
}

internal sealed class CurvaEnDisco
{
    [JsonPropertyName("primero")] public long Primero { get; set; }

    [JsonPropertyName("valores")] public int[]? Valores { get; set; }

    [JsonPropertyName("ultimo")] public int? Ultimo { get; set; }

    [JsonPropertyName("reinicio")] public long? Reinicio { get; set; }
}
