using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using Atalaia.Estado;
using Atalaia.Idioma;

namespace Atalaia.Informe;

/// <summary>
/// <c>informe-basico.md</c>: lo que la app cuenta por su cuenta, al momento y sin agente. Es lo primero que lee el agente y lo que
/// se envía si no hay ninguno. Todo lo que entra viene ya depurado.
/// </summary>
internal static partial class InformeBasico
{
    private const int ErroresQueSeCuentan = 15;

    public static string Escribir(string? loQueHaPasado, DatosDelEquipo e, string? fallo, ImmutableArray<string> errores)
    {
        var t = new StringBuilder();
        t.AppendLine("# " + T.Informe_Titulo).AppendLine().AppendLine(T.Informe_Nota);
        Seccion(T.Informe_QueHaPasado).AppendLine(string.IsNullOrWhiteSpace(loQueHaPasado) ? T.Informe_SinExplicacion : loQueHaPasado.Trim());
        if (fallo is not null) EnBloque(Seccion(T.Informe_UltimoCierre), [ResumenDelFallo(fallo)]);

        Seccion(T.Informe_EsteEquipo);
        var instalada = e.Instalada is not { } i ? T.Informe_NoSeSabe : i ? T.Informe_Instalada : T.Informe_SinInstalar;
        Fila($"{(e.DePrueba ? "Atalaia Prueba" : "Atalaia")} {e.Atalaia}, {instalada} · .NET {e.Net}");
        Fila(Idiomas.Con(T.Informe_FilaEnMarcha, ONo(e.MinutosEnMarcha), ONo(e.MemoriaEnMB)));
        Fila($"{ONo(e.Windows)}, {ONo(e.ArquitecturaDeWindows)}{(e.ArquitecturaDeAtalaia == e.ArquitecturaDeWindows ? "" : $" (Atalaia: {e.ArquitecturaDeAtalaia})")}");
        Fila(Idiomas.Con(T.Informe_FilaIdioma, ONo(e.IdiomaDeAtalaia), ONo(e.IdiomaDeWindows), ONo(e.FormatoRegional)));
        Fila(Idiomas.Con(T.Informe_FilaPantallas,
            e.Pantallas is { } p ? string.Join(", ", p.Select(x => Idiomas.Con(T.Informe_Pantalla, x.Ancho.ToString(), x.Alto.ToString(), x.Escala))) : T.Informe_NoSeSabe));
        Fila(Idiomas.Con(T.Informe_FilaEntorno, SiNo(e.EscritorioRemoto), SiNo(e.ComoAdministrador), SiNo(e.Proxy)));
        Fila(Idiomas.Con(T.Informe_FilaAspecto, SiNo(e.ContrasteAlto), SiNo(e.AnimacionesDeWindows), ONo(e.TamanoDelTexto)));
        Fila("Claude: " + Programa(e.Claude));
        Fila("Claude Code: " + Programa(e.ClaudeCode));
        Fila("Antigravity: " + Programa(e.Antigravity));
        Fila("agy: " + Programa(e.Agy));
        Fila("Gemini: " + Programa(e.Gemini));

        Seccion(T.Informe_Cuentas);
        if (e.Cuentas.IsEmpty) t.AppendLine(T.Informe_SinCuentas);
        foreach (var c in e.Cuentas)
            Fila(Idiomas.Con(T.Informe_Cuenta, c.Numero, c.App == AppDeCuenta.Claude ? "Claude" : "Antigravity", Estado(c.Estado), Uso(c)));

        Seccion(T.Informe_UltimosErrores);
        if (errores.IsEmpty) t.AppendLine(T.Informe_SinErrores);
        else EnBloque(t, errores);
        return t.ToString();

        StringBuilder Seccion(string titulo) => t.AppendLine().AppendLine("## " + titulo).AppendLine();
        void Fila(string texto) => t.AppendLine("- " + texto);
        static void EnBloque(StringBuilder t, IEnumerable<string> lineas) => t.AppendLine("```").AppendLine(string.Join(Environment.NewLine, lineas)).AppendLine("```");
    }

    /// <summary>
    /// Los últimos avisos y errores del registro, sin el día ni las milésimas y sin la traza (esa va en el archivo). Los iguales,
    /// en una línea con la última hora y cuántos van: uno que se repite no tapa a los demás.
    /// </summary>
    public static ImmutableArray<string> Errores(IEnumerable<string> registro) =>
    [
        .. registro.Select(l => Aviso().Match(l)).Where(m => m.Success)
            .Select((m, orden) => (Hora: m.Groups["hora"].Value, Texto: m.Groups["texto"].Value, Orden: orden))
            .GroupBy(a => a.Texto).OrderBy(g => g.Last().Orden).TakeLast(ErroresQueSeCuentan)
            .Select(g => Acortar($"{g.Last().Hora} {g.Key}", 240) + (g.Count() > 1 ? $" ×{g.Count()}" : "")),
    ];

    /// <summary>De <c>ultimo-fallo.txt</c>: cuándo, dónde, la excepción y por dónde pasó en el código de Atalaia.</summary>
    public static string ResumenDelFallo(string fallo)
    {
        var lineas = fallo.ReplaceLineEndings("\n").Split('\n');
        var vacia = Array.IndexOf(lineas, "");
        if (vacia < 0) return Acortar(fallo, 600);
        var cabecera = lineas.Take(vacia).Where(l => l.StartsWith("Hora:", StringComparison.Ordinal) || l.StartsWith("Falla:", StringComparison.Ordinal));
        var excepcion = lineas.Skip(vacia + 1).TakeWhile(l => l.Length > 0).ToList();
        return string.Join(Environment.NewLine,
            [.. cabecera, .. excepcion.Take(1).Select(l => Acortar(l, 400)), .. excepcion.Skip(1).Where(l => PasoPropio().IsMatch(l)).Take(4).Select(l => Acortar(l, 240))]);
    }

    private static string Programa(ProgramaDelEquipo? p) => p?.Instalado switch
    {
        null => T.Informe_NoSeSabe,
        false => T.Informe_NoEsta,
        true => (p.Version ?? T.Informe_Si) + p.De switch
        {
            Procedencia.AppDeClaude => $" ({T.Informe_DeLaAppDeClaude})",
            Procedencia.Aparte => $" ({T.Informe_InstaladoAparte})",
            Procedencia.InstaladorAntiguo => $" ({T.Informe_ClaudeAntiguo})",
            _ => "",
        },
    };

    private static string Estado(EstadoApp estado) => estado switch
    {
        EstadoApp.Abierta => T.Informe_AppAbierta,
        EstadoApp.SegundoPlano => T.Informe_AppEnSegundoPlano,
        _ => T.Informe_AppCerrada,
    };

    private static string Uso(CuentaDelInforme c) => c.Uso switch
    {
        LecturaDelUso.Bien => T.Informe_UsoBien,
        LecturaDelUso.Vieja => T.Informe_UsoViejo,
        LecturaDelUso.NoDisponible => T.Informe_UsoNoDisponible,
        LecturaDelUso.SinSesion => T.Informe_UsoSinSesion,
        _ => T.Informe_UsoSinLeer,
    } + (c.Causa is null ? "" : $" ({c.Causa})");

    private static string SiNo(bool? valor) => valor is not { } v ? T.Informe_NoSeSabe : v ? T.Informe_Si : T.Informe_No;

    private static string ONo<TValor>(TValor? valor) => valor?.ToString() is { Length: > 0 } texto ? texto : T.Informe_NoSeSabe;

    /// <summary>Un texto como mucho de ese largo, sin partir un carácter doble.</summary>
    internal static string Acortar(string texto, int largo) =>
        texto.Length <= largo ? texto : texto[..(char.IsHighSurrogate(texto[largo - 1]) ? largo - 1 : largo)].TrimEnd() + "…";

    [GeneratedRegex(@"^\d{4}-(?<hora>\d\d-\d\d \d\d:\d\d:\d\d)\.\d{3} (?<texto>(?:AVISO|ERROR) .+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Aviso();

    // Un paso de la traza que es de la app: «   at Atalaia.App…» (en español, «   en …»).
    [GeneratedRegex(@"^\s+\S+ Atalaia\.", RegexOptions.CultureInvariant)]
    private static partial Regex PasoPropio();
}
