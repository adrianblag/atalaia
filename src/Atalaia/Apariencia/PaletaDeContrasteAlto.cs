using Atalaia.Diorama;

namespace Atalaia.Apariencia;

/// <summary>El papel de un color del contrato cuando hay contraste alto: cada papel es un color del sistema.</summary>
public enum PapelEnContrasteAlto
{
    /// <summary>Fondos, también los de pasar el ratón y pulsar: <c>COLOR_WINDOW</c>.</summary>
    Fondo,

    /// <summary>Texto, glifos, marcos, bordes y barras: <c>COLOR_WINDOWTEXT</c>.</summary>
    Texto,

    /// <summary>Lo desactivado: <c>COLOR_GRAYTEXT</c>.</summary>
    Desactivado,

    /// <summary>Lo que llama la atención (foco, fichas, el marco de «te espera»): <c>COLOR_HIGHLIGHT</c>.</summary>
    Resalte,

    /// <summary>El texto sobre <see cref="Resalte"/>: <c>COLOR_HIGHLIGHTTEXT</c>.</summary>
    TextoSobreResalte,
}

/// <summary>
/// La paleta sencilla del contraste alto: los 46 colores del contrato se reducen a cinco colores
/// del sistema según su papel. Los pares que el contrato comprueba (<c>tokens.contrast</c>) caen en pares que el
/// tema de contraste garantiza: texto sobre fondo, fondo sobre texto (el botón primario, invertido) y texto de
/// resalte sobre resalte; el resalte sobre fondo solo para glifos, el foco (lo comprueba una prueba).
/// </summary>
public static class PaletaDeContrasteAlto
{
    public static PapelEnContrasteAlto Papel(string id) => id switch
    {
        "texto-desactivado" => PapelEnContrasteAlto.Desactivado,
        "foco" or "espera-marco" or "ficha-espera-fondo" or "ficha-limite-fondo" => PapelEnContrasteAlto.Resalte,
        "ficha-espera-texto" or "ficha-limite-texto" => PapelEnContrasteAlto.TextoSobreResalte,
        // El botón primario va invertido (fondo de texto, texto de fondo): su color también es el de los enlaces,
        // texto sobre el fondo del panel, y así los dos usos quedan en pares del sistema.
        "boton-primario-fondo" or "boton-primario-hover" => PapelEnContrasteAlto.Texto,
        "boton-primario-texto" => PapelEnContrasteAlto.Fondo,
        _ when id.EndsWith("-fondo", StringComparison.Ordinal) || id.EndsWith("-hover", StringComparison.Ordinal)
            || id.EndsWith("-pulsado", StringComparison.Ordinal) || id.EndsWith("-pista", StringComparison.Ordinal) => PapelEnContrasteAlto.Fondo,
        _ => PapelEnContrasteAlto.Texto,
    };

    public static Rgb Color(string id, ColoresDelSistema sistema) => Papel(id) switch
    {
        PapelEnContrasteAlto.Fondo => sistema.Ventana,
        PapelEnContrasteAlto.Desactivado => sistema.TextoGris,
        PapelEnContrasteAlto.Resalte => sistema.Resaltado,
        PapelEnContrasteAlto.TextoSobreResalte => sistema.TextoResaltado,
        _ => sistema.TextoVentana,
    };
}
