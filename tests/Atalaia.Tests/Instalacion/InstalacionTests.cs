using System.IO;
using System.Net.Http;
using Atalaia.Instalacion;
using Xunit;

namespace Atalaia.Tests.Instalacion;

public class ArranqueConWindowsTests
{
    private sealed class Entrada : IEntradaDeArranque
    {
        public int Escrituras { get; private set; }

        public bool Prohibida { get; init; }

        public string? Orden
        {
            get;
            set
            {
                if (Prohibida) throw new UnauthorizedAccessException();
                field = value;
                Escrituras++;
            }
        }

        public byte[]? Aprobacion { get; set; }

        public bool SinEfecto { get; init; }

        public void QuitarAprobacion() => Aprobacion = null;
    }

    private const string Exe = @"C:\Users\Ana Pérez\AppData\Local\Atalaia.App\current\Atalaia.exe";

    [Fact]
    public void Encender_ApuntaElExeEntreComillasConInicio()
    {
        var e = new Entrada();
        var a = new ArranqueConWindows(e, Exe);
        Assert.Equal(EstadoDelArranque.Apagado, a.Estado);
        Assert.Equal(EstadoDelArranque.Encendido, a.Aplicar(true));
        Assert.Equal($"\"{Exe}\" --inicio", e.Orden);
        a.Aplicar(true);
        Assert.Equal(1, e.Escrituras);
        Assert.Equal(EstadoDelArranque.Apagado, a.Aplicar(false));
        Assert.Null(e.Orden);
        a.Aplicar(false);
        Assert.Equal(2, e.Escrituras);
    }

    [Fact]
    public void Encender_CorrigeUnaRutaAntigua()
    {
        var e = new Entrada { Orden = @"""C:\otra\Atalaia.exe"" --inicio" };
        Assert.Equal(EstadoDelArranque.Encendido, new ArranqueConWindows(e, Exe).Aplicar(true));
        Assert.Equal($"\"{Exe}\" --inicio", e.Orden);
    }

    [Fact]
    public void ApagadoEnWindows_SeDiceYNoSeVuelveAEncender()
    {
        byte[] apagado = [3, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8];
        var e = new Entrada { Aprobacion = apagado };
        var a = new ArranqueConWindows(e, Exe);
        Assert.Equal(EstadoDelArranque.ApagadoEnWindows, a.Aplicar(true));
        Assert.Same(apagado, e.Aprobacion);
        a.Quitar();
        Assert.Null(e.Orden);
        Assert.Null(e.Aprobacion);
    }

    [Fact]
    public void Una_directiva_que_no_deja_arrancar_se_dice()
    {
        var prohibida = new Entrada { Prohibida = true };
        Assert.Equal(EstadoDelArranque.Bloqueado, new ArranqueConWindows(prohibida, Exe).Aplicar(true));
        Assert.Equal(EstadoDelArranque.Apagado, new ArranqueConWindows(prohibida, Exe).Aplicar(false));
        // La deja escribir, pero Windows no la mira.
        var sinEfecto = new Entrada { SinEfecto = true };
        Assert.Equal(EstadoDelArranque.Bloqueado, new ArranqueConWindows(sinEfecto, Exe).Aplicar(true));
        Assert.Null(sinEfecto.Orden);
    }

    [Theory]
    [InlineData(new byte[] { }, true)]
    [InlineData(new byte[] { 2, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 6, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 1, 0, 0, 0 }, false)]
    [InlineData(new byte[] { 3, 0, 0, 0 }, false)]
    [InlineData(new byte[] { 7, 0, 0, 0 }, false)]
    public void Aprobada_MiraSiElPrimerByteEsPar(byte[] valor, bool aprobada) => Assert.Equal(aprobada, ArranqueConWindows.Aprobada(valor));
}

public class ActualizadorTests
{
    private sealed class Fuente : IFuenteDeVersiones
    {
        public bool Instalada { get; init; } = true;
        public Func<Task<string?>> Buscar { get; set; } = () => Task.FromResult<string?>(null);
        public Func<Action<int>, Task> Descargar { get; set; } = _ => Task.CompletedTask;
        public int Busquedas { get; private set; }
        public int Preparadas { get; private set; }

        public Task<string?> BuscarAsync(CancellationToken cancelar) { Busquedas++; return Buscar(); }
        public Task DescargarAsync(Action<int> progreso, CancellationToken cancelar) => Descargar(progreso);
        public void AplicarAlSalir() => Preparadas++;
    }

    // Un reloj que solo apunta cuándo se ha pedido el próximo aviso.
    private sealed class Reloj : TimeProvider
    {
        public TimeSpan Proximo { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Proximo = dueTime;
            return new Aviso(this);
        }

        private sealed class Aviso(Reloj reloj) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) { reloj.Proximo = dueTime; return true; }
            public void Dispose() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private readonly Reloj _reloj = new();
    private int _salidas;

    private Actualizador Nuevo(Fuente f) => new(f, () => _salidas++, _reloj);

    [Fact]
    public async Task SinInstalar_NoSeActualiza()
    {
        var f = new Fuente { Instalada = false };
        using var a = Nuevo(f);
        Assert.Equal(FaseDeActualizacion.NoAplica, a.Situacion.Fase);
        Assert.Equal(Timeout.InfiniteTimeSpan, _reloj.Proximo);
        await a.BuscarAsync();
        Assert.Equal(0, f.Busquedas);
    }

    [Fact]
    public async Task AlDia_VuelveAMirarEnDoceHoras()
    {
        using var a = Nuevo(new Fuente());
        Assert.Equal(Actualizador.AlArrancar, _reloj.Proximo);
        var fases = new List<FaseDeActualizacion>();
        a.Cambio += (_, s) => fases.Add(s.Fase);
        await a.BuscarAsync();
        Assert.Equal([FaseDeActualizacion.Buscando, FaseDeActualizacion.AlDia], fases);
        Assert.Equal(Actualizador.Cada, _reloj.Proximo);
    }

    [Fact]
    public async Task ConUnaNueva_NoDescargaNadaHastaQueSePide()
    {
        var descargas = 0;
        var f = new Fuente { Buscar = () => Task.FromResult<string?>("1.0.1"), Descargar = p => { descargas++; p(40); p(140); return Task.CompletedTask; } };
        using var a = Nuevo(f);
        await a.BuscarAsync();
        Assert.Equal(new(FaseDeActualizacion.Nueva, "1.0.1"), a.Situacion);
        Assert.Equal((0, 0, 0), (descargas, f.Preparadas, _salidas));

        var progreso = new List<int>();
        a.Cambio += (_, s) => progreso.Add(s.Progreso);
        await a.ActualizarAsync();
        Assert.Equal([0, 40, 100], progreso);
        Assert.Equal((1, 1, 1), (descargas, f.Preparadas, _salidas));
    }

    [Fact]
    public async Task SiFallaLaBusqueda_PruebaEnUnaHoraYNoQuitaLaQueHabia()
    {
        var f = new Fuente { Buscar = () => throw new HttpRequestException("con detalles") };
        using var a = Nuevo(f);
        await a.BuscarAsync();
        Assert.Equal(new(FaseDeActualizacion.Fallo), a.Situacion);
        Assert.Equal(Actualizador.TrasUnFallo, _reloj.Proximo);

        f.Buscar = () => Task.FromResult<string?>("1.0.1");
        await a.BuscarAsync();
        f.Buscar = () => throw new HttpRequestException();
        await a.BuscarAsync();
        Assert.Equal(new(FaseDeActualizacion.Nueva, "1.0.1"), a.Situacion);
    }

    [Fact]
    public async Task SiFallaLaDescarga_NoSaleYSePuedeRepetir()
    {
        var f = new Fuente { Buscar = () => Task.FromResult<string?>("1.0.1"), Descargar = _ => throw new IOException() };
        using var a = Nuevo(f);
        await a.BuscarAsync();
        await a.ActualizarAsync();
        Assert.Equal(new(FaseDeActualizacion.Fallo, "1.0.1"), a.Situacion);
        Assert.Equal((0, 0), (f.Preparadas, _salidas));
        f.Descargar = _ => Task.CompletedTask;
        await a.ActualizarAsync();
        Assert.Equal((1, 1), (f.Preparadas, _salidas));
    }

    [Fact]
    public async Task MientrasBusca_NoBuscaOtraVez()
    {
        var espera = new TaskCompletionSource<string?>();
        var f = new Fuente { Buscar = () => espera.Task };
        using var a = Nuevo(f);
        var primera = a.BuscarAsync();
        await a.BuscarAsync();
        Assert.Equal(1, f.Busquedas);
        espera.SetResult(null);
        await primera;
        Assert.Equal(FaseDeActualizacion.AlDia, a.Situacion.Fase);
    }
}

public class DesinstalacionTests
{
    [Fact]
    public void UnPasoQueFalla_NoParaLosDemas()
    {
        var hechos = new List<string>();
        var fallos = Desinstalacion.Pasos(
            ("uno", () => hechos.Add("uno")),
            ("dos", () => throw new IOException("ocupado")),
            ("tres", () => hechos.Add("tres")));
        Assert.Equal(["uno", "tres"], hechos);
        Assert.Equal(["dos: IOException: ocupado"], fallos);
    }

    [Fact]
    public void BorrarCarpeta_BorraLoDeSoloLecturaYNoFallaSiNoExiste()
    {
        var raiz = Directory.CreateTempSubdirectory("Atalaia.Pruebas.Borrar ").FullName;
        var archivo = Path.Combine(Directory.CreateDirectory(Path.Combine(raiz, "dentro")).FullName, "fijo.txt");
        File.WriteAllText(archivo, "x");
        File.SetAttributes(archivo, FileAttributes.ReadOnly | FileAttributes.Hidden);
        Desinstalacion.BorrarCarpeta(raiz);
        Assert.False(Directory.Exists(raiz));
        Desinstalacion.BorrarCarpeta(raiz);
    }
}
