using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Motor;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.Panel.Vistas;

/// <summary>
/// La tarjeta de una cuenta (pagina/20-panel.js, <c>tarjeta()</c>): repisa y marco escalonados, la sala del motor, la
/// fila del nombre (indicador, Gemini, «›» al pasar y «⋯»), la ficha, las sesiones o su línea y las filas de uso. Se
/// rehace solo cuando cambia lo que enseña (<see cref="ModeloDeTarjeta.Equivale"/>); la sala sigue viva entre cambios.
/// </summary>
public sealed class TarjetaDeCuenta : UserControl
{
    /// <summary>El grupo de la columna de etiquetas de uso: el ancho de la más larga de todo el panel (<c>--uso-etiqueta</c>).</summary>
    public const string GrupoEtiquetas = "EtiquetaDeUso";

    /// <summary>Lo mismo, para la columna del reinicio.</summary>
    public const string GrupoReinicios = "ReinicioDeUso";

    private readonly AccionesDelPanel _acciones;
    private readonly Action<TarjetaDeCuenta, FrameworkElement> _abrirMas;
    private readonly PasosDeCuenta _pasos;
    private readonly Action<string>? _abrirAjustes;
    private readonly FormaEscalonada _repisa = new() { Pasos = 2, IsHitTestVisible = false };
    private readonly FormaEscalonada _marco = new() { Pasos = 2, Cursor = Cursors.Hand };
    private readonly TranslateTransform _bajaRepisa = new();
    private readonly TranslateTransform _subeMarco = new();
    private readonly ImagenMuda _imagenSala = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly List<IReadOnlyList<Control>> _filas = [];
    private ISalaViva? _sala;
    private IDisposable? _salaMostrada;
    private BotonPixel? _nombre;
    private GlifoPixel? _ir;
    private SolidColorBrush? _parpadeo;
    private bool _pulsada;

    /// <param name="pasos">Quién hace lo que pide el botón de lo que le falta (sin ella, solo lo que hay en las acciones).</param>
    public TarjetaDeCuenta(ModeloDeTarjeta modelo, AccionesDelPanel acciones, Action<TarjetaDeCuenta, FrameworkElement> abrirMas,
        PasosDeCuenta? pasos = null, Action<string>? abrirAjustes = null)
    {
        _acciones = acciones;
        _abrirMas = abrirMas;
        _pasos = pasos ?? new PasosDeCuenta(acciones);
        _abrirAjustes = abrirAjustes;
        Focusable = false;
        IsTabStop = false;
        _repisa.RenderTransform = _bajaRepisa;
        _marco.RenderTransform = _subeMarco;
        _repisa.ConPincel(FormaEscalonada.FondoProperty, "tarjeta-repisa").ConPixel(FormaEscalonada.EscalonProperty, "tarjeta-escalon");
        _marco.ConPixel(FormaEscalonada.EscalonProperty, "tarjeta-escalon").ConPixel(FormaEscalonada.GrosorProperty, "tarjeta-marco")
            .ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "tarjeta-relleno-izquierda").ConMedida(FormaEscalonada.RellenoArribaProperty, "tarjeta-relleno-arriba")
            .ConMedida(FormaEscalonada.RellenoDerechoProperty, "tarjeta-relleno-derecha").ConMedida(FormaEscalonada.RellenoAbajoProperty, "tarjeta-relleno-abajo");
        Content = new Grid { Children = { _repisa, _marco } };

        MouseEnter += (_, _) => PonerEstado();
        MouseLeave += (_, _) => { _pulsada = false; PonerEstado(); };
        PreviewMouseLeftButtonDown += (_, _) => { _pulsada = true; PonerEstado(); };
        PreviewMouseLeftButtonUp += (_, _) => { _pulsada = false; PonerEstado(); };
        // Un clic en la tarjeta que no cae en un botón abre la cuenta (los botones se quedan su clic).
        _marco.MouseLeftButtonUp += (_, e) =>
        {
            if (e.Handled || Modelo is null) return;
            e.Handled = true;
            _acciones.AbrirCuenta?.Invoke(Modelo.Cuenta);
        };
        Loaded += (_, _) => { PonerSala(); PonerEstado(); };
        Unloaded += (_, _) => SoltarSala();
        Actualizar(modelo);
    }

    public ModeloDeTarjeta? Modelo { get; private set; }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        SoltarSala();
        PonerSala();
        PonerEstado();
    }

    /// <summary>
    /// Lo enfocable por filas, para las flechas del panel: la fila del nombre (nombre, Gemini, «⋯»), cada sesión y el
    /// botón de iniciar sesión.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<Control>> Filas => _filas;

    /// <summary>El botón del nombre: lo que se enfoca de la tarjeta (Inicio, Fin, la píldora de límite).</summary>
    public Control? Nombre => _nombre;

    /// <summary>La primera sesión que te espera (la píldora «te espera» lleva aquí).</summary>
    public Control? SesionQueEspera { get; private set; }

    /// <summary>Enseña <paramref name="modelo"/>; no hace nada si pinta lo mismo que lo que hay.</summary>
    public void Actualizar(ModeloDeTarjeta modelo)
    {
        if (modelo.Equivale(Modelo))
        {
            Modelo = modelo;
            _sala?.Cambiar(modelo.Cuenta);
            return;
        }
        var conFoco = IsKeyboardFocusWithin ? Keyboard.FocusedElement as FrameworkElement : null;
        var donde = conFoco is null ? null : Ubicar(conFoco);
        var eraEspera = Modelo?.Ficha == FichaDeTarjeta.Espera;
        Modelo = modelo;
        Construir(modelo);
        if (_sala is { } s && s.Sala != modelo.Cuenta.Sala) SoltarSala();
        if (IsLoaded) PonerSala();
        _sala?.Cambiar(modelo.Cuenta);
        PonerEstado();
        if (donde is { } d) Reenfocar(d);
        if (!eraEspera && modelo.Ficha == FichaDeTarjeta.Espera && IsVisible) Parpadear();
    }

    /// <summary>
    /// El marco de la que te espera parpadea tres veces (<c>espera-parpadeo</c>): al abrir el panel y al empezar a
    /// esperar. Sin movimiento, no.
    /// </summary>
    public void Parpadear()
    {
        if (Modelo?.Ficha != FichaDeTarjeta.Espera || !ContextoDeVista.GetConMovimiento(this)) return;
        if (Movimientos.De(this, "espera-parpadeo") is not { } m || m.Duracion <= TimeSpan.Zero) return;
        if (Recursos.BuscarPincel(this, "espera-marco") is not SolidColorBrush a || Recursos.BuscarPincel(this, "tarjeta-marco") is not SolidColorBrush b) return;
        _parpadeo = new SolidColorBrush(a.Color);
        var anim = new ColorAnimationUsingKeyFrames
        {
            Duration = m.Duracion,
            RepeatBehavior = new RepeatBehavior(Math.Max(1, m.Repeticiones)),
            FillBehavior = FillBehavior.Stop,
        };
        // Un solo salto a mitad de ciclo, como el 50 % del @keyframes de la página.
        anim.KeyFrames.Add(new DiscreteColorKeyFrame(a.Color, KeyTime.FromPercent(0)));
        anim.KeyFrames.Add(new DiscreteColorKeyFrame(b.Color, KeyTime.FromPercent(0.5)));
        var pincel = _parpadeo;
        anim.Completed += (_, _) => { if (ReferenceEquals(_parpadeo, pincel)) { _parpadeo = null; PonerEstado(); } };
        _marco.Marco = pincel;
        pincel.BeginAnimation(SolidColorBrush.ColorProperty, anim);
    }

    private void Construir(ModeloDeTarjeta m)
    {
        var c = m.Cuenta;
        var espera = m.Ficha == FichaDeTarjeta.Espera;
        _filas.Clear();
        SesionQueEspera = null;
        if (_nombre is not null)
        {
            _nombre.FocoVisibleCambiado -= AlCambiarFoco;
            _nombre.EstadoCambiado -= AlCambiarFoco;
        }

        // La sala: marco de escena con las esquinas cortadas un escalón.
        if (_imagenSala.Parent is FormaEscalonada anterior) anterior.Child = null;
        var dio = new FormaEscalonada { Pasos = 1, Child = _imagenSala, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        dio.ConPincel(FormaEscalonada.FondoProperty, "escena-marco").ConPixel(FormaEscalonada.EscalonProperty, "escena-marco")
            .ConPixel(FormaEscalonada.RellenoIzquierdoProperty, "escena-marco").ConPixel(FormaEscalonada.RellenoArribaProperty, "escena-marco")
            .ConPixel(FormaEscalonada.RellenoDerechoProperty, "escena-marco").ConPixel(FormaEscalonada.RellenoAbajoProperty, "escena-marco");

        // La fila del nombre.
        _nombre = Botones.Nombre(c.Nombre);
        _nombre.Focusable = true;
        AutomationProperties.SetName(_nombre, m.NombreAccesible);
        AutomationProperties.SetHelpText(_nombre, m.Descripcion);
        _nombre.Click += (_, _) => _acciones.AbrirCuenta?.Invoke(c);
        _nombre.FocoVisibleCambiado += AlCambiarFoco;
        Fila.SetEncoger(_nombre, true);
        var nm = new Fila { Children = { _nombre } };
        nm.ConMedida(Fila.HuecoProperty, "nombre-hueco").ConMedida(HeightProperty, "fila-nombre");
        var fila = new List<Control> { _nombre };
        if (m.Indicador is { } ind)
        {
            var i = new Fila { ToolTip = ind.Tooltip, Children = { new GlifoPixel(ind.Glifo) } };
            i.ConMedida(Fila.HuecoProperty, "indicador-hueco").Tinta(ColorDeClase(ind.Clase));
            if (ind.Cuantas > 1) i.Children.Add(Recursos.Texto("×" + ind.Cuantas, "cifra", recortar: false));
            nm.Children.Add(i);
        }
        var hueco = new FrameworkElement();
        Fila.SetEstirar(hueco, true);
        nm.Children.Add(hueco);
        if (c.Gemini)
        {
            var gem = Botones.DeTarjeta(Botones.Glifo("gemini"), espera);
            gem.ToolTip = T.Tarjeta_AbrirGemini;
            AutomationProperties.SetName(gem, T.Tarjeta_AbrirGemini);
            gem.Click += (_, _) => _acciones.AbrirGemini?.Invoke();
            nm.Children.Add(gem);
            fila.Add(gem);
        }
        _ir = new GlifoPixel("flecha") { Visibility = Visibility.Hidden };
        _ir.Tinta("texto-tenue");
        nm.Children.Add(_ir);
        if (!c.Terminal)
        {
            var mas = Botones.DeTarjeta(Botones.Glifo("puntos"), espera);
            mas.ToolTip = T.Tarjeta_MasAcciones;
            AutomationProperties.SetName(mas, Idiomas.Con(T.Tarjeta_MasAccionesDe, c.Nombre));
            mas.Margen(derecha: "sesion-relleno", negativo: true);
            mas.Click += (_, _) => _abrirMas(this, mas);
            nm.Children.Add(mas);
            fila.Add(mas);
        }
        _filas.Add(fila);

        var info = new Pila { Children = { nm } };
        info.ConMedida(Pila.HuecoProperty, "info-hueco");
        Fila.SetEstirar(info, true);
        if (m.Ficha != FichaDeTarjeta.Ninguna) info.Children.Add(Ficha(m));
        if (!m.Sesiones.IsDefaultOrEmpty)
        {
            var ses = new Pila();
            ses.Margen("sesion-relleno", null, "sesion-relleno", null, negativo: true);
            foreach (var s in m.Sesiones)
            {
                var b = Sesion(c, s, espera);
                ses.Children.Add(b);
                _filas.Add([b]);
                if (s.Clase == ClaseDeSesion.Espera) SesionQueEspera ??= b;
            }
            info.Children.Add(ses);
        }
        else if (m.OfreceComplemento && _abrirAjustes is { } ajustes)
        {
            // Sin el complemento no llega ninguna conversación: el botón lleva a su fila de Ajustes, que explica qué instala.
            var t = Recursos.Texto(T.Tarjeta_SesionesSinInstalar, color: "texto-suave");
            Fila.SetEncoger(t, true);
            var b = Botones.Enlace(T.Tarjeta_Instalar);
            AutomationProperties.SetName(b, T.Tarjeta_InstalarNombre);
            b.ToolTip = T.Tarjeta_InstalarAyuda;
            b.Click += (_, _) => ajustes(c.Id);
            var f = new Fila { Children = { t, b } };
            f.ConMedida(Fila.HuecoProperty, "espaciado-3").ConMedida(HeightProperty, "sesion-alto");
            info.Children.Add(f);
            _filas.Add([b]);
        }
        else if (m.Linea is { } linea)
        {
            var t = Recursos.Texto(linea, color: "texto-suave");
            t.ConMedida(HeightProperty, "sesion-alto").ConMedida(TextBlock.LineHeightProperty, "sesion-alto");
            info.Children.Add(t);
        }

        // La fila «Terminal» no tiene habitación: solo el nombre y sus sesiones.
        var top = c.Terminal ? new Fila { Children = { info } } : new Fila { Children = { dio, info } };
        top.ConMedida(Fila.HuecoProperty, "escena-hueco");
        var cuerpo = new Pila { Children = { top } };
        var uso = Uso(m, c);
        if (uso.Children.Count > 0) cuerpo.Children.Add(uso);
        _marco.Child = cuerpo;
        _marco.ToolTip = m.Tooltip;
        _nombre.EstadoCambiado += AlCambiarFoco;
    }

    private static FrameworkElement Ficha(ModeloDeTarjeta m)
    {
        var limite = m.Ficha == FichaDeTarjeta.Limite;
        var contenido = Botones.GlifoYTexto(limite ? "ficha-limite" : "ficha-espera", Recursos.Texto(m.FichaTexto ?? "", "ficha", recortar: false), "ficha-hueco");
        var f = new FormaEscalonada { Pasos = 1, Child = contenido, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = m.FichaTooltip };
        f.ConPincel(FormaEscalonada.FondoProperty, limite ? "ficha-limite-fondo" : "ficha-espera-fondo").ConPixel(FormaEscalonada.EscalonProperty, "ficha-escalon")
            .ConMedida(HeightProperty, "ficha-alto").ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "ficha-relleno-izquierda")
            .ConMedida(FormaEscalonada.RellenoDerechoProperty, "ficha-relleno-derecha");
        f.Tinta(limite ? "ficha-limite-texto" : "ficha-espera-texto");
        return f;
    }

    private BotonPixel Sesion(Cuenta c, ModeloDeSesion s, bool tarjetaEspera)
    {
        var marcador = new Border { Child = new GlifoPixel(s.Glifo), Background = null };
        marcador.ConMedida(WidthProperty, "sesion-marcador").Tinta(ColorDeClase(s.Clase));
        var titulo = Recursos.Texto(s.Titulo);
        Fila.SetEstirar(titulo, true);
        Fila.SetEncoger(titulo, true);
        var derecha = s.Clase == ClaseDeSesion.Espera
            ? Recursos.Texto(s.Derecha, "ficha", "sesion-espera-texto", recortar: false)
            : Recursos.Texto(s.Derecha, "reinicio", "texto-suave", recortar: false);
        var contenido = new Fila { Children = { marcador, titulo, derecha } };
        contenido.ConMedida(Fila.HuecoProperty, "sesion-hueco");
        var b = Botones.Sesion(contenido, tarjetaEspera);
        b.ToolTip = s.Tooltip;
        AutomationProperties.SetName(b, s.NombreAccesible);
        var sesion = c.Sesiones.FirstOrDefault(x => x.Id == s.Id);
        b.Click += (_, _) =>
        {
            if (sesion is not null && _acciones.AbrirSesion is { } abrir) abrir(c, sesion);
            else _acciones.AbrirCuenta?.Invoke(c);
        };
        return b;
    }

    private Pila Uso(ModeloDeTarjeta m, Cuenta c)
    {
        var uso = new Pila();
        uso.Margen(arriba: "uso-arriba");
        foreach (var u in m.Uso) uso.Children.Add(new FilaDeUso(u));
        if (c.NotaUso is { Length: > 0 } nota)
        {
            var t = Recursos.Texto(nota, color: "texto-suave");
            t.ConMedida(HeightProperty, "uso-fila").ConMedida(TextBlock.LineHeightProperty, "uso-fila");
            uso.Children.Add(t);
        }
        if (m.Aviso is { } aviso)
        {
            var t = Recursos.Texto(aviso.Texto, "ficha");
            var f = Botones.GlifoYTexto("atencion", t, "uso-glifo-hueco");
            f.ToolTip = aviso.Motivo;
            f.ConMedida(HeightProperty, "uso-fila").Tinta("uso-ambar-texto");
            uso.Children.Add(f);
        }
        if (m.Paso is { } paso) uso.Children.Add(Paso(paso, c));
        return uso;
    }

    // Lo que le falta a la cuenta, en las líneas que haga falta, y el botón que la hace avanzar.
    private Fila Paso(ModeloDePaso paso, Cuenta c)
    {
        var texto = Recursos.Texto(paso.Texto, color: "texto-suave", recortar: false);
        texto.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(texto, AutomationLiveSetting.Polite);
        var f = new Fila { ToolTip = paso.Motivo.Length > 0 ? paso.Motivo : null };
        f.ConMedida(Fila.HuecoProperty, "uso-hueco").ConMedida(MinHeightProperty, "uso-fila");
        if (paso.Glifo is { } glifo) f.Children.Add(PasosDeCuenta.Glifo(glifo));
        Fila.SetEstirar(texto, true);
        Fila.SetEncoger(texto, true);
        f.Children.Add(texto);
        if (_pasos.Boton(paso, c) is { } b)
        {
            f.Children.Add(b);
            _filas.Add([b]);
        }
        return f;
    }

    /// <summary>El color del glifo de una sesión o del indicador (<c>.work</c>, <c>.ag</c>, <c>.wait</c>, <c>.free</c>, <c>.done</c>).</summary>
    public static string ColorDeClase(ClaseDeSesion clase) => clase switch
    {
        ClaseDeSesion.Trabajando => "sesion-trabajando",
        ClaseDeSesion.Antigravity => "sesion-antigravity",
        ClaseDeSesion.Espera => "sesion-espera",
        ClaseDeSesion.Libre => "texto-tenue",
        _ => "texto-suave",
    };

    private void AlCambiarFoco(object? sender, EventArgs e) => PonerEstado();

    /// <summary>Colores, «›» y la subida de la tarjeta según el ratón, el pulsado y el foco del nombre.</summary>
    private void PonerEstado()
    {
        if (Modelo is not { } m) return;
        var espera = m.Ficha == FichaDeTarjeta.Espera;
        var encima = IsMouseOver;
        var foco = _nombre?.FocoVisible == true;
        _marco.ConPincel(FormaEscalonada.FondoProperty, espera ? (encima ? "tarjeta-espera-hover" : "tarjeta-espera-fondo") : (encima ? "tarjeta-hover" : "tarjeta-fondo"));
        if (foco || _parpadeo is null)
        {
            _parpadeo = null;
            _marco.ConPincel(FormaEscalonada.MarcoProperty, foco ? "foco" : espera ? "espera-marco" : "tarjeta-marco");
        }
        if (_ir is not null) _ir.Visibility = encima || foco ? Visibility.Visible : Visibility.Hidden;
        Alzar();
    }

    // La tarjeta sube al pasar y baja al pulsar (píxeles enteros, sin transición); la repisa se queda donde está. Se
    // repite al colocar: las medidas salen de los recursos, que solo se leen ya dentro del árbol y cambian con el DPI.
    private void Alzar()
    {
        var encima = IsMouseOver;
        var alza = Recursos.BuscarMedida(this, "tarjeta-alza");
        _subeMarco.Y = _pulsada && encima ? alza : encima ? -alza : 0;
        _bajaRepisa.Y = Recursos.BuscarPixel(this, "tarjeta-repisa");
    }

    protected override Size ArrangeOverride(Size arrangeBounds)
    {
        Alzar();
        return base.ArrangeOverride(arrangeBounds);
    }

    /// <summary>Crea la sala si aún no está (al cargarse; las capturas fuera de pantalla lo piden a mano).</summary>
    internal void PonerSala()
    {
        if (_sala is not null || Modelo is null || Modelo.Cuenta.Terminal || ContextoDeVista.GetArte(this) is not { } arte) return;
        _sala = arte.CrearSala(Modelo.Cuenta.Sala, VisualTreeHelper.GetDpi(this).DpiScaleX);
        _sala.Cambiar(Modelo.Cuenta);
        _salaMostrada = _sala.Mostrar(_imagenSala);
    }

    private void SoltarSala()
    {
        _salaMostrada?.Dispose();
        _salaMostrada = null;
        _sala?.Dispose();
        _sala = null;
        _imagenSala.Source = null;
    }

    // Dónde estaba el foco (fila y columna), para dejarlo en el mismo sitio tras rehacer la tarjeta.
    private (int Fila, int Columna)? Ubicar(FrameworkElement e)
    {
        for (var f = 0; f < _filas.Count; f++)
            for (var k = 0; k < _filas[f].Count; k++)
                if (ReferenceEquals(_filas[f][k], e)) return (f, k);
        return null;
    }

    private void Reenfocar((int Fila, int Columna) d)
    {
        if (_filas.Count == 0) return;
        var fila = _filas[Math.Min(d.Fila, _filas.Count - 1)];
        var control = fila[Math.Min(d.Columna, fila.Count - 1)];
        var visible = EntradaReciente.EsTeclado;
        control.Focus();
        if (control is BotonPixel b) b.MostrarFoco(visible);
    }
}

/// <summary>
/// Una fila de uso (<c>.u</c>): etiqueta, barra, cifra y reinicio. Para el Narrador es un medidor con su nombre y el
/// texto entero del valor («62 % usado, alto, se reinicia hoy a las 14:21»).
/// </summary>
public sealed class FilaDeUso : Grid
{
    public FilaDeUso(ModeloDeUso u)
    {
        Modelo = u;
        ToolTip = u.Tooltip;
        this.ConMedida(HeightProperty, "uso-fila");
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = TarjetaDeCuenta.GrupoEtiquetas });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        // Un mínimo y no una medida fija: con la letra más grande (Accesibilidad) crece, a la vez en todas las filas.
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = TarjetaDeCuenta.GrupoReinicios });

        var etiqueta = Recursos.Texto(u.Etiqueta, "etiqueta", "texto-suave", recortar: false);
        etiqueta.VerticalAlignment = VerticalAlignment.Center;
        etiqueta.Margen(derecha: "uso-hueco");
        Children.Add(etiqueta);

        var barra = new BarraDeUso { Fraccion = u.Fraccion, Nivel = u.Nivel, VerticalAlignment = VerticalAlignment.Center };
        barra.ConMedida(MinWidthProperty, "barra-min");
        SetColumn(barra, 1);
        Children.Add(barra);

        var valor = new Fila { HorizontalAlignment = HorizontalAlignment.Right };
        valor.ConMedida(Fila.HuecoProperty, "uso-glifo-hueco");
        if (u.GlifoNivel is { } g) valor.Children.Add(new GlifoPixel(g));
        valor.Children.Add(Recursos.Texto(u.Cifra, "cifra", recortar: false));
        var celdaValor = new Border { Child = valor };
        celdaValor.ConMedida(WidthProperty, "uso-valor-ancho").Margen(izquierda: "uso-hueco");
        celdaValor.Tinta(u.SinDato ? "texto-suave" : u.Nivel switch { NivelDeUso.Rojo => "uso-rojo-texto", NivelDeUso.Ambar => "uso-ambar-texto", _ => "uso-madera-texto" });
        SetColumn(celdaValor, 2);
        Children.Add(celdaValor);

        var reinicio = new Fila { ClipToBounds = true };
        reinicio.ConMedida(Fila.HuecoProperty, "uso-glifo-hueco");
        if (u.ReinicioCorto is { } corto)
        {
            reinicio.Children.Add(new GlifoPixel("reinicio").Tinta("texto-tenue"));
            reinicio.Children.Add(Recursos.Texto(corto, "reinicio", "texto-suave"));
        }
        else if (u.SinEmpezar) reinicio.Children.Add(Recursos.Texto(T.Uso_SinEmpezar, "reinicio", "texto-suave"));
        var celdaReinicio = new Border { Child = reinicio };
        celdaReinicio.ConMedida(MinWidthProperty, "uso-reinicio-ancho").Margen(izquierda: "uso-hueco");
        SetColumn(celdaReinicio, 3);
        Children.Add(celdaReinicio);
    }

    public ModeloDeUso Modelo { get; }

    protected override AutomationPeer OnCreateAutomationPeer() => new Medidor(this);

    /// <summary>Un medidor de solo lectura: nombre, valor de 0 a 100 y el texto entero.</summary>
    private sealed class Medidor(FilaDeUso fila) : FrameworkElementAutomationPeer(fila), IRangeValueProvider, IValueProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ProgressBar;
        protected override string GetClassNameCore() => nameof(FilaDeUso);
        protected override string GetNameCore() => fila.Modelo.Etiqueta;
        protected override List<AutomationPeer>? GetChildrenCore() => null;
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
        public override object? GetPattern(PatternInterface p) => p is PatternInterface.RangeValue or PatternInterface.Value ? this : base.GetPattern(p);

        double IRangeValueProvider.Value => fila.Modelo.Porcentaje ?? 0;
        bool IRangeValueProvider.IsReadOnly => true;
        double IRangeValueProvider.Maximum => 100;
        double IRangeValueProvider.Minimum => 0;
        double IRangeValueProvider.LargeChange => 0;
        double IRangeValueProvider.SmallChange => 0;
        void IRangeValueProvider.SetValue(double value) => throw new InvalidOperationException("Solo lectura");
        string IValueProvider.Value => fila.Modelo.TextoAccesible;
        bool IValueProvider.IsReadOnly => true;
        void IValueProvider.SetValue(string value) => throw new InvalidOperationException("Solo lectura");
    }
}

/// <summary>Una imagen que el Narrador no ve (la sala y el mini Clawd son decoración: <c>aria-hidden</c>).</summary>
public sealed class ImagenMuda : Image
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Muda(this);

    private sealed class Muda(Image imagen) : ImageAutomationPeer(imagen)
    {
        protected override bool IsControlElementCore() => false;
        protected override bool IsContentElementCore() => false;
    }
}