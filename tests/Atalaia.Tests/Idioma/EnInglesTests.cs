using System.Globalization;
using Atalaia.Ajustes;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas;
using Atalaia.VentanaGrande;

namespace Atalaia.Tests.Idioma;

/// <summary>Lo que no es un texto suelto: fechas en su orden, el reloj de 12 horas, las teclas y los datos de <c>--demo</c>.</summary>
[Collection(CambiaElIdioma.Nombre)]
public class EnInglesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 3, 12, 41, 0, TimeSpan.Zero);

    private static void En(IdiomaElegido idioma, string formatos, Action cuerpo)
    {
        try
        {
            Idiomas.Poner(idioma, formatos: CultureInfo.GetCultureInfo(formatos));
            cuerpo();
        }
        finally { IdiomaDeLasPruebas.Poner(); }
    }

    [Theory]
    [InlineData("es-ES", "el jueves 10 de diciembre a las 07:59", "jue 07:59", "14:21", "22 dic", "sep")]
    [InlineData("en-GB", "on Thursday, December 10 at 07:59", "Thu 07:59", "14:21", "Dec 22", "Sep")]
    [InlineData("en-US", "on Thursday, December 10 at 7:59 AM", "Thu 7:59a", "2:21p", "Dec 22", "Sep")]
    public void Las_fechas_van_en_el_orden_de_cada_idioma(string formatos, string exacto, string corto, string limite, string dia, string septiembre) =>
        En(formatos.StartsWith("es", StringComparison.Ordinal) ? IdiomaElegido.Espanol : IdiomaElegido.Ingles, formatos, () =>
        {
            var zona = TimeZoneInfo.Utc;
            var jueves = new DateTimeOffset(2026, 12, 10, 7, 59, 0, TimeSpan.Zero);
            Assert.Equal(exacto, global::Atalaia.Panel.Vistas.Textos.Exacto(jueves, Ahora, zona));
            Assert.Equal(corto, global::Atalaia.Panel.Vistas.Textos.ReinicioCorto(jueves, Ahora, zona));
            Assert.Equal(limite, global::Atalaia.Panel.Vistas.Textos.LimiteCorto(new DateTimeOffset(2026, 12, 3, 14, 21, 0, TimeSpan.Zero), Ahora, zona));
            Assert.Equal(dia, Frases.DiaCorto(new DateTime(2026, 12, 22)));
            Assert.EndsWith(septiembre, Frases.DiaCorto(new DateTime(2026, 9, 1)).Replace("1 ", "").Replace(" 1", ""));
        });

    [Fact]
    public void El_atajo_se_ensena_en_el_idioma_y_se_guarda_igual()
    {
        var atajo = new Atajo(ModificadoresAtajo.Win | ModificadoresAtajo.Shift, 0x2E);
        Assert.Equal(["Win", "Mayús", "Supr"], atajo.Teclas);
        En(IdiomaElegido.Ingles, "en-US", () =>
        {
            Assert.Equal(["Win", "Shift", "Del"], atajo.Teclas);
            Assert.Equal("Win+Shift+Delete", atajo.ToString());
        });
    }

    [Fact]
    public void Los_datos_de_la_demo_tambien_van_en_ingles() => En(IdiomaElegido.Ingles, "en-US", () =>
    {
        var datos = CargadorDiorama.CargarDemo(CargadorDiorama.CargarContrato());
        var vistos = new List<string>();
        foreach (var escenario in datos.Escenarios.Keys)
            foreach (var c in FuenteDemo.Convertir(datos, escenario, TimeProvider.System, 8).Cuentas)
            {
                vistos.AddRange([c.Nombre, c.Abrir, c.NotaUso ?? "", c.Error?.Texto ?? "", c.Error?.Motivo ?? ""]);
                vistos.AddRange(c.Uso.Select(u => u.Etiqueta));
                vistos.AddRange(c.Sesiones.SelectMany(s => new[] { s.Titulo, s.Carpeta ?? "" }));
                // Traducidas, las semanales se siguen reconociendo
                if (c.Uso.Length > 1) Assert.True(c.Uso[1].EsSemanal, c.Uso[1].Etiqueta);
            }
        Assert.DoesNotContain(vistos, t => t.Any("áéíóúñ¿«".Contains)
            || new[] { "Abrir", "Trabajo", "Semana", "semana", "sesión", "Claude y GPT" }.Any(p => t.Contains(p, StringComparison.Ordinal)));
    });
}
