using Atalaia.Abrir;

namespace Atalaia.Tests.Abrir;

public class VentanaDeTerminalTests
{
    [Fact]
    public void El_linaje_se_acaba_en_el_Explorador_y_en_un_padre_mas_joven_que_el_hijo()
    {
        var procesos = new Dictionary<int, VentanaDeTerminal.Antepasado>
        {
            [100] = new(90, 50, "claude.exe"),
            [90] = new(80, 40, "pwsh.exe"),
            [80] = new(70, 30, "WindowsTerminal.exe"),
            [70] = new(60, 20, "Explorer.EXE"),
            [60] = new(0, 10, "userinit.exe"),
            [200] = new(210, 50, "claude.exe"),
            // El PID del padre lo tiene ahora otro que arrancó después.
            [210] = new(70, 60, "notepad.exe"),
        };
        VentanaDeTerminal.Antepasado? Leer(int pid) => procesos.TryGetValue(pid, out var p) ? p : null;
        Assert.Equal([100, 90, 80], VentanaDeTerminal.Linaje(100, Leer));
        Assert.Equal([200], VentanaDeTerminal.Linaje(200, Leer));
        Assert.Empty(VentanaDeTerminal.Linaje(300, Leer));
    }
}

public class AbridorDeAppsTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    [InlineData(@"C:\Users\u\AppData\Local\ClaudeProfiles\trabajo2", @"--user-data-dir=""C:\Users\u\AppData\Local\ClaudeProfiles\trabajo2""")]
    // Sin la barra final: «\"» escaparía la comilla y el perfil sería otro.
    [InlineData(@"C:\Perfiles\con espacio\\", @"--user-data-dir=""C:\Perfiles\con espacio""")]
    public void Los_argumentos_de_cada_perfil(string? carpeta, string esperado) => Assert.Equal(esperado, AbridorDeApps.ArgumentosDeClaude(carpeta));

    [Fact]
    public void Lo_que_Electron_lee_es_la_misma_ruta()
    {
        var ruta = @"C:\Perfiles\con espacio";
        var args = Atalaia.Procesos.LineaDeOrdenes.Partir("claude.exe " + AbridorDeApps.ArgumentosDeClaude(ruta + @"\"));
        Assert.Equal(ruta, Atalaia.Procesos.LineaDeOrdenes.Interruptor(args, "user-data-dir"));
    }

    [Theory]
    [InlineData("claude://code/new?q=Hola%20%C3%B1&folder=C%3A%5CUsers%5Cana", true)]
    [InlineData("claude://code/new?q=a b", false)]
    [InlineData("claude://code/new?q=a\" --user-data-dir=\"C:/otra", false)]
    [InlineData("claude://code/new?q=a\\", false)]
    [InlineData("claude://code/continue?session=local_1", false)]
    [InlineData("https://claude.ai/code/new?q=a", false)]
    public async Task Solo_se_abre_un_enlace_de_sesion_nueva_y_codificado(string enlace, bool vale)
    {
        Assert.Equal(vale, AbridorDeApps.EsEnlaceDeCode(enlace));
        var abridor = new AbridorDeApps(_ => null, @"C:\no\claude-desktop.exe", gemini: null!);
        if (vale) Assert.False((await abridor.AbrirEnlaceDeCodeAsync("claude:otra", enlace)).Hecho);
        else await Assert.ThrowsAsync<ArgumentException>(() => abridor.AbrirEnlaceDeCodeAsync("claude:otra", enlace));
    }

    [Fact]
    public async Task Una_cuenta_que_no_existe_no_abre_nada()
    {
        var abridor = new AbridorDeApps(_ => null, @"C:\no\claude-desktop.exe", () => @"C:\no\Gemini.exe");
        var avisos = 0;
        abridor.Abierta += (_, _) => avisos++;
        Assert.False((await abridor.AbrirCuentaAsync("claude:otra")).Hecho);
        Assert.False((await abridor.AbrirGeminiAsync()).Hecho);
        Assert.Equal(0, avisos);
    }
}
