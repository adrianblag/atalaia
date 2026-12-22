using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Channels;

namespace Atalaia.Cuota;

/// <summary>
/// Lo que se habla con Claude Code mientras espera al navegador: de vuelta, el enlace que escribe por si no se ha abierto
/// solo; de ida, el código que da la página si no puede avisarle ella. Los dos son secretos de un solo uso: viven aquí
/// mientras dura el inicio, y ni el registro ni la pantalla los ven (el enlace solo se copia al portapapeles).
/// </summary>
public sealed partial class CanalDeInicio
{
    private const int TopeDeTexto = 64 * 1024;

    // El enlace, ya entero: con algo detrás que no puede ser suyo (llega a trozos).
    [GeneratedRegex(@"https://[^\s\p{C}""<>]+(?=[\s\p{C}""<>])")]
    private static partial Regex Direccion { get; }

    private static readonly string[] Suyos = ["claude.ai", "claude.com", "anthropic.com"];

    private readonly Lock _cerrojo = new();
    private readonly StringBuilder _texto = new();
    private readonly Channel<string> _entrada = Channel.CreateUnbounded<string>();
    private string? _enlace;

    /// <summary>El enlace para entrar; null si Claude Code aún no lo ha escrito o ya no espera.</summary>
    public string? Enlace
    {
        get { lock (_cerrojo) return _enlace; }
    }

    internal ChannelReader<string> Entrada => _entrada.Reader;

    /// <summary>Manda el código de la página. False si no puede serlo o Claude Code ya no espera.</summary>
    public bool Enviar(string? codigo)
    {
        var limpio = codigo?.Trim() ?? "";
        // Una sola línea: lo que siguiera a un salto lo leería como otra respuesta.
        return limpio.Length is > 0 and <= 4096 && !limpio.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) && _entrada.Writer.TryWrite(limpio);
    }

    /// <summary>Lo que va escribiendo Claude Code.</summary>
    internal void AlEscribir(string trozo)
    {
        lock (_cerrojo)
        {
            if (_texto.Length > TopeDeTexto) return;
            _texto.Append(trozo);
            var texto = _texto.ToString();
            _enlace ??= Direccion.Matches(texto).Select(m => m.Value).FirstOrDefault(EsSuyo);
            // Ya ha entrado: con la entrada abierta podría quedarse escuchándola y no salir.
            if (texto.Contains("Login successful", StringComparison.OrdinalIgnoreCase)) _entrada.Writer.TryComplete();
        }
    }

    /// <summary>Claude Code ha acabado: ya no hay enlace ni a quién mandarle el código.</summary>
    internal void Acabar()
    {
        _entrada.Writer.TryComplete();
        lock (_cerrojo)
        {
            _enlace = null;
            _texto.Clear();
        }
    }

    private static bool EsSuyo(string enlace) =>
        Uri.TryCreate(enlace, UriKind.Absolute, out var u)
        && Suyos.Any(s => u.Host.Equals(s, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + s, StringComparison.OrdinalIgnoreCase));
}
