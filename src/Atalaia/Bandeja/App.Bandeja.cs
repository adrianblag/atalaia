using Atalaia.Bandeja;
using Atalaia.Comun;

namespace Atalaia;

// Bandeja: el icono, con los fotogramas y el reloj del motor y la barra de Apariencia.
public partial class App
{
    /// <summary>El icono de la bandeja. Está desde <see cref="IniciarBandeja"/>, lo último que se crea.</summary>
    public IconoDeLaBandeja? IconoBandeja { get; private set; }

    /// <summary>
    /// Los iconos de Claude, Antigravity y Gemini en la bandeja de Windows («Ocultar los iconos de Claude y Google») y el del widget (los
    /// primeros pasos). Null con <c>--demo</c>: no toca el registro. Está desde <see cref="IniciarIconosDeOtrasApps"/>.
    /// </summary>
    public IconosDeOtrasApps? IconosDeOtrasApps { get; private set; }

    private void IniciarIconosDeOtrasApps()
    {
        if (Demo is not null) return;
        try
        {
            IconosDeOtrasApps = IconosDeOtrasApps.DeWindows();
        }
        catch (Exception ex)
        {
            Registro.Error("Bandeja", "No se pueden mirar los iconos de las otras apps", ex);
        }
    }

    /// <summary>Aplica «Ocultar los iconos de Claude y Google» fuera del hilo de la interfaz (lee y escribe el registro).</summary>
    private void OcultarIconos(bool ocultar)
    {
        if (IconosDeOtrasApps is not { } iconos) return;
        Task.Run(() =>
        {
            try
            {
                iconos.Ocultar(ocultar);
            }
            catch (Exception ex)
            {
                Registro.Error("Bandeja", "No se han podido aplicar los iconos de las otras apps", ex);
            }
        });
    }

    /// <summary>Crea el icono. False si no se ha podido: sin él la app no se queda abierta.</summary>
    private bool IniciarBandeja()
    {
        try
        {
            IconoBandeja = new IconoDeLaBandeja(FuenteDeEstado, MotorDelDiorama.Iconos, MotorDelDiorama.Reloj, new BarraDeApariencia(AparienciaDelSistema));
        }
        catch (Exception ex)
        {
            Registro.Error("Bandeja", "No se ha podido crear el icono", ex);
            Fallos?.Apuntar("el icono de la bandeja", ex);
            return false;
        }
        // Una excepción que tumbe el proceso no pasa por la salida en orden: el icono se quita igual.
        var icono = IconoBandeja;
        AppDomain.CurrentDomain.UnhandledException += (_, _) => icono.QuitarYa();
        return true;
    }

    private void QuitarBandeja()
    {
        IconosDeOtrasApps?.Dispose();
        IconoBandeja?.Dispose();
    }
}
