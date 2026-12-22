using System.IO;
using System.Text.RegularExpressions;

namespace Atalaia.Informe;

/// <summary>
/// Espera a que el agente termine <c>informe.md</c>. Puede escribirlo de una vez o en varias, así que está completo cuando
/// lleva un rato sin cambiar y nadie lo tiene abierto para escribir. Windows avisa de los cambios; mirar cada pocos segundos
/// es por si no avisa (una carpeta de red o de OneDrive).
/// </summary>
internal sealed partial class EsperaDelInforme(CarpetaDeInforme carpeta, TimeSpan? quieto = null, TimeSpan? cada = null)
{
    /// <summary>Lo más que se lee: un informe son una o dos páginas.</summary>
    public const int Maximo = 64 * 1024;

    private readonly TimeSpan _quieto = quieto ?? TimeSpan.FromSeconds(2);
    private readonly TimeSpan _cada = cada ?? TimeSpan.FromSeconds(5);

    /// <summary>El informe cuando esté completo. Sin límite de tiempo: lo cancela quien lo pide.</summary>
    public async Task<string> EsperarAsync(CancellationToken cancelar)
    {
        using var aviso = new SemaphoreSlim(0);
        using var vigia = Vigilar(aviso);
        (long Largo, DateTime Escrito)? antes = null;
        while (true)
        {
            cancelar.ThrowIfCancellationRequested();
            var ahora = Estado();
            if (ahora is not null && ahora == antes && LeerAhora() is { } texto) return texto;
            antes = ahora;
            // Si hay algo, se vuelve a mirar en cuanto lleve un rato quieto; si no, cuando avisen.
            if (ahora is not null) await Task.Delay(_quieto, cancelar).ConfigureAwait(false);
            else await aviso.WaitAsync(_cada, cancelar).ConfigureAwait(false);
        }
    }

    /// <summary>El informe como esté, sin esperar; null si no hay, está vacío o se está escribiendo.</summary>
    public string? LeerAhora() =>
        carpeta.Leer(CarpetaDeInforme.DelAgente, Maximo) is { } texto && !string.IsNullOrWhiteSpace(texto) ? TextoPlano(texto) : null;

    /// <summary>
    /// Solo texto: sin caracteres de control ni los que cambian el sentido de la escritura, que harían ver una cosa y enviar otra.
    /// </summary>
    internal static string TextoPlano(string texto) => NoEsTexto().Replace(texto.ReplaceLineEndings("\n"), "").Trim();

    private (long, DateTime)? Estado()
    {
        try
        {
            var info = new FileInfo(Path.Combine(carpeta.Ruta, CarpetaDeInforme.DelAgente));
            return info is { Exists: true, Length: > 0 } ? (info.Length, info.LastWriteTimeUtc) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private FileSystemWatcher? Vigilar(SemaphoreSlim aviso)
    {
        try
        {
            var vigia = new FileSystemWatcher(carpeta.Ruta, CarpetaDeInforme.DelAgente);
            vigia.Created += Avisar;
            vigia.Changed += Avisar;
            vigia.Renamed += Avisar;
            vigia.EnableRaisingEvents = true;
            return vigia;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }

        void Avisar(object sender, FileSystemEventArgs e)
        {
            // Puede llegar uno justo al dejar de esperar.
            try { aviso.Release(); }
            catch (ObjectDisposedException) { }
        }
    }

    [GeneratedRegex(@"[\p{Cc}-[\n\t]]|[\u200B-\u200F\u202A-\u202E\u2060-\u2069\uFEFF]", RegexOptions.CultureInvariant)]
    private static partial Regex NoEsTexto();
}
