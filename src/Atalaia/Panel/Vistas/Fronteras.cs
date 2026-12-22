using System.Windows;
using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Estado;
using Atalaia.Informe;
using Atalaia.Instalacion;
using Atalaia.Panel.Ventana;

namespace Atalaia.Panel.Vistas;

// Lo que las vistas necesitan de las otras áreas (las interfaces que cruzan una frontera las define
// quien las usa). App.Cableado.cs conecta las piezas reales; las pruebas usan dobles.

/// <summary>
/// El anfitrión del panel. Tiene los mismos miembros que <see cref="VentanaDelPanel"/>: basta
/// con añadirle <c>: IAnfitrionDelPanel</c>. Esc es de la ventana: quita la última capa; si no hay, vuelve de la vista
/// abierta (<see cref="AbrirVista"/>), y si tampoco, cierra el panel.
/// </summary>
public interface IAnfitrionDelPanel
{
    /// <summary>
    /// Pone <paramref name="nodo"/> encima de todo el panel (las capas lo cubren entero; lo que no pinta fondo deja
    /// pasar el ratón). Devuelve cómo quitarlo; al quitarlo, el foco vuelve a donde estaba si <paramref name="foco"/>.
    /// </summary>
    Action PonerCapa(UIElement nodo, bool foco = true);

    void CerrarCapas();

    /// <summary>Apunta la vista abierta (Ajustes): Esc o <see cref="Volver"/> llaman a <paramref name="volver"/> y devuelven el foco.</summary>
    void AbrirVista(Action volver);

    /// <summary>Vuelve de la vista abierta. False si no había.</summary>
    bool Volver();

    /// <summary>Alto máximo del panel en DIP: min(<c>panel-alto-max</c>, área de trabajo − 2 × <c>panel-margen</c>).</summary>
    double AltoMaximo { get; }

    event EventHandler? AltoMaximoCambiado;

    /// <summary>El panel se ha mostrado, ya activo: la vista pone el foco inicial.</summary>
    event EventHandler<PanelMostradoEventArgs>? Mostrado;

    /// <summary>El panel se ha ocultado, ya sin capas ni vista abierta.</summary>
    event EventHandler? Ocultado;

    /// <summary>Oculta el panel (después de abrir una app, como los paneles del sistema).</summary>
    void Ocultar();
}

/// <summary>
/// Lo que hace la app con cada clic de las vistas. Cada acción es opcional: sin ella, lo que la lanza no se ofrece.
/// Las conecta App.Cableado.cs con Abrir, Procesos y la bandeja.
/// </summary>
public sealed class AccionesDelPanel
{
    /// <summary>Abrir la app de la cuenta (clic en la tarjeta o en su nombre, «Abrir» del «⋯»).</summary>
    public Action<Cuenta>? AbrirCuenta { get; init; }

    /// <summary>Ir a una sesión de la cuenta. Sin ella, la fila de la sesión abre la cuenta.</summary>
    public Action<Cuenta, Sesion>? AbrirSesion { get; init; }

    /// <summary>Abrir Gemini (el botón de la tarjeta de Antigravity, su «⋯» y el equipo sin cuentas).</summary>
    public Action? AbrirGemini { get; init; }

    /// <summary>Abrir la app en segundo plano: sin ella, el «⋯» no ofrece la entrada.</summary>
    public Action<Cuenta>? AbrirEnSegundoPlano { get; init; }

    /// <summary>
    /// Cerrar del todo la app de una cuenta de Claude, ya confirmado (la vista pregunta antes si hay sesiones a medias). Sin
    /// ella, el «⋯» no ofrece la entrada.
    /// </summary>
    public Action<Cuenta>? CerrarDelTodo { get; init; }

    /// <summary>
    /// Dar permiso para leer el uso de una cuenta, por su id: abre el navegador y espera a que el usuario entre. Si ya se
    /// estaba esperando, se une a esa espera. Sigue aunque el panel se cierre. Sin ella, «Dar permiso» no se ofrece.
    /// </summary>
    public Func<string, Task<InicioDeSesionDeUso>>? IniciarSesionDeUso { get; init; }

    /// <summary>Dejar de esperar al navegador («Cancelar»).</summary>
    public Action<string>? CancelarInicio { get; init; }

    /// <summary>Copiar el enlace para entrar, por si el navegador no se ha abierto. El enlace es secreto: no vuelve aquí.</summary>
    public Func<string, CopiaDeEnlace>? CopiarEnlaceDelInicio { get; init; }

    /// <summary>Mandar el código que da la página, si da uno. False si no puede serlo o ya no se espera.</summary>
    public Func<string, string, bool>? EnviarCodigoDelInicio { get; init; }

    /// <summary>El correo de la cuenta, si se conoce: solo para enseñarlo, nunca al registro.</summary>
    public Func<string, string?>? CorreoDeLaCuenta { get; init; }

    /// <summary>Retirar el permiso para leer el uso de una cuenta, por su id (Ajustes de la cuenta).</summary>
    public Action<string>? CerrarSesionDeUso { get; init; }

    /// <summary>Leer otra vez el uso de una cuenta («Reintentar»).</summary>
    public Action<string>? Releer { get; init; }

    /// <summary>Abrir en el navegador la página de descarga de una app.</summary>
    public Action<AppDeCuenta>? Descargar { get; init; }

    /// <summary>Mirar ahora qué apps y cuentas hay («Volver a buscar»).</summary>
    public Action? VolverABuscar { get; init; }

    /// <summary>
    /// «Algo va mal», con el texto del fallo que se está viendo (vacío, si no se viene de ninguno): la pantalla que ayuda a
    /// arreglarlo o a contarlo. Sin ella, no se ofrece.
    /// </summary>
    public Action<string>? AlgoVaMal { get; init; }

    /// <summary>Lo que hace esa pantalla. Sin ella, el panel no la tiene.</summary>
    public AccionesDelInforme? Informe { get; init; }

    /// <summary>Atalaia se cerró por un fallo, se ha vuelto a abrir y aún no se ha dicho.</summary>
    public Func<bool>? CierreSinContar { get; init; }

    /// <summary>Ya se ha dicho: no se avisa más de ese cierre.</summary>
    public Action? DescartarCierre { get; init; }

    /// <summary>
    /// Cambiar el idioma (Ajustes, «Idioma»): lo guarda y, si cambian los textos, vuelve a abrir Atalaia. Sin ella, Ajustes no
    /// enseña la fila.
    /// </summary>
    public Action<IdiomaElegido>? CambiarIdioma { get; init; }

    /// <summary>
    /// Instalar (<c>true</c>) o quitar el complemento de Antigravity que avisa de sus conversaciones (la fila «Sesiones» de
    /// Ajustes). Devuelve null si ha ido bien o el texto del fallo. Sin ella, Ajustes no enseña la fila.
    /// </summary>
    public Func<bool, Task<string?>>? CambiarComplemento { get; init; }

    /// <summary>Claude Code (o agy) de la cuenta en Terminal: el submenú «Más».</summary>
    public Action<Cuenta>? AbrirTerminal { get; init; }

    /// <summary>
    /// Añadir una cuenta de Claude con ese nombre: la crea y abre Claude con ella. Sin ella, no se ofrece añadir otra (y
    /// tampoco sin Claude instalado).
    /// </summary>
    public Func<string, Task<CuentaAnadida>>? AnadirCuenta { get; init; }

    /// <summary>
    /// Pedir el segundo plano de una cuenta de Claude («Seguir en segundo plano al cerrar»): se escribe en su perfil cuando
    /// su instancia está cerrada. Sin ella, Ajustes no enseña la fila.
    /// </summary>
    public Action<string, bool>? CambiarSegundoPlano { get; init; }

    /// <summary>Si el icono del widget está a la vista (primeros pasos); null si no se sabe. Sin ella, el paso no lo mira.</summary>
    public Func<bool?>? WidgetALaVista { get; init; }

    /// <summary>Dejar el icono del widget a la vista (primeros pasos). Devuelve si se ha podido.</summary>
    public Func<bool>? PonerWidgetALaVista { get; init; }

    /// <summary>Abrir Configuración › Personalización › Barra de tareas (primeros pasos).</summary>
    public Action? AbrirAjustesDeLaBarra { get; init; }

    /// <summary>Abrir Configuración › Aplicaciones › Inicio (si el usuario apagó ahí el arranque).</summary>
    public Action? AbrirAppsDeArranque { get; init; }

    /// <summary>Buscar ahora una versión nueva («Buscar», junto a la versión).</summary>
    public Action? BuscarVersion { get; init; }

    /// <summary>Descargar la versión nueva y reiniciar Atalaia en ella.</summary>
    public Action? Actualizar { get; init; }

    /// <summary>La versión nueva que se puede instalar, o null: con ella, los menús ofrecen «Actualizar».</summary>
    public Func<string?>? VersionNueva { get; init; }

    /// <summary>Abrir el panel (la primera entrada del menú del icono).</summary>
    public Action? AbrirPanel { get; init; }

    /// <summary>Abrir la ventana grande («Expandir» en la cabecera y el menú del icono). Quita el panel.</summary>
    public Action? AbrirVentanaGrande { get; init; }

    /// <summary>Abrir el panel con Ajustes a la vista (menú del icono).</summary>
    public Action? AbrirAjustes { get; init; }

    /// <summary>Cerrar Atalaia (las apps siguen abiertas).</summary>
    public Action? Salir { get; init; }
}

/// <summary>
/// Lo que «Algo va mal» (<see cref="VistaAlgoVaMal"/>) pide a la app. Nada se envía solo: se prepara un informe, la persona lo
/// ve y se abre un borrador.
/// </summary>
public sealed class AccionesDelInforme
{
    /// <summary>Las cuentas de Claude que pueden mirarlo, la que se ofrece primero. Vacía si no hay ninguna o falta Claude Code.</summary>
    public required Func<Task<IReadOnlyList<Cuenta>>> QuienPuedeMirarlo { get; init; }

    /// <summary>Prepara el informe con lo que cuenta la persona.</summary>
    public required Func<string, Task<InformePreparado>> Preparar { get; init; }

    /// <summary>Abre Claude con esa cuenta (su id) en el enlace del informe. Null si se ha abierto; si no, por qué no.</summary>
    public required Func<string, string, Task<string?>> AbrirEnClaude { get; init; }

    /// <summary>El correo, el navegador, el portapapeles y el Explorador.</summary>
    public required SalidasDelInforme Salidas { get; init; }
}

/// <summary>
/// Lo que la vista de Ajustes enseña y no está en ajustes.json: las cuentas descubiertas (de cuentas), si el atajo está
/// ocupado (de la bandeja, al registrarlo) y si Windows anima (de Apariencia, para la nota de «Como Windows»). App.Cableado.cs lo
/// rellena y lo mantiene al día; todo en el hilo de la interfaz.
/// </summary>
public sealed class EntornoDeAjustes
{
    private IReadOnlyList<FichaDeCuenta> _cuentas = [];
    private AppsDelEquipo? _apps;
    private bool _atajoOcupado, _atajoDeVentanaOcupado;
    private bool _animacionesDeWindows = true;
    private bool _arranqueDisponible;
    private bool _iconosDisponibles;
    private bool _apagadoEnWindows, _arranqueBloqueado;
    private SituacionDeActualizacion _actualizacion = new(FaseDeActualizacion.NoAplica);

    /// <summary>
    /// Todas las cuentas descubiertas, también las ocultas (las fichas de la fuente de cuentas), en cualquier orden: manda
    /// el de los ajustes. De cada una se usa el nombre por defecto, la app y la habitación; lo que ha cambiado el usuario
    /// lo lee Ajustes del almacén.
    /// </summary>
    public IReadOnlyList<FichaDeCuenta> Cuentas
    {
        get => _cuentas;
        set { _cuentas = value ?? []; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>
    /// Las apps que hay en el equipo; null si aún no se han mirado. Sin el Claude actual, no se ofrece añadir otra cuenta y
    /// se dice qué falta.
    /// </summary>
    public AppsDelEquipo? Apps
    {
        get => _apps;
        set { if (_apps == value) return; _apps = value; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>Otra app tiene el atajo: Ajustes lo avisa junto a él.</summary>
    public bool AtajoOcupado
    {
        get => _atajoOcupado;
        set { if (_atajoOcupado == value) return; _atajoOcupado = value; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>Lo mismo, con el atajo propio de la ventana grande.</summary>
    public bool AtajoDeVentanaOcupado
    {
        get => _atajoDeVentanaOcupado;
        set { if (_atajoDeVentanaOcupado == value) return; _atajoDeVentanaOcupado = value; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>
    /// Si «Arrancar con Windows» hace algo (la app instalada). Si no, Ajustes no lo enseña y el valor guardado se conserva.
    /// </summary>
    public bool ArrancarConWindowsDisponible
    {
        get => _arranqueDisponible;
        set { if (_arranqueDisponible == value) return; _arranqueDisponible = value; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>La entrada de arranque está, pero el usuario la apagó en Windows: Ajustes lo dice y no la toca.</summary>
    public bool ArranqueApagadoEnWindows
    {
        get => _apagadoEnWindows;
        set { if (_apagadoEnWindows == value) return; _apagadoEnWindows = value; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>
    /// Se ha querido encender «Arrancar con Windows» y una directiva del equipo no lo deja: el ajuste vuelve solo a apagado
    /// y Ajustes dice por qué. Sigue así hasta que se pueda encender.
    /// </summary>
    public bool ArranqueBloqueado
    {
        get => _arranqueBloqueado;
        set { if (_arranqueBloqueado == value) return; _arranqueBloqueado = value; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>En qué están las versiones nuevas (la fila de la versión).</summary>
    public SituacionDeActualizacion Actualizacion
    {
        get => _actualizacion;
        set { if (_actualizacion == value) return; _actualizacion = value; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>
    /// Si «Ocultar los iconos de Claude y Google» hace algo (la bandeja de Windows, no en la demostración). Si no, Ajustes no lo
    /// enseña.
    /// </summary>
    public bool IconosDisponibles
    {
        get => _iconosDisponibles;
        set { if (_iconosDisponibles == value) return; _iconosDisponibles = value; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    /// <summary>Windows tiene las animaciones encendidas (<c>SPI_GETCLIENTAREAANIMATION</c>).</summary>
    public bool AnimacionesDeWindows
    {
        get => _animacionesDeWindows;
        set { if (_animacionesDeWindows == value) return; _animacionesDeWindows = value; Cambio?.Invoke(this, EventArgs.Empty); }
    }

    public event EventHandler? Cambio;
}

/// <summary>Cómo acaba el permiso para leer el uso.</summary>
public enum FinDeInicio { Iniciada, OtraCuenta, Fallo, Cancelado }

/// <summary>Cómo acaba el permiso para leer el uso y, si falla, qué decir.</summary>
public sealed record InicioDeSesionDeUso(FinDeInicio Fin, string? Texto = null);

/// <summary>Qué ha pasado al copiar el enlace para entrar.</summary>
public enum CopiaDeEnlace { Copiado, AunNo, Fallo }

/// <summary>
/// Cómo ha ido añadir una cuenta: sin <paramref name="Fallo"/>, bien. Con <paramref name="Abrir"/>, la cuenta está creada
/// pero Claude no se ha abierto: la función lo intenta otra vez, sin crearla de nuevo.
/// </summary>
public sealed record CuentaAnadida(string? Fallo = null, Func<Task<CuentaAnadida>>? Abrir = null);

/// <summary>Una app que no se ha abierto: qué decir, el detalle (para «Algo va mal») y cómo intentarlo otra vez.</summary>
public sealed record FalloDeApertura(string Texto, string? Detalle, Action Reintentar)
{
    /// <summary>Lo que se le da a «Algo va mal».</summary>
    public string Entero => Detalle is { Length: > 0 } d ? Texto + ": " + d : Texto;
}
