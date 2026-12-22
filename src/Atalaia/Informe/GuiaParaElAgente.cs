using System.IO;

namespace Atalaia.Informe;

/// <summary>Las instrucciones que se dejan en la carpeta del informe para el agente de la persona (<c>Informe/Guia</c>), en su idioma.</summary>
internal static class GuiaParaElAgente
{
    /// <summary><c>CLAUDE.md</c>: qué hay en la carpeta, en qué orden mirarlo, qué no tocar y cómo escribir <c>informe.md</c>.</summary>
    public static string Guia(bool enIngles) => Leer("guia", enIngles);

    /// <summary><c>problemas-conocidos.md</c>: lo que se arregla sin escribir a nadie.</summary>
    public static string Problemas(bool enIngles) => Leer("problemas", enIngles);

    private static string Leer(string nombre, bool enIngles)
    {
        var recurso = $"Atalaia.Informe.Guia.{nombre}-{(enIngles ? "en" : "es")}.md";
        using var flujo = typeof(GuiaParaElAgente).Assembly.GetManifestResourceStream(recurso)
            ?? throw new InvalidOperationException("Falta el recurso " + recurso);
        using var lector = new StreamReader(flujo);
        return lector.ReadToEnd();
    }
}
