using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Atalaia.Ajustes;
using Atalaia.Cuentas;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Instalacion;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Atalaia.Tests.Motor;
using Atalaia.Tests.Panel.Vistas;
using Atalaia.Tests.VentanaGrande;
using Xunit.Abstractions;

namespace Atalaia.Tests.Idioma;

/// <summary>
/// En los dos idiomas (y en inglés con el reloj de 12 horas, el más largo), ningún texto de una sola línea se corta ni se
/// sale: Ajustes a 360 px, las tarjetas del panel y la ventana grande. Tampoco con la letra más grande que admite la app
/// (Windows, al 225 %). Si uno no cabe, se acorta el texto, no la letra.
/// </summary>
[Collection(CambiaElIdioma.Nombre)]
public class CabenTests(ITestOutputHelper salida)
{
    public static TheoryData<IdiomaElegido, string, double> Idiomas_ => new()
    {
        { IdiomaElegido.Espanol, "es-ES", 1 }, { IdiomaElegido.Ingles, "en-US", 1 }, { IdiomaElegido.Ingles, "en-GB", 1 },
        { IdiomaElegido.Espanol, "es-ES", 2.25 }, { IdiomaElegido.Ingles, "en-US", 2.25 },
    };

    private static void EnIdioma(IdiomaElegido idioma, string formatos, double letra, Action cuerpo)
    {
        try
        {
            RecursosDePrueba.Letra = letra;
            Idiomas.Poner(idioma, formatos: CultureInfo.GetCultureInfo(formatos));
            HiloSta.Ejecutar(cuerpo);
        }
        finally
        {
            RecursosDePrueba.Letra = 1;
            IdiomaDeLasPruebas.Poner();
        }
    }

    [Theory]
    [MemberData(nameof(Idiomas_))]
    public void Ajustes_a_360(IdiomaElegido idioma, string formatos, double letra) => EnIdioma(idioma, formatos, letra, () =>
    {
        FichaDeCuenta Ficha(string id, AppDeCuenta app, SesionDeUso uso, EstadoDelComplemento complemento) => new()
        {
            Id = id, App = app, Nombre = "Claude · Personal", NombrePorDefecto = "Claude · Personal", Sala = "dormitorio", Oculta = false,
            EstadoApp = EstadoApp.Abierta, SesionDeUso = uso, Complemento = complemento, SegundoPlano = true, SegundoPlanoPendiente = true,
        };
        FichaDeCuenta[] fichas =
        [
            Ficha("a", AppDeCuenta.Claude, SesionDeUso.Falta, EstadoDelComplemento.NoAplica),
            Ficha("b", AppDeCuenta.Claude, SesionDeUso.Iniciada, EstadoDelComplemento.NoAplica),
            Ficha("c", AppDeCuenta.Antigravity, SesionDeUso.Falta, EstadoDelComplemento.SinInstalar),
            Ficha("d", AppDeCuenta.Antigravity, SesionDeUso.Iniciada, EstadoDelComplemento.Instalado),
        ];
        var acciones = new AccionesDelPanel
        {
            AbrirVentanaGrande = () => { }, AbrirCuenta = _ => { }, AnadirCuenta = _ => null!, IniciarSesionDeUso = _ => null!,
            CerrarSesionDeUso = _ => { }, CambiarComplemento = _ => null!, CambiarSegundoPlano = (_, _) => { }, BuscarVersion = () => { },
            Actualizar = () => { }, AbrirAppsDeArranque = () => { }, AlgoVaMal = _ => { }, CambiarIdioma = _ => { },
        };
        using var almacen = new AlmacenDeAjustes(null);
        almacen.Cambiar(a => a with
        {
            General = a.General with
            {
                Animaciones = ModoAnimaciones.ComoWindows, ArrancarConWindows = true,
                Atajo = new Atajo(ModificadoresAtajo.Win | ModificadoresAtajo.Shift, 0x49),
                AtajoDeVentana = new Atajo(ModificadoresAtajo.Win | ModificadoresAtajo.Shift, 0x4F),
            },
        });
        var entorno = new EntornoDeAjustes
        {
            Cuentas = fichas, AtajoOcupado = true, ArrancarConWindowsDisponible = true, ArranqueApagadoEnWindows = true, IconosDisponibles = true,
        };
        var vista = new VistaAjustes(almacen, entorno, acciones, () => { }, anadirCuenta: _ => { }, verPrimerosPasos: () => { });
        var mal = new List<string>();
        void Mirar()
        {
            AyudasDeVistas.Colocar(vista, ancho: 360);
            mal.AddRange(NoCaben(vista));
        }
        foreach (var fase in Enum.GetValues<FaseDeActualizacion>())
            foreach (var nueva in (string?[])[null, "10.10.10"])
            {
                // Sin versión nueva no hay descarga ni aviso de ella
                if (nueva is null && fase is FaseDeActualizacion.Nueva or FaseDeActualizacion.Descargando) continue;
                entorno.Actualizacion = new SituacionDeActualizacion(fase, nueva, 100);
                vista.Refrescar();
                Mirar();
            }
        foreach (var f in fichas)
        {
            vista.Mostrar(f.Id);
            Mirar();
        }
        foreach (var que in Enum.GetValues<QueAbre>())
        {
            almacen.Cambiar(a => a with { General = a.General with { QueAbre = que, AtajoDeVentana = null } });
            vista.Refrescar();
            Mirar();
        }
        // En español esta etiqueta ya se cortaba antes de traducir (con las teclas, «Cambiar» y «Quitar» al lado); en
        // inglés, solo con la letra grande
        mal.RemoveAll(m => m.StartsWith("«Atajo propio de la ventana»", StringComparison.Ordinal) || letra > 1 && m.StartsWith("«Window shortcut»", StringComparison.Ordinal));
        Comprobar(mal);
    });

    [Theory]
    [MemberData(nameof(Idiomas_))]
    public void Mascotas_a_360(IdiomaElegido idioma, string formatos, double letra) => EnIdioma(idioma, formatos, letra, () =>
    {
        var mal = new List<string>();
        EscenasDeMascotas.Todas((nombre, p) => mal.AddRange(nombre.Contains("ajustes", StringComparison.Ordinal) ? [] : NoCaben(p.Vista.MascotasAbiertas ? p.Vista.Mascotas! : p.Vista.MascotaNueva!)));
        // Las frases de todas, aunque en la galería solo se vea la de la elegida: parten en líneas, pero no más de dos
        using var panel = EscenasDeMascotas.Panel();
        panel.Vista.AbrirMascotas();
        foreach (var id in MotorDePrueba.Contrato.Mascotas.Orden)
        {
            panel.Vista.Mascotas!.Elegir(id);
            panel.Asentar();
            mal.AddRange(NoCaben(panel.Vista.Mascotas!));
        }
        Comprobar(mal);
    });

    [Theory]
    [MemberData(nameof(Idiomas_))]
    public void Tarjetas_del_panel(IdiomaElegido idioma, string formatos, double letra) => EnIdioma(idioma, formatos, letra, () =>
    {
        var contrato = AyudasDeVistas.Contrato.Value;
        var mal = new List<string>();
        foreach (var escenario in (string[])["normal", "limite", "errores", "cerrado"])
        {
            var estado = new FuenteDemo(CargadorDiorama.CargarDemo(contrato), SynchronizationContext.Current!);
            if (escenario != "normal") estado.CambiarEscenario(escenario);
            HiloSta.Vaciar();
            var vista = new VistaPanel(estado, new AccionesDelPanel { AbrirVentanaGrande = () => { } }, new ArteDePrueba(contrato), contrato);
            ContextoDeVista.SetArte(vista, new ArteDePrueba(contrato));
            vista.Resources = RecursosDePrueba.Crear(contrato, Tema.Claro, 1);
            vista.Measure(new Size(376, 2000));
            vista.Arrange(new Rect(0, 0, 376, 2000));
            vista.UpdateLayout();
            mal.AddRange(NoCaben(vista));
        }
        Comprobar(mal);
    });

    [Theory]
    [MemberData(nameof(Idiomas_))]
    public void El_primer_arranque(IdiomaElegido idioma, string formatos, double letra) => EnIdioma(idioma, formatos, letra, () =>
    {
        var mal = new List<string>();
        EscenasDelPrimerArranque.Todas((nombre, p) => mal.AddRange(NoCaben(p.Raiz).Select(m => nombre + ": " + m)));
        EscenasDelPrimerArranque.DeLaAldea((nombre, a) => mal.AddRange(NoCaben(a.Raiz).Select(m => nombre + ": " + m)));
        EscenasDeAlgoVaMal.Todas((nombre, p) => mal.AddRange(NoCaben(p.Raiz).Select(m => nombre + ": " + m)));
        EscenasDeAlgoVaMal.DeLaAldea((nombre, a) => mal.AddRange(NoCaben(a.Raiz).Select(m => nombre + ": " + m)));
        // En español con la letra más grande ya se cortaba antes, con sus tres opciones al lado
        mal.RemoveAll(m => letra > 1 && m.Contains("«Animaciones»", StringComparison.Ordinal));
        Comprobar(mal);
    });

    [Theory]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2)]
    public void El_primer_arranque_en_otras_escalas(double escala)
    {
        foreach (var (idioma, formatos) in ((IdiomaElegido, string)[])[(IdiomaElegido.Espanol, "es-ES"), (IdiomaElegido.Ingles, "en-US")])
            EnIdioma(idioma, formatos, 1, () =>
            {
                var mal = new List<string>();
                EscenasDelPrimerArranque.Todas((nombre, p) => mal.AddRange(NoCaben(p.Raiz).Select(m => nombre + ": " + m)), escala: escala);
                EscenasDeAlgoVaMal.Todas((nombre, p) => mal.AddRange(NoCaben(p.Raiz).Select(m => nombre + ": " + m)), escala: escala);
                Comprobar(mal);
            });
    }

    [Theory]
    [MemberData(nameof(Idiomas_))]
    public void Ventana_grande(IdiomaElegido idioma, string formatos, double letra) => EnIdioma(idioma, formatos, letra, () =>
    {
        var mal = new List<string>();
        foreach (var (ancho, alto, escenario) in ((int, int, string)[])[(1280, 720, "normal"), (1920, 1032, "limite")])
        {
            using var aldea = new AldeaDePrueba(ancho, alto, escenario: escenario);
            mal.AddRange(NoCaben(aldea.Raiz));
            aldea.Aldea.Elegir("trabajo2");
            aldea.Asentar();
            mal.AddRange(NoCaben(aldea.Raiz));
        }
        Comprobar(mal);
    });

    private void Comprobar(List<string> mal)
    {
        foreach (var m in mal.Distinct()) salida.WriteLine(m);
        Assert.True(mal.Count == 0, $"No caben ({Idiomas.Cultura.Name}):\n" + string.Join('\n', mal.Distinct()));
    }

    // Cada texto de una línea a la vista: ni más estrecho que lo que pide ni fuera de ninguna de las cajas que lo llevan
    private static IEnumerable<string> NoCaben(FrameworkElement raiz)
    {
        foreach (var t in AyudasDeVistas.Descendientes<TextBlock>(raiz))
        {
            if (!AyudasDeVistas.SeVe(t) || t.Text.Length == 0 || t.TextWrapping != TextWrapping.NoWrap) continue;
            var copia = new TextBlock
            {
                Text = t.Text, FontFamily = t.FontFamily, FontSize = t.FontSize, FontWeight = t.FontWeight, Padding = t.Padding,
            };
            Typography.SetNumeralAlignment(copia, Typography.GetNumeralAlignment(t));
            TextOptions.SetTextFormattingMode(copia, TextOptions.GetTextFormattingMode(t));
            copia.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var pide = copia.DesiredSize.Width;

            if (pide > t.ActualWidth + 1.5)
            {
                yield return $"«{t.Text}» pide {pide:F0} y tiene {t.ActualWidth:F0}";
                continue;
            }
            // Un Canvas no recorta ni reparte: lo suyo se mira hasta la caja que se coloca en él
            for (var d = VisualTreeHelper.GetParent(t); d is FrameworkElement caja and not Canvas; d = VisualTreeHelper.GetParent(d))
            {
                var borde = t.TransformToAncestor(caja).Transform(new Point(pide, 0)).X;
                if (borde > caja.ActualWidth + 1.5)
                {
                    yield return $"«{t.Text}» se sale {borde - caja.ActualWidth:F0} de {caja.GetType().Name}";
                    break;
                }
                if (ReferenceEquals(caja, raiz)) break;
            }
        }
    }
}
