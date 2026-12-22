using Atalaia.Comun;
using System.Text;
using Atalaia.Estado;
using Atalaia.Idioma;

namespace Atalaia.Bandeja;

/// <summary>
/// El tooltip del icono (ESQUEMA §11; port de <c>tooltip</c> en <c>pagina/20-panel.js</c>): «Atalaia» y, debajo,
/// una línea por estado en el orden del icono, con los nombres cortos de las cuentas. Sin nada que contar,
/// «Atalaia · sin actividad».
/// </summary>
public static class TextoDelIcono
{
    public const string Titulo = Identidad.Nombre;

    /// <summary>
    /// El texto, de 127 caracteres como mucho (<c>szTip</c> tiene 128 con el nulo); lo que no cabe se corta con «…».
    /// Las líneas siguen la regla del icono (<see cref="ReglasDeEstado.EstadoDelIcono(IEnumerable{Cuenta}, bool, DateTimeOffset?)"/>):
    /// «Trabajando» no cuenta las apps cerradas y «Terminado» solo sale con la opción encendida y con lo que terminó
    /// después de <paramref name="panelAbiertoEn"/>, para que el tooltip no diga lo que el icono ya no enseña.
    /// </summary>
    public static string Componer(IEnumerable<Cuenta> cuentas, bool terminado = true, DateTimeOffset? panelAbiertoEn = null)
    {
        ArgumentNullException.ThrowIfNull(cuentas);
        var lista = cuentas as IReadOnlyCollection<Cuenta> ?? [.. cuentas];
        var texto = new StringBuilder(Titulo);
        var hayLineas = false;
        void Linea(string frase, Func<Cuenta, bool> cumple)
        {
            var nombres = lista.Where(cumple).Select(Corto).ToList();
            if (nombres.Count == 0) return;
            texto.Append('\n').Append(Idiomas.Con(frase, Quien(nombres)));
            hayLineas = true;
        }

        Linea(T.Icono_TeEspera, c => c.Tiene(EstadoSesion.Espera));
        Linea(T.Icono_EnElLimite, c => c.EnLimite);
        Linea(T.Icono_Trabajando, c => c.EstadoApp != EstadoApp.Cerrada && c.Tiene(EstadoSesion.Trabajando));
        if (terminado)
            Linea(T.Icono_Terminado, c => c.Sesiones.Any(s => s.Estado == EstadoSesion.Terminado && (panelAbiertoEn is null || s.Desde > panelAbiertoEn)));
        return Cortar(hayLineas ? texto.ToString() : Idiomas.Con(T.Icono_SinActividad, Titulo));
    }

    /// <inheritdoc cref="Componer(IEnumerable{Cuenta}, bool, DateTimeOffset?)"/>
    public static string Componer(Instantanea instantanea, bool terminado = true, DateTimeOffset? panelAbiertoEn = null) =>
        Componer(instantanea.Cuentas, terminado, panelAbiertoEn);

    /// <summary>El nombre corto de una cuenta: sin el «Claude · » del principio («Trabajo 2»).</summary>
    public static string Corto(Cuenta cuenta) =>
        cuenta.Nombre.StartsWith("Claude · ", StringComparison.Ordinal) ? cuenta.Nombre["Claude · ".Length..] : cuenta.Nombre;

    // «A», «A y B»; con tres o más, «A, B y N más».
    private static string Quien(List<string> nombres) => nombres.Count < 3
        ? nombres.Count == 1 ? nombres[0] : Idiomas.Con(T.Icono_DosCuentas, nombres[0], nombres[1])
        : Idiomas.Con(T.Icono_MasCuentas, nombres[0], nombres[1], nombres.Count - 2);

    /// <summary>Corta a 127 caracteres con «…» al final, sin partir un par sustituto.</summary>
    internal static string Cortar(string texto)
    {
        const int maximo = IconoNativo.LargoMaximoDelTexto;
        if (texto.Length <= maximo) return texto;
        var corte = maximo - 1;
        if (char.IsHighSurrogate(texto[corte - 1])) corte--;
        return string.Concat(texto.AsSpan(0, corte), "…");
    }
}
