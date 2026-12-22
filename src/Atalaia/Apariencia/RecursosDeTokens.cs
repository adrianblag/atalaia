using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Atalaia.Diorama;

namespace Atalaia.Apariencia;

/// <summary>
/// Los ResourceDictionary que salen de los tokens del contrato (ESQUEMA §13), con las claves de
/// <see cref="NombresDeRecurso"/>. Tres clases: colores por tema (o de contraste alto), medidas por ventana (escala) y
/// lo que no depende de ninguno de los dos (fuentes y movimiento). Nada de números a mano: todo sale del contrato.
/// Todo va congelado: se comparte entre ventanas y no cambia; para cambiar, se cambia el diccionario entero.
/// </summary>
public static class RecursosDeTokens
{
    /// <summary>
    /// La curva continua del movimiento: el <c>ease</c> de CSS, que es lo que usa la página (ESQUEMA §13, «motion»).
    /// Clave <c>Movimiento.Curva</c>.
    /// </summary>
    public const string ClaveCurva = "Movimiento.Curva";

    /// <summary>
    /// Lo más que crece la letra: con más, se cortarían textos del panel (360 DIP de ancho, filas de 16 DIP). Lo miran las
    /// pruebas, en los dos idiomas.
    /// </summary>
    public const double LetraMaxima = 1.15;

    /// <summary><c>Color.X</c> y <c>Brush.X</c> de cada color del contrato, en un tema.</summary>
    public static ResourceDictionary Colores(Tokens tokens, Tema tema) => Colores(tokens, id => tokens.Colores[id].De(tema));

    /// <summary>Las mismas claves con la paleta sencilla de contraste alto (<see cref="PaletaDeContrasteAlto"/>).</summary>
    public static ResourceDictionary ColoresDeContrasteAlto(Tokens tokens, ColoresDelSistema sistema) =>
        Colores(tokens, id => PaletaDeContrasteAlto.Color(id, sistema));

    /// <summary>Los colores de una apariencia: los del tema o, con contraste alto, los del sistema.</summary>
    public static ResourceDictionary Colores(Tokens tokens, EstadoDeApariencia apariencia) =>
        apariencia is { ContrasteAlto: true, ColoresDelSistema: { } sistema }
            ? ColoresDeContrasteAlto(tokens, sistema)
            : Colores(tokens, apariencia.Tema);

    /// <summary>
    /// <c>Fuente.X.Familia</c> (FontFamily con su respaldo: «Segoe UI Variable Text, Segoe UI»), <c>.Tamano</c> y
    /// <c>.AltoLinea</c> (Double, DIP; el alto de línea, con <c>LineStackingStrategy=BlockLineHeight</c>), <c>.Peso</c>
    /// (FontWeight) y <c>.Cifras</c> (FontNumeralAlignment, para <c>Typography.NumeralAlignment</c>).
    /// </summary>
    /// <param name="texto">
    /// Lo que crece la letra (<see cref="EstadoDeApariencia.EscalaDeTexto"/>), hasta <see cref="LetraMaxima"/>. El alto de
    /// línea no crece: las filas del panel miden lo que miden.
    /// </param>
    public static ResourceDictionary Fuentes(Tokens tokens, double texto = 1)
    {
        texto = Math.Clamp(texto, 1, LetraMaxima);
        var d = new ResourceDictionary();
        foreach (var (id, f) in tokens.Fuentes)
        {
            d[NombresDeRecurso.FuenteFamilia(id)] = new FontFamily($"{f.Familia}, {f.Respaldo}");
            d[NombresDeRecurso.FuenteTamano(id)] = f.Tamano * texto;
            d[NombresDeRecurso.FuenteAltoLinea(id)] = f.AltoLinea;
            d[NombresDeRecurso.FuentePeso(id)] = FontWeight.FromOpenTypeWeight(f.Peso);
            d[NombresDeRecurso.FuenteCifras(id)] = f.Tabular ? FontNumeralAlignment.Tabular : FontNumeralAlignment.Normal;
        }
        return d;
    }

    /// <summary>
    /// <c>Movimiento.X</c> (Duration), <c>Movimiento.X.Pasos</c> (Int32: 0 continuo, n en n saltos, un
    /// <c>Discrete…KeyFrame</c> cada ms / n) y <c>Movimiento.X.Repeticiones</c> (RepeatBehavior), más
    /// <see cref="ClaveCurva"/> (KeySpline del movimiento continuo).
    /// </summary>
    public static ResourceDictionary Movimientos(Tokens tokens)
    {
        var d = new ResourceDictionary();
        foreach (var (id, m) in tokens.Movimientos)
        {
            d[NombresDeRecurso.Movimiento(id)] = new Duration(m.Duracion);
            d[ClaveMovimientoPasos(id)] = m.Pasos;
            d[ClaveMovimientoRepeticiones(id)] = new RepeatBehavior(m.Repeticiones);
        }
        var curva = new KeySpline(0.25, 0.1, 0.25, 1);
        curva.Freeze();
        d[ClaveCurva] = curva;
        return d;
    }

    /// <summary>Fuentes y movimiento juntos: lo que no depende del tema ni de la ventana.</summary>
    public static ResourceDictionary Fijos(Tokens tokens, double texto = 1)
    {
        var d = new ResourceDictionary();
        d.MergedDictionaries.Add(Fuentes(tokens, texto));
        d.MergedDictionaries.Add(Movimientos(tokens));
        return d;
    }

    /// <summary>
    /// <c>Medida.X</c> (DIP redondeados a píxeles físicos, cada medida por separado) y <c>Pixel.X</c> (n × P / escala DIP)
    /// a una escala: el diccionario de una ventana, que se rehace con DpiChanged (<see cref="MedidasDeVentana"/>).
    /// </summary>
    public static ResourceDictionary Medidas(Tokens tokens, double escala) => Medidas(MedidasRedondeadas.Calcular(tokens, escala));

    public static ResourceDictionary Medidas(MedidasRedondeadas medidas)
    {
        var d = new ResourceDictionary();
        foreach (var (id, dip) in medidas.Medidas) d[NombresDeRecurso.Medida(id)] = dip;
        foreach (var (id, dip) in medidas.UnidadesP) d[NombresDeRecurso.Pixel(id)] = dip;
        return d;
    }

    /// <summary><c>Movimiento.X.Pasos</c>.</summary>
    public static string ClaveMovimientoPasos(string id) => NombresDeRecurso.Movimiento(id) + ".Pasos";

    /// <summary><c>Movimiento.X.Repeticiones</c>.</summary>
    public static string ClaveMovimientoRepeticiones(string id) => NombresDeRecurso.Movimiento(id) + ".Repeticiones";

    private static ResourceDictionary Colores(Tokens tokens, Func<string, Rgb> color)
    {
        var d = new ResourceDictionary();
        foreach (var id in tokens.Colores.Keys)
        {
            var c = color(id).ComoColor();
            var pincel = new SolidColorBrush(c);
            pincel.Freeze();
            d[NombresDeRecurso.Color(id)] = c;
            d[NombresDeRecurso.Pincel(id)] = pincel;
        }
        return d;
    }
}
