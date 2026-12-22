using Atalaia.Motor;

namespace Atalaia;

// Motor: el diorama (salas, mini Clawd, glifos e iconos de la bandeja) con el reloj único.
public partial class App
{
    /// <summary>
    /// El motor del diorama: salas, mini Clawd, glifos e iconos de la bandeja, con el reloj único. Está desde
    /// <see cref="IniciarMotor"/>, antes que las cuentas, el panel y la bandeja.
    /// </summary>
    public MotorDelDiorama MotorDelDiorama { get; private set; } = null!;

    private void IniciarMotor()
    {
        // El ajuste «Animaciones» y las de Windows ya están: el reloj nace con su valor bueno y los sigue en vivo.
        var reloj = new RelojUnico(Contrato, new OpcionDeAjustes(AlmacenDeAjustes), new WindowsDeApariencia(AparienciaDelSistema));
        MotorDelDiorama = new MotorDelDiorama(Contrato, reloj, AparienciaDelSistema.Actual.Tema);
    }

    // Suelta también el reloj: sin temporizadores pendientes. Antes apunta cuánto ha disparado (en reposo, nada).
    private void SoltarMotor()
    {
        if (MotorDelDiorama is not { } motor) return;
        Comun.Registro.Info("Motor", $"Reloj: {motor.Reloj.Disparos} disparos en {motor.Reloj.Ahora / 60_000:F1} min");
        motor.Dispose();
    }
}
