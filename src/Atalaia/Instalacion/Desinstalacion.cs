using System.IO;
using Atalaia.Arranque;
using Atalaia.Bandeja;
using Atalaia.Comun;
using Atalaia.Conversaciones;
using Atalaia.Informe;
using Atalaia.Tuberia;

namespace Atalaia.Instalacion;

/// <summary>
/// Lo que se deshace al desinstalar (el gancho de Velopack: sin interfaz y en menos de 30 s, con la app quizá abierta):
/// salir en orden, devolver los iconos de la bandeja, quitar el arranque con Windows,
/// quitar el complemento de Antigravity, borrar los informes de «Algo va mal» y, lo último, borrar los datos. Cada paso se intenta aunque falle el anterior.
/// </summary>
internal static class Desinstalacion
{
    public static void Hacer()
    {
        // El registro va dentro de la carpeta que se borra: lo que falle se apunta en la de temporales.
        var fallos = Pasos(
            ("cerrar Atalaia", CerrarLaApp),
            ("devolver los iconos de la bandeja", () => IconosDeOtrasApps.DeWindows().Ocultar(false)),
            ("quitar el arranque con Windows", () => ArranqueConWindows.DeWindows().Quitar()),
            ("quitar el complemento de Antigravity", QuitarComplemento),
            ("borrar los informes", PreparadorDeInformes.BorrarTodo),
            ("borrar los datos", BorrarDatos));
        if (fallos.Count == 0) return;
        try { File.WriteAllLines(Path.Combine(Path.GetTempPath(), Identidad.Nombre + " - desinstalar.log"), fallos); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    internal static List<string> Pasos(params (string Nombre, Action Hacer)[] pasos)
    {
        var fallos = new List<string>();
        foreach (var (nombre, hacer) in pasos)
        {
            try { hacer(); }
            catch (Exception ex) { fallos.Add($"{nombre}: {ex.GetType().Name}: {ex.Message}"); }
        }
        return fallos;
    }

    private static void CerrarLaApp()
    {
        var mutex = InstanciaUnica.NombreMutex(NombreTuberia.SidDelUsuarioActual());
        if (!InstanciaUnica.EstaVivo(mutex)) return;
        ClienteTuberia.Enviar(NombreTuberia.DelUsuarioActual(), FormatoMensaje.Escribir(TiposDeMensaje.Salir, []), TimeSpan.FromSeconds(3), out _);
        // Si no sale, Velopack la cierra después de este gancho.
        InstanciaUnica.Esperar(mutex, TimeSpan.FromSeconds(8));
    }

    private static void QuitarComplemento()
    {
        var complemento = new ComplementoDeAntigravity(ComplementoDeAntigravity.CarpetaDePlugins, ComplementoDeAntigravity.OrigenDeLaApp);
        if (Directory.Exists(complemento.Carpeta)) complemento.Quitar();
    }

    private static void BorrarDatos() => BorrarCarpeta(Identidad.CarpetaDeDatos);

    /// <summary>Borra una carpeta entera (también lo de solo lectura), si está.</summary>
    internal static void BorrarCarpeta(string carpeta)
    {
        for (var intento = 0; Directory.Exists(carpeta); intento++)
        {
            try
            {
                Directory.Delete(carpeta, recursive: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && intento < 5)
            {
                // También lo oculto y lo del sistema.
                foreach (var a in Directory.EnumerateFiles(carpeta, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
                    if (File.GetAttributes(a).HasFlag(FileAttributes.ReadOnly)) File.SetAttributes(a, FileAttributes.Normal);
                Thread.Sleep(100 * (intento + 1));
            }
        }
    }
}
