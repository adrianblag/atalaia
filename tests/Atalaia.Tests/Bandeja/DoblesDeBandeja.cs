using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;
using Atalaia.Bandeja;
using Atalaia.Diorama;
using Atalaia.Estado;
using Windows.Win32;
using Windows.Win32.System.Threading;

namespace Atalaia.Tests.Bandeja;

/// <summary>Objetos GDI y USER del proceso (para las pruebas de fugas).</summary>
internal static class ObjetosDelSistema
{
    public static (uint Gdi, uint User) Contar()
    {
        using var proceso = Process.GetCurrentProcess();
        return (PInvoke.GetGuiResources(proceso.SafeHandle, GET_GUI_RESOURCES_FLAGS.GR_GDIOBJECTS),
                PInvoke.GetGuiResources(proceso.SafeHandle, GET_GUI_RESOURCES_FLAGS.GR_USEROBJECTS));
    }

    /// <summary>
    /// Comprueba que repetir <paramref name="vuelta"/> no deja objetos GDI ni USER. Las cuentas son del proceso entero,
    /// así que la prueba tiene que ir en la colección sin paralelo (<see cref="SinParalelo"/>). Antes de medir se hace
    /// la misma vuelta dos veces: lo que Windows y WPF crean la primera vez y guardan no es una fuga (el primer HICON
    /// del proceso deja 4 objetos GDI de user32; las primeras HwndSource de un hilo dejan sus ventanas de WPF y dos
    /// objetos USER más, también con una HwndSource sin nada nuestro). Y se mide con todo asentado.
    /// </summary>
    public static void SinFugas(Action vuelta, int vueltas)
    {
        vuelta();
        vuelta();
        var antes = Asentadas();
        for (var i = 0; i < vueltas; i++) vuelta();
        var despues = Asentadas();
        // Menos que antes no es una fuga: otra prueba ha soltado tarde lo suyo.
        Assert.True(despues.Gdi <= antes.Gdi && despues.User <= antes.User, $"GDI y USER: {antes} antes, {despues} después");
    }

    /// <summary>
    /// Las cuentas cuando ya no se mueven: se recoge la basura y se corren los finalizadores (objetos que se sueltan
    /// tarde) y se deja correr el Dispatcher, si lo hay, hasta ver medio segundo sin cambios. Con una ventana de WPF
    /// recién creada hace falta: WPF crea y suelta objetos GDI y USER en los primeros cientos de milisegundos.
    /// </summary>
    private static (uint Gdi, uint User) Asentadas()
    {
        var anterior = Contar();
        var quietas = 0;
        for (var intento = 0; intento < 100 && quietas < 5; intento++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            if (Dispatcher.FromThread(Thread.CurrentThread) is null) Thread.Sleep(100);
            else HiloSta.Bombear(() => false, TimeSpan.FromMilliseconds(100));
            var ahora = Contar();
            quietas = ahora == anterior ? quietas + 1 : 0;
            anterior = ahora;
        }
        return anterior;
    }
}

/// <summary>Un área de notificación de mentira: apunta las llamadas y falla cuando se le pide. Nada llega a la bandeja.</summary>
internal sealed class AreaDePrueba : IAreaDeNotificacion
{
    public List<string> Llamadas { get; } = [];

    /// <summary>Cuántas llamadas a Anadir fallarán todavía.</summary>
    public int FallosAlAnadir { get; set; }

    public bool FallarAlModificar { get; set; }

    /// <summary>Como el Explorador: no se añade dos veces el mismo GUID.</summary>
    public bool Puesto { get; private set; }

    public nint Hicon { get; private set; }

    public string? Texto { get; private set; }

    public int Modificaciones { get; private set; }

    public Int32Rect? Rect { get; set; } = new Int32Rect(1800, 1040, 24, 24);

    public bool Anadir(nint hicon, string texto)
    {
        if (FallosAlAnadir > 0 || Puesto)
        {
            if (FallosAlAnadir > 0) FallosAlAnadir--;
            Llamadas.Add("añadir:falla");
            return false;
        }
        Puesto = true;
        Hicon = hicon;
        Texto = texto;
        Llamadas.Add("añadir");
        return true;
    }

    public bool Modificar(nint? hicon, string? texto)
    {
        Llamadas.Add("modificar" + (hicon is null ? "" : ":icono") + (texto is null ? "" : ":texto"));
        if (FallarAlModificar || !Puesto) return false;
        Modificaciones++;
        if (hicon is { } h) Hicon = h;
        if (texto is not null) Texto = texto;
        return true;
    }

    public bool Quitar()
    {
        Llamadas.Add("quitar");
        var estaba = Puesto;
        Puesto = false;
        return estaba;
    }

    public Int32Rect? Rectangulo() => Rect;

    /// <summary>Lo que hace el Explorador al reiniciarse: olvida el icono.</summary>
    public void Olvidar() => Puesto = false;
}

/// <summary>La barra, a voluntad.</summary>
internal sealed class BarraDePrueba(Barra barra) : IColorDeBarra
{
    public Barra Barra { get; private set; } = barra;

    public event EventHandler? Cambio;

    public void Cambiar(Barra nueva)
    {
        Barra = nueva;
        Cambio?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Píxeles BGRA de prueba.</summary>
internal static class Pixeles
{
    /// <summary>Un cuadrado de <paramref name="lado"/> px de un color liso.</summary>
    public static byte[] Liso(int lado, byte b, byte g, byte r, byte a = 0xFF)
    {
        var bgra = new byte[lado * lado * 4];
        for (var i = 0; i < bgra.Length; i += 4)
        {
            bgra[i] = b;
            bgra[i + 1] = g;
            bgra[i + 2] = r;
            bgra[i + 3] = a;
        }
        return bgra;
    }
}

/// <summary>Cuentas y sesiones para las pruebas.</summary>
internal static class DatosDePrueba
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 17, 12, 0, 0, TimeSpan.FromHours(1));

    public static Cuenta Una(string nombre, EstadoApp app = EstadoApp.Abierta, DateTimeOffset? limite = null, params (EstadoSesion Estado, DateTimeOffset Desde)[] sesiones) => new()
    {
        Id = nombre.ToLowerInvariant().Replace(' ', '-'),
        Nombre = nombre,
        Plan = "Pro",
        App = AppDeCuenta.Claude,
        Sala = "estudio",
        Abrir = "Abrir",
        EstadoApp = app,
        Limite = limite,
        Sesiones = [.. sesiones.Select((s, i) => new Sesion { Id = $"{nombre}.{i}", Titulo = $"Sesión {i}", Estado = s.Estado, Desde = s.Desde })],
    };

    public static Instantanea Con(params Cuenta[] cuentas) => new([.. cuentas]);

    public static Instantanea Trabajando() => Con(Una("Claude · Trabajo 1", sesiones: (EstadoSesion.Trabajando, T0)));

    public static Instantanea Esperando() => Con(Una("Claude · Trabajo 1", sesiones: (EstadoSesion.Espera, T0)));
}
