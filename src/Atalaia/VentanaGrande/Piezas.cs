using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Panel.Vistas;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas.Primitivas;

namespace Atalaia.VentanaGrande;

// Las piezas de los carteles y del tablón, con las primitivas del panel. Las medidas, en DIP, son las de
// design/ventana/a-aldea.css y base/ui.css.
internal static class Piezas
{
    public static TextBlock Texto(string texto, string fuente = "texto", string? color = null, bool recortar = true) => Recursos.Texto(texto, fuente, color, recortar);

    /// <summary>Un texto que baja de línea si no cabe.</summary>
    public static TextBlock Parrafo(string texto, string? color = null)
    {
        var t = Texto(texto, "texto", color, recortar: false);
        t.TextWrapping = TextWrapping.Wrap;
        return t;
    }

    public static T Alto<T>(this T e, double alto) where T : FrameworkElement
    {
        e.Height = alto;
        return e;
    }

    public static T Aparte<T>(this T e, double izquierda = 0, double arriba = 0, double derecha = 0, double abajo = 0) where T : FrameworkElement
    {
        e.Margin = new Thickness(izquierda, arriba, derecha, abajo);
        return e;
    }

    private static Fila FilaDe(double hueco, params UIElement[] hijos)
    {
        var f = new Fila { Hueco = hueco };
        foreach (var h in hijos) f.Children.Add(h);
        return f;
    }

    /// <summary>El estado de una cuenta: en ficha si te espera o está en el límite; si no, su glifo y su letra.</summary>
    public static FrameworkElement Estado(EstadoDicho e)
    {
        if (e.Tono is TonoDeEstado.Espera or TonoDeEstado.Limite)
        {
            var limite = e.Tono == TonoDeEstado.Limite;
            var f = new FormaEscalonada { Pasos = 1, Child = Botones.GlifoYTexto(e.Glifo!, Texto(e.Texto, "ficha", recortar: false), "ficha-hueco"), VerticalAlignment = VerticalAlignment.Center };
            f.ConPincel(FormaEscalonada.FondoProperty, limite ? "ficha-limite-fondo" : "ficha-espera-fondo").ConPixel(FormaEscalonada.EscalonProperty, "ficha-escalon")
                .ConMedida(FrameworkElement.HeightProperty, "ficha-alto").ConMedida(FormaEscalonada.RellenoIzquierdoProperty, "ficha-relleno-izquierda")
                .ConMedida(FormaEscalonada.RellenoDerechoProperty, "ficha-relleno-derecha").Tinta(limite ? "ficha-limite-texto" : "ficha-espera-texto");
            return f;
        }
        var trabaja = e.Tono != TonoDeEstado.Suave;
        var texto = Texto(e.Texto, trabaja ? "ficha" : "texto", recortar: false);
        var r = e.Glifo is { } g ? FilaDe(5, new GlifoPixel(g), texto) : FilaDe(5, texto);
        return r.Alto(20).Tinta(e.Tono switch { TonoDeEstado.Claude => "sesion-trabajando", TonoDeEstado.Antigravity => "sesion-antigravity", _ => "texto-suave" });
    }

    /// <summary>El nombre de la cuenta y su estado, cada uno a un lado.</summary>
    public static Fila Cabecera(string nombre, EstadoDicho estado, double alto)
    {
        var n = Texto(nombre, "nombre");
        Fila.SetEstirar(n, true);
        Fila.SetEncoger(n, true);
        return FilaDe(6, n, Estado(estado)).Alto(alto);
    }

    /// <summary>Un renglón de sesión: glifo, título y a la derecha lo que hace; debajo, si toca, dónde y desde cuándo.</summary>
    public static FrameworkElement Renglon(Renglon r, double alto = Trazado.AltoDeSesion)
    {
        var marca = new Border { Child = new GlifoPixel(r.Glifo), Width = 14 }.Tinta(r.Tinta);
        var titulo = Texto(r.Titulo, color: r.Pasado ? "texto-suave" : null);
        Fila.SetEstirar(titulo, true);
        Fila.SetEncoger(titulo, true);
        var fila = FilaDe(4, marca, titulo).Alto(alto);
        if (r.Derecha.Length > 0) fila.Children.Add(r.Espera ? Texto(r.Derecha, "ficha", "sesion-espera-texto", recortar: false) : Texto(r.Derecha, "reinicio", "texto-suave", recortar: false));
        if (r.Mas > 0) fila.Children.Add(Texto("+" + r.Mas, "texto", "texto-suave", recortar: false));
        if (r.Detalle is not { } detalle) return fila;
        var debajo = Texto(detalle, color: "texto-suave").Alto(Trazado.AltoDeDetalle).Aparte(18);
        // En el cartel estrecho lo que hace va delante del sitio: «te pregunta», tan claro como a la derecha
        if (r.Espera && r.Derecha.Length == 0 && detalle.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var corte)
        {
            var pide = new Run(detalle[..corte]) { FontWeight = FontWeights.SemiBold };
            pide.SetResourceReference(TextElement.ForegroundProperty, NombresDeRecurso.Pincel("sesion-espera-texto"));
            debajo.Inlines.Clear();
            debajo.Inlines.Add(pide);
            debajo.Inlines.Add(new Run(detalle[corte..]));
        }
        return new StackPanel { Children = { fila, debajo } };
    }

    /// <summary>Las barras de uso, con las columnas a la par.</summary>
    /// <param name="seguidas">Todas en una fila (el cartel bajo y estrecho).</param>
    public static Grid Usos(IReadOnlyList<ModeloDeUso> uso, bool conReinicio, double alto, bool seguidas = false)
    {
        var g = new Grid();
        const double hueco = 7;
        for (var i = 0; i < uso.Count; i++)
        {
            var u = uso[i];
            var (fila, col) = seguidas ? (0, i * 3) : (i, 0);
            if (seguidas || i == 0)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 24 });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                if (conReinicio) g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            }
            if (!seguidas || i == 0) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(alto) });
            Poner(Texto(u.Etiqueta, "etiqueta", "texto-suave", recortar: false).Aparte(seguidas && i > 0 ? 13 : 0), 0);
            Poner(new BarraDeUso { Fraccion = u.Fraccion, Nivel = u.Nivel, VerticalAlignment = VerticalAlignment.Center }.Aparte(hueco), 1);
            var v = Texto(u.Cifra, u.SinDato ? "texto" : "cifra", u.SinDato ? "texto-suave" : u.Nivel switch
            {
                NivelDeUso.Rojo => "uso-rojo-texto",
                NivelDeUso.Ambar => "uso-ambar-texto",
                _ => "uso-madera-texto",
            }, recortar: false).Aparte(hueco);
            v.HorizontalAlignment = HorizontalAlignment.Right;
            Poner(v, 2);
            if (conReinicio)
            {
                var r = u.ReinicioCorto is { } corto ? FilaDe(4, new GlifoPixel("reinicio"), Texto(corto, "reinicio", recortar: false)) : u.SinEmpezar ? FilaDe(0, Texto(T.Uso_SinEmpezar, recortar: false)) : null;
                if (r is not null)
                {
                    r.HorizontalAlignment = HorizontalAlignment.Left;
                    Poner(r.Tinta("texto-suave").Aparte(hueco), 3);
                }
            }
            void Poner(UIElement e, int c)
            {
                Grid.SetRow(e, fila);
                Grid.SetColumn(e, col + c);
                g.Children.Add(e);
            }
        }
        return g;
    }

    /// <summary>La gráfica de las últimas 24 h con su pie, para un cartel.</summary>
    public static FrameworkElement GraficaDeCartel(int?[] valores, double ancho, int alto, double pui)
    {
        var w = (int)Math.Floor(ancho / pui);
        var pie = new Grid { Height = 16, Children = { Texto(T.Aldea_Ultimas24h, color: "texto-suave"), Texto(T.Tiempo_Ahora, color: "texto-suave") } };
        ((TextBlock)pie.Children[1]).HorizontalAlignment = HorizontalAlignment.Right;
        return new StackPanel { Width = w * pui, HorizontalAlignment = HorizontalAlignment.Left, Children = { new GraficaDeUso(valores, w, alto, pui), pie } };
    }

    /// <summary>El contenido de un cartel, en la caja que le deja la madera.</summary>
    public static FrameworkElement Cartel(ModeloDeCartel m, PixelDeAldea px)
    {
        var p = px.Arte;
        var ancho = m.Sitio.W * p - 4 * p - 10;
        var arriba = new StackPanel();
        var abajo = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        var caja = new Grid();
        var fila = m.Reparto == Reparto.Fila;
        if (m.Reparto == Reparto.AlLado)
        {
            arriba.Children.Add(Texto(m.Nombre, "nombre").Alto(Trazado.AltoDeNombre));
            var e = Estado(m.Estado);
            e.HorizontalAlignment = HorizontalAlignment.Left;
            arriba.Children.Add(new Border { Height = Trazado.AltoDeEstado, Child = e });
            e.VerticalAlignment = VerticalAlignment.Top;
        }
        else arriba.Children.Add(Cabecera(m.Nombre, m.Estado, fila ? Trazado.AltoDeCabecera : 21));
        foreach (var r in m.Sesiones) arriba.Children.Add(Renglon(r));
        if (m.SinSesiones is { } nada) arriba.Children.Add(FilaDe(0, Texto(nada, color: "texto-suave")).Alto(Trazado.AltoDeSesion));
        if (m.Otras is { } otras) arriba.Children.Add(Texto(otras, color: "texto-suave").Alto(Trazado.AltoDeDetalle).Aparte(18));
        foreach (var r in m.Antes) arriba.Children.Add(Renglon(r));

        var usos = Usos(m.Uso, m.ConReinicio, Trazado.AltoDeUso, seguidas: m.Reparto == Reparto.Bajo && !m.Amplio);
        var grafica = m.AltoDeGrafica > 0 ? GraficaDeCartel(m.Dia, ancho - 4, m.AltoDeGrafica, px.Interfaz) : null;
        if (fila)
        {
            abajo.Children.Add(usos.Aparte(0, 4));
            if (grafica is not null) abajo.Children.Add(grafica.Aparte(0, 7));
            caja.Children.Add(abajo);
        }
        else
        {
            arriba.Children.Add(m.Reparto == Reparto.AlLado ? usos.Aparte(0, Trazado.HuecoDeUso) : usos);
            if (grafica is not null) arriba.Children.Add(grafica.Aparte(0, 8));
        }
        caja.Children.Add(arriba);
        return caja.Aparte(2 * p + 5, 2 * p + 3, 2 * p + 5, fila ? 2 * p + 2 : 0);
    }

    /// <summary>Una hoja clavada en el tablón, con su chincheta.</summary>
    public static Grid Papel(UIElement contenido, uint chincheta, double pui, string marco = "escena-marco")
    {
        var hoja = new FormaEscalonada { Pasos = 1, Child = contenido, RellenoIzquierdo = 12, RellenoArriba = 10, RellenoDerecho = 12, RellenoAbajo = 8 };
        hoja.ConPincel(FormaEscalonada.FondoProperty, "tarjeta-fondo").ConPincel(FormaEscalonada.MarcoProperty, marco)
            .ConPixel(FormaEscalonada.GrosorProperty, "escena-marco").ConPixel(FormaEscalonada.EscalonProperty, "escena-marco");
        return new Grid { Children = { hoja, Chincheta(chincheta, pui) } };
    }

    /// <summary>Una hoja que se pulsa entera (los avisos).</summary>
    public static Grid PapelPulsable(BotonPixel boton, bool espera, uint chincheta, double pui)
    {
        boton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        boton.Padding = new Thickness(14, 12, 14, 10);
        boton.ConPincel(BotonPixel.FondoProperty, espera ? "tarjeta-espera-fondo" : "tarjeta-fondo").ConPincel(BotonPixel.FondoEncimaProperty, espera ? "tarjeta-espera-hover" : "tarjeta-hover")
            .ConPincel(BotonPixel.MarcoProperty, espera ? "espera-marco" : "uso-rojo-medio").ConPixel(BotonPixel.GrosorMarcoProperty, "escena-marco").ConPixel(BotonPixel.EscalonProperty, "escena-marco");
        ConFoco(boton);
        return new Grid { Children = { boton, Chincheta(chincheta, pui) } };
    }

    public static T ConFoco<T>(T boton) where T : BotonPixel
    {
        boton.ConPixel(BotonPixel.GrosorFocoProperty, "foco-grosor").ConPincel(BotonPixel.ColorFocoProperty, "foco");
        boton.Cursor = Cursors.Hand;
        return boton;
    }

    private static Image Chincheta(uint c, double pui)
    {
        const uint O = Dibujos.O;
        var L = new Lienzo(5, 6);
        L.R(1, 0, 3, 1, O).R(0, 1, 5, 3, O).R(1, 4, 3, 1, O).P(2, 5, O).R(1, 1, 3, 3, c).P(1, 1, Dibujos.Mezcla(c, 0xFFFFFF, 0.55)).P(3, 3, Dibujos.Mezcla(c, O, 0.3));
        var i = new ImagenMuda
        {
            Source = EnMapa(L), Width = 5 * pui, Height = 6 * pui, Stretch = Stretch.Fill, IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -7, 0, 0),
        };
        RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.NearestNeighbor);
        return i;
    }

    public static BitmapSource EnMapa(Lienzo L)
    {
        var mapa = BitmapSource.Create(L.W, L.H, 96, 96, PixelFormats.Pbgra32, null, L.Px, L.W * 4);
        mapa.Freeze();
        return mapa;
    }
}

/// <summary>
/// Una gráfica de uso en píxel: una columna por dato, del color de su nivel (<c>AL.grafica</c> del boceto). Lo que no se
/// sabe queda en blanco.
/// </summary>
internal sealed class GraficaDeUso : FrameworkElement
{
    private const string Prefijo = "grafica-";

    private static readonly DependencyProperty[] Pinceles =
        [.. new[] { "tarjeta-marco", "texto-tenue", "uso-madera-medio", "uso-madera-alto", "uso-ambar-medio", "uso-ambar-alto", "uso-rojo-medio", "uso-rojo-alto" }.Select(id =>
            DependencyProperty.Register(Prefijo + id, typeof(Brush), typeof(GraficaDeUso), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender)))];

    private readonly int?[] _valores;
    private readonly int _w, _h;
    private readonly double _pui;
    private readonly bool _lisa;

    /// <param name="w">Ancho en píxeles de interfaz; <paramref name="h"/>, su alto; <paramref name="pui"/>, lo que mide cada uno en DIP.</param>
    /// <param name="lisa">Sin las rayas del 25, 50, 75 y 100 %.</param>
    public GraficaDeUso(int?[] valores, int w, int h, double pui, bool lisa = false)
    {
        (_valores, _w, _h, _pui, _lisa) = (valores, Math.Max(1, w), Math.Max(3, h), pui, lisa);
        (Width, Height) = (_w * pui, _h * pui);
        HorizontalAlignment = HorizontalAlignment.Left;
        IsHitTestVisible = false;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        foreach (var p in Pinceles) this.ConPincel(p, p.Name);
    }

    /// <summary>
    /// Los colores de las gráficas, con claves propias: sobre la madera de un cartel son los mismos que sobre el papel,
    /// aunque la letra cambie.
    /// </summary>
    public static void PonerColores(ResourceDictionary destino, ResourceDictionary tema)
    {
        foreach (var p in Pinceles) destino[NombresDeRecurso.Pincel(p.Name)] = tema[NombresDeRecurso.Pincel(p.Name[Prefijo.Length..])];
    }

    protected override void OnRender(DrawingContext dc)
    {
        Brush? Pincel(int i) => (Brush?)GetValue(Pinceles[i]);
        void R(double x, double y, double w, double h, Brush? b) => dc.DrawRectangle(b, null, new Rect(x * _pui, y * _pui, w * _pui, h * _pui));
        int Y(int v) => _h - 1 - Azar.Redondo(Math.Clamp(v, 0, 100) / 100.0 * (_h - 2));
        if (!_lisa)
            foreach (var v in (ReadOnlySpan<int>)[25, 50, 75, 100])
                for (var x = 0; x < _w; x += 4) R(x, Y(v), 1, 1, Pincel(v == 100 ? 1 : 0));
        R(0, _h - 1, _w, 1, Pincel(1));
        int n = _valores.Length, sep = n < 20 ? 1 : 0;
        for (var i = 0; i < n; i++)
        {
            if (_valores[i] is not > 0) continue;
            var v = _valores[i]!.Value;
            int x0 = i * _w / n, x1 = (i + 1) * _w / n, nivel = 2 + 2 * (int)BarraDeUso.NivelDe(v);
            if (x1 - x0 - sep <= 0) continue;
            R(x0, Y(v), x1 - x0 - sep, _h - 1 - Y(v), Pincel(nivel));
            R(x0, Y(v), x1 - x0 - sep, 1, Pincel(nivel + 1));
        }
    }

    // Con nombre, una imagen para el Narrador; sin él (dentro de un botón que ya lo dice), nada
    protected override AutomationPeer? OnCreateAutomationPeer() => AutomationProperties.GetName(this).Length > 0 ? new Imagen(this) : null;

    private sealed class Imagen(GraficaDeUso g) : FrameworkElementAutomationPeer(g)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetClassNameCore() => nameof(GraficaDeUso);
    }
}
