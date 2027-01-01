using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Apariencia;
using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Mascotas;
using Atalaia.Motor;

namespace Atalaia.Tests.Panel.Vistas;

/// <summary>
/// Los recursos de una ventana del panel, como los pone la app: los diccionarios de Apariencia (colores del tema,
/// fuentes, movimiento y las medidas redondeadas a la escala de la ventana).
/// </summary>
public static class RecursosDePrueba
{
    /// <summary>El «Tamaño del texto» de Windows. Solo lo cambian pruebas que corren solas.</summary>
    public static double Letra { get; set; } = 1;

    public static ResourceDictionary Crear(Contrato contrato, Tema tema, double escala)
    {
        var d = new ResourceDictionary();
        d.MergedDictionaries.Add(RecursosDeTokens.Colores(contrato.Tokens, tema));
        d.MergedDictionaries.Add(RecursosDeTokens.Fijos(contrato.Tokens, Letra));
        d.MergedDictionaries.Add(RecursosDeTokens.Medidas(contrato.Tokens, escala));
        return d;
    }
}

/// <summary>
/// Doble del arte del motor: los glifos de verdad (sacados del contrato, como pide ESQUEMA §12) y, para las salas y el
/// mini Clawd, lo que dé <see cref="ImagenDeSala"/> (las capturas del boceto, en la herramienta de capturas) o una
/// imagen lisa del tamaño de la habitación.
/// </summary>
public sealed class ArteDePrueba(Contrato contrato) : IArteDelPanel
{
    private readonly ConcurrentDictionary<(string, int), Geometry> _geometrias = new();
    private readonly ConcurrentDictionary<(string, int, Tema), BitmapSource> _colores = new();

    /// <summary>La imagen de una sala para una P (id de sala, P, escala). Sin ella, una imagen lisa.</summary>
    public Func<string, int, double, BitmapSource?>? ImagenDeSala { get; set; }

    /// <summary>La imagen de la miniatura de la mascota para una P. Sin ella, una imagen lisa.</summary>
    public Func<int, double, BitmapSource?>? ImagenDeMini { get; set; }

    /// <summary>Las salas pedidas y aún vivas (para comprobar que las vistas las sueltan).</summary>
    public List<SalaDePrueba> Salas { get; } = [];

    public ISalaViva CrearSala(string sala, double escala, int? p = null)
    {
        var pp = p ?? EscalaPixel.P(escala);
        var h = contrato.Habitaciones[sala];
        var imagen = ImagenDeSala?.Invoke(sala, pp, escala) ?? Liso(h.Tamano.Ancho * pp, h.Tamano.Alto * pp, escala, Color.FromRgb(0x9C, 0xB8, 0xD8));
        var s = new SalaDePrueba(this, sala, imagen, h.Tamano.Ancho * pp / escala, h.Tamano.Alto * pp / escala);
        Salas.Add(s);
        return s;
    }

    public IArteVivo CrearMini(double escala)
    {
        var pose = contrato.Poses[IdsDeLaApp.PoseMini];
        var p = EscalaPixel.P(escala);
        var imagen = ImagenDeMini?.Invoke(p, escala) ?? Liso(pose.Caja.Ancho * p, pose.Caja.Alto * p, escala, Color.FromRgb(0xD7, 0x77, 0x57));
        return new SalaDePrueba(this, "mini", imagen, pose.Caja.Ancho * p / escala, pose.Caja.Alto * p / escala);
    }

    public IMiradorVivo CrearMirador(double escala, double anchoDip, int altoDeArte, MascotaMontada mascota, Epoca epoca)
    {
        var p = EscalaPixel.P(escala) + 1;
        var ancho = (int)(anchoDip * escala + 0.01) / p * p;
        return new MiradorDePrueba(this, Liso(ancho, altoDeArte * p, escala, Color.FromRgb(0x9C, 0xB8, 0xD8)), ancho / escala, altoDeArte * p / escala);
    }

    public BitmapSource Retrato(MascotaMontada mascota, PoseDeMascota pose, string? epoca, Tamano caja, (int X, int Y) pies, double escala) =>
        Liso(caja.Ancho * EscalaPixel.P(escala), caja.Alto * EscalaPixel.P(escala), escala, Color.FromRgb(0x4F, 0x6F, 0xC8));

    public BitmapSource Glifo(string id, double escala, Tema tema) => _colores.GetOrAdd((id, EscalaPixel.P(escala), tema), k =>
    {
        var g = contrato.Glifos[id];
        var paleta = contrato.Paletas[g.Paleta!];
        return Pintar(g, k.Item2, escala, c => paleta.TryGetColor(c, out var par) ? par.De(tema).Bgra32 : 0u);
    });

    public BitmapSource Glifo(string id, double escala, Color color) =>
        Pintar(contrato.Glifos[id], EscalaPixel.P(escala), escala, c => c == '#' ? 0xFF000000u | (uint)color.R << 16 | (uint)color.G << 8 | color.B : 0u);

    public Geometry GeometriaDeGlifo(string id, double escala) => _geometrias.GetOrAdd((id, EscalaPixel.P(escala)), k =>
    {
        var g = contrato.Glifos[id];
        var lado = k.Item2 / escala;
        var geo = new StreamGeometry();
        using (var c = geo.Open())
            for (var y = 0; y < g.Caja.Alto; y++)
                for (var x = 0; x < g.Caja.Ancho;)
                {
                    if (g.Filas[y][x] != '#') { x++; continue; }
                    var x0 = x;
                    while (x < g.Caja.Ancho && g.Filas[y][x] == '#') x++;
                    // Un rectángulo por tramo de la fila, en múltiplos de P / escala.
                    c.BeginFigure(new Point(x0 * lado, y * lado), true, true);
                    c.LineTo(new Point(x * lado, y * lado), true, false);
                    c.LineTo(new Point(x * lado, (y + 1) * lado), true, false);
                    c.LineTo(new Point(x0 * lado, (y + 1) * lado), true, false);
                }
        geo.Freeze();
        return geo;
    });

    public Size TamanoDeGlifo(string id, double escala)
    {
        var g = contrato.Glifos[id];
        var p = EscalaPixel.P(escala);
        return new Size(g.Caja.Ancho * p / escala, g.Caja.Alto * p / escala);
    }

    private static BitmapSource Pintar(Glifo g, int p, double escala, Func<char, uint> color)
    {
        int w = g.Caja.Ancho * p, h = g.Caja.Alto * p;
        var px = new uint[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                px[y * w + x] = color(g.Filas[y / p][x / p]);
        var b = BitmapSource.Create(w, h, 96 * escala, 96 * escala, PixelFormats.Bgra32, null, px, w * 4);
        b.Freeze();
        return b;
    }

    private static BitmapSource Liso(int w, int h, double escala, Color c)
    {
        var px = new uint[w * h];
        Array.Fill(px, 0xFF000000u | (uint)c.R << 16 | (uint)c.G << 8 | c.B);
        var b = BitmapSource.Create(w, h, 96 * escala, 96 * escala, PixelFormats.Bgra32, null, px, w * 4);
        b.Freeze();
        return b;
    }

    /// <summary>El mirador del doble: una imagen lisa, como las salas.</summary>
    public sealed class MiradorDePrueba(ArteDePrueba arte, ImageSource imagen, double ancho, double alto) : SalaDePrueba(arte, "mirador", imagen, ancho, alto), IMiradorVivo
    {
        public void Poner(MascotaMontada mascota, Epoca epoca, bool posa = false) { }

        public void Saludar() { }
    }

    /// <summary>Una sala del doble: guarda la última cuenta que le llegó y si se ha soltado.</summary>
    public class SalaDePrueba(ArteDePrueba arte, string sala, ImageSource imagen, double ancho, double alto) : ISalaViva
    {
        public string Sala { get; } = sala;
        public ImageSource Imagen { get; } = imagen;
        public double AnchoDip { get; } = ancho;
        public double AltoDip { get; } = alto;
        public bool Visible { get; set; }
        public bool Soltada { get; private set; }
        public Cuenta? Cuenta { get; private set; }

        public void Cambiar(Cuenta cuenta) => Cuenta = cuenta;

        public void Cambiar(EstadoDeSala estado) { }

        public void Dispose()
        {
            Soltada = true;
            arte.Salas.Remove(this);
        }
    }
}
