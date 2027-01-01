using Atalaia.Apariencia;
using Atalaia.Panel.Ventana;
using Atalaia.Panel.Vistas;

namespace Atalaia;

// Ventana e interfaz: los ajustes de Windows (apariencia), los recursos del tema, la ventana del panel con su vista y el
// menú del icono.
public partial class App
{
    private DetectorDeApariencia? _detectorDeApariencia;

    /// <summary>
    /// Los ajustes de Windows en caliente (barra clara u oscura, contraste alto, animaciones y cambios de hora): la única
    /// ventana de la app que los oye. Está desde <see cref="IniciarApariencia"/>.
    /// </summary>
    public IFuenteDeApariencia AparienciaDelSistema => _detectorDeApariencia!;

    /// <summary>Los recursos de los tokens en los de la app (colores del tema, fuentes y movimiento).</summary>
    public TemaDeLaApp RecursosDelTema { get; private set; } = null!;

    /// <summary>La ventana del panel, creada y oculta desde <see cref="IniciarPanel"/>.</summary>
    public VentanaDelPanel PanelFlotante { get; private set; } = null!;

    /// <summary>Lo que se ve en el panel: la cabecera, las tarjetas y Ajustes.</summary>
    public VistaPanel VistaPanel { get; private set; } = null!;

    /// <summary>El menú del icono de la bandeja.</summary>
    public MenuDelIcono MenuDelIcono { get; private set; } = null!;

    /// <summary>Lo que Ajustes enseña y no se guarda (cuentas descubiertas, atajo ocupado, animaciones de Windows).</summary>
    internal EntornoDeAjustes EntornoDeAjustes { get; } = new();

    private void IniciarApariencia()
    {
        _detectorDeApariencia = new DetectorDeApariencia();
        RecursosDelTema = new TemaDeLaApp(Contrato.Tokens, _detectorDeApariencia, Resources);
    }

    private void IniciarPanel()
    {
        var reloj = MotorDelDiorama.Reloj;
        PanelFlotante = new VentanaDelPanel(Contrato.Tokens, RecursosDelTema,
            rectanguloDelIcono: () => IconoBandeja?.RectanguloDelIcono() is { } r ? RectFisico.DesdeTamano(r.X, r.Y, r.Width, r.Height) : null,
            hayMovimiento: () => reloj.ConMovimiento);
        VistaPanel = new VistaPanel(FuenteDeEstado, CrearAcciones(), MotorDelDiorama, Contrato, PanelFlotante, AlmacenDeAjustes, EntornoDeAjustes);
        MotorDelDiorama.AspectoCambiado += (_, _) => VistaPanel.MirarLaEpoca();
        PanelFlotante.Contenido = VistaPanel;
        MenuDelIcono = new MenuDelIcono(Contrato, RecursosDelTema, VistaPanel);
        PanelFlotante.Preparar();
    }

    private void CerrarPanel()
    {
        MenuDelIcono?.Cerrar();
        PanelFlotante?.CerrarDelTodo();
    }

    private void SoltarApariencia()
    {
        RecursosDelTema?.Dispose();
        _detectorDeApariencia?.Dispose();
    }
}
