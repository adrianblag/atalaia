using Atalaia.Diorama;

namespace Atalaia.Panel.Ventana;

/// <summary>Un rectángulo en píxeles físicos de la pantalla virtual (puede tener coordenadas negativas).</summary>
public readonly record struct RectFisico(int Izquierda, int Arriba, int Derecha, int Abajo)
{
    public int Ancho => Derecha - Izquierda;

    public int Alto => Abajo - Arriba;

    public bool EstaVacio => Ancho <= 0 || Alto <= 0;

    public int CentroX => Izquierda + Ancho / 2;

    public int CentroY => Arriba + Alto / 2;

    public static RectFisico DesdeTamano(int x, int y, int ancho, int alto) => new(x, y, x + ancho, y + alto);

    public bool Interseca(RectFisico otro) =>
        Izquierda < otro.Derecha && otro.Izquierda < Derecha && Arriba < otro.Abajo && otro.Arriba < Abajo;

    public override string ToString() => $"({Izquierda}, {Arriba}) {Ancho}×{Alto}";
}

/// <summary>El borde de la pantalla donde está la barra de tareas.</summary>
public enum BordeDeBarra { Abajo, Arriba, Izquierda, Derecha }

/// <summary>Un monitor: su rectángulo, su área de trabajo (sin la barra) y su escala (ppp / 96), en píxeles físicos.</summary>
public readonly record struct MonitorFisico(RectFisico Monitor, RectFisico Trabajo, double Escala);

/// <summary>Dónde va el panel: su rectángulo en píxeles físicos y el borde de la barra (de ahí sale la entrada).</summary>
public readonly record struct Lugar(RectFisico Rect, BordeDeBarra Borde);

/// <summary>
/// La colocación del panel, sin Win32: todo en píxeles físicos, para probarla con monitores y escalas
/// inventados. Pegado al borde de la barra, a <c>panel-margen</c> del área de trabajo, como los
/// paneles de Windows 11; a lo largo de la barra, centrado en el icono y sin salirse del área. Sin rectángulo del
/// icono, en la esquina de la barra donde está la bandeja.
/// </summary>
public static class Colocacion
{
    /// <summary>
    /// El borde de la barra en un monitor. Primero la barra (<c>Shell_TrayWnd</c>), si está en este monitor: el lado
    /// del que está más cerca. Si no, el lado que le quita al área de trabajo. Si tampoco (barra que se oculta sola en
    /// otro monitor), el lado más cercano al icono. Y si no hay nada, abajo, el de Windows 11.
    /// </summary>
    public static BordeDeBarra Borde(MonitorFisico monitor, RectFisico? barra, RectFisico? icono)
    {
        var m = monitor.Monitor;
        if (barra is { EstaVacio: false } b && b.Interseca(m)) return LadoMasCercano(m, b, b.Ancho >= b.Alto);
        var t = monitor.Trabajo;
        var recortes = new (int Pixeles, BordeDeBarra Borde)[]
        {
            (m.Abajo - t.Abajo, BordeDeBarra.Abajo), (t.Arriba - m.Arriba, BordeDeBarra.Arriba),
            (t.Izquierda - m.Izquierda, BordeDeBarra.Izquierda), (m.Derecha - t.Derecha, BordeDeBarra.Derecha),
        };
        var mayor = recortes.MaxBy(r => r.Pixeles);
        if (mayor.Pixeles > 0) return mayor.Borde;
        if (icono is { } i) return LadoMasCercano(m, i, horizontal: null);
        return BordeDeBarra.Abajo;
    }

    /// <summary>
    /// Donde cabe el panel: el área de trabajo y, si la barra se oculta sola y ahora está a la vista (no reserva sitio),
    /// sin ella.
    /// </summary>
    public static RectFisico Area(MonitorFisico monitor, RectFisico? barra, BordeDeBarra borde)
    {
        var a = monitor.Trabajo;
        if (barra is not { EstaVacio: false } b || !b.Interseca(a)) return a;
        return borde switch
        {
            BordeDeBarra.Abajo => a with { Abajo = Math.Max(a.Arriba, Math.Min(a.Abajo, b.Arriba)) },
            BordeDeBarra.Arriba => a with { Arriba = Math.Min(a.Abajo, Math.Max(a.Arriba, b.Abajo)) },
            BordeDeBarra.Izquierda => a with { Izquierda = Math.Min(a.Derecha, Math.Max(a.Izquierda, b.Derecha)) },
            _ => a with { Derecha = Math.Max(a.Izquierda, Math.Min(a.Derecha, b.Izquierda)) },
        };
    }

    /// <summary>
    /// El rectángulo del panel de <paramref name="ancho"/> × <paramref name="alto"/> píxeles físicos, a
    /// <paramref name="margen"/> píxeles del área. Si no cabe, se queda dentro por arriba y por la izquierda.
    /// </summary>
    public static RectFisico Rect(RectFisico area, BordeDeBarra borde, RectFisico? icono, int ancho, int alto, int margen)
    {
        int x, y;
        if (borde is BordeDeBarra.Abajo or BordeDeBarra.Arriba)
        {
            y = borde == BordeDeBarra.Abajo ? area.Abajo - margen - alto : area.Arriba + margen;
            // Sin icono, la esquina de la bandeja: a la derecha.
            x = icono is { } i ? i.CentroX - ancho / 2 : area.Derecha - margen - ancho;
        }
        else
        {
            x = borde == BordeDeBarra.Izquierda ? area.Izquierda + margen : area.Derecha - margen - ancho;
            // En una barra vertical la bandeja está abajo.
            y = icono is { } i ? i.CentroY - alto / 2 : area.Abajo - margen - alto;
        }
        x = Encajar(x, area.Izquierda + margen, area.Derecha - margen - ancho);
        y = Encajar(y, area.Arriba + margen, area.Abajo - margen - alto);
        return RectFisico.DesdeTamano(x, y, ancho, alto);
    }

    /// <summary>
    /// Todo junto: el borde, el área y el rectángulo para un panel de <paramref name="anchoDip"/> × <paramref name="altoDip"/>
    /// DIP a la escala del monitor. Cada medida se redondea a píxeles físicos por separado (ESQUEMA §13).
    /// </summary>
    public static Lugar Colocar(MonitorFisico monitor, RectFisico? barra, RectFisico? icono, double anchoDip, double altoDip, double margenDip)
    {
        var borde = Borde(monitor, barra, icono);
        var area = Area(monitor, barra, borde);
        var e = monitor.Escala;
        var rect = Rect(area, borde, icono, EscalaPixel.Fisicos(anchoDip, e), EscalaPixel.Fisicos(altoDip, e), EscalaPixel.Fisicos(margenDip, e));
        return new Lugar(rect, borde);
    }

    /// <summary>
    /// El alto máximo del panel en DIP (ESQUEMA §13): min(<c>panel-alto-max</c>, alto del área − 2 × <c>panel-margen</c>),
    /// redondeado a píxeles físicos como en la página (<c>Panel.construir</c> con <c>altoMax</c>).
    /// </summary>
    public static double AltoMaximo(RectFisico area, double escala, double altoMaxDip, double margenDip)
    {
        var disponible = area.Alto / escala - 2 * margenDip;
        return Math.Max(0, EscalaPixel.Redondear(Math.Min(altoMaxDip, disponible), escala));
    }

    // Con min > max (no cabe), gana min: se ve el principio del panel.
    private static int Encajar(int valor, int min, int max) => Math.Max(min, Math.Min(valor, max));

    // horizontal: true, solo arriba o abajo; false, solo izquierda o derecha; null, cualquiera.
    private static BordeDeBarra LadoMasCercano(RectFisico m, RectFisico r, bool? horizontal)
    {
        var lados = new (long Distancia, BordeDeBarra Borde, bool Horizontal)[]
        {
            (Math.Abs((long)m.Abajo - r.CentroY), BordeDeBarra.Abajo, true),
            (Math.Abs((long)r.CentroY - m.Arriba), BordeDeBarra.Arriba, true),
            (Math.Abs((long)r.CentroX - m.Izquierda), BordeDeBarra.Izquierda, false),
            (Math.Abs((long)m.Derecha - r.CentroX), BordeDeBarra.Derecha, false),
        };
        return lados.Where(l => horizontal is null || l.Horizontal == horizontal).MinBy(l => l.Distancia).Borde;
    }
}
