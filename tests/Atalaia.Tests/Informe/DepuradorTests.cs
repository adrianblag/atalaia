using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Atalaia.Informe;

namespace Atalaia.Tests.Informe;

public class DepuradorTests
{
    private const string Sid = "S-1-5-21-1111111111-2222222222-3333333333-1001";

    // Una persona inventada, con todo lo que complica: tilde y espacio en la carpeta, nombre corto y OneDrive de empresa.
    internal static readonly DatosPersonales Ana = new()
    {
        Usuario = ["ana", "Ana Pérez", "ANAPRE~1"],
        Equipo = ["PC-ANA"],
        Dominio = ["ACMECORP", "acme.example"],
        Sid = [Sid],
        CarpetasDelUsuario = [@"C:\Users\Ana Pérez", @"C:\Users\ANAPRE~1"],
        CarpetasDeOneDrive = [@"C:\Users\Ana Pérez\OneDrive - Conservas Ñandú SL"],
        Cuentas = [["claude:principal", "Claude", "Principal"], ["claude:laboratorio", "Claude · Tesis Doctoral", "laboratorio", "Tesis Doctoral"]],
        Correos = ["ana@example.com"],
        Sesiones = ["Reclamación a Hacienda", @"D:\Clientes\Bodega Lóriz\contrato"],
    };

    private static string Limpiar(string texto) => new Depurador(Ana).Limpiar(texto);

    // ───────────── los datos del equipo ─────────────

    [Theory]
    [InlineData(@"C:\Users\Ana Pérez\Notas\secreto.txt")]
    [InlineData(@"c:\users\ana pérez\notas\secreto.txt")]
    [InlineData(@"C:\\Users\\Ana Pérez\\Notas\\secreto.txt")]
    [InlineData("C:/Users/Ana Pérez/Notas/secreto.txt")]
    [InlineData("C%3A%5CUsers%5CAna%20P%C3%A9rez%5CNotas%5Csecreto.txt")]
    [InlineData(@"C:\Users\Ana Perez\Notas\secreto.txt")]
    [InlineData(@"C:\Users\Ana P\u00e9rez\Notas\secreto.txt")]
    [InlineData(@"C:\Users\Ana PÃ©rez\Notas\secreto.txt")]
    [InlineData(@"C:\Users\ANAPRE~1\Notas\secreto.txt")]
    [InlineData("/c/Users/Ana Pérez/Notas/secreto.txt")]
    [InlineData("/mnt/c/Users/Ana Pérez/Notas/secreto.txt")]
    [InlineData(@"%USERPROFILE%\Notas\secreto.txt")]
    [InlineData(@"C:\Users\Ana Pérez\OneDrive - Conservas Ñandú SL\Notas\secreto.txt")]
    public void Un_archivo_del_usuario_se_queda_en_su_marca(string ruta) =>
        Assert.Equal("No se puede abrir '<ruta 1>': en uso", Limpiar($"No se puede abrir '{ruta}': en uso"));

    [Theory]
    [InlineData(@"C:\Users\Ana Pérez\AppData\Local\Atalaia\ajustes.json", @"%USERPROFILE%\AppData\Local\Atalaia\ajustes.json")]
    [InlineData(@"C:\Users\Ana Pérez\.claude\.credentials.json", @"%USERPROFILE%\.claude\.credentials.json")]
    [InlineData(@"C:\Users\Ana Pérez\AppData\Local\ClaudeProfiles\laboratorio\config.json", @"%USERPROFILE%\AppData\Local\ClaudeProfiles\<cuenta 2>\config.json")]
    [InlineData(@"C:\Users\Ana Pérez\AppData\Local\ClaudeProfiles\borrada\config.json", @"%USERPROFILE%\AppData\Local\ClaudeProfiles\<cuenta 3>\config.json")]
    [InlineData(@"C:\Program Files\WindowsApps\Claude_1.2.3.0_x64__pzs8sxrjxfjjc\app\claude.exe", @"C:\Program Files\WindowsApps\Claude_1.2.3.0_x64__pzs8sxrjxfjjc\app\claude.exe")]
    public void Las_carpetas_de_las_apps_se_entienden(string ruta, string limpia) => Assert.Equal($"Falta «{limpia}»", Limpiar($"Falta «{ruta}»"));

    [Fact]
    public void Un_nombre_corto_solo_se_quita_dentro_de_una_ruta()
    {
        var depurador = new Depurador(new DatosPersonales { Usuario = ["jo"] });
        Assert.Equal(@"jo, qué raro: OFICINA\<usuario> no entra", depurador.Limpiar(@"jo, qué raro: OFICINA\jo no entra"));
    }

    [Fact]
    public void Un_nombre_no_se_busca_dentro_de_una_palabra() =>
        Assert.Equal("La ventana de <usuario> en la mañana", Limpiar("La ventana de ana en la mañana"));

    [Fact]
    public void Lo_que_es_de_todos_se_queda() => Assert.Equal("Claude Principal y Claude Code", Limpiar("Claude Principal y Claude Code"));

    // ───────────── lo que tiene forma de dato ─────────────

    [Theory]
    [InlineData("sk-ant-" + "api03-AbCdEf123456_7890-xyz")]
    [InlineData("gho_" + "16C7e42F292c6912E7710c838347Ae178B4a")]
    [InlineData("github_" + "pat_11ABCDEFG0abcdefghij_klmnopqrstuvwxyz")]
    [InlineData("AIza" + "SyA-1234567890abcdefghijklmnopqrstu")]
    [InlineData("ya29" + ".a0AfH6SMBx-1234567890_abc.def")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0In0.dozjgNryP4J3jVmN")]
    [InlineData("0123456789abcdef0123456789abcdef01234567")]
    public void Un_secreto_no_sale(string secreto)
    {
        var limpio = Limpiar($"401 con {secreto}, y otra vez {secreto}");
        Assert.Equal("401 con <clave 1>, y otra vez <clave 1>", limpio);
        Assert.Equal("Authorization: Bearer <clave 1>", Limpiar($"Authorization: Bearer {secreto}"));
        Assert.DoesNotContain(secreto[^12..], Limpiar($$"""{\"accessToken\":\"{{secreto}}\",\"x\":1}"""));
    }

    [Theory]
    [InlineData("Escribe a luis.gomez+x@correo.example.org hoy", "Escribe a <correo 1> hoy")]
    [InlineData("Escribe a luis%40example.org hoy", "Escribe a <correo 1> hoy")]
    [InlineData("Dueño S-1-5-21-9-8-7-1002", "Dueño <sid 1>")]
    [InlineData("Sesión 3f2504e0-4f89-41d3-9a0c-0305e82c3301 y 3F2504E0-4F89-41D3-9A0C-0305E82C3301", "Sesión <id 1> y <id 1>")]
    [InlineData("Conectando a 192.168.1.44:443", "Conectando a <ip 1>:443")]
    [InlineData("Conectando a fe80::1ff:fe23:4567:890a", "Conectando a <ip 1>")]
    [InlineData("Tarjeta 00-1B-63-84-45-E6", "Tarjeta <mac 1>")]
    [InlineData("Host desconocido. (proxy.conservas.local:8080)", "Host desconocido. (<servidor 1>:8080)")]
    [InlineData("GET https://api.anthropic.com/api/oauth/usage?org=ana&x=1", "GET https://api.anthropic.com/api/oauth/usage?<parámetros>")]
    [InlineData("GET https://intranet.conservas.example/ana/pagos?id=4", "GET https://<servidor 1>/…?<parámetros>")]
    [InlineData(@"No existe D:\Facturas\2026\marzo.xlsx", "No existe <ruta 1>")]
    [InlineData(@"No existe \\nas-conservas\comun\marzo.xlsx", "No existe <ruta 1>")]
    [InlineData(@"No existe C:\Users\luis\cosas.txt", "No existe <ruta 1>")]
    [InlineData("Proyecto C--Users-Ana-Perez-tesis abierto", "Proyecto <ruta 1> abierto")]
    public void Lo_que_tiene_forma_de_dato_se_cambia_por_su_marca(string texto, string limpio) => Assert.Equal(limpio, Limpiar(texto));

    [Theory]
    [InlineData("Windows 10.0.26300.7462, Claude 19.1.0.0 y Atalaia 1.1.0")]
    [InlineData("2026-12-22 19:59:03.123 ERROR [Uso] Sin respuesta en 15 s · System.TimeoutException: The operation has timed out.")]
    [InlineData("   at Atalaia.Cuota.FuenteDeUso.LeerAsync(String id) in FuenteDeUso.cs:line 214")]
    [InlineData("System.Net.Http.HttpRequestException: Response status code does not indicate success: 429 (Too Many Requests).")]
    [InlineData("claude.exe (PID 41236) con 3 ventanas; escucha en 127.0.0.1")]
    [InlineData("Falta hook.exe; se copia de Atalaia.Hook.dll 1.1.0")]
    public void Lo_que_sirve_para_entender_el_fallo_se_queda(string linea) => Assert.Equal(linea, Limpiar(linea));

    [Fact]
    public void Un_nombre_partido_con_caracteres_que_no_se_ven_se_encuentra_igual() =>
        Assert.Equal("Hola, <usuario>", Limpiar("Hola, A\u200Bna \u202EPérez"));

    [Fact]
    public void Cada_cosa_lleva_siempre_la_misma_marca()
    {
        var depurador = new Depurador(Ana);
        Assert.Equal("<correo 1>", depurador.Limpiar("a@example.org"));
        Assert.Equal("<correo 2> y <correo 1>", depurador.Limpiar("b@example.org y A@example.org"));
    }

    // ───────────── un registro entero ─────────────

    internal static readonly string RegistroSucio = $$"""
        2026-12-22 19:58:01.001 INFO  [Arranque] Atalaia 1.1.0 en PC-ANA (ACMECORP\ana), Windows 10.0.26300.7462
        2026-12-22 19:58:01.120 INFO  [Cuentas] Perfil nuevo de Claude: Boda de Luis
        2026-12-22 19:58:02.004 AVISO [Uso] claude:laboratorio: Sin respuesta en 15 s · C:\Users\Ana Pérez\AppData\Local\ClaudeProfiles\laboratorio
        2026-12-22 19:58:02.310 AVISO [Uso] «Claude · Tesis Doctoral» HTTP 401 https://api.anthropic.com/api/oauth/usage?email=ana%40example.com
        2026-12-22 19:58:03.500 ERROR [Sesiones] No se lee C:\\Users\\Ana Pérez\\.claude\\projects\\C--Users-Ana-P-rez-Reclamacion\\3f2504e0-4f89-41d3-9a0c-0305e82c3301.jsonl · System.IO.IOException: The process cannot access the file 'C:\Users\Ana Pérez\Documents\Reclamación a Hacienda.docx' because it is being used by another process.
           at Atalaia.Sesiones.Lector.Leer(String ruta) in Lector.cs:line 88
        2026-12-22 19:58:04.000 INFO  [Sesiones] Título: RECLAMACION A HACIENDA; carpeta d:/clientes/bodega l%C3%B3riz/contrato
        2026-12-22 19:58:05.000 ERROR [Uso] Authorization: Bearer sk-ant-oat01-AAAAbbbbCCCC1111dddd2222 rechazado desde 10.20.30.41 ({{Sid}})
        2026-12-22 19:58:06.000 AVISO [Tuberia] \\.\pipe\Atalaia.{{Sid}} ocupada
        2026-12-22 19:58:07.000 INFO  [Abrir] c:/USERS/ANA PEREZ/onedrive - conservas ñandú sl/2026/nóminas.xlsx, de Conservas Ñandú SL <ana@example.com>
        2026-12-22 19:58:08.000 ERROR [Red] No such host is known. (proxy.acme.example:8080)
        """;

    [Fact]
    public void De_un_registro_muy_sucio_queda_solo_lo_util()
    {
        var limpio = Limpiar(RegistroSucio);

        foreach (var malo in new[]
        {
            "pérez", "perez", "p-rez", "pc-ana", "acme", "laboratorio", "tesis", "boda", "luis", "3f2504e0", "reclamaci", "hacienda", "bodega", "clientes",
            "sk-ant", "AAAAbbbb", "10.20.30", "S-1-5", "1111111111", "conservas", "nóminas", "@", "%40",
        })
            Assert.False(Contiene(limpio, malo), $"Queda «{malo}» en:\n{limpio}");
        Assert.DoesNotMatch(@"(?i)\bana\b", limpio);

        foreach (var util in new[]
        {
            "19:58:02.310 AVISO [Uso]", "Atalaia 1.1.0", "Windows 10.0.26300.7462", "Sin respuesta en 15 s", "HTTP 401 https://api.anthropic.com/api/oauth/usage",
            "System.IO.IOException: The process cannot access the file", "because it is being used by another process.",
            "at Atalaia.Sesiones.Lector.Leer(String ruta) in Lector.cs:line 88", @"%USERPROFILE%\AppData\Local\ClaudeProfiles\<cuenta 2>", "ERROR [Red]", ":8080",
        })
            Assert.Contains(util, limpio);
        Assert.Equal(RegistroSucio.Split('\n').Length, limpio.Split('\n').Length);
    }

    [Fact]
    public void Limpiar_dos_veces_da_lo_mismo_que_una()
    {
        var depurador = new Depurador(Ana);
        var limpio = depurador.Limpiar(RegistroSucio);
        Assert.Equal(limpio, depurador.Limpiar(limpio));
        // También con otro: el informe del agente repite las marcas del registro.
        Assert.Equal(limpio, Limpiar(limpio));
    }

    /// <summary>Ningún dato sobrevive, escrito de cualquier manera y en cualquier sitio de un texto.</summary>
    [Fact]
    public void Ningun_dato_sobrevive()
    {
        var azar = new Random(20261222);
        string[] palabras = ["Error", "al abrir", "la cuenta", "(", ")", "«", "»", ": ", ", ", "\n", "\t", "'", "\"", " ", " · ", "→", "=", "2026-12-22", "1.1.0", @"C:\", "/", @"\"];
        var datos = Ana.Usuario.Concat(Ana.Equipo).Concat(Ana.Dominio).Concat(Ana.Sid).Concat(Ana.CarpetasDelUsuario).Concat(Ana.CarpetasDeOneDrive)
            .Concat(Ana.Correos).Concat(Ana.Sesiones).Concat(["laboratorio", "Tesis Doctoral", "claude:laboratorio"]).ToArray();
        Func<string, string>[] formas =
        [
            d => d, d => d.ToUpperInvariant(), d => d.ToLowerInvariant(), d => d.Replace(@"\", @"\\"), d => d.Replace('\\', '/'), Uri.EscapeDataString,
            d => Uri.EscapeDataString(d).ToLowerInvariant(), d => d.Replace(" ", "%20"), SinTildes, d => SinTildes(d).ToUpperInvariant(), d => d.Normalize(NormalizationForm.FormD),
        ];
        for (var vez = 0; vez < 3000; vez++)
        {
            var dato = datos[azar.Next(datos.Length)];
            var escrito = formas[azar.Next(formas.Length)](dato);
            var (antes, despues) = (Separado(), Separado());
            var texto = $"{antes}{escrito}{despues}";
            var limpio = Limpiar(texto);
            Assert.False(Contiene(limpio, dato), $"«{dato}» sobrevive en «{texto}»: «{limpio}»");
        }

        // Pegado a otra palabra sería otra palabra: siempre hay algo en medio.
        string Separado() => " " + string.Concat(Enumerable.Range(0, azar.Next(4)).Select(_ => palabras[azar.Next(palabras.Length)] + " "));
    }

    [Fact]
    public void Un_registro_grande_se_limpia_en_poco_tiempo()
    {
        var grande = string.Join('\n', Enumerable.Repeat(RegistroSucio, 200));
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var limpio = Limpiar(grande);
        Assert.NotEqual(Depurador.Retirado, limpio);
        Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(15), $"Ha tardado {reloj.Elapsed}");
    }

    [Theory]
    [InlineData("a", 200_000)]
    [InlineData(@"\", 100_000)]
    [InlineData(@"C:\a ", 40_000)]
    [InlineData("a.", 100_000)]
    [InlineData("%5C", 50_000)]
    [InlineData("0:", 100_000)]
    public void Un_texto_raro_no_lo_atasca(string trozo, int veces)
    {
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        // Limpio o retirado, pero pronto.
        Limpiar(string.Concat(Enumerable.Repeat(trozo, veces)));
        Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(30), $"Ha tardado {reloj.Elapsed}");
    }

    // Como lo leería alguien que lo busca: sin mirar mayúsculas, tildes, barras ni códigos de URL.
    private static bool Contiene(string texto, string dato) => Llano(texto).Contains(Llano(dato), StringComparison.Ordinal);

    private static string Llano(string texto) =>
        SinTildes(Uri.UnescapeDataString(texto)).ToLowerInvariant().Replace(@"\\", @"\").Replace('/', '\\');

    private static string SinTildes(string texto) =>
        string.Concat(texto.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
}
