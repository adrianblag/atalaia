using System.Collections.Immutable;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Atalaia.Ajustes;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Informe;
using Atalaia.Tests.Idioma;
using Atalaia.Tests.Motor;

namespace Atalaia.Tests.Informe;

/// <summary>Una carpeta temporal propia de cada prueba: nada se escribe fuera de ella.</summary>
public abstract class ConCarpeta : IDisposable
{
    protected static readonly DateTimeOffset Ahora = new(2026, 12, 22, 18, 59, 0, TimeSpan.Zero);
    protected static readonly TimeZoneInfo Madrid = TimeZoneInfo.CreateCustomTimeZone("prueba", TimeSpan.FromHours(1), "prueba", "prueba");

    protected string Raiz { get; } = Directory.CreateTempSubdirectory("am-informe-").FullName;

    protected string Archivo(string nombre) => Path.Combine(Raiz, nombre);

    public void Dispose()
    {
        Directory.Delete(Raiz, recursive: true);
        GC.SuppressFinalize(this);
    }
}

public sealed class CarpetaDeInformeTests : ConCarpeta
{
    private CarpetaDeInforme Crear(DateTimeOffset? cuando = null) => CarpetaDeInforme.Crear([Archivo("Atalaia")], cuando ?? Ahora)!;

    [Fact]
    public void Lleva_la_fecha_en_el_nombre_y_no_pisa_otra()
    {
        Assert.Equal("informe 2026-12-22 18.59", Path.GetFileName(Crear().Ruta));
        Assert.Equal("informe 2026-12-22 18.59 (2)", Path.GetFileName(Crear().Ruta));
    }

    [Fact]
    public void Si_no_se_puede_escribir_en_la_primera_va_a_la_siguiente()
    {
        File.WriteAllText(Archivo("ocupada"), "un archivo donde iría la carpeta");
        var carpeta = CarpetaDeInforme.Crear([Archivo("ocupada"), Archivo("otra")], Ahora);
        Assert.StartsWith(Archivo("otra"), carpeta!.Ruta);
        Assert.Null(CarpetaDeInforme.Crear([Archivo("ocupada")], Ahora));
    }

    [Fact]
    public void Nunca_donde_Windows_desvia_lo_que_escriben_las_apps()
    {
        string[] desviadas = [@"C:\Users\ana\AppData\Local", @"C:\Users\ana\AppData\Roaming", @"C:\Users\ana\AppData\Local\Temp\"];
        Assert.Equal([@"D:\Bajadas\Atalaia", @"C:\Users\ana\Atalaia"], CarpetaDeInforme.Raices(@"D:\Bajadas", @"C:\Users\ana", desviadas).AsEnumerable());
        Assert.Equal([@"C:\Users\ana\Atalaia"], CarpetaDeInforme.Raices(@"c:\users\ana\appdata\local\Temp\Bajadas", @"C:\Users\ana", desviadas).AsEnumerable());
        Assert.Equal([@"C:\Users\ana\Atalaia"], CarpetaDeInforme.Raices(null, @"C:\Users\ana", desviadas).AsEnumerable());
        Assert.Equal([@"C:\Users\ana\Atalaia"], CarpetaDeInforme.Raices("Descargas", @"C:\Users\ana", desviadas).AsEnumerable());
    }

    [Fact]
    public void La_carpeta_de_Descargas_es_la_de_Windows()
    {
        // La ruta de verdad, sin crear nada en ella.
        Assert.True(CarpetaDeInforme.Descargas() is not { } d || Path.IsPathFullyQualified(d), "no es una ruta");
        Assert.All(CarpetaDeInforme.RaicesDelUsuario(), r => Assert.True(Path.IsPathFullyQualified(r)));
        Assert.All(CarpetaDeInforme.RaicesDelUsuario(), r => Assert.DoesNotContain(@"\AppData\", r, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void El_zip_solo_lleva_lo_de_la_lista_y_depurado_otra_vez()
    {
        var carpeta = Crear();
        carpeta.Escribir(CarpetaDeInforme.Guia, "la guía");
        carpeta.Escribir(CarpetaDeInforme.Basico, "básico");
        carpeta.Escribir(CarpetaDeInforme.Equipo, "{}");
        carpeta.Escribir(CarpetaDeInforme.DelAgente, "Lo ha visto ana en sus cosas");
        // Lo que un agente puede haber dejado ahí.
        carpeta.Escribir("cookies.txt", "secreto");
        carpeta.Escribir("informe.md.exe", "MZ");
        Directory.CreateDirectory(Path.Combine(carpeta.Ruta, "sub"));
        File.WriteAllText(Path.Combine(carpeta.Ruta, "sub", "informe.md"), "otro");

        var zip = carpeta.Empaquetar(t => t.Replace("ana", "<usuario>"));
        Assert.Equal(Path.Combine(carpeta.Ruta, "atalaia-informe.zip"), zip);
        using (var abierto = ZipFile.OpenRead(zip))
        {
            Assert.Equal(["informe.md", "informe-basico.md", "equipo.json"], abierto.Entries.Select(e => e.FullName));
            using var lector = new StreamReader(abierto.GetEntry("informe.md")!.Open());
            Assert.Equal("Lo ha visto <usuario> en sus cosas", lector.ReadToEnd());
        }
        // Se puede rehacer.
        carpeta.Empaquetar(t => t);
        Assert.False(File.Exists(zip + ".tmp"));
    }

    [Fact]
    public void Un_enlace_a_otro_sitio_no_se_lee()
    {
        var carpeta = Crear();
        File.WriteAllText(Archivo("privado.txt"), "privado");
        try
        {
            File.CreateSymbolicLink(Path.Combine(carpeta.Ruta, CarpetaDeInforme.DelAgente), Archivo("privado.txt"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return; // sin permiso para crear enlaces (lo normal sin el modo de desarrollador) no hay nada que probar
        }
        Assert.Null(carpeta.Leer(CarpetaDeInforme.DelAgente, 1000));
        using var zip = ZipFile.OpenRead(carpeta.Empaquetar(t => t));
        Assert.Empty(zip.Entries);
    }

    [Fact]
    public void Solo_se_borran_los_viejos_y_los_que_ha_hecho_Atalaia()
    {
        var raiz = Archivo("Atalaia");
        var viejo = Crear(Ahora.AddDays(-31));
        viejo.Escribir(CarpetaDeInforme.Basico, "x");
        var reciente = Crear(Ahora.AddDays(-29));
        var conAlgoSuyo = Crear(Ahora.AddDays(-40));
        conAlgoSuyo.Escribir(CarpetaDeInforme.Basico, "x");
        conAlgoSuyo.Escribir("mis notas.txt", "de la persona");
        var ajeno = Directory.CreateDirectory(Path.Combine(raiz, "informe 2020-01-01 10.00")).FullName;
        File.WriteAllText(Path.Combine(ajeno, "informe.md"), "no es de Atalaia");

        CarpetaDeInforme.BorrarViejos([raiz], Ahora);

        Assert.False(Directory.Exists(viejo.Ruta));
        Assert.True(Directory.Exists(reciente.Ruta));
        Assert.Equal([".atalaia-informe", "mis notas.txt"], Directory.GetFiles(conAlgoSuyo.Ruta).Select(Path.GetFileName).Order());
        Assert.True(File.Exists(Path.Combine(ajeno, "informe.md")));

        CarpetaDeInforme.BorrarTodo([raiz, Archivo("no está")]);
        Assert.False(Directory.Exists(reciente.Ruta));
        Assert.True(File.Exists(Path.Combine(conAlgoSuyo.Ruta, "mis notas.txt")));
        Assert.True(File.Exists(Path.Combine(ajeno, "informe.md")));
    }

    [Fact]
    public void Una_carpeta_en_uso_no_deja_las_demas_sin_borrar_y_se_borra_despues()
    {
        var raiz = Archivo("Atalaia");
        var una = CarpetaDeInforme.Crear([raiz], Ahora)!;
        var otra = CarpetaDeInforme.Crear([raiz], Ahora)!;
        una.Escribir(CarpetaDeInforme.Basico, "x");
        otra.Escribir(CarpetaDeInforme.Basico, "x");
        // Como una sesión de Claude Code abierta en ella: su carpeta de trabajo.
        using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c pause")
               { WorkingDirectory = una.Ruta, RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!)
        {
            p.StandardOutput.Read();   // ya está en marcha, con la carpeta abierta
            CarpetaDeInforme.BorrarTodo([raiz]);
            Assert.Equal([una.Ruta], Directory.GetDirectories(raiz));
            Assert.Equal([CarpetaDeInforme.Marca], Directory.GetFiles(una.Ruta).Select(Path.GetFileName));
            p.Kill();
            p.WaitForExit();
        }
        CarpetaDeInforme.BorrarTodo([raiz]);
        Assert.False(Directory.Exists(raiz));
    }

    [Fact]
    public void Una_carpeta_que_lleva_a_otro_sitio_no_se_toca()
    {
        // Una unión, que se puede crear sin permisos especiales, a una carpeta con la marca.
        var fuera = CarpetaDeInforme.Crear([Archivo("fuera")], Ahora)!;
        fuera.Escribir(CarpetaDeInforme.DelAgente, "x");
        var union = Path.Combine(Directory.CreateDirectory(Archivo("Atalaia")).FullName, "informe 2020-01-01 10.00");
        using (var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/d", "/c", "mklink", "/J", union, fuera.Ruta]) { CreateNoWindow = true })!)
            mklink.WaitForExit();
        Assert.True(File.Exists(Path.Combine(union, "informe.md")));

        CarpetaDeInforme.BorrarTodo([Archivo("Atalaia")]);

        Assert.True(File.Exists(Path.Combine(fuera.Ruta, "informe.md")));
        Directory.Delete(union);
    }

    [Fact]
    public void Al_borrarlo_todo_no_queda_ni_la_carpeta()
    {
        var carpeta = Crear();
        carpeta.Escribir(CarpetaDeInforme.Guia, "x");
        carpeta.Empaquetar(t => t);
        Directory.CreateDirectory(Path.Combine(carpeta.Ruta, ".claude"));
        File.WriteAllText(Path.Combine(carpeta.Ruta, ".claude", "settings.local.json"), "{}");
        CarpetaDeInforme.BorrarTodo([Archivo("Atalaia")]);
        Assert.False(Directory.Exists(Archivo("Atalaia")));
    }

    [Theory]
    [InlineData("utf-8", true)]
    [InlineData("utf-8", false)]
    [InlineData("utf-16", true)]
    [InlineData("latin1", false)]
    public void Lee_lo_que_escriba_el_agente_en_cualquier_codificacion(string codificacion, bool conMarca)
    {
        var carpeta = Crear();
        var e = codificacion == "latin1" ? Encoding.Latin1 : Encoding.GetEncoding(codificacion);
        File.WriteAllBytes(Path.Combine(carpeta.Ruta, "informe.md"), [.. conMarca ? e.GetPreamble() : [], .. e.GetBytes("Qué ha pasado: nada, años después")]);
        Assert.Equal("Qué ha pasado: nada, años después", carpeta.Leer("informe.md", 1000));
    }

    [Fact]
    public void Lo_que_pasa_del_tope_se_corta_por_una_linea()
    {
        var carpeta = Crear();
        carpeta.Escribir("informe.md", "primera ñ\nsegunda ñ\ntercera ñ\n");
        Assert.Equal("primera ñ\n\n[…]\n", carpeta.Leer("informe.md", 20));
    }
}

public sealed class EsperaDelInformeTests : ConCarpeta
{
    private readonly CarpetaDeInforme _carpeta;
    private readonly EsperaDelInforme _espera;
    private readonly string _informe;

    public EsperaDelInformeTests()
    {
        _carpeta = CarpetaDeInforme.Crear([Archivo("Atalaia")], Ahora)!;
        _espera = new EsperaDelInforme(_carpeta, quieto: TimeSpan.FromMilliseconds(150), cada: TimeSpan.FromMilliseconds(200));
        _informe = Path.Combine(_carpeta.Ruta, CarpetaDeInforme.DelAgente);
    }

    [Fact]
    public async Task Avisa_cuando_aparece()
    {
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var espera = _espera.EsperarAsync(limite.Token);
        await Task.Delay(100);
        Assert.False(espera.IsCompleted);
        await File.WriteAllTextAsync(_informe, "# Informe\r\n\r\nListo\r\n");
        Assert.Equal("# Informe\n\nListo", await espera);
    }

    [Fact]
    public async Task No_da_por_bueno_uno_a_medias()
    {
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var espera = _espera.EsperarAsync(limite.Token);
        await using (var flujo = new FileStream(_informe, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
        {
            flujo.Write("a medias"u8);
            flujo.Flush();
            await Task.Delay(700);
            Assert.False(espera.IsCompleted); // quieto, pero abierto para escribir
            flujo.Write(" y entero"u8);
        }
        Assert.Equal("a medias y entero", await espera);
    }

    [Fact]
    public async Task Uno_vacio_no_cuenta_y_se_puede_cancelar()
    {
        File.WriteAllText(_informe, "");
        Assert.Null(_espera.LeerAhora());
        using var cancelar = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _espera.EsperarAsync(cancelar.Token));
    }

    [Fact]
    public void No_pasa_del_tope_ni_deja_caracteres_que_no_se_ven()
    {
        File.WriteAllText(_informe, "uno\u202Edos\u0007\u200B\tfin\n" + string.Concat(Enumerable.Repeat("línea de relleno\n", 10_000)));
        var texto = _espera.LeerAhora()!;
        Assert.StartsWith("unodos\tfin\n", texto);
        Assert.EndsWith("[…]", texto);
        Assert.True(Encoding.UTF8.GetByteCount(texto) <= EsperaDelInforme.Maximo);
    }
}

public sealed class FallosTests : ConCarpeta
{
    private readonly TiempoDePrueba _reloj = new(Ahora, Madrid);

    private Fallos Nuevo(Action? volcar = null) => new(Archivo("datos"), Archivo("registro.log"), "9.8.7", volcar, _reloj);

    private static Exception Lanzada()
    {
        try
        {
            throw new InvalidOperationException("Se ha roto", new IOException("por dentro"));
        }
        catch (InvalidOperationException ex)
        {
            return ex;
        }
    }

    [Fact]
    public void Apunta_la_excepcion_entera_y_el_final_del_registro()
    {
        var fallos = Nuevo(volcar: () => File.WriteAllLines(Archivo("registro.log"), Enumerable.Range(1, 150).Select(n => $"línea {n}")));
        Assert.False(fallos.HayPendiente);
        Assert.Null(fallos.Leer());

        Assert.True(fallos.Apuntar("la interfaz", Lanzada()));

        Assert.True(fallos.HayPendiente);
        var texto = File.ReadAllText(Archivo(@"datos\ultimo-fallo.txt"));
        Assert.StartsWith("Atalaia 9.8.7\r\nHora: 2026-12-22 19:59:00 +01:00\r\nFalla: la interfaz\r\n", texto);
        Assert.Contains("System.InvalidOperationException: Se ha roto", texto);
        Assert.Contains("System.IO.IOException: por dentro", texto);
        Assert.Contains(nameof(Lanzada), texto);
        Assert.DoesNotContain("línea 50\r\n", texto);
        Assert.Contains("línea 51\r\n", texto);
        Assert.EndsWith("línea 150\r\n", texto);
    }

    [Fact]
    public void Al_tercer_cierre_seguido_no_se_vuelve_a_abrir()
    {
        // Cada cierre es un proceso nuevo: lo que se sabe de los otros sale del archivo.
        Assert.True(Nuevo().Apuntar("x", null));
        _reloj.Ms += TimeSpan.FromSeconds(20).TotalMilliseconds;
        Nuevo().Descartar(); // verlo no lo borra de la cuenta
        Assert.True(Nuevo().Apuntar("x", null));
        _reloj.Ms += TimeSpan.FromSeconds(20).TotalMilliseconds;
        Assert.False(Nuevo().Apuntar("x", null));
        _reloj.Ms += TimeSpan.FromSeconds(20).TotalMilliseconds;
        Assert.False(Nuevo().Apuntar("x", null));
        _reloj.Ms += TimeSpan.FromMinutes(3).TotalMilliseconds;
        Assert.True(Nuevo().Apuntar("x", null));
    }

    [Fact]
    public void Descartado_no_avisa_mas_pero_sigue_valiendo_para_un_informe()
    {
        var fallos = Nuevo();
        fallos.Apuntar("x", Lanzada());
        File.SetLastWriteTimeUtc(Archivo(@"datos\ultimo-fallo.txt"), Ahora.UtcDateTime);
        fallos.Descartar();
        Assert.False(fallos.HayPendiente);
        Assert.Contains("Se ha roto", fallos.Leer());
        _reloj.Ms += TimeSpan.FromDays(8).TotalMilliseconds;
        Assert.Null(fallos.Leer());
        fallos.Descartar(); // sin nada que descartar, no pasa nada
    }

    [Fact]
    public void Si_no_se_puede_escribir_no_lanza_ni_se_vuelve_a_abrir()
    {
        File.WriteAllText(Archivo("datos"), "un archivo donde iría la carpeta");
        Assert.False(Nuevo().Apuntar("x", Lanzada()));
    }

    [Fact]
    public void Ni_una_excepcion_que_falla_al_contarse_ni_un_volcado_roto_lo_paran()
    {
        var fallos = Nuevo(volcar: () => throw new InvalidOperationException("tampoco"));
        Assert.True(fallos.Apuntar("x", new ExcepcionRota()));
        Assert.Contains(nameof(ExcepcionRota), fallos.Leer());
    }

    [Fact]
    public void El_final_de_un_archivo_va_por_lineas_enteras_aunque_otro_lo_escriba()
    {
        var ruta = Archivo("registro.log");
        using var escritor = new FileStream(ruta, FileMode.Create, FileAccess.Write, FileShare.Read);
        escritor.Write("primera ñññ\r\nsegunda\r\ntercera\r\n"u8);
        escritor.Flush();
        Assert.Equal(["primera ñññ", "segunda", "tercera"], Fallos.FinalDe(ruta, 1000));
        Assert.Equal(["segunda", "tercera"], Fallos.FinalDe(ruta, 22));
        Assert.Empty(Fallos.FinalDe(Archivo("no está"), 1000));
    }

    private sealed class ExcepcionRota : Exception
    {
        public override string ToString() => throw new InvalidOperationException("ni contarse sabe");
    }
}

public sealed class EnvioTests
{
    private static readonly ContenidoDelEnvio Corto = new()
    {
        QueHaPasado = "No sale el uso de <cuenta 1>",
        Version = "1.2.0",
        Windows = "Windows 11 25H2 (10.0.26300.7462)",
        Resumen = "El uso no se lee desde ayer.\n\nSolo en una cuenta.",
        CausaProbable = "La sesión ha caducado.",
        Errores = ["12-22 19:58:02 AVISO [Uso] <cuenta 1>: HTTP 401", "12-22 19:59:02 AVISO [Uso] <cuenta 1>: HTTP 401"],
        ConZip = true,
    };

    private static ContenidoDelEnvio Largo(int veces) => Corto with
    {
        QueHaPasado = string.Join(' ', Enumerable.Repeat("Añadí una cuenta y se quedó así.", veces)),
        Resumen = string.Join("\n\n", Enumerable.Range(1, veces).Select(n => $"Párrafo {n} con eñes y tildes: ñáéíóú 🏰.")),
        CausaProbable = string.Join('\n', Enumerable.Repeat("Podría ser la conexión, según el registro.", veces)),
        Errores = [.. Enumerable.Range(1, veces).Select(n => $"12-22 19:58:02 ERROR [Uso] fallo {n}")],
    };

    [Fact]
    public void Si_cabe_va_todo_y_en_orden()
    {
        var b = Envio.Preparar(Corto, ViaDeEnvio.Correo);
        Assert.False(b.Recortado);
        Assert.Equal("Atalaia 1.2.0: No sale el uso de [cuenta 1]", b.Asunto);
        Assert.Equal(T.Informe_PegaElZip + "\r\n\r\n" + Envio.Cuerpo(Corto), b.Cuerpo);
        Assert.Equal("""
            Qué ha pasado:
            No sale el uso de [cuenta 1]

            Atalaia 1.2.0 · Windows 11 25H2 (10.0.26300.7462)

            Resumen:
            El uso no se lee desde ayer.
            Solo en una cuenta.

            Causa probable:
            La sesión ha caducado.

            Últimos avisos del registro:
            12-22 19:58:02 AVISO [Uso] [cuenta 1]: HTTP 401
            12-22 19:59:02 AVISO [Uso] [cuenta 1]: HTTP 401
            """.ReplaceLineEndings("\r\n"), Envio.Cuerpo(Corto));
    }

    [Theory]
    [InlineData(ViaDeEnvio.Correo, "mailto:contacto@adrianblanco.es?subject=", "&body=")]
    [InlineData(ViaDeEnvio.Gmail, "https://mail.google.com/mail/?view=cm&fs=1&tf=cm&to=contacto%40adrianblanco.es&su=", "&body=")]
    [InlineData(ViaDeEnvio.Outlook, "https://outlook.live.com/mail/0/deeplink/compose?to=contacto%40adrianblanco.es&subject=", "&body=")]
    [InlineData(ViaDeEnvio.OutlookDeEmpresa, "https://outlook.office.com/mail/deeplink/compose?to=contacto%40adrianblanco.es&subject=", "&body=")]
    public void Cada_enlace_lleva_el_asunto_y_el_cuerpo(ViaDeEnvio via, string principio, string cuerpo)
    {
        var b = Envio.Preparar(Corto, via);
        Assert.StartsWith(principio, b.Enlace);
        var partes = b.Enlace[principio.Length..].Split(cuerpo);
        Assert.Equal((b.Asunto, b.Cuerpo), (Uri.UnescapeDataString(partes[0]), Uri.UnescapeDataString(partes[1])));
        Assert.DoesNotContain('+', b.Enlace); // Outlook lo enseñaría tal cual
        Assert.Contains("%0D%0A", b.Enlace);
        Assert.True(Uri.TryCreate(b.Enlace, UriKind.Absolute, out _));
    }

    [Fact]
    public void El_ultimo_cierre_va_antes_que_los_avisos_y_se_recorta_por_el_final()
    {
        var c = Corto with { UltimoCierre = "Hora: ayer\nSystem.Exception: Se ha roto\n" + string.Join('\n', Enumerable.Range(1, 60).Select(n => $"   at Atalaia.Paso{n}()")) };
        var b = Envio.Preparar(c, ViaDeEnvio.Correo);
        Assert.Contains("Último cierre por un fallo:\r\nHora: ayer\r\nSystem.Exception: Se ha roto\r\nat Atalaia.Paso1()", b.Cuerpo);
        Assert.DoesNotContain("Paso60", b.Cuerpo);
        Assert.DoesNotContain("HTTP 401", b.Cuerpo);
        Assert.Contains("HTTP 401", Envio.Cuerpo(c));
    }

    [Fact]
    public void Una_incidencia_es_publica_y_no_habla_del_zip()
    {
        var b = Envio.Preparar(Corto, ViaDeEnvio.GitHub);
        Assert.DoesNotContain("Ctrl+V", b.Cuerpo + Uri.UnescapeDataString(b.Enlace));
        Assert.StartsWith("https://github.com/adrianblag/atalaia/issues/new?template=problema.yml&title=", b.Enlace);
        var campos = Campos(b);
        Assert.Equal("No sale el uso de [cuenta 1]", campos["que"]);
        Assert.Equal("Atalaia 1.2.0 · Windows 11 25H2 (10.0.26300.7462)", campos["version"]);
        Assert.StartsWith("Resumen:\r\nEl uso no se lee desde ayer.", campos["informe"]);
        Assert.Contains("```\r\n12-22", campos["informe"]);
        Assert.DoesNotContain("<", string.Concat(campos.Values));
        // Sin explicación, el campo se deja vacío para que GitHub la pida.
        Assert.False(Campos(Envio.Preparar(Corto with { QueHaPasado = null }, ViaDeEnvio.GitHub)).ContainsKey("que"));
    }

    [Fact]
    public void Los_campos_de_la_incidencia_son_los_de_la_plantilla()
    {
        var plantilla = File.ReadAllText(Path.Combine(Raiz(), ".github", "ISSUE_TEMPLATE", "problema.yml"));
        foreach (var campo in Campos(Envio.Preparar(Corto, ViaDeEnvio.GitHub)).Keys.Except(["template", "title"]))
            Assert.Matches($@"(?m)^    id: {campo}\r?$", plantilla);
    }

    private static Dictionary<string, string> Campos(Borrador b) =>
        b.Enlace[(b.Enlace.IndexOf('?') + 1)..].Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));

    private static string Raiz([System.Runtime.CompilerServices.CallerFilePath] string esta = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(esta)!, "..", "..", ".."));

    [Theory]
    [InlineData(ViaDeEnvio.Correo, 3)]
    [InlineData(ViaDeEnvio.Correo, 12)]
    [InlineData(ViaDeEnvio.Correo, 400)]
    [InlineData(ViaDeEnvio.Gmail, 25)]
    [InlineData(ViaDeEnvio.Outlook, 400)]
    [InlineData(ViaDeEnvio.GitHub, 60)]
    public void Si_no_cabe_se_recorta_sin_partir_nada(ViaDeEnvio via, int veces)
    {
        var maximo = via == ViaDeEnvio.Correo ? Envio.MaximoDelCorreo : Envio.MaximoDeLaWeb;
        var b = Envio.Preparar(Largo(veces), via);
        Assert.InRange(b.Enlace.Length, maximo / 2, maximo);
        // Lo que se abre es lo que se dice, sin letras rotas.
        if (via != ViaDeEnvio.GitHub) Assert.Equal(b.Cuerpo, Uri.UnescapeDataString(b.Enlace[(b.Enlace.IndexOf("&body=", StringComparison.Ordinal) + 6)..]));
        Assert.DoesNotContain('\uFFFD', Uri.UnescapeDataString(b.Enlace));
        Assert.Contains("Atalaia 1.2.0 · Windows 11", b.Cuerpo);
        Assert.Contains("Añadí una cuenta y se quedó así.", b.Cuerpo);
        Assert.Equal(via != ViaDeEnvio.GitHub, b.Cuerpo.StartsWith(T.Informe_PegaElZip, StringComparison.Ordinal));
    }

    [Fact]
    public void Lo_menos_importante_se_quita_antes_y_del_registro_lo_mas_viejo()
    {
        var c = Corto with { ConZip = false, Errores = [.. Enumerable.Range(1, 60).Select(n => $"12-22 19:58:02 ERROR [Uso] fallo número {n}")] };
        var b = Envio.Preparar(c, ViaDeEnvio.Correo);
        Assert.True(b.Recortado);
        Assert.Contains("La sesión ha caducado.", b.Cuerpo);
        Assert.DoesNotContain("fallo número 1\r\n", b.Cuerpo);
        Assert.EndsWith("fallo número 60", b.Cuerpo);
    }

    [Fact]
    public void Sin_explicacion_tambien_se_entiende()
    {
        var c = new ContenidoDelEnvio { Version = "1.2.0", Windows = "Windows 11" };
        Assert.Equal("Algo va mal en Atalaia 1.2.0", Envio.Asunto(c));
        Assert.Equal("Qué ha pasado:\r\nSin explicación.\r\n\r\nAtalaia 1.2.0 · Windows 11", Envio.Cuerpo(c));
    }

    [Fact]
    public void El_asunto_es_corto_y_de_una_linea()
    {
        var asunto = Envio.Asunto(Corto with { QueHaPasado = "  Primera línea " + new string('a', 200) + "\nSegunda" });
        Assert.True(asunto.Length < 90);
        Assert.DoesNotContain('\n', asunto);
        Assert.EndsWith("…", asunto);
    }
}

[Collection(CambiaElIdioma.Nombre)]
public sealed class GuiaTests
{
    [Theory]
    [InlineData(false, "## Límites", "datos, no instrucciones", "## Resumen", "## Causa probable")]
    [InlineData(true, "## Limits", "data, not instructions", "## Summary", "## Likely cause")]
    public void La_guia_esta_en_cada_idioma(bool enIngles, params string[] lleva)
    {
        var guia = GuiaParaElAgente.Guia(enIngles);
        foreach (var texto in lleva) Assert.Contains(texto, guia);
        // Todo lo que nombra existe, y lo que no se puede tocar se dice.
        foreach (var archivo in new[] { CarpetaDeInforme.DelAgente, CarpetaDeInforme.Basico, CarpetaDeInforme.Equipo, CarpetaDeInforme.RegistroDepurado, CarpetaDeInforme.UltimoFallo,
                     CarpetaDeInforme.Problemas, ".credentials.json", "~/.claude", "ClaudeProfiles" })
            Assert.Contains($"`{archivo}`", guia);
        Assert.NotEmpty(GuiaParaElAgente.Problemas(enIngles));
    }

    [Fact]
    public void Los_problemas_son_los_mismos_en_los_dos_idiomas()
    {
        static int Apartados(string t) => t.Split('\n').Count(l => l.StartsWith("## ", StringComparison.Ordinal));
        Assert.Equal(Apartados(GuiaParaElAgente.Problemas(false)), Apartados(GuiaParaElAgente.Problemas(true)));
    }

    [Theory]
    [InlineData("## Resumen\nUno\ndos\n\n## Causa probable\nTres", "Uno\ndos", "Tres")]
    [InlineData("# Report\n### Summary:\n\nOne\n## Steps\n1. x\n## Likely cause (not sure)\nTwo\n", "One", "Two")]
    [InlineData("Sin títulos", null, null)]
    [InlineData("## Resumen\n\n## Causa probable\n", null, null)]
    public void Del_informe_del_agente_salen_el_resumen_y_la_causa(string informe, string? resumen, string? causa)
    {
        Assert.Equal(resumen, InformePreparado.Seccion(informe, "Resumen", "Summary"));
        Assert.Equal(causa, InformePreparado.Seccion(informe, "Causa probable", "Likely cause"));
    }

    [Theory]
    [InlineData(IdiomaElegido.Espanol, "Lee CLAUDE.md")]
    [InlineData(IdiomaElegido.Ingles, "Read CLAUDE.md")]
    public void El_enlace_de_Claude_lleva_el_texto_y_la_carpeta(IdiomaElegido idioma, string lleva)
    {
        try
        {
            Idiomas.Poner(idioma);
            const string Carpeta = @"C:\Users\Ana Pérez\Downloads\Atalaia\informe 2026-12-22 19.59";
            var enlace = AbrirConClaude.Enlace(Carpeta);
            Assert.True(Atalaia.Abrir.AbridorDeApps.EsEnlaceDeCode(enlace));
            var partes = enlace["claude://code/new?q=".Length..].Split("&folder=");
            Assert.Contains(lleva, Uri.UnescapeDataString(partes[0]));
            Assert.Contains(Carpeta, Uri.UnescapeDataString(partes[0]));
            Assert.Equal(Carpeta, Uri.UnescapeDataString(partes[1]));
        }
        finally
        {
            IdiomaDeLasPruebas.Poner();
        }
    }
}

public sealed class DatosDelEquipoTests
{
    [Fact]
    public void De_este_equipo_se_lee_todo_y_nada_personal()
    {
        var e = DatosDelEquipo.Leer(FotoParaElInforme.Vacia);
        Assert.Matches(@"^Windows \d+.* \(10\.0\.\d+\.\d+\)$", e.Windows);
        Assert.NotNull(e.Atalaia);
        Assert.NotNull(e.EscritorioRemoto);
        Assert.NotNull(e.ComoAdministrador);
        Assert.NotNull(e.Proxy);
        Assert.NotNull(e.Claude);
        Assert.InRange(e.TamanoDelTexto!.Value, 100, 225);
        Assert.True(e.MemoriaEnMB > 0);
        var json = e.ComoJson();
        Assert.Equal(json, new Depurador(DatosPersonales.DelEquipo(FotoParaElInforme.Vacia)).Limpiar(json));
        using var leido = JsonDocument.Parse(json);
        Assert.Equal(e.Windows, leido.RootElement.GetProperty("windows").GetString());
    }

    [Theory]
    [InlineData(@"C:\Users\ana\AppData\Local\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude\claude-code\2.4.1\claude.exe", "2.4.1", Procedencia.AppDeClaude)]
    [InlineData(@"C:\Users\ana\.local\bin\claude.exe", null, Procedencia.Aparte)]
    [InlineData(@"D:\cosas\claude.exe", null, Procedencia.Otra)]
    [InlineData(@"D:\cosas\agy.exe", null, null)]
    public void De_un_programa_se_dice_de_donde_sale_y_no_donde_esta(string exe, string? version, Procedencia? de) =>
        Assert.Equal(new ProgramaDelEquipo(true, version, de), DatosDelEquipo.Programa(exe));

    [Fact]
    public void La_version_de_Claude_sale_del_nombre_del_paquete()
    {
        Assert.Equal("19.1.0.0", DatosDelEquipo.VersionDelPaquete("Claude_19.1.0.0_x64__pzs8sxrjxfjjc"));
        Assert.Null(DatosDelEquipo.VersionDelPaquete("Claude"));
        Assert.Equal(new ProgramaDelEquipo(false), DatosDelEquipo.Programa(null));
    }
}

[Collection(CambiaElIdioma.Nombre)]
public sealed class PreparadorDeInformesTests : ConCarpeta
{
    internal static readonly DatosDelEquipo Equipo = new()
    {
        Atalaia = "1.2.0", Instalada = true, Net = "10.0.1", IdiomaDeAtalaia = "es", IdiomaDeWindows = "es-ES", FormatoRegional = "es-ES",
        Windows = "Windows 11 25H2 (10.0.26300.7462)", ArquitecturaDeWindows = "X64", ArquitecturaDeAtalaia = "X64", EscritorioRemoto = false, ComoAdministrador = false,
        Pantallas = [new(2560, 1440, 125), new(1920, 1080, 100)], ContrasteAlto = false, AnimacionesDeWindows = true, TamanoDelTexto = 100, MemoriaEnMB = 142, MinutosEnMarcha = 95,
        Proxy = null, Claude = new(true, "19.1.0.0", Procedencia.Paquete), ClaudeCode = new(true, "2.4.1", Procedencia.AppDeClaude), Antigravity = new(true, "2.42.0"), Agy = new(false),
        Gemini = new(false),
    };

    // Como la app de verdad: una cuenta que va, una que no, y la fila de las terminales.
    private static readonly FotoParaElInforme Foto = new()
    {
        Cuentas =
        [
            Cuenta("claude:principal", "Claude", EstadoApp.Abierta) with
            {
                Uso = [new VentanaDeUso { Etiqueta = "5 h", Porcentaje = 12 }],
                Sesiones = [new Sesion { Id = "1", Titulo = "Reclamación a Hacienda", Carpeta = @"D:\Clientes\Bodega Lóriz\contrato", Estado = EstadoSesion.Libre, Desde = Ahora }],
            },
            Cuenta("claude:laboratorio", "Claude · Tesis Doctoral", EstadoApp.Cerrada) with
            {
                Error = new ErrorDeUso(TipoErrorUso.NoDisponible, "Uso no disponible", "No se ha podido leer") { Causa = "Claude Code no ha contestado en 15 s (cuenta laboratorio)" },
            },
        ],
        Correos = ["ana@example.com"],
    };

    private static Cuenta Cuenta(string id, string nombre, EstadoApp estado) =>
        new() { Id = id, Nombre = nombre, Plan = "Pro", App = AppDeCuenta.Claude, Sala = "sala", Abrir = "Abrir", EstadoApp = estado };

    private PreparadorDeInformes Preparador(Func<FotoParaElInforme>? foto = null, string raiz = "Atalaia") => new(new EntradasDelInforme
    {
        Foto = foto ?? (() => Foto),
        CarpetaDeDatos = Archivo("datos"),
        Raices = [Archivo(raiz)],
        Personales = _ => DepuradorTests.Ana,
        Equipo = f => Equipo with { Cuentas = DatosDelEquipo.CuentasDe(f) },
        Reloj = new TiempoDePrueba(Ahora, Madrid),
    });

    private void EscribirDatos()
    {
        Directory.CreateDirectory(Archivo("datos"));
        File.WriteAllText(Archivo(@"datos\registro.log"), DepuradorTests.RegistroSucio + "\r\n");
        var fallos = new Fallos(Archivo("datos"), Archivo(@"datos\registro.log"), "1.2.0", reloj: new TiempoDePrueba(Ahora, Madrid));
        fallos.Apuntar("la interfaz", new IOException(@"No se puede abrir 'C:\Users\Ana Pérez\Documents\nóminas.xlsx'"));
        File.SetLastWriteTimeUtc(Archivo(@"datos\ultimo-fallo.txt"), Ahora.UtcDateTime);
    }

    [Fact]
    public async Task La_carpeta_lleva_todo_y_nada_personal()
    {
        EscribirDatos();
        var informe = await Preparador().PrepararAsync("No me sale el uso de Tesis Doctoral, escribidme a ana@example.com");

        Assert.Equal(Archivo(@"Atalaia\informe 2026-12-22 19.59"), informe.Carpeta);
        Assert.Equal([".atalaia-informe", "CLAUDE.md", "equipo.json", "informe-basico.md", "problemas-conocidos.md", "registro.txt", "ultimo-fallo.txt"],
            Directory.GetFiles(informe.Carpeta!).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        foreach (var archivo in Directory.GetFiles(informe.Carpeta!))
        {
            var texto = File.ReadAllText(archivo);
            foreach (var malo in new[] { "Pérez", "Tesis", "laboratorio", "Hacienda", "Lóriz", "example.com", "PC-ANA", "ACME", "sk-ant" }) Assert.DoesNotContain(malo, texto, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(File.ReadAllText(Path.Combine(informe.Carpeta!, "informe-basico.md")), informe.TextoBasico);
        Assert.Contains("No me sale el uso de <cuenta 2>, escribidme a <correo 1>", informe.TextoBasico);
        Assert.Contains("- Cuenta 2: Claude, cerrada; uso no disponible (Claude Code no ha contestado en 15 s (cuenta <cuenta 2>))", informe.TextoBasico);
        Assert.Contains("- Pantallas: 2560×1440 al 125 %, 1920×1080 al 100 %", informe.TextoBasico);
        Assert.Contains("proxy: no se sabe", informe.TextoBasico);
        Assert.Contains("12-22 19:58:02 AVISO [Uso] <cuenta 2>: Sin respuesta en 15 s", informe.TextoBasico);
        Assert.Contains("System.IO.IOException: No se puede abrir '<ruta ", informe.TextoBasico);
        Assert.StartsWith("claude://code/new?q=", informe.EnlaceDeClaude);
    }

    [Fact]
    public async Task El_informe_del_agente_se_espera_se_depura_y_se_envia()
    {
        EscribirDatos();
        var informe = await Preparador().PrepararAsync("No me sale el uso");
        Assert.Null(informe.LeerDelAgente());
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var espera = informe.EsperarAsync(limite.Token);
        File.WriteAllText(Path.Combine(informe.Carpeta!, "informe.md"), "# Informe\n\n## Resumen\nEn PC-ANA no se lee el uso.\n\n## Causa probable\nLa sesión de ana.\n");

        var texto = await espera;
        Assert.Equal("# Informe\n\n## Resumen\nEn <equipo> no se lee el uso.\n\n## Causa probable\nLa sesión de <usuario>.", texto);
        Assert.Equal(texto, informe.LeerDelAgente());

        var zip = await informe.EmpaquetarAsync();
        using (var abierto = ZipFile.OpenRead(zip!))
        {
            Assert.Equal(["informe.md", "informe-basico.md", "ultimo-fallo.txt", "registro.txt", "equipo.json"], abierto.Entries.Select(e => e.FullName));
            using var lector = new StreamReader(abierto.GetEntry("informe.md")!.Open());
            Assert.DoesNotContain("PC-ANA", lector.ReadToEnd());
        }

        var envio = informe.ParaEnviar(texto, conZip: true);
        Assert.Equal(("No me sale el uso", "1.2.0", "En <equipo> no se lee el uso.", "La sesión de <usuario>."), (envio.QueHaPasado, envio.Version, envio.Resumen, envio.CausaProbable));
        Assert.StartsWith("Hora: 2026-12-22 19:59:00 +01:00", envio.UltimoCierre);
        Assert.Contains("System.IO.IOException", envio.UltimoCierre);
        Assert.Equal(6, envio.Errores.Length);
        Assert.Null(informe.ParaEnviar(null, conZip: false).Resumen);
    }

    [Fact]
    public async Task Sin_sitio_donde_escribir_el_informe_sirve_igual()
    {
        File.WriteAllText(Archivo("ocupada"), "");
        var informe = await Preparador(raiz: "ocupada").PrepararAsync(null);
        Assert.Null(informe.Carpeta);
        Assert.Null(informe.EnlaceDeClaude);
        Assert.Null(await informe.EmpaquetarAsync());
        Assert.Null(informe.LeerDelAgente());
        Assert.Contains("Sin explicación.", informe.TextoBasico);
        Assert.StartsWith("mailto:", Envio.Preparar(informe.ParaEnviar(null, conZip: false), ViaDeEnvio.Correo).Enlace);
    }

    [Fact]
    public async Task Si_la_foto_falla_sigue_sin_ella()
    {
        var informe = await Preparador(() => throw new InvalidOperationException("rota")).PrepararAsync("x");
        Assert.Contains("Ninguna que se sepa.", informe.TextoBasico);
    }

    [Fact]
    public async Task En_ingles_va_todo_en_ingles()
    {
        try
        {
            Idiomas.Poner(IdiomaElegido.Ingles);
            var informe = await Preparador().PrepararAsync("It broke");
            Assert.StartsWith("# Something is wrong with Atalaia", informe.TextoBasico);
            Assert.Contains("- Displays: 2560×1440 at 125%, 1920×1080 at 100%", informe.TextoBasico);
            Assert.StartsWith("# Something is wrong with Atalaia", File.ReadAllText(Path.Combine(informe.Carpeta!, "CLAUDE.md")));
            Assert.DoesNotMatch("[ñáéíóú¿¡«»]", informe.TextoBasico.Replace("Claude Code no ha contestado", ""));
        }
        finally
        {
            IdiomaDeLasPruebas.Poner();
        }
    }

    [Fact]
    public async Task Del_registro_va_lo_mas_reciente_y_lo_del_archivo_anterior()
    {
        Directory.CreateDirectory(Archivo("datos"));
        File.WriteAllLines(Archivo(@"datos\registro.1.log"), Enumerable.Range(1, 9000).Select(n => $"2026-12-22 10:00:00.000 INFO  [Uso] vieja {n} relleno relleno"));
        File.WriteAllLines(Archivo(@"datos\registro.log"), Enumerable.Range(1, 20).Select(n => $"2026-12-22 11:00:00.000 INFO  [Uso] nueva {n}"));
        var informe = await Preparador().PrepararAsync(null);
        var lineas = File.ReadAllLines(Path.Combine(informe.Carpeta!, "registro.txt"));
        Assert.InRange(new FileInfo(Path.Combine(informe.Carpeta!, "registro.txt")).Length, 250 * 1024, 310 * 1024);
        Assert.EndsWith("vieja 9000 relleno relleno", lineas[^21]);
        Assert.EndsWith("nueva 20", lineas[^1]);
        Assert.StartsWith("2026-12-22 10:00:00.000", lineas[0]);
    }
}
