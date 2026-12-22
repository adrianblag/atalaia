using Atalaia.Ajustes;
using Atalaia.Bandeja;
using Atalaia.Comun;
using Atalaia.VentanaGrande;
using System.Windows.Threading;

namespace Atalaia;

// La ventana grande: se crea al abrirla y se destruye al cerrarla (cerrada no gasta nada). Aquí, cómo se abre: el
// icono, el atajo, su atajo propio, «Expandir» y el menú.
public partial class App
{
    private readonly GestoDeApertura _gestoDelIcono = new();
    private readonly GestoDeApertura _gestoDelAtajo = new();
    private DispatcherTimer? _devolverMemoria;

    /// <summary>La ventana grande, si está abierta.</summary>
    internal VentanaDeLaAldea? AldeaAbierta { get; private set; }

    private void CablearVentanaGrande()
    {
        var icono = IconoBandeja!;
        icono.PanelPedido += (_, e) => AlPedirDesdeLaBandeja(e);
        icono.VentanaPedida += (_, _) => AlternarVentanaGrande();
        icono.PausaCambiada += (_, _) =>
        {
            if (AldeaAbierta is { } v) v.Parada = icono.Pausado;
        };
    }

    private void AlPedirDesdeLaBandeja(PedidoDePanel e)
    {
        var que = AlmacenDeAjustes.Actuales.General.QueAbre;
        if (e.Origen == OrigenDelPedido.Atajo && que == QueAbre.Ventana)
        {
            AlternarVentanaGrande();
            return;
        }
        // En el icono, dos clics abren la ventana en todos los modos
        var pide = e.Origen switch
        {
            OrigenDelPedido.Raton => e.DobleClic ? _gestoDelIcono.DobleClic(e.Hora) : _gestoDelIcono.Pulsar(conDoble: true, e.Hora),
            OrigenDelPedido.Atajo => _gestoDelAtajo.Pulsar(que == QueAbre.LosDos, e.Hora),
            _ => Apertura.Panel,
        };
        if (pide == Apertura.Ventana)
        {
            AbrirVentanaGrande();
            if (e.Origen == OrigenDelPedido.Raton) _gestoDelIcono.Abierta(Environment.TickCount);
        }
        // El clic en el icono no reabre un panel que se acaba de cerrar al perder el foco por ese clic
        else if (pide == Apertura.Panel && e.Origen == OrigenDelPedido.Raton) PanelFlotante.AlternarDesdeElIcono();
        else if (pide == Apertura.Panel) PanelFlotante.Alternar();
    }

    /// <summary>Abre la ventana grande o la trae al frente, y quita el panel.</summary>
    internal void AbrirVentanaGrande()
    {
        PanelFlotante.Ocultar();
        try
        {
            (AldeaAbierta ??= CrearVentanaGrande()).Traer();
        }
        catch (Exception ex)
        {
            Registro.Error("Ventana", "No se ha podido abrir la ventana grande", ex);
        }
    }

    // Su atajo: la abre, la trae al frente o, si ya está delante, la quita
    private void AlternarVentanaGrande()
    {
        if (AldeaAbierta is { IsActive: true } v) v.Close();
        else AbrirVentanaGrande();
    }

    private VentanaDeLaAldea CrearVentanaGrande()
    {
        var fuentes = new FuentesDeLaAldea(FuenteDeEstado, AlmacenDeHistorial, AlmacenDeAjustes, _acciones, MotorDelDiorama, AparienciaDelSistema);
        var v = new VentanaDeLaAldea(fuentes, RecursosDelTema, Contrato.Tokens, AlmacenDeAjustes.Actuales.Ventana) { Parada = IconoBandeja?.Pausado == true };
        v.PanelPedido += (_, _) =>
        {
            v.Close();
            PanelFlotante.Mostrar();
        };
        v.AjustesPedidos += () =>
        {
            PanelFlotante.Mostrar();
            VistaPanel.AbrirAjustes();
        };
        v.PermisoPedido += cuenta =>
        {
            PanelFlotante.Mostrar();
            VistaPanel.DarPermiso(cuenta);
        };
        v.SitioCambiado += sitio => AlmacenDeAjustes.Cambiar(a => a with { Ventana = sitio });
        // Como el panel: a la vista, los vigilantes van deprisa; al dejarla, lo terminado ya se ha visto
        v.ALaVistaCambiado += (_, _) =>
        {
            PonerRitmo();
            if (v.ALaVista) VigilanteDeUso?.PanelAbierto();
            else DarPorVistas();
        };
        v.Activated += (_, _) =>
        {
            if (IconoBandeja is { } icono) icono.PanelAbiertoEn = DateTimeOffset.UtcNow;
        };
        v.Deactivated += (_, _) => DarPorVistas();
        v.Closed += (_, _) =>
        {
            if (ReferenceEquals(AldeaAbierta, v)) AldeaAbierta = null;
            Registro.Info("Ventana", "Ventana grande cerrada");
            DevolverMemoria();
        };
        Registro.Info("Ventana", "Ventana grande abierta");
        return v;
    }

    /// <summary>Los sondeos de respaldo van deprisa mientras se vea el panel o la ventana grande.</summary>
    private void PonerRitmo()
    {
        var ve = PanelFlotante.IsVisible || AldeaAbierta is { ALaVista: true };
        if (FuenteDeCuentas is { } cuentas) cuentas.PanelVisible = ve;
        foreach (var sesiones in VigilantesDeSesiones) sesiones.PanelVisible = ve;
        if (VigilanteDeConversaciones is { } conversaciones) conversaciones.PanelVisible = ve;
    }

    /// <summary>Lo que ha terminado hasta ahora ya se ha visto: pasa a libre.</summary>
    private void DarPorVistas()
    {
        foreach (var sesiones in VigilantesDeSesiones) sesiones.Vistas(DateTimeOffset.UtcNow);
        VigilanteDeConversaciones?.Vistas(DateTimeOffset.UtcNow);
    }

    // Cerrada, la app puede pasar horas en la bandeja sin pedir memoria, que es cuando .NET devolvería la que ya no usa
    // (unos 80 MB). Un poco después, por si se vuelve a abrir. Lo demás que queda es de WPF y del controlador gráfico
    private void DevolverMemoria()
    {
        _devolverMemoria?.Stop();
        _devolverMemoria = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) =>
        {
            _devolverMemoria?.Stop();
            if (AldeaAbierta is null) Task.Run(() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true));
        }, Dispatcher);
    }

    private void CerrarVentanaGrande() => AldeaAbierta?.Close();
}
