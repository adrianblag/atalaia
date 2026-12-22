using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit.Abstractions;

namespace Atalaia.Tests.Idioma;

/// <summary>
/// Los textos visibles van en los <c>.resx</c>: en el código no puede quedar ningún literal con pinta de texto en español
/// (con tildes, ñ, ¿ o «», o de varias palabras) fuera de los registros, las excepciones y los comentarios.
/// </summary>
public partial class LiteralesTests(ITestOutputHelper salida)
{
    // Archivos enteros que no se miran, con su porqué. Las de «se rehace» y «pendiente» se quitan al pasar sus textos.
    private static readonly string[] SinMirar =
    [

        "VentanaGrande/VentanaDeLaAldea.cs",        // pendiente
        "Diorama/",                                 // los fallos del contrato: solo salen si la app está mal hecha
        "Tuberia/",                                 // los mensajes entre instancias: sus fallos van al registro
        "Ajustes/ArchivoDeAjustes.cs",              // por qué se descarta un ajuste: al registro
        "Estado/TextosDeDemo.cs",                   // el español de demo.json, para traducirlo
        "Estado/DetallesDeDemo.cs",                 // datos de --demo: se traducen con TextosDeDemo al enseñarlos
        "Estado/VecinasDeDemo.cs",                  // igual
        "Historial/HistorialDeDemo.cs",             // igual
        "Informe/Depurador.cs",                     // expresiones y marcas (<cuenta 1>), iguales en los dos idiomas
        "Informe/Fallos.cs",                        // el archivo de un fallo: se escribe sin usar los textos, por si es lo roto
    ];

    // Literales sueltos que no se enseñan.
    private static readonly (string Archivo, string Literal)[] Excepciones =
    [

        ("Panel/Vistas/EntradasDeMenu.cs", "Claude Code · "),                // nombres de producto
        ("Panel/Vistas/Textos.cs", "Claude Desktop"),
        ("Panel/Vistas/Textos.cs", "h:mm tt"),                              // un formato de hora
        ("VentanaGrande/BarraDeTitulo.cs", "Segoe Fluent Icons, Segoe MDL2 Assets"),
        ("Apariencia/DetectorDeApariencia.cs", "Atalaia · ajustes de Windows"), // nombres de ventanas ocultas
        ("Bandeja/IconosDeOtrasApps.cs", @"Control Panel\NotifyIconSettings"),  // una clave del registro
        ("Comun/Identidad.cs", "Atalaia Prueba"),
        ("Cuentas/DescubridorDeCuentas.cs", "Google AI"),
        ("Cuentas/EstadoDeCuentas.cs", "Claude Code"),
        ("Cuota/CanalDeInicio.cs", "Login successful"),                      // lo que dice Claude Code al entrar
        ("Cuota/Lectores.cs", "Claude Code"),
        ("Cuota/Lecturas.cs", "Claude Code"),
        ("Cuota/Programas.cs", "Claude Code"),
        ("Sesiones/EstadoDeRegistro.cs", "Claude Code"),
        ("Cuentas/RutasDeClaude.cs", "Local State"),                         // un archivo de Claude
        ("Cuota/ProxyDeWindows.cs", @"Software\Microsoft\Windows\CurrentVersion\Internet Settings"), // claves del registro
        ("Cuota/ProxyDeWindows.cs", @"Software\Policies\Microsoft\Windows\CurrentVersion\Internet Settings"),
        ("Cuota/Lectores.cs", "dial tcp"),                                   // lo que dice agy sin red o sin sesión
        ("Cuota/Lectores.cs", "no such host"),
        ("Cuota/Lectores.cs", "connection refused"),
        ("Cuota/Lectores.cs", "connection reset"),
        ("Cuota/Lectores.cs", "connection was forcibly closed"),
        ("Cuota/Lectores.cs", "network is unreachable"),
        ("Cuota/Lectores.cs", "i/o timeout"),
        ("Cuota/Lectores.cs", "timed out"),
        ("Cuota/Lectores.cs", "deadline exceeded"),
        ("Cuota/Lectores.cs", "unexpected eof"),
        ("Cuota/Lectores.cs", "not logged in"),
        ("Cuota/Lectores.cs", "log in"),
        ("Cuota/Lectores.cs", "sign in"),
        ("Cuota/Lectores.cs", "not authenticated"),
        ("Abrir/AbridorDeApps.cs", "activación"),                            // lo que sigue va al registro
        ("Abrir/CerradorDeApps.cs", "{cuenta}: cerrar del todo → {r.Fin} en {r.Tardanza.TotalMilliseconds:F0} ms"),
        ("Comun/Registro.cs", "Registro sin disco: {ex.Message}"),
        ("Comun/Registro.cs", "(faltan {perdidas} líneas: no se podía escribir)"),
        ("Sesiones/VigilanteDeSesiones.cs", " ({(ahora - DateTimeOffset.FromUnixTimeMilliseconds(ms)).TotalMilliseconds:F0} ms tras escribirse)"),
        ("Bandeja/IconoDeLaBandeja.cs", "sesión bloqueada"),
        ("Bandeja/IconoDeLaBandeja.cs", "sesión desconectada"),
        ("Bandeja/IconoDeLaBandeja.cs", "pantalla apagada"),
        ("Bandeja/IconoDeLaBandeja.cs", "ocupado por otra app"),
        ("Bandeja/IconoDeLaBandeja.cs", "Windows no lo admite"),
        ("Bandeja/IconoDeLaBandeja.cs", ", tras {_intentos} reintentos"),
        ("App.Cableado.cs", "menú"),
        ("App.Cableado.cs", "WM_CLOSE a la ventana de la bandeja"),
        ("App.Cableado.cs", "WM_CLOSE a la ventana del panel"),
        ("App.Cableado.cs", "otro idioma; se vuelve a abrir"),
        ("App.xaml.cs", "lo pide el desinstalador"),
        ("App.xaml.cs", "quitar el icono"),
        ("App.xaml.cs", "cerrar la ventana grande"),
        ("App.xaml.cs", "cerrar el panel"),
        ("App.xaml.cs", "parar las versiones"),
        ("App.xaml.cs", "parar las sesiones"),
        ("App.xaml.cs", "parar las conversaciones"),
        ("App.xaml.cs", "parar el uso"),
        ("App.xaml.cs", "parar cuentas y procesos"),
        ("App.xaml.cs", "escribir el historial"),
        ("App.xaml.cs", "escribir los ajustes"),
        ("App.xaml.cs", "soltar el motor"),
        ("App.xaml.cs", "soltar la apariencia"),
        ("App.xaml.cs", "la interfaz"),                                     // dónde ha fallado, a ultimo-fallo.txt
        ("App.xaml.cs", "un fallo; se vuelve a abrir"),
        ("App.xaml.cs", "un fallo que se repite; no se vuelve a abrir"),
        ("Bandeja/App.Bandeja.cs", "el icono de la bandeja"),
        ("Informe/CuadroDeFallo.cs", @"Atalaia no puede seguir abierta.\nAtalaia can't stay open.\n\n"), // si fallan hasta los textos
        ("Informe/SalidasDelInforme.cs", "el borrador"),                     // qué no se ha abierto, al registro
        ("Informe/SalidasDelInforme.cs", "la carpeta del informe"),
        ("Informe/SalidasDelInforme.cs", "Preferred DropEffect"),            // un formato del portapapeles
        ("Informe/CarpetaDeInforme.cs", "Carpeta de un informe de Atalaia · "), // la marca de la carpeta, en un archivo oculto
        ("Informe/CarpetaDeInforme.cs", "yyyy-MM-dd HH.mm"),                 // un formato de hora
        ("Informe/DatosDelEquipo.cs", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion"), // claves del registro
        ("Informe/DatosDelEquipo.cs", @"Software\Microsoft\Windows\CurrentVersion\Internet Settings"),
        ("Informe/InformeBasico.cs", "Claude Code: "),                       // nombres de producto
        ("Informe/PreparadorDeInformes.cs", "Causa probable"),               // los títulos que la guía pide al agente
        ("Informe/PreparadorDeInformes.cs", "Likely cause"),
        ("Instalacion/App.Instalacion.cs", "versión nueva"),
        ("Instalacion/Desinstalacion.cs", "cerrar Atalaia"),                 // los pasos, al registro de la desinstalación
        ("Instalacion/Desinstalacion.cs", "devolver los iconos de la bandeja"),
        ("Instalacion/Desinstalacion.cs", "quitar el arranque con Windows"),
        ("Instalacion/Desinstalacion.cs", "quitar el complemento de Antigravity"),
        ("Instalacion/Desinstalacion.cs", "borrar los informes"),
        ("Instalacion/Desinstalacion.cs", "borrar los datos"),
        ("Historial/AlmacenDeHistorial.cs", "rehacer la bitácora"),          // al registro
        ("Historial/AlmacenDeHistorial.cs", "apuntar en la bitácora"),
        ("Historial/AlmacenDeHistorial.cs", "guardar el uso"),
        ("Program.cs", "fuera de la interfaz"),
        ("Program.cs", "el arranque"),
        ("Program.cs", ", abierta otra vez tras un fallo"),
        ("Program.cs", ", abierta otra vez en otro idioma"),
        ("Program.cs", "; {opciones.Ignorados.Length} argumentos ignorados"),
        ("Program.cs", "{contrato.Poses.Count} poses, {contrato.Glifos.Count} glifos"),
        ("Program.cs", "; demo con {demo.Escenarios.Count} escenarios"),
    ];

    [Fact]
    public void No_quedan_textos_visibles_en_el_codigo()
    {
        var raiz = Path.Combine(Raiz(), "src", "Atalaia");
        var sobran = new List<string>();
        var usadas = new HashSet<(string, string)>();
        var mirados = 0;
        foreach (var ruta in Directory.EnumerateFiles(raiz, "*.cs", SearchOption.AllDirectories))
        {
            var nombre = Path.GetRelativePath(raiz, ruta).Replace('\\', '/');
            if (nombre.StartsWith("obj/", StringComparison.Ordinal) || nombre.StartsWith("bin/", StringComparison.Ordinal)
                || SinMirar.Any(s => s.EndsWith('/') ? nombre.StartsWith(s, StringComparison.Ordinal) : nombre == s))
                continue;
            mirados++;
            var codigo = File.ReadAllText(ruta);
            foreach (Match m in Piezas().Matches(codigo))
            {
                if (!m.Groups["texto"].Success) continue;
                var literal = m.Groups["texto"].Value;
                if (!PareceTexto().IsMatch(Hueco().Replace(literal, "")) || DeRegistroOExcepcion(codigo, m.Index)) continue;
                if (Excepciones.Contains((nombre, literal))) usadas.Add((nombre, literal));
                else sobran.Add($"{nombre}:{codigo.AsSpan(0, m.Index).Count('\n') + 1}: «{literal}»");
            }
        }
        foreach (var s in sobran) salida.WriteLine(s);
        Assert.True(mirados > 50, "no se ha encontrado el código");
        Assert.True(sobran.Count == 0, "Textos en el código, que van en los .resx:\n" + string.Join('\n', sobran));
        Assert.Equal([], Excepciones.Except(usadas)); // las que ya no hacen falta, fuera
    }

    // La instrucción en la que está (desde el último «;», «{» o «}») es un registro o lanza una excepción
    private static bool DeRegistroOExcepcion(string codigo, int indice)
    {
        var desde = codigo.LastIndexOfAny([';', '{', '}'], indice);
        // La llave de un hueco no empieza instrucción: se mira al menos la línea entera
        desde = Math.Min(desde, codigo.LastIndexOf('\n', indice));
        var antes = codigo[Math.Max(0, desde)..indice];
        return antes.Contains("Registro.", StringComparison.Ordinal) || antes.Contains("Exception(", StringComparison.Ordinal);
    }

    private static string Raiz([CallerFilePath] string esta = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(esta)!, "..", "..", ".."));

    // Los comentarios y los caracteres se saltan; de cada cadena, lo de entre comillas
    [GeneratedRegex(@"//[^\n]*|/\*[\s\S]*?\*/|'(?:\\.|[^'\\\n])+'|(?:\$@|@\$|@)""(?<texto>(?:[^""]|"""")*)""|\$?""(?<texto>(?:\{[^{}\n]*\}|\\.|[^""\\\n{]|\{)*)""")]
    private static partial Regex Piezas();

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex Hueco();

    [GeneratedRegex(@"[áéíóúÁÉÍÓÚñÑ¿¡«»]|\p{L}{2,}[,.:;]? +(· )?\p{L}|\p{L} \p{L}{2,}")]
    private static partial Regex PareceTexto();
}
