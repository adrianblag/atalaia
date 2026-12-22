using Atalaia.Diorama;

namespace Atalaia.Tests.Diorama;

public class ContratoTests
{
    private static readonly Contrato C = CargadorDiorama.CargarContrato();

    [Fact]
    public void El_contrato_incrustado_carga_y_valida()
    {
        Assert.Equal(2, C.Version);
        Assert.Equal(["despacho", "dormitorio", "espacio", "estudio"], C.Habitaciones.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["arco", "clawd"], C.Ocupantes.Keys.Order(StringComparer.Ordinal));
        Assert.Empty(ValidadorContrato.Validar(C));
    }

    [Fact]
    public void Colores_por_tema()
    {
        var ficha = C.Tokens.Colores["ficha-espera-fondo"];
        Assert.True(ficha.EsPar);
        Assert.Equal(Rgb.Parse("#F4C04E"), ficha.De(Tema.Claro));
        Assert.Equal(Rgb.Parse("#FFD97C"), ficha.De(Tema.Oscuro));
        Assert.Equal("[#F4C04E, #FFD97C]", ficha.ToString());

        var contorno = C.Paletas["clawd"]['o'];
        Assert.False(contorno.EsPar);
        Assert.Equal(new Rgb(0x4A, 0x1D, 0x10), contorno.De(Tema.Oscuro));
        Assert.Equal(0xFF4A1D10u, contorno.Claro.Bgra32);
        Assert.Equal("cehos", new string([.. C.Paletas["clawd"].Caracteres]));
        Assert.False(C.Paletas["clawd"].Contiene('.'));

        Assert.Equal(Rgb.Parse("#1F1F21"), C.Bandeja.ColoresBarra[Barra.Oscuro]);
    }

    [Fact]
    public void Movimiento()
    {
        var parpadeo = C.Tokens.Movimientos["espera-parpadeo"];
        Assert.Equal((1200, 1, 3), (parpadeo.Ms, parpadeo.Pasos, parpadeo.Repeticiones));
        Assert.Equal(TimeSpan.FromMilliseconds(1200), parpadeo.Duracion);
        var boton = C.Tokens.Movimientos["boton"];
        Assert.Equal((150, 0, 1), (boton.Ms, boton.Pasos, boton.Repeticiones));
    }

    [Fact]
    public void Poses_y_sprites()
    {
        var mini = C.Poses[IdsDeLaApp.PoseMini];
        Assert.Equal(6, mini.Fps);
        Assert.False(mini.UnaVez);
        Assert.Null(mini.Despues);
        Assert.Equal(new Tamano(11, 7), mini.Caja);
        Assert.Equal(16, mini.Secuencia.Length);

        var salto = C.Poses["clawd.terminado"];
        Assert.True(salto.UnaVez);
        Assert.Equal(EstadoOcupante.Libre, salto.Despues);
        Assert.Equal(salto.Secuencia.Length - 1, salto.Quieto);

        var sprite = C.Sprites["arco.base"];
        Assert.Equal("arco", sprite.Paleta);
        Assert.Equal(sprite.Filas[0].Length, sprite.Ancho);
    }

    [Fact]
    public void Enums_como_claves_y_valores()
    {
        Assert.Equal(6, C.Ocupantes["clawd"].Estados.Count);
        Assert.Equal(Plano.Detras, C.Ocupantes["clawd"].Estados[EstadoOcupante.Trabajando][0].Plano);

        var estudio = C.Habitaciones["estudio"];
        Assert.Equal(4, estudio.Huecos[0].Luces.Count);
        Assert.Equal("clawd.ambar", estudio.Huecos[0].Luces[Luz.Ambar].Iluminacion["clawd"]);
        Assert.Equal(3, estudio.Ventanas[0].Cielos.Count);
        Assert.Equal(new Tamano(56, 36), estudio.Tamano);

        var lampara = estudio.Parches[2].Cuando!;
        Assert.Equal([Cielo.Atardecer, Cielo.Noche], lampara.Cielos!.Value.AsEnumerable());
        Assert.Null(lampara.Temas);
        Assert.True(lampara.Cumple(Tema.Oscuro, Cielo.Noche, EstadoSala.Activa));
        Assert.False(lampara.Cumple(Tema.Oscuro, Cielo.Dia, EstadoSala.Activa));
        Assert.False(lampara.Cumple(Tema.Claro, Cielo.Noche, EstadoSala.Durmiendo));

        Assert.Equal(Luz.Ambar, C.Composicion.LuzPorEstado[EstadoOcupante.Espera]);
        Assert.Equal([EstadoOcupante.Espera, EstadoOcupante.Trabajando, EstadoOcupante.Terminado, EstadoOcupante.Libre], C.Composicion.Prioridad.AsEnumerable());
        Assert.Equal("bandeja.16.claro.espera", C.Bandeja.Pose(16, Barra.Claro, EstadoIcono.Espera));
        Assert.Equal("bandeja.28.oscuro.terminado", C.Bandeja.Pose(28, Barra.Oscuro, EstadoIcono.Terminado));
        Assert.Null(C.Bandeja.Pose(36, Barra.Claro, EstadoIcono.Reposo));
        Assert.Equal("light", Tema.Claro.ComoJson());
        Assert.Equal("back", Plano.Detras.ComoJson());
    }

    [Fact]
    public void Horario_del_cielo()
    {
        Assert.Equal([Cielo.Dia, Cielo.Atardecer, Cielo.Noche], C.HorarioCielo.Nombres.AsEnumerable());
        Assert.Equal(new TimeOnly(8, 36), C.HorarioCielo.Meses[0].Salida);
        Assert.Equal(new TimeOnly(20, 45), C.HorarioCielo.Meses[6].Puesta);
        Assert.Equal((30, 20), (C.HorarioCielo.Alba.Antes, C.HorarioCielo.Alba.Despues));
    }

    [Fact]
    public void Habitaciones_de_cada_ocupante()
    {
        Assert.Equal(["despacho", "dormitorio", "estudio"], C.HabitacionesDe("clawd").AsEnumerable());
        Assert.Equal(["espacio"], C.HabitacionesDe("arco").AsEnumerable());
        Assert.Empty(C.HabitacionesDe("nadie"));
    }

    [Fact]
    public void La_tabla_P_del_contrato_cuadra_con_la_de_la_app()
    {
        Assert.Equal(8, C.Pixel.Tabla.Length);
        foreach (var fila in C.Pixel.Tabla) Assert.Equal(fila.P, EscalaPixel.P(fila.Escala));
    }

    [Fact]
    public void Claves_de_recurso()
    {
        Assert.Equal("TextoSuave", NombresDeRecurso.Pascal("texto-suave"));
        Assert.Equal("Color.FichaEsperaFondo", NombresDeRecurso.Color("ficha-espera-fondo"));
        Assert.Equal("Brush.TextoSuave", NombresDeRecurso.Pincel("texto-suave"));
        Assert.Equal("Fuente.Cifra.Tamano", NombresDeRecurso.FuenteTamano("cifra"));
        Assert.Equal("Medida.PanelAncho", NombresDeRecurso.Medida("panel-ancho"));
        Assert.Equal("Pixel.TarjetaMarco", NombresDeRecurso.Pixel("tarjeta-marco"));
        Assert.Equal("Movimiento.EsperaParpadeo", NombresDeRecurso.Movimiento("espera-parpadeo"));
    }

    [Fact]
    public void La_app_conoce_todos_los_tokens_del_contrato()
    {
        // Si el diseño añade un token, que alguien decida si la app lo usa (IdsDeLaApp). Los «muestra-*» son del boceto.
        static IEnumerable<string> Nuevos<T>(IReadOnlyDictionary<string, T> d, IEnumerable<string> conocidos) =>
            d.Keys.Except(conocidos).Where(k => !k.StartsWith("muestra-", StringComparison.Ordinal));
        var t = C.Tokens;
        Assert.Empty(Nuevos(t.Colores, IdsDeLaApp.Colores));
        Assert.Empty(Nuevos(t.Fuentes, IdsDeLaApp.Fuentes));
        Assert.Empty(Nuevos(t.Medidas, IdsDeLaApp.Medidas));
        Assert.Empty(Nuevos(t.Pixeles, IdsDeLaApp.Pixeles));
        Assert.Empty(Nuevos(t.Movimientos, IdsDeLaApp.Movimientos));
        Assert.Empty(C.Glifos.Keys.Except(IdsDeLaApp.Glifos));
    }
}
