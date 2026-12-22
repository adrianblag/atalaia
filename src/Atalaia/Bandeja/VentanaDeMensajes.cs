using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Atalaia.Comun;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Power;
using Windows.Win32.System.RemoteDesktop;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.Bandeja;

/// <summary>
/// Cómo está la pantalla de esta sesión (<c>GUID_SESSION_DISPLAY_STATUS</c>). La de la consola no vale: por Escritorio
/// remoto, la del equipo está apagada y la que se mira es otra.
/// </summary>
public enum EstadoDePantalla { Apagada = 0, Encendida = 1, Atenuada = 2 }

/// <summary>Un aviso del icono (<c>NOTIFYICON_VERSION_4</c>): el evento y el punto de anclaje, en píxeles físicos.</summary>
internal readonly record struct AvisoDelIcono(uint Evento, int X, int Y);

/// <summary>
/// La ventana oculta que recibe lo que la bandeja necesita: los avisos del icono, <c>TaskbarCreated</c>,
/// <c>WM_SETTINGCHANGE</c>, los cambios de pantalla y de ppp, el bloqueo de la sesión, la pantalla apagada y el atajo.
/// Es de nivel superior y no de solo mensajes (<c>HWND_MESSAGE</c>), porque esas no reciben las
/// difusiones. Vive en el hilo de la interfaz, con su <see cref="HwndSource"/>.
/// </summary>
internal sealed unsafe class VentanaDeMensajes : IDisposable
{
    /// <summary>El mensaje con el que el icono avisa a esta ventana.</summary>
    public const uint MensajeDelIcono = PInvoke.WM_APP + 0x42;

    /// <summary>El título de la ventana (no se ve; sirve para encontrarla en el diagnóstico).</summary>
    public const string Titulo = Identidad.Nombre + " · bandeja";

    private const int WM_CLOSE = 0x0010;
    private const uint WS_POPUP = 0x80000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080, WS_EX_NOACTIVATE = 0x08000000;
    private const uint NOTIFY_FOR_THIS_SESSION = 0;
    private const uint WTS_CONSOLE_CONNECT = 1, WTS_CONSOLE_DISCONNECT = 2, WTS_REMOTE_CONNECT = 3, WTS_REMOTE_DISCONNECT = 4;

    private readonly HwndSource _fuente;
    private readonly uint _barraCreada;
    private readonly bool _sesionAvisada;
    private HPOWERNOTIFY _avisoDePantalla;
    private bool _soltada;

    /// <param name="avisosDelSistema">
    /// Si se apunta a los avisos de bloqueo de sesión y de pantalla. Las pruebas no: los simulan, para no depender de
    /// cómo esté la pantalla de verdad mientras corren.
    /// </param>
    public VentanaDeMensajes(bool avisosDelSistema = true)
    {
        // Lo difunde el Explorador al (re)crear la barra: hay que volver a poner el icono.
        _barraCreada = PInvoke.RegisterWindowMessage("TaskbarCreated");
        var parametros = new HwndSourceParameters(Titulo)
        {
            WindowStyle = unchecked((int)WS_POPUP), // sin WS_VISIBLE: nunca se enseña
            ExtendedWindowStyle = WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, // fuera de Alt+Tab y sin activarse
            Width = 0,
            Height = 0,
        };
        _fuente = new HwndSource(parametros);
        _fuente.AddHook(Procesar);
        Hwnd = new HWND((void*)_fuente.Handle);

        if (!avisosDelSistema) return;
        _sesionAvisada = PInvoke.WTSRegisterSessionNotification(Hwnd, NOTIFY_FOR_THIS_SESSION);
        if (!_sesionAvisada) Registro.Aviso("Bandeja", $"Sin avisos de bloqueo de sesión (error {Marshal.GetLastPInvokeError()})");
        // WTS solo avisa de cambios: si la app arranca con la sesión ya bloqueada o desconectada, se pregunta aquí.
        SesionAlArrancar = LeerSesion();
        // Al registrarse llega enseguida el estado actual de la pantalla.
        var pantalla = PInvoke.GUID_SESSION_DISPLAY_STATUS;
        _avisoDePantalla = PInvoke.RegisterPowerSettingNotification(new HANDLE(Hwnd.Value), &pantalla, REGISTER_NOTIFICATION_FLAGS.DEVICE_NOTIFY_WINDOW_HANDLE);
        if (_avisoDePantalla.IsNull) Registro.Aviso("Bandeja", $"Sin avisos de pantalla apagada (error {Marshal.GetLastPInvokeError()})");
    }

    public HWND Hwnd { get; }

    /// <summary>Cómo estaba la sesión al crear la ventana, como los avisos que habrían llegado (vacío si está a la vista o no se sabe).</summary>
    public IReadOnlyList<CambioDeSesion> SesionAlArrancar { get; } = [];

    /// <summary>El icono ha avisado (clic, teclado, menú…).</summary>
    public event Action<AvisoDelIcono>? Icono;

    /// <summary><c>TaskbarCreated</c>: el Explorador ha creado la barra (al arrancar, tras reiniciarse o al cambiar de escala).</summary>
    public event Action? BarraCreada;

    /// <summary><c>WM_SETTINGCHANGE</c>, con el área que cambió si viene («ImmersiveColorSet», «TraySettings»…).</summary>
    public event Action<string?>? AjusteCambiado;

    /// <summary><c>WM_DISPLAYCHANGE</c> o <c>WM_DPICHANGED</c>: puede haber cambiado la escala de la barra.</summary>
    public event Action? PantallasCambiadas;

    /// <summary>La sesión se ha bloqueado o desconectado (true) o vuelve a estar a la vista (false).</summary>
    public event Action<CambioDeSesion>? Sesion;

    /// <summary>La pantalla se ha apagado, encendido o atenuado.</summary>
    public event Action<EstadoDePantalla>? Pantalla;

    /// <summary><c>WM_HOTKEY</c>, con el id del atajo.</summary>
    public event Action<int>? Atajo;

    /// <summary>
    /// <c>WM_CLOSE</c>: alguien pide que la app se cierre (por ejemplo, <c>taskkill</c> sin <c>/F</c>). La ventana no se
    /// destruye sola: decide quien escuche.
    /// </summary>
    public event Action? CierrePedido;

    /// <summary>Para las pruebas: entrega un mensaje como si llegara de Windows.</summary>
    internal nint Simular(uint mensaje, nint wParam, nint lParam) =>
        PInvoke.SendMessage(Hwnd, mensaje, new WPARAM((nuint)wParam), new LPARAM(lParam)).Value;

    /// <summary>El id del mensaje TaskbarCreated (registrado por nombre, distinto en cada arranque de Windows).</summary>
    internal uint MensajeBarraCreada => _barraCreada;

    private nint Procesar(nint hwnd, int msg, nint wParam, nint lParam, ref bool atendido)
    {
        var m = (uint)msg;
        if (m == MensajeDelIcono)
        {
            // Versión 4: LOWORD(lParam) es el evento y wParam, el punto de anclaje (GET_X_LPARAM, GET_Y_LPARAM).
            Icono?.Invoke(new AvisoDelIcono((uint)(lParam & 0xFFFF), (short)(wParam & 0xFFFF), (short)((wParam >> 16) & 0xFFFF)));
            atendido = true;
        }
        else if (m == _barraCreada && _barraCreada != 0)
        {
            BarraCreada?.Invoke();
        }
        else
        {
            switch (m)
            {
                case PInvoke.WM_SETTINGCHANGE:
                    AjusteCambiado?.Invoke(lParam == 0 ? null : Marshal.PtrToStringUni(lParam));
                    break;
                case PInvoke.WM_DISPLAYCHANGE:
                    PantallasCambiadas?.Invoke();
                    break;
                case PInvoke.WM_DPICHANGED:
                    // Atendido aquí: la ventana no se ve y no hay que moverla al rectángulo que propone Windows.
                    PantallasCambiadas?.Invoke();
                    atendido = true;
                    break;
                case PInvoke.WM_WTSSESSION_CHANGE:
                    if (CambioDeSesionDe((uint)wParam) is { } cambio) Sesion?.Invoke(cambio);
                    break;
                case PInvoke.WM_POWERBROADCAST when (uint)wParam == PInvoke.PBT_POWERSETTINGCHANGE && lParam != 0:
                    var aviso = (POWERBROADCAST_SETTING*)lParam;
                    // Data es un DWORD justo después del GUID y de DataLength.
                    if (aviso->PowerSetting == PInvoke.GUID_SESSION_DISPLAY_STATUS && aviso->DataLength >= sizeof(uint))
                        Pantalla?.Invoke((EstadoDePantalla)Unsafe.ReadUnaligned<uint>((byte*)aviso + sizeof(Guid) + sizeof(uint)));
                    atendido = true;
                    return 1;
                case PInvoke.WM_HOTKEY:
                    Atajo?.Invoke((int)wParam);
                    atendido = true;
                    break;
                case WM_CLOSE:
                    CierrePedido?.Invoke();
                    atendido = true;
                    break;
            }
        }
        return 0;
    }

    private static CambioDeSesion? CambioDeSesionDe(uint evento) => evento switch
    {
        PInvoke.WTS_SESSION_LOCK => CambioDeSesion.Bloqueada,
        PInvoke.WTS_SESSION_UNLOCK => CambioDeSesion.Desbloqueada,
        WTS_CONSOLE_DISCONNECT or WTS_REMOTE_DISCONNECT => CambioDeSesion.Desconectada,
        WTS_CONSOLE_CONNECT or WTS_REMOTE_CONNECT => CambioDeSesion.Conectada,
        _ => null,
    };

    /// <summary>
    /// Lo que dice <c>WTSINFOEX_LEVEL1</c> de la sesión, como avisos: bloqueada (<c>WTS_SESSIONSTATE_LOCK</c> = 0; el
    /// cambio de valores de Windows 7 no afecta a Windows 11) y desconectada.
    /// </summary>
    internal static IReadOnlyList<CambioDeSesion> SesionDe(WTS_CONNECTSTATE_CLASS conexion, int banderas)
    {
        const int Bloqueada = 0;
        var avisos = new List<CambioDeSesion>(2);
        if (banderas == Bloqueada) avisos.Add(CambioDeSesion.Bloqueada);
        if (conexion == WTS_CONNECTSTATE_CLASS.WTSDisconnected) avisos.Add(CambioDeSesion.Desconectada);
        return avisos;
    }

    private static IReadOnlyList<CambioDeSesion> LeerSesion()
    {
        const uint EstaSesion = 0xFFFFFFFF;   // WTS_CURRENT_SESSION
        PWSTR bufer = default;
        try
        {
            if (!PInvoke.WTSQuerySessionInformation(HANDLE.Null, EstaSesion, WTS_INFO_CLASS.WTSSessionInfoEx, out bufer, out var bytes)
                || bytes < sizeof(WTSINFOEXW))
            {
                Registro.Aviso("Bandeja", $"No se sabe cómo está la sesión al arrancar (error {Marshal.GetLastPInvokeError()})");
                return [];
            }
            var info = (WTSINFOEXW*)bufer.Value;
            if (info->Level != 1) return [];
            var nivel = info->Data.WTSInfoExLevel1;
            return SesionDe(nivel.SessionState, nivel.SessionFlags);
        }
        finally
        {
            if (bufer.Value is not null) PInvoke.WTSFreeMemory(bufer.Value);
        }
    }

    public void Dispose()
    {
        if (_soltada) return;
        _soltada = true;
        if (_sesionAvisada) PInvoke.WTSUnRegisterSessionNotification(Hwnd);
        if (!_avisoDePantalla.IsNull)
        {
            PInvoke.UnregisterPowerSettingNotification(_avisoDePantalla);
            _avisoDePantalla = default;
        }
        _fuente.RemoveHook(Procesar);
        _fuente.Dispose();
    }
}

/// <summary>Lo que cambia de la sesión de Windows: bloqueo (Win+L) y conexión (cambio rápido de usuario, escritorio remoto).</summary>
public enum CambioDeSesion { Bloqueada, Desbloqueada, Desconectada, Conectada }
