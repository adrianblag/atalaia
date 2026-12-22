using System.Globalization;
using System.IO;
using System.Text;

namespace Atalaia.Informe;

/// <summary>
/// El último fallo que ha cerrado la app: <c>ultimo-fallo.txt</c>, junto al registro. Se escribe en el momento, en el hilo
/// que falla y sin usar nada más de la app (ni textos, ni JSON, ni otras áreas): puede ser lo que se ha roto. El registro no
/// basta, porque escribe después y desde otro hilo.
/// </summary>
/// <param name="carpeta">La de los datos de la app.</param>
/// <param name="registro">El registro, del que se copian las últimas líneas.</param>
/// <param name="volcar">Escribe ya lo que el registro tenga en cola.</param>
internal sealed class Fallos(string carpeta, string registro, string version, Action? volcar = null, TimeProvider? reloj = null)
{
    public const string Archivo = "ultimo-fallo.txt";

    /// <summary>El que ya se ha enseñado: sigue sirviendo para un informe, pero no se vuelve a avisar.</summary>
    public const string YaVisto = "ultimo-fallo-visto.txt";

    /// <summary>Con este número de cierres en <see cref="Seguidos"/>, la app no se vuelve a abrir sola: algo falla siempre.</summary>
    public const int Maximo = 3;

    public static readonly TimeSpan Seguidos = TimeSpan.FromMinutes(2);

    private const string LineaDeCierre = "Cierre: ";
    private const int LineasDelRegistro = 100;

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    private string Ruta => Path.Combine(carpeta, Archivo);

    /// <summary>La app se cerró por un fallo que todavía no se ha enseñado.</summary>
    public bool HayPendiente => File.Exists(Ruta);

    /// <summary>
    /// Apunta un fallo que cierra la app. Devuelve si conviene volver a abrirla: no, si se cierra una y otra vez o si no se
    /// ha podido apuntar (no habría forma de saber cuántas van). No lanza nunca.
    /// </summary>
    public bool Apuntar(string donde, Exception? ex)
    {
        int cierres;
        try
        {
            var ahora = _reloj.GetUtcNow();
            var recientes = Cierres().Where(c => c <= ahora && ahora - c < Seguidos).Distinct().Order().TakeLast(Maximo).Append(ahora).ToList();
            cierres = recientes.Count;
            var texto = new StringBuilder()
                .AppendLine($"Atalaia {version}")
                .AppendLine($"Hora: {HoraLocal(ahora)}")
                .AppendLine($"Falla: {donde}");
            foreach (var c in recientes) texto.AppendLine(LineaDeCierre + c.ToString("O", CultureInfo.InvariantCulture));
            texto.AppendLine().AppendLine(Contar(ex));
            Directory.CreateDirectory(carpeta);
            // Hasta el disco: el proceso puede morir en la línea siguiente.
            using var flujo = new FileStream(Ruta, FileMode.Create, FileAccess.Write, FileShare.Read, 4096, FileOptions.WriteThrough);
            flujo.Write(Encoding.UTF8.GetBytes(texto.ToString()));
        }
        catch
        {
            return false;
        }
        try
        {
            // Aparte: lo importante ya está escrito.
            volcar?.Invoke();
            File.AppendAllLines(Ruta, ["", "Últimas líneas del registro:", .. FinalDe(registro, 64 * 1024).TakeLast(LineasDelRegistro)]);
        }
        catch
        {
            // Sin esas líneas, el informe lleva el registro igual.
        }
        return cierres < Maximo;
    }

    /// <summary>La persona ya lo ha visto: no se avisa más de este.</summary>
    public void Descartar()
    {
        try
        {
            if (HayPendiente) File.Move(Ruta, Path.Combine(carpeta, YaVisto), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Se volverá a avisar la próxima vez.
        }
    }

    /// <summary>El último fallo, para el informe; null si no ha habido ninguno en una semana.</summary>
    public string? Leer()
    {
        foreach (var nombre in (string[])[Archivo, YaVisto])
        {
            try
            {
                var info = new FileInfo(Path.Combine(carpeta, nombre));
                if (info.Exists && _reloj.GetUtcNow() - info.LastWriteTimeUtc < TimeSpan.FromDays(7)) return File.ReadAllText(info.FullName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Se mira el otro.
            }
        }
        return null;
    }

    /// <summary>
    /// Las líneas enteras del final de un archivo que otro puede estar escribiendo, como mucho <paramref name="maximo"/> bytes.
    /// </summary>
    internal static IReadOnlyList<string> FinalDe(string archivo, long maximo)
    {
        if (!File.Exists(archivo)) return [];
        using var flujo = new FileStream(archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var cortado = flujo.Length > maximo;
        if (cortado) flujo.Seek(-maximo, SeekOrigin.End);
        using var lector = new StreamReader(flujo, Encoding.UTF8);
        var lineas = lector.ReadToEnd().Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        if (lineas is [.., ""]) lineas.RemoveAt(lineas.Count - 1);
        // La primera puede estar a medias.
        return cortado && lineas.Count > 0 ? lineas[1..] : lineas;
    }

    private IEnumerable<DateTimeOffset> Cierres()
    {
        foreach (var nombre in (string[])[YaVisto, Archivo])
        {
            var ruta = Path.Combine(carpeta, nombre);
            if (!File.Exists(ruta)) continue;
            foreach (var linea in File.ReadLines(ruta).Take(3 + Maximo + 1))
            {
                if (linea.StartsWith(LineaDeCierre, StringComparison.Ordinal)
                    && DateTimeOffset.TryParse(linea.AsSpan(LineaDeCierre.Length), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var c)) yield return c;
            }
        }
    }

    private string HoraLocal(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, _reloj.LocalTimeZone).ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);

    // Una excepción puede fallar al contarse, o contar demasiado.
    private static string Contar(Exception? ex)
    {
        const int Tope = 64 * 1024;
        try
        {
            var texto = ex?.ToString() ?? "Sin excepción";
            return texto.Length <= Tope ? texto : texto[..Tope] + "…";
        }
        catch
        {
            return ex!.GetType().FullName ?? "Excepción sin nombre";
        }
    }
}
