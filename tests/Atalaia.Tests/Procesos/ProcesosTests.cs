using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Atalaia.Comun;
using Atalaia.Procesos;

namespace Atalaia.Tests.Procesos;

public class LineaDeOrdenesTests
{
    [Theory]
    [InlineData("""a b c""", new[] { "a", "b", "c" })]
    [InlineData("""x  a   "b c"  d """, new[] { "x", "a", "b c", "d" })]
    // El nombre del programa va sin escapes: sus barras se quedan como están.
    [InlineData("""C:\Program\x.exe\ --type=renderer""", new[] { @"C:\Program\x.exe\", "--type=renderer" })]
    [InlineData("""x a\\\"b""", new[] { "x", "a\\\"b" })]
    [InlineData("""x "a\\" b""", new[] { "x", @"a\", "b" })]
    [InlineData("""x a\\b c\d""", new[] { "x", @"a\\b", @"c\d" })]
    [InlineData("""x "a""b" c""", new[] { "x", "a\"b", "c" })]
    [InlineData("""x --user-data-dir="C:\Datos\Perfil uno" --flag""", new[] { "x", @"--user-data-dir=C:\Datos\Perfil uno", "--flag" })]
    [InlineData("", new string[0])]
    public void Parte_como_CommandLineToArgvW(string linea, string[] esperado) => Assert.Equal(esperado, LineaDeOrdenes.Partir(linea));

    [Fact]
    public void Los_interruptores_valen_con_cualquier_prefijo_y_mayusculas_y_gana_el_ultimo()
    {
        var args = LineaDeOrdenes.Partir("""claude.exe --USER-DATA-DIR=C:\a /user-data-dir=C:\b -user-data-dir="C:\c d" --startup""");
        Assert.Equal(@"C:\c d", LineaDeOrdenes.Interruptor(args, "user-data-dir"));
        Assert.Equal("", LineaDeOrdenes.Interruptor(args, "startup"));
        Assert.True(LineaDeOrdenes.Tiene(args, "Startup"));
        Assert.Null(LineaDeOrdenes.Interruptor(args, "type"));
    }

    [Fact]
    public void Tras_dos_guiones_ya_no_hay_interruptores()
    {
        // Como abre Windows el protocolo claude:// : la URL va tras «--» y no se toma por opción.
        var args = LineaDeOrdenes.Partir("""claude.exe --user-data-dir=C:\a -- "--user-data-dir=C:\b" claude://x""");
        Assert.Equal(@"C:\a", LineaDeOrdenes.Interruptor(args, "user-data-dir"));
        Assert.Equal(["--user-data-dir=C:\\b", "claude://x"], LineaDeOrdenes.Posicionales(args));
    }
}

public class ClasificadorDeProcesosTests
{
    private const string Electron = @"C:\Program Files\WindowsApps\Claude_1.2.3.0_x64__pzs8sxrjxfjjc\app\claude.exe";
    private const string Local = @"C:\Users\u\AppData\Local";
    private static readonly DateTime Inicio = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    private static ProcesoLeido P(int pid, string ruta, string linea, int padre = 1) =>
        new(pid, padre, Path.GetFileNameWithoutExtension(ruta), ruta, LineaDeOrdenes.Partir($"\"{ruta}\" {linea}"), Inicio);

    [Theory]
    [InlineData("claude", true)]
    [InlineData("Claude", true)]
    [InlineData("ANTIGRAVITY", true)]
    [InlineData("gemini", true)]
    [InlineData("language_server", true)]
    [InlineData("language_server_windows_x64", true)]
    [InlineData("chrome", false)]
    [InlineData("claude-desktop", false)]
    // Como los da la lista del sistema: con la extensión.
    [InlineData("claude.exe", true)]
    [InlineData("Antigravity.EXE", true)]
    [InlineData("language_server_windows_x64.exe", true)]
    [InlineData("claude.exe.exe", false)]
    [InlineData("chrome.exe", false)]
    [InlineData("", false)]
    public void Solo_se_leen_los_que_importan(string nombre, bool esperado) => Assert.Equal(esperado, ClasificadorDeProcesos.EsCandidato(nombre));

    [Fact]
    public void Claude_Desktop_cuenta_solo_el_principal_con_su_perfil()
    {
        var procesos = ClasificadorDeProcesos.Clasificar(
        [
            P(10, Electron, ""),
            P(11, Electron, "--type=renderer --user-data-dir=C:\\x", padre: 10),
            P(20, Electron.Replace("claude.exe", "Claude.exe"), """--user-data-dir="C:\Users\u\AppData\Local\ClaudeProfiles\trabajo2" """),
            P(21, Electron, "--type=gpu-process", padre: 20),
        ]);
        Assert.Equal([(10, (string?)null), (20, @"C:\Users\u\AppData\Local\ClaudeProfiles\trabajo2")], procesos.Select(p => (p.Pid, p.DirectorioDeDatos)));
        Assert.All(procesos, p => Assert.Equal(TipoDeProceso.ClaudeApp, p.Tipo));
    }

    [Fact]
    public void Claude_Code_de_perfil_y_suelto()
    {
        var deDefecto = $@"{Local}\Claude-Data\claude_pzs8sxrjxfjjc\claude-code\2.1.0\abc\claude.exe";
        var dePerfil = $@"{Local}\ClaudeProfiles\personal\claude-code\2.1.0\abc\claude.exe";
        var suelto = @"C:\Users\u\.local\bin\claude.exe";
        var procesos = ClasificadorDeProcesos.Clasificar([P(1, deDefecto, "--output-format stream-json"), P(2, dePerfil, ""), P(3, suelto, "")]);
        Assert.Equal([TipoDeProceso.ClaudeCode, TipoDeProceso.ClaudeCode, TipoDeProceso.ClaudeCodeSuelto], procesos.Select(p => p.Tipo));
        Assert.Equal($@"{Local}\Claude-Data\claude_pzs8sxrjxfjjc", ClasificadorDeProcesos.CarpetaDeClaudeCode(deDefecto));
        Assert.Equal($@"{Local}\ClaudeProfiles\personal", ClasificadorDeProcesos.CarpetaDeClaudeCode(dePerfil));
        Assert.Null(ClasificadorDeProcesos.CarpetaDeClaudeCode(suelto));
    }

    [Fact]
    public void Antigravity_es_el_padre_de_su_servidor_y_nunca_el_que_hace_de_Node()
    {
        var exe = $@"{Local}\Programs\antigravity\Antigravity.exe";
        var servidor = $@"{Local}\Programs\antigravity\resources\app\extensions\antigravity\bin\language_server_windows_x64.exe";
        var leidos = new[]
        {
            P(30, exe, "--updated"),
            P(31, exe, "--type=renderer", padre: 30),
            P(32, exe, @"--import=file:///C:/x/loader.mjs C:\x\server.js", padre: 5),
            P(33, exe, @"C:\x\agy.cjs", padre: 5),
            new ProcesoLeido(34, 30, "language_server_windows_x64", servidor, LineaDeOrdenes.Partir($"\"{servidor}\" --subclient_type hub"), Inicio),
        };
        Assert.Equal([30], ClasificadorDeProcesos.Clasificar(leidos).Select(p => p.Pid));
        // Antes de que arranque el servidor, vale el principal que no hace de Node.
        Assert.Equal([30], ClasificadorDeProcesos.Clasificar(leidos[..4]).Select(p => p.Pid));
    }

    [Fact]
    public void Gemini_es_el_de_su_carpeta_de_version()
    {
        var raiz = $@"{Local}\Google\Gemini\Gemini.exe";
        var app = $@"{Local}\Google\Gemini\app-1.27.4\Gemini.exe";
        var procesos = ClasificadorDeProcesos.Clasificar([P(40, raiz, ""), P(41, app, ""), P(42, app, "--type=renderer", padre: 41)]);
        Assert.Equal([(41, TipoDeProceso.Gemini)], procesos.Select(p => (p.Pid, p.Tipo)));
    }

    [Fact]
    public void Sin_ruta_no_se_clasifica()
    {
        // Un proceso protegido o que ha muerto al leerlo.
        Assert.Empty(ClasificadorDeProcesos.Clasificar([new ProcesoLeido(50, 1, "claude", null, [], Inicio)]));
    }

    [Fact]
    public void De_Antigravity_como_administrador_basta_el_nombre()
    {
        ProcesoLeido SinPermiso(int pid, int padre, string nombre) => new(pid, padre, nombre, null, [], Inicio);
        var procesos = ClasificadorDeProcesos.Clasificar(
            [SinPermiso(60, 1, "Antigravity"), SinPermiso(61, 60, "Antigravity"), SinPermiso(62, 60, "language_server_windows_x64"), SinPermiso(63, 1, "Gemini")]);
        Assert.Equal([(60, TipoDeProceso.Antigravity, "Antigravity.exe")], procesos.Select(p => (p.Pid, p.Tipo, p.Ruta)));
    }

    [Fact]
    public void Un_proceso_que_no_se_deja_abrir_no_se_da_por_muerto()
    {
        using var este = System.Diagnostics.Process.GetCurrentProcess();
        Assert.Equal(este.StartTime.ToFileTimeUtc(), ListaDeProcesos.InicioDe(este.Id));
        Assert.Null(ListaDeProcesos.InicioDe(3));   // los PID son múltiplos de 4
        // csrss está protegido: sin ser administrador, Windows no deja ni esperarlo.
        var protegido = System.Diagnostics.Process.GetProcessesByName("csrss")[0].Id;
        using var p = new ProcesosDeWindows().Abrir(protegido);
        Assert.NotNull(p);
        Assert.Equal(ListaDeProcesos.InicioDe(protegido), p.Inicio);
        p.AlTerminar(() => Assert.Fail("sigue vivo"));
        Assert.Null(new ProcesosDeWindows().Abrir(3));
    }

    [Fact]
    public void El_lector_ve_procesos_de_verdad_y_en_caliente_no_reserva_casi_nada()
    {
        // Sin nombres ni rutas del equipo: que funciona con lo que haya y que, sin procesos nuevos, no deja basura.
        using var lector = new LectorDeProcesos();
        var primera = lector.Mirar();
        Assert.True(primera.Coste.Procesos > 10);
        Assert.True(primera.Coste.Bufer >= 64 * 1024);
        Assert.All(primera.Procesos, p => Assert.False(string.IsNullOrEmpty(p.Ruta)));
        // Puede nacer un proceso de Claude entre dos sondeos: basta con que alguno de los siguientes no lea nada. Y puede haber
        // uno que no se deja leer (acabándose, o de administrador): se reintenta en cada sondeo y aquí no hay nada que medir.
        var caliente = Enumerable.Range(0, 5).Select(_ => lector.Mirar()).Where(f => f.Coste.Nuevos == 0).ToList();
        if (caliente.Count == 0) return;
        Assert.Contains(caliente, f => f.Coste.BytesReservados < 1024);
    }
}

public class ListaDeProcesosTests
{
    private static readonly int Cabecera = Unsafe.SizeOf<CabeceraDeProceso>();

    // Una lista como la de SystemProcessInformation: cada entrada, su cabecera y detrás su nombre (sin hilos).
    private static (byte[] Bufer, GCHandle Asa, int[] Desde) Lista(params (int Pid, int Padre, uint Sesion, long Inicio, string? Nombre)[] procesos)
    {
        var tamanos = procesos.Select(p => (Cabecera + (p.Nombre?.Length ?? 0) * 2 + 7) / 8 * 8).ToArray();
        var bufer = new byte[tamanos.Sum()];
        var asa = GCHandle.Alloc(bufer, GCHandleType.Pinned);
        var direccion = asa.AddrOfPinnedObject();
        var desde = new int[procesos.Length];
        for (int i = 0, d = 0; i < procesos.Length; d += tamanos[i], i++)
        {
            desde[i] = d;
            var (pid, padre, sesion, inicio, nombre) = procesos[i];
            var c = new CabeceraDeProceso
            {
                SiguienteEntrada = i == procesos.Length - 1 ? 0u : (uint)tamanos[i],
                Inicio = inicio,
                NombreLargo = (ushort)((nombre?.Length ?? 0) * 2),
                NombreMaximo = (ushort)((nombre?.Length ?? 0) * 2),
                NombreBufer = nombre is null ? 0 : direccion + d + Cabecera,
                Pid = pid,
                Padre = padre,
                Sesion = sesion,
            };
            MemoryMarshal.Write(bufer.AsSpan(d), in c);
            if (nombre is not null) MemoryMarshal.AsBytes(nombre.AsSpan()).CopyTo(bufer.AsSpan(d + Cabecera));
        }
        return (bufer, asa, desde);
    }

    private static List<(int Pid, int Padre, uint Sesion, long Inicio, string Nombre)> Recorrer(byte[] bufer, GCHandle asa)
    {
        var vistos = new List<(int, int, uint, long, string)>();
        var lista = new RecorridoDeProcesos(bufer, asa.AddrOfPinnedObject());
        while (lista.Siguiente()) vistos.Add((lista.Pid, lista.Padre, lista.Sesion, lista.Inicio, lista.Nombre.ToString()));
        return vistos;
    }

    [Fact]
    public void La_cabecera_tiene_la_distribucion_de_Windows()
    {
        if (IntPtr.Size != 8) return;
        // SYSTEM_PROCESS_INFORMATION en 64 bits (ntexapi.h).
        Assert.Equal(0x68, Cabecera);
        Assert.Equal(0x20, Marshal.OffsetOf<CabeceraDeProceso>(nameof(CabeceraDeProceso.Inicio)));
        Assert.Equal(0x38, Marshal.OffsetOf<CabeceraDeProceso>(nameof(CabeceraDeProceso.NombreLargo)));
        Assert.Equal(0x40, Marshal.OffsetOf<CabeceraDeProceso>(nameof(CabeceraDeProceso.NombreBufer)));
        Assert.Equal(0x50, Marshal.OffsetOf<CabeceraDeProceso>(nameof(CabeceraDeProceso.Pid)));
        Assert.Equal(0x58, Marshal.OffsetOf<CabeceraDeProceso>(nameof(CabeceraDeProceso.Padre)));
        Assert.Equal(0x64, Marshal.OffsetOf<CabeceraDeProceso>(nameof(CabeceraDeProceso.Sesion)));
    }

    [Fact]
    public void Recorre_la_lista_sin_copiar_los_nombres()
    {
        var (bufer, asa, _) = Lista((0, 0, 0, 0, null), (4, 0, 0, 10, "System"), (1234, 999, 1, 133_000_000_000_000_000, "claude.exe"));
        try
        {
            Assert.Equal([(0, 0, 0u, 0L, ""), (4, 0, 0u, 10L, "System"), (1234, 999, 1u, 133_000_000_000_000_000L, "claude.exe")], Recorrer(bufer, asa));
        }
        finally
        {
            asa.Free();
        }
    }

    [Fact]
    public void Lo_que_se_sale_del_bufer_no_se_lee()
    {
        var (bufer, asa, desde) = Lista((1, 0, 1, 1, "uno.exe"), (2, 0, 1, 2, "dos.exe"), (3, 0, 1, 3, "tres.exe"));
        try
        {
            // Un nombre que apunta fuera: se queda sin nombre (y no es candidato).
            var c = MemoryMarshal.Read<CabeceraDeProceso>(bufer.AsSpan(desde[0]));
            c.NombreBufer = asa.AddrOfPinnedObject() + bufer.Length;
            MemoryMarshal.Write(bufer.AsSpan(desde[0]), in c);
            // Un salto más corto que una cabecera: la lista está rota y se acaba ahí.
            c = MemoryMarshal.Read<CabeceraDeProceso>(bufer.AsSpan(desde[1]));
            c.SiguienteEntrada = 8;
            MemoryMarshal.Write(bufer.AsSpan(desde[1]), in c);
            Assert.Equal([(1, ""), (2, "dos.exe")], Recorrer(bufer, asa).Select(p => (p.Pid, p.Nombre)));
            // Y una lista cortada a media cabecera no se lee.
            Assert.Empty(Recorrer(bufer[..(Cabecera - 1)], asa));
        }
        finally
        {
            asa.Free();
        }
    }

    [Theory]
    [InlineData(0u, 64 * 1024)]
    [InlineData(100_000u, 128 * 1024)]
    [InlineData(600_000u, 768 * 1024)]
    [InlineData(4_000_000u, 77 * 64 * 1024)]
    public void El_bufer_tiene_un_cuarto_de_margen_en_bloques_de_64_KiB(uint necesario, int tamano) => Assert.Equal(tamano, LectorDeProcesos.TamanoPara(necesario));

    [Fact]
    public void Sobra_bufer_cuando_pasa_del_doble()
    {
        Assert.False(LectorDeProcesos.SobraBufer(768 * 1024, 600_000));
        Assert.False(LectorDeProcesos.SobraBufer(1536 * 1024, 600_000));
        Assert.True(LectorDeProcesos.SobraBufer(5 * 1024 * 1024, 600_000));
    }
}
