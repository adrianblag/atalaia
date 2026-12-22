using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Atalaia.Estado;
using Atalaia.Informe;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Atalaia.Tests.Motor;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>«Algo va mal»: contarlo, que lo mire Claude, ver el informe y enviarlo; y el aviso de que Atalaia se cerró.</summary>
[Collection(ColeccionDelMotor.Nombre)]
public class AlgoVaMalTests
{
    private static readonly Cuenta Trabajo = AlgoVaMalDePrueba.Trabajo, Personal = AlgoVaMalDePrueba.Personal;

    private static void Con(Action<AlgoVaMalDePrueba, PanelDePrueba> prueba, params Cuenta[] quien) => HiloSta.Ejecutar(() =>
    {
        using var p = new AlgoVaMalDePrueba(quien: quien);
        prueba(p, p.Panel);
    });

    private static CampoPixel Texto(PanelDePrueba p) => AyudasDeVistas.Descendientes<CampoPixel>(p.Raiz).Single(c => c.IsReadOnly && AyudasDeVistas.SeVe(c));

    private static void Tecla(Key tecla)
    {
        var foco = (UIElement)Keyboard.FocusedElement;
        foco.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(foco)!, 0, tecla) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        HiloSta.Vaciar();
    }

    // ───── Inicio ─────

    [Fact]
    public void SinClaude_SoloSePreparaElInforme() => Con((p, panel) =>
    {
        p.Abrir("No se ha podido abrir Claude");
        Assert.Equal("No se ha podido abrir Claude", p.Vista.Campo.Text);
        Assert.True(p.Vista.Campo.IsKeyboardFocused);
        Assert.False(panel.HayBoton("Que lo mire Claude"));
        Assert.Contains("Sin tu nombre, correos, carpetas ni títulos. Lo ves entero antes de enviarlo.", panel.Textos());

        p.Pulsar("Preparar el informe", hasta: "Gmail");
        Assert.Contains("No se ha podido abrir Claude", Texto(panel).Text);
        Assert.True(Texto(panel).IsKeyboardFocused);
    });

    [Fact]
    public void LoEscritoSigueAlVolver_YOtroFalloEmpiezaDeNuevo() => Con((p, panel) =>
    {
        p.Abrir("Un fallo");
        p.Vista.Campo.Text = "Un fallo, y además esto";
        panel.Escape();
        Assert.False(panel.Vista.AlgoVaMalAbierto);
        p.Abrir("Un fallo");
        Assert.Equal("Un fallo, y además esto", p.Vista.Campo.Text);
        // El panel se oculta y se vuelve a abrir: sigue ahí.
        panel.Ocultar();
        panel.Mostrar();
        Assert.True(panel.Vista.AlgoVaMalAbierto);
        p.Abrir("Otro fallo");
        Assert.Equal("Otro fallo", p.Vista.Campo.Text);
        // Sin tocarlo, al salir se olvida.
        panel.Escape();
        panel.Ocultar();
        panel.Mostrar();
        Assert.False(panel.Vista.AlgoVaMalAbierto);
        p.Abrir();
        Assert.Equal("", p.Vista.Campo.Text);
    });

    [Fact]
    public void DesdeAjustes_VuelveAAjustes() => Con((p, panel) =>
    {
        panel.Vista.AbrirAjustes();
        panel.Asentar();
        panel.Pulsar("Contar un problema");
        Assert.True(panel.Vista.AlgoVaMalAbierto);
        AyudasDeVistas.Pulsar(p.Vista.Atras);
        panel.Asentar();
        Assert.True(panel.Vista.AjustesAbiertos);
        Assert.True(panel.Boton("Contar un problema").IsKeyboardFocused);
        panel.Escape();
        Assert.False(panel.Vista.AjustesAbiertos);
    });

    [Fact]
    public void ConElTeclado_SeLlegaATodo_YEnElTextoLasFlechasSonSuyas() => Con((p, panel) =>
    {
        p.Abrir("una\ndos");
        Tecla(Key.Up);
        Assert.True(p.Vista.Campo.IsKeyboardFocused); // en la última línea, ↑ es del texto
        Tecla(Key.Down);
        Assert.True(panel.Boton("Que lo mire Claude").IsKeyboardFocused);
        Tecla(Key.Down);
        Assert.True(panel.Boton("Preparar el informe").IsKeyboardFocused);
        Tecla(Key.Home);
        Assert.True(p.Vista.Atras.IsKeyboardFocused);

        p.Pulsar("Preparar el informe", hasta: "Gmail");
        var vistos = new HashSet<string>();
        for (var i = 0; i < 12; i++)
        {
            vistos.Add(AutomationProperties.GetName((UIElement)Keyboard.FocusedElement) is { Length: > 0 } nombre ? nombre : ((UIElement)Keyboard.FocusedElement).ToString()!);
            if (Keyboard.FocusedElement is CampoPixel texto) texto.CaretIndex = texto.Text.Length;
            Tecla(i % 2 == 0 ? Key.Down : Key.Right);
        }
        Assert.True(vistos.Count >= 4, string.Join(", ", vistos));
    }, Trabajo);

    // ───── Con Claude ─────

    [Fact]
    public void ConClaude_ElPanelVuelveASalirConSuInforme_YSeEnvia() => Con((p, panel) =>
    {
        p.Abrir("No me sale el uso");
        p.Pulsar("Que lo mire Claude", hasta: "Sí, cerrar");
        Assert.Equal(["claude claude:trabajo"], p.Hecho);
        // Claude ya está delante: el panel se quita, y al volver sigue ahí.
        panel.Ocultar();
        panel.Mostrar();
        Assert.Contains("En Claude, pulsa Intro para empezar. Cuando escriba el informe, aparecerá aquí.", panel.Textos());
        panel.Pulsar("Abrir Claude otra vez");
        Assert.Equal(2, p.Hecho.Count);
        panel.Ocultar();

        File.WriteAllText(Path.Combine(Carpeta(p), "informe.md"), "# Informe\n\n## Resumen\nEn PC-ANA no se lee.\n\n## Causa probable\nEl permiso.\n");
        p.Esperar(() => p.Hecho.Contains("panel"));
        Assert.Contains("El informe de Claude", panel.Textos());
        Assert.Contains("En <equipo> no se lee.", Texto(panel).Text);

        p.Pulsar("Outlook de empresa", hasta: "Listo");
        Assert.Contains("El informe está copiado: en el correo, pulsa Ctrl+V para adjuntarlo y Enviar.", panel.Textos());
        Assert.Contains("El%20permiso", Assert.Single(p.Informe.Enlaces));
        Assert.Equal(ViaDeEnvio.OutlookDeEmpresa, panel.Almacen.Actuales.General.ViaDeEnvio);
        p.Informe.Hecho.Clear();
        panel.Pulsar("Copiar otra vez");
        p.Esperar(() => p.Informe.Hecho.Count == 1);
        panel.Pulsar("Listo");
        Assert.False(panel.Vista.AlgoVaMalAbierto);
        Assert.False(p.Vista.AMedias);
    }, Trabajo, Personal);

    [Fact]
    public void SiClaudeCambiaElInforme_SeVeAntesDeEnviarlo() => Con((p, panel) =>
    {
        p.Abrir();
        p.Pulsar("Que lo mire Claude", hasta: "Enviar sin esperar");
        panel.Pulsar("Enviar sin esperar");
        Assert.Contains("El informe", panel.Textos());
        File.WriteAllText(Path.Combine(Carpeta(p), "informe.md"), "# Informe\n\nEl de Claude.\n");
        panel.Pulsar("Gmail");
        Assert.Empty(p.Informe.Enlaces);
        Assert.Contains("El de Claude.", Texto(panel).Text);
        Assert.Contains("Claude ha cambiado el informe. Míralo y elige otra vez con qué enviarlo.", panel.Textos());
        p.Pulsar("Gmail", hasta: "Listo");
        Assert.Single(p.Informe.Enlaces);
    }, Trabajo);

    [Fact]
    public void ConVariasCuentas_SeEligeCual() => Con((p, panel) =>
    {
        p.Abrir();
        AyudasDeVistas.Pulsar(AyudasDeVistas.Descendientes<BotonPixel>(panel.Raiz).Single(b => AutomationProperties.GetName(b) == "Cuenta de Claude: Claude · Trabajo"));
        panel.Asentar();
        AyudasDeVistas.Pulsar(AyudasDeVistas.Descendientes<MenuPixel>(panel.Raiz).Single().Filas[1]);
        panel.Asentar();
        p.Pulsar("Que lo mire Claude", hasta: "Sí, cerrar");
        Assert.Equal(["claude claude"], p.Hecho);
    }, Trabajo, Personal);

    [Fact]
    public void SiClaudeNoSeAbre_LoDiceYSigueAhi() => Con((p, panel) =>
    {
        p.NoSeAbre = "0x80070002";
        p.Abrir();
        panel.Pulsar("Que lo mire Claude");
        p.Esperar(() => p.Vista.Dice is not null);
        Assert.Contains("0x80070002", p.Vista.Dice);
        Assert.True(panel.HayBoton("Preparar el informe"));
        Assert.True(panel.Boton("Que lo mire Claude").IsKeyboardFocused);
    }, Trabajo);

    [Fact]
    public void YaArreglado_SeCierraYSeOlvida() => Con((p, panel) =>
    {
        p.Abrir("x");
        p.Pulsar("Que lo mire Claude", hasta: "Sí, cerrar");
        panel.Pulsar("Sí, cerrar");
        Assert.False(panel.Vista.AlgoVaMalAbierto);
        Assert.False(p.Vista.AMedias);
        Assert.Empty(p.Informe.Enlaces);
    }, Trabajo);

    // ───── Enviarlo ─────

    [Fact]
    public void GitHub_AvisaAntesDeQueEsPublica() => Con((p, panel) =>
    {
        p.Abrir();
        p.Pulsar("Preparar el informe", hasta: "Gmail");
        panel.Pulsar("Incidencia en GitHub");
        Assert.Contains("La incidencia es pública", panel.Textos());
        Assert.True(panel.Boton("Cancelar", p.Vista.CajaDeGitHub).IsKeyboardFocused);
        panel.Pulsar("Cancelar", p.Vista.CajaDeGitHub);
        Assert.Empty(p.Informe.Enlaces);

        panel.Pulsar("Incidencia en GitHub");
        p.Pulsar("Seguir en GitHub", hasta: "Listo");
        Assert.StartsWith("https://github.com/", Assert.Single(p.Informe.Enlaces));
        Assert.Empty(p.Informe.Hecho); // sin ZIP: lo leería cualquiera
        Assert.Equal(ViaDeEnvio.Correo, panel.Almacen.Actuales.General.ViaDeEnvio);
    });

    [Fact]
    public void SinProgramaDeCorreo_SeOfreceOtra_YSeDice() => Con((p, panel) =>
    {
        p.Informe.HayCorreo = false;
        p.Abrir();
        p.Pulsar("Preparar el informe", hasta: "Gmail");
        panel.Pulsar("App de correo");
        p.Esperar(() => p.Vista.Dice is not null);
        Assert.Contains("Windows no tiene programa de correo. Elige otra vía.", panel.Textos());
        Assert.False(panel.HayBoton("Listo"));
        Assert.Empty(p.Informe.Enlaces);
    });

    [Fact]
    public void CopiarYLaCarpeta() => Con((p, panel) =>
    {
        p.Abrir("Lo mío");
        p.Pulsar("Preparar el informe", hasta: "Gmail");
        panel.Pulsar("Copiar");
        p.Esperar(() => p.Vista.Dice is not null);
        Assert.Contains("Lo mío", Assert.Single(p.Informe.Hecho));
        panel.Pulsar("Abrir la carpeta");
        Assert.Equal("carpeta", p.Informe.Hecho[1]);
        panel.Pulsar("Empezar de nuevo");
        Assert.Equal("", p.Vista.Campo.Text);
    });

    // ───── Se cerró por un fallo ─────

    [Fact]
    public void TrasUnCierre_ElPanelAvisaSinQuedarseConElFoco() => Con((p, panel) =>
    {
        p.SinContar = true;
        panel.Ocultar();
        panel.Mostrar();
        Assert.Contains("Atalaia se cerró por un fallo y se ha vuelto a abrir", panel.Textos());
        Assert.All(panel.Vista.Cierre.Botones, b => Assert.False(b.IsKeyboardFocused));
        Assert.All(panel.Vista.Cierre.Botones, b => Assert.Contains(b, panel.Vista.FilasDeTeclado().SelectMany(f => f)));
        panel.Pulsar("Descartar");
        Assert.False(p.SinContar);
        Assert.Equal(Visibility.Collapsed, panel.Vista.Cierre.Visibility);

        p.SinContar = true;
        panel.Vista.Refrescar();
        panel.Pulsar("Contarlo");
        Assert.False(p.SinContar);
        Assert.Equal("Atalaia se cerró por un fallo y se ha vuelto a abrir", p.Vista.Campo.Text);
    });

    // ───── Ajustes y menú ─────

    [Fact]
    public void Idioma_LoPideALaApp() => Con((p, panel) =>
    {
        panel.Vista.AbrirAjustes();
        panel.Vista.Ajustes!.MostrarIdioma();
        panel.Asentar();
        Assert.Equal("Como Windows", AutomationProperties.GetName((UIElement)Keyboard.FocusedElement));
        panel.Pulsar("English");
        Assert.Equal(["idioma Ingles"], p.Hecho);
    });

    [Fact]
    public void ElMenuDelIcono_LoOfrece()
    {
        var textos = new List<string>();
        var entradas = EntradasDeMenu.DelIcono(new AccionesDelPanel { AbrirPanel = () => { }, AbrirVentanaGrande = () => { }, AbrirAjustes = () => { }, AlgoVaMal = textos.Add, Salir = () => { } }, [], null);
        var mal = entradas.Single(e => e.Limpio == "Algo va mal…");
        mal.Accion!();
        Assert.Equal([""], textos);
        var teclas = entradas.Select(e => e.Tecla).OfType<char>().ToList();
        Assert.Equal(teclas.Distinct(), teclas);
    }

    private static string Carpeta(AlgoVaMalDePrueba p) => p.Informe.Carpeta;
}
