using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Informe;
using Atalaia.Panel.Vistas;
using Atalaia.Tests.Informe;
using Atalaia.Tests.VentanaGrande;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>«Algo va mal» en el panel de prueba: informes en una carpeta temporal y nada se abre ni se copia de verdad.</summary>
internal sealed class AlgoVaMalDePrueba : IDisposable
{
    public static readonly Cuenta Trabajo = Claude("claude:trabajo", "Claude · Trabajo"), Personal = Claude("claude", "Claude · Personal");

    public AlgoVaMalDePrueba(Tema tema = Tema.Claro, double escala = 1, params Cuenta[] quien)
    {
        Panel = new PanelDePrueba(new AccionesDelPanel
        {
            AbrirCuenta = _ => { },
            AbrirPanel = () =>
            {
                Hecho.Add("panel");
                Panel!.Mostrar();
            },
            AlgoVaMal = t => Panel!.Vista.AbrirAlgoVaMal(t),
            CierreSinContar = () => SinContar,
            DescartarCierre = () => SinContar = false,
            CambiarIdioma = i => Hecho.Add("idioma " + i),
            Informe = new AccionesDelInforme
            {
                QuienPuedeMirarlo = () => Task.FromResult<IReadOnlyList<Cuenta>>(quien),
                Preparar = t => Informe.Preparador.PrepararAsync(t),
                AbrirEnClaude = (cuenta, enlace) =>
                {
                    Assert.StartsWith("claude://", enlace);
                    Hecho.Add("claude " + cuenta);
                    return Task.FromResult(NoSeAbre);
                },
                Salidas = Informe.Salidas,
            },
        }, [Trabajo, Personal], tema: tema, escala: escala);
        Panel.Mostrar();
    }

    public InformeDePrueba Informe { get; } = new();

    public PanelDePrueba Panel { get; }

    public VistaAlgoVaMal Vista => Panel.Vista.AlgoVaMal!;

    public List<string> Hecho { get; } = [];

    public bool SinContar { get; set; }

    /// <summary>Por qué no se abre Claude; null si se abre.</summary>
    public string? NoSeAbre { get; set; }

    public static Cuenta Claude(string id, string nombre) => new()
    {
        Id = id, Nombre = nombre, Plan = "Pro", App = AppDeCuenta.Claude, Sala = "estudio", Abrir = T.Comun_AbrirClaude, EstadoApp = EstadoApp.Abierta, SesionDeUso = SesionDeUso.Iniciada,
        Uso = [new VentanaDeUso { Etiqueta = "5 h", Porcentaje = 38, Duracion = DuracionDeVentana.CincoHoras }],
    };

    public void Abrir(string? texto = null)
    {
        Panel.Vista.AbrirAlgoVaMal(texto);
        Panel.Asentar();
    }

    /// <summary>Pulsa y espera a que salga otro botón: preparar y empaquetar van en otro hilo.</summary>
    public void Pulsar(string rotulo, string hasta)
    {
        Panel.Pulsar(rotulo);
        Esperar(() => Panel.HayBoton(hasta));
    }

    public void Esperar(Func<bool> hasta)
    {
        Assert.True(HiloSta.Bombear(hasta, TimeSpan.FromSeconds(20)));
        Panel.Asentar();
    }

    public void Dispose()
    {
        // Suelta la carpeta que se está vigilando.
        if (Panel.HayBoton(T.Mal_SiCerrar)) Panel.Pulsar(T.Mal_SiCerrar);
        Panel.Dispose();
        Informe.Dispose();
    }
}

/// <summary>Cada estado de «Algo va mal» y lo que lleva a él, para ver que cabe y para las capturas.</summary>
internal static class EscenasDeAlgoVaMal
{
    public static void Todas(Action<string, PanelDePrueba> mirar, Tema tema = Tema.Claro, double escala = 1)
    {
        void Escena(string nombre, Action<AlgoVaMalDePrueba> preparar, params Cuenta[] quien)
        {
            using var p = new AlgoVaMalDePrueba(tema, escala, quien);
            preparar(p);
            p.Panel.Asentar();
            mirar(nombre, p.Panel);
        }
        void Informe(AlgoVaMalDePrueba p)
        {
            p.Abrir(Idiomas.Con(T.Fallo_NoSeAbre, "Claude"));
            p.Pulsar(T.Mal_Preparar, "Gmail");
        }
        Escena("mal-inicio", p => p.Abrir(), AlgoVaMalDePrueba.Trabajo, AlgoVaMalDePrueba.Personal);
        Escena("mal-sin-claude", p => p.Abrir(Idiomas.Con(T.Fallo_NoSeAbre, "Claude")));
        Escena("mal-claude", p =>
        {
            p.Abrir();
            p.Pulsar(T.Mal_QueLoMireClaude, T.Mal_SiCerrar);
        }, AlgoVaMalDePrueba.Trabajo);
        Escena("mal-informe", Informe);
        Escena("mal-enviado", p =>
        {
            Informe(p);
            p.Pulsar("Gmail", T.Mal_Listo);
        });
        Escena("mal-ocupado", p =>
        {
            Informe(p);
            p.Informe.Ocupado = 99;
            p.Pulsar("Gmail", T.Mal_Listo);
        });
        Escena("mal-github", p =>
        {
            Informe(p);
            p.Panel.Pulsar(T.Via_GitHub);
        });
        Escena("mal-cierre", p =>
        {
            p.SinContar = true;
            p.Panel.Vista.Refrescar();
        });
        Escena("mal-ajustes", p =>
        {
            p.Panel.Vista.AbrirAjustes();
            p.Panel.Vista.Ajustes!.MostrarIdioma();
        });
    }

    public static void DeLaAldea(Action<string, AldeaDePrueba> mirar, Tema tema = Tema.Claro)
    {
        using var a = new AldeaDePrueba(1280, 720, tema: tema, foto: new Instantanea([AlgoVaMalDePrueba.Personal]),
            conAcciones: new AccionesDelPanel { AlgoVaMal = _ => { }, CierreSinContar = () => true, DescartarCierre = () => { } });
        mirar("mal-aldea", a);
    }
}
