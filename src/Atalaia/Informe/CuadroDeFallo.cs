using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Atalaia.Comun;
using Atalaia.Idioma;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Atalaia.Informe;

/// <summary>
/// «Atalaia no puede seguir abierta»: lo que se ve cuando la app falla una y otra vez y ya no se vuelve a abrir. Un cuadro de
/// Windows en un proceso aparte que solo hace esto (<c>--aviso-de-fallo</c>): sin el panel, el diorama ni nada de lo que ha
/// podido fallar.
/// </summary>
/// <param name="preguntar">Enseña un título, un texto y unos botones, y devuelve el elegido; el último si se cierra.</param>
internal sealed class CuadroDeFallo(PreparadorDeInformes preparador, SalidasDelInforme salidas, Func<string, string, ImmutableArray<string>, int> preguntar)
{
    // Por si el navegador o el programa de correo no son los suyos.
    private static readonly ViaDeEnvio[] Vias = [ViaDeEnvio.Correo, ViaDeEnvio.Gmail, ViaDeEnvio.Outlook];

    /// <summary>Hasta que la persona lo cierra. En un hilo STA.</summary>
    /// <param name="via">Por dónde lo envió la última vez.</param>
    public async Task MostrarAsync(ViaDeEnvio via)
    {
        if (preguntar(T.Cuadro_NoPuede, T.Cuadro_Texto, [T.Cuadro_Enviar, T.Cuadro_Cerrar]) != 0) return;
        var informe = await preparador.PrepararAsync(T.Cuadro_NoPuede);
        while (true)
        {
            var dice = SalidasDelInforme.Dice(await salidas.EnviarAsync(informe, null, via));
            var otras = Vias.Where(v => v != via).ToList();
            ImmutableArray<string> botones = [.. otras.Select(Envio.Nombre), .. informe.Carpeta is null ? (string[])[] : [T.Mal_AbrirLaCarpeta], T.Cuadro_Cerrar];
            int elegido;
            while ((elegido = preguntar(T.Cuadro_EnviaElInforme, dice, botones)) == otras.Count && informe.Carpeta is { } carpeta) salidas.AbrirCarpeta(carpeta);
            if (elegido >= otras.Count) return;
            via = otras[elegido];
        }
    }

    /// <summary>Cuando ni siquiera eso se puede: sin textos, sin informe y sin nada más de la app.</summary>
    public static void LoMinimo() => PInvoke.MessageBox(HWND.Null, "Atalaia no puede seguir abierta.\nAtalaia can't stay open.\n\n" + Envio.Direccion, Identidad.Nombre, MESSAGEBOX_STYLE.MB_ICONERROR);

    /// <summary>El cuadro de Windows con sus botones; si no se puede, uno más sencillo, con Sí y No.</summary>
    public static unsafe int Preguntar(string titulo, string texto, ImmutableArray<string> botones)
    {
        const int Primero = 100;
        var letras = botones.Select(Marshal.StringToHGlobalUni).ToList();
        try
        {
            var lista = letras.Select((l, i) => new TASKDIALOG_BUTTON { nButtonID = Primero + i, pszButtonText = (char*)l }).ToArray();
            fixed (char* ventana = Identidad.Nombre, t = titulo, c = texto)
            fixed (TASKDIALOG_BUTTON* b = lista)
            {
                var config = new TASKDIALOGCONFIG
                {
                    cbSize = (uint)Marshal.SizeOf<TASKDIALOGCONFIG>(), dwFlags = TASKDIALOG_FLAGS.TDF_ALLOW_DIALOG_CANCELLATION, pszWindowTitle = ventana, pszMainInstruction = t, pszContent = c,
                    cButtons = (uint)lista.Length, pButtons = b, nDefaultButton = Primero,
                };
                PInvoke.TaskDialogIndirect(config, out var elegido, out _, out _).ThrowOnFailure();
                return elegido >= Primero ? elegido - Primero : botones.Length - 1;
            }
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or COMException or ArgumentException)
        {
            var si = PInvoke.MessageBox(HWND.Null, $"{titulo}\n\n{texto}\n\n{botones[0]}?", Identidad.Nombre, (botones.Length > 1 ? MESSAGEBOX_STYLE.MB_YESNO : MESSAGEBOX_STYLE.MB_OK) | MESSAGEBOX_STYLE.MB_ICONERROR);
            return si == MESSAGEBOX_RESULT.IDYES ? 0 : botones.Length - 1;
        }
        finally
        {
            foreach (var l in letras) Marshal.FreeHGlobal(l);
        }
    }
}
