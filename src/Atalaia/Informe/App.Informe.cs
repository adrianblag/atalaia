using System.Collections.Immutable;
using Atalaia.Ajustes;
using Atalaia.Comun;
using Atalaia.Cuentas;
using Atalaia.Cuota;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Informe;
using Atalaia.Panel.Vistas;

namespace Atalaia;

// Informe: lo que «Algo va mal» necesita de las cuentas, los ajustes y los programas, y quién puede mirarlo.
public partial class App
{
    private bool _cierreSinContar;

    /// <summary>
    /// Lo que se sabe de este equipo sin la app en marcha, de sus archivos: los programas, y los nombres y los correos de las
    /// cuentas, para quitarlos de lo que salga. Los correos, solo en memoria. En cualquier hilo.
    /// </summary>
    /// <param name="aLaVista">Las del panel, que se cuentan en el informe; de las demás solo se quita el nombre.</param>
    internal static FotoParaElInforme FotoDelEquipo(AjustesApp ajustes, ImmutableArray<Cuenta> aLaVista)
    {
        var rutas = RutasDeClaude.DelUsuario;
        var programas = Programas.DelUsuario;
        var cuentas = new DescubridorDeCuentas(rutas).Descubrir().Cuentas;
        var permisos = new ClaudeCodeDeLaApp(new EjecutorDeProcesos(), programas, ClaudeCodeDeLaApp.CarpetaPorDefecto);
        // También las que ya no están: pueden seguir en el registro.
        var demas = cuentas.Select(c => c.Id).Union(ajustes.PorCuenta.Select(c => c.Id)).Except(aLaVista.Select(c => c.Id));
        return new FotoParaElInforme
        {
            Cuentas = aLaVista,
            CuentasOcultas = [.. demas.SelectMany(id => new[] { id, ajustes.De(id)?.Nombre, cuentas.FirstOrDefault(c => c.Id == id)?.NombrePorDefecto }).OfType<string>()],
            Correos = [.. cuentas.Where(c => c.App == AppDeCuenta.Claude).Select(c => permisos.Correo(c.Id)).OfType<string>()],
            ClaudeCode = programas.ClaudeCode(),
            Agy = programas.Agy(),
            Antigravity = cuentas.FirstOrDefault(c => c.App == AppDeCuenta.Antigravity)?.Ejecutable,
            Gemini = DescubridorDeCuentas.RutaDeGemini(rutas.CarpetaLocal),
        };
    }

    // Todo en otro hilo y al pedirlo: son archivos, y el PATH o la carpeta de Descargas pueden llevar a una red que no contesta.
    private AccionesDelInforme CrearAccionesDelInforme()
    {
        PreparadorDeInformes Preparador() => new(new EntradasDelInforme
        {
            Foto = () => FotoDelEquipo(AlmacenDeAjustes.Actuales, FuenteDeEstado.Instantanea.Cuentas),
            VolcarRegistro = Registro.Volcar,
        });
        return new AccionesDelInforme
        {
            QuienPuedeMirarlo = () => Task.Run(QuienPuedeMirarlo),
            Preparar = texto => Task.Run(() => Preparador().PrepararAsync(texto)),
            AbrirEnClaude = AbrirEnClaudeAsync,
            Salidas = SalidasDelInforme.DeWindows,
        };
    }

    // Las de Claude con alguien dentro, primero la que se abrió la última. Sin Claude Code, ninguna sabría hacerlo.
    private IReadOnlyList<Cuenta> QuienPuedeMirarlo()
    {
        if (FuenteDeCuentas is not { } cuentas || Programas.DelUsuario.ClaudeCode() is null) return [];
        return
        [
            .. cuentas.Instantanea.Cuentas.Where(c => c is { App: AppDeCuenta.Claude, Terminal: false, SinEstrenar: false, SinEntrar: false })
                .OrderByDescending(c => cuentas.ProcesoPrincipal(c.Id)?.Inicio ?? DateTime.MinValue),
        ];
    }

    // El panel se quita solo cuando Claude ya está delante (AbridorDeApps.Abierta).
    private async Task<string?> AbrirEnClaudeAsync(string cuenta, string enlace)
    {
        try
        {
            var r = await AbridorDeApps.AbrirEnlaceDeCodeAsync(cuenta, enlace);
            return r.Hecho ? null : r.Motivo ?? "";
        }
        catch (Exception ex)
        {
            Registro.Error("Informe", $"{cuenta}: no se ha podido abrir Claude con el informe", ex);
            return ex.Message;
        }
    }

    private void DescartarCierre()
    {
        _cierreSinContar = false;
        Fallos?.Descartar();
        // Se ve en los dos sitios.
        VistaPanel.Refrescar();
        AldeaAbierta?.Refrescar();
    }
}
