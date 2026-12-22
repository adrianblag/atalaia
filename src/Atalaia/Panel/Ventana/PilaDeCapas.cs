using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Atalaia.Panel.Ventana;

/// <summary>
/// Las capas del panel y la vista abierta (ESQUEMA §16: <c>panel.capa</c>, <c>panel.mostrar</c> y <c>panel.volver</c>).
/// Las capas (menús, «⋯», confirmaciones) van encima del contenido, dentro del panel, en el orden en que se ponen;
/// Esc quita la última y el foco vuelve a donde estaba. La vista abierta (Ajustes) la pinta la interfaz; aquí solo
/// se apunta, para que Esc vuelva de ella cuando no hay capas.
/// </summary>
internal sealed class PilaDeCapas(Grid contenedor, FrameworkElement raiz)
{
    private readonly List<Capa> _capas = [];
    private Vista? _vista;

    public int Capas => _capas.Count;

    public bool HayVista => _vista is not null;

    /// <summary>Pone <paramref name="nodo"/> encima de todo. Devuelve cómo quitarlo (se puede llamar más de una vez).</summary>
    public Action Poner(UIElement nodo, bool foco)
    {
        ArgumentNullException.ThrowIfNull(nodo);
        var capa = new Capa(nodo, foco, Keyboard.FocusedElement as UIElement);
        contenedor.Children.Add(nodo);
        _capas.Add(capa);
        return () => Quitar(capa, devolverFoco: true);
    }

    /// <summary>Quita la capa de arriba. False si no había ninguna.</summary>
    public bool QuitarUltima()
    {
        if (_capas.Count == 0) return false;
        Quitar(_capas[^1], devolverFoco: true);
        return true;
    }

    public void CerrarCapas()
    {
        while (_capas.Count > 0) Quitar(_capas[^1], devolverFoco: true);
    }

    /// <summary>Apunta la vista abierta; si ya había otra, vuelve de ella antes. El foco de ahora es al que se volverá.</summary>
    public void AbrirVista(Action volver)
    {
        ArgumentNullException.ThrowIfNull(volver);
        var foco = Keyboard.FocusedElement as UIElement;
        if (_vista is { } previa)
        {
            _vista = null;
            previa.Volver();
        }
        _vista = new Vista(volver, foco);
    }

    /// <summary>Vuelve de la vista abierta (la interfaz la quita en <c>volver</c>) y devuelve el foco. False si no había.</summary>
    public bool Volver()
    {
        if (_vista is not { } vista) return false;
        _vista = null;
        vista.Volver();
        Enfocar(vista.FocoAntes);
        return true;
    }

    /// <summary>Esc (ESQUEMA §16): quita la última capa; si no hay, vuelve de la vista abierta. False si no había nada.</summary>
    public bool Escape() => QuitarUltima() || Volver();

    /// <summary>Al ocultar el panel: fuera capas y vista, sin mover el foco (el panel ya no está).</summary>
    public void Vaciar()
    {
        while (_capas.Count > 0) Quitar(_capas[^1], devolverFoco: false);
        if (_vista is { } vista)
        {
            _vista = null;
            vista.Volver();
        }
    }

    private void Quitar(Capa capa, bool devolverFoco)
    {
        if (!_capas.Remove(capa)) return;
        contenedor.Children.Remove(capa.Nodo);
        if (devolverFoco && capa.Foco) Enfocar(capa.FocoAntes);
    }

    private void Enfocar(UIElement? elemento)
    {
        if (elemento is { IsVisible: true } e && raiz.IsAncestorOf(e)) e.Focus();
    }

    private sealed record Capa(UIElement Nodo, bool Foco, UIElement? FocoAntes);

    private sealed record Vista(Action Volver, UIElement? FocoAntes);
}
