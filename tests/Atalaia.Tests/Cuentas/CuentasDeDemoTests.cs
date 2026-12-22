using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Diorama;
using Atalaia.Estado;

namespace Atalaia.Tests.Cuentas;

/// <summary>Con <c>--demo</c>, Ajustes también manda: nombre, orden y ocultas sobre las cuentas de demo.json.</summary>
public class CuentasDeDemoTests
{
    private static readonly Instantanea Demo = FuenteDemo.Convertir(CargadorDiorama.CargarDemo(CargadorDiorama.CargarContrato()),
        DatosDemo.EscenarioNormal, TimeProvider.System);

    [Fact]
    public void Sin_ajustes_queda_como_en_demo_json()
    {
        var a = CuentasDeDemo.Aplicar(Demo, AjustesApp.PorDefecto);
        Assert.Equal(Demo.Cuentas.Select(c => c.Id), a.Cuentas.Select(c => c.Id));
    }

    [Fact]
    public void Aplica_el_nombre_el_orden_y_las_ocultas()
    {
        var ids = Demo.Cuentas.Select(c => c.Id).ToArray();
        var ajustes = AjustesApp.PorDefecto
            .ConNombre(ids[0], "Mi cuenta")
            .ConOculta(ids[1], true)
            .Mover(ids[2], -2, ids);
        var a = CuentasDeDemo.Aplicar(Demo, ajustes);
        Assert.Equal([ids[2], ids[0], .. ids[3..]], a.Cuentas.Select(c => c.Id));
        Assert.Equal("Mi cuenta", a.Buscar(ids[0])!.Nombre);

        // Las fichas de Ajustes llevan todas, también la oculta, con su nombre por defecto de demo.json.
        var fichas = CuentasDeDemo.Fichar(Demo, ajustes);
        Assert.Equal(ids.Length, fichas.Length);
        Assert.True(fichas.Single(f => f.Id == ids[1]).Oculta);
        var primera = fichas.Single(f => f.Id == ids[0]);
        Assert.Equal(("Mi cuenta", Demo.Cuentas[0].Nombre), (primera.Nombre, primera.NombrePorDefecto));
    }
}
