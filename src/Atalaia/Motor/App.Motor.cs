using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Motor;

namespace Atalaia;

// Motor: el diorama (salas, mascota, glifos e iconos de la bandeja) con el reloj único.
public partial class App
{
    /// <summary>
    /// El motor del diorama: salas, mascota, glifos e iconos de la bandeja, con el reloj único. Está desde
    /// <see cref="IniciarMotor"/>, antes que las cuentas, el panel y la bandeja.
    /// </summary>
    public MotorDelDiorama MotorDelDiorama { get; private set; } = null!;

    private DispatcherTimer _medianoche = null!;

    private void IniciarMotor()
    {
        // El ajuste «Animaciones» y las de Windows ya están: el reloj nace con su valor bueno y los sigue en vivo.
        var reloj = new RelojUnico(Contrato, new OpcionDeAjustes(AlmacenDeAjustes), new WindowsDeApariencia(AparienciaDelSistema));
        MotorDelDiorama = new MotorDelDiorama(Contrato, reloj, AparienciaDelSistema.Actual.Tema);
        _medianoche = new DispatcherTimer(DispatcherPriority.Background);
        _medianoche.Tick += (_, _) => PonerLaMascota();
        AparienciaDelSistema.HoraCambiada += (_, _) => PonerLaMascota();
        // Antes que la bandeja: el icono sale ya con ella.
        PonerLaMascota();
    }

    /// <summary>
    /// Quién hace la guardia y si es época de gorros, según Ajustes y la fecha. Se mira al arrancar, al cambiar los ajustes
    /// o la hora, al abrir el panel y cada medianoche.
    /// </summary>
    private void PonerLaMascota()
    {
        var general = AlmacenDeAjustes.Actuales.General;
        var ahora = DateTime.Now;
        // Un archivo tocado a mano puede pedir el personaje a medida sin traerlo: es el del principio, como en el creador
        MotorDelDiorama.PonerMascota(general.Mascota ?? Contrato.Mascotas.DeSerie,
            general.Mascota == AjustesGenerales.AMedida ? general.Personaje ?? Contrato.Mascotas.Creador.DeSerie[Creador.Inicio] : null);
        MotorDelDiorama.Epoca = general.Temporada ? Epocas.De(DateOnly.FromDateTime(ahora)).ConGorros(Contrato) : null;
        _medianoche.Interval = ahora.Date.AddDays(1) - ahora + TimeSpan.FromSeconds(1);
        _medianoche.Start();
    }

    // Suelta también el reloj: sin temporizadores pendientes. Antes apunta cuánto ha disparado (en reposo, nada).
    private void SoltarMotor()
    {
        if (MotorDelDiorama is not { } motor) return;
        _medianoche.Stop();
        Comun.Registro.Info("Motor", $"Reloj: {motor.Reloj.Disparos} disparos en {motor.Reloj.Ahora / 60_000:F1} min");
        motor.Dispose();
    }
}
