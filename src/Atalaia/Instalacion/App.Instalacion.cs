using System.IO;
using Atalaia.Comun;
using Atalaia.Instalacion;
using Velopack.Sources;

namespace Atalaia;

// Instalación: el arranque con Windows y las versiones nuevas. Con --demo,
// nada: toca el registro, el disco y la red.
public partial class App
{
    /// <summary>«Arrancar con Windows». Null si esta copia no está instalada: una compilación no se apunta al arranque.</summary>
    internal ArranqueConWindows? ArranqueDeWindows { get; private set; }

    /// <summary>Las versiones nuevas (null con <c>--demo</c>; sin instalar, no busca).</summary>
    internal Actualizador? Actualizador { get; private set; }

    private Task _arranqueEnCurso = Task.CompletedTask;

    private void IniciarInstalacion()
    {
        if (Demo is not null) return;
        try
        {
#if PRUEBA
            // El QA del ciclo entero, con una fuente local: sin GitHub.
            var carpeta = Path.Combine(RutasApp.CarpetaDatos, "versiones");
            Directory.CreateDirectory(carpeta);
            var versiones = new VersionesDeVelopack(() => new SimpleFileSource(new DirectoryInfo(carpeta)));
#else
            // Los archivos de la última Release, sin la API de GitHub: a quien entra sin sesión le limita a 60 peticiones por hora y por IP.
            var versiones = new VersionesDeVelopack(() => new SimpleWebSource(VersionesDeVelopack.Repositorio + "/releases/latest/download", new DescargaConProxy()));
#endif
            Actualizador = new Actualizador(versiones, () => Dispatcher.InvokeAsync(() => Salir("versión nueva")));
            if (!versiones.Instalada) return;
            ArranqueDeWindows = ArranqueConWindows.DeWindows();
        }
        catch (Exception ex)
        {
            Registro.Error("Instalación", "No se puede preparar el arranque ni las versiones", ex);
        }
    }

    private void PararInstalacion() => Actualizador?.Dispose();

    // ───── Hacia las vistas ─────

    private void CablearInstalacion()
    {
        var entorno = EntornoDeAjustes;
        if (Actualizador is { } versiones)
        {
            entorno.Actualizacion = versiones.Situacion;
            versiones.Cambio += (_, s) => Dispatcher.InvokeAsync(() => entorno.Actualizacion = s);
        }
        entorno.ArrancarConWindowsDisponible = ArranqueDeWindows is not null;
        MirarLoDeWindows();
        // El interruptor del Administrador de tareas puede cambiar con la app abierta.
        PanelFlotante.Mostrado += (_, _) => MirarLoDeWindows();
    }

    private void MirarLoDeWindows() => ConElArranque(a => a.Estado, _ => { });

    private void AplicarArranque(bool arrancar) => ConElArranque(a => a.Aplicar(arrancar), estado =>
    {
        // Al apagarlo no se quita el motivo: es lo que explica por qué se ha apagado solo.
        if (!arrancar) return;
        EntornoDeAjustes.ArranqueBloqueado = estado == EstadoDelArranque.Bloqueado;
        if (EntornoDeAjustes.ArranqueBloqueado) AlmacenDeAjustes.Cambiar(a => a with { General = a.General with { ArrancarConWindows = false } });
    });

    // El registro, fuera del hilo de la interfaz (en un equipo de empresa puede tardar) y de uno en uno, en el orden pedido.
    private void ConElArranque(Func<ArranqueConWindows, EstadoDelArranque> hacer, Action<EstadoDelArranque> despues)
    {
        if (ArranqueDeWindows is not { } arranque) return;
        _arranqueEnCurso = _arranqueEnCurso.ContinueWith(_ =>
        {
            try
            {
                var estado = hacer(arranque);
                Dispatcher.InvokeAsync(() =>
                {
                    EntornoDeAjustes.ArranqueApagadoEnWindows = estado == EstadoDelArranque.ApagadoEnWindows;
                    despues(estado);
                });
            }
            catch (Exception ex)
            {
                Registro.Error("Instalación", "No se puede leer o escribir el arranque con Windows", ex);
            }
        }, TaskScheduler.Default);
    }
}
