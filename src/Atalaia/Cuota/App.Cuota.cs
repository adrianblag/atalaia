using Atalaia.Comun;
using Atalaia.Cuentas;
using Atalaia.Cuota;

namespace Atalaia;

// Uso: el vigilante que lee el uso de cada cuenta (el Claude Code de la app con una carpeta por cuenta, y agy) y avisa a
// la fuente de cuentas cuando cambia lo que se enseña.
public partial class App
{
    /// <summary>
    /// El vigilante del uso (null con <c>--demo</c> o sin fuente real). Sus cambios van a <see cref="FuenteDeCuentas.PonerUso"/>;
    /// las cuentas le llegan de <see cref="FuenteDeCuentas.CuentasCambiadas"/>, y el panel le dice cuándo se abre.
    /// </summary>
    public VigilanteDeUso? VigilanteDeUso { get; private set; }

    private void IniciarUso()
    {
        if (FuenteDeCuentas is not { } cuentas) return;
        try
        {
            var ejecutor = new EjecutorDeProcesos();
            var programas = Programas.DelUsuario;
            var vigilante = new VigilanteDeUso(new FuentesDeUso(
                new ClaudeCodeDeLaApp(ejecutor, programas, ClaudeCodeDeLaApp.CarpetaPorDefecto),
                new AgyDeLaApp(ejecutor, programas, AgyDeLaApp.CarpetaPorDefecto)), hayInternet: Conexion.HayInternet);
            vigilante.Cambio += (_, foto) => cuentas.PonerUso(foto);
            cuentas.CuentasCambiadas += (_, d) => vigilante.PonerCuentas(d.Select(ParaUso));
            vigilante.PonerCuentas(cuentas.Descubiertas.Select(ParaUso));
            vigilante.Iniciar();
            VigilanteDeUso = vigilante;
        }
        catch (Exception ex)
        {
            // Sin uso la app sigue: las tarjetas enseñan las apps y las sesiones sin barras.
            Registro.Error("Uso", "No se ha podido empezar a leer el uso", ex);
        }

        static CuentaDeUso ParaUso(CuentaDescubierta d) => new(d.Id, d.App, d.CuentaUuid);
    }

    /// <summary>Para las lecturas y los inicios de sesión que esperan al navegador (mata su Claude Code, no el navegador).</summary>
    private void PararUso() => VigilanteDeUso?.Dispose();
}
