using System.Diagnostics;
using System.IO;
using System.IO.Pipes;

namespace Atalaia.Tuberia;

internal static class ClienteTuberia
{
    /// <summary>
    /// Conecta, envía un mensaje ya formado (<see cref="FormatoMensaje.Escribir"/>), espera la respuesta del servidor
    /// y cierra. Devuelve true si el servidor lo ha aceptado. Todo dentro de <paramref name="espera"/>: con más de 0,
    /// Connect reintenta mientras la tubería no exista, y así cubre a una primera instancia que aún está arrancando.
    /// Bloquea el hilo que llama: no es para el hilo de la interfaz. Si devuelve false, <paramref name="motivo"/> dice por qué.
    /// Sin dependencias del resto de la app: el hook de Antigravity puede enlazar este archivo con FormatoMensaje y NombreTuberia.
    /// </summary>
    public static bool Enviar(string nombre, byte[] mensaje, TimeSpan espera, out string? motivo, Action<NamedPipeClientStream>? alConectar = null)
    {
        motivo = null;
        var reloj = Stopwatch.StartNew();
        try
        {
            // CurrentUserOnly comprueba también que el servidor es del mismo usuario.
            using var cliente = new NamedPipeClientStream(".", nombre, PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
            cliente.Connect((int)Math.Clamp(espera.TotalMilliseconds, 0, int.MaxValue));
            alConectar?.Invoke(cliente);
            // Una sola escritura: en una tubería de mensajes, un mensaje.
            cliente.Write(mensaje);
            // La respuesta, con lo que quede de la espera (y un mínimo, por si Connect se ha comido toda).
            var queda = espera - reloj.Elapsed;
            using var limite = new CancellationTokenSource(queda > RespuestaMinima ? queda : RespuestaMinima);
            var respuesta = new byte[1];
            var leidos = cliente.ReadAsync(respuesta, limite.Token).AsTask().GetAwaiter().GetResult();
            if (leidos == 1 && respuesta[0] == FormatoMensaje.Aceptado) return true;
            motivo = leidos == 1 ? "el servidor ha rechazado el mensaje" : "el servidor ha cerrado sin responder";
            return false;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            motivo = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    /// <inheritdoc cref="Enviar(string, byte[], TimeSpan, out string?, Action{NamedPipeClientStream}?)"/>
    public static bool Enviar(string nombre, byte[] mensaje, TimeSpan espera, Action<NamedPipeClientStream>? alConectar = null) =>
        Enviar(nombre, mensaje, espera, out _, alConectar);

    private static readonly TimeSpan RespuestaMinima = TimeSpan.FromMilliseconds(500);
}
