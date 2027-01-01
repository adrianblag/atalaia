using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atalaia.Aldea;
using Atalaia.Diorama;
using Atalaia.Estado;
using Atalaia.Mascotas;

namespace Atalaia.Motor;

/// <summary>
/// Lo que el panel (interfaz) pide al motor: las salas vivas, la miniatura de la mascota y los glifos, todo a la escala P de su
/// ventana. La implementación de la app es <see cref="MotorDelDiorama"/>; en las pruebas de la interfaz, un doble.
/// Todo en el hilo de la interfaz.
/// </summary>
public interface IArteDelPanel
{
    /// <summary>
    /// La sala de una cuenta a la escala de la ventana (<paramref name="escala"/> = ppp / 96). Con
    /// <paramref name="p"/>, otra P (las miniaturas de Ajustes usan <see cref="EscalaPixel.MediaP"/>). Sigue el tema del
    /// motor y el cielo de la hora. Hay que desecharla al quitarla de la vista.
    /// </summary>
    ISalaViva CrearSala(string sala, double escala, int? p = null);

    /// <summary>
    /// La miniatura de la mascota elegida (la de la cabecera), parpadeando, a la escala de la ventana. Sigue a la mascota y
    /// a la época: al cambiar puede medir otra cosa (<see cref="ArteVivo.Mostrar"/> lo sigue).
    /// </summary>
    IArteVivo CrearMini(double escala);

    /// <summary>
    /// Lo alto de la torre con una mascota de guardia, para elegirla en Ajustes: llena <paramref name="anchoDip"/> y mide
    /// <paramref name="altoDeArte"/> píxeles de arte, un punto más grandes que los del panel. Hay que desecharlo.
    /// </summary>
    IMiradorVivo CrearMirador(double escala, double anchoDip, int altoDeArte, MascotaMontada mascota, Epoca epoca);

    /// <summary>
    /// Una mascota en una pose, quieta, en una caja de <paramref name="caja"/> píxeles de arte a la escala de la ventana,
    /// con los pies en (x, y); lo que se sale, no se ve. Congelada.
    /// </summary>
    /// <param name="epoca">La del gorro (una de <c>seasons</c>), o null.</param>
    BitmapSource Retrato(MascotaMontada mascota, PoseDeMascota pose, string? epoca, Tamano caja, (int X, int Y) pies, double escala);

    /// <summary>
    /// Un glifo de color (<c>claude</c>, <c>antigravity</c>, <c>gemini</c>, <c>ficha-espera</c>, <c>ficha-limite</c>)
    /// a P píxeles físicos por píxel, con la paleta del tema. Congelado y en caché; mide <see cref="TamanoDeGlifo"/>.
    /// </summary>
    BitmapSource Glifo(string id, double escala, Tema tema);

    /// <summary>Un glifo monocromo pintado de <paramref name="color"/> (para cuando no vale la geometría). Congelado y en caché.</summary>
    BitmapSource Glifo(string id, double escala, Color color);

    /// <summary>
    /// Un glifo monocromo como geometría en DIP (un rectángulo por tramo, en múltiplos de P / escala), para rellenarla
    /// con el <c>Foreground</c> heredado: un <c>Path</c> con <c>Fill</c> enlazado y <c>RenderOptions.EdgeMode=Aliased</c>,
    /// colocado en píxel físico entero. Congelada y en caché.
    /// </summary>
    Geometry GeometriaDeGlifo(string id, double escala);

    /// <summary>Lo que mide un glifo en DIP a esa escala: caja × P / escala.</summary>
    System.Windows.Size TamanoDeGlifo(string id, double escala);
}

/// <summary>
/// Pixel art vivo: una sola <see cref="ImageSource"/> que el motor repinta en su sitio al cambiar de fotograma. Se
/// enseña en una sola <c>Image</c> de <see cref="AnchoDip"/> × <see cref="AltoDip"/> (o con <see cref="ArteVivo.Mostrar"/>).
/// </summary>
public interface IArteVivo : IDisposable
{
    /// <summary>
    /// Un mapa de bits de P × arte píxeles físicos, a 96 ppp: su tamaño natural no cuenta, la Image va de
    /// <see cref="AnchoDip"/> × <see cref="AltoDip"/> (así cada píxel cae en uno físico). Es siempre el mismo objeto,
    /// salvo que cambie de tamaño.
    /// Si la ventana cambia de escala (<c>DpiChanged</c>), se desecha el arte y se crea otro.
    /// </summary>
    ImageSource Imagen { get; }

    /// <summary>Ancho en DIP: píxeles de arte × P / escala (una sala, 112 DIP a 100 %, 134,4 a 125 %).</summary>
    double AnchoDip { get; }

    double AltoDip { get; }

    /// <summary>
    /// Si está a la vista. Lo que no se ve no se anima: el reloj ni lo cuenta ni lo repinta, y al volver a verse se
    /// repinta al momento. <see cref="ArteVivo.Mostrar"/> lo sigue solo con <c>IsVisibleChanged</c> de la Image.
    /// Empieza en true.
    /// </summary>
    bool Visible { get; set; }
}

/// <summary>El mirador de Ajustes: la torre con una mascota de guardia.</summary>
public interface IMiradorVivo : IArteVivo
{
    /// <summary>Quién hace la guardia y en qué época (sus gorros y la nieve de las almenas).</summary>
    /// <param name="posa">De frente y sin catalejo, para verla bien.</param>
    void Poner(MascotaMontada mascota, Epoca epoca, bool posa = false);

    /// <summary>Saluda un momento, como al pulsarla en la aldea.</summary>
    void Saludar();
}

/// <summary>Una sala viva: la habitación de una cuenta, compuesta según su estado (ESQUEMA §9).</summary>
public interface ISalaViva : IArteVivo
{
    /// <summary>El id de la habitación.</summary>
    string Sala { get; }

    /// <summary>El estado de la sala sacado de la cuenta (<see cref="EstadoDeSala.De"/>). Si no cambia nada, no repinta.</summary>
    void Cambiar(Cuenta cuenta);

    /// <summary>El estado de la sala, ya calculado (los <c>desde</c> en ms del reloj del motor).</summary>
    void Cambiar(EstadoDeSala estado);
}
