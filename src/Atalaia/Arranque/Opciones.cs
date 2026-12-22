using System.Collections.Immutable;
using System.Globalization;
using Atalaia.Ajustes;
using Atalaia.Comun;
using Atalaia.Estado;

namespace Atalaia.Arranque;

/// <summary>Argumentos de la línea de órdenes.</summary>
/// <param name="Demo">
/// <c>--demo</c>: los datos ficticios de <c>demo.json</c> en lugar de las cuentas reales. <c>--demo=8</c>, con ese número de
/// cuentas (de 1 a 8), para ver la ventana grande más llena o más vacía.
/// </param>
/// <param name="Inicio">
/// <c>--inicio</c>: arranca con Windows. Tras el primer sondeo abre las cuentas marcadas «Abrir con Windows» que estén
/// cerradas (las de Claude, en segundo plano). Lo pone la entrada de arranque del widget.
/// </param>
internal sealed record Opciones(bool Demo, bool Inicio = false)
{
    /// <summary>El argumento de arranque con Windows.</summary>
    public const string ArgumentoDeInicio = "--inicio";

    /// <summary><c>--fallo=ahora</c>: el fallo de prueba. Con <c>--fallo=siempre</c> se repite al volver a abrirse.</summary>
    internal const string ArgumentoDeFallo = "--fallo=ahora";

    public static Opciones PorDefecto { get; } = new(Demo: false);

    /// <summary>Cuántas cuentas ficticias.</summary>
    public int CuentasDeDemo { get; init; } = VecinasDeDemo.DeSiempre;

    /// <summary><c>--idioma=es</c> o <c>--idioma=en</c>: por delante de lo que digan los ajustes y Windows.</summary>
    public IdiomaElegido? Idioma { get; init; }

    /// <summary><c>--tras-fallo=&lt;PID&gt;</c>: la ha abierto <see cref="Reapertura"/>; antes de nada, espera a que ese proceso termine.</summary>
    public int? TrasFallo { get; init; }

    /// <summary><c>--tras-idioma=&lt;PID&gt;</c>: lo mismo, tras cambiar de idioma: enseña Ajustes en «Idioma».</summary>
    public int? TrasIdioma { get; init; }

    /// <summary><c>--aviso-de-fallo=&lt;PID&gt;</c>: solo enseña que Atalaia no puede seguir abierta (<c>CuadroDeFallo</c>).</summary>
    public int? AvisoDeFallo { get; init; }

    /// <summary>
    /// <c>--fallo=ahora</c> o <c>--fallo=siempre</c>: falla al acabar de arrancar, para probar qué pasa. Solo en la compilación de
    /// prueba.
    /// </summary>
    public bool FalloDePrueba { get; init; }

    /// <summary>Los argumentos que no se conocen. Se ignoran: Windows, Velopack o un acceso directo viejo pueden pasar otros.</summary>
    public ImmutableArray<string> Ignorados { get; init; } = [];

    /// <summary>La primera vez que se abre después de instalar: enseña el panel (lo dice Velopack, no un argumento).</summary>
    public bool RecienInstalada { get; init; }

    public static Opciones Leer(IEnumerable<string> args)
    {
        var (demo, inicio, cuentas) = (false, false, VecinasDeDemo.DeSiempre);
        IdiomaElegido? idioma = null;
        int? trasFallo = null, trasIdioma = null, aviso = null;
        var fallo = false;
        var ignorados = ImmutableArray.CreateBuilder<string>();
        foreach (var arg in args)
        {
            if (string.Equals(arg, "--demo", StringComparison.OrdinalIgnoreCase)) demo = true;
            else if (arg.StartsWith("--demo=", StringComparison.OrdinalIgnoreCase) && int.TryParse(arg.AsSpan("--demo=".Length), out var n) && n is >= 1 and <= 8) (demo, cuentas) = (true, n);
            else if (string.Equals(arg, ArgumentoDeInicio, StringComparison.OrdinalIgnoreCase)) inicio = true;
            else if (arg.StartsWith("--idioma=", StringComparison.OrdinalIgnoreCase) && ArchivoAjustes.IdiomaDe(arg["--idioma=".Length..], out var i)) idioma = i;
            else if (Pid(arg, Reapertura.Argumento) is { } f) trasFallo = f;
            else if (Pid(arg, Reapertura.ArgumentoDeIdioma) is { } l) trasIdioma = l;
            else if (Pid(arg, Reapertura.ArgumentoDeAviso) is { } a) aviso = a;
            else if (Identidad.EsDePrueba && (string.Equals(arg, ArgumentoDeFallo, StringComparison.OrdinalIgnoreCase) || string.Equals(arg, "--fallo=siempre", StringComparison.OrdinalIgnoreCase))) fallo = true;
            else ignorados.Add(arg);
        }
        return new Opciones(demo, inicio)
        {
            Ignorados = ignorados.ToImmutable(), CuentasDeDemo = cuentas, Idioma = idioma, TrasFallo = trasFallo, TrasIdioma = trasIdioma, AvisoDeFallo = aviso, FalloDePrueba = fallo,
        };

        static int? Pid(string arg, string de) =>
            arg.StartsWith(de, StringComparison.OrdinalIgnoreCase) && int.TryParse(arg.AsSpan(de.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var pid) ? pid : null;
    }
}
