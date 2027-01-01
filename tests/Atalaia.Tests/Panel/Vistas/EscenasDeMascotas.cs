using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Idioma;
using Atalaia.Panel.Vistas;
using Atalaia.Tests.VentanaGrande;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>La elección de mascota en el panel de prueba: el aviso, la fila de Ajustes, la galería y las pestañas del creador.</summary>
internal static class EscenasDeMascotas
{
    /// <summary>Un día sin gorros, a mediodía, y uno de Navidad, de noche.</summary>
    public static readonly DateTimeOffset Otono = new(2026, 12, 3, 12, 41, 0, TimeSpan.Zero), Navidad = new(2026, 12, 24, 22, 15, 0, TimeSpan.Zero);

    public static PanelDePrueba Panel(Tema tema = Tema.Claro, double escala = 1, DateTimeOffset? ahora = null)
    {
        var p = new PanelDePrueba(new AccionesDelPanel { AbrirCuenta = _ => { }, AbrirVentanaGrande = () => { } },
            [AlgoVaMalDePrueba.Trabajo, AlgoVaMalDePrueba.Personal], tema: tema, escala: escala, ahora: ahora ?? Otono);
        p.Mostrar();
        return p;
    }

    public static void Todas(Action<string, PanelDePrueba> mirar, Tema tema = Tema.Claro, double escala = 1)
    {
        foreach (var (epoca, ahora) in ((string, DateTimeOffset)[])[("", Otono), ("-navidad", Navidad)])
        {
            using var p = Panel(tema, escala, ahora);
            p.Almacen.Cambiar(a => a with { General = a.General with { MascotaVista = false } });
            p.Mostrar();
            mirar("mascota-aviso" + epoca, p);
            p.Vista.AbrirAjustes();
            p.Asentar();
            mirar("mascota-ajustes" + epoca, p);
            p.Vista.AbrirMascotas();
            p.Asentar();
            mirar("mascota-galeria" + epoca, p);
            p.Vista.Mascotas!.Elegir("medida");
            p.Asentar();
            foreach (var (titulo, nombre) in ((string, string)[])[(T.Creador_Cara, "cara"), (T.Creador_Pelo, "pelo"), (T.Creador_Sombrero, "sombrero"), (T.Creador_Ropa, "ropa"), (T.Creador_Accesorio, "accesorio")])
            {
                p.Pulsar(titulo, p.Vista.Mascotas);
                mirar("mascota-" + nombre + epoca, p);
            }
        }
    }
}
