using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Instalacion;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// Ajustes, una vista dentro del panel (40-pantallas.js, <c>ajustes()</c>): volver y el título; «Cuentas», una tarjeta
/// plegable por cuenta (nombre, mostrar en el panel y orden) y «Añadir cuenta de Claude…»; «Mascota», la que hace la guardia
/// y el botón de cambiarla (<see cref="VistaMascotas"/>); «General» (animaciones,
/// arrancar con Windows, el atajo y «terminado»); y la versión. Lo que aún no hace nada no se ofrece: «Añadir» sin su
/// acción y «Arrancar con Windows» hasta que <see cref="EntornoDeAjustes.ArrancarConWindowsDisponible"/>.
/// Cada cambio va al almacén, y lo que se ve sale del almacén. El teclado es el de la página (<c>navegar()</c>): ↑/↓
/// entre filas, ←/→ dentro de la fila, Inicio y Fin; Alt+↑/↓ mueve la cuenta. Esc es de la ventana (vuelve), salvo
/// para deshacer un nombre a medio escribir o cancelar la grabación de un atajo.
/// </summary>
public sealed class VistaAjustes : UserControl
{
    private readonly AlmacenDeAjustes _almacen;
    private readonly EntornoDeAjustes _entorno;
    private readonly AccionesDelPanel _acciones;
    private readonly PasosDeCuenta _pasos;
    private readonly Action<FrameworkElement>? _anadirCuenta;
    private readonly Pila _cuentas = new();
    private readonly Dictionary<string, TarjetaDeAjustes> _tarjetas = new(StringComparer.Ordinal);
    private readonly BotonPixel _anadir = Botones.Enlace(T.Ajustes_AnadirCuenta);
    private readonly Fila _filaAnadir;
    // En su lugar, si el Claude que hay (o que falta) no deja añadir cuentas: qué le pasa y de dónde bajarlo.
    private readonly BotonPixel _descargar = Botones.Primario(T.Cuenta_Descargar);
    private readonly TextBlock _faltaClaude = Recursos.Texto("", color: "texto-suave", recortar: false);
    private readonly Fila _filaClaude;
    private readonly VistaMascotas? _mascotas;
    private readonly RetratoDeMascota _retrato = new(VistaMascotas.Entera.Caja, VistaMascotas.Entera.Centro);
    private readonly TextBlock _nombreDeMascota = Recursos.Texto("", "nombre");
    private readonly BotonPixel _cambiarMascota = Botones.DeCaja(T.Ajustes_Cambiar);
    private readonly Segmentos _animaciones = new([T.Ajustes_Siempre, T.Ajustes_ComoWindows, T.Ajustes_Nunca]);
    private readonly NotaDeAjuste _notaAnimaciones = new();
    private readonly Interruptor _arranque = new();
    private readonly Fila _filaArranque;
    private readonly NotaDeAjuste _notaArranque = new(alerta: true);
    private readonly BotonPixel _abrirArranque = Botones.Enlace(T.Ajustes_AbrirArranque);
    private readonly Fila _filaAbrirArranque;
    private readonly TextBlock _version = Recursos.Texto("", "texto", "texto-suave");
    private readonly BotonPixel _buscar = Botones.Enlace(T.Ajustes_Buscar);
    private readonly BotonPixel _actualizar = Botones.Primario(T.Ajustes_Actualizar);
    private readonly NotaDeAjuste _notaVersion = new();
    private readonly FilaDeAtajo _atajo, _atajoDeVentana;
    private readonly Segmentos _queAbre = new([T.Ajustes_ElPanel, T.Ajustes_LosDos, T.Ajustes_LaVentana]);
    private readonly NotaDeAjuste _notaQueAbre = new();
    private readonly Interruptor _temporada = new();
    private readonly Interruptor _terminado = new();
    private readonly Interruptor _iconos = new();
    private readonly Fila _filaIconos;
    // Los idiomas, siempre en el suyo: se tienen que poder encontrar desde el que no se entiende.
    private readonly Segmentos _idioma = new([T.Ajustes_ComoWindows, T.Ajustes_Espanol, T.Ajustes_Ingles]);
    private readonly Fila _filaIdioma;
    private readonly BotonPixel _mal = Botones.DeCaja(T.Ajustes_ContarUnProblema);
    private readonly Fila _filaMal;
    private readonly NotaDeAjuste _notaIconos = new() { Texto = T.Ajustes_NotaIconos };
    private readonly BotonPixel _primeros = Botones.Enlace(T.Ajustes_PrimerosPasos);
    private readonly Fila _filaPrimeros;
    private string? _abierta;
    private FilaDeAtajo? _grabando;
    private bool _repetido;

    /// <param name="pasos">Quién hace lo que pide el botón de lo que le falta a una cuenta (sin ella, solo lo que hay en las acciones).</param>
    /// <param name="anadirCuenta">Abre «Añadir otra cuenta de Claude» bajo el botón dado.</param>
    /// <param name="verPrimerosPasos">Enseña los primeros pasos (sin ella, «Ver los primeros pasos» no se ofrece).</param>
    /// <param name="mascotas">La pantalla de las mascotas, y <paramref name="verMascotas"/>, quién la abre (sin ellas, no hay «Mascota»).</param>
    public VistaAjustes(AlmacenDeAjustes almacen, EntornoDeAjustes entorno, AccionesDelPanel acciones, Action volver,
        PasosDeCuenta? pasos = null, Action<FrameworkElement>? anadirCuenta = null, Action? verPrimerosPasos = null,
        VistaMascotas? mascotas = null, Action? verMascotas = null)
    {
        _almacen = almacen;
        _entorno = entorno;
        _acciones = acciones;
        _pasos = pasos ?? new PasosDeCuenta(acciones);
        _anadirCuenta = anadirCuenta;
        Focusable = false;
        AutomationProperties.SetName(this, T.Ajustes_Titulo);
        // Las flechas son de navegar(): sin el salto direccional de WPF.
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.None);

        // Cabecera: volver («‹», la flecha en espejo) y el título.
        Atras = Botones.Icono(new GlifoPixel("flecha") { Espejo = true }, T.Ajustes_Volver);
        AutomationProperties.SetName(Atras, T.Ajustes_VolverALasCuentas);
        Atras.Click += (_, _) => volver();
        var cabecera = new Fila { Children = { Atras, Recursos.Texto(T.Ajustes_Titulo, "nombre") } };
        cabecera.ConMedida(Fila.HuecoProperty, "espaciado-2").ConMedida(MinHeightProperty, "boton-icono").Margen(null, null, null, "espaciado-1");

        // Cuentas.
        _cuentas.ConMedida(Pila.HuecoProperty, "tarjeta-hueco");
        _anadir.Click += (_, _) => _anadirCuenta?.Invoke(_anadir);
        _filaAnadir = new Fila { Children = { _anadir } };
        _filaAnadir.ConMedida(MinHeightProperty, "menu-fila");
        _descargar.Click += (_, _) => _pasos.Hacer(AccionDeCuenta.DescargarClaude, _descargar);
        AutomationProperties.SetName(_descargar, T.Equipo_DescargarClaude);
        _faltaClaude.TextWrapping = TextWrapping.Wrap;
        Fila.SetCrecer(_faltaClaude, true);
        Fila.SetEncoger(_faltaClaude, true);
        _filaClaude = new Fila { Children = { new GlifoPixel("claude"), _faltaClaude, _descargar } };
        _filaClaude.ConMedida(Fila.HuecoProperty, "nombre-hueco").ConMedida(MinHeightProperty, "menu-fila").Margen("espaciado-4", null, "espaciado-2");

        // Mascota: la cara, el nombre y el botón de cambiarla.
        _mascotas = mascotas;
        Fila.SetCrecer(_nombreDeMascota, true);
        Fila.SetEncoger(_nombreDeMascota, true);
        AutomationProperties.SetName(_cambiarMascota, T.Mascota_Cambiar);
        AutomationProperties.SetHelpText(_cambiarMascota, T.Mascota_Nota);
        _cambiarMascota.Click += (_, _) => verMascotas?.Invoke();
        var filaMascota = new Fila { Children = { _retrato, _nombreDeMascota, _cambiarMascota } };
        filaMascota.ConMedida(Fila.HuecoProperty, "espaciado-4");
        var notaMascota = new NotaDeAjuste { Texto = T.Mascota_Nota };
        notaMascota.Margen(null, "espaciado-4", null, "espaciado-3");
        var mascota = Seccion(T.Mascota_Titulo, Tarjeta(Cuerpo(conRaya: false, filaMascota, notaMascota)).Raiz);
        mascota.Visibility = mascotas is null ? Visibility.Collapsed : Visibility.Visible;

        // General.
        AutomationProperties.SetName(_animaciones, T.Ajustes_Animaciones);
        _animaciones.Cambiado += (_, i) => CambiarGeneral(g => g with { Animaciones = i switch { 0 => ModoAnimaciones.Siempre, 1 => ModoAnimaciones.ComoWindows, _ => ModoAnimaciones.Nunca } });
        AutomationProperties.SetName(_arranque, T.Ajustes_Arrancar);
        _arranque.Cambiado += (_, v) => CambiarGeneral(g => g with { ArrancarConWindows = v });
        _filaArranque = FilaDeAjuste(T.Ajustes_Arrancar, _arranque);
        _abrirArranque.Click += (_, _) => _acciones.AbrirAppsDeArranque?.Invoke();
        _filaAbrirArranque = new Fila { Children = { _abrirArranque } };
        // El texto de estos dos enlaces, a la altura del de las filas: se quita su relleno.
        _abrirArranque.Margen("espaciado-2", negativo: true);
        _primeros.Margen("espaciado-2", negativo: true);
        _filaAbrirArranque.Margen(null, null, null, "espaciado-3");
        _atajo = new FilaDeAtajo(T.Ajustes_Atajo, quitable: false);
        _atajoDeVentana = new FilaDeAtajo(T.Ajustes_AtajoVentana, quitable: true);
        foreach (var a in (FilaDeAtajo[])[_atajo, _atajoDeVentana])
        {
            a.Cambiar.Click += (_, _) => Grabar(a);
            a.Cancelar.Click += (_, _) => Grabar(null);
        }
        _atajoDeVentana.Quitar.Click += (_, _) =>
        {
            CambiarGeneral(g => g with { AtajoDeVentana = null });
            Dispatcher.BeginInvoke(() => Navegacion.Enfocar(_atajoDeVentana.Cambiar, EntradaReciente.EsTeclado), DispatcherPriority.Input);
        };
        AutomationProperties.SetName(_queAbre, T.Ajustes_QueAbreElAtajo);
        _queAbre.Cambiado += (_, i) => CambiarGeneral(g => g with { QueAbre = (QueAbre)i });
        AutomationProperties.SetName(_temporada, T.Ajustes_Temporada);
        _temporada.Cambiado += (_, v) => CambiarGeneral(g => g with { Temporada = v });
        AutomationProperties.SetName(_terminado, T.Ajustes_MarcarTerminado);
        _terminado.Cambiado += (_, v) => CambiarGeneral(g => g with { Terminado = v });
        var notaTerminado = new NotaDeAjuste { Texto = T.Ajustes_NotaTerminado };
        AutomationProperties.SetHelpText(_terminado, notaTerminado.Texto);
        AutomationProperties.SetName(_iconos, T.Ajustes_OcultarIconos);
        AutomationProperties.SetHelpText(_iconos, _notaIconos.Texto);
        _iconos.Cambiado += (_, v) => CambiarGeneral(g => g with { OcultarIconos = v });
        _filaIconos = FilaDeAjuste(T.Ajustes_OcultarIconos, _iconos);
        var notaIdioma = new NotaDeAjuste { Texto = T.Ajustes_NotaIdioma };
        AutomationProperties.SetName(_idioma, T.Ajustes_Idioma);
        AutomationProperties.SetHelpText(_idioma, notaIdioma.Texto);
        _idioma.Cambiado += (_, i) => _acciones.CambiarIdioma?.Invoke((IdiomaElegido)i);
        _filaIdioma = FilaDeAjuste(T.Ajustes_Idioma, _idioma);
        _filaIdioma.Visibility = notaIdioma.Visibility = acciones.CambiarIdioma is null ? Visibility.Collapsed : Visibility.Visible;
        var general = Tarjeta(Cuerpo(conRaya: false,
            _filaIdioma, notaIdioma,
            FilaDeAjuste(T.Ajustes_Animaciones, _animaciones), _notaAnimaciones, _filaArranque, _notaArranque, _filaAbrirArranque,
            _filaIconos, _notaIconos,
            FilaDeAjuste(T.Ajustes_MarcarTerminado, _terminado), notaTerminado)).Raiz;

        // Con qué se abre, y la ventana grande.
        var conVentana = acciones.AbrirVentanaGrande is not null;
        var abrir = Tarjeta(conVentana
            ? Cuerpo(conRaya: false, _atajo.Raiz, _atajo.Nota, FilaDeAjuste(T.Ajustes_QueAbre, _queAbre), _notaQueAbre, _atajoDeVentana.Raiz, _atajoDeVentana.Nota)
            : Cuerpo(conRaya: false, _atajo.Raiz, _atajo.Nota)).Raiz;
        var notaTemporada = new NotaDeAjuste { Texto = T.Ajustes_NotaTemporada };
        AutomationProperties.SetHelpText(_temporada, notaTemporada.Texto);
        var ventana = Seccion(T.Ajustes_VentanaGrande, Tarjeta(Cuerpo(conRaya: false, FilaDeAjuste(T.Ajustes_Temporada, _temporada), notaTemporada)).Raiz);
        ventana.Visibility = conVentana ? Visibility.Visible : Visibility.Collapsed;

        // La versión, en qué están las actualizaciones y su botón (40-pantallas.js, version()).
        Fila.SetCrecer(_version, true);
        Fila.SetEncoger(_version, true);
        AutomationProperties.SetLiveSetting(_version, AutomationLiveSetting.Polite);
        _buscar.Click += (_, _) => _acciones.BuscarVersion?.Invoke();
        _actualizar.Click += (_, _) => _acciones.Actualizar?.Invoke();
        AutomationProperties.SetName(_buscar, T.Ajustes_BuscarVersion);
        var version = new Fila { Children = { _version, _buscar, _actualizar } };
        version.ConMedida(Fila.HuecoProperty, "espaciado-4").ConMedida(MinHeightProperty, "menu-fila").Margen("px:tarjeta-marco+espaciado-4", "espaciado-4", "px:tarjeta-marco+espaciado-4");
        var cajaDeNota = new Border { Child = _notaVersion };
        cajaDeNota.Margen("px:tarjeta-marco+espaciado-4", null, "px:tarjeta-marco+espaciado-4");
        AutomationProperties.SetHelpText(_mal, T.Ajustes_AlgoVaMal);
        _mal.Click += (_, _) => _acciones.AlgoVaMal?.Invoke("");
        _filaMal = FilaDeAjuste(T.Ajustes_AlgoVaMal, _mal);
        _filaMal.Margen("px:tarjeta-marco+espaciado-4", null, "px:tarjeta-marco+espaciado-4");
        _filaMal.Visibility = acciones.AlgoVaMal is null ? Visibility.Collapsed : Visibility.Visible;
        _primeros.Click += (_, _) => verPrimerosPasos?.Invoke();
        _filaPrimeros = new Fila { Children = { _primeros } };
        _filaPrimeros.ConMedida(MinHeightProperty, "menu-fila").Margen("px:tarjeta-marco+espaciado-4", null, "px:tarjeta-marco+espaciado-4");
        _filaPrimeros.Visibility = verPrimerosPasos is null ? Visibility.Collapsed : Visibility.Visible;

        Content = new Pila { Children = { cabecera, Seccion(T.Ajustes_Cuentas, _cuentas, _filaAnadir, _filaClaude), mascota, Seccion(T.Ajustes_General, general), Seccion(T.Ajustes_AbrirAtalaia, abrir), ventana, version, cajaDeNota, _filaMal, _filaPrimeros } };
        PreviewKeyDown += AlPulsarTecla;
        _almacen.Cambio += (_, _) => Pedir();
        _entorno.Cambio += (_, _) => Pedir();
        Refrescar();
    }

    /// <summary>El botón de volver (el foco va a él al abrir Ajustes sin cuenta).</summary>
    public BotonPixel Atras { get; }

    /// <summary>
    /// Empieza o acaba la grabación de un atajo nuevo. Mientras dura, la bandeja debería soltar el atajo registrado
    /// para que la combinación llegue aquí (si no, abre y cierra el panel).
    /// </summary>
    public event EventHandler<bool>? GrabandoCambiado;

    /// <summary>La versión de la app («0.1.0»).</summary>
    public static string Version =>
        typeof(VistaAjustes).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "0.1.0";

    /// <summary>Lo que dice la fila de la versión, para las pruebas.</summary>
    internal string TextoDeVersion => _version.Text;

    /// <summary>Si se está grabando un atajo nuevo.</summary>
    public bool Grabando => _grabando is not null;

    /// <summary>Las cuentas a la vista, en orden (su id y si está desplegada).</summary>
    internal IEnumerable<(string Id, bool Abierta)> Cuentas => Ordenadas.Select(t => (t.Id, t.Abierta));

    private IEnumerable<TarjetaDeAjustes> Ordenadas =>
        _cuentas.Children.OfType<Repisa>().Select(r => r.Tag).OfType<TarjetaDeAjustes>();

    /// <summary>Se abre la vista: con la cuenta dada desplegada (y el foco en ella) o con el foco en volver.</summary>
    public void Mostrar(string? cuenta)
    {
        Grabar(null, enfocar: false);
        _abierta = cuenta;
        Refrescar();
        Dispatcher.BeginInvoke(() =>
        {
            if (cuenta is not null && _tarjetas.TryGetValue(cuenta, out var t))
            {
                Navegacion.Enfocar(t.Cabecera, EntradaReciente.EsTeclado);
                Asomar(t);
            }
            else Navegacion.Enfocar(Atras, EntradaReciente.EsTeclado);
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Vuelve de los primeros pasos: el foco, en «Ver los primeros pasos».</summary>
    internal void MostrarPrimeros()
    {
        Refrescar();
        Dispatcher.BeginInvoke(() => Navegacion.Enfocar(_primeros, EntradaReciente.EsTeclado), DispatcherPriority.Loaded);
    }

    /// <summary>Vuelve de las mascotas: el foco, en «Cambiar».</summary>
    internal void MostrarMascota()
    {
        Refrescar();
        Dispatcher.BeginInvoke(() => Navegacion.Enfocar(_cambiarMascota, EntradaReciente.EsTeclado), DispatcherPriority.Loaded);
    }

    /// <summary>Vuelve de «Algo va mal»: el foco, en «Contar un problema».</summary>
    internal void MostrarAlgoVaMal() => Dispatcher.BeginInvoke(() => Navegacion.Enfocar(_mal, EntradaReciente.EsTeclado), DispatcherPriority.Loaded);

    /// <summary>La app se ha vuelto a abrir en otro idioma: se sigue donde se ha cambiado.</summary>
    internal void MostrarIdioma() => Dispatcher.BeginInvoke(() =>
    {
        if (_idioma.BotonElegido is { } elegido) Navegacion.Enfocar(elegido, true);
    }, DispatcherPriority.Loaded);

    /// <summary>Se cierra la vista: deja de grabar y la próxima vez abre plegada.</summary>
    public void AlCerrar()
    {
        Grabar(null, enfocar: false);
        _abierta = null;
    }

    /// <summary>Las cuentas en el orden de Ajustes: el de los ajustes y detrás las que aún no tienen, en el de descubrimiento.</summary>
    internal static List<FichaDeCuenta> Ordenar(IReadOnlyList<FichaDeCuenta> cuentas, AjustesApp ajustes)
    {
        var posicion = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < ajustes.PorCuenta.Length; i++) posicion.TryAdd(ajustes.PorCuenta[i].Id, i);
        return [.. cuentas.Select((c, i) => (c, Orden: posicion.TryGetValue(c.Id, out var p) ? p : ajustes.PorCuenta.Length + i)).OrderBy(x => x.Orden).Select(x => x.c)];
    }

    private void Pedir()
    {
        if (Dispatcher.CheckAccess()) Refrescar();
        else Dispatcher.BeginInvoke(Refrescar);
    }

    /// <summary>Pone lo que dicen el almacén y el entorno, sin rehacer los controles (no se pierde lo que se escribe).</summary>
    internal void Refrescar()
    {
        var ajustes = _almacen.Actuales;
        var orden = Ordenar(_entorno.Cuentas, ajustes);
        var vistas = new List<UIElement>(orden.Count);
        for (var i = 0; i < orden.Count; i++)
        {
            var d = orden[i];
            if (!_tarjetas.TryGetValue(d.Id, out var t)) _tarjetas[d.Id] = t = NuevaTarjeta(d.Id);
            t.Poner(d, ajustes.De(d.Id), i, orden.Count, _abierta == d.Id, _pasos, _acciones.CerrarSesionDeUso is not null, _acciones.CambiarComplemento is not null, _acciones.CambiarSegundoPlano is not null, _entorno.ArrancarConWindowsDisponible);
            vistas.Add(t.Raiz);
        }
        foreach (var id in _tarjetas.Keys.Where(id => !orden.Any(c => c.Id == id)).ToList()) _tarjetas.Remove(id);
        if (!vistas.SequenceEqual(_cuentas.Children.Cast<UIElement>()))
        {
            // Al mover una cuenta, su tarjeta sale y vuelve a entrar: el foco vuelve a donde estaba.
            var foco = Keyboard.FocusedElement as UIElement;
            var dentro = foco is not null && _cuentas.IsAncestorOf(foco);
            _cuentas.Children.Clear();
            foreach (var v in vistas) _cuentas.Children.Add(v);
            if (dentro && foco is not null && _cuentas.IsAncestorOf(foco) && !foco.Focus())
                Dispatcher.BeginInvoke(() => foco.Focus(), DispatcherPriority.Input);
        }
        // Sin el Claude actual, otra cuenta suya no se podría abrir: en su lugar, cómo conseguirlo.
        var falta = PreparacionDeCuenta.DeClaude(_entorno.Apps);
        _filaAnadir.Visibility = falta is null && _acciones.AnadirCuenta is not null && _anadirCuenta is not null ? Visibility.Visible : Visibility.Collapsed;
        _filaClaude.Visibility = falta is not null && _pasos.Puede(falta.Accion) ? Visibility.Visible : Visibility.Collapsed;
        _faltaClaude.Text = falta?.Paso == PasoDeCuenta.NoInstalada ? "Claude: " + falta.Texto : falta?.Texto ?? "";
        AutomationProperties.SetHelpText(_descargar, falta?.Motivo ?? "");
        _filaClaude.ToolTip = falta?.Motivo is { Length: > 0 } motivo ? motivo : null;

        if (_mascotas is not null)
        {
            var (quien, gorro, nombre) = _mascotas.Puesta;
            _retrato.Poner(quien, gorro);
            _nombreDeMascota.Text = nombre;
        }
        var g = ajustes.General;
        _animaciones.Elegido = g.Animaciones switch { ModoAnimaciones.Siempre => 0, ModoAnimaciones.ComoWindows => 1, _ => 2 };
        _notaAnimaciones.Texto = g.Animaciones == ModoAnimaciones.ComoWindows
            ? _entorno.AnimacionesDeWindows ? T.Ajustes_SeMoveran : T.Ajustes_NoSeMovera
            : T.Ajustes_SinMovimiento;
        _notaAnimaciones.Visibility = g.Animaciones == ModoAnimaciones.Siempre ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetHelpText(_animaciones, _notaAnimaciones.Visibility == Visibility.Visible ? _notaAnimaciones.Texto : "");
        _filaArranque.Visibility = _entorno.ArrancarConWindowsDisponible ? Visibility.Visible : Visibility.Collapsed;
        _arranque.Activo = g.ArrancarConWindows;
        static Visibility Si(bool v) => v ? Visibility.Visible : Visibility.Collapsed;
        var apagado = _entorno.ArrancarConWindowsDisponible && g.ArrancarConWindows && _entorno.ArranqueApagadoEnWindows;
        var bloqueado = _entorno.ArrancarConWindowsDisponible && !g.ArrancarConWindows && _entorno.ArranqueBloqueado;
        _notaArranque.Texto = bloqueado ? T.Ajustes_ArranqueBloqueado : T.Ajustes_ArranqueApagado;
        _notaArranque.Visibility = Si(apagado || bloqueado);
        _filaAbrirArranque.Visibility = Si(apagado && _acciones.AbrirAppsDeArranque is not null);
        AutomationProperties.SetHelpText(_arranque, apagado || bloqueado ? _notaArranque.Texto : "");
        PonerVersion();
        _terminado.Activo = g.Terminado;
        _filaIconos.Visibility = _notaIconos.Visibility = _entorno.IconosDisponibles ? Visibility.Visible : Visibility.Collapsed;
        _iconos.Activo = g.OcultarIconos;
        _idioma.Elegido = (int)g.Idioma;
        PonerAtajos();
        _queAbre.Elegido = (int)g.QueAbre;
        _notaQueAbre.Texto = g.QueAbre switch
        {
            QueAbre.Panel => T.Ajustes_NotaQueAbrePanel,
            QueAbre.LosDos => T.Ajustes_NotaQueAbreLosDos,
            _ => T.Ajustes_NotaQueAbreVentana,
        };
        AutomationProperties.SetHelpText(_queAbre, _notaQueAbre.Texto);
        _temporada.Activo = g.Temporada;
    }

    private void PonerVersion()
    {
        var s = _entorno.Actualizacion;
        _version.Text = Idiomas.Con(s.Fase switch
        {
            FaseDeActualizacion.Buscando => T.Ajustes_VersionBuscando,
            FaseDeActualizacion.AlDia => T.Ajustes_VersionAlDia,
            FaseDeActualizacion.Nueva => T.Ajustes_VersionNueva,
            FaseDeActualizacion.Descargando => T.Ajustes_VersionDescargando,
            FaseDeActualizacion.Fallo => s.Nueva is null ? T.Ajustes_VersionNoBuscada : T.Ajustes_VersionNoActualizada,
            _ => T.Ajustes_Version,
        }, Version, s.Nueva, s.Progreso);
        var puede = _acciones.BuscarVersion is not null;
        var busca = s.Fase is FaseDeActualizacion.SinMirar or FaseDeActualizacion.AlDia or FaseDeActualizacion.Fallo && s.Nueva is null;
        var actualiza = s.Fase is FaseDeActualizacion.Nueva or FaseDeActualizacion.Fallo && s.Nueva is not null;
        _buscar.Visibility = puede && busca ? Visibility.Visible : Visibility.Collapsed;
        _actualizar.Visibility = actualiza && _acciones.Actualizar is not null ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(_actualizar, Idiomas.Con(T.Ajustes_ActualizarA, s.Nueva));
        _notaVersion.Texto = s.Fase switch
        {
            FaseDeActualizacion.Descargando => T.Ajustes_NotaDescargando,
            _ => "",
        };
        _notaVersion.Visibility = _notaVersion.Texto.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PonerAtajos()
    {
        var g = _almacen.Actuales.General;
        _atajo.Poner(g.Atajo, _grabando == _atajo, _entorno.AtajoOcupado, _repetido ? T.Ajustes_AtajoDeLaVentana : null);
        _atajoDeVentana.Poner(g.AtajoDeVentana, _grabando == _atajoDeVentana, _entorno.AtajoDeVentanaOcupado, _repetido ? T.Ajustes_AtajoDelOtro : null);
    }

    private void CambiarGeneral(Func<AjustesGenerales, AjustesGenerales> cambio) =>
        _almacen.Cambiar(a => a with { General = cambio(a.General) });

    // ───── Cuentas ─────

    private TarjetaDeAjustes NuevaTarjeta(string id)
    {
        var t = new TarjetaDeAjustes(id);
        t.Cabecera.Click += (_, _) =>
        {
            _abierta = t.Abierta ? null : t.Id;
            var abre = _abierta is not null;
            Refrescar();
            if (abre) Asomar(t);
        };
        t.Campo.LostKeyboardFocus += (_, _) => AplicarNombre(t);
        t.Mostrar.Cambiado += (_, v) => _almacen.Cambiar(a => ConTodas(a).ConOculta(t.Id, !v));
        t.SegundoPlano.Cambiado += (_, v) => _acciones.CambiarSegundoPlano?.Invoke(t.Id, v);
        t.ConWindows.Cambiado += (_, v) => _almacen.Cambiar(a => ConTodas(a).ConWindows(t.Id, v));
        t.Subir.Click += (_, _) => Mover(t, -1, t.Subir);
        t.Bajar.Click += (_, _) => Mover(t, 1, t.Bajar);
        t.CerrarSesion.Click += (_, _) =>
        {
            // El foco va a lo que la sustituye («Dar permiso») cuando llegue el cambio.
            _acciones.CerrarSesionDeUso?.Invoke(t.Id);
            t.EnfocarUsoAlCambiar = true;
        };
        t.InstalarComplemento.Click += (_, _) => CambiarComplemento(t, instalar: true);
        t.QuitarComplemento.Click += (_, _) => CambiarComplemento(t, instalar: false);
        return t;
    }

    // Instala o quita el complemento de Antigravity: el botón se apaga mientras tanto, el foco pasa al que lo sustituye
    // cuando llegue el cambio y, si falla, la nota de la fila lo dice.
    private async void CambiarComplemento(TarjetaDeAjustes t, bool instalar)
    {
        if (_acciones.CambiarComplemento is not { } cambiar) return;
        t.CambiandoComplemento(true);
        string? fallo;
        try
        {
            fallo = await cambiar(instalar);
        }
        catch (Exception ex)
        {
            fallo = Idiomas.Con(instalar ? T.Ajustes_FalloInstalar : T.Ajustes_FalloQuitar, ex.GetType().Name);
        }
        t.CambiandoComplemento(false, fallo);
    }

    // Las cuentas sin ajustes los reciben en el orden en que se ven: así, cambiar una no la lleva delante de las otras.
    private AjustesApp ConTodas(AjustesApp a) => a.Incluir(Ordenadas.Select(t => new AjustesDeCuenta(t.Id)));

    private void AplicarNombre(TarjetaDeAjustes t)
    {
        var nuevo = AjustesDeCuenta.NormalizarNombre(t.Campo.Text);
        if (nuevo is null || nuevo == t.NombreActual)
        {
            t.Campo.Text = t.NombreActual;
            return;
        }
        // El de por defecto se guarda como «ninguno»: si cuentas lo cambia, se sigue viendo el suyo.
        _almacen.Cambiar(a => ConTodas(a).ConNombre(t.Id, nuevo == t.NombrePorDefecto ? null : nuevo));
    }

    /// <summary>
    /// Sube o baja una cuenta. El foco se queda en el botón pulsado o, si la cuenta llega al extremo y ese botón se
    /// desactiva, pasa al otro (como en la página).
    /// </summary>
    private void Mover(TarjetaDeAjustes t, int desplazamiento, Control origen)
    {
        var ids = Ordenadas.Select(x => x.Id).ToList();
        var destino = Math.Clamp(ids.IndexOf(t.Id) + desplazamiento, 0, ids.Count - 1);
        Control foco = ReferenceEquals(origen, t.Subir) && destino == 0 ? t.Bajar
            : ReferenceEquals(origen, t.Bajar) && destino == ids.Count - 1 ? t.Subir : origen;
        _almacen.Cambiar(a => a.Mover(t.Id, desplazamiento, ids));
        Dispatcher.BeginInvoke(() => Navegacion.Enfocar(foco, true), DispatcherPriority.Input);
    }

    // Que la tarjeta recién desplegada se vea entera (asomar() de la página: lo justo, más 4).
    private void Asomar(TarjetaDeAjustes t) =>
        Dispatcher.BeginInvoke(() => t.Raiz.BringIntoView(new Rect(0, 0, t.Raiz.ActualWidth, t.Raiz.ActualHeight + 4)), DispatcherPriority.Loaded);

    // ───── Atajo ─────

    /// <summary>Empieza a grabar el atajo que abre el panel, a la vista: «Elegir otro» de los primeros pasos.</summary>
    internal void GrabarAtajo() => Dispatcher.BeginInvoke(() =>
    {
        if (!IsVisible) return;
        Grabar(_atajo);
        _atajo.Mandos[0].BringIntoView();
    }, DispatcherPriority.Loaded);

    // Empieza a grabar el atajo de esa fila; null, deja de grabar
    private void Grabar(FilaDeAtajo? fila, bool enfocar = true)
    {
        if (_grabando == fila) return;
        var antes = _grabando;
        (_grabando, _repetido) = (fila, false);
        PonerAtajos();
        if (antes is null || fila is null) GrabandoCambiado?.Invoke(this, fila is not null);
        if (enfocar) Dispatcher.BeginInvoke(() => { if (IsVisible) Navegacion.Enfocar(fila?.Cancelar ?? antes!.Cambiar, true); }, DispatcherPriority.Input);
    }

    /// <summary>
    /// Grabando: al menos un modificador y una tecla; Esc cancela (sin cerrar la vista) y Tab sigue moviendo el foco.
    /// Lo demás se lo queda la grabación (<c>grabar()</c> de la página).
    /// </summary>
    private void TeclaGrabando(KeyEventArgs e)
    {
        var tecla = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, Key.DeadCharProcessed => e.DeadCharProcessedKey, _ => e.Key };
        if (tecla == Key.Tab) return;
        e.Handled = true;
        if (tecla == Key.Escape)
        {
            Grabar(null);
            return;
        }
        if (tecla is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return;
        var m = Keyboard.Modifiers;
        var mods = (m.HasFlag(ModifierKeys.Windows) ? ModificadoresAtajo.Win : 0) | (m.HasFlag(ModifierKeys.Control) ? ModificadoresAtajo.Ctrl : 0)
            | (m.HasFlag(ModifierKeys.Alt) ? ModificadoresAtajo.Alt : 0) | (m.HasFlag(ModifierKeys.Shift) ? ModificadoresAtajo.Shift : 0);
        var atajo = new Atajo(mods, KeyInterop.VirtualKeyFromKey(tecla));
        if (!atajo.EsValido) return;
        ProponerAtajo(atajo);
    }

    /// <summary>Pone la combinación en el atajo que se graba. Si ya es la del otro, lo dice y sigue grabando.</summary>
    internal void ProponerAtajo(Atajo atajo)
    {
        if (_grabando is not { } fila) return;
        var g = _almacen.Actuales.General;
        if (atajo == (fila == _atajo ? g.AtajoDeVentana : g.Atajo))
        {
            _repetido = true;
            PonerAtajos();
            return;
        }
        CambiarGeneral(x => fila == _atajo ? x with { Atajo = atajo } : x with { AtajoDeVentana = atajo });
        Grabar(null);
    }

    // ───── Teclado ─────

    private void AlPulsarTecla(object sender, KeyEventArgs e)
    {
        if (_grabando is not null)
        {
            TeclaGrabando(e);
            return;
        }
        var foco = Keyboard.FocusedElement as DependencyObject;
        var tecla = e.Key == Key.System ? e.SystemKey : e.Key;
        if (Keyboard.Modifiers == ModifierKeys.Alt && (tecla is Key.Up or Key.Down) && Ordenadas.FirstOrDefault(t => ReferenceEquals(t.Cabecera, foco)) is { } movida)
        {
            e.Handled = true;
            Mover(movida, tecla == Key.Up ? -1 : 1, movida.Cabecera);
            return;
        }
        if (foco is CampoPixel campo && Ordenadas.FirstOrDefault(t => ReferenceEquals(t.Campo, campo)) is { } conNombre)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                AplicarNombre(conNombre);
                return;
            }
            // Esc deshace lo escrito; si no hay nada que deshacer, es de la ventana (vuelve).
            if (e.Key == Key.Escape && campo.Text != conNombre.NombreActual)
            {
                e.Handled = true;
                campo.Text = conNombre.NombreActual;
                campo.CaretIndex = campo.Text.Length;
                return;
            }
            if (e.Key is not (Key.Up or Key.Down)) return;
        }
        if (Keyboard.Modifiers != ModifierKeys.None || foco is null || _animaciones.IsAncestorOf(foco) || _queAbre.IsAncestorOf(foco) || _idioma.IsAncestorOf(foco)) return;
        Navegacion.Mover(e, FilasDeTeclado(), foco);
    }

    /// <summary>Las filas del teclado: volver, cada cuenta (y lo de la desplegada), añadir y lo general.</summary>
    internal List<IReadOnlyList<Control>> FilasDeTeclado()
    {
        var filas = new List<IReadOnlyList<Control>> { new Control[] { Atras } };
        foreach (var t in Ordenadas)
        {
            filas.Add([t.Cabecera]);
            if (!t.Abierta) continue;
            filas.Add([t.Campo]);
            filas.Add([t.Mostrar]);
            var orden = new List<Control>(2);
            if (t.Subir.IsEnabled) orden.Add(t.Subir);
            if (t.Bajar.IsEnabled) orden.Add(t.Bajar);
            if (orden.Count > 0) filas.Add(orden);
            if (t.SegundoPlanoVisible) filas.Add([t.SegundoPlano]);
            if (t.ConWindowsVisible) filas.Add([t.ConWindows]);
            if (t.BotonesDeUso.Count > 0) filas.Add(t.BotonesDeUso);
            if (t.BotonDeComplemento is { } complemento) filas.Add([complemento]);
        }
        if (_filaAnadir.Visibility == Visibility.Visible) filas.Add([_anadir]);
        if (_filaClaude.Visibility == Visibility.Visible) filas.Add([_descargar]);
        if (_mascotas is not null) filas.Add([_cambiarMascota]);
        if (_filaIdioma.Visibility == Visibility.Visible && _idioma.BotonElegido is { } idioma) filas.Add([idioma]);
        if (_animaciones.BotonElegido is { } elegido) filas.Add([elegido]);
        if (_filaArranque.Visibility == Visibility.Visible) filas.Add([_arranque]);
        if (_filaAbrirArranque.Visibility == Visibility.Visible) filas.Add([_abrirArranque]);
        if (_filaIconos.Visibility == Visibility.Visible) filas.Add([_iconos]);
        filas.Add([_terminado]);
        filas.Add(_atajo.Mandos);
        if (_acciones.AbrirVentanaGrande is not null)
        {
            if (_queAbre.BotonElegido is { } que) filas.Add([que]);
            filas.Add(_atajoDeVentana.Mandos);
            filas.Add([_temporada]);
        }
        if (_buscar.Visibility == Visibility.Visible) filas.Add([_buscar]);
        if (_actualizar.Visibility == Visibility.Visible) filas.Add([_actualizar]);
        if (_filaMal.Visibility == Visibility.Visible) filas.Add([_mal]);
        if (_filaPrimeros.Visibility == Visibility.Visible) filas.Add([_primeros]);
        return filas;
    }

    // ───── Piezas ─────

    /// <summary>Una fila (<c>.pantalla-fila</c>): la etiqueta, que ocupa lo que sobra, y el control a la derecha.</summary>
    private static Fila FilaDeAjuste(string etiqueta, UIElement control)
    {
        var texto = Recursos.Texto(etiqueta);
        Fila.SetCrecer(texto, true);
        Fila.SetEncoger(texto, true);
        var f = new Fila { Children = { texto, control } };
        f.ConMedida(Fila.HuecoProperty, "ajuste-hueco").ConMedida(MinHeightProperty, "menu-fila");
        return f;
    }

    /// <summary>Una sección (<c>.pantalla-seccion</c>): su título en <c>ficha</c> suave y lo de dentro.</summary>
    private static Grupo Seccion(string titulo, params UIElement[] hijos)
    {
        var h = Recursos.Texto(titulo, "ficha", "texto-suave");
        h.Margen("px:tarjeta-marco+espaciado-4", "espaciado-4");
        var pila = new Pila();
        pila.ConMedida(Pila.HuecoProperty, "tarjeta-hueco");
        pila.Children.Add(h);
        foreach (var x in hijos) pila.Children.Add(x);
        return new Grupo(pila, titulo);
    }

    /// <summary>Una tarjeta como las del panel (<c>.pantalla-cuenta</c>): marco de dos escalones y repisa debajo.</summary>
    private static (Repisa Raiz, FormaEscalonada Marco) Tarjeta(UIElement contenido)
    {
        var marco = new FormaEscalonada { Pasos = 2, Child = contenido };
        marco.ConPixel(FormaEscalonada.EscalonProperty, "tarjeta-escalon").ConPixel(FormaEscalonada.GrosorProperty, "tarjeta-marco")
            .ConPincel(FormaEscalonada.MarcoProperty, "tarjeta-marco").ConPincel(FormaEscalonada.FondoProperty, "tarjeta-fondo");
        var raiz = new Repisa { Pasos = 2, Child = marco };
        raiz.ConPixel(Repisa.EscalonProperty, "tarjeta-escalon").ConPixel(Repisa.BajadaProperty, "tarjeta-repisa").ConPincel(Repisa.PincelProperty, "tarjeta-repisa");
        return (raiz, marco);
    }

    /// <summary>El cuerpo de una tarjeta (<c>.pantalla-cuenta-cuerpo</c>): con la raya de arriba si va bajo una cabecera.</summary>
    private static Pila Cuerpo(bool conRaya, params UIElement[] filas)
    {
        var dentro = new Pila();
        foreach (var f in filas) dentro.Children.Add(f);
        var relleno = new Border { Child = dentro };
        relleno.Relleno("espaciado-4", "espaciado-1", "espaciado-4", "espaciado-3");
        var cuerpo = new Pila();
        if (conRaya)
        {
            var raya = new Border();
            raya.ConPincel(Border.BackgroundProperty, "panel-borde").ConPixel(HeightProperty, "raya");
            cuerpo.Children.Add(raya);
        }
        cuerpo.Children.Add(relleno);
        return cuerpo;
    }

    /// <summary>
    /// Un atajo: sus teclas y «Cambiar» (o «Ninguno» y «Elegir»); mientras se graba otro, «Pulsa la combinación nueva…» y
    /// «Cancelar». Debajo, el aviso si no se puede usar.
    /// </summary>
    private sealed class FilaDeAtajo
    {
        private readonly string _nombre;
        private readonly bool _quitable;
        private readonly Fila _teclas = new();
        private readonly TextBlock _ninguno = Recursos.Texto(T.Ajustes_Ninguno, color: "texto-suave", recortar: false);
        private readonly FormaEscalonada _caja = new() { Pasos = 1, Child = Recursos.Texto(T.Ajustes_PulsaLaCombinacion, recortar: false) };
        private readonly Grupo _grupo;
        private string[] _puestas = [];

        /// <param name="quitable">Si puede no haber ninguno.</param>
        public FilaDeAtajo(string nombre, bool quitable)
        {
            (_nombre, _quitable) = (nombre, quitable);
            _caja.ConPixel(FormaEscalonada.EscalonProperty, "ficha-escalon").ConPixel(FormaEscalonada.GrosorProperty, "control-marco")
                .ConPincel(FormaEscalonada.MarcoProperty, "foco").ConPincel(FormaEscalonada.FondoProperty, "panel-fondo").ConMedida(HeightProperty, "campo-alto")
                .ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "espaciado-3").ConMedida(FormaEscalonada.RellenoDerechoProperty, "espaciado-3");
            Cambiar.Margen("espaciado-2");
            Cancelar.Margen("espaciado-2");
            _teclas.ConMedida(Fila.HuecoProperty, "espaciado-2");
            var dentro = new Fila { Children = { _teclas, _ninguno, _caja, Cambiar, Quitar, Cancelar } };
            dentro.ConMedida(Fila.HuecoProperty, "espaciado-2");
            _grupo = new Grupo(dentro, nombre);
            Raiz = FilaDeAjuste(nombre, _grupo);
        }

        public Fila Raiz { get; }

        public NotaDeAjuste Nota { get; } = new(alerta: true);

        public BotonPixel Cambiar { get; } = Botones.Enlace(T.Ajustes_Cambiar);

        public BotonPixel Quitar { get; } = Botones.Enlace(T.Ajustes_Quitar);

        public BotonPixel Cancelar { get; } = Botones.Enlace(T.Ajustes_Cancelar);

        /// <summary>Los que se ven ahora, para el teclado.</summary>
        public IReadOnlyList<Control> Mandos => [.. new Control[] { Cambiar, Quitar, Cancelar }.Where(b => b.Visibility == Visibility.Visible)];

        /// <param name="ocupado">Lo tiene otra app.</param>
        /// <param name="aviso">Por qué no vale la combinación que se acaba de pulsar.</param>
        public void Poner(Atajo? atajo, bool grabando, bool ocupado, string? aviso)
        {
            string[] teclas = atajo is { } a ? [.. a.Teclas] : [];
            var texto = teclas.Length > 0 ? string.Join('+', teclas) : T.Ajustes_NingunoDicho;
            if (!teclas.SequenceEqual(_puestas))
            {
                _teclas.Children.Clear();
                foreach (var t in teclas) _teclas.Children.Add(Teclas.Tecla(t));
                _puestas = teclas;
            }
            var hay = teclas.Length > 0;
            _teclas.Visibility = Si(!grabando && hay);
            _ninguno.Visibility = Si(!grabando && !hay);
            Cambiar.Visibility = Si(!grabando);
            ((TextBlock)Cambiar.Content).Text = hay ? T.Ajustes_Cambiar : T.Ajustes_Elegir;
            Quitar.Visibility = Si(!grabando && hay && _quitable);
            _caja.Visibility = Cancelar.Visibility = Si(grabando);
            Nota.Texto = (grabando ? aviso : ocupado && hay ? Idiomas.Con(T.Ajustes_AtajoOcupado, texto) : null) ?? "";
            Nota.Visibility = Si(Nota.Texto.Length > 0);
            AutomationProperties.SetName(_grupo, grabando ? _nombre : _nombre + ": " + texto);
            AutomationProperties.SetName(Cambiar, Idiomas.Con(hay ? T.Ajustes_CambiarDe : T.Ajustes_ElegirDe, _nombre));
            AutomationProperties.SetName(Quitar, Idiomas.Con(T.Ajustes_QuitarDe, _nombre));
            AutomationProperties.SetHelpText(Cambiar, grabando ? "" : Nota.Texto);
            AutomationProperties.SetHelpText(Cancelar, grabando ? Nota.Texto : "");

            static Visibility Si(bool v) => v ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>Una nota bajo una fila (<c>.pantalla-nota</c>): texto suave que parte en líneas; un aviso, en ámbar y con «!».</summary>
    private sealed class NotaDeAjuste : Border
    {
        private readonly TextBlock _texto = new() { TextWrapping = TextWrapping.Wrap };

        public NotaDeAjuste(bool alerta = false)
        {
            _texto.Fuente("texto");
            var dock = new DockPanel();
            if (alerta)
            {
                var glifo = new GlifoPixel("atencion") { VerticalAlignment = VerticalAlignment.Top };
                glifo.Margen(null, null, "indicador-hueco");
                DockPanel.SetDock(glifo, Dock.Left);
                dock.Children.Add(glifo);
            }
            dock.Children.Add(_texto);
            // Sube un poco hacia su fila y deja aire debajo (.pantalla-fila + .pantalla-nota).
            dock.Margen(null, "espaciado-2", null, null, negativo: true);
            Child = dock;
            this.Margen(null, null, null, "espaciado-3").Tinta(alerta ? "uso-ambar-texto" : "texto-suave");
        }

        public string Texto
        {
            get => _texto.Text;
            set => _texto.Text = value;
        }
    }

    /// <summary>
    /// La tarjeta de una cuenta: la cabecera (app, nombre, «oculta», habitación y chevron) que la despliega, y el cuerpo
    /// con el nombre, mostrar en el panel y el orden. Se actualiza en su sitio (<see cref="Poner"/>).
    /// </summary>
    private sealed class TarjetaDeAjustes
    {
        private readonly FormaEscalonada _marco;
        private readonly GlifoPixel _app = new();
        private readonly TextBlock _nombre = Recursos.Texto("", "nombre");
        private readonly FormaEscalonada _marca;
        private readonly TextBlock _sala = Recursos.Texto("", "texto", "texto-suave", recortar: false);
        private readonly GlifoPixel _chevron = new("chevron");
        private readonly Pila _cuerpo;
        private readonly TextBlock _posicion = Recursos.Texto("", "texto", "texto-suave", recortar: false);
        private readonly Grupo _orden;
        private readonly Fila _filaUso;
        private readonly Fila _usoHecho;
        private readonly TextBlock _usoHechoTexto = Recursos.Texto("", color: "texto-suave", recortar: false);
        private readonly Fila _grupoUso;
        private readonly NotaDeAjuste _notaUso = new(), _alertaUso = new(alerta: true);
        private ModeloDePaso? _paso;
        private readonly Fila _filaComplemento;
        private readonly Fila _complementoHecho;
        private readonly TextBlock _complementoFalta = Recursos.Texto(T.Ajustes_SinInstalar, "ficha", "uso-ambar-texto", recortar: false);
        private readonly NotaDeAjuste _notaComplemento = new();
        private readonly NotaDeAjuste _falloComplemento = new(alerta: true);
        private readonly Fila _filaSegundo;
        private readonly NotaDeAjuste _notaSegundo = new();
        private readonly Fila _filaWindows;
        private readonly TextBlock _etiquetaWindows;
        private EstadoDelComplemento _complemento;
        private string? _fallo;

        public TarjetaDeAjustes(string id)
        {
            Id = id;
            _app.ConMedida(FrameworkElement.WidthProperty, "sesion-marcador");
            Fila.SetEncoger(_nombre, true);
            var oculta = Recursos.Texto(T.Ajustes_Oculta, "etiqueta", "texto-suave", recortar: false);
            _marca = new FormaEscalonada { Pasos = 1, Child = oculta };
            _marca.ConPixel(FormaEscalonada.EscalonProperty, "ficha-escalon").ConPincel(FormaEscalonada.FondoProperty, "boton-hover")
                .ConMedida(FrameworkElement.HeightProperty, "marca-alto")
                .ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "espaciado-2").ConMedida(FormaEscalonada.RellenoDerechoProperty, "espaciado-2");
            // La habitación va a la derecha (margin-left: auto): crece y se alinea al final.
            _sala.TextAlignment = TextAlignment.Right;
            Fila.SetCrecer(_sala, true);
            var linea = new Fila { Children = { _app, _nombre, _marca, _sala, _chevron } };
            linea.ConMedida(Fila.HuecoProperty, "nombre-hueco");
            Cabecera = new BotonPixel { Content = linea, HorizontalContentAlignment = HorizontalAlignment.Stretch, ConTransicion = false };
            Cabecera.ConMedida(FrameworkElement.HeightProperty, "menu-fila").Relleno("espaciado-4", null, "espaciado-4");
            Cabecera.ConPincel(BotonPixel.TintaProperty, "texto");
            AutomationProperties.SetAcceleratorKey(Cabecera, T.Ajustes_AltFlechas);
            // Su foco se ve en el marco de la tarjeta; el ratón encima, en el fondo y el chevron.
            Cabecera.EstadoCambiado += (_, _) => PonerEstado();
            Cabecera.FocoVisibleCambiado += (_, _) => PonerEstado();

            Campo.MaxLength = AjustesDeCuenta.LargoMaximoNombre;
            AutomationProperties.SetName(Campo, T.Ajustes_Nombre);
            AutomationProperties.SetName(Mostrar, T.Ajustes_Mostrar);
            Subir = Botones.DeTarjeta(new GlifoPixel("chevron") { Volteo = true });
            Bajar = Botones.DeTarjeta(new GlifoPixel("chevron"));
            Subir.ToolTip = T.Ajustes_Subir;
            Bajar.ToolTip = T.Ajustes_Bajar;
            _posicion.Margen(null, null, "espaciado-3");
            Typography.SetNumeralAlignment(_posicion, FontNumeralAlignment.Tabular);
            var orden = new Fila { Children = { _posicion, Subir, Bajar } };
            orden.ConMedida(Fila.HuecoProperty, "espaciado-1");
            _orden = new Grupo(orden, T.Ajustes_Orden);
            // El uso (40-pantallas.js, f-uso): con el permiso dado, la marca y «Retirar»; si falta algo, su botón, y debajo
            // lo mismo que dice la tarjeta de la cuenta.
            CerrarSesion = Botones.Enlace(T.Ajustes_CerrarSesion);
            _usoHecho = Botones.GlifoYTexto("terminado", _usoHechoTexto, "espaciado-2");
            _usoHecho.Tinta("texto-suave");
            _grupoUso = new Fila { Children = { _usoHecho, CerrarSesion } };
            _grupoUso.ConMedida(Fila.HuecoProperty, "espaciado-4");
            _filaUso = FilaDeAjuste(T.Ajustes_SesionDeUso, new Grupo(_grupoUso, T.Ajustes_SesionDeUso));
            // Sesiones (Antigravity): el complemento que avisa de sus conversaciones, con lo que instala y cómo se quita.
            InstalarComplemento = Botones.Primario(T.Ajustes_Instalar);
            QuitarComplemento = Botones.Enlace(T.Ajustes_Quitar);
            _complementoHecho = Botones.GlifoYTexto("terminado", Recursos.Texto(T.Ajustes_Instalado, color: "texto-suave", recortar: false), "espaciado-2");
            _complementoHecho.Tinta("texto-suave");
            var grupoComplemento = new Fila { Children = { _complementoHecho, _complementoFalta, InstalarComplemento, QuitarComplemento } };
            grupoComplemento.ConMedida(Fila.HuecoProperty, "espaciado-4");
            _filaComplemento = FilaDeAjuste(T.Ajustes_Sesiones, new Grupo(grupoComplemento, T.Ajustes_Sesiones));
            // Segundo plano (solo Claude): lo del perfil, o lo pedido mientras su instancia sigue abierta, con la nota.
            AutomationProperties.SetName(SegundoPlano, T.Ajustes_SeguirEnSegundoPlano);
            _filaSegundo = FilaDeAjuste(T.Ajustes_SeguirEnSegundoPlano, SegundoPlano);
            _filaWindows = FilaDeAjuste(T.Ajustes_AbrirConWindows, ConWindows);
            _etiquetaWindows = (TextBlock)_filaWindows.Children[0];
            _cuerpo = Cuerpo(conRaya: true, FilaDeAjuste(T.Ajustes_Nombre, Campo), FilaDeAjuste(T.Ajustes_Mostrar, Mostrar), FilaDeAjuste(T.Ajustes_Orden, _orden),
                _filaSegundo, _notaSegundo, _filaWindows, _filaUso, _notaUso, _alertaUso, _filaComplemento, _notaComplemento, _falloComplemento);

            (Raiz, _marco) = Tarjeta(new Pila { Children = { Cabecera, _cuerpo } });
            Raiz.Tag = this;
            Raiz.Margen(null, null, null, null);
            PonerEstado();
        }

        public string Id { get; }

        public Repisa Raiz { get; }

        public BotonPixel Cabecera { get; }

        public CampoPixel Campo { get; } = new();

        public Interruptor Mostrar { get; } = new();

        public Interruptor SegundoPlano { get; } = new();

        public Interruptor ConWindows { get; } = new();

        public bool SegundoPlanoVisible => _filaSegundo.Visibility == Visibility.Visible;

        public bool ConWindowsVisible => _filaWindows.Visibility == Visibility.Visible;

        public BotonPixel Subir { get; }

        public BotonPixel Bajar { get; }

        /// <summary>«Retirar» el permiso para leer el uso.</summary>
        public BotonPixel CerrarSesion { get; }

        public BotonPixel InstalarComplemento { get; }

        public BotonPixel QuitarComplemento { get; }

        /// <summary>El botón de la fila «Sesiones» que se ve, si se ve (para el teclado).</summary>
        public BotonPixel? BotonDeComplemento { get; private set; }

        /// <summary>Los botones de la fila del uso que se ven (para el teclado).</summary>
        public IReadOnlyList<BotonPixel> BotonesDeUso { get; private set; } = [];

        /// <summary>Tras «Retirar»: el foco pasa al botón que lo sustituye en cuanto cambie.</summary>
        public bool EnfocarUsoAlCambiar { get; set; }

        public AppDeCuenta App { get; private set; }

        public bool Abierta { get; private set; }

        /// <summary>El nombre que tiene ahora (el guardado o el de por defecto).</summary>
        public string NombreActual { get; private set; } = "";

        public string NombrePorDefecto { get; private set; } = "";

        public void Poner(FichaDeCuenta d, AjustesDeCuenta? a, int posicion, int total, bool abierta, PasosDeCuenta pasos, bool puedeCerrar = false,
            bool puedeComplemento = false, bool puedeSegundoPlano = false, bool puedeConWindows = false)
        {
            App = d.App;
            NombrePorDefecto = d.NombrePorDefecto;
            NombreActual = a?.Nombre ?? d.NombrePorDefecto;
            var oculta = a?.Oculta ?? false;
            var sala = Textos.Sala(a?.Sala ?? d.Sala);
            Abierta = abierta;
            _app.Glifo = d.App == AppDeCuenta.Antigravity ? "antigravity" : "claude";
            _nombre.Text = NombreActual;
            _nombre.Tinta(oculta ? "texto-suave" : "texto");
            _marca.Visibility = oculta ? Visibility.Visible : Visibility.Collapsed;
            _sala.Text = sala;
            _chevron.Volteo = abierta;
            _cuerpo.Visibility = abierta ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(Cabecera, oculta ? Idiomas.Con(T.Ajustes_OcultaEnElPanel, NombreActual, sala) : NombreActual + ", " + sala);
            Cabecera.Desplegado = abierta;
            // Lo que se está escribiendo no se pisa: se aplica al salir del campo o con Intro.
            if (!Campo.IsKeyboardFocusWithin) Campo.Text = NombreActual;
            Mostrar.Activo = !oculta;
            _posicion.Text = Idiomas.Con(T.Ajustes_Posicion, posicion + 1, total);
            AutomationProperties.SetName(_orden, Idiomas.Con(T.Ajustes_OrdenDe, posicion + 1, total));
            AutomationProperties.SetName(Subir, Idiomas.Con(T.Ajustes_SubirCuenta, NombreActual));
            AutomationProperties.SetName(Bajar, Idiomas.Con(T.Ajustes_BajarCuenta, NombreActual));
            Subir.IsEnabled = posicion > 0;
            Bajar.IsEnabled = posicion < total - 1;
            static Visibility Si(bool v) => v ? Visibility.Visible : Visibility.Collapsed;
            var claude = d.App == AppDeCuenta.Claude;
            _filaSegundo.Visibility = Si(claude && puedeSegundoPlano && d.SegundoPlano is not null);
            SegundoPlano.Activo = d.SegundoPlano ?? false;
            var pendiente = d.SegundoPlanoPendiente && d.EstadoApp != EstadoApp.Cerrada;
            _notaSegundo.Texto = Idiomas.Con(T.Ajustes_SeGuardaAlCerrar, NombreActual);
            _notaSegundo.Visibility = Si(_filaSegundo.Visibility == Visibility.Visible && pendiente);
            AutomationProperties.SetHelpText(SegundoPlano, pendiente ? _notaSegundo.Texto : "");
            var etiqueta = claude ? T.Ajustes_AbrirConWindowsOculta : T.Ajustes_AbrirConWindows;
            _etiquetaWindows.Text = etiqueta;
            AutomationProperties.SetName(ConWindows, etiqueta);
            _filaWindows.Visibility = Si(puedeConWindows);
            ConWindows.Activo = a?.ConWindows ?? false;
            PonerUso(d, pasos, puedeCerrar);
            _complemento = puedeComplemento ? d.Complemento : EstadoDelComplemento.NoAplica;
            PonerComplemento();
            PonerEstado();
        }

        /// <summary>Mientras se instala o se quita, sus botones se apagan; al acabar, el fallo (si lo hay) va a la nota de la fila.</summary>
        public void CambiandoComplemento(bool cambiando, string? fallo = null)
        {
            if (cambiando)
            {
                // Apagado pierde el foco: se apunta antes quién lo tenía.
                _pulsado = BotonDeComplemento is { IsKeyboardFocusWithin: true } b ? b : null;
                _enfocarComplemento = null;
            }
            InstalarComplemento.IsEnabled = QuitarComplemento.IsEnabled = !cambiando;
            if (cambiando) return;
            _fallo = fallo;
            PonerComplemento();
            if (_pulsado is not { } pulsado) return;
            _pulsado = null;
            // Si ha ido bien, el foco pasa al botón que sustituye al pulsado (llega con el cambio de estado, ya o enseguida).
            if (fallo is null && ReferenceEquals(BotonDeComplemento, pulsado)) _enfocarComplemento = pulsado;
            else Enfocar(BotonDeComplemento ?? pulsado);
        }

        private BotonPixel? _pulsado;
        private BotonPixel? _enfocarComplemento;

        private static void Enfocar(BotonPixel boton) =>
            boton.Dispatcher.BeginInvoke(() => { boton.Focus(); boton.MostrarFoco(true); }, DispatcherPriority.Input);

        private void PonerComplemento()
        {
            var hay = _complemento != EstadoDelComplemento.NoAplica;
            var instalado = _complemento == EstadoDelComplemento.Instalado;
            static Visibility Si(bool v) => v ? Visibility.Visible : Visibility.Collapsed;
            _filaComplemento.Visibility = _notaComplemento.Visibility = Si(hay);
            _complementoHecho.Visibility = QuitarComplemento.Visibility = Si(instalado);
            _complementoFalta.Visibility = InstalarComplemento.Visibility = Si(hay && !instalado);
            _notaComplemento.Texto = instalado
                ? T.Ajustes_NotaComplementoPuesto
                : T.Ajustes_NotaComplementoFalta;
            _falloComplemento.Texto = _fallo ?? "";
            _falloComplemento.Visibility = Si(hay && _fallo is not null);
            AutomationProperties.SetName(InstalarComplemento, T.Ajustes_InstalarComplemento);
            AutomationProperties.SetName(QuitarComplemento, T.Ajustes_QuitarComplemento);
            AutomationProperties.SetHelpText(InstalarComplemento, _notaComplemento.Texto);
            AutomationProperties.SetHelpText(QuitarComplemento, _notaComplemento.Texto);
            BotonDeComplemento = !hay ? null : instalado ? QuitarComplemento : InstalarComplemento;
            if (_enfocarComplemento is { } antes && !ReferenceEquals(antes, BotonDeComplemento) && BotonDeComplemento is { } nuevo)
            {
                _enfocarComplemento = null;
                Enfocar(nuevo);
            }
        }

        private void PonerUso(FichaDeCuenta d, PasosDeCuenta pasos, bool puedeCerrar)
        {
            var claude = d.App == AppDeCuenta.Claude;
            var iniciada = d.SesionDeUso == SesionDeUso.Iniciada;
            var cuenta = PasosDeCuenta.CuentaDe(d) with { Nombre = NombreActual };
            var paso = ModeloDePaso.De(cuenta, d.Preparacion);
            static Visibility Si(bool v) => v ? Visibility.Visible : Visibility.Collapsed;
            _filaUso.Visibility = Si(iniciada || paso is not null);
            _usoHechoTexto.Text = claude ? T.Ajustes_UsoIniciada : T.Ajustes_UsoConAgy;
            _usoHecho.Visibility = Si(iniciada && paso is null);
            // Guardado, se puede retirar siempre: también caducado, de otra cuenta o si no se consigue leer.
            CerrarSesion.Visibility = Si(claude && iniciada && puedeCerrar);
            AutomationProperties.SetName(CerrarSesion, Idiomas.Con(T.Ajustes_CerrarUsoDe, NombreActual));
            var (conAlerta, texto) = (paso?.Glifo is not null, paso is null ? "" : paso.Motivo.Length > 0 ? paso.Texto + ". " + paso.Motivo : paso.Texto);
            (conAlerta ? _alertaUso : _notaUso).Texto = texto;
            _alertaUso.Visibility = Si(conAlerta && paso is not null);
            _notaUso.Visibility = Si(!conAlerta && paso is not null);

            var antes = BotonesDeUso;
            var cambia = paso != _paso || antes.Count == 0;
            if (cambia)
            {
                // El botón de lo que falta se rehace; si tenía el foco, lo hereda el que lo sustituye.
                var tenia = antes.Any(b => b.IsKeyboardFocusWithin);
                _paso = paso;
                _grupoUso.Children.Clear();
                _grupoUso.Children.Add(_usoHecho);
                if (paso is not null && pasos.Boton(paso, cuenta) is { } boton) _grupoUso.Children.Add(boton);
                _grupoUso.Children.Add(CerrarSesion);
                EnfocarUsoAlCambiar |= tenia;
            }
            BotonesDeUso = _filaUso.Visibility == Visibility.Visible ? [.. _grupoUso.Children.OfType<BotonPixel>().Where(b => b.Visibility == Visibility.Visible)] : [];
            if (cambia && EnfocarUsoAlCambiar && BotonesDeUso.Count > 0)
            {
                EnfocarUsoAlCambiar = false;
                Enfocar(BotonesDeUso[0]);
            }
        }

        private void PonerEstado()
        {
            var encima = Cabecera.IsMouseOver;
            _marco.ConPincel(FormaEscalonada.FondoProperty, !Abierta && encima ? "tarjeta-hover" : "tarjeta-fondo");
            _marco.ConPincel(FormaEscalonada.MarcoProperty, Cabecera.FocoVisible ? "foco" : "tarjeta-marco");
            _chevron.Tinta(encima ? "texto" : "texto-tenue");
        }
    }
}
