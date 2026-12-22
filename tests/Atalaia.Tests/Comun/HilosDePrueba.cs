using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Atalaia.Tests;

// Lo común a todas las pruebas de WPF: el hilo STA con su Dispatcher y la sonda del render fuera de pantalla.

/// <summary>Un hilo STA con su Dispatcher, como el de la interfaz, para lo que usa ventanas y temporizadores de WPF.</summary>
internal static class HiloSta
{
    public static void Ejecutar(Action cuerpo)
    {
        Exception? error = null;
        var hilo = new Thread(() =>
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                cuerpo();
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.IsBackground = true;
        hilo.Start();
        if (!hilo.Join(TimeSpan.FromSeconds(60))) throw new TimeoutException("La prueba no ha terminado en 60 s");
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    /// <summary>Atiende lo que haya en cola en el Dispatcher (por ejemplo, lo que publica una fuente de estado).</summary>
    public static void Vaciar() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

    /// <summary>Atiende el Dispatcher hasta que se cumpla la condición o pase el tiempo.</summary>
    public static bool Bombear(Func<bool> hasta, TimeSpan maximo)
    {
        var reloj = Stopwatch.StartNew();
        var marco = new DispatcherFrame();
        var vigia = new DispatcherTimer(TimeSpan.FromMilliseconds(5), DispatcherPriority.Background,
            (_, _) => { if (hasta() || reloj.Elapsed > maximo) marco.Continue = false; }, Dispatcher.CurrentDispatcher);
        vigia.Start();
        Dispatcher.PushFrame(marco);
        vigia.Stop();
        return hasta();
    }
}

/// <summary>
/// Si el render fuera de pantalla (<see cref="RenderTargetBitmap"/>) pinta. Con la sesión de Windows bloqueada (LogonUI
/// delante) no pinta nada, y las pruebas que comparan lo pintado tienen que comprobarlo de otra forma. Se prueba una vez
/// por proceso con un rectángulo conocido.
/// </summary>
internal static class RenderFueraDePantalla
{
    private static readonly Lazy<bool> Resultado = new(Probar);

    public static bool Funciona => Resultado.Value;

    private static bool Probar()
    {
        var funciona = false;
        HiloSta.Ejecutar(() =>
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) dc.DrawRectangle(Brushes.Black, null, new System.Windows.Rect(2, 2, 4, 4));
            var rtb = new RenderTargetBitmap(8, 8, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            var px = new uint[8 * 8];
            rtb.CopyPixels(px, 8 * 4, 0);
            // Dentro, negro opaco; fuera, transparente.
            funciona = px[3 * 8 + 3] == 0xFF000000 && px[0] == 0 && px[7 * 8 + 7] == 0;
        });
        return funciona;
    }
}
