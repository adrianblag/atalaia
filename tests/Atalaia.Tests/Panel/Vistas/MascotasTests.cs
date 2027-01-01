using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Atalaia.Ajustes;
using Atalaia.Diorama;
using Atalaia.Idioma;
using Atalaia.Mascotas;
using Atalaia.Panel.Vistas;
using Atalaia.Panel.Vistas.Primitivas;
using Atalaia.Tests.Motor;
using Atalaia.Tests.VentanaGrande;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>Elegir mascota y hacerse la suya: qué se guarda, a dónde se vuelve, el teclado y el aviso a quien viene de antes.</summary>
public class MascotasTests
{
    private static LibreriaDeMascotas Libreria => MotorDePrueba.Contrato.Mascotas;

    private static AjustesGenerales General(PanelDePrueba p) => p.Almacen.Actuales.General;

    private static void EnLaGaleria(Action<PanelDePrueba, VistaMascotas> probar) => HiloSta.Ejecutar(() =>
    {
        using var p = EscenasDeMascotas.Panel();
        p.Vista.AbrirAjustes();
        p.Asentar();
        p.Pulsar(T.Ajustes_Cambiar, p.Vista.Ajustes);
        Assert.True(p.Vista.MascotasAbiertas);
        probar(p, p.Vista.Mascotas!);
    });

    private static void Pulsar(PanelDePrueba p, string id)
    {
        AyudasDeVistas.Pulsar(p.Vista.Mascotas!.Casillas.First(c => c.Tag as string == id));
        p.Asentar();
    }

    private static string? Puesta(VistaMascotas v) => v.Casillas.Single(c => c.Elegida).Tag as string;

    [Fact]
    public void Todo_lo_que_se_elige_tiene_nombre_en_los_dos_idiomas()
    {
        var B = Libreria.Creador;
        string[] claves =
        [
            .. Libreria.Orden.Append(AjustesGenerales.AMedida).SelectMany(id => new[] { "Mascota_" + id, "Mascota_Frase_" + id }),
            .. Personaje.Apartados.Append("skin").Select(a => "Creador_Apartado_" + a),
            .. B.Apartados.SelectMany(a => a.Value.Orden.Select(p => $"Creador_{a.Key}_{p}")),
            .. B.OrdenDeColores.Values.SelectMany(c => c).Distinct().Select(c => "Color_" + c),
        ];
        foreach (var cultura in new[] { CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo("en") })
        {
            var textos = T.ResourceManager.GetResourceSet(cultura, createIfNotExists: true, tryParents: false)!;
            Assert.Equal([], claves.Where(c => textos.GetString(c) is not { Length: > 0 }));
        }
    }

    [Fact]
    public void Elegir_una_se_guarda_y_la_oficial_es_la_de_fabrica() => EnLaGaleria((p, v) =>
    {
        Assert.Equal(Libreria.Orden.Length + 1, v.Casillas.Count());
        Assert.Equal("moucho", Puesta(v));
        Pulsar(p, "meiga");
        Assert.Equal(("meiga", "meiga"), (General(p).Mascota, Puesta(v)));
        Assert.Contains(VistaMascotas.Textos.Frase("meiga"), p.Textos(v));
        Pulsar(p, "moucho");
        Assert.Equal((null, "moucho"), (General(p).Mascota, Puesta(v)));
        // Una que ya no existe es la oficial
        p.Almacen.Cambiar(a => a with { General = a.General with { Mascota = "dragon" } });
        p.Asentar();
        Assert.Equal("moucho", Puesta(v));
    });

    [Fact]
    public void La_de_a_medida_abre_el_creador_y_cada_pieza_se_guarda() => EnLaGaleria((p, v) =>
    {
        Pulsar(p, AjustesGenerales.AMedida);
        Assert.True(v.Creando);
        Assert.Equal((AjustesGenerales.AMedida, Libreria.Creador.DeSerie[Creador.Inicio]), (General(p).Mascota, General(p).Personaje));
        p.Pulsar(T.Creador_Pelo, v);
        Pulsar(p, "cresta");
        Pulsar(p, "rosa");
        Assert.Equal(("cresta", "rosa"), (General(p).Personaje!.Pelo, General(p).Personaje!.ColorDelPelo));
        // Sin sombrero no hay color que elegir, y una corona es siempre de oro o de lo que traiga su dibujo
        p.Pulsar(T.Creador_Sombrero, v);
        Assert.DoesNotContain(v.Casillas, c => c is CasillaDeColor);
        Pulsar(p, "gorra");
        Assert.Equal(Libreria.Creador.OrdenDeColores["hat"].Length, v.Casillas.Count(c => c is CasillaDeColor));
        p.Pulsar(T.Creador_Empezar, v);
        Assert.Equal(Libreria.Creador.DeSerie[Creador.Inicio], General(p).Personaje);
        p.Pulsar(T.Pasos_Listo, v);
        Assert.False(v.Creando);
        Assert.Equal(AjustesGenerales.AMedida, Puesta(v));
        // Con otra de guardia, el personaje sigue guardado para cuando se vuelva a él
        var suyo = General(p).Personaje;
        Pulsar(p, "faro");
        Assert.Equal(("faro", suyo), (General(p).Mascota, General(p).Personaje));
    });

    /// <summary>Los colores de un apartado salen si cambiarlos se nota en el dibujo, y solo entonces.</summary>
    [Fact]
    public void Cada_color_se_ofrece_si_se_nota() => EnLaGaleria((p, v) =>
    {
        var B = Libreria.Creador;
        uint[] Dibujo(Personaje quien)
        {
            var m = Taller.Elegir(MotorDePrueba.Contrato, AjustesGenerales.AMedida, quien);
            return [.. Taller.Pose(m.Figura, PoseDeMascota.Base, null).Filas.SelectMany(f => f).Select(c => c == '.' ? 0 : m.Colores[c])];
        }
        Pulsar(p, AjustesGenerales.AMedida);
        foreach (var (pestana, apartados) in new (string, string[])[] { (T.Creador_Sombrero, ["hat"]), (T.Creador_Ropa, ["top", "bottom"]), (T.Creador_Accesorio, ["extra"]) })
        {
            p.Pulsar(pestana, v);
            foreach (var apartado in apartados)
                foreach (var pieza in B.Apartados[apartado].Orden)
                {
                    p.Almacen.Cambiar(a => a with { General = a.General with { Personaje = a.General.Personaje!.Con(apartado, pieza) } });
                    p.Asentar();
                    var quien = General(p).Personaje!;
                    var seNota = apartados.Count(a => B.OrdenDeColores[a].Select(c => string.Join(',', Dibujo(quien.ConColor(a, c)))).Distinct().Count() > 1);
                    Assert.Equal((apartado, pieza, seNota * B.OrdenDeColores[apartado].Length), (apartado, pieza, v.Casillas.Count(c => c is CasillaDeColor)));
                }
        }
    });

    [Fact]
    public void Al_azar_sale_siempre_uno_que_existe() => EnLaGaleria((p, v) =>
    {
        Pulsar(p, AjustesGenerales.AMedida);
        v.Azar = new Random(7);
        var vistos = new HashSet<Personaje>();
        for (var i = 0; i < 40; i++)
        {
            v.AlAzar();
            var quien = General(p).Personaje!;
            Assert.Equal(quien, Libreria.Creador.Ajustar(quien));
            vistos.Add(quien);
        }
        Assert.Equal(40, vistos.Count);
    });

    [Fact]
    public void Escape_vuelve_del_creador_a_la_galeria_y_de_ella_a_Ajustes() => EnLaGaleria((p, v) =>
    {
        Pulsar(p, AjustesGenerales.AMedida);
        AyudasDeVistas.Pulsar(v.Atras);
        p.Asentar();
        Assert.False(v.Creando);
        Assert.True(p.Vista.MascotasAbiertas);
        p.Escape();
        Assert.True(p.Vista.AjustesAbiertos);
        Assert.Contains(VistaMascotas.Textos.Nombre(AjustesGenerales.AMedida), p.Textos(p.Vista.Ajustes));
        p.Escape();
        Assert.False(p.Vista.AjustesAbiertos);
    });

    [Fact]
    public void El_teclado_pasa_por_todo_lo_que_se_ve() => EnLaGaleria((p, v) =>
    {
        void Todo()
        {
            var filas = v.FilasDeTeclado().SelectMany(f => f).ToList();
            Assert.Equal(filas.Count, filas.Distinct().Count());
            // De las pestañas, solo la elegida: las demás van con ←/→
            Assert.Equal(AyudasDeVistas.Descendientes<BotonPixel>(v).Where(b => AyudasDeVistas.SeVe(b) && b.IsTabStop).ToHashSet(), [.. filas.Cast<BotonPixel>()]);
        }
        Todo();
        Assert.Equal([1, 5, 5, 4], v.FilasDeTeclado().Select(f => f.Count));
        Pulsar(p, AjustesGenerales.AMedida);
        foreach (var pestana in new[] { T.Creador_Cara, T.Creador_Pelo, T.Creador_Sombrero, T.Creador_Ropa, T.Creador_Accesorio })
        {
            p.Pulsar(pestana, v);
            Todo();
        }
    });

    [Fact]
    public void A_quien_viene_de_antes_se_le_dice_una_vez() => HiloSta.Ejecutar(() =>
    {
        using var p = EscenasDeMascotas.Panel();
        void Antes(Func<AjustesGenerales, AjustesGenerales> cambio)
        {
            p.Almacen.Cambiar(a => a with { General = cambio(a.General with { MascotaVista = false, Mascota = null }) });
            p.Mostrar();
        }
        Assert.False(p.HayBoton(T.MascotaNueva_Elegir));
        Antes(g => g);
        // Con otra pantalla abierta no estorba
        p.Vista.AbrirAjustes();
        p.Asentar();
        Assert.False(p.HayBoton(T.MascotaNueva_Elegir));
        p.Escape();
        Assert.True(p.HayBoton(T.MascotaNueva_Elegir));
        p.Pulsar(T.MascotaNueva_Dejar);
        Assert.False(p.HayBoton(T.MascotaNueva_Elegir));
        Assert.True(General(p).MascotaVista);

        Antes(g => g);
        p.Pulsar(T.MascotaNueva_Elegir);
        Assert.True(p.Vista.MascotasAbiertas && General(p).MascotaVista);
        p.Escape();
        Assert.False(p.Vista.MascotasAbiertas || p.Vista.AjustesAbiertos || p.HayBoton(T.MascotaNueva_Elegir));
    });

    private static bool ConElFoco(UIElement? e) => ReferenceEquals(Keyboard.FocusedElement, e);

    /// <summary>El aviso se va con el botón que tenía el foco: pasa a la primera tarjeta, que sin foco no van las flechas.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Al_irse_el_aviso_el_foco_va_a_las_tarjetas(bool elegir) => HiloSta.Ejecutar(() =>
    {
        using var p = EscenasDeMascotas.Panel();
        p.Almacen.Cambiar(a => a with { General = a.General with { MascotaVista = false } });
        p.Mostrar();
        var boton = p.Boton(elegir ? T.MascotaNueva_Elegir : T.MascotaNueva_Dejar);
        Assert.True(boton.Focus() && ConElFoco(boton));
        AyudasDeVistas.Pulsar(boton);
        p.Asentar();
        if (elegir)
        {
            Assert.True(ConElFoco(p.Vista.Mascotas!.Atras));
            p.Escape();
        }
        Assert.True(ConElFoco(p.Vista.Tarjetas.First().Nombre));
    });

    [Fact]
    public void De_los_primeros_pasos_a_Ajustes_a_las_mascotas_y_vuelta() => HiloSta.Ejecutar(() =>
    {
        using var p = EscenasDeMascotas.Panel();
        p.Vista.AbrirPrimerosPasos();
        p.Asentar();
        p.Vista.AbrirAjustes();
        p.Vista.AbrirMascotas();
        p.Asentar();
        p.Escape();
        Assert.True(p.Vista.AjustesAbiertos);
        p.Escape();
        Assert.True(p.Vista.PrimerosPasosAbiertos);
    });

    [Fact]
    public void De_Algo_va_mal_se_vuelve_a_las_mascotas() => HiloSta.Ejecutar(() =>
    {
        using var mal = new AlgoVaMalDePrueba();
        var p = mal.Panel;
        p.Vista.AbrirAjustes();
        p.Vista.AbrirMascotas();
        p.Asentar();
        p.Vista.AbrirAlgoVaMal("");
        p.Asentar();
        Assert.True(p.Vista.AlgoVaMalAbierto);
        p.Escape();
        Assert.True(p.Vista.MascotasAbiertas);
        p.Escape();
        Assert.True(p.Vista.AjustesAbiertos);
    });

    [Fact]
    public void Si_llega_la_epoca_con_la_pantalla_abierta_se_ponen_el_gorro() => HiloSta.Ejecutar(() =>
    {
        using var p = EscenasDeMascotas.Panel(ahora: new DateTimeOffset(2026, 12, 7, 23, 59, 0, TimeSpan.Zero));
        string Gorros() => string.Join(",", AyudasDeVistas.Descendientes<RetratoDeMascota>(p.Raiz).Where(AyudasDeVistas.SeVe).Select(r => r.Epoca ?? "sin gorro").Distinct());
        p.Vista.AbrirAjustes();
        p.Asentar();
        Assert.Equal("sin gorro", Gorros());
        p.Pasar(TimeSpan.FromMinutes(2));
        Assert.Equal("navidad", Gorros());
        p.Vista.AbrirMascotas();
        p.Asentar();
        Assert.Equal("navidad", Gorros());
        p.Pasar(TimeSpan.FromDays(30));
        Assert.Equal("sin gorro", Gorros());
    });

    /// <summary>Una pieza cambia solo lo suyo: lo que no cambia no se vuelve a pintar.</summary>
    [Fact]
    public void El_personaje_es_el_mismo_mientras_no_cambie() => EnLaGaleria((p, v) =>
    {
        Pulsar(p, AjustesGenerales.AMedida);
        var antes = v.Puesta.Mascota;
        p.Almacen.Cambiar(a => a with { General = a.General with { Terminado = !a.General.Terminado } });
        p.Asentar();
        Assert.Same(antes, v.Puesta.Mascota);
        p.Pulsar(T.Creador_Pelo, v);
        Pulsar(p, "cresta");
        Assert.NotSame(antes, v.Puesta.Mascota);
    });

    /// <summary>Casillas sin ancho propio, sin sitio o sin hueco: se reparten igual, sin fallar.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 0)]
    [InlineData(4, 47.995)]
    [InlineData(4, 300)]
    public void La_cuadricula_aguanta_cualquier_sitio(double hueco, double ancho) => HiloSta.Ejecutar(() =>
    {
        var c = new Cuadricula { Hueco = hueco, Maximo = 13 };
        for (var i = 0; i < 16; i++) c.Children.Add(new System.Windows.Controls.Border());
        c.Measure(new Size(ancho, double.PositiveInfinity));
        c.Arrange(new Rect(0, 0, ancho, 0));
        Assert.InRange(c.Columnas, 1, 13);
    });

    [Fact]
    public void Quien_empieza_ahora_no_ve_el_aviso() => HiloSta.Ejecutar(() =>
    {
        using var p = EscenasDeMascotas.Panel();
        p.Almacen.Cambiar(a => a with { General = a.General with { PrimerosPasos = false, MascotaVista = false } });
        p.Mostrar();
        Assert.True(p.Vista.PrimerosPasosAbiertos);
        p.Pulsar(T.Pasos_Saltar);
        p.Mostrar();
        Assert.False(p.HayBoton(T.MascotaNueva_Elegir));
    });
}
