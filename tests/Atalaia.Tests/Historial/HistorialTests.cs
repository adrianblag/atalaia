using System.Collections.Immutable;
using System.IO;
using Atalaia.Estado;
using Atalaia.Historial;

namespace Atalaia.Tests.Historial;

/// <summary>El historial de uso (14 días) y la bitácora (30): qué se apunta, qué caduca y qué sobrevive a reabrir la app.</summary>
public sealed class HistorialTests : IDisposable
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "atalaia-historial-" + Guid.NewGuid().ToString("N"));
    private readonly Reloj _reloj = new();
    private AlmacenDeHistorial _almacen;

    public HistorialTests() => _almacen = new AlmacenDeHistorial(_carpeta, _reloj) { EsperaAlCerrar = TimeSpan.FromSeconds(30) };

    public void Dispose()
    {
        _almacen.Dispose();
        if (Directory.Exists(_carpeta)) Directory.Delete(_carpeta, recursive: true);
    }

    private sealed class Reloj : TimeProvider
    {
        public DateTimeOffset Ahora { get; set; } = Inicio;

        public override DateTimeOffset GetUtcNow() => Ahora;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private void Pasan(double minutos) => _reloj.Ahora += TimeSpan.FromMinutes(minutos);

    private void Reabrir()
    {
        _almacen.Dispose();
        _almacen = new AlmacenDeHistorial(_carpeta, _reloj) { EsperaAlCerrar = TimeSpan.FromSeconds(30) };
    }

    private Sesion Sesion(EstadoSesion estado, string id = "s1", double hace = 0) => new()
    {
        Id = id, Titulo = "Sesión " + id, Estado = estado, Desde = _reloj.Ahora - TimeSpan.FromMinutes(hace), Empezo = Inicio - TimeSpan.FromHours(1),
        Pide = estado == EstadoSesion.Espera ? Peticion.Permiso : null,
    };

    private void Mirar(int? corta = null, DateTimeOffset? reinicio = null, EstadoApp app = EstadoApp.Abierta, DateTimeOffset? limite = null, bool viejo = false, params Sesion[] sesiones) =>
        _almacen.Mirar(new Instantanea([new Cuenta
        {
            Id = "c", Nombre = "Claude · C", Plan = "", App = AppDeCuenta.Claude, Sala = "estudio", Abrir = "", EstadoApp = app, Limite = limite,
            Sesiones = [.. sesiones],
            Uso = corta is null ? [] : [new VentanaDeUso { Etiqueta = "5 h", Duracion = DuracionDeVentana.CincoHoras, Porcentaje = corta, Reinicio = reinicio }],
            Error = viejo ? new ErrorDeUso(TipoErrorUso.Desactualizado, "", "") : null,
        }]));

    private string Tipos => string.Join(' ', _almacen.Bitacora.Select(a => a.Tipo));

    [Fact]
    public void Apunta_la_vida_de_una_sesion()
    {
        Mirar(sesiones: Sesion(EstadoSesion.Trabajando));
        Pasan(20);
        Mirar(sesiones: Sesion(EstadoSesion.Espera));
        Pasan(1);
        Mirar(sesiones: Sesion(EstadoSesion.Trabajando));
        Pasan(1);
        Mirar(sesiones: Sesion(EstadoSesion.Terminado));
        Pasan(1);
        Mirar(sesiones: Sesion(EstadoSesion.Libre));   // la has visto: no es una novedad
        Assert.Equal("Empieza Espera Respondida Terminada", Tipos);
        var empieza = _almacen.Bitacora[0];
        Assert.Equal((Inicio - TimeSpan.FromHours(1), "c", "Sesión s1"), (empieza.Instante, empieza.Cuenta, empieza.Titulo));
        Assert.Equal(Peticion.Permiso, _almacen.Bitacora[1].Pide);
    }

    [Fact]
    public void Al_reabrir_no_repite_lo_que_ya_constaba()
    {
        var espera = Sesion(EstadoSesion.Espera);
        Mirar(limite: Inicio + TimeSpan.FromHours(2), sesiones: espera);
        Assert.Equal("Empieza Espera Limite", Tipos);
        Reabrir();
        Assert.Equal("Empieza Espera Limite", Tipos);
        Pasan(30);
        Mirar(limite: Inicio + TimeSpan.FromHours(2), sesiones: espera);
        Assert.Equal("Empieza Espera Limite", Tipos);
    }

    [Fact]
    public void Lo_mismo_en_pocos_minutos_queda_una_vez()
    {
        Mirar(sesiones: Sesion(EstadoSesion.Trabajando));
        for (var i = 0; i < 6; i++)
        {
            Pasan(1);
            Mirar(sesiones: Sesion(EstadoSesion.Espera));
            Pasan(1);
            Mirar(sesiones: Sesion(EstadoSesion.Trabajando));
        }
        Assert.Equal("Empieza Espera Respondida", Tipos);
        Pasan(30);
        Mirar(sesiones: Sesion(EstadoSesion.Espera));
        Assert.Equal("Empieza Espera Respondida Espera", Tipos);
        Reabrir();
        Assert.Equal("Empieza Espera Respondida Espera", Tipos);
    }

    [Fact]
    public void Apunta_los_topes_y_los_reinicios_del_uso()
    {
        var fin = Inicio + TimeSpan.FromHours(1);
        Mirar(74, fin);
        Pasan(5);
        Mirar(76, fin);
        Pasan(5);
        Mirar(75, fin);   // una corrección a la baja del servicio no es un reinicio
        Pasan(5);
        Mirar(93, fin);
        Reabrir();
        _reloj.Ahora = fin + TimeSpan.FromMinutes(12);
        Mirar(2, fin + TimeSpan.FromHours(5));
        Assert.Equal("Uso Uso Reinicio", Tipos);
        Assert.Equal([75, 90, null], _almacen.Bitacora.Select(a => a.Porcentaje));
        Assert.Equal(fin, _almacen.Bitacora[2].Instante);
        Assert.All(_almacen.Bitacora, a => Assert.Equal(SerieDeUso.Corta, a.Ventana));
    }

    [Fact]
    public void Apunta_cuando_la_app_deja_de_estar_a_la_vista()
    {
        Mirar();
        Mirar(app: EstadoApp.SegundoPlano);
        Mirar(app: EstadoApp.Abierta);
        Mirar(app: EstadoApp.Cerrada);
        Assert.Equal("SegundoPlano Cerrada", Tipos);
    }

    [Fact]
    public void Al_arrancar_lo_que_estaba_en_segundo_plano_no_es_noticia()
    {
        // Hasta el primer sondeo, todas las cuentas figuran cerradas
        Mirar(app: EstadoApp.Cerrada);
        Mirar(app: EstadoApp.SegundoPlano);
        Mirar(app: EstadoApp.Cerrada);
        Assert.Equal("Cerrada", Tipos);
    }

    [Fact]
    public async Task La_bitacora_caduca_a_los_30_dias_y_el_archivo_se_rehace()
    {
        Mirar(sesiones: Sesion(EstadoSesion.Trabajando));
        Pasan(60 * 24 * 20);
        Mirar(sesiones: Sesion(EstadoSesion.Terminado));
        Reabrir();
        Assert.Equal("Empieza Terminada", Tipos);
        Pasan(60 * 24 * 15);
        Reabrir();
        Assert.Equal("Terminada", Tipos);
        await _almacen.VaciarAsync();
        Assert.Single(File.ReadAllLines(Path.Combine(_carpeta, "bitacora.jsonl")));
    }

    [Fact]
    public async Task Un_archivo_roto_no_impide_leer_lo_demas()
    {
        Mirar(50, sesiones: Sesion(EstadoSesion.Trabajando));
        _almacen.Dispose();
        await File.AppendAllTextAsync(Path.Combine(_carpeta, "bitacora.jsonl"), "{\"t\":17,\"c\":\"c\"\n\0\0\0\n{\"t\":1,\"c\":\"c\",\"e\":\"algo nuevo\"}\n[]\n");
        await File.WriteAllTextAsync(Path.Combine(_carpeta, "uso.json"), "{\"cuentas\":");
        _almacen = new AlmacenDeHistorial(_carpeta, _reloj) { EsperaAlCerrar = TimeSpan.FromSeconds(30) };
        Assert.Equal("Empieza", Tipos);
        Assert.All(_almacen.UltimoDia("c", SerieDeUso.Corta), v => Assert.Null(v));
    }

    [Fact]
    public void La_curva_del_dia_deja_en_blanco_lo_que_no_se_sabe()
    {
        Mirar(10);
        Pasan(30);
        Mirar(20);
        Pasan(60);
        Mirar(99, viejo: true);   // un dato viejo no se apunta a la hora de ahora
        Mirar(40);
        Reabrir();
        var dia = _almacen.UltimoDia("c", SerieDeUso.Corta);
        Assert.Equal(49, dia.Length);
        Assert.Equal([null, 10, 20, null, 40], dia[^5..]);
    }

    [Fact]
    public void El_uso_guarda_14_dias()
    {
        for (var d = 0; d < 40; d++)
        {
            Mirar(d);
            Pasan(60 * 24);
        }
        Pasan(-60 * 24);
        Reabrir();
        Assert.Equal(Enumerable.Range(26, 14).Select(v => (int?)v), _almacen.UltimosDias("c", SerieDeUso.Corta));
        var guardados = File.ReadAllText(Path.Combine(_carpeta, "uso.json"));
        Assert.True(guardados.Count(c => c == ',') < CurvaDeUso.Maximo + 10, "guarda más de 15 días");
        Pasan(60 * 24 * 16);
        Reabrir();
        Assert.All(_almacen.UltimosDias("c", SerieDeUso.Corta), v => Assert.Null(v));
    }

    [Fact]
    public void Si_el_reloj_se_atrasa_no_falla()
    {
        Mirar(10);
        Pasan(-60 * 24 * 3);
        Mirar(20);
        Pasan(60 * 24 * 400);
        Mirar(30);
        Assert.Equal(30, _almacen.UltimoDia("c", SerieDeUso.Corta)[^1]);
    }

    [Fact]
    public void Sin_carpeta_no_escribe_nada()
    {
        using var suelto = new AlmacenDeHistorial(null, _reloj);
        HistorialDeDemo.Sembrar(suelto, _reloj);
        Assert.Equal(19, suelto.Bitacora.Count);
        Assert.Equal(62, suelto.UltimoDia("trabajo1", SerieDeUso.Corta)[^1]);
        Assert.Equal((12, 34), (suelto.UltimosDias("trabajo1", SerieDeUso.Semana)[0], suelto.UltimosDias("trabajo1", SerieDeUso.Semana)[^1]));
        Assert.False(Directory.Exists(_carpeta));
    }
}
