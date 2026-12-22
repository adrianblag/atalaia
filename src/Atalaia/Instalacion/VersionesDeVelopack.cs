using System.Net;
using System.Net.Http;
using Velopack;
using Velopack.Sources;

namespace Atalaia.Instalacion;

/// <summary>Las versiones con Velopack, de las Releases del repositorio público: sin cuenta ni token.</summary>
/// <param name="fuente">De dónde se leen: una nueva en cada búsqueda.</param>
internal sealed class VersionesDeVelopack(Func<IUpdateSource> fuente) : IFuenteDeVersiones
{
    public const string Repositorio = "https://github.com/adrianblag/atalaia";

    private UpdateManager? _gestor;
    private UpdateInfo? _nueva;

    public bool Instalada { get; } = new UpdateManager(new SimpleFileSource(new System.IO.DirectoryInfo(AppContext.BaseDirectory))).IsInstalled;

    public async Task<string?> BuscarAsync(CancellationToken cancelar)
    {
        var gestor = new UpdateManager(fuente());
        var nueva = await gestor.CheckForUpdatesAsync().WaitAsync(cancelar).ConfigureAwait(false);
        (_gestor, _nueva) = (gestor, nueva);
        return nueva?.TargetFullRelease.Version.ToString();
    }

    public async Task DescargarAsync(Action<int> progreso, CancellationToken cancelar)
    {
        if (_gestor is not { } gestor || _nueva is not { } nueva) throw new InvalidOperationException("No hay ninguna versión que descargar");
        await gestor.DownloadUpdatesAsync(nueva, progreso, cancelar).ConfigureAwait(false);
    }

    // Update.exe espera a que este proceso salga (así la app guarda y quita el icono en orden), cambia «current» y la abre.
    public void AplicarAlSalir() => _gestor!.WaitExitThenApplyUpdates(_nueva!.TargetFullRelease, silent: true, restart: true);
}

/// <summary>Las descargas de Velopack, con las credenciales de Windows ante un proxy que las pida (redes de trabajo).</summary>
internal sealed class DescargaConProxy : HttpClientFileDownloader
{
    protected override HttpClientHandler CreateHttpClientHandler()
    {
        var manejador = base.CreateHttpClientHandler();
        manejador.DefaultProxyCredentials = CredentialCache.DefaultCredentials;
        return manejador;
    }
}
