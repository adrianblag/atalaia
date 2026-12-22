using System.Diagnostics.CodeAnalysis;

namespace Atalaia.Tuberia;

/// <summary>Un mensaje recibido por la tubería: su tipo y unos datos opacos (por convención, JSON en UTF-8).</summary>
internal sealed record MensajeTuberia(string Tipo, ReadOnlyMemory<byte> Datos);

/// <summary>Los tipos de mensaje que conoce la app.</summary>
internal static class TiposDeMensaje
{
    /// <summary>De la segunda instancia a la primera: enseña el panel. Sin datos.</summary>
    public const string MostrarPanel = "mostrar-panel";

    /// <summary>Del desinstalador a la app abierta: sal en orden. Sin datos.</summary>
    public const string Salir = "salir";
}

/// <summary>
/// Formato v1 de los mensajes, pensado para un cliente mínimo que no parsea nada (el hook reenvía su stdin):
/// <code>
///   0-1  «AM» (0x41 0x4D)
///   2    versión (1)
///   3    n, el largo del tipo (1-64)
///   4…   el tipo, en ASCII: minúsculas, cifras y guiones sueltos («mostrar-panel»)
///   resto los datos, opacos
/// </code>
/// Un mensaje mide como mucho <see cref="TamanoMaximo"/> bytes. Lo que no cumple el formato se ignora.
/// El servidor contesta con un byte, <see cref="Aceptado"/> o <see cref="Rechazado"/>, y el cliente cierra al leerlo.
/// Sin dependencias del resto de la app: el hook de Antigravity puede enlazar este archivo.
/// </summary>
internal static class FormatoMensaje
{
    public const byte Version = 1;
    public const int TamanoMaximo = 64 * 1024;
    public const int TipoMaximo = 64;
    public const int Cabecera = 4;

    /// <summary>Respuesta del servidor: el mensaje era válido y se ha entregado.</summary>
    public const byte Aceptado = 1;

    /// <summary>Respuesta del servidor: el mensaje no cumplía el formato y se ha ignorado.</summary>
    public const byte Rechazado = 0;

    private const byte Marca0 = (byte)'A';
    private const byte Marca1 = (byte)'M';

    public static byte[] Escribir(string tipo, ReadOnlySpan<byte> datos)
    {
        if (!TipoValido(tipo)) throw new ArgumentException($"Tipo de mensaje no válido: «{tipo}»", nameof(tipo));
        var total = Cabecera + tipo.Length + datos.Length;
        if (total > TamanoMaximo) throw new ArgumentException($"El mensaje mide {total} bytes y el máximo es {TamanoMaximo}", nameof(datos));
        var bytes = new byte[total];
        bytes[0] = Marca0;
        bytes[1] = Marca1;
        bytes[2] = Version;
        bytes[3] = (byte)tipo.Length;
        for (var i = 0; i < tipo.Length; i++) bytes[Cabecera + i] = (byte)tipo[i];
        datos.CopyTo(bytes.AsSpan(Cabecera + tipo.Length));
        return bytes;
    }

    /// <summary>Lee un mensaje entero. Si no vale, da el motivo (para el registro; nunca el contenido).</summary>
    public static bool TryLeer(ReadOnlySpan<byte> bytes, [NotNullWhen(true)] out MensajeTuberia? mensaje, [NotNullWhen(false)] out string? motivo)
    {
        mensaje = null;
        if (bytes.Length > TamanoMaximo) { motivo = $"demasiado grande ({bytes.Length} bytes)"; return false; }
        if (bytes.Length < Cabecera + 1) { motivo = $"demasiado corto ({bytes.Length} bytes)"; return false; }
        if (bytes[0] != Marca0 || bytes[1] != Marca1) { motivo = "sin la marca «AM»"; return false; }
        if (bytes[2] != Version) { motivo = $"versión {bytes[2]} desconocida (se espera {Version})"; return false; }
        int n = bytes[3];
        if (n is < 1 or > TipoMaximo || bytes.Length < Cabecera + n) { motivo = $"largo de tipo no válido ({n})"; return false; }
        var crudo = bytes.Slice(Cabecera, n);
        var letras = new char[n];
        for (var i = 0; i < n; i++) letras[i] = (char)crudo[i];
        var tipo = new string(letras);
        if (!TipoValido(tipo)) { motivo = "tipo con caracteres no válidos"; return false; }
        mensaje = new MensajeTuberia(tipo, bytes[(Cabecera + n)..].ToArray());
        motivo = null;
        return true;
    }

    // ^[a-z0-9]+(-[a-z0-9]+)*$, sin expresión regular para que el hook no la cargue.
    public static bool TipoValido(string tipo)
    {
        if (tipo.Length is < 1 or > TipoMaximo || tipo[0] == '-' || tipo[^1] == '-') return false;
        for (var i = 0; i < tipo.Length; i++)
        {
            var c = tipo[i];
            if (c == '-') { if (tipo[i - 1] == '-') return false; continue; }
            if (c is not ((>= 'a' and <= 'z') or (>= '0' and <= '9'))) return false;
        }
        return true;
    }
}
