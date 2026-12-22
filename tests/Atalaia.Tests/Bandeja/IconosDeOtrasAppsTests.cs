using System.IO;
using Atalaia.Bandeja;
using Atalaia.Tests.Ajustes;

namespace Atalaia.Tests.Bandeja;

public class IconosDeOtrasAppsTests
{
    private const string Widget = @"C:\Users\x\AppData\Local\Atalaia\Atalaia.exe";
    private static readonly Guid GuidWidget = Guid.Parse("ABC7967D-88F9-51FE-9DCF-D5FD0ED945D4");

    private sealed class RegistroFalso(params EntradaDeIcono[] entradas) : IRegistroDeIconos
    {
        public Dictionary<string, EntradaDeIcono> Entradas { get; } = entradas.ToDictionary(e => e.Id);

        public IReadOnlyList<EntradaDeIcono> Leer() => [.. Entradas.Values];

        public bool Poner(string id, int? promovido)
        {
            if (!Entradas.TryGetValue(id, out var e)) return false;
            Entradas[id] = e with { Promovido = promovido };
            return true;
        }

        public int? De(string id) => Entradas[id].Promovido;
    }

    private static RegistroFalso Equipo() => new(
        new("1", @"C:\Program Files\WindowsApps\Claude_1.0.0.0_x64__pzs8sxrjxfjjc\app\claude.exe", null, null),
        new("2", @"C:\Program Files\WindowsApps\Claude_1.1.0.0_x64__pzs8sxrjxfjjc\app\claude.exe", null, 1),
        new("3", @"C:\Users\x\AppData\Local\Programs\antigravity\Antigravity.exe", null, null),
        new("4", @"C:\Users\x\AppData\Local\Google\Gemini\app-1.28.1\GeminiAppLauncher.exe", null, 1),
        new("5", null, GuidWidget, 1),
        new("6", @"C:\Program Files\Google\Drive File Stream\GoogleDriveFS.exe", null, 1));

    [Theory]
    [InlineData(@"C:\Program Files\WindowsApps\Claude_1.2.0.0_x64__pzs8sxrjxfjjc\app\claude.exe", DuenoDelIcono.Claude)]
    [InlineData(@"C:\Program Files\Claude\claude.exe", DuenoDelIcono.Otro)]
    [InlineData(@"D:\Apps\antigravity\Antigravity.exe", DuenoDelIcono.Antigravity)]
    [InlineData(@"D:\Apps\IDE de Google\Antigravity.exe", DuenoDelIcono.Antigravity)]
    // Las que no son una ruta completa: ni se confunden con el widget ni lanzan.
    [InlineData(@"{6D809377-6AF0-444B-8957-A3773F02200E}\App\app.exe", DuenoDelIcono.Otro)]
    [InlineData(@"{6D809377-6AF0-444B-8957-A3773F02200E}\WindowsApps\Claude_1.2.0.0_x64__pzs8sxrjxfjjc\app\claude.exe", DuenoDelIcono.Claude)]
    [InlineData("   ", DuenoDelIcono.Otro)]
    [InlineData("C:\\roto\0\\app.exe", DuenoDelIcono.Otro)]
    [InlineData(@"C:\a|b<c>\*?.exe", DuenoDelIcono.Otro)]
    [InlineData(@"C:\Users\x\AppData\Local\Google\Gemini\app-1.21.1\GeminiAppLauncher.exe", DuenoDelIcono.Gemini)]
    [InlineData(Widget, DuenoDelIcono.Widget)]
    [InlineData(@"C:\Windows\explorer.exe", DuenoDelIcono.Otro)]
    public void De_quien_es_cada_entrada(string ruta, DuenoDelIcono dueno) =>
        Assert.Equal(dueno, IconosDeOtrasApps.DeQuien(new("x", ruta, null, null), GuidDelIcono.Normalizar(Widget), GuidWidget));

    [Fact]
    public void Ocultar_y_volver_deja_cada_una_como_estaba_y_no_toca_las_demas()
    {
        using var c = new CarpetaTemporal();
        var registro = Equipo();
        using var iconos = new IconosDeOtrasApps(registro, c.Archivo("bandeja.json"), Widget, GuidWidget);

        iconos.Ocultar(true);
        Assert.Equal([0, 0, 0, 0], new[] { "1", "2", "3", "4" }.Select(registro.De).Cast<int>());
        Assert.Equal(1, registro.De("5"));
        Assert.Equal(1, registro.De("6"));
        Assert.True(File.Exists(c.Archivo("bandeja.json")));

        // Una versión nueva de Claude crea su entrada: al volver a aplicar, también va a la flecha.
        registro.Entradas["7"] = new("7", @"C:\Program Files\WindowsApps\Claude_1.3.0.0_x64__pzs8sxrjxfjjc\app\claude.exe", null, null);
        iconos.Aplicar();
        Assert.Equal(0, registro.De("7"));

        // El usuario saca Antigravity a mano: al apagar, esa se queda como él la dejó.
        registro.Poner("3", 1);
        iconos.Ocultar(false);
        Assert.Null(registro.De("1"));
        Assert.Equal(1, registro.De("2"));
        Assert.Equal(1, registro.De("3"));
        Assert.Equal(1, registro.De("4"));
        Assert.Null(registro.De("7"));
        Assert.False(File.Exists(c.Archivo("bandeja.json")));
    }

    [Fact]
    public void El_respaldo_sobrevive_a_un_reinicio()
    {
        using var c = new CarpetaTemporal();
        var registro = Equipo();
        using (var antes = new IconosDeOtrasApps(registro, c.Archivo("bandeja.json"), Widget, GuidWidget)) antes.Ocultar(true);
        registro.Entradas.Remove("4");   // Gemini desinstalado mientras tanto

        using var despues = new IconosDeOtrasApps(registro, c.Archivo("bandeja.json"), Widget, GuidWidget);
        despues.Ocultar(false);
        Assert.Null(registro.De("1"));
        Assert.Equal(1, registro.De("2"));
        Assert.False(File.Exists(c.Archivo("bandeja.json")));
    }

    [Fact]
    public void El_widget_a_la_vista()
    {
        using var c = new CarpetaTemporal();
        var registro = Equipo();
        registro.Poner("5", 0);
        using var iconos = new IconosDeOtrasApps(registro, c.Archivo("bandeja.json"), Widget, GuidWidget);
        Assert.False(iconos.WidgetALaVista());
        Assert.True(iconos.PonerWidgetALaVista());
        Assert.True(iconos.WidgetALaVista());
        Assert.Null(new IconosDeOtrasApps(new RegistroFalso(), c.Archivo("otro.json"), Widget, GuidWidget).WidgetALaVista());
    }
}
