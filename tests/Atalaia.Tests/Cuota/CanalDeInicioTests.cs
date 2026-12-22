using Atalaia.Cuota;

namespace Atalaia.Tests.Cuota;

/// <summary>Lo que se habla con Claude Code mientras se espera al navegador. El enlace de aquí es inventado.</summary>
public sealed class CanalDeInicioTests
{
    private const string Enlace = "https://claude.ai/oauth/authorize?code=true&state=ejemplo";

    [Fact]
    public void El_enlace_solo_vale_entero_aunque_llegue_a_trozos()
    {
        var c = new CanalDeInicio();
        c.AlEscribir("Opening browser to sign in…\nIf the browser didn't open, visit: https://claude.ai/oauth/auth");
        Assert.Null(c.Enlace);
        c.AlEscribir("orize?code=true&state=ejemplo");
        Assert.Null(c.Enlace);
        c.AlEscribir("\n\nPaste code here if prompted > ");
        Assert.Equal(Enlace, c.Enlace);
    }

    [Theory]
    [InlineData("https://claude.com/cai/oauth/authorize?x=1", true)]
    [InlineData("https://platform.claude.com/oauth/authorize?x=1", true)]
    [InlineData("https://claude.ai.example.com/oauth?x=1", false)]
    [InlineData("https://example.com/?u=claude.ai", false)]
    [InlineData("http://claude.ai/oauth", false)]
    public void Solo_vale_un_enlace_de_Claude(string enlace, bool vale)
    {
        var c = new CanalDeInicio();
        c.AlEscribir("visit: " + enlace + "\n");
        Assert.Equal(vale ? enlace : null, c.Enlace);
    }

    [Fact]
    public void Los_colores_de_la_terminal_no_se_quedan_en_el_enlace()
    {
        var c = new CanalDeInicio();
        c.AlEscribir("\u001b[36m" + Enlace + "\u001b[39m\n");
        Assert.Equal(Enlace, c.Enlace);
    }

    [Theory]
    [InlineData("  abc#def  ", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("abc def", false)]
    [InlineData("abc\ndef", false)]
    public void Un_codigo_es_una_sola_palabra(string codigo, bool vale)
    {
        var c = new CanalDeInicio();
        Assert.Equal(vale, c.Enviar(codigo));
        Assert.Equal(vale, c.Entrada.TryRead(out var llega) && llega == codigo.Trim());
    }

    [Fact]
    public void Al_entrar_se_cierra_la_entrada_y_al_acabar_no_queda_nada()
    {
        var c = new CanalDeInicio();
        c.AlEscribir(Enlace + "\n");
        c.AlEscribir("Login successful.\n");
        Assert.False(c.Enviar("tarde"));
        Assert.True(c.Entrada.Completion.IsCompleted);
        c.Acabar();
        Assert.Null(c.Enlace);
    }
}
