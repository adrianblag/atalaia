using System.ComponentModel;
using System.Diagnostics;
using Atalaia.Comun;
using Windows.Win32;

namespace Atalaia.Arranque;

/// <summary>
/// Volver a abrir la app: cuando un fallo la cierra y al cambiar de idioma. La nueva se lanza con la vieja todavía en marcha y
/// espera a que termine: así vale también si el proceso se muere en esa misma línea, y las dos no se estorban con el icono ni
/// con la instancia única. Si falla siempre, en su lugar se lanza una que solo enseña el aviso.
/// </summary>
internal static class Reapertura
{
    /// <summary><c>--tras-fallo=&lt;PID&gt;</c>: antes de nada, esperar a que ese proceso termine.</summary>
    public const string Argumento = "--tras-fallo=";

    /// <summary><c>--tras-idioma=&lt;PID&gt;</c>: lo mismo, y al abrirse enseña Ajustes en «Idioma».</summary>
    public const string ArgumentoDeIdioma = "--tras-idioma=";

    /// <summary><c>--aviso-de-fallo=&lt;PID&gt;</c>: lo mismo, pero solo enseña que Atalaia no puede seguir abierta.</summary>
    public const string ArgumentoDeAviso = "--aviso-de-fallo=";

    private const string Idioma = "--idioma=";

    // Windows puede tardar en soltar un proceso que se ha caído, porque apunta el fallo. Pasado esto, se sigue igual.
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(20);

    /// <param name="argumentos">Los de esta.</param>
    /// <param name="motivo">Uno de los tres de aquí.</param>
    public static bool Lanzar(IEnumerable<string> argumentos, string motivo = Argumento)
    {
        if (Environment.ProcessPath is not { } exe) return false;
        try
        {
            using var nueva = Process.Start(new ProcessStartInfo(exe, Argumentos(argumentos, Environment.ProcessId, motivo)) { UseShellExecute = false });
            // El panel lo tenía delante la persona: la nueva puede ponerse en su sitio.
            if (nueva is not null && motivo == ArgumentoDeIdioma) PInvoke.AllowSetForegroundWindow((uint)nueva.Id);
            return nueva is not null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Registro.Error("Arranque", "No se ha podido volver a abrir la app", ex);
            return false;
        }
    }

    /// <summary>
    /// Los mismos, sin los de una sola vez: abrir las cuentas de «Abrir con Windows», otra espera o el fallo de prueba. Al
    /// cambiar de idioma, sin el que mandaba sobre los ajustes; para el aviso, solo ese.
    /// </summary>
    internal static List<string> Argumentos(IEnumerable<string> anteriores, int pid, string motivo = Argumento)
    {
        string[] fuera = [Opciones.ArgumentoDeInicio, Argumento, ArgumentoDeIdioma, ArgumentoDeAviso, Opciones.ArgumentoDeFallo, .. motivo == ArgumentoDeIdioma ? (string[])[Idioma] : []];
        return
        [
            .. anteriores.Where(a => motivo == ArgumentoDeAviso ? Empieza(a, Idioma) : !fuera.Any(f => Empieza(a, f))),
            motivo + pid.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ];

        static bool Empieza(string a, string con) => a.StartsWith(con, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Espera a que termine el proceso anterior, si sigue siendo la app: su número puede ser ya de otro.</summary>
    public static void EsperarA(int pid)
    {
        try
        {
            using var anterior = Process.GetProcessById(pid);
            using var yo = Process.GetCurrentProcess();
            if (anterior.Id != yo.Id && anterior.ProcessName == yo.ProcessName) anterior.WaitForExit(Espera);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // Ya no está.
        }
    }
}
