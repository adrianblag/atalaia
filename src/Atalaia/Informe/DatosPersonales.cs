using System.Collections.Immutable;
using System.IO;
using System.Security.Principal;
using Atalaia.Comun;
using Windows.Win32;

namespace Atalaia.Informe;

/// <summary>
/// Lo que este equipo sabe de su dueño y no puede salir en un informe: el <see cref="Depurador"/> lo busca en cada texto y
/// lo cambia por una marca. Nunca se escribe en ningún sitio.
/// </summary>
public sealed record DatosPersonales
{
    /// <summary>El nombre de usuario de Windows y el de su carpeta, que pueden ser distintos.</summary>
    public ImmutableArray<string> Usuario { get; init; } = [];

    public ImmutableArray<string> Equipo { get; init; } = [];

    /// <summary>El dominio de la empresa, corto y entero.</summary>
    public ImmutableArray<string> Dominio { get; init; } = [];

    public ImmutableArray<string> Sid { get; init; } = [];

    /// <summary>La carpeta del usuario, también en su forma corta (<c>C:\Users\ANAPRE~1</c>).</summary>
    public ImmutableArray<string> CarpetasDelUsuario { get; init; } = [];

    /// <summary>Las de OneDrive. La de empresa lleva su nombre: «OneDrive - Empresa SL».</summary>
    public ImmutableArray<string> CarpetasDeOneDrive { get; init; } = [];

    /// <summary>
    /// Todos los nombres de cada cuenta: el que se ve, su carpeta. La posición es su número en el informe («cuenta 1»), el
    /// mismo que lleva en los datos del equipo.
    /// </summary>
    public ImmutableArray<ImmutableArray<string>> Cuentas { get; init; } = [];

    public ImmutableArray<string> Correos { get; init; } = [];

    /// <summary>Los títulos de las sesiones y las carpetas en las que trabajan.</summary>
    public ImmutableArray<string> Sesiones { get; init; } = [];

    /// <summary>Los de este equipo, con las cuentas y las sesiones de la foto. Lo que no se pueda leer se queda sin poner.</summary>
    public static DatosPersonales DelEquipo(FotoParaElInforme foto)
    {
        var carpeta = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var corta = Probar(() => RutaCorta(carpeta));
        var dominio = Environment.UserDomainName;
        return DeLaFoto(foto) with
        {
            Usuario = Juntar(Environment.UserName, Path.GetFileName(carpeta), Path.GetFileName(corta)),
            Equipo = Juntar(Environment.MachineName, Probar(System.Net.Dns.GetHostName)),
            // Sin dominio, Windows dice el nombre del equipo.
            Dominio = Juntar(string.Equals(dominio, Environment.MachineName, StringComparison.OrdinalIgnoreCase) ? null : dominio,
                Environment.GetEnvironmentVariable("USERDNSDOMAIN")),
            Sid = Juntar(Probar(() =>
            {
                using var yo = WindowsIdentity.GetCurrent();
                return yo.User?.Value;
            })),
            CarpetasDelUsuario = Juntar(carpeta, corta),
            CarpetasDeOneDrive = Juntar([.. new[] { "OneDrive", "OneDriveCommercial", "OneDriveConsumer" }.Select(Environment.GetEnvironmentVariable)]),
        };
    }

    /// <summary>Los nombres de las cuentas y lo de las sesiones, sin mirar nada del equipo.</summary>
    internal static DatosPersonales DeLaFoto(FotoParaElInforme foto)
    {
        var sesiones = foto.Cuentas.SelectMany(c => c.Sesiones);
        return new DatosPersonales
        {
            Cuentas =
            [
                .. foto.CuentasDelInforme.Select(c => Juntar([.. NombresDe(c.Id), .. NombresDe(c.Nombre)])),
                .. foto.CuentasOcultas.Select(n => Juntar([.. NombresDe(n)])),
            ],
            Correos = foto.Correos,
            Sesiones = Juntar([.. sesiones.SelectMany(s => new[] { s.Titulo, s.Carpeta })]),
        };
    }

    // «Claude · Trabajo 1»: el nombre entero y cada parte; «claude:trabajo1»: su carpeta. Lo que es de todos («Claude»,
    // «Principal») lo descarta el depurador.
    private static IEnumerable<string> NombresDe(string nombre) => [nombre, .. nombre.Split(['·', ':'], StringSplitOptions.TrimEntries)];

    private static ImmutableArray<string> Juntar(params ReadOnlySpan<string?> datos)
    {
        var juntos = ImmutableArray.CreateBuilder<string>();
        foreach (var d in datos)
            if (!string.IsNullOrWhiteSpace(d) && !juntos.Contains(d, StringComparer.OrdinalIgnoreCase)) juntos.Add(d.Trim());
        return juntos.ToImmutable();
    }

    private static string? RutaCorta(string ruta)
    {
        Span<char> bufer = stackalloc char[1024];
        var largo = PInvoke.GetShortPathName(ruta, bufer);
        return largo is > 0 and < 1024 ? bufer[..(int)largo].ToString() : null;
    }

    private static string? Probar(Func<string?> leer)
    {
        try
        {
            return leer();
        }
        catch (Exception ex)
        {
            // Solo el tipo: el mensaje podría llevar el dato que se busca.
            Registro.Aviso("Informe", "Falta un dato que quitar del informe: " + ex.GetType().Name);
            return null;
        }
    }
}
