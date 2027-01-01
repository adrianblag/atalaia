using System.Windows;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Comun;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Motor;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Atalaia.Bandeja;

/// <summary>De dónde llega el pedido de abrir o cerrar el panel.</summary>
public enum OrigenDelPedido
{
    /// <summary>Clic en el icono (<c>NIN_SELECT</c>).</summary>
    Raton,

    /// <summary>Intro o Espacio con el foco en el icono (<c>NIN_KEYSELECT</c>; Win+B lleva el foco a la bandeja).</summary>
    Teclado,

    /// <summary>El atajo global (Win+Mayús+I por defecto).</summary>
    Atajo,
}

/// <summary>Abrir o cerrar el panel.</summary>
public sealed class PedidoDePanel(OrigenDelPedido origen) : EventArgs
{
    public OrigenDelPedido Origen { get; } = origen;

    /// <summary>Windows lo da por doble clic. Puede llegar además del aviso de cada clic.</summary>
    public bool DobleClic { get; init; }

    /// <summary>Cuándo se pulsó, en ms desde que arrancó Windows (<see cref="Environment.TickCount"/>).</summary>
    public int Hora { get; init; } = Environment.TickCount;
}

/// <summary>
/// El menú del icono (clic derecho, Mayús+F10 o la tecla de menú): el punto donde se abre, en píxeles físicos de
/// pantalla, y si vino del teclado (entonces el punto es la esquina del icono y el menú debería empezar con la
/// primera opción marcada).
/// </summary>
public sealed class PedidoDeMenu(int x, int y, bool teclado) : EventArgs
{
    public int X { get; } = x;

    public int Y { get; } = y;

    public bool Teclado { get; } = teclado;
}

/// <summary>
/// El icono de la app en la bandeja (ESQUEMA §11): enseña el estado de las cuentas con su animación,
/// su tooltip y su tamaño, y avisa de los clics, del menú y del atajo. Vive en el hilo de la interfaz.
/// </summary>
/// <remarks>
/// <para>Lo que recibe, cada cosa de su dueño: el estado (<see cref="IFuenteDeEstado"/>), los fotogramas
/// (<see cref="IconosDelMotor"/>), el ritmo (<see cref="RelojUnico"/>, con un <see cref="IconoVivo"/>) y el color de la
/// barra (<see cref="IColorDeBarra"/>, de Apariencia). La opción <see cref="Terminado"/> (Ajustes) y
/// <see cref="PanelAbiertoEn"/> (el panel) se ponen cuando cambian.</para>
/// <para>Solo llama a <c>NIM_MODIFY</c> cuando cambia la imagen o el texto. El <see cref="IconoVivo"/> no pide reloj si
/// nada se mueve, sin animaciones, con la sesión bloqueada o con la pantalla apagada. Al soltarse quita el icono
/// (<c>NIM_DELETE</c>).</para>
/// </remarks>
public sealed class IconoDeLaBandeja : IDisposable
{
    private const int IdDelAtajo = 1, IdDelAtajoDeVentana = 2;
    private static readonly TimeSpan ReintentoMaximo = TimeSpan.FromSeconds(30);

    // Windows manda NIN_KEYSELECT dos veces con Intro en algunas versiones: el segundo cerraría lo que abrió el primero.
    private static readonly TimeSpan TeclaRepetida = TimeSpan.FromMilliseconds(300);

    private readonly IFuenteDeEstado _fuente;
    private readonly IconosDelMotor _iconos;
    private readonly IColorDeBarra _barra;
    private readonly IconoVivo _vivo;

    private readonly Func<uint> _pppDeLaBarra;
    private readonly Func<System.Drawing.Point?> _puntero;
    private readonly VentanaDeMensajes _ventana;
    private readonly IAreaDeNotificacion _area;
    private readonly AtajoRegistrado _atajo, _atajoDeVentana;
    private readonly DispatcherTimer _reintento;

    private CacheDeIconos _cache;
    private EstadoIcono _estado;
    private string _texto;
    private bool _terminado = true;
    private DateTimeOffset? _panelAbiertoEn;

    private bool _anadido;
    private int _intentos;
    private nint _mostrado;
    private string? _textoMostrado;
    private bool _bloqueada, _desconectada, _pantallaApagada, _pausadoAntes;
    private long _ultimaTecla = long.MinValue / 2;
    private bool _soltado;

    /// <param name="estado">El estado de la app.</param>
    /// <param name="iconos">Los fotogramas de cada tamaño, barra y estado (el horneado del motor).</param>
    /// <param name="reloj">El reloj único del motor: el del panel.</param>
    /// <param name="barra">El color de la barra (Apariencia).</param>
    public IconoDeLaBandeja(IFuenteDeEstado estado, IconosDelMotor iconos, RelojUnico reloj, IColorDeBarra barra)
        : this(estado, iconos, reloj, barra, area: null, pppDeLaBarra: null, avisosDelSistema: true, puntero: null)
    {
    }

    /// <summary>
    /// Para las pruebas: un área de notificación de mentira, los ppp de la barra y la posición del puntero a voluntad y
    /// sin los avisos de sesión y pantalla del sistema (se simulan).
    /// </summary>
    internal IconoDeLaBandeja(IFuenteDeEstado estado, IconosDelMotor iconos, RelojUnico reloj,
        IColorDeBarra barra, Func<HWND, IAreaDeNotificacion>? area, Func<uint>? pppDeLaBarra, bool avisosDelSistema,
        Func<System.Drawing.Point?>? puntero)
    {
        _fuente = estado ?? throw new ArgumentNullException(nameof(estado));
        _iconos = iconos ?? throw new ArgumentNullException(nameof(iconos));
        ArgumentNullException.ThrowIfNull(reloj);
        _barra = barra ?? throw new ArgumentNullException(nameof(barra));

        _pppDeLaBarra = pppDeLaBarra ?? TamanoDelIcono.PppDeLaBarra;
        // Sin acceso al escritorio (bloqueado), GetCursorPos falla: se trata como teclado.
        _puntero = puntero ?? (() => PInvoke.GetCursorPos(out var p) ? p : null);

        _ventana = new VentanaDeMensajes(avisosDelSistema);
        try
        {
            Guid = GuidDelIcono.DeEsteExe();
            _area = area?.Invoke(_ventana.Hwnd) ?? new AreaDeNotificacion(_ventana.Hwnd, Guid, VentanaDeMensajes.MensajeDelIcono);
            _atajo = new AtajoRegistrado(_ventana.Hwnd, IdDelAtajo);
            _atajoDeVentana = new AtajoRegistrado(_ventana.Hwnd, IdDelAtajoDeVentana);
            _reintento = new DispatcherTimer(DispatcherPriority.Normal) { Interval = EsperaInicialDeReintento };
            _reintento.Tick += AlReintentar;

            _cache = new CacheDeIconos(_iconos, LadoDeAhora());
            _estado = ReglasDeEstado.EstadoDelIcono(_fuente.Instantanea, _terminado, _panelAbiertoEn);
            _texto = TextoDelIcono.Componer(_fuente.Instantanea, _terminado, _panelAbiertoEn);
            // Fuera de la bandeja hasta que el Explorador acepte el icono: no anima lo que no se ve.
            _vivo = new IconoVivo(reloj, AnimacionDeAhora()) { Visible = false };

            _ventana.Icono += AlAvisarElIcono;
            _ventana.BarraCreada += AlCrearseLaBarra;
            _ventana.AjusteCambiado += AlCambiarAjuste;
            _ventana.PantallasCambiadas += AlCambiarPantallas;
            _ventana.Sesion += AlCambiarSesion;
            _ventana.Pantalla += AlCambiarPantalla;
            _ventana.Atajo += AlPulsarAtajo;
            _ventana.CierrePedido += AlPedirCierre;
            _fuente.Cambio += AlCambiarEstado;
            _vivo.Cambio += AlCambiarFotograma;
            _barra.Cambio += AlCambiarBarra;
            _iconos.Cambio += AlCambiarLaMascota;
            foreach (var cambio in _ventana.SesionAlArrancar) AlCambiarSesion(cambio);

            Anadir();
        }
        catch
        {
            _vivo?.Dispose();
            _ventana.Dispose();
            throw;
        }
    }

    /// <summary>Abrir o cerrar el panel: clic, teclado o atajo. En el hilo de la interfaz.</summary>
    public event EventHandler<PedidoDePanel>? PanelPedido;

    /// <summary>El atajo propio de la ventana grande. En el hilo de la interfaz.</summary>
    public event EventHandler? VentanaPedida;

    /// <summary><see cref="Pausado"/> ha cambiado: lo que se mueva en otro sitio también se para. En el hilo de la interfaz.</summary>
    public event EventHandler? PausaCambiada;

    /// <summary>Abrir el menú del icono, con el punto del puntero. En el hilo de la interfaz.</summary>
    public event EventHandler<PedidoDeMenu>? MenuPedido;

    /// <summary>
    /// Windows pide cerrar la app (<c>WM_CLOSE</c> a la ventana de la bandeja: <c>taskkill</c> sin <c>/F</c>, un
    /// instalador). Quien la cree decide; lo normal es <c>Application.Shutdown()</c>.
    /// </summary>
    public event EventHandler? CierrePedido;

    /// <summary>El GUID del icono (sale de la ruta del exe: <see cref="GuidDelIcono"/>).</summary>
    public Guid Guid { get; }

    /// <summary>La ventana de mensajes (para un menú nativo, que necesita dueño, y para simular mensajes en las pruebas).</summary>
    internal VentanaDeMensajes Ventana => _ventana;

    /// <summary>Para las pruebas: el HICON de un fotograma (índice de la animación) de un estado, con la barra y el lado de ahora.</summary>
    internal nint HiconDe(EstadoIcono estado, int fotograma) =>
        _cache.De(_barra.Barra, estado).Hicon(_iconos.Animacion(_cache.Lado, _barra.Barra, estado).Fotogramas[fotograma]);

    /// <summary>Para las pruebas: la animación que enseña el icono.</summary>
    internal IconoVivo Vivo => _vivo;

    /// <summary>El estado que enseña el icono.</summary>
    public EstadoIcono Estado => _estado;

    /// <summary>El tooltip.</summary>
    public string Texto => _texto;

    /// <summary>El lado del HICON en píxeles físicos (<see cref="TamanoDelIcono.Lado"/> a los ppp de la barra).</summary>
    public int Lado => _cache.Lado;

    /// <summary>Si el icono está en la bandeja (false mientras el Explorador no lo acepte: se reintenta).</summary>
    public bool EnLaBandeja => _anadido;

    /// <summary>Si la animación está parada porque nadie la ve (sesión bloqueada o desconectada, o pantalla apagada).</summary>
    public bool Pausado => _bloqueada || _desconectada || _pantallaApagada;

    /// <summary>
    /// Por qué está parada la animación («pantalla apagada», «sesión bloqueada»…); null si no lo está. La pantalla se
    /// apaga sola por inactividad con la sesión aún abierta: al arrancar así, Windows lo avisa enseguida y el registro
    /// debe decir eso, no «sesión bloqueada».
    /// </summary>
    public string? MotivoDePausa
    {
        get
        {
            if (!Pausado) return null;
            List<string> motivos = [];
            if (_bloqueada) motivos.Add("sesión bloqueada");
            if (_desconectada) motivos.Add("sesión desconectada");
            if (_pantallaApagada) motivos.Add("pantalla apagada");
            return string.Join(" y ", motivos);
        }
    }

    /// <summary>
    /// La opción <c>general.terminado</c> de Ajustes: si el icono enseña «terminado» (encendida por defecto).
    /// </summary>
    public bool Terminado
    {
        get => _terminado;
        set
        {
            if (_terminado == value) return;
            _terminado = value;
            AlCambiarEstado(null, _fuente.Instantanea);
        }
    }

    /// <summary>
    /// La última vez que se abrió el panel: lo que terminó antes ya no marca el icono (ESQUEMA §11). Lo pone quien
    /// sepa cuándo se abre el panel; null cuenta todo lo terminado.
    /// </summary>
    public DateTimeOffset? PanelAbiertoEn
    {
        get => _panelAbiertoEn;
        set
        {
            if (_panelAbiertoEn == value) return;
            _panelAbiertoEn = value;
            AlCambiarEstado(null, _fuente.Instantanea);
        }
    }

    /// <summary>La combinación del atajo pedida (null si ninguna).</summary>
    public Atajo? Atajo => _atajo.Combinacion;

    /// <summary>Qué pasó al registrar el atajo: Ajustes avisa si está <see cref="EstadoDelAtajo.Ocupado"/>.</summary>
    public EstadoDelAtajo EstadoDelAtajo => _atajo.Estado;

    /// <summary>La combinación del atajo propio de la ventana grande (null si ninguna).</summary>
    public Atajo? AtajoDeVentana => _atajoDeVentana.Combinacion;

    public EstadoDelAtajo EstadoDelAtajoDeVentana => _atajoDeVentana.Estado;

    /// <summary>Cambia el atajo global (null lo quita) y dice si se ha podido registrar.</summary>
    public EstadoDelAtajo PonerAtajo(Atajo? combinacion) => Registrar(_atajo, combinacion);

    /// <summary>Cambia el atajo propio de la ventana grande (null lo quita) y dice si se ha podido registrar.</summary>
    public EstadoDelAtajo PonerAtajoDeVentana(Atajo? combinacion) => Registrar(_atajoDeVentana, combinacion);

    private EstadoDelAtajo Registrar(AtajoRegistrado atajo, Atajo? combinacion)
    {
        ObjectDisposedException.ThrowIf(_soltado, this);
        var estado = atajo.Poner(combinacion);
        if (combinacion is not null)
        {
            var texto = $"Atajo {combinacion}: " + estado switch
            {
                EstadoDelAtajo.Registrado => "registrado",
                EstadoDelAtajo.Ocupado => "ocupado por otra app",
                _ => "Windows no lo admite",
            };
            if (estado == EstadoDelAtajo.Registrado) Registro.Info("Bandeja", texto);
            else Registro.Aviso("Bandeja", texto);
        }
        return estado;
    }

    /// <summary>
    /// El rectángulo del icono en píxeles físicos de pantalla (<c>Shell_NotifyIconGetRect</c>), para colocar el panel.
    /// Null si no se sabe (el icono no está o Windows no lo da): entonces, la esquina de la barra.
    /// </summary>
    public Int32Rect? RectanguloDelIcono() => _soltado || !_anadido ? null : _area.Rectangulo();

    /// <summary>
    /// Para salidas que no pasan por <see cref="Dispose"/> (una excepción sin capturar): quita el icono desde cualquier
    /// hilo, sin tocar nada más.
    /// </summary>
    public void QuitarYa()
    {
        if (_anadido) _area.Quitar();
    }

    // ───────────── poner el icono ─────────────

    /// <summary>La primera espera entre reintentos de <c>NIM_ADD</c>; se dobla hasta 30 s.</summary>
    internal static TimeSpan EsperaInicialDeReintento { get; set; } = TimeSpan.FromMilliseconds(500);

    private void Anadir()
    {
        var hicon = HiconDeAhora();
        // Si ya hay un icono con este GUID (otro arranque que no lo quitó, o un TaskbarCreated simulado), NIM_ADD
        // falla: se quita y se vuelve a poner.
        var bien = _area.Anadir(hicon, _texto);
        if (!bien)
        {
            _area.Quitar();
            bien = _area.Anadir(hicon, _texto);
        }
        if (!bien)
        {
            // Al arrancar con Windows el Explorador puede no estar listo: espera creciente hasta que acepte o llegue TaskbarCreated.
            _anadido = false;
            var espera = TimeSpan.FromTicks(Math.Min(ReintentoMaximo.Ticks, EsperaInicialDeReintento.Ticks << Math.Min(_intentos, 16)));
            if (_intentos == 0) Registro.Aviso("Bandeja", "El Explorador no acepta el icono todavía: se reintenta");
            _intentos++;
            _reintento.Interval = espera;
            _reintento.Start();
            _vivo.Visible = false;
            return;
        }

        _reintento.Stop();
        Registro.Info("Bandeja", $"Icono en la bandeja: {Lado} px, barra {_barra.Barra.ComoJson()}, "
            + $"{_estado.ComoJson()}" + (_intentos > 0 ? $", tras {_intentos} reintentos" : ""));
        _intentos = 0;
        _anadido = true;
        _mostrado = hicon;
        _textoMostrado = _texto;
        _vivo.Visible = !Pausado;
    }

    private void AlReintentar(object? sender, EventArgs e)
    {
        _reintento.Stop();
        if (_soltado || _anadido) return;
        RevisarTamano();
        Anadir();
    }

    // ───────────── pintar ─────────────

    /// <summary>La animación del estado, la barra y el lado de ahora (el motor la guarda en caché).</summary>
    private AnimacionDeIcono AnimacionDeAhora() => _iconos.Animacion(_cache.Lado, _barra.Barra, _estado);

    private nint HiconDeAhora() => _cache.De(_barra.Barra, _estado).Hicon(_vivo.Actual);

    /// <summary>Manda al Explorador lo que haya cambiado: la imagen, el texto o los dos.</summary>
    private void Pintar()
    {
        if (_soltado || !_anadido) return;
        var hicon = HiconDeAhora();
        nint? icono = hicon != _mostrado ? hicon : null;
        var texto = _texto != _textoMostrado ? _texto : null;
        if (icono is null && texto is null) return;
        if (!_area.Modificar(icono, texto))
        {
            // El Explorador ya no tiene el icono (se reinició y el aviso no llegó): se vuelve a poner.
            Registro.Aviso("Bandeja", "NIM_MODIFY ha fallado: se vuelve a poner el icono");
            _anadido = false;
            Anadir();
            return;
        }
        _mostrado = hicon;
        _textoMostrado = _texto;
    }

    /// <summary>
    /// Pone en el <see cref="IconoVivo"/> la animación de ahora (otro estado, barra o lado) y pinta. Un estado nuevo
    /// empieza su animación desde el principio: la ráfaga de «trabajando» se ve enseguida.
    /// </summary>
    private void CambiarAnimacion()
    {
        _vivo.Animacion = AnimacionDeAhora();
        Pintar();
    }

    private void AlCambiarFotograma(object? sender, EventArgs e) => Pintar();

    // ───────────── lo que cambia ─────────────

    private void AlCambiarEstado(object? sender, Instantanea instantanea)
    {
        if (_soltado) return;
        _estado = ReglasDeEstado.EstadoDelIcono(instantanea, _terminado, _panelAbiertoEn);
        _texto = TextoDelIcono.Componer(instantanea, _terminado, _panelAbiertoEn);
        CambiarAnimacion();
    }

    private void AlCambiarBarra(object? sender, EventArgs e)
    {
        if (!_soltado) CambiarAnimacion();
    }

    // Otra mascota, o con gorro: otros HICON al mismo tamaño.
    private void AlCambiarLaMascota(object? sender, EventArgs e)
    {
        if (!_soltado) RehacerIconos(_cache.Lado);
    }

    private int LadoDeAhora() => TamanoDelIcono.Lado(_pppDeLaBarra());

    /// <summary>Si la escala de la barra cambió, rehace los HICON al tamaño nuevo y cambia el icono.</summary>
    private void RevisarTamano()
    {
        var lado = LadoDeAhora();
        if (lado == _cache.Lado) return;
        Registro.Info("Bandeja", $"Tamaño del icono: {_cache.Lado} → {lado} px");
        RehacerIconos(lado);
    }

    private void RehacerIconos(int lado)
    {
        var vieja = _cache;
        _cache = new CacheDeIconos(_iconos, lado);
        _mostrado = 0; // el icono viejo se suelta: hay que mandar el nuevo sí o sí
        CambiarAnimacion();
        // Primero el icono nuevo y después DestroyIcon de los viejos: la bandeja nunca apunta a uno destruido.
        vieja.Dispose();
    }

    private void AlCrearseLaBarra()
    {
        if (_soltado) return;
        // El Explorador ha arrancado o se ha reiniciado: el icono ya no está. Puede venir con otra escala.
        Registro.Info("Bandeja", "TaskbarCreated: se vuelve a poner el icono");
        _anadido = false;
        _intentos = 0;
        RevisarTamano();
        Anadir();
    }

    // La barra la da Apariencia; aquí solo importa si ha cambiado la escala de la barra (y con ella el lado).
    private void AlCambiarAjuste(string? area)
    {
        if (!_soltado) RevisarTamano();
    }

    private void AlCambiarPantallas()
    {
        if (!_soltado) RevisarTamano();
    }

    private void AlCambiarSesion(CambioDeSesion cambio)
    {
        switch (cambio)
        {
            case CambioDeSesion.Bloqueada: _bloqueada = true; break;
            case CambioDeSesion.Desbloqueada: _bloqueada = false; break;
            case CambioDeSesion.Desconectada: _desconectada = true; break;
            case CambioDeSesion.Conectada: _desconectada = false; break;
        }
        AlCambiarPausa();
    }

    private void AlCambiarPantalla(EstadoDePantalla pantalla)
    {
        // Atenuada aún se ve: solo se para con la pantalla apagada.
        _pantallaApagada = pantalla == EstadoDePantalla.Apagada;
        AlCambiarPausa();
    }

    private void AlCambiarPausa()
    {
        if (_soltado || Pausado == _pausadoAntes) return;
        _pausadoAntes = Pausado;
        Registro.Info("Bandeja", Pausado ? $"Animación parada: {MotivoDePausa}" : "Animación en marcha otra vez");
        // Al volver, el fotograma sale de la hora: la animación sigue donde le toca, sin ponerse al día paso a paso.
        if (_anadido) _vivo.Visible = !Pausado;
        PausaCambiada?.Invoke(this, EventArgs.Empty);
    }

    // ───────────── avisos del icono y del atajo ─────────────

    private void AlAvisarElIcono(AvisoDelIcono aviso)
    {
        if (_soltado) return;
        if (aviso.Evento == PInvoke.NIN_SELECT)
            PanelPedido?.Invoke(this, new PedidoDePanel(OrigenDelPedido.Raton));
        else if (aviso.Evento == PInvoke.WM_LBUTTONDBLCLK)
            PanelPedido?.Invoke(this, new PedidoDePanel(OrigenDelPedido.Raton) { DobleClic = true });
        else if (aviso.Evento == (PInvoke.NIN_SELECT | PInvoke.NINF_KEY))
        {
            var ahora = Environment.TickCount64;
            if (ahora - _ultimaTecla < TeclaRepetida.TotalMilliseconds) return;
            _ultimaTecla = ahora;
            PanelPedido?.Invoke(this, new PedidoDePanel(OrigenDelPedido.Teclado));
        }
        else if (aviso.Evento == PInvoke.WM_CONTEXTMENU)
        {
            // Con el ratón el punto es el del puntero; con el teclado, la esquina del icono, lejos del puntero.
            var teclado = _puntero() is not { } cursor || Math.Abs(cursor.X - aviso.X) > 1 || Math.Abs(cursor.Y - aviso.Y) > 1;
            MenuPedido?.Invoke(this, new PedidoDeMenu(aviso.X, aviso.Y, teclado));
        }
    }

    private void AlPulsarAtajo(int id)
    {
        if (_soltado) return;
        // El aviso del atajo pasa por la cola con su hora. Los del icono llegan directos: valen los de ahora mismo
        if (id == IdDelAtajo) PanelPedido?.Invoke(this, new PedidoDePanel(OrigenDelPedido.Atajo) { Hora = PInvoke.GetMessageTime() });
        else if (id == IdDelAtajoDeVentana) VentanaPedida?.Invoke(this, EventArgs.Empty);
    }

    private void AlPedirCierre()
    {
        if (!_soltado) CierrePedido?.Invoke(this, EventArgs.Empty);
    }

    // ───────────── soltar ─────────────

    /// <summary>Quita el icono (<c>NIM_DELETE</c>), suelta el atajo y destruye los HICON y la ventana.</summary>
    public void Dispose()
    {
        if (_soltado) return;
        _soltado = true;
        _fuente.Cambio -= AlCambiarEstado;
        _vivo.Cambio -= AlCambiarFotograma;
        _barra.Cambio -= AlCambiarBarra;
        _iconos.Cambio -= AlCambiarLaMascota;
        _reintento.Stop();
        _vivo.Dispose();
        // Siempre, aunque no conste como puesto: mejor un NIM_DELETE de más que un icono huérfano.
        _area.Quitar();
        _anadido = false;
        _atajo.Dispose();
        _atajoDeVentana.Dispose();
        _cache.Dispose();
        _ventana.Dispose();
        Registro.Info("Bandeja", "Icono quitado");
    }
}
