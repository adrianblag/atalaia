using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Mascotas;
using Atalaia.Motor;
using Atalaia.Tests.Motor;

namespace Atalaia.Tests.Aldea;

/// <summary>Los repartos de la ladera y las épocas. Que se vea igual que el boceto lo mira <see cref="OroDeLaAldeaTests"/>.</summary>
public class TrazadoTests
{
    [Theory]
    [InlineData(1, 640, 333, "Fila")]
    [InlineData(4, 640, 333, "Fila")]
    [InlineData(4, 373, 229, "AlLado")]
    [InlineData(5, 640, 333, "Bajo")]
    [InlineData(8, 373, 229, "Bajo")]
    public void Cada_tamano_tiene_su_reparto(int n, int w, int h, string reparto) =>
        Assert.Equal(reparto, new Trazado(w, h, Vecindario.De(n), 3, 2).Reparto.ToString());

    /// <summary>Desde lo que mide la ventana más pequeña (1120 × 680) hasta una de 2560 × 1440.</summary>
    [Fact]
    public void Las_casas_y_los_carteles_no_se_pisan_ni_se_salen_en_ningun_tamano()
    {
        for (var n = 1; n <= 8; n++)
            for (var w = 373; w <= 860; w += 11)
                for (var h = 215; h <= 480; h += 11)
                {
                    var t = new Trazado(w, h, Vecindario.De(n), 3, 2);
                    var donde = $"{n} cuentas, {w} × {h}";
                    Assert.Equal(n, t.Casas.Count);
                    for (var i = 0; i < n; i++)
                    {
                        var c = t.Casas[i].Cartel;
                        Assert.True(c.X >= 0 && c.X + c.W <= t.XDelTablon && c.Y + c.H <= t.H, $"{donde}: el cartel {i} se sale");
                        Assert.True(c.Css >= 195, $"{donde}: el cartel {i} mide {c.Css} DIP y no se lee");
                        for (var j = i + 1; j < n; j++)
                        {
                            var d = t.Casas[j].Cartel;
                            Assert.False(c.X < d.X + d.W && d.X < c.X + c.W && c.Y < d.Y + d.H && d.Y < c.Y + c.H, $"{donde}: se pisan {i} y {j}");
                        }
                    }
                }
    }

    /// <summary>Sin cuentas, o con más de las que hay en el boceto, se pinta sin fallar.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(9)]
    [InlineData(13)]
    public void Se_pinta_con_cualquier_numero_de_cuentas(int n)
    {
        var ocho = Vecindario.De(8);
        Vecina[] cuentas = [.. Enumerable.Range(0, n).Select(i => ocho[i % 8] with { Id = "c" + i })];
        foreach (var (w, h) in ((int, int)[])[(640, 333), (480, 289), (373, 229)])
        {
            var horno = new Horno(MotorDePrueba.Contrato);
            var arte = new Dibujos(horno, Cielo.Noche, Tema.Oscuro, Epoca.Navidad, quieto: false, Taller.Elegir(horno.Contrato, "moucho"));
            var escena = new EscenaDeAldea(horno, arte, new Trazado(w, h, cuentas, 3, 2), _ => (40, 10));
            escena.PintarFijo();
            escena.PintarVivo(new Momento(1234, Saludo: 300));
            Assert.DoesNotContain(0u, escena.Vivo.Px);
        }
    }

    [Theory]
    [InlineData(12, 7, "Otono")]
    [InlineData(12, 8, "Navidad")]
    [InlineData(1, 6, "Navidad")]
    [InlineData(1, 7, "Invierno")]
    [InlineData(3, 20, "Invierno")]
    [InlineData(3, 21, "Primavera")]
    [InlineData(6, 21, "Verano")]
    [InlineData(9, 21, "Otono")]
    public void Cada_dia_tiene_su_epoca(int mes, int dia, string epoca) => Assert.Equal(epoca, Epocas.De(new DateOnly(2027, mes, dia)).ToString());
}
