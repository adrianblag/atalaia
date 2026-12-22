using System.Windows.Threading;
using Atalaia.Comun;
using Atalaia.Historial;

namespace Atalaia;

// Historial: el uso y la bitácora de la ventana grande. Apunta también con la ventana cerrada.
public partial class App
{
    private DispatcherTimer? _cadaRato;

    /// <summary>El uso de 14 días y la bitácora de 30. Está desde <see cref="IniciarHistorial"/>, después de las cuentas.</summary>
    public AlmacenDeHistorial AlmacenDeHistorial { get; private set; } = null!;

    private void IniciarHistorial()
    {
        AlmacenDeHistorial = new AlmacenDeHistorial(Demo is null ? RutasApp.CarpetaDatos : null);
        if (Demo is not null)
        {
            HistorialDeDemo.Sembrar(AlmacenDeHistorial, TimeProvider.System);
            return;
        }
        FuenteDeEstado.Cambio += (_, i) => AlmacenDeHistorial.Mirar(i);
        // Si nada cambia, no hay instantáneas: esto mantiene la curva sin huecos.
        _cadaRato = new DispatcherTimer(TimeSpan.FromMinutes(10), DispatcherPriority.Background, (_, _) => AlmacenDeHistorial.Mirar(FuenteDeEstado.Instantanea), Dispatcher);
    }

    private void GuardarHistorial()
    {
        _cadaRato?.Stop();
        AlmacenDeHistorial?.Dispose();
    }
}
