using System.Runtime.InteropServices;
using Atalaia.Ajustes;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Atalaia.Bandeja;

/// <summary>Qué pasó al registrar el atajo.</summary>
public enum EstadoDelAtajo
{
    /// <summary>Sin atajo (no se ha pedido ninguno).</summary>
    SinAtajo,

    /// <summary>Registrado: la combinación abre y cierra el panel.</summary>
    Registrado,

    /// <summary>Otra app ya la usa: Ajustes lo dice («Otra app ya usa … Ciérrala o elige otro»).</summary>
    Ocupado,

    /// <summary>Windows no la admite por otra razón (o la combinación no vale).</summary>
    NoValido,
}

/// <summary>
/// Un atajo global registrado con <c>RegisterHotKey</c> en la ventana de mensajes (llega como <c>WM_HOTKEY</c>).
/// Si otra app ya lo tiene, no se pelea con ella: lo dice (<see cref="EstadoDelAtajo.Ocupado"/>) para que Ajustes avise.
/// </summary>
internal sealed class AtajoRegistrado(HWND ventana, int id) : IDisposable
{
    private const int ErrorAtajoOcupado = 1409; // ERROR_HOTKEY_ALREADY_REGISTERED

    public int Id { get; } = id;

    public Atajo? Combinacion { get; private set; }

    public EstadoDelAtajo Estado { get; private set; } = EstadoDelAtajo.SinAtajo;

    /// <summary>Cambia el atajo (null lo quita). El anterior se suelta antes de registrar el nuevo.</summary>
    public EstadoDelAtajo Poner(Atajo? combinacion)
    {
        Quitar();
        Combinacion = combinacion;
        if (combinacion is not { } c) return Estado = EstadoDelAtajo.SinAtajo;
        if (!c.EsValido) return Estado = EstadoDelAtajo.NoValido;
        // MOD_NOREPEAT: mantener pulsado no repite el aviso (abriría y cerraría el panel sin parar).
        var modificadores = (HOT_KEY_MODIFIERS)c.Modificadores | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        if (PInvoke.RegisterHotKey(ventana, Id, modificadores, (uint)c.Tecla)) return Estado = EstadoDelAtajo.Registrado;
        return Estado = Marshal.GetLastPInvokeError() == ErrorAtajoOcupado ? EstadoDelAtajo.Ocupado : EstadoDelAtajo.NoValido;
    }

    private void Quitar()
    {
        if (Estado == EstadoDelAtajo.Registrado) PInvoke.UnregisterHotKey(ventana, Id);
        Estado = EstadoDelAtajo.SinAtajo;
    }

    public void Dispose() => Quitar();
}
