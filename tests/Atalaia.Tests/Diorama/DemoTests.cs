using System.Text;
using System.Text.Json.Nodes;
using Atalaia.Diorama;
using Atalaia.Estado;

namespace Atalaia.Tests.Diorama;

public class DemoTests
{
    private static readonly Contrato C = CargadorDiorama.CargarContrato();
    private static readonly string Original = Encoding.UTF8.GetString(CargadorDiorama.LeerRecurso(CargadorDiorama.RecursoDemo));

    [Fact]
    public void Demo_carga_y_valida()
    {
        var demo = CargadorDiorama.CargarDemo(C);
        Assert.Equal(["normal", "limite", "cerrado"], demo.Nombres.Select(n => n.Id));
        Assert.Equal("Todo cerrado", demo.Nombres[2].Nombre);
        Assert.True(demo.Escenarios.ContainsKey("errores"));

        var normal = demo.Escenario("normal");
        Assert.Equal(["trabajo1", "trabajo2", "personal", "google"], normal.Select(c => c.Id));
        var trabajo1 = normal[0];
        Assert.Equal("Claude · Trabajo 1", trabajo1.Nombre);
        Assert.Equal((AppDeCuenta.Claude, "estudio", EstadoApp.Abierta), (trabajo1.App, trabajo1.Sala, trabajo1.EstadoApp));
        Assert.Equal(EstadoSesion.Trabajando, trabajo1.Sesiones[0].Estado);
        Assert.Equal(62, trabajo1.Uso[0].Valor);
        Assert.Equal("hoy a las 14:21", trabajo1.Uso[0].Reinicio!.Exacto);
        Assert.Equal(EstadoApp.SegundoPlano, normal[2].EstadoApp);
        Assert.Equal(AppDeCuenta.Antigravity, normal[3].App);
        Assert.True(normal[3].Gemini);
        Assert.Contains(demo.Escenarios.Values.SelectMany(e => e).SelectMany(c => c.Uso), u => u.Valor is null);
        Assert.Equal(normal, demo.Escenario("no-existe"));
    }

    private static string Rechazo(Action<JsonObject> romper)
    {
        var raiz = JsonNode.Parse(Original)!.AsObject();
        romper(raiz);
        return Assert.Throws<ContratoNoValidoException>(() => CargadorDiorama.CargarDemo(Encoding.UTF8.GetBytes(raiz.ToJsonString()), C)).Message;
    }

    private static JsonNode Cuenta(JsonObject raiz, int i) => raiz["escenarios"]!["normal"]![i]!;

    [Fact]
    public void Sala_de_otro_ocupante() =>
        Assert.Contains("normal[0]: la sala espacio no es de clawd", Rechazo(r => Cuenta(r, 0)["sala"] = "espacio"));

    [Fact]
    public void Uso_fuera_de_rango() =>
        Assert.Contains("normal[0].uso[0]: v es un entero de 0 a 100 o null", Rechazo(r => Cuenta(r, 0)["uso"]![0]!["v"] = 101));

    [Fact]
    public void Pide_sin_esperar() =>
        Assert.Contains("normal[0].sesiones[0]: pide (permiso o pregunta) va solo con espera", Rechazo(r => Cuenta(r, 0)["sesiones"]![0]!["pide"] = "permiso"));

    [Fact]
    public void Clave_desconocida() =>
        Assert.Contains("color", Rechazo(r => Cuenta(r, 0)["color"] = "rojo"));

    [Fact]
    public void Estado_de_app_desconocido() =>
        Assert.Contains("Valor desconocido «minimizada»", Rechazo(r => Cuenta(r, 0)["estadoApp"] = "minimizada"));

    [Fact]
    public void Una_sesion_no_duerme() =>
        Assert.Contains("Valor desconocido «durmiendo»", Rechazo(r => Cuenta(r, 0)["sesiones"]![0]!["estado"] = "durmiendo"));

    [Fact]
    public void Plazo_que_no_se_entiende() =>
        Assert.Contains("normal[0].uso[0].reinicio: plazo que no se entiende: «pronto»",
            Rechazo(r => Cuenta(r, 0)["uso"]![0]!["reinicio"]!["corto"] = "pronto"));

    [Fact]
    public void Sin_escenario_normal() =>
        Assert.Contains("escenarios: falta normal", Rechazo(r =>
        {
            r["escenarios"]!.AsObject().Remove("normal");
            r["nombres"]!.AsArray().RemoveAt(0);
        }));
}
