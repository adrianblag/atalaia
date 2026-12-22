using System.Globalization;
using System.Resources;
using Atalaia.Ajustes;

[assembly: NeutralResourcesLanguage("es")]

namespace Atalaia.Idioma;

/// <summary>
/// El idioma de la app: el de Windows (español, o inglés si es cualquier otro) o el elegido en Ajustes. Los textos están en
/// <c>Textos.resx</c> y <c>Textos.en.resx</c>, y se piden por su nombre con la clase generada <c>T</c>. Se pone una vez, antes
/// de crear ninguna vista: al cambiarlo en Ajustes, la app se vuelve a abrir.
/// </summary>
public static class Idiomas
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");
    private static readonly CultureInfo Ingles = CultureInfo.GetCultureInfo("en-US");

    /// <summary>La cultura de los textos y de los números que van en ellos.</summary>
    public static CultureInfo Cultura { get; private set; } = Espanol;

    public static bool EnIngles => Cultura.TwoLetterISOLanguageName == "en";

    /// <summary>
    /// Si las horas van de 12 en 12 («7:59 PM»), como tenga puesto Windows. Solo en inglés: en español la app escribe
    /// siempre «19:59».
    /// </summary>
    public static bool DoceHoras { get; private set; }

    /// <param name="deWindows">El idioma de Windows (en las pruebas, otro).</param>
    /// <param name="formatos">El formato regional de Windows, que da el reloj de 12 o de 24 horas.</param>
    public static void Poner(IdiomaElegido elegido, CultureInfo? deWindows = null, CultureInfo? formatos = null)
    {
        var ingles = SaleEnIngles(elegido, deWindows);
        Cultura = ingles ? Ingles : Espanol;
        T.Culture = Cultura;
        DoceHoras = ingles && (formatos ?? CultureInfo.CurrentCulture).DateTimeFormat.ShortTimePattern.Contains('h');
    }

    /// <summary>Si con ese idioma los textos salen en inglés: con «Como Windows» depende del suyo.</summary>
    public static bool SaleEnIngles(IdiomaElegido elegido, CultureInfo? deWindows = null) => elegido switch
    {
        IdiomaElegido.Espanol => false,
        IdiomaElegido.Ingles => true,
        _ => !HablaEspanol(deWindows ?? (CultureInfo.CurrentUICulture is { Name.Length: > 0 } actual ? actual : CultureInfo.InstalledUICulture)),
    };

    /// <summary>Un texto con huecos (<c>{0}</c>), con los números como los escribe su idioma.</summary>
    public static string Con(string texto, params ReadOnlySpan<object?> datos) => string.Format(Cultura, texto, datos);

    /// <summary>El texto en singular o en plural según <paramref name="n"/>; el número va en el hueco <c>{0}</c>.</summary>
    public static string Cuantos(int n, string uno, string varios) => Con(n == 1 ? uno : varios, n);

    // Quien tiene Windows en gallego, catalán o euskera lee antes el español que el inglés.
    private static bool HablaEspanol(CultureInfo cultura) => cultura.TwoLetterISOLanguageName is "es" or "gl" or "ca" or "eu";
}
