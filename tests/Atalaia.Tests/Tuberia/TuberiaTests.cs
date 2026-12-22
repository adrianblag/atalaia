using System.IO;
using System.Collections.Concurrent;
using System.Security.Principal;
using System.Text;
using Atalaia.Tuberia;

namespace Atalaia.Tests.Tuberia;

public class TuberiaTests
{
    // Nombres propios de cada prueba: nunca la tubería de la app abierta.
    private static string NombreDePrueba() => $"Atalaia.Pruebas.{Guid.NewGuid():N}";

    [Fact]
    public void El_nombre_es_estable_y_por_usuario_y_sesion()
    {
        var nombre = NombreTuberia.DelUsuarioActual();
        Assert.Equal(nombre, NombreTuberia.DelUsuarioActual());
        using var yo = WindowsIdentity.GetCurrent();
        Assert.StartsWith("Atalaia." + yo.User!.Value + ".", nombre);
        Assert.Matches(@"^Atalaia\.S-1-[0-9-]+\.[0-9]+$", nombre);
        Assert.Equal("Atalaia.S-1-5-21-1-2-3-1001.2", NombreTuberia.De("S-1-5-21-1-2-3-1001", 2));
    }

    [Fact]
    public void El_formato_va_y_vuelve()
    {
        var bytes = FormatoMensaje.Escribir("mostrar-panel", "{\"a\":1}"u8);
        Assert.Equal((byte)'A', bytes[0]);
        Assert.Equal(FormatoMensaje.Version, bytes[2]);
        Assert.True(FormatoMensaje.TryLeer(bytes, out var mensaje, out _));
        Assert.Equal("mostrar-panel", mensaje.Tipo);
        Assert.Equal("{\"a\":1}", Encoding.UTF8.GetString(mensaje.Datos.Span));

        foreach (var tipo in new[] { "", "Mostrar", "a--b", "-a", "a-", "á", new string('a', FormatoMensaje.TipoMaximo + 1) })
            Assert.Throws<ArgumentException>(() => FormatoMensaje.Escribir(tipo, []));
        Assert.Throws<ArgumentException>(() => FormatoMensaje.Escribir("grande", new byte[FormatoMensaje.TamanoMaximo]));

        Assert.False(FormatoMensaje.TryLeer("hola"u8, out _, out var motivo));
        Assert.Contains("corto", motivo);
        var otraVersion = (byte[])bytes.Clone();
        otraVersion[2] = 2;
        Assert.False(FormatoMensaje.TryLeer(otraVersion, out _, out motivo));
        Assert.Contains("versión 2", motivo);
    }

    [Fact]
    public async Task Un_mensaje_llega()
    {
        var nombre = NombreDePrueba();
        using var servidor = ServidorTuberia.Iniciar(nombre);
        var recibido = new TaskCompletionSource<MensajeTuberia>(TaskCreationOptions.RunContinuationsAsynchronously);
        servidor.MensajeRecibido += m => recibido.TrySetResult(m);

        Assert.True(ClienteTuberia.Enviar(nombre, FormatoMensaje.Escribir("prueba", "hola"u8), TimeSpan.FromSeconds(2)));

        // Enviar vuelve cuando el servidor ha contestado, y contesta después de entregar.
        Assert.True(recibido.Task.IsCompleted);
        var mensaje = await recibido.Task;
        Assert.Equal("prueba", mensaje.Tipo);
        Assert.Equal("hola", Encoding.UTF8.GetString(mensaje.Datos.Span));
        Assert.Equal(1, servidor.Entregados);
    }

    [Fact]
    public void Lo_malformado_se_ignora_y_el_servidor_sigue()
    {
        var nombre = NombreDePrueba();
        using var servidor = ServidorTuberia.Iniciar(nombre);
        var recibidos = new ConcurrentQueue<MensajeTuberia>();
        servidor.MensajeRecibido += recibidos.Enqueue;
        var espera = TimeSpan.FromSeconds(2);

        var valido = FormatoMensaje.Escribir("prueba", "ok"u8);
        var otraVersion = (byte[])valido.Clone();
        otraVersion[2] = 9;
        var tipoMalo = (byte[])valido.Clone();
        tipoMalo[4] = (byte)'P';
        Assert.False(ClienteTuberia.Enviar(nombre, "esto no es un mensaje"u8.ToArray(), espera, out var motivo));
        Assert.Equal("el servidor ha rechazado el mensaje", motivo);
        Assert.False(ClienteTuberia.Enviar(nombre, otraVersion, espera));
        Assert.False(ClienteTuberia.Enviar(nombre, tipoMalo, espera));
        // Más grande que el máximo: el servidor lo rechaza sin guardarlo entero.
        Assert.False(ClienteTuberia.Enviar(nombre, [.. "AM"u8, 1, 6, .. "prueba"u8, .. new byte[FormatoMensaje.TamanoMaximo]], espera));
        Assert.True(ClienteTuberia.Enviar(nombre, valido, espera));

        // El servidor cuenta antes de responder: al volver Enviar, ya está todo contado.
        Assert.Equal((4, 1), (servidor.Ignorados, servidor.Entregados));
        var unico = Assert.Single(recibidos);
        Assert.Equal("ok", Encoding.UTF8.GetString(unico.Datos.Span));
    }

    [Fact]
    public void Un_manejador_que_falla_no_para_el_servidor()
    {
        var nombre = NombreDePrueba();
        using var servidor = ServidorTuberia.Iniciar(nombre);
        var llegados = 0;
        servidor.MensajeRecibido += _ => throw new InvalidOperationException("manejador roto");
        servidor.MensajeRecibido += _ => Interlocked.Increment(ref llegados);

        for (var i = 0; i < 3; i++) Assert.True(ClienteTuberia.Enviar(nombre, FormatoMensaje.Escribir("prueba", []), TimeSpan.FromSeconds(2)));

        Assert.Equal(3, Volatile.Read(ref llegados));
    }

    [Fact]
    public void La_tuberia_no_se_puede_suplantar()
    {
        var nombre = NombreDePrueba();
        using var servidor = ServidorTuberia.Iniciar(nombre);
        // FirstPipeInstance: un segundo servidor con el mismo nombre no arranca.
        var ex = Record.Exception(() => ServidorTuberia.Iniciar(nombre).Dispose());
        Assert.True(ex is IOException or UnauthorizedAccessException, $"Se esperaba IOException o UnauthorizedAccessException y llegó {ex?.GetType().Name ?? "nada"}");
    }

    [Fact]
    public void Sin_servidor_el_cliente_no_espera()
    {
        var inicio = DateTime.UtcNow;
        Assert.False(ClienteTuberia.Enviar(NombreDePrueba(), FormatoMensaje.Escribir("prueba", []), TimeSpan.Zero, out var motivo));
        Assert.StartsWith(nameof(TimeoutException), motivo);
        Assert.True(DateTime.UtcNow - inicio < TimeSpan.FromSeconds(1));
    }
}
