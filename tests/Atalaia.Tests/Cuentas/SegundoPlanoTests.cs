using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Atalaia.Cuentas;
using Atalaia.Tests.Ajustes;

namespace Atalaia.Tests.Cuentas;

public class ConfigDePerfilTests
{
    private static string Config(CarpetaTemporal c) => c.Archivo(ConfigDePerfil.Archivo);

    [Fact]
    public void Sin_archivo_o_sin_la_clave_es_que_si_y_roto_es_que_no_se_sabe()
    {
        using var c = new CarpetaTemporal();
        Assert.True(ConfigDePerfil.LeerSegundoPlano(c.Ruta));
        File.WriteAllText(Config(c), """{"preferences":{"otra":1}}""");
        Assert.True(ConfigDePerfil.LeerSegundoPlano(c.Ruta));
        File.WriteAllText(Config(c), """{"preferences":{"menuBarEnabled":false}}""");
        Assert.False(ConfigDePerfil.LeerSegundoPlano(c.Ruta));
        File.WriteAllText(Config(c), """{"preferences":""");
        Assert.Null(ConfigDePerfil.LeerSegundoPlano(c.Ruta));
    }

    [Fact]
    public void Escribe_solo_su_clave_y_conserva_lo_demas()
    {
        using var c = new CarpetaTemporal();
        // Con BOM, como podría dejarlo un editor: se lee igual y se escribe sin él.
        File.WriteAllBytes(Config(c), [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(
            """{"mcpServers":{"x":{"command":"npx"}},"preferences":{"menuBarEnabled":true,"sidebarMode":"chat"},"extra":[1,2]}""")]);

        Assert.Equal(EscrituraDeConfig.Escrito, ConfigDePerfil.EscribirSegundoPlano(c.Ruta, false));

        var bytes = File.ReadAllBytes(Config(c));
        Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        var json = JsonNode.Parse(bytes)!.AsObject();
        Assert.False(json["preferences"]!["menuBarEnabled"]!.GetValue<bool>());
        Assert.Equal("chat", json["preferences"]!["sidebarMode"]!.GetValue<string>());
        Assert.Equal("npx", json["mcpServers"]!["x"]!["command"]!.GetValue<string>());
        Assert.Equal(2, json["extra"]!.AsArray().Count);
        Assert.False(ConfigDePerfil.LeerSegundoPlano(c.Ruta));
        // Ya está: no se reescribe. Y no queda ningún temporal.
        Assert.Equal(EscrituraDeConfig.YaEstaba, ConfigDePerfil.EscribirSegundoPlano(c.Ruta, false));
        Assert.Equal([ConfigDePerfil.Archivo], Directory.GetFiles(c.Ruta).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("""{"preferences":""")]
    [InlineData("""{"preferences":[]}""")]
    [InlineData("""[1]""")]
    public void Lo_que_no_entiende_no_lo_toca(string texto)
    {
        using var c = new CarpetaTemporal();
        File.WriteAllText(Config(c), texto);
        Assert.Equal(EscrituraDeConfig.NoValido, ConfigDePerfil.EscribirSegundoPlano(c.Ruta, true));
        Assert.Equal(texto, File.ReadAllText(Config(c)));
    }

    [Fact]
    public void Sin_archivo_lo_crea()
    {
        using var c = new CarpetaTemporal();
        Assert.Equal(EscrituraDeConfig.Escrito, ConfigDePerfil.EscribirSegundoPlano(c.Ruta, false));
        Assert.False(ConfigDePerfil.LeerSegundoPlano(c.Ruta));
    }
}

public class CreadorDePerfilesTests
{
    [Theory]
    [InlineData("Trabajo 3", "trabajo-3")]
    [InlineData("  Cliente  Ñandú ", "cliente-nandu")]
    [InlineData("Señora_Pérez/2026", "senora-perez-2026")]
    [InlineData("CON", "con-1")]
    [InlineData("¡¡!!", null)]
    [InlineData("", null)]
    public void La_carpeta_sale_del_nombre(string nombre, string? carpeta) => Assert.Equal(carpeta, CreadorDePerfiles.CarpetaPara(nombre));

    [Fact]
    public void La_carpeta_no_pasa_de_32()
    {
        var carpeta = CreadorDePerfiles.CarpetaPara(new string('a', 40) + " b");
        Assert.NotNull(carpeta);
        Assert.InRange(carpeta.Length, 1, 32);
        Assert.False(carpeta.EndsWith('-'));
    }

    [Fact]
    public void Crea_el_perfil_con_segundo_plano_y_no_pisa_uno_que_exista()
    {
        using var c = new CarpetaTemporal();
        var rutas = new RutasDeClaude(c.Ruta);
        Directory.CreateDirectory(Path.Combine(rutas.PerfilesReales, "trabajo-3"));

        var carpeta = CreadorDePerfiles.Crear(rutas, "Trabajo 3");

        Assert.Equal("trabajo-3-2", carpeta);
        var creada = Path.Combine(rutas.PerfilesDelPaquete, carpeta!);
        Assert.True(ConfigDePerfil.LeerSegundoPlano(creada));
        Assert.True(File.Exists(Path.Combine(creada, ConfigDePerfil.Archivo)));
        Assert.Equal("trabajo-3-3", CreadorDePerfiles.Crear(rutas, "Trabajo 3"));
        Assert.Null(CreadorDePerfiles.Crear(rutas, "¡!"));
    }

    [Fact]
    public void Un_nombre_sin_letras_latinas_da_una_carpeta_numerada()
    {
        using var c = new CarpetaTemporal();
        var rutas = new RutasDeClaude(c.Ruta);
        Assert.Equal("cuenta-1", CreadorDePerfiles.Crear(rutas, "日本"));
        Assert.Equal("cuenta-2", CreadorDePerfiles.Crear(rutas, "Алиса"));
        Assert.Equal("cuenta-3", CreadorDePerfiles.Crear(rutas, "𠮷"));
        Assert.True(ConfigDePerfil.LeerSegundoPlano(Path.Combine(rutas.PerfilesDelPaquete, "cuenta-1")));
        Assert.Null(CreadorDePerfiles.Crear(rutas, "🙂"));
    }
}
