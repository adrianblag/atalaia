using Atalaia.Idioma;

namespace Atalaia.Informe;

/// <summary>
/// «Que lo mire Claude»: el enlace que abre una sesión nueva de Code en la carpeta del informe, con el texto ya escrito (la
/// persona pulsa Intro). La guía la lee Claude Code solo, porque se llama <c>CLAUDE.md</c>; el texto la nombra y dice la
/// carpeta por si la app no la ha puesto.
/// </summary>
/// <remarks>
/// Lo abre <c>Abrir</c> con el perfil de la cuenta elegida (<c>AbridorDeApps.AbrirEnlaceDeCodeAsync</c>): abierto por Windows
/// iría siempre al perfil por defecto.
/// </remarks>
public static class AbrirConClaude
{
    public static string Enlace(string carpeta) =>
        $"claude://code/new?q={Uri.EscapeDataString(Idiomas.Con(T.Informe_ParaClaude, carpeta))}&folder={Uri.EscapeDataString(carpeta)}";
}
