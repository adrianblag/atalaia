using System.Collections.Immutable;
using Atalaia.Comun;
using Atalaia.Sesiones;

namespace Atalaia;

// Sesiones: el vigilante del registro de Claude Code, que avisa a la fuente de cuentas en cuanto algo cambia.
public partial class App
{
    /// <summary>
    /// El vigilante de <c>~/.claude/sessions</c> y, si el usuario tiene otra carpeta (<c>CLAUDE_CONFIG_DIR</c>), el de esa.
    /// Vacío con <c>--demo</c> o sin fuente real. Sus cambios van, juntos, a <see cref="FuenteDeCuentas.PonerSesiones"/>; el
    /// panel les dice si está a la vista y cuándo se ha visto (<see cref="VigilanteDeSesiones.Vistas"/>).
    /// </summary>
    public ImmutableArray<VigilanteDeSesiones> VigilantesDeSesiones { get; private set; } = [];

    private void IniciarSesiones()
    {
        if (FuenteDeCuentas is not { } cuentas) return;
        try
        {
            ImmutableArray<VigilanteDeSesiones> todos = [.. VigilanteDeSesiones.CarpetasDelUsuario()
                .Select(c => new VigilanteDeSesiones(c.Sesiones, new CuentaDelCli(c.Cuenta).Cuenta))];
            VigilantesDeSesiones = todos;
            // Cada uno avisa en su hilo: juntarlas y ponerlas va de una en una, para que no gane una foto vieja.
            var turno = new Lock();
            foreach (var v in todos)
            {
                v.Cambio += (_, _) =>
                {
                    lock (turno) cuentas.PonerSesiones(FotoDeSesiones.Juntar(todos.Select(x => x.Actual)));
                };
                v.Iniciar();
            }
        }
        catch (Exception ex)
        {
            // Sin sesiones la app sigue: las tarjetas enseñan las apps sin sus sesiones.
            Registro.Error("Sesiones", "No se ha podido vigilar el registro de sesiones", ex);
        }
    }

    private void PararSesiones()
    {
        foreach (var v in VigilantesDeSesiones) v.Dispose();
    }
}
