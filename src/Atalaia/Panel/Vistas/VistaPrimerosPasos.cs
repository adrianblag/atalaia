using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Motor;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// Primeros pasos, una vista dentro del panel (40-pantallas.js, <c>primera()</c>): el icono junto al reloj, las cuentas y
/// lo que le falta a cada una, arrancar con Windows, Claude en segundo plano y los iconos de las otras apps. Sale sola la
/// primera vez que se abre el panel y luego desde Ajustes («Ver los primeros pasos»). «Saltar», «Listo» y Esc vuelven; si
/// el panel se oculta a mitad, sigue en el mismo paso. Un paso sin nada que hacer aquí no sale: el de los iconos sin la
/// bandeja de Windows, el de segundo plano sin cuentas de Claude. El teclado, como en Ajustes: ↑/↓ entre filas, ←/→ dentro
/// de la fila, Inicio y Fin.
/// </summary>
public sealed class VistaPrimerosPasos : UserControl
{
    private enum Paso { Icono, Cuentas, Arranque, Segundo, Iconos }

    private readonly AlmacenDeAjustes _almacen;
    private readonly EntornoDeAjustes _entorno;
    private readonly AccionesDelPanel _acciones;
    private readonly Action _volver;
    private readonly PasosDeCuenta _pasos;
    private readonly Action<FrameworkElement>? _anadirCuenta;
    private readonly Action? _elegirAtajo;
    private readonly BotonPixel _saltar = Botones.Enlace(T.Pasos_Saltar);
    private readonly Pila _paso = new();
    private readonly BotonPixel _atras = Botones.Enlace(T.Pasos_Atras);
    private readonly BotonPixel _siguiente = Botones.Primario(T.Pasos_Siguiente);
    private readonly Fila _puntos = new();
    private readonly List<IReadOnlyList<Control>> _filas = [];
    private readonly List<IArteVivo> _artes = [];
    private readonly List<FilaDeCuenta> _cuentas = [];
    private readonly TarjetaSinCuentas _sinCuentas;
    private PreparacionDeCuenta? _puestoClaude;
    private BotonPixel? _botonDeClaude, _otra;
    private TextBlock _titulo = new();
    private int _indice;
    private bool _pedido, _noSeDeja;

    /// <param name="volver">Saltar, Listo o Esc: vuelve a donde estaba (las tarjetas o Ajustes).</param>
    /// <param name="pasos">Quién hace lo que pide el botón de lo que le falta a una cuenta (sin ella, solo lo que hay en las acciones).</param>
    /// <param name="anadirCuenta">Abre «Añadir otra cuenta de Claude» bajo el botón dado.</param>
    /// <param name="elegirAtajo">Elige otro atajo (Ajustes, grabando), si lo tiene otra app.</param>
    public VistaPrimerosPasos(AlmacenDeAjustes almacen, EntornoDeAjustes entorno, AccionesDelPanel acciones, Action volver,
        PasosDeCuenta? pasos = null, Action<FrameworkElement>? anadirCuenta = null, Action? elegirAtajo = null)
    {
        _almacen = almacen;
        _entorno = entorno;
        _acciones = acciones;
        _volver = volver;
        _pasos = pasos ?? new PasosDeCuenta(acciones);
        _sinCuentas = new TarjetaSinCuentas(_pasos);
        _anadirCuenta = anadirCuenta;
        _elegirAtajo = elegirAtajo;
        Focusable = false;
        AutomationProperties.SetName(this, T.Pasos_Titulo);
        KeyboardNavigation.SetDirectionalNavigation(this, KeyboardNavigationMode.None);

        // Cabecera: el título y «Saltar» a la derecha.
        var titulo = Recursos.Texto(T.Pasos_Titulo, "nombre");
        Fila.SetCrecer(titulo, true);
        AutomationProperties.SetName(_saltar, T.Pasos_SaltarNombre);
        _saltar.Click += (_, _) => _volver();
        var cabecera = new Fila { Children = { titulo, _saltar } };
        cabecera.ConMedida(MinHeightProperty, "boton-icono").Margen("px:tarjeta-marco+espaciado-4", null, null, "espaciado-1");

        _paso.ConMedida(Pila.HuecoProperty, "espaciado-4");
        _paso.Margen("px:tarjeta-marco+espaciado-4", "espaciado-2", "px:tarjeta-marco+espaciado-4", "espaciado-6");
        _paso.VerticalAlignment = VerticalAlignment.Top;

        // Pie: «Atrás» (o nada), los puntos y «Siguiente» o «Listo», con la raya de arriba.
        _atras.Click += (_, _) => Ir(_indice - 1);
        _siguiente.Click += (_, _) =>
        {
            if (_indice == Pasos.Count - 1) _volver();
            else Ir(_indice + 1);
        };
        _puntos.ConPixel(Fila.HuecoProperty, "punto").VerticalAlignment = VerticalAlignment.Center;
        var pie = new Grid();
        pie.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pie.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pie.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _atras.HorizontalAlignment = HorizontalAlignment.Left;
        _siguiente.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(_puntos, 1);
        Grid.SetColumn(_siguiente, 2);
        pie.Children.Add(_atras);
        pie.Children.Add(_puntos);
        pie.Children.Add(_siguiente);
        var bordePie = new Border { Child = pie, VerticalAlignment = VerticalAlignment.Bottom };
        bordePie.ConPincel(Border.BorderBrushProperty, "panel-borde").Relleno(null, "espaciado-4");
        bordePie.Loaded += (_, _) => bordePie.BorderThickness = new Thickness(0, Recursos.BuscarPixel(bordePie, "raya"), 0, 0);

        // El pie va abajo aunque el paso sea corto (min-height de .pantalla-primera).
        var raiz = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(cabecera, Dock.Top);
        DockPanel.SetDock(bordePie, Dock.Bottom);
        raiz.Children.Add(cabecera);
        raiz.Children.Add(bordePie);
        raiz.Children.Add(_paso);
        raiz.ConMedida(MinHeightProperty, "primera-alto");
        Content = raiz;

        PreviewKeyDown += AlPulsarTecla;
        _almacen.Cambio += (_, _) => Pedir();
        _entorno.Cambio += (_, _) => Pedir();
        Unloaded += (_, _) => SoltarArte();
    }

    /// <summary>Los pasos que salen ahora, en orden.</summary>
    private List<Paso> Pasos
    {
        get
        {
            var pasos = new List<Paso> { Paso.Icono, Paso.Cuentas };
            if (_entorno.ArrancarConWindowsDisponible) pasos.Add(Paso.Arranque);
            if (_acciones.CambiarSegundoPlano is not null && _entorno.Cuentas.Any(c => c.App == AppDeCuenta.Claude && c.SegundoPlano is not null))
                pasos.Add(Paso.Segundo);
            if (_entorno.IconosDisponibles) pasos.Add(Paso.Iconos);
            return pasos;
        }
    }

    /// <summary>El botón de avanzar («Siguiente» o «Listo»), para las pruebas.</summary>
    internal BotonPixel Siguiente => _siguiente;

    /// <summary>El título del paso a la vista, para las pruebas.</summary>
    internal string TituloDelPaso => _titulo.Text;

    /// <summary>Sigue en el paso en que se quedó (el primero, si empieza), con el foco en su título.</summary>
    public void Mostrar() => Pintar(enfocar: true);

    /// <summary>La próxima vez empieza por el primer paso.</summary>
    internal void Reiniciar() => (_indice, _noSeDeja) = (0, false);

    private void Ir(int indice)
    {
        _indice = Math.Clamp(indice, 0, Pasos.Count - 1);
        (Parent as ScrollViewer)?.ScrollToTop();
        Pintar(enfocar: true);
    }

    // Llega un cambio (una sesión iniciada, el segundo plano escrito…): se repinta el paso con el foco donde estaba.
    private void Pedir()
    {
        if (_pedido) return;
        _pedido = true;
        Dispatcher.BeginInvoke(() =>
        {
            _pedido = false;
            if (IsVisible) Pintar(enfocar: false);
        }, DispatcherPriority.Background);
    }

    private void Pintar(bool enfocar)
    {
        // El foco vuelve al control que hace lo mismo (su Tag) si estaba dentro del paso.
        var foco = Keyboard.FocusedElement as FrameworkElement;
        var clave = foco is not null && _paso.IsAncestorOf(foco) ? foco.Tag as string : null;
        var pasos = Pasos;
        _indice = Math.Clamp(_indice, 0, pasos.Count - 1);
        // Las cuentas se ponen al día en su sitio: rehacerlas quitaría lo que se está escribiendo.
        if (!enfocar && _cuentas.Count > 0 && pasos[_indice] == Paso.Cuentas && AlDia())
        {
            PonerPie(pasos);
            if (clave is not null && Keyboard.FocusedElement != foco && Buscar(clave) is { } suyo) Dispatcher.BeginInvoke(() => Navegacion.Enfocar(suyo, true), DispatcherPriority.Input);
            return;
        }
        SoltarArte();
        _paso.Children.Clear();
        _cuentas.Clear();
        _filas.Clear();
        _filas.Add([_saltar]);
        _titulo = Recursos.Texto("", "titulo", recortar: false);
        _titulo.TextWrapping = TextWrapping.Wrap;
        _titulo.Focusable = true;
        _titulo.FocusVisualStyle = null;
        switch (pasos[_indice])
        {
            case Paso.Icono: PasoIcono(); break;
            case Paso.Arranque: PasoArranque(); break;
            case Paso.Cuentas: PasoCuentas(); break;
            case Paso.Segundo: PasoSegundo(); break;
            default: PasoIconos(); break;
        }
        AutomationProperties.SetName(_paso, _titulo.Text);
        PonerPie(pasos);

        if (clave is not null && Buscar(clave) is { } mismo) Dispatcher.BeginInvoke(() => Navegacion.Enfocar(mismo, true), DispatcherPriority.Input);
        else if (enfocar) Dispatcher.BeginInvoke(() => { if (IsVisible) _titulo.Focus(); }, DispatcherPriority.Loaded);
    }

    // «Atrás», los puntos y «Siguiente», la última fila del teclado.
    private void PonerPie(List<Paso> pasos)
    {
        var ultimo = _indice == pasos.Count - 1;
        _atras.Visibility = _indice > 0 ? Visibility.Visible : Visibility.Hidden;
        ((TextBlock)_siguiente.Content).Text = ultimo ? T.Pasos_Listo : T.Pasos_Siguiente;
        _puntos.Children.Clear();
        for (var i = 0; i < pasos.Count; i++)
        {
            var punto = new Border { VerticalAlignment = VerticalAlignment.Center };
            punto.ConPixel(WidthProperty, i == _indice ? "punto-actual" : "punto").ConPixel(HeightProperty, "punto")
                .ConPincel(Border.BackgroundProperty, i == _indice ? "boton-primario-fondo" : i < _indice ? "texto-suave" : "texto-tenue");
            _puntos.Children.Add(punto);
        }
        AutomationProperties.SetName(_puntos, Idiomas.Con(T.Pasos_PasoDe, _indice + 1, pasos.Count));
        var pie = new List<Control>(2);
        if (_indice > 0) pie.Add(_atras);
        pie.Add(_siguiente);
        _filas.Add(pie);
    }

    private Control? Buscar(string clave) => _filas.SelectMany(f => f).FirstOrDefault(c => c.Tag as string == clave);

    // ───── Los pasos ─────

    private void PasoIcono()
    {
        // Null es que aún no se sabe (Windows no ha apuntado el icono): se enseña cómo sacarlo. Sin la acción (--demo), a la vista.
        var aLaVista = _acciones.WidgetALaVista is not { } mirar || mirar() == true;
        _paso.Children.Add(aLaVista ? BarraDeMuestra([], resaltar: true) : DeLaFlechaALaBarra());
        Titulo(T.Pasos_Icono);
        _paso.Children.Add(Parrafo(T.Pasos_IconoTexto));
        // Si Windows lo ha dejado en la flecha ^: cómo sacarlo (o sacarlo ya) y los ajustes de la barra.
        if (!aLaVista)
        {
            _paso.Children.Add(Parrafo(T.Pasos_EnLaFlecha, "texto-suave"));
            var botones = new List<Control>();
            if (_acciones.PonerWidgetALaVista is { } poner)
            {
                var dejar = Botones.DeCaja(T.Pasos_DejarALaVista);
                dejar.Tag = "dejar";
                dejar.Click += (_, _) =>
                {
                    _noSeDeja = !poner();
                    Pintar(enfocar: false);
                };
                botones.Add(dejar);
            }
            if (_acciones.AbrirAjustesDeLaBarra is { } ajustes)
            {
                var abrir = Botones.DeCaja(T.Pasos_AjustesDeLaBarra);
                abrir.Tag = "barra";
                abrir.Click += (_, _) => ajustes();
                botones.Add(abrir);
            }
            if (botones.Count > 0)
            {
                var fila = new Fila { HorizontalAlignment = HorizontalAlignment.Left };
                fila.ConMedida(Fila.HuecoProperty, "espaciado-2");
                foreach (var b in botones) fila.Children.Add(b);
                _paso.Children.Add(fila);
                _filas.Add(botones);
            }
            if (_noSeDeja) _paso.Children.Add(Alerta(T.Pasos_NoSeDeja));
        }
        FilaDelAtajo();
    }

    // El atajo de verdad, si abre el panel; si lo tiene otra app no abriría nada: se ofrece elegir otro.
    private void FilaDelAtajo()
    {
        var g = _almacen.Actuales.General;
        if (g.QueAbre == QueAbre.Ventana) return;
        _paso.Children.Add(Lista([FilaDeLista(null, T.Pasos_IconoOAtajo, Recursos.Texto(string.Join('+', g.Atajo.Teclas), "cifra", recortar: false))]));
        if (!_entorno.AtajoOcupado) return;
        var ocupado = Alerta(T.Pasos_AtajoOcupado);
        Fila.SetCrecer(ocupado, true);
        Fila.SetEncoger(ocupado, true);
        var fila = new Fila { Children = { ocupado } };
        fila.ConMedida(Fila.HuecoProperty, "cabecera-hueco");
        _paso.Children.Add(fila);
        if (_elegirAtajo is not { } elegir) return;
        var otro = Botones.DeCaja(T.Pasos_ElegirOtro);
        otro.Tag = "atajo";
        AutomationProperties.SetName(otro, T.Pasos_ElegirOtroNombre);
        otro.Click += (_, _) => elegir();
        fila.Children.Add(otro);
        _filas.Add([otro]);
    }

    // El Clawd en el desplegable de la ^, una flecha y la barra con el Clawd junto al reloj.
    private CajaMuda DeLaFlechaALaBarra()
    {
        var caja = new FormaEscalonada { Pasos = 1, Child = MiniClawd() };
        caja.ConPixel(FormaEscalonada.EscalonProperty, "ficha-escalon").ConPixel(FormaEscalonada.GrosorProperty, "control-marco")
            .ConPincel(FormaEscalonada.MarcoProperty, "tarjeta-marco").ConPincel(FormaEscalonada.FondoProperty, "tarjeta-fondo");
        caja.ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "flotante-relleno").ConMedida(FormaEscalonada.RellenoDerechoProperty, "flotante-relleno")
            .ConMedida(FormaEscalonada.RellenoArribaProperty, "flotante-relleno").ConMedida(FormaEscalonada.RellenoAbajoProperty, "flotante-relleno");
        var flecha = new GlifoPixel("flecha") { VerticalAlignment = VerticalAlignment.Center };
        flecha.Tinta("texto-suave");
        var barra = BarraDeMuestra([], resaltar: true);
        Fila.SetCrecer(barra, true);
        var ilustracion = new Fila { Children = { caja, flecha, barra } };
        ilustracion.ConMedida(Fila.HuecoProperty, "cabecera-hueco");
        return new CajaMuda { Child = ilustracion };
    }

    private void PasoArranque()
    {
        Titulo(T.Pasos_Arranque);
        _paso.Children.Add(Parrafo(T.Pasos_ArranqueTexto));
        var encendido = _almacen.Actuales.General.ArrancarConWindows;
        var s = new Interruptor { Activo = encendido, Tag = "arranque" };
        AutomationProperties.SetName(s, T.Ajustes_Arrancar);
        s.Cambiado += (_, v) => _almacen.Cambiar(a => a with { General = a.General with { ArrancarConWindows = v } });
        _filas.Add([s]);
        _paso.Children.Add(Lista([FilaDeLista(null, T.Ajustes_Arrancar, s)]));
        // Las mismas notas que en Ajustes: apagado por el usuario en Windows, o no lo deja una directiva.
        var apagado = encendido && _entorno.ArranqueApagadoEnWindows;
        if (!apagado && (encendido || !_entorno.ArranqueBloqueado)) return;
        var nota = apagado ? T.Ajustes_ArranqueApagado : T.Ajustes_ArranqueBloqueado;
        AutomationProperties.SetHelpText(s, nota);
        _paso.Children.Add(Alerta(nota));
        if (!apagado || _acciones.AbrirAppsDeArranque is not { } abrir) return;
        var b = Botones.DeCaja(T.Ajustes_AbrirArranque);
        b.Tag = "arranque-windows";
        b.HorizontalAlignment = HorizontalAlignment.Left;
        b.Click += (_, _) => abrir();
        _paso.Children.Add(b);
        _filas.Add([b]);
    }

    // ───── Las cuentas ─────

    /// <summary>Las cuentas a la vista, en su orden y con su nombre de ahora.</summary>
    private List<FichaDeCuenta> Visibles =>
        [.. VistaAjustes.Ordenar(_entorno.Cuentas, _almacen.Actuales).Where(c => !(_almacen.Actuales.De(c.Id)?.Oculta ?? false))
            .Select(c => c with { Nombre = _almacen.Actuales.De(c.Id)?.Nombre ?? c.NombrePorDefecto })];

    // Lo que falta de Claude cuando no da cuentas pero sí las hay de Antigravity.
    private PreparacionDeCuenta? FaltaClaude => PreparacionDeCuenta.DeClaude(_entorno.Apps);

    private void PasoCuentas()
    {
        Titulo(T.Pasos_Cuentas);
        var visibles = Visibles;
        if (EquipoSinCuentas.De(visibles.Count > 0, _entorno.Apps) is { } equipo)
        {
            _sinCuentas.Poner(equipo);
            _paso.Children.Add(_sinCuentas);
            if (_sinCuentas.Botones.Count > 0) _filas.Add(_sinCuentas.Botones);
            return;
        }
        _paso.Children.Add(Parrafo(T.Pasos_CuentasTexto));
        foreach (var c in visibles) _cuentas.Add(new FilaDeCuenta(c, _pasos, AplicarNombre));
        var filas = new List<UIElement>(_cuentas.Select(f => f.Raiz));
        (_puestoClaude, _botonDeClaude, _otra) = (FaltaClaude, null, null);
        if (_puestoClaude is { } falta)
        {
            var claude = new Cuenta { Id = "claude", Nombre = "Claude", Plan = "", App = AppDeCuenta.Claude, Sala = "", Abrir = "", EstadoApp = EstadoApp.Cerrada };
            (var linea, _botonDeClaude) = LineaDeEstado(claude, falta, _pasos);
            filas.Add(FilaDoble(claude.App, Recursos.Texto(claude.Nombre, "nombre"), linea));
        }
        _paso.Children.Add(Lista(filas));
        if (_puestoClaude is null && _acciones.AnadirCuenta is not null && _anadirCuenta is { } anadir)
        {
            var pregunta = Parrafo(T.Pasos_OtraCuenta);
            var otra = Botones.DeCaja(T.Pasos_AnadirOtra);
            otra.Tag = "otra";
            AutomationProperties.SetName(otra, T.Nueva_Titulo);
            otra.Click += (_, _) => anadir(otra);
            Fila.SetCrecer(pregunta, true);
            Fila.SetEncoger(pregunta, true);
            var f = new Fila { Children = { pregunta, otra } };
            f.ConMedida(Fila.HuecoProperty, "cabecera-hueco");
            _paso.Children.Add(f);
            _otra = otra;
        }
        AlDia();
    }

    // Pone cada fila como está ahora su cuenta y rehace las del teclado. False si las cuentas ya no son las mismas.
    private bool AlDia()
    {
        var visibles = Visibles;
        if (!visibles.Select(c => c.Id).SequenceEqual(_cuentas.Select(f => f.Id)) || FaltaClaude != _puestoClaude) return false;
        _filas.Clear();
        _filas.Add([_saltar]);
        for (var i = 0; i < visibles.Count; i++)
        {
            _cuentas[i].Poner(visibles[i]);
            _filas.Add([_cuentas[i].Campo]);
            if (_cuentas[i].Boton is { } b) _filas.Add([b]);
        }
        if (_botonDeClaude is not null) _filas.Add([_botonDeClaude]);
        if (_otra is not null) _filas.Add([_otra]);
        return true;
    }

    private void AplicarNombre(FilaDeCuenta f)
    {
        if (AjustesDeCuenta.NormalizarNombre(f.Campo.Text) is { } nuevo && nuevo != f.Nombre)
            // El de por defecto se guarda como «ninguno»: si cuentas lo cambia, se sigue viendo el suyo.
            _almacen.Cambiar(a => a.Incluir([new AjustesDeCuenta(f.Id)]).ConNombre(f.Id, nuevo == f.PorDefecto ? null : nuevo));
        else f.Campo.Text = f.Nombre;
    }

    /// <summary>Una cuenta: su nombre, que se cambia ahí mismo, y debajo en qué punto está con su botón. Se pone al día en su sitio.</summary>
    private sealed class FilaDeCuenta
    {
        private readonly PasosDeCuenta _pasos;
        private PreparacionDeCuenta? _puesta;

        public FilaDeCuenta(FichaDeCuenta c, PasosDeCuenta pasos, Action<FilaDeCuenta> aplicar)
        {
            Id = c.Id;
            _pasos = pasos;
            Raiz = FilaDoble(c.App, Campo, new Fila());
            Campo.MaxLength = AjustesDeCuenta.LargoMaximoNombre;
            Campo.Tag = "nombre-" + c.Id;
            Campo.LostKeyboardFocus += (_, _) => aplicar(this);
            Campo.KeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                aplicar(this);
            };
        }

        public string Id { get; }

        public string Nombre { get; private set; } = "";

        public string PorDefecto { get; private set; } = "";

        public CampoPixel Campo { get; } = new();

        public BotonPixel? Boton { get; private set; }

        public Pila Raiz { get; }

        public void Poner(FichaDeCuenta c)
        {
            var renombrada = c.Nombre != Nombre;
            (Nombre, PorDefecto) = (c.Nombre, c.NombrePorDefecto);
            AutomationProperties.SetName(Campo, Idiomas.Con(T.Pasos_NombreDe, c.Nombre));
            // Lo que se está escribiendo no se pisa: se aplica al salir del campo o con Intro.
            if (!Campo.IsKeyboardFocusWithin) Campo.Text = c.Nombre;
            if (!renombrada && c.Preparacion == _puesta) return;
            _puesta = c.Preparacion;
            // Solo cambia la línea de debajo: el campo conserva el foco y el cursor.
            var tenia = Boton?.IsKeyboardFocusWithin == true;
            Raiz.Children.RemoveAt(1);
            (var linea, Boton) = LineaDeEstado(PasosDeCuenta.CuentaDe(c), c.Preparacion, _pasos);
            Raiz.Children.Add(linea);
            if (tenia) Campo.Dispatcher.BeginInvoke(() => Navegacion.Enfocar((Control?)Boton ?? Campo, true), DispatcherPriority.Input);
        }
    }

    // Dos líneas: arriba el glifo de la app y el nombre; debajo, en qué punto está y su botón.
    private static Pila FilaDoble(AppDeCuenta app, FrameworkElement nombre, UIElement linea)
    {
        Fila.SetEstirar(nombre, true);
        Fila.SetEncoger(nombre, true);
        var arriba = new Fila { Children = { new GlifoPixel(app == AppDeCuenta.Antigravity ? "antigravity" : "claude"), nombre } };
        arriba.ConMedida(Fila.HuecoProperty, "nombre-hueco").ConMedida(MinHeightProperty, "campo-alto");
        var raiz = new Pila { Children = { arriba, linea } };
        raiz.ConMedida(Pila.HuecoProperty, "espaciado-2").Margen("espaciado-4", "espaciado-3", "espaciado-4", "espaciado-3");
        return raiz;
    }

    private static (Fila Linea, BotonPixel? Boton) LineaDeEstado(Cuenta cuenta, PreparacionDeCuenta p, PasosDeCuenta pasos)
    {
        var texto = Parrafo(p.Texto, "texto-suave");
        AutomationProperties.SetLiveSetting(texto, AutomationLiveSetting.Polite);
        Fila.SetEstirar(texto, true);
        Fila.SetEncoger(texto, true);
        var linea = new Fila();
        linea.ConMedida(Fila.HuecoProperty, "nombre-hueco").ConMedida(MinHeightProperty, "campo-alto").Tinta("texto-suave");
        if (p.Glifo is { } glifo) linea.Children.Add(PasosDeCuenta.Glifo(glifo));
        linea.Children.Add(texto);
        if (p.Motivo.Length > 0) linea.ToolTip = p.Motivo;
        var boton = ModeloDePaso.De(cuenta, p) is { } paso ? pasos.Boton(paso, cuenta) : null;
        if (boton is not null)
        {
            boton.Tag = "paso-" + cuenta.Id;
            linea.Children.Add(boton);
        }
        return (linea, boton);
    }

    private void PasoSegundo()
    {
        Titulo(T.Pasos_Segundo);
        _paso.Children.Add(Parrafo(T.Pasos_SegundoTexto));
        var filas = new List<UIElement>();
        var pendientes = new List<string>();
        foreach (var c in VistaAjustes.Ordenar(_entorno.Cuentas, _almacen.Actuales).Where(c => c.App == AppDeCuenta.Claude && c.SegundoPlano is not null))
        {
            var nombre = _almacen.Actuales.De(c.Id)?.Nombre ?? c.NombrePorDefecto;
            var s = new Interruptor { Activo = c.SegundoPlano == true, Tag = "seg-" + c.Id };
            AutomationProperties.SetName(s, Idiomas.Con(T.Pasos_SegundoDe, nombre));
            var id = c.Id;
            s.Cambiado += (_, v) => _acciones.CambiarSegundoPlano?.Invoke(id, v);
            _filas.Add([s]);
            filas.Add(FilaDeLista("claude", nombre, s));
            if (c.SegundoPlanoPendiente && c.EstadoApp != EstadoApp.Cerrada) pendientes.Add(nombre);
        }
        _paso.Children.Add(Lista(filas));
        if (pendientes.Count > 0)
            _paso.Children.Add(Parrafo(pendientes.Count == 1 ? Idiomas.Con(T.Ajustes_SeGuardaAlCerrar, pendientes[0]) : T.Pasos_SeGuardaAlCerrarlas, "texto-suave"));
    }

    private void PasoIconos()
    {
        var ocultos = _almacen.Actuales.General.OcultarIconos;
        _paso.Children.Add(BarraDeMuestra(ocultos ? [] : ["claude", "antigravity", "gemini"], resaltar: false));
        Titulo(T.Pasos_Iconos);
        _paso.Children.Add(Parrafo(T.Pasos_IconosTexto));
        var s = new Interruptor { Activo = ocultos, Tag = "iconos" };
        AutomationProperties.SetName(s, T.Pasos_OcultarIconos);
        s.Cambiado += (_, v) => _almacen.Cambiar(a => a with { General = a.General with { OcultarIconos = v } });
        _filas.Add([s]);
        _paso.Children.Add(Lista([FilaDeLista(null, T.Pasos_OcultarIconos, s)]));
    }

    // ───── Piezas ─────

    private void Titulo(string texto)
    {
        _titulo.Text = texto;
        _titulo.Margen(null, "espaciado-2");
        _paso.Children.Add(_titulo);
    }

    private static TextBlock Parrafo(string texto, string color = "texto")
    {
        var t = Recursos.Texto(texto, "texto", color, recortar: false);
        t.TextWrapping = TextWrapping.Wrap;
        return t;
    }

    private static Fila Alerta(string texto)
    {
        var t = Parrafo(texto, "uso-ambar-texto");
        AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite);
        Fila.SetEncoger(t, true);
        var f = new Fila { Children = { new GlifoPixel("atencion"), t } };
        f.ConMedida(Fila.HuecoProperty, "indicador-hueco").Tinta("uso-ambar-texto");
        return f;
    }

    /// <summary>Una fila de la lista (<c>.pantalla-lista li</c>): el glifo de la app, el nombre y lo de la derecha.</summary>
    private static Fila FilaDeLista(string? app, string nombre, UIElement derecha)
    {
        var etiqueta = Recursos.Texto(nombre, "nombre");
        Fila.SetCrecer(etiqueta, true);
        Fila.SetEncoger(etiqueta, true);
        var f = new Fila();
        if (app is not null) f.Children.Add(new GlifoPixel(app));
        f.Children.Add(etiqueta);
        f.Children.Add(derecha);
        f.ConMedida(Fila.HuecoProperty, "cabecera-hueco").ConMedida(MinHeightProperty, "lista-fila").Margen("espaciado-4", null, "espaciado-4");
        return f;
    }

    /// <summary>La lista (<c>.pantalla-lista</c>): marco de tarjeta y una raya entre filas.</summary>
    private static UIElement Lista(IReadOnlyList<UIElement> filas)
    {
        var pila = new Pila();
        for (var i = 0; i < filas.Count; i++)
        {
            if (i > 0)
            {
                var raya = new Border();
                raya.ConPincel(Border.BackgroundProperty, "panel-borde").ConPixel(HeightProperty, "raya");
                pila.Children.Add(raya);
            }
            pila.Children.Add(filas[i]);
        }
        var marco = new FormaEscalonada { Pasos = 1, Child = pila };
        marco.ConPixel(FormaEscalonada.EscalonProperty, "tarjeta-escalon").ConPixel(FormaEscalonada.GrosorProperty, "tarjeta-marco")
            .ConPincel(FormaEscalonada.MarcoProperty, "tarjeta-marco").ConPincel(FormaEscalonada.FondoProperty, "tarjeta-fondo");
        marco.Margen(null, "espaciado-2");
        return marco;
    }

    /// <summary>
    /// La barra de tareas de muestra (<c>.pantalla-barra</c>), con su color de la bandeja (tray.barColors): la ^ de los
    /// ocultos, los iconos de las apps, el Clawd (resaltado si es de lo que se habla) y la hora.
    /// </summary>
    private Border BarraDeMuestra(IReadOnlyList<string> apps, bool resaltar)
    {
        var tema = ContextoDeVista.GetTema(this);
        var colores = ContextoDeVista.GetContrato(this)?.Bandeja.ColoresBarra;
        var fondo = colores?[tema == Tema.Oscuro ? Barra.Oscuro : Barra.Claro].ComoColor() ?? Color.FromRgb(0xEE, 0xED, 0xEB);
        var tinta = colores?[tema == Tema.Oscuro ? Barra.Claro : Barra.Oscuro].ComoColor() ?? Color.FromRgb(0x1F, 0x1F, 0x21);
        var fila = new Fila { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        fila.ConMedida(Fila.HuecoProperty, "espaciado-1");
        UIElement Hueco(UIElement x, string relleno = "espaciado-2")
        {
            var b = new Border { Child = x, VerticalAlignment = VerticalAlignment.Center };
            b.ConMedida(HeightProperty, "muestra-barra-boton-alto").ConMedida(MinWidthProperty, "muestra-barra-boton-ancho-min").Relleno(relleno, null, relleno);
            if (x is FrameworkElement fe) { fe.HorizontalAlignment = HorizontalAlignment.Center; fe.VerticalAlignment = VerticalAlignment.Center; }
            return b;
        }
        fila.Children.Add(Hueco(new GlifoPixel("chevron") { Volteo = true }));
        foreach (var a in apps) fila.Children.Add(Hueco(new GlifoPixel(a)));
        UIElement icono = MiniClawd();
        if (resaltar)
        {
            var marco = new FormaEscalonada { Pasos = 1, Child = icono };
            marco.ConPixel(FormaEscalonada.EscalonProperty, "ficha-escalon").ConPixel(FormaEscalonada.GrosorProperty, "control-marco")
                .ConPincel(FormaEscalonada.MarcoProperty, "foco").ConMedida(FrameworkElement.HeightProperty, "muestra-barra-boton-alto")
                .ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "espaciado-2").ConMedida(FormaEscalonada.RellenoDerechoProperty, "espaciado-2");
            marco.Fondo = new SolidColorBrush(fondo);
            icono = marco;
        }
        fila.Children.Add(resaltar ? icono : Hueco(icono));
        fila.Children.Add(Hueco(Recursos.Texto("12:41", recortar: false), "espaciado-3"));
        var barra = new CajaMuda { Child = fila, Background = new SolidColorBrush(fondo) };
        TextElement.SetForeground(barra, new SolidColorBrush(tinta));
        barra.ConMedida(HeightProperty, "muestra-barra-alto").Relleno("espaciado-2", null, "espaciado-2");
        return barra;
    }

    // El Clawd de la bandeja, en pequeño: el mini de la cabecera (el mismo personaje, en bucle).
    private Image MiniClawd()
    {
        var imagen = new ImagenMuda();
        imagen.Loaded += (_, _) =>
        {
            if (imagen.Source is not null || ContextoDeVista.GetArte(this) is not { } arte) return;
            var vivo = arte.CrearMiniClawd(VisualTreeHelper.GetDpi(this).DpiScaleX);
            _artes.Add(vivo);
            vivo.Mostrar(imagen);
        };
        return imagen;
    }

    private void SoltarArte()
    {
        foreach (var a in _artes) a.Dispose();
        _artes.Clear();
    }

    // ───── Teclado ─────

    private void AlPulsarTecla(object sender, KeyEventArgs e)
    {
        var foco = Keyboard.FocusedElement as DependencyObject;
        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            // En un nombre a medio escribir, Esc solo lo deshace.
            if (_cuentas.FirstOrDefault(f => ReferenceEquals(f.Campo, foco) && f.Campo.Text != f.Nombre) is { } escrita)
            {
                escrita.Campo.Text = escrita.Nombre;
                escrita.Campo.CaretIndex = escrita.Nombre.Length;
            }
            else _volver();
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.None || e.Key is not (Key.Up or Key.Down or Key.Left or Key.Right or Key.Home or Key.End)) return;
        if (foco is TextBox && e.Key is not (Key.Up or Key.Down)) return;
        // Desde el título del paso, ↓ va a lo primero del paso y ↑ a «Saltar».
        var (f, k) = (-1, 0);
        if (ReferenceEquals(foco, _titulo)) f = 0;
        else
            for (var i = 0; i < _filas.Count && f < 0; i++)
                for (var j = 0; j < _filas[i].Count; j++)
                    if (ReferenceEquals(_filas[i][j], foco)) { (f, k) = (i, j); break; }
        if (f < 0) return;
        e.Handled = true;
        var fila = _filas[f];
        Control? destino = e.Key switch
        {
            Key.Left or Key.Right when fila.Count > 1 && !ReferenceEquals(foco, _titulo) => fila[(k + (e.Key == Key.Right ? 1 : fila.Count - 1)) % fila.Count],
            Key.Home => _filas[0][0],
            Key.End => _filas[^1][^1],
            Key.Up when ReferenceEquals(foco, _titulo) => _filas[0][0],
            Key.Up when f > 0 => _filas[f - 1][Math.Min(k, _filas[f - 1].Count - 1)],
            Key.Down when ReferenceEquals(foco, _titulo) => _filas[1][0],
            Key.Down when f < _filas.Count - 1 => _filas[f + 1][Math.Min(k, _filas[f + 1].Count - 1)],
            _ => null,
        };
        if (destino is not null && !ReferenceEquals(destino, foco)) Navegacion.Enfocar(destino, true);
    }

    /// <summary>Una ilustración que el Narrador no ve, ni ella ni lo de dentro (<c>aria-hidden</c>).</summary>
    private sealed class CajaMuda : Border
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new Muda(this);

        private sealed class Muda(Border caja) : FrameworkElementAutomationPeer(caja)
        {
            protected override bool IsControlElementCore() => false;
            protected override bool IsContentElementCore() => false;
            protected override List<AutomationPeer>? GetChildrenCore() => null;
        }
    }
}
