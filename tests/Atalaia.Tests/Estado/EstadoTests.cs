using System.Text.RegularExpressions;
using Atalaia.Diorama;
using Atalaia.Estado;

namespace Atalaia.Tests.Estado;

// Un reloj fijo, en una zona sin cambio de hora (UTC+1), para que las pruebas no dependan del día ni del equipo.
internal sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public static readonly TimeZoneInfo Zona = TimeZoneInfo.CreateCustomTimeZone("Prueba", TimeSpan.FromHours(1), "Prueba", "Prueba");

    public DateTimeOffset Ahora { get; set; } = ahora;

    public override DateTimeOffset GetUtcNow() => Ahora.ToUniversalTime();

    public override TimeZoneInfo LocalTimeZone => Zona;
}

// Un hilo de interfaz de mentira: guarda lo que se le envía y lo ejecuta cuando se le pide, en el hilo que lo pide.
internal sealed class HiloDePrueba : SynchronizationContext
{
    private readonly Queue<(SendOrPostCallback, object?)> _cola = new();

    public int Pendientes { get { lock (_cola) return _cola.Count; } }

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

public class EstadoDelIconoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 4, 12, 41, 0, TimeSpan.FromHours(1));
    private static readonly DatosDemo Demo = CargadorDiorama.CargarDemo(CargadorDiorama.CargarContrato());

    private static Cuenta UnaCuenta(EstadoApp app = EstadoApp.Abierta, bool limite = false, (EstadoSesion Estado, int Hace)[]? sesiones = null) => new()
    {
        Id = "c",
        Nombre = "Claude · Prueba",
        Plan = "Pro",
        App = AppDeCuenta.Claude,
        Sala = "estudio",
        Abrir = "Abrir Claude",
        EstadoApp = app,
        Limite = limite ? Ahora.AddHours(1) : null,
        Sesiones = [.. (sesiones ?? []).Select((s, i) => new Sesion { Id = $"s{i}", Titulo = "t", Estado = s.Estado, Desde = Ahora.AddMinutes(-s.Hace) })],
    };

    // Lo que da Panel.estadoIcono del boceto con cada escenario de demo.json, con la opción encendida y apagada.
    [Theory]
    [InlineData("normal", EstadoIcono.Espera, EstadoIcono.Espera)]
    [InlineData("limite", EstadoIcono.Espera, EstadoIcono.Espera)]
    [InlineData("cerrado", EstadoIcono.Reposo, EstadoIcono.Reposo)]
    [InlineData("errores", EstadoIcono.Trabajando, EstadoIcono.Trabajando)]
    public void Como_el_boceto_con_los_escenarios(string escenario, EstadoIcono conTerminado, EstadoIcono sinTerminado)
    {
        var instantanea = FuenteDemo.Convertir(Demo, escenario, new RelojFijo(Ahora));
        Assert.Equal(conTerminado, instantanea.EstadoDelIcono());
        Assert.Equal(sinTerminado, instantanea.EstadoDelIcono(terminado: false));
    }

    [Fact]
    public void La_prioridad()
    {
        var espera = UnaCuenta(sesiones: [(EstadoSesion.Espera, 2)]);
        var limite = UnaCuenta(limite: true);
        var trabajando = UnaCuenta(sesiones: [(EstadoSesion.Trabajando, 5)]);
        var terminado = UnaCuenta(sesiones: [(EstadoSesion.Terminado, 1)]);
        var libre = UnaCuenta(sesiones: [(EstadoSesion.Libre, 9)]);

        Assert.Equal(EstadoIcono.Espera, ReglasDeEstado.EstadoDelIcono([terminado, trabajando, limite, espera]));
        Assert.Equal(EstadoIcono.Limite, ReglasDeEstado.EstadoDelIcono([terminado, trabajando, limite]));
        Assert.Equal(EstadoIcono.Trabajando, ReglasDeEstado.EstadoDelIcono([terminado, libre, trabajando]));
        Assert.Equal(EstadoIcono.Terminado, ReglasDeEstado.EstadoDelIcono([libre, terminado]));
        Assert.Equal(EstadoIcono.Reposo, ReglasDeEstado.EstadoDelIcono([libre]));
        Assert.Equal(EstadoIcono.Reposo, ReglasDeEstado.EstadoDelIcono([]));
        Assert.Equal(EstadoIcono.Reposo, Instantanea.Vacia.EstadoDelIcono());
    }

    [Fact]
    public void Lo_de_una_app_cerrada()
    {
        // Las sesiones que trabajan en una app cerrada no cuentan; las que esperan, sí (como en el boceto).
        Assert.Equal(EstadoIcono.Reposo, ReglasDeEstado.EstadoDelIcono([UnaCuenta(EstadoApp.Cerrada, sesiones: [(EstadoSesion.Trabajando, 3)])]));
        Assert.Equal(EstadoIcono.Trabajando, ReglasDeEstado.EstadoDelIcono([UnaCuenta(EstadoApp.SegundoPlano, sesiones: [(EstadoSesion.Trabajando, 3)])]));
        Assert.Equal(EstadoIcono.Espera, ReglasDeEstado.EstadoDelIcono([UnaCuenta(EstadoApp.Cerrada, sesiones: [(EstadoSesion.Espera, 3)])]));
        Assert.Equal(EstadoIcono.Limite, ReglasDeEstado.EstadoDelIcono([UnaCuenta(EstadoApp.Cerrada, limite: true)]));
    }

    [Fact]
    public void Terminado_es_opcional_y_se_borra_al_abrir_el_panel()
    {
        var cuentas = new[] { UnaCuenta(sesiones: [(EstadoSesion.Terminado, 10), (EstadoSesion.Libre, 1)]) };
        Assert.Equal(EstadoIcono.Terminado, ReglasDeEstado.EstadoDelIcono(cuentas));
        Assert.Equal(EstadoIcono.Reposo, ReglasDeEstado.EstadoDelIcono(cuentas, terminado: false));
        // Terminó hace 10 min: si el panel se abrió hace 5, ya se vio; si se abrió hace 15, no.
        Assert.Equal(EstadoIcono.Reposo, ReglasDeEstado.EstadoDelIcono(cuentas, panelAbiertoEn: Ahora.AddMinutes(-5)));
        Assert.Equal(EstadoIcono.Terminado, ReglasDeEstado.EstadoDelIcono(cuentas, panelAbiertoEn: Ahora.AddMinutes(-15)));
    }
}

public class FuenteDemoTests
{
    // Viernes 4 de diciembre de 2026, a la hora del demo.
    private static readonly DateTimeOffset Ahora = new(2026, 12, 4, 12, 41, 0, TimeSpan.FromHours(1));
    private static readonly DatosDemo Demo = CargadorDiorama.CargarDemo(CargadorDiorama.CargarContrato());

    [Fact]
    public void Los_instantes_se_cuentan_desde_ahora()
    {
        var i = FuenteDemo.Convertir(Demo, "normal", new RelojFijo(Ahora));
        var trabajo1 = i.Buscar("trabajo1")!;
        Assert.Equal(Ahora.AddMinutes(-Demo.Escenario("normal")[0].Sesiones[0].Hace), trabajo1.Sesiones[0].Desde);
        Assert.Equal(Ahora + new TimeSpan(1, 40, 0), trabajo1.Uso[0].Reinicio); // «1 h 40 min»
        Assert.Equal(62, trabajo1.Uso[0].Porcentaje);
        Assert.Equal(EstadoApp.SegundoPlano, i.Buscar("personal")!.EstadoApp);
        Assert.True(i.Buscar("personal")!.Uso[0].SinEmpezar);
        Assert.Null(i.Buscar("personal")!.Uso[0].Reinicio);
        Assert.True(i.Buscar("google")!.Gemini);
        Assert.Null(i.Buscar("nadie"));

        var ids = i.Cuentas.SelectMany(c => c.Sesiones).Select(s => s.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(ids, id => Assert.StartsWith("normal.", id));
        Assert.Equal(Peticion.Permiso, i.Buscar("trabajo2")!.Sesiones.Single(s => s.Estado == EstadoSesion.Espera).Pide);
    }

    [Fact]
    public void Limite_y_errores()
    {
        var limite = FuenteDemo.Convertir(Demo, "limite", new RelojFijo(Ahora)).Buscar("trabajo1")!;
        Assert.True(limite.EnLimite);
        // «14:21» con el demo escrito a las 12:41: dentro de 1 h 40 min, igual que el reinicio de su ventana de 5 h.
        Assert.Equal(Ahora + new TimeSpan(1, 40, 0), limite.Limite);
        Assert.Equal(limite.Uso[0].Reinicio, limite.Limite);

        var errores = FuenteDemo.Convertir(Demo, "errores", new RelojFijo(Ahora));
        Assert.Equal([TipoErrorUso.NoDisponible, TipoErrorUso.Desactualizado, TipoErrorUso.SinSesion],
            errores.Cuentas.Where(c => c.Error is not null).Select(c => c.Error!.Tipo));
    }

    [Theory]
    [InlineData("1 h 40 min", "2026-12-04 14:21")]
    [InlineData("25 min", "2026-12-04 13:06")]
    [InlineData("14:21", "2026-12-04 14:21")]
    [InlineData("09:00", "2026-12-04 09:00")]
    [InlineData("jue 07:59", "2026-12-10 07:59")]
    [InlineData("lun 10:00", "2026-12-07 10:00")]
    [InlineData("vie 08:00", "2026-12-11 08:00")] // hoy es viernes: el siguiente
    [InlineData("mié 09:00", "2026-12-09 09:00")]
    [InlineData("mie 09:00", "2026-12-09 09:00")]
    [InlineData("sáb 23:59", "2026-12-05 23:59")]
    public void Plazos(string corto, string esperado)
    {
        var instante = PlazosDemo.Instante(corto, Ahora, RelojFijo.Zona);
        Assert.Equal(DateTime.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture), instante!.Value.DateTime);
        Assert.Equal(TimeSpan.FromHours(1), instante.Value.Offset);
    }

    [Theory]
    [InlineData("pronto")]
    [InlineData("1 h 75 min")]
    [InlineData("25:00")]
    [InlineData("xyz 10:00")]
    [InlineData("")]
    public void Plazos_que_no_valen(string corto) => Assert.Null(PlazosDemo.Instante(corto, Ahora, RelojFijo.Zona));

    [Fact]
    public void Los_textos_exactos_de_demo_json_cuadran_con_la_hora_del_demo()
    {
        // «hoy a las 14:21» va con «1 h 40 min» o «14:21»; «el jueves 10 de diciembre a las 07:59», con «jue 07:59».
        var hoy = new Regex(@"^hoy a las (\d{2}):(\d{2})$");
        var otroDia = new Regex(@"^el (\p{L}+) \d+ de \p{L}+ a las (\d{2}):(\d{2})$");
        string[] dias = ["domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado"];
        var plazos = Demo.Escenarios.Values.SelectMany(e => e)
            .SelectMany(c => c.Uso.Select(u => u.Reinicio).Append(c.Limite))
            .OfType<ReinicioDemo>().ToList();
        Assert.NotEmpty(plazos);
        foreach (var r in plazos)
        {
            var instante = PlazosDemo.Instante(r.Corto, Ahora, RelojFijo.Zona)!.Value;
            if (hoy.Match(r.Exacto) is { Success: true } h)
                Assert.Equal(new TimeOnly(int.Parse(h.Groups[1].Value), int.Parse(h.Groups[2].Value)),
                    PlazosDemo.HoraDelDemo.Add(instante - Ahora));
            else if (otroDia.Match(r.Exacto) is { Success: true } d)
            {
                Assert.Equal(dias[(int)instante.DayOfWeek], d.Groups[1].Value);
                Assert.Equal($"{d.Groups[2].Value}:{d.Groups[3].Value}", instante.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture));
            }
            else Assert.Fail($"Texto exacto que la prueba no conoce: «{r.Exacto}»");
        }
    }

    [Fact]
    public void Cambiar_de_escenario_publica_en_el_hilo_de_la_interfaz()
    {
        var hilo = new HiloDePrueba();
        var reloj = new RelojFijo(Ahora);
        using var fuente = new FuenteDemo(Demo, hilo, reloj);
        Assert.Equal("normal", fuente.Escenario);
        Assert.Equal(["normal", "limite", "cerrado"], fuente.Escenarios.Select(n => n.Id));
        Assert.Equal(EstadoIcono.Espera, fuente.Instantanea.EstadoDelIcono());
        var avisos = new List<Instantanea>();
        fuente.Cambio += (_, i) => avisos.Add(i);

        reloj.Ahora = Ahora.AddMinutes(30);
        fuente.CambiarEscenario("cerrado");
        Assert.Equal("cerrado", fuente.Escenario);
        Assert.Empty(avisos); // aún en la cola del hilo de la interfaz
        Assert.Equal(EstadoIcono.Espera, fuente.Instantanea.EstadoDelIcono());

        hilo.Ejecutar();
        var cerrado = Assert.Single(avisos);
        Assert.Same(cerrado, fuente.Instantanea);
        Assert.All(cerrado.Cuentas, c => Assert.Equal(EstadoApp.Cerrada, c.EstadoApp));

        fuente.CambiarEscenario("no-existe");
        hilo.Ejecutar();
        Assert.Equal("normal", fuente.Escenario);
        Assert.Equal(Ahora.AddMinutes(30 - 12), fuente.Instantanea.Buscar("trabajo1")!.Sesiones[0].Desde);
    }
}

public class FuenteDeEstadoTests
{
    private static Instantanea Con(string id) => new([new Cuenta
    {
        Id = id, Nombre = id, Plan = "Pro", App = AppDeCuenta.Claude, Sala = "estudio", Abrir = "Abrir", EstadoApp = EstadoApp.Abierta,
    }]);

    [Fact]
    public async Task Se_publica_desde_cualquier_hilo_y_se_avisa_en_el_de_la_interfaz()
    {
        var hilo = new HiloDePrueba();
        using var fuente = new FuenteFija(Instantanea.Vacia, hilo);
        var avisos = new List<(string Id, int Hilo)>();
        fuente.Cambio += (_, i) => avisos.Add((i.Cuentas[0].Id, Environment.CurrentManagedThreadId));

        await Task.Run(() =>
        {
            fuente.Cambiar(Con("a"));
            fuente.Cambiar(Con("b"));
        });
        Assert.Same(Instantanea.Vacia, fuente.Instantanea);
        Assert.Equal(2, hilo.Pendientes);

        hilo.Ejecutar();
        Assert.Equal([("a", Environment.CurrentManagedThreadId), ("b", Environment.CurrentManagedThreadId)], avisos);
        Assert.Equal("b", fuente.Instantanea.Cuentas[0].Id);
    }

    [Fact]
    public void Cerrada_no_publica()
    {
        var hilo = new HiloDePrueba();
        var fuente = new FuenteFija(Instantanea.Vacia, hilo);
        var avisos = 0;
        fuente.Cambio += (_, _) => avisos++;

        fuente.Cambiar(Con("a")); // encolada antes de cerrar: tampoco se aplica
        fuente.Dispose();
        fuente.Cambiar(Con("b"));
        hilo.Ejecutar();

        Assert.Equal(0, avisos);
        Assert.Same(Instantanea.Vacia, fuente.Instantanea);
        fuente.Dispose(); // dos veces no falla
    }

    [Fact]
    public void Las_sesiones_son_estados_de_hueco()
    {
        Assert.All(Enum.GetValues<EstadoSesion>(), e => Assert.True(e.ComoOcupante().EsDeHueco()));
        Assert.Equal("segundo", EstadoApp.SegundoPlano.ComoJson());
        Assert.Equal("login", TipoErrorUso.SinSesion.ComoJson());
        Assert.Equal("clawd", AppDeCuenta.Claude.Ocupante());
        Assert.Equal("arco", AppDeCuenta.Antigravity.Ocupante());
        var sinSesiones = Con("a").Cuentas[0];
        Assert.False(sinSesiones.Sesiones.IsDefault);
        Assert.Empty(sinSesiones.Sesiones);
        Assert.Empty(sinSesiones.Uso);
    }
}
