using System.Text;

namespace Atalaia.Procesos;

/// <summary>
/// La línea de órdenes de otro proceso, leída como la lee él. Chromium (y por tanto Electron: Claude, Antigravity,
/// Gemini) la parte con <c>CommandLineToArgvW</c> y luego busca sus interruptores (<c>base::CommandLine</c>):
/// <list type="bullet">
/// <item>prefijos <c>--</c>, <c>-</c> y <c>/</c> (en Windows); el nombre, en minúsculas; el valor, tras el primer <c>=</c>;</item>
/// <item>si un interruptor se repite, vale el último;</item>
/// <item>un <c>--</c> suelto corta: lo que va detrás son argumentos (Claude abre sus enlaces con <c>-- "%1"</c>, así que
/// un <c>--user-data-dir=</c> metido en un enlace no cuenta).</item>
/// </list>
/// </summary>
public static class LineaDeOrdenes
{
    /// <summary>
    /// Parte una línea como <c>CommandLineToArgvW</c>: el programa (primer argumento) va entre comillas o hasta el
    /// primer espacio, sin barras especiales; después, 2n barras + comilla = n barras y la comilla abre o cierra; 2n+1
    /// barras + comilla = n barras y una comilla literal; dentro de comillas, una comilla doble seguida escribe una.
    /// </summary>
    public static IReadOnlyList<string> Partir(string? linea)
    {
        var args = new List<string>();
        if (string.IsNullOrEmpty(linea)) return args;
        var i = 0;

        // El programa: sin escapes, como hace Windows.
        var programa = new StringBuilder();
        if (linea[0] == '"')
        {
            i = 1;
            while (i < linea.Length && linea[i] != '"') programa.Append(linea[i++]);
            if (i < linea.Length) i++;
        }
        else
        {
            while (i < linea.Length && linea[i] is not (' ' or '\t')) programa.Append(linea[i++]);
        }
        args.Add(programa.ToString());

        var actual = new StringBuilder();
        while (true)
        {
            while (i < linea.Length && linea[i] is ' ' or '\t') i++;
            if (i >= linea.Length) break;

            actual.Clear();
            var entreComillas = false;
            while (i < linea.Length)
            {
                var c = linea[i];
                if (c == '\\')
                {
                    var barras = 0;
                    while (i < linea.Length && linea[i] == '\\') { barras++; i++; }
                    if (i < linea.Length && linea[i] == '"')
                    {
                        actual.Append('\\', barras / 2);
                        if (barras % 2 == 1) { actual.Append('"'); i++; }
                        // Con un número par, la comilla se trata en la siguiente vuelta.
                    }
                    else
                    {
                        actual.Append('\\', barras);
                    }
                    continue;
                }
                if (c == '"')
                {
                    if (entreComillas && i + 1 < linea.Length && linea[i + 1] == '"')
                    {
                        // "" dentro de comillas: una comilla literal (comportamiento de msvcrt desde 2008).
                        actual.Append('"');
                        i += 2;
                        continue;
                    }
                    entreComillas = !entreComillas;
                    i++;
                    continue;
                }
                if (!entreComillas && c is ' ' or '\t') break;
                actual.Append(c);
                i++;
            }
            args.Add(actual.ToString());
        }
        return args;
    }

    /// <summary>
    /// El valor de un interruptor de Chromium (<paramref name="nombre"/> sin prefijo, en minúsculas) en unos argumentos
    /// ya partidos (el primero es el programa). Null si no está; "" si está sin valor. Vale el último.
    /// </summary>
    public static string? Interruptor(IReadOnlyList<string> args, string nombre)
    {
        string? valor = null;
        for (var i = 1; i < args.Count; i++)
        {
            var a = args[i];
            if (a == "--") break;
            if (!EsInterruptor(a, out var clave, out var v)) continue;
            if (clave.Equals(nombre, StringComparison.OrdinalIgnoreCase)) valor = v ?? "";
        }
        return valor;
    }

    /// <summary>¿Lleva ese interruptor (con o sin valor)?</summary>
    public static bool Tiene(IReadOnlyList<string> args, string nombre) => Interruptor(args, nombre) is not null;

    /// <summary>Los argumentos que no son interruptores (sin el programa), con los de detrás de un <c>--</c>.</summary>
    public static IEnumerable<string> Posicionales(IReadOnlyList<string> args)
    {
        var fin = false;
        for (var i = 1; i < args.Count; i++)
        {
            var a = args[i];
            if (!fin && a == "--") { fin = true; continue; }
            if (fin || !EsInterruptor(a, out _, out _)) yield return a;
        }
    }

    // Como base::CommandLine en Windows: prefijo --, - o /, y algo detrás. El nombre se compara sin mayúsculas.
    private static bool EsInterruptor(string a, out string clave, out string? valor)
    {
        clave = "";
        valor = null;
        var prefijo = a.StartsWith("--", StringComparison.Ordinal) ? 2 : a.Length > 0 && a[0] is '-' or '/' ? 1 : 0;
        if (prefijo == 0 || a.Length == prefijo) return false;
        var resto = a.AsSpan(prefijo);
        var igual = resto.IndexOf('=');
        clave = (igual < 0 ? resto : resto[..igual]).ToString();
        valor = igual < 0 ? null : resto[(igual + 1)..].ToString();
        return clave.Length > 0;
    }
}
