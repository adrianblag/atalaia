using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>El teclado de una vista del panel: ↑/↓ entre filas, ←/→ dentro de una, Inicio y Fin.</summary>
internal static class Navegacion
{
    /// <summary>Si el foco está en una de las filas, la tecla es suya.</summary>
    public static void Mover(KeyEventArgs e, IReadOnlyList<IReadOnlyList<Control>> filas, DependencyObject foco)
    {
        if (e.Key is not (Key.Up or Key.Down or Key.Left or Key.Right or Key.Home or Key.End)) return;
        var (f, k) = (-1, -1);
        for (var i = 0; i < filas.Count && f < 0; i++)
            for (var j = 0; j < filas[i].Count; j++)
                if (ReferenceEquals(filas[i][j], foco)) { (f, k) = (i, j); break; }
        if (f < 0) return;
        e.Handled = true;
        var fila = filas[f];
        Control? destino = e.Key switch
        {
            Key.Left or Key.Right when fila.Count > 1 => fila[(k + (e.Key == Key.Right ? 1 : fila.Count - 1)) % fila.Count],
            Key.Home => filas[0][0],
            Key.End => filas[^1][0],
            Key.Up when f > 0 => filas[f - 1][Math.Min(k, filas[f - 1].Count - 1)],
            Key.Down when f < filas.Count - 1 => filas[f + 1][Math.Min(k, filas[f + 1].Count - 1)],
            _ => null,
        };
        if (destino is not null && !ReferenceEquals(destino, foco)) Enfocar(destino, true);
    }

    public static void Enfocar(Control c, bool anillo)
    {
        c.Focus();
        if (c is BotonPixel b) b.MostrarFoco(anillo);
        c.BringIntoView();
    }
}
