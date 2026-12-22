using Atalaia.VentanaGrande;

namespace Atalaia.Tests.VentanaGrande;

public sealed class GestoDeAperturaTests
{
    private readonly GestoDeApertura _gesto = new();

    private Apertura A(int ms, bool conDoble = true) => _gesto.Pulsar(conDoble, ms);

    [Fact]
    public void El_primero_es_del_panel_y_el_segundo_seguido_de_la_ventana()
    {
        Assert.Equal(Apertura.Panel, A(1000));
        Assert.Equal(Apertura.Ventana, A(1499));
    }

    [Fact]
    public void Con_medio_segundo_en_medio_son_dos_primeros()
    {
        Assert.Equal(Apertura.Panel, A(1000));
        Assert.Equal(Apertura.Panel, A(1500));
        Assert.Equal(Apertura.Ventana, A(1700));
    }

    [Fact]
    public void El_tercero_seguido_sobra_y_tras_una_pausa_se_empieza_de_nuevo()
    {
        Assert.Equal([Apertura.Panel, Apertura.Ventana, Apertura.Nada, Apertura.Nada], new[] { A(0), A(200), A(400), A(600) });
        Assert.Equal([Apertura.Panel, Apertura.Ventana], new[] { A(1200), A(1400) });
    }

    [Fact]
    public void Sin_doble_todos_son_del_panel()
    {
        Assert.Equal([Apertura.Panel, Apertura.Panel, Apertura.Panel], new[] { A(0, false), A(100, false), A(200, false) });
        // Y lo de antes no cuenta si luego se enciende
        Assert.Equal(Apertura.Panel, A(300));
    }

    [Fact]
    public void El_doble_clic_de_Windows_cuenta_una_vez_llegue_como_llegue()
    {
        // Clic, doble clic y, detrás, el aviso del segundo clic
        Assert.Equal(Apertura.Panel, A(0));
        Assert.Equal(Apertura.Ventana, _gesto.DobleClic(180));
        Assert.Equal(Apertura.Nada, A(230));
        // Al revés: primero el segundo clic y luego el doble
        Assert.Equal(Apertura.Panel, A(2000));
        Assert.Equal(Apertura.Ventana, A(2180));
        Assert.Equal(Apertura.Nada, _gesto.DobleClic(2185));
        // Con el doble clic lento de Windows
        Assert.Equal(Apertura.Panel, A(4000));
        Assert.Equal(Apertura.Ventana, _gesto.DobleClic(4800));
    }

    [Fact]
    public void Si_la_ventana_tarda_en_abrirse_el_segundo_clic_sigue_siendo_del_mismo_gesto()
    {
        Assert.Equal(Apertura.Panel, A(0));
        Assert.Equal(Apertura.Ventana, _gesto.DobleClic(180));
        _gesto.Abierta(1100);
        Assert.Equal(Apertura.Nada, A(1101));
        Assert.Equal(Apertura.Panel, A(2000));
    }

    [Fact]
    public void Vale_cuando_la_cuenta_de_Windows_da_la_vuelta()
    {
        Assert.Equal(Apertura.Panel, A(int.MaxValue - 100));
        Assert.Equal(Apertura.Ventana, A(int.MinValue + 100));
    }
}
