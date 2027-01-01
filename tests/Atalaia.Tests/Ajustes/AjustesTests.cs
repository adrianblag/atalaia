using System.IO;
using System.Text;
using Atalaia.Ajustes;
using Atalaia.Diorama;
using Atalaia.Informe;

namespace Atalaia.Tests.Ajustes;

// Una carpeta temporal propia de cada prueba, que se borra al acabar.
internal sealed class CarpetaTemporal : IDisposable
{
    public CarpetaTemporal() => Directory.CreateDirectory(Ruta);

    public string Ruta { get; } = Path.Combine(Path.GetTempPath(), "Atalaia.Tests", Guid.NewGuid().ToString("N"));

    public string Archivo(string nombre) => Path.Combine(Ruta, nombre);

    public void Dispose()
    {
        try { Directory.Delete(Ruta, recursive: true); }
        catch (IOException) { }
    }
}

// Un hilo de avisos que guarda lo que se le envía y lo ejecuta cuando se le pide.
internal sealed class ColaDeAvisos : SynchronizationContext
{
    private readonly Queue<(SendOrPostCallback, object?)> _cola = new();

    public override void Post(SendOrPostCallback d, object? state)
    {
        lock (_cola) _cola.Enqueue((d, state));
    }

    public void Ejecutar()
    {
        while (true)
        {
            (SendOrPostCallback, object?) tarea;
            lock (_cola)
            {
                if (_cola.Count == 0) return;
                tarea = _cola.Dequeue();
            }
            tarea.Item1(tarea.Item2);
        }
    }
}

public class AtajoTests
{
    [Fact]
    public void Por_defecto_es_Win_Mayus_I()
    {
        var atajo = Atajo.PorDefecto;
        Assert.Equal(ModificadoresAtajo.Win | ModificadoresAtajo.Shift, atajo.Modificadores);
        Assert.Equal(0x49, atajo.Tecla);
        Assert.True(atajo.EsValido);
        Assert.Equal("Win+Shift+I", atajo.ToString());
        Assert.Equal(["Win", "Mayús", "I"], atajo.Teclas);
    }

    [Theory]
    [InlineData("Win+Shift+I", "Win+Shift+I")]
    [InlineData("shift + win + i", "Win+Shift+I")]
    [InlineData("Control+Alt+F12", "Ctrl+Alt+F12")]
    [InlineData("Ctrl+Windows+Space", "Win+Ctrl+Space")]
    [InlineData("Alt+NumPad7", "Alt+NumPad7")]
    [InlineData("Ctrl+Shift+0xC0", "Ctrl+Shift+0xC0")]
    [InlineData("Win+5", "Win+5")]
    [InlineData("Win+PageDown", "Win+PageDown")]
    public void Se_lee_y_se_escribe_igual(string texto, string canonico)
    {
        Assert.True(Atajo.TryParse(texto, out var atajo));
        Assert.Equal(canonico, atajo.ToString());
        Assert.True(Atajo.TryParse(atajo.ToString(), out var otraVez));
        Assert.Equal(atajo, otraVez);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("I")]                  // sin modificador
    [InlineData("Win+")]
    [InlineData("Win+Shift")]          // sin tecla
    [InlineData("Win+Win+I")]          // repetido
    [InlineData("Hyper+I")]
    [InlineData("Win+F25")]
    [InlineData("Win+0x10")]           // Mayús como tecla
    [InlineData("Win+0x1FF")]
    [InlineData("Win+Tecla")]
    public void Lo_que_no_vale_se_rechaza(string? texto) => Assert.False(Atajo.TryParse(texto, out _));

    [Fact]
    public void Los_nombres_que_se_ven_van_en_espanol() =>
        Assert.Equal(["Win", "Ctrl", "Alt", "Mayús", "Supr"], new Atajo(ModificadoresAtajo.Win | ModificadoresAtajo.Ctrl | ModificadoresAtajo.Alt | ModificadoresAtajo.Shift, 0x2E).Teclas);
}

public class ModeloDeAjustesTests
{
    private static AjustesApp Con(params string[] ids) => new() { PorCuenta = [.. ids.Select(i => new AjustesDeCuenta(i))] };

    private static string[] Orden(AjustesApp a) => [.. a.PorCuenta.Select(c => c.Id)];

    [Fact]
    public void Los_de_por_defecto()
    {
        var g = AjustesApp.PorDefecto.General;
        Assert.True(g.Terminado);
        Assert.Equal(ModoAnimaciones.ComoWindows, g.Animaciones);
        Assert.Equal(Atajo.PorDefecto, g.Atajo);
        Assert.False(g.ArrancarConWindows);
        Assert.Empty(AjustesApp.PorDefecto.PorCuenta);
    }

    [Theory]
    [InlineData("  Trabajo 1  ", "Trabajo 1")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    [InlineData("A\tB\nC", "A B C")]
    [InlineData("1234567890123456789012345678901234567890", "12345678901234567890123456789012")]
    public void El_nombre_se_normaliza(string? nombre, string? esperado) =>
        Assert.Equal(esperado, AjustesApp.PorDefecto.ConNombre("x", nombre).De("x")!.Nombre);

    [Fact]
    public void Un_nombre_largo_no_parte_un_emoji()
    {
        var nombre = new string('a', 31) + "😀" + "b";
        Assert.Equal(new string('a', 31), AjustesDeCuenta.NormalizarNombre(nombre));
    }

    [Fact]
    public void Cambiar_una_cuenta_sin_ajustes_la_anade_al_final()
    {
        var a = Con("a", "b").ConOculta("c", true).ConSala("a", "despacho");
        Assert.Equal(["a", "b", "c"], Orden(a));
        Assert.True(a.De("c")!.Oculta);
        Assert.Equal("despacho", a.De("a")!.Sala);
        Assert.Null(a.ConSala("a", " ").De("a")!.Sala);
    }

    [Fact]
    public void Lo_que_no_cambia_devuelve_lo_mismo()
    {
        var a = Con("a", "b").ConNombre("a", "Uno");
        Assert.Same(a, a.ConNombre("a", " Uno "));
        Assert.Same(a, a.Incluir([new AjustesDeCuenta("b")]));
        Assert.Same(a, a.Mover("a", -1));
        Assert.Same(a, a.Mover("b", 5));
    }

    [Theory]
    [InlineData("c", -1, new[] { "a", "c", "b", "d" })]
    [InlineData("c", -9, new[] { "c", "a", "b", "d" })]
    [InlineData("a", 1, new[] { "b", "a", "c", "d" })]
    [InlineData("a", 3, new[] { "b", "c", "d", "a" })]
    [InlineData("d", 1, new[] { "a", "b", "c", "d" })]
    public void Mover_entre_todas(string id, int desplazamiento, string[] esperado) =>
        Assert.Equal(esperado, Orden(Con("a", "b", "c", "d").Mover(id, desplazamiento)));

    [Fact]
    public void Mover_solo_entre_las_que_se_ven()
    {
        // «x» es de un perfil que ya no está: no cuenta al subir o bajar, y no se mueve de su sitio.
        var a = Con("a", "x", "b", "c");
        Assert.Equal(["b", "x", "a", "c"], Orden(a.Mover("b", -1, ["a", "b", "c"])));
        Assert.Equal(["a", "x", "c", "b"], Orden(a.Mover("b", 1, ["a", "b", "c"])));
        // Una que se ve y aún no tenía ajustes los recibe, para que su sitio quede guardado.
        Assert.Equal(["a", "x", "b", "n", "c"], Orden(a.Mover("n", -1, ["a", "b", "c", "n"])));
    }

    [Fact]
    public void Incluir_y_delante()
    {
        var a = Con("a", "x").Incluir([new AjustesDeCuenta("b") { Sala = "estudio" }, new AjustesDeCuenta("a") { Oculta = true }]);
        Assert.Equal(["a", "x", "b"], Orden(a));
        Assert.False(a.De("a")!.Oculta);
        Assert.Equal("estudio", a.De("b")!.Sala);
        Assert.Equal(["a", "b", "x"], Orden(a.DelanteLasDe(["b", "a"])));
    }

    [Fact]
    public void Se_comparan_por_valor()
    {
        Assert.Equal(Con("a", "b"), Con("a", "b"));
        Assert.Equal(Con("a", "b").GetHashCode(), Con("a", "b").GetHashCode());
        Assert.NotEqual(Con("a", "b"), Con("b", "a"));
        Assert.NotEqual(Con("a"), Con("a") with { General = AjustesGenerales.PorDefecto with { Terminado = false } });
    }
}

public class AlmacenDeAjustesTests
{
    [Fact]
    public void Sin_archivo_son_los_de_por_defecto_y_no_se_escribe_nada()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        using (var almacen = new AlmacenDeAjustes(ruta))
            Assert.Equal(AjustesApp.PorDefecto, almacen.Actuales);
        Assert.False(File.Exists(ruta));
    }

    [Fact]
    public async Task Un_cambio_se_guarda_y_se_vuelve_a_leer_igual()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        var esperado = AjustesApp.PorDefecto
            .ConNombre("claude", "Claude · Trabajo 1").ConSala("claude", "estudio")
            .ConOculta("claude:personal", true).ConWindows("claude", true).ConSegundoPlano("claude:personal", false)
            with { General = new AjustesGenerales { Animaciones = ModoAnimaciones.Nunca, Terminado = false, Atajo = new Atajo(ModificadoresAtajo.Ctrl | ModificadoresAtajo.Alt, 0x41), ArrancarConWindows = true, OcultarIconos = true, PrimerosPasos = true } };

        using (var almacen = new AlmacenDeAjustes(ruta))
        {
            Assert.True(almacen.Cambiar(_ => esperado));
            Assert.Equal(esperado, almacen.Actuales);
            await almacen.VaciarAsync();
        }

        Assert.Equal(esperado, AlmacenDeAjustes.Leer(ruta));
        var texto = File.ReadAllText(ruta, Encoding.UTF8);
        Assert.Contains("\"nombre\": \"Claude · Trabajo 1\"", texto);     // legible, sin ·
        Assert.Contains("\"atajo\": \"Ctrl+Alt+A\"", texto);
        Assert.Contains("\"animaciones\": \"nunca\"", texto);
        Assert.DoesNotContain("\"sala\": null", texto);
        Assert.False(File.ReadAllBytes(ruta).AsSpan().StartsWith(Encoding.UTF8.Preamble));
        // Del temporal no queda nada.
        Assert.Equal(["ajustes.json"], Directory.GetFiles(carpeta.Ruta).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Muchos_cambios_seguidos_dejan_en_disco_el_ultimo()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        using var almacen = new AlmacenDeAjustes(ruta);
        for (var i = 0; i < 200; i++)
        {
            var n = i;
            almacen.Cambiar(a => a.ConNombre("c", $"Nombre {n}"));
        }
        await almacen.VaciarAsync();
        Assert.Equal("Nombre 199", AlmacenDeAjustes.Leer(ruta).De("c")!.Nombre);
    }

    [Fact]
    public async Task Quien_lee_mientras_se_escribe_ve_siempre_un_archivo_entero()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        using var almacen = new AlmacenDeAjustes(ruta);
        almacen.Cambiar(a => a.ConNombre("c", "Inicio"));
        await almacen.VaciarAsync();

        using var fin = new CancellationTokenSource();
        var lecturas = 0;
        var lector = Task.Run(() =>
        {
            while (!fin.IsCancellationRequested)
            {
                try
                {
                    // Igual que la app al arrancar: si se pudo leer, tiene que ser JSON entero y con la cuenta.
                    var bytes = File.ReadAllBytes(ruta);
                    var leidos = System.Text.Json.JsonDocument.Parse(bytes);
                    Assert.Equal("c", leidos.RootElement.GetProperty("cuentas")[0].GetProperty("id").GetString());
                    lecturas++;
                }
                catch (IOException) { }                  // el instante del cambio de nombre
                catch (UnauthorizedAccessException) { }
            }
        });
        for (var i = 0; i < 100; i++)
        {
            var n = i;
            almacen.Cambiar(a => a.ConNombre("c", new string('x', n % 30 + 1)));
            await almacen.VaciarAsync();
        }
        await fin.CancelAsync();
        await lector;
        Assert.True(lecturas > 0);
    }

    [Fact]
    public void Un_archivo_cogido_por_otro_programa_se_vuelve_a_intentar()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        var suyos = AjustesApp.PorDefecto.ConNombre("claude", "Trabajo");
        File.WriteAllBytes(ruta, AlmacenDeAjustes.Serializar(suyos));
        var cogido = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.None);
        // En un hilo propio: con el equipo cargado, los compartidos pueden tardar más que el segundo que espera Leer.
        var soltar = new Thread(() => { Thread.Sleep(200); cogido.Dispose(); });
        soltar.Start();
        Assert.Equal(suyos, AlmacenDeAjustes.Leer(ruta));
        soltar.Join();
    }

    [Fact]
    public async Task Si_no_se_puede_leer_no_se_pisa_sin_una_copia()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        var suyos = AlmacenDeAjustes.Serializar(AjustesApp.PorDefecto.ConNombre("claude", "Trabajo"));
        File.WriteAllBytes(ruta, suyos);
        AlmacenDeAjustes almacen;
        using (new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            almacen = new AlmacenDeAjustes(ruta);
            Assert.Equal(AjustesApp.PorDefecto, almacen.Actuales);
            // Sigue cogido: no hay copia, así que no se escribe.
            almacen.Cambiar(a => a.ConNombre("otra", "Uno"));
            await almacen.VaciarAsync();
        }
        Assert.Equal(suyos, File.ReadAllBytes(ruta));
        almacen.Cambiar(a => a.ConNombre("otra", "Dos"));
        await almacen.VaciarAsync();
        almacen.Dispose();
        Assert.Equal(suyos, File.ReadAllBytes(ruta + ".antes"));
        Assert.Equal("Dos", AlmacenDeAjustes.Leer(ruta).De("otra")!.Nombre);
    }

    [Fact]
    public void Un_archivo_roto_da_los_de_por_defecto_y_se_guarda_aparte()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        File.WriteAllText(ruta, "{ \"general\": { \"terminado\": fals");
        Assert.Equal(AjustesApp.PorDefecto, AlmacenDeAjustes.Leer(ruta));
        Assert.Equal("{ \"general\": { \"terminado\": fals", File.ReadAllText(ruta + ".roto"));
    }

    [Fact]
    public void Un_campo_que_no_vale_se_queda_en_su_valor_por_defecto()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        File.WriteAllText(ruta, """
            // a mano, con un comentario y comas de más
            {
              "version": 7,
              "nuevo": { "de": "una versión futura" },
              "general": { "animaciones": "aveces", "terminado": false, "atajo": "Win+", "otro": 1, },
              "cuentas": [
                { "id": "a", "nombre": "  Uno  ", "oculta": true, "extra": [1, 2] },
                { "nombre": "sin id" },
                null,
                { "id": "a", "nombre": "repetida" },
                { "id": "b", "sala": "" },
              ],
            }
            """);
        var a = AlmacenDeAjustes.Leer(ruta);
        Assert.Equal(ModoAnimaciones.ComoWindows, a.General.Animaciones);
        Assert.False(a.General.Terminado);
        Assert.Equal(Atajo.PorDefecto, a.General.Atajo);
        Assert.Equal(["a", "b"], a.PorCuenta.Select(c => c.Id));
        Assert.Equal("Uno", a.De("a")!.Nombre);
        Assert.True(a.De("a")!.Oculta);
        Assert.Null(a.De("b")!.Sala);
        Assert.False(File.Exists(ruta + ".roto"));
    }

    [Fact]
    public void Un_archivo_de_la_1_0_0_vale_y_estrena_lo_de_la_ventana_grande()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        File.WriteAllText(ruta, """
            {
              "version": 1,
              "general": { "animaciones": "siempre", "terminado": false, "atajo": "Ctrl+Alt+A", "arrancarConWindows": true, "ocultarIconos": true, "primerosPasos": true },
              "cuentas": [ { "id": "claude", "nombre": "Trabajo 1", "sala": "estudio", "oculta": false, "conWindows": true, "segundoPlano": true } ]
            }
            """);
        var a = AlmacenDeAjustes.Leer(ruta);
        Assert.Equal((ModoAnimaciones.Siempre, false, "Ctrl+Alt+A", true, true, true),
            (a.General.Animaciones, a.General.Terminado, a.General.Atajo.ToString(), a.General.ArrancarConWindows, a.General.OcultarIconos, a.General.PrimerosPasos));
        Assert.Equal((QueAbre.LosDos, (Atajo?)null, true), (a.General.QueAbre, a.General.AtajoDeVentana, a.General.Temporada));
        Assert.Null(a.Ventana);
        var c = a.De("claude")!;
        Assert.Equal(("Trabajo 1", "estudio", true, true, (int?)null), (c.Nombre, c.Sala, c.ConWindows, c.SegundoPlano, c.Casa));
    }

    [Fact]
    public async Task Lo_de_la_ventana_grande_se_guarda_y_se_vuelve_a_leer_igual()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        var esperado = AjustesApp.PorDefecto.ConCasa("claude", 3) with
        {
            General = new AjustesGenerales { QueAbre = QueAbre.Ventana, AtajoDeVentana = new Atajo(ModificadoresAtajo.Ctrl | ModificadoresAtajo.Alt, 0x42), Temporada = false },
            Ventana = new SitioDeVentana(-1900, 20, 1440, 900, true),
        };
        using (var almacen = new AlmacenDeAjustes(ruta))
        {
            almacen.Cambiar(_ => esperado);
            await almacen.VaciarAsync();
        }
        Assert.Equal(esperado, AlmacenDeAjustes.Leer(ruta));
        Assert.Contains("\"queAbre\": \"ventana\"", File.ReadAllText(ruta));
    }

    [Fact]
    public async Task La_mascota_y_el_personaje_se_guardan_y_se_vuelven_a_leer_igual()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        var creador = CargadorDiorama.CargarContrato().Mascotas.Creador;
        var personaje = creador.DeSerie["adrian"] with { Gafas = "redondas" };
        var esperado = AjustesApp.PorDefecto with { General = new AjustesGenerales { Mascota = AjustesGenerales.AMedida, Personaje = personaje } };
        using (var almacen = new AlmacenDeAjustes(ruta))
        {
            almacen.Cambiar(_ => esperado);
            await almacen.VaciarAsync();
        }
        Assert.Equal(esperado, AlmacenDeAjustes.Leer(ruta));
        Assert.Contains("\"glasses\": \"redondas\"", File.ReadAllText(ruta));

        // Tocado a mano o de otra versión: lo que falta o no existe no estropea el resto
        File.WriteAllText(ruta, """{ "general": { "mascota": "medida", "personaje": { "hair": "rasta", "glasses": "sol", "otra": "x" } } }""");
        var leido = creador.Ajustar(AlmacenDeAjustes.Leer(ruta).General.Personaje!);
        Assert.Equal(("sol", creador.Apartados["hair"].Orden[0]), (leido.Gafas, leido.Pelo));
        File.WriteAllText(ruta, """{ "general": { "atajo": "Win+Shift+J", "personaje": { "glasses": false, "hat": "gorra", "version": 2, "capas": [1, { }] } } }""");
        var general = AlmacenDeAjustes.Leer(ruta).General;
        Assert.Equal(("Win+Shift+J", "gorra", ""), (general.Atajo.ToString(), general.Personaje!.Sombrero, general.Personaje.Gafas));
        File.WriteAllText(ruta, """{ "general": { "mascota": "medida", "personaje": [1, 2] } }""");
        Assert.Equal((AjustesGenerales.AMedida, null), (AlmacenDeAjustes.Leer(ruta).General.Mascota, AlmacenDeAjustes.Leer(ruta).General.Personaje));
        File.WriteAllText(ruta, """{ "general": { "mascota": "" } }""");
        Assert.Equal(((string?)null, (Personaje?)null), (AlmacenDeAjustes.Leer(ruta).General.Mascota, AlmacenDeAjustes.Leer(ruta).General.Personaje));
    }

    [Fact]
    public async Task La_ultima_via_de_un_informe_se_guarda_y_una_que_no_vale_es_la_de_siempre()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        using (var almacen = new AlmacenDeAjustes(ruta))
        {
            almacen.Cambiar(a => a with { General = a.General with { ViaDeEnvio = ViaDeEnvio.OutlookDeEmpresa } });
            await almacen.VaciarAsync();
        }
        Assert.Contains("\"viaDeEnvio\": \"outlookDeEmpresa\"", File.ReadAllText(ruta));
        Assert.Equal(ViaDeEnvio.OutlookDeEmpresa, AlmacenDeAjustes.Leer(ruta).General.ViaDeEnvio);
        foreach (var mala in (string[])["\"paloma\"", "\"7\"", "null"])
        {
            File.WriteAllText(ruta, $$"""{ "general": { "viaDeEnvio": {{mala}} } }""");
            Assert.Equal(ViaDeEnvio.Correo, AlmacenDeAjustes.Leer(ruta).General.ViaDeEnvio);
        }
    }

    [Theory]
    [InlineData("""{ "general": { "queAbre": "todo", "atajoVentana": "Win+", "temporada": null }, "ventana": { "x": 1, "y": 2, "ancho": 0, "alto": 900 } }""")]
    [InlineData("""{ "general": { "atajo": "Ctrl+Alt+B", "atajoVentana": "Ctrl+Alt+B" }, "ventana": { "x": 1 } }""")]
    [InlineData("""{ "general": { "atajoVentana": "" }, "ventana": null }""")]
    public void Lo_de_la_ventana_grande_que_no_vale_se_queda_como_de_fabrica(string archivo)
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        File.WriteAllText(ruta, archivo);
        var a = AlmacenDeAjustes.Leer(ruta);
        Assert.Equal((QueAbre.LosDos, (Atajo?)null, true, (SitioDeVentana?)null), (a.General.QueAbre, a.General.AtajoDeVentana, a.General.Temporada, a.Ventana));
        Assert.False(File.Exists(ruta + ".roto"));
    }

    [Fact]
    public void Los_temporales_de_una_escritura_cortada_se_borran_al_leer()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        File.WriteAllBytes(ruta, AlmacenDeAjustes.Serializar(AjustesApp.PorDefecto.ConNombre("a", "Bien")));
        File.WriteAllText(carpeta.Archivo(".ajustes.json.123.abc.tmp"), "{ a medias");
        Assert.Equal("Bien", AlmacenDeAjustes.Leer(ruta).De("a")!.Nombre);
        Assert.Equal(["ajustes.json"], Directory.GetFiles(carpeta.Ruta).Select(Path.GetFileName));
    }

    [Fact]
    public void Escribir_espera_a_quien_tiene_el_archivo_abierto_un_momento()
    {
        using var carpeta = new CarpetaTemporal();
        var ruta = carpeta.Archivo("ajustes.json");
        File.WriteAllText(ruta, new string('x', 5000));
        // Como un antivirus: lo abre, lo lee un momento y lo suelta. Mientras, no se puede reemplazar; luego, sí.
        var lector = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        // En un hilo propio: con el equipo cargado, uno del grupo puede tardar más de lo que se reintenta.
        var suelta = new Thread(() =>
        {
            Thread.Sleep(60);
            lector.Dispose();
        });
        suelta.Start();
        AlmacenDeAjustes.EscribirAtomico(ruta, "{}"u8);
        suelta.Join();
        Assert.Equal("{}", File.ReadAllText(ruta));
        Assert.Equal(["ajustes.json"], Directory.GetFiles(carpeta.Ruta).Select(Path.GetFileName));
    }

    [Fact]
    public void Avisa_de_cada_cambio_en_orden_y_en_su_hilo()
    {
        var hilo = new ColaDeAvisos();
        using var almacen = new AlmacenDeAjustes(null, hilo);
        var vistos = new List<(string? Antes, string? Ahora)>();
        almacen.Cambio += (_, e) => vistos.Add((e.Antes.De("c")?.Nombre, e.Ahora.De("c")?.Nombre));

        Assert.True(almacen.Cambiar(a => a.ConNombre("c", "Uno")));
        Assert.False(almacen.Cambiar(a => a.ConNombre("c", "Uno")));     // sin cambio, sin aviso
        Assert.True(almacen.Cambiar(a => a.ConNombre("c", "Dos")));
        Assert.Equal("Dos", almacen.Actuales.De("c")!.Nombre);           // al momento
        Assert.Empty(vistos);                                            // el aviso, en su hilo

        hilo.Ejecutar();
        Assert.Equal([(null, "Uno"), ("Uno", "Dos")], vistos);
    }

    [Fact]
    public void Sin_hilo_de_avisos_avisa_en_el_del_cambio_y_dice_si_cambio_lo_general()
    {
        using var almacen = new AlmacenDeAjustes(null);
        CambioDeAjustes? visto = null;
        almacen.Cambio += (_, e) => visto = e;
        almacen.Cambiar(a => a.ConOculta("c", true));
        Assert.NotNull(visto);
        Assert.False(visto.CambioGeneral);
        almacen.Cambiar(a => a with { General = a.General with { Terminado = false } });
        Assert.True(visto.CambioGeneral);
    }

    [Fact]
    public void Despues_de_cerrar_no_acepta_cambios()
    {
        var almacen = new AlmacenDeAjustes(null, iniciales: AjustesApp.PorDefecto.ConNombre("c", "Uno"));
        Assert.Equal("Uno", almacen.Actuales.De("c")!.Nombre);
        almacen.Dispose();
        Assert.False(almacen.Cambiar(a => a.ConNombre("c", "Dos")));
        Assert.Equal("Uno", almacen.Actuales.De("c")!.Nombre);
    }
}
