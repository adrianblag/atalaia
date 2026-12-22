using System.Collections.Immutable;
using System.IO;
using Atalaia.Informe;
using Atalaia.Tests.Idioma;

namespace Atalaia.Tests.Informe;

/// <summary>
/// Informes de verdad en una carpeta temporal, y el correo, el portapapeles y el Explorador de mentira: apunta lo que se pide y
/// no abre ni copia nada.
/// </summary>
internal sealed class InformeDePrueba : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("am-envio-").FullName;

    public InformeDePrueba(bool conCarpeta = true)
    {
        File.WriteAllText(Path.Combine(_raiz, "ocupada"), "");
        Preparador = new PreparadorDeInformes(new EntradasDelInforme
        {
            Foto = () => new FotoParaElInforme(), CarpetaDeDatos = Path.Combine(_raiz, "datos"), Raices = [Path.Combine(_raiz, conCarpeta ? "Atalaia" : "ocupada")],
            Personales = _ => DepuradorTests.Ana, Equipo = _ => PreparadorDeInformesTests.Equipo,
        });
        Salidas = new SalidasDelInforme
        {
            HayCorreo = () => HayCorreo,
            AbrirEnlace = enlace =>
            {
                Assert.True(Envio.EsSuyo(enlace), enlace);
                Enlaces.Add(enlace);
                return SeAbre(enlace);
            },
            AbrirCarpeta = c =>
            {
                Hecho.Add("carpeta");
                return true;
            },
            PonerArchivo = a => Poner(Path.GetFileName(a)),
            PonerTexto = t => Poner(t),
            Pausa = TimeSpan.Zero,
        };
    }

    public PreparadorDeInformes Preparador { get; }

    /// <summary>La del último informe.</summary>
    public string Carpeta => Directory.GetDirectories(Path.Combine(_raiz, "Atalaia")).Order(StringComparer.Ordinal).Last();

    public SalidasDelInforme Salidas { get; }

    public bool HayCorreo { get; set; } = true;

    public Func<string, bool> SeAbre { get; set; } = _ => true;

    /// <summary>Las veces que el portapapeles está cogido antes de dejarse.</summary>
    public int Ocupado { get; set; }

    public List<string> Hecho { get; } = [];

    public List<string> Enlaces { get; } = [];

    private bool Poner(string que)
    {
        if (Ocupado-- > 0) return false;
        Hecho.Add("copiar " + que);
        return true;
    }

    public void Dispose() => Directory.Delete(_raiz, recursive: true);
}

[Collection(CambiaElIdioma.Nombre)]
public sealed class EnvioDelInformeTests : IDisposable
{
    private readonly InformeDePrueba _p = new();

    public void Dispose() => _p.Dispose();

    [Theory]
    [InlineData(ViaDeEnvio.Correo, "mailto:")]
    [InlineData(ViaDeEnvio.Gmail, "https://mail.google.com/")]
    [InlineData(ViaDeEnvio.Outlook, "https://outlook.live.com/")]
    [InlineData(ViaDeEnvio.OutlookDeEmpresa, "https://outlook.office.com/")]
    public async Task Copia_el_zip_y_abre_el_borrador(ViaDeEnvio via, string principio)
    {
        var informe = await _p.Preparador.PrepararAsync("No se abre");
        Assert.Equal(FinDeEnvio.Copiado, await _p.Salidas.EnviarAsync(informe, null, via));
        Assert.Equal(["copiar atalaia-informe.zip"], _p.Hecho);
        Assert.StartsWith(principio, Assert.Single(_p.Enlaces));
        Assert.Contains("Ctrl", _p.Enlaces[0]);
    }

    [Fact]
    public async Task Una_incidencia_no_toca_el_portapapeles()
    {
        var informe = await _p.Preparador.PrepararAsync("No se abre");
        Assert.Equal(FinDeEnvio.EnGitHub, await _p.Salidas.EnviarAsync(informe, null, ViaDeEnvio.GitHub));
        Assert.Empty(_p.Hecho);
        Assert.StartsWith("https://github.com/", Assert.Single(_p.Enlaces));
    }

    [Theory]
    [InlineData(2, FinDeEnvio.Copiado)]
    [InlineData(3, FinDeEnvio.SinCopiar)]
    public async Task Con_el_portapapeles_ocupado_insiste_y_si_no_lo_dice(int ocupado, FinDeEnvio fin)
    {
        _p.Ocupado = ocupado;
        var informe = await _p.Preparador.PrepararAsync(null);
        Assert.Equal(fin, await _p.Salidas.EnviarAsync(informe, null, ViaDeEnvio.Gmail));
        // El correo no pide pegar lo que no se ha copiado.
        Assert.Equal(fin == FinDeEnvio.Copiado, Assert.Single(_p.Enlaces).Contains("Ctrl", StringComparison.Ordinal));
        Assert.Equal(fin == FinDeEnvio.SinCopiar, SalidasDelInforme.Dice(fin).Contains("atalaia-informe.zip", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sin_programa_de_correo_no_abre_nada()
    {
        _p.HayCorreo = false;
        var informe = await _p.Preparador.PrepararAsync(null);
        Assert.Equal(FinDeEnvio.SinCorreo, await _p.Salidas.EnviarAsync(informe, null, ViaDeEnvio.Correo));
        Assert.Empty(_p.Hecho);
        Assert.Empty(_p.Enlaces);
    }

    [Fact]
    public async Task Si_la_direccion_es_demasiado_larga_prueba_con_una_corta()
    {
        _p.SeAbre = e => e.Length <= 2048;
        var informe = await _p.Preparador.PrepararAsync(new string('ñ', 400) + " " + new string('a', 3000));
        Assert.Equal(FinDeEnvio.Copiado, await _p.Salidas.EnviarAsync(informe, null, ViaDeEnvio.Gmail));
        Assert.Equal(2, _p.Enlaces.Count);
        _p.SeAbre = _ => false;
        Assert.Equal(FinDeEnvio.NoSeAbre, await _p.Salidas.EnviarAsync(informe, null, ViaDeEnvio.Gmail));
    }

    [Fact]
    public async Task Sin_carpeta_se_envia_sin_archivo()
    {
        using var p = new InformeDePrueba(conCarpeta: false);
        var informe = await p.Preparador.PrepararAsync(null);
        Assert.Equal(FinDeEnvio.SinZip, await p.Salidas.EnviarAsync(informe, null, ViaDeEnvio.Gmail));
        Assert.Empty(p.Hecho);
        Assert.Single(p.Enlaces);
    }

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("https://mail.google.com.example.com/mail/?view=cm")]
    [InlineData("http://mail.google.com/mail/?view=cm")]
    [InlineData("mailto:ana@example.com?subject=x")]
    [InlineData("file:///C:/Windows/notepad.exe")]
    [InlineData("claude://code/new?q=x")]
    public void Solo_abre_lo_que_hace_Envio(string enlace)
    {
        Assert.False(Envio.EsSuyo(enlace));
        Assert.False(SalidasDelInforme.DeWindows.AbrirEnlace(enlace));
    }

    // ───── El cuadro de cuando no puede seguir abierta ─────

    private readonly List<(string Titulo, string Texto, ImmutableArray<string> Botones)> _preguntas = [];

    private CuadroDeFallo Cuadro(params string[] respuestas) => new(_p.Preparador, _p.Salidas, (titulo, texto, botones) =>
    {
        _preguntas.Add((titulo, texto, botones));
        return botones.IndexOf(respuestas[_preguntas.Count - 1]);
    });

    [Fact]
    public async Task Al_cerrar_el_cuadro_no_se_prepara_nada()
    {
        await Cuadro("Cerrar").MostrarAsync(ViaDeEnvio.Correo);
        Assert.Equal("Atalaia no puede seguir abierta", Assert.Single(_preguntas).Titulo);
        Assert.Empty(_p.Hecho);
        Assert.Empty(_p.Enlaces);
    }

    [Fact]
    public async Task El_cuadro_envia_por_la_ultima_via_y_ofrece_las_otras_y_la_carpeta()
    {
        _p.HayCorreo = false;
        await Cuadro("Enviar el informe", "Gmail", "Abrir la carpeta", "Cerrar").MostrarAsync(ViaDeEnvio.Correo);
        Assert.Equal(["Gmail", "Outlook", "Abrir la carpeta", "Cerrar"], _preguntas[1].Botones.AsEnumerable());
        Assert.Contains("no tiene programa de correo", _preguntas[1].Texto);
        Assert.Equal(["App de correo", "Outlook", "Abrir la carpeta", "Cerrar"], _preguntas[2].Botones.AsEnumerable());
        Assert.Contains("Ctrl+V", _preguntas[2].Texto);
        Assert.Equal(["copiar atalaia-informe.zip", "carpeta"], _p.Hecho);
        Assert.StartsWith("https://mail.google.com/", Assert.Single(_p.Enlaces));
    }

    // ───── Los avisos del registro ─────

    [Fact]
    public void Los_avisos_iguales_van_en_uno_con_la_ultima_hora()
    {
        string[] registro =
        [
            .. Enumerable.Range(10, 9).Select(m => $"2026-12-22 18:{m}:00.000 AVISO [Uso] cuenta: sin respuesta en 15 s"),
            "2026-12-22 18:30:00.000 ERROR [Abrir] otro distinto",
            "2026-12-22 18:40:00.000 AVISO [Uso] cuenta: sin respuesta en 15 s",
        ];
        Assert.Equal(["12-22 18:30:00 ERROR [Abrir] otro distinto", "12-22 18:40:00 AVISO [Uso] cuenta: sin respuesta en 15 s ×10"], InformeBasico.Errores(registro).AsEnumerable());
        // Los repetidos no les quitan el sitio a los demás.
        var muchos = Enumerable.Range(0, 14).Select(i => $"2026-12-22 17:{i + 10}:00.000 AVISO [Uso] distinto {i}");
        Assert.Equal(16 - 1, InformeBasico.Errores([.. muchos, .. registro]).Length);
    }
}
