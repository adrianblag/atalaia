using Atalaia.Diorama;
using Atalaia.Motor;

namespace Atalaia.Aldea;

/// <summary>La época de la aldea. «Verano» es la de siempre: la que queda con «Aldea de temporada» apagada.</summary>
public enum Epoca { Navidad, Invierno, Primavera, Verano, Otono }

public static class Epocas
{
    /// <summary>La época de un día: Navidad del 8 de diciembre a Reyes; lo demás, por estaciones.</summary>
    public static Epoca De(DateOnly dia) => (dia.Month * 100 + dia.Day) switch
    {
        >= 1208 or <= 106 => Epoca.Navidad,
        <= 320 => Epoca.Invierno,
        <= 620 => Epoca.Primavera,
        <= 920 => Epoca.Verano,
        _ => Epoca.Otono,
    };

    /// <summary>La época como la llama el contrato (<c>seasons</c>) si tiene gorros, o null.</summary>
    public static string? ConGorros(this Epoca epoca, Contrato contrato)
    {
        var id = epoca.ToString().ToLowerInvariant();
        return contrato.Epocas.ContainsKey(id) ? id : null;
    }
}

internal enum TipoDeCasa { DosAguas, Hastial, Cupula }

internal enum FlorDeCasa { Azul, Rosa, Tojo, Brezo }

/// <summary>Lo pequeño que hay junto a la puerta.</summary>
internal enum EnserDeCasa { Lena, Tiestos, Barril }

/// <summary>Lo grande que hay al lado de la casa, si cabe.</summary>
internal enum VecinoDeCasa { Horreo, Pozo, Tendal, Pino, Arbol }

/// <summary>Las luces de una casa: encendidas (la app abierta), tenues (en segundo plano, sin sesiones) o apagadas (cerrada).</summary>
internal enum LucesDeCasa { Encendidas, Tenues, Apagadas }

/// <summary>Cómo está una cuenta, en una palabra, por orden de urgencia.</summary>
internal enum EstadoDeCasa { Espera, Limite, Trabajando, Libre, Duerme, Cerrada }

/// <summary>Cómo está el vigía en la torre cuando no señala a nadie.</summary>
internal enum EstadoDelVigia { Calma, Espera, Limite, Duerme }

/// <summary>Cómo es una casa. <c>Chimenea</c>: −1 a la izquierda, 1 a la derecha, 0 sin ella. <c>Pintura</c>: clara, oscura y luz.</summary>
internal sealed record DisenoDeCasa(TipoDeCasa Tipo, int Semilla, uint[] Pintura, FlorDeCasa Flor, EnserDeCasa Enser, VecinoDeCasa Vecino)
{
    public int Chimenea { get; init; }
    public bool Encalada { get; init; }
    public double Musgo { get; init; }
    public bool Buhardilla { get; init; }
    public bool Hiedra { get; init; }
    public bool Campana { get; init; }
    public bool Gato { get; init; }
    public uint[]? Cupula { get; init; }

    /// <summary>Las ocho casas, cada una distinta y todas de la misma familia. Las de cúpula son los observatorios de las cuentas de Google.</summary>
    public static IReadOnlyList<DisenoDeCasa> Todas { get; } =
    [
        new(TipoDeCasa.DosAguas, 3, [0x4B8F74, 0x35705A, 0x7DB89A], FlorDeCasa.Azul, EnserDeCasa.Lena, VecinoDeCasa.Horreo) { Chimenea = 1, Musgo = 0.1 },
        new(TipoDeCasa.Hastial, 8, [0x4C78B8, 0x365A93, 0x83A8DC], FlorDeCasa.Rosa, EnserDeCasa.Tiestos, VecinoDeCasa.Pozo) { Chimenea = -1, Encalada = true },
        new(TipoDeCasa.DosAguas, 5, [0x8A68A8, 0x6A4C88, 0xB694CE], FlorDeCasa.Brezo, EnserDeCasa.Tiestos, VecinoDeCasa.Tendal) { Chimenea = 1, Buhardilla = true, Hiedra = true, Gato = true },
        new(TipoDeCasa.Cupula, 11, [0x3F6FB5, 0x2C5190, 0x7BA3DE], FlorDeCasa.Azul, EnserDeCasa.Barril, VecinoDeCasa.Pino),
        new(TipoDeCasa.DosAguas, 6, [0xB9503F, 0x8E3A30, 0xDE8069], FlorDeCasa.Tojo, EnserDeCasa.Barril, VecinoDeCasa.Horreo) { Chimenea = -1, Encalada = true, Buhardilla = true },
        new(TipoDeCasa.Hastial, 4, [0xD09A3A, 0xA67424, 0xEFC26A], FlorDeCasa.Rosa, EnserDeCasa.Tiestos, VecinoDeCasa.Arbol) { Chimenea = 1, Campana = true },
        new(TipoDeCasa.DosAguas, 9, [0x3F8A96, 0x2C6873, 0x7ABAC2], FlorDeCasa.Brezo, EnserDeCasa.Lena, VecinoDeCasa.Arbol) { Chimenea = -1, Musgo = 0.22, Hiedra = true },
        new(TipoDeCasa.Cupula, 13, [0x5B6FA8, 0x43548A, 0x8E9FD0], FlorDeCasa.Tojo, EnserDeCasa.Lena, VecinoDeCasa.Pino) { Cupula = [0x9AD0B8, 0x63A892, 0x458473, 0x336457] },
    ];
}

/// <summary>Una cuenta tal como la necesita la aldea: sin textos, solo lo que cambia el dibujo.</summary>
/// <param name="Corto">El nombre corto, para el letrero de la torre.</param>
/// <param name="Trabajando">Cuántas sesiones trabajan (el humo).</param>
/// <param name="Sesiones">Cuántas sesiones tiene (el alto del cartel).</param>
/// <param name="DeGoogle">Las luces de su puerta son azules, como las de Arco.</param>
/// <param name="HaTerminado">Si alguna sesión acaba de terminar.</param>
internal sealed record Vecina(string Id, string Corto, DisenoDeCasa Diseno, EstadoDeCasa Estado, LucesDeCasa Luces, int Trabajando, int Sesiones,
    bool DeGoogle, string Sala, EstadoDeSala EnSala, bool HaTerminado);

/// <summary>Los puntos de una casa donde ocurre lo vivo o hay luz.</summary>
internal sealed class PuntosDeCasa
{
    /// <summary>Esquina de su habitación (56 × 36).</summary>
    public int Rx { get; init; }
    public int Ry { get; init; }

    /// <summary>La fachada: de X0 a X1, y su alero (YE; sin piso de arriba, el mismo que YB).</summary>
    public int X0 { get; init; }
    public int X1 { get; init; }
    public int YE { get; init; }
    public int YB { get; init; }

    public int Cumbre { get; set; }
    public (int X, int Y)? Chimenea { get; set; }
    public (int X, int Y)? Ventana { get; set; }
    public (int X, int Y)? Oculo { get; set; }
    public (int X, int Y)? Farol { get; set; }
    public List<(int X, int Y, int Radio)> Altas { get; } = [];
}

/// <summary>A quién mira el vigía: el punto de la escena, y si es porque te espera o porque acaba de terminar.</summary>
internal sealed record Mirada(Parcela Casa, bool Espera, int X, int Y);
