using Atalaia.Comun;
using Atalaia.Conversaciones;

namespace Atalaia;

// Conversaciones de Antigravity: el vigilante de la carpeta del hook y el complemento que lo instala en Antigravity.
public partial class App
{
    /// <summary>
    /// El vigilante de <c>%LOCALAPPDATA%\Atalaia\antigravity</c> (null con <c>--demo</c> o sin fuente real). Sus
    /// cambios van a <see cref="FuenteDeCuentas.PonerConversaciones"/>; el panel le dice si está a la vista y cuándo se ha visto.
    /// </summary>
    public VigilanteDeConversaciones? VigilanteDeConversaciones { get; private set; }

    /// <summary>El complemento de Antigravity (null con <c>--demo</c> o sin fuente real): su estado va a <see cref="FuenteDeCuentas.PonerComplemento"/>.</summary>
    public ComplementoDeAntigravity? Complemento { get; private set; }

    private void IniciarConversaciones()
    {
        if (FuenteDeCuentas is not { } cuentas) return;
        try
        {
            var vigilante = new VigilanteDeConversaciones(FormatoDeConversacion.CarpetaDelUsuario);
            vigilante.Cambio += (_, foto) => cuentas.PonerConversaciones(foto);
            vigilante.Iniciar();
            VigilanteDeConversaciones = vigilante;

            var complemento = new ComplementoDeAntigravity(ComplementoDeAntigravity.CarpetaDePlugins, ComplementoDeAntigravity.OrigenDeLaApp,
                typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0");
            complemento.Cambio += (_, estado) => cuentas.PonerComplemento(estado);
            Complemento = complemento;
            // Si está instalado, con el hook de esta versión (fuera del hilo de la interfaz: lee y copia archivos).
            // Solo la app instalada escribe sin que se lo pidan: una compilación no le cambia el complemento.
            Task.Run(() => complemento.Mirar(ponerAlDia: Identidad.Instalada));
        }
        catch (Exception ex)
        {
            // Sin conversaciones la app sigue: la tarjeta de Google enseña Antigravity sin sus sesiones.
            Registro.Error("Antigravity", "No se han podido vigilar las conversaciones de Antigravity", ex);
        }
    }

    // Instalar o quitar el complemento (Ajustes): fuera del hilo de la interfaz. Al quitarlo, lo que dejó el hook ya no
    // se pondrá al día: se olvida.
    private Task<ResultadoDelComplemento> CambiarComplementoAsync(bool instalar) => Task.Run(() =>
    {
        var complemento = Complemento!;
        var r = instalar ? complemento.Instalar() : complemento.Quitar();
        if (!instalar && r.Bien) VigilanteDeConversaciones?.Olvidar();
        return r;
    });

    private void PararConversaciones() => VigilanteDeConversaciones?.Dispose();
}
