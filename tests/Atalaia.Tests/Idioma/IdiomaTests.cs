using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Atalaia.Ajustes;
using Atalaia.Idioma;

namespace Atalaia.Tests.Idioma;

/// <summary>Las pruebas leen los textos en español, sea cual sea el idioma de Windows (el de GitHub Actions es inglés).</summary>
internal static class IdiomaDeLasPruebas
{
    [ModuleInitializer]
    internal static void Poner() => Idiomas.Poner(IdiomaElegido.Espanol);
}

/// <summary>El idioma es de todo el proceso: lo que lo cambia corre solo, sin otras pruebas a la vez.</summary>
[CollectionDefinition(Nombre, DisableParallelization = true)]
public sealed class CambiaElIdioma
{
    public const string Nombre = "Cambia el idioma";
}

[Collection(CambiaElIdioma.Nombre)]
public partial class IdiomaTests
{
    private static readonly CultureInfo Es = CultureInfo.InvariantCulture, En = CultureInfo.GetCultureInfo("en");

    [Fact]
    public void Cada_texto_esta_en_los_dos_idiomas_con_los_mismos_huecos()
    {
        var es = Textos(Es);
        var en = Textos(En);
        Assert.NotEmpty(es);
        Assert.Equal([], es.Keys.Except(en.Keys));
        Assert.Equal([], en.Keys.Except(es.Keys));
        foreach (var (clave, texto) in es)
        {
            Assert.False(string.IsNullOrWhiteSpace(texto), clave);
            Assert.False(string.IsNullOrWhiteSpace(en[clave]), clave);
            Assert.True(Huecos(texto).SetEquals(Huecos(en[clave])), $"{clave}: los huecos no son los mismos");
        }
    }

    [Theory]
    [InlineData("es-MX", false)]
    [InlineData("gl-ES", false)]
    [InlineData("en-GB", true)]
    [InlineData("fr-FR", true)]
    [InlineData("ja-JP", true)]
    public void Sigue_el_idioma_de_Windows(string windows, bool ingles)
    {
        try
        {
            Idiomas.Poner(IdiomaElegido.Windows, CultureInfo.GetCultureInfo(windows));
            Assert.Equal(ingles, Idiomas.EnIngles);
            Idiomas.Poner(IdiomaElegido.Espanol, CultureInfo.GetCultureInfo(windows));
            Assert.False(Idiomas.EnIngles);
            Idiomas.Poner(IdiomaElegido.Ingles, CultureInfo.GetCultureInfo(windows));
            Assert.True(Idiomas.EnIngles);
        }
        finally { IdiomaDeLasPruebas.Poner(); }
    }

    [Fact]
    public void El_reloj_de_12_horas_solo_en_ingles_y_si_lo_tiene_Windows()
    {
        try
        {
            Idiomas.Poner(IdiomaElegido.Ingles, formatos: CultureInfo.GetCultureInfo("en-US"));
            Assert.True(Idiomas.DoceHoras);
            Idiomas.Poner(IdiomaElegido.Ingles, formatos: CultureInfo.GetCultureInfo("en-GB"));
            Assert.False(Idiomas.DoceHoras);
            Idiomas.Poner(IdiomaElegido.Espanol, formatos: CultureInfo.GetCultureInfo("en-US"));
            Assert.False(Idiomas.DoceHoras);
        }
        finally { IdiomaDeLasPruebas.Poner(); }
    }

    private static Dictionary<string, string> Textos(CultureInfo cultura) =>
        T.ResourceManager.GetResourceSet(cultura, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);

    private static HashSet<string> Huecos(string texto) => [.. Hueco().Matches(texto).Select(m => m.Value)];

    [GeneratedRegex(@"(?<!\{)\{\d+[^}]*\}")]
    private static partial Regex Hueco();
}
