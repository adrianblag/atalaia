using Atalaia.Ajustes;
using System.IO;
using Atalaia.Bandeja;
using Atalaia.Diorama;
using Atalaia.Estado;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using static Atalaia.Tests.Bandeja.DatosDePrueba;

namespace Atalaia.Tests.Bandeja;

public class GuidDelIconoTests
{
    [Fact]
    public void Es_un_uuid_v5_de_verdad()
    {
        // El ejemplo de la documentación de Python: uuid.uuid5(uuid.NAMESPACE_DNS, 'python.org').
        var dns = new Guid("6ba7b810-9dad-11d1-80b4-00c04fd430c8");
        Assert.Equal(new Guid("886313e1-3b8a-5372-9b90-0c9aee199e5d"), GuidDelIcono.UuidV5(dns, "python.org"));
    }

    [Fact]
    public void Es_estable_para_una_ruta()
    {
        // Si esto cambia, la app instalada pierde su entrada en la configuración de la bandeja: no se toca.
        var guid = GuidDelIcono.DeLaRuta(@"C:\Programas\Atalaia.App\current\Atalaia.exe");
        // Comprobado aparte con node (crypto, sha1): el mismo UUID v5.
        Assert.Equal(new Guid("dee28494-77d9-5f2c-aac3-26a696fdb07b"), guid);
        Assert.Equal('5', guid.ToString()[14]);
        Assert.Contains(guid.ToString()[19], "89ab");
        Assert.Equal(new Guid("6b7f3a1e-0c52-4d8e-9a4b-2f1d7c9e5a30"), GuidDelIcono.EspacioDeNombres);
    }

    [Fact]
    public void No_distingue_mayusculas_ni_formas_de_escribir_la_ruta()
    {
        var a = GuidDelIcono.DeLaRuta(@"C:\Programas\Atalaia.App\current\Atalaia.exe");
        Assert.Equal(a, GuidDelIcono.DeLaRuta(@"c:\PROGRAMAS\atalaia.APP\CURRENT\atalaia.EXE"));
        Assert.Equal(a, GuidDelIcono.DeLaRuta(@"C:\Programas\Atalaia.App\current\..\current\.\Atalaia.exe"));
        Assert.NotEqual(a, GuidDelIcono.DeLaRuta(@"C:\Programas\Atalaia.App\otra\Atalaia.exe"));
        Assert.Equal(GuidDelIcono.DeLaRuta(Path.Combine(Environment.CurrentDirectory, "x.exe")), GuidDelIcono.DeLaRuta("x.exe"));
    }

    [Fact]
    public void Una_ruta_corta_8_3_da_el_mismo_que_la_larga()
    {
        var carpeta = Directory.CreateTempSubdirectory("Atalaia.Pruebas.Carpeta con nombre largo ");
        try
        {
            var exe = Path.Combine(carpeta.FullName, "Un ejecutable con nombre largo.exe");
            File.WriteAllBytes(exe, []);
            Span<char> corta = stackalloc char[600];
            var largo = PInvoke.GetShortPathName(exe, corta);
            Assert.True(largo is > 0 and < 600);
            // Si el volumen no tiene nombres 8.3, la corta es la misma y la prueba no demuestra nada, pero sigue valiendo.
            Assert.Equal(GuidDelIcono.DeLaRuta(exe), GuidDelIcono.DeLaRuta(corta[..(int)largo].ToString()));
            Assert.Equal(GuidDelIcono.Normalizar(exe), GuidDelIcono.Normalizar(corta[..(int)largo].ToString()));
        }
        finally
        {
            carpeta.Delete(recursive: true);
        }
    }
}

public class TamanoDelIconoTests
{
    [Theory]
    [InlineData(96u, 16)]   // 100 %
    [InlineData(120u, 20)]  // 125 %
    [InlineData(144u, 24)]  // 150 %
    [InlineData(168u, 28)]  // 175 %
    [InlineData(192u, 32)]  // 200 %
    [InlineData(216u, 36)]  // 225 %
    [InlineData(240u, 40)]  // 250 %
    [InlineData(288u, 48)]  // 300 %
    public void El_lado_es_SM_CXSMICON_a_esos_ppp(uint ppp, int lado) => Assert.Equal(lado, TamanoDelIcono.Lado(ppp));

    [Theory]
    [InlineData(106u, 17)]  // 110 %
    [InlineData(125u, 21)]  // 130 %
    [InlineData(154u, 25)]  // 160 %
    [InlineData(182u, 30)]  // 190 %
    public void Con_escalas_personalizadas_sale_un_lado_intermedio(uint ppp, int lado) => Assert.Equal(lado, TamanoDelIcono.Lado(ppp));

    [Fact]
    public void Los_ppp_de_la_barra_se_leen()
    {
        var ppp = TamanoDelIcono.PppDeLaBarra();
        Assert.InRange(ppp, 96u, 480u);
        Assert.InRange(TamanoDelIcono.Lado(ppp), 16, 96);
    }
}

public class TextoDelIconoTests
{
    // Los de pagina/20-panel.js («tooltip») con demo.json, sacados con node (scratchpad\fase1\bandeja\tooltip-ref.js).
    [Theory]
    [InlineData("normal", true, "Atalaia\nTe espera: Trabajo 2\nTrabajando: Trabajo 1 y Google AI Pro\nTerminado: Trabajo 1")]
    [InlineData("normal", false, "Atalaia\nTe espera: Trabajo 2\nTrabajando: Trabajo 1 y Google AI Pro")]
    [InlineData("limite", true, "Atalaia\nTe espera: Trabajo 2\nEn el límite: Trabajo 1\nTrabajando: Trabajo 2 y Google AI Pro")]
    [InlineData("cerrado", true, "Atalaia · sin actividad")]
    [InlineData("errores", true, "Atalaia\nTrabajando: Trabajo 1")]
    public void Igual_que_el_boceto_en_cada_escenario(string escenario, bool terminado, string esperado)
    {
        var contrato = CargadorDiorama.CargarContrato();
        var demo = CargadorDiorama.CargarDemo(contrato);
        var instantanea = FuenteDemo.Convertir(demo, escenario, TimeProvider.System);
        Assert.Equal(esperado, TextoDelIcono.Componer(instantanea, terminado));
    }

    [Fact]
    public void Con_tres_cuentas_o_mas_y_N_mas()
    {
        var trabajando = (EstadoSesion.Trabajando, T0);
        var texto = TextoDelIcono.Componer(Con(Una("Claude · A", sesiones: trabajando), Una("Claude · B", sesiones: trabajando),
            Una("Claude · C", sesiones: trabajando), Una("Google AI Pro", sesiones: trabajando)));
        Assert.Equal("Atalaia\nTrabajando: A, B y 2 más", texto);
    }

    [Fact]
    public void Las_apps_cerradas_no_trabajan_pero_si_esperan()
    {
        var texto = TextoDelIcono.Componer(Con(
            Una("Claude · A", EstadoApp.Cerrada, sesiones: (EstadoSesion.Trabajando, T0)),
            Una("Claude · B", EstadoApp.Cerrada, sesiones: (EstadoSesion.Espera, T0))));
        Assert.Equal("Atalaia\nTe espera: B", texto);
    }

    [Fact]
    public void Terminado_sigue_la_regla_del_icono()
    {
        var instantanea = Con(Una("Claude · A", sesiones: (EstadoSesion.Terminado, T0)));
        Assert.Equal("Atalaia\nTerminado: A", TextoDelIcono.Componer(instantanea));
        Assert.Equal("Atalaia\nTerminado: A", TextoDelIcono.Componer(instantanea, panelAbiertoEn: T0.AddMinutes(-1)));
        // Abrir el panel después lo borra, como en el icono.
        Assert.Equal("Atalaia · sin actividad", TextoDelIcono.Componer(instantanea, panelAbiertoEn: T0.AddMinutes(1)));
        Assert.Equal("Atalaia · sin actividad", TextoDelIcono.Componer(instantanea, terminado: false));
        Assert.Equal(EstadoIcono.Reposo, instantanea.EstadoDelIcono(panelAbiertoEn: T0.AddMinutes(1)));
    }

    [Fact]
    public void Se_corta_a_127_con_puntos_suspensivos_sin_partir_un_emoji()
    {
        var largo = new string('x', 140);
        var texto = TextoDelIcono.Componer(Con(Una(largo, sesiones: (EstadoSesion.Espera, T0))));
        Assert.Equal(127, texto.Length);
        Assert.EndsWith("x…", texto);

        // «Atalaia\nTe espera: » son 25 caracteres: el emoji cae justo en el corte (los caracteres 125 y 126).
        var conEmoji = new string('y', 100) + "😀" + new string('z', 30);
        var cortado = TextoDelIcono.Componer(Con(Una(conEmoji, sesiones: (EstadoSesion.Espera, T0))));
        Assert.True(cortado.Length <= 127);
        Assert.False(char.IsHighSurrogate(cortado[^2]));
        Assert.EndsWith("…", cortado);
    }

    [Fact]
    public void El_nombre_corto_quita_Claude()
    {
        Assert.Equal("Trabajo 2", TextoDelIcono.Corto(Una("Claude · Trabajo 2")));
        Assert.Equal("Google AI Pro", TextoDelIcono.Corto(Una("Google AI Pro")));
    }
}

/// <summary>El atajo de Ajustes se registra tal cual: sus modificadores son los bits de <c>RegisterHotKey</c>.</summary>
public class BitsDelAtajoTests
{
    [Fact]
    public void Los_modificadores_son_los_de_RegisterHotKey()
    {
        Assert.Equal((int)HOT_KEY_MODIFIERS.MOD_ALT, (int)ModificadoresAtajo.Alt);
        Assert.Equal((int)HOT_KEY_MODIFIERS.MOD_CONTROL, (int)ModificadoresAtajo.Ctrl);
        Assert.Equal((int)HOT_KEY_MODIFIERS.MOD_SHIFT, (int)ModificadoresAtajo.Shift);
        Assert.Equal((int)HOT_KEY_MODIFIERS.MOD_WIN, (int)ModificadoresAtajo.Win);
        // MOD_NOREPEAT lo pone la bandeja al registrar: un atajo guardado con él no vale.
        Assert.False(new Atajo((ModificadoresAtajo)0x4000 | ModificadoresAtajo.Ctrl, 'I').EsValido);
    }
}

public class SesionAlArrancarTests
{
    [Fact]
    public void Lee_bloqueo_y_desconexion_como_los_avisos_que_habrian_llegado()
    {
        const int Bloqueada = 0, Desbloqueada = 1, Desconocida = -1;
        Assert.Empty(VentanaDeMensajes.SesionDe(Windows.Win32.System.RemoteDesktop.WTS_CONNECTSTATE_CLASS.WTSActive, Desbloqueada));
        Assert.Empty(VentanaDeMensajes.SesionDe(Windows.Win32.System.RemoteDesktop.WTS_CONNECTSTATE_CLASS.WTSActive, Desconocida));
        Assert.Equal([CambioDeSesion.Bloqueada],
            VentanaDeMensajes.SesionDe(Windows.Win32.System.RemoteDesktop.WTS_CONNECTSTATE_CLASS.WTSActive, Bloqueada));
        Assert.Equal([CambioDeSesion.Bloqueada, CambioDeSesion.Desconectada],
            VentanaDeMensajes.SesionDe(Windows.Win32.System.RemoteDesktop.WTS_CONNECTSTATE_CLASS.WTSDisconnected, Bloqueada));
    }
}
