using Atalaia.Diorama;

namespace Atalaia.Bandeja;

/// <summary>
/// El color de la barra de tareas (<c>SystemUsesLightTheme</c>), que elige los iconos de barra clara u oscura. Lo lee
/// Apariencia, la única que oye los ajustes de Windows (App.Cableado.cs, <c>BarraDeApariencia</c>).
/// </summary>
public interface IColorDeBarra
{
    Barra Barra { get; }

    /// <summary><see cref="Barra"/> ha cambiado. En el hilo de la interfaz.</summary>
    event EventHandler? Cambio;
}
