using System.IO;
using System.Security;
using Atalaia.Arranque;
using Atalaia.Comun;
using Microsoft.Win32;

namespace Atalaia.Instalacion;

/// <summary>Cómo está el arranque con Windows.</summary>
public enum EstadoDelArranque
{
    Apagado,
    Encendido,

    /// <summary>La entrada está, pero el usuario la ha apagado en Windows (Administrador de tareas o Configuración).</summary>
    ApagadoEnWindows,

    /// <summary>Una directiva (de la empresa) no deja escribir la entrada, o hace que Windows no la mire.</summary>
    Bloqueado,
}

/// <summary>La entrada de arranque en el registro (en las pruebas, un doble).</summary>
public interface IEntradaDeArranque
{
    string? Orden { get; set; }

    /// <summary>Lo que Windows apunta en <c>StartupApproved\Run</c> cuando el usuario usa su interruptor; null si nunca.</summary>
    byte[]? Aprobacion { get; }

    /// <summary>La directiva «No procesar la lista de ejecución heredada» del usuario: Windows no mira la entrada.</summary>
    bool SinEfecto { get; }

    void QuitarAprobacion();
}

/// <summary>
/// «Arrancar con Windows»: <c>HKCU\…\CurrentVersion\Run</c> con <c>--inicio</c>. Windows guarda aparte su propio
/// interruptor, y manda: si el usuario la apaga allí, esta clase lo dice y no la vuelve a encender.
/// </summary>
public sealed class ArranqueConWindows(IEntradaDeArranque entrada, string exe)
{
    /// <summary>La orden que se guarda: el exe entre comillas y el argumento de inicio.</summary>
    public string Orden => $"\"{exe}\" {Opciones.ArgumentoDeInicio}";

    public EstadoDelArranque Estado => entrada.Orden is null ? EstadoDelArranque.Apagado
        : Aprobada(entrada.Aprobacion) ? EstadoDelArranque.Encendido : EstadoDelArranque.ApagadoEnWindows;

    /// <summary>Un primer byte par es encendida; impar, apagada por el usuario. Sin valor, encendida.</summary>
    internal static bool Aprobada(byte[]? valor) => valor is not { Length: > 0 } || (valor[0] & 1) == 0;

    /// <summary>Deja la entrada como dice el ajuste (también si apuntaba a otra ruta). Devuelve cómo queda.</summary>
    public EstadoDelArranque Aplicar(bool arrancar)
    {
        if (arrancar && entrada.SinEfecto) return EstadoDelArranque.Bloqueado;
        var antes = entrada.Orden;
        if (arrancar && antes != Orden)
        {
            try
            {
                entrada.Orden = Orden;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
            {
                Registro.Aviso("Arranque", $"Windows no deja apuntar el arranque ({ex.GetType().Name})");
                return EstadoDelArranque.Bloqueado;
            }
            Registro.Info("Arranque", "Arrancar con Windows: encendido");
        }
        else if (!arrancar && antes is not null)
        {
            entrada.Orden = null;
            Registro.Info("Arranque", "Arrancar con Windows: apagado");
        }
        return Estado;
    }

    /// <summary>Quita la entrada y lo que Windows apuntó de ella (al desinstalar).</summary>
    public void Quitar()
    {
        entrada.Orden = null;
        entrada.QuitarAprobacion();
    }

    public static ArranqueConWindows DeWindows() => new(new EnElRegistro(), Environment.ProcessPath ?? "");

    private sealed class EnElRegistro : IEntradaDeArranque
    {
        private static readonly string Raiz = Identidad.EsDePrueba ? @"Software\" + Identidad.Nombre : @"Software\Microsoft\Windows\CurrentVersion";
        private static readonly string Run = Raiz + @"\Run";
        private static readonly string Aprobadas = Raiz + @"\Explorer\StartupApproved\Run";

        public string? Orden
        {
            get => Leer(Run) as string;
            set
            {
                if (value is null) Borrar(Run);
                else
                {
                    using var k = Registry.CurrentUser.CreateSubKey(Run);
                    k.SetValue(Identidad.Nombre, value, RegistryValueKind.String);
                }
            }
        }

        public byte[]? Aprobacion => Leer(Aprobadas) as byte[];

        public bool SinEfecto
        {
            get
            {
                using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer");
                return k?.GetValue("DisableCurrentUserRun") is 1;
            }
        }

        public void QuitarAprobacion() => Borrar(Aprobadas);

        private static object? Leer(string clave)
        {
            using var k = Registry.CurrentUser.OpenSubKey(clave);
            return k?.GetValue(Identidad.Nombre);
        }

        private static void Borrar(string clave)
        {
            using var k = Registry.CurrentUser.OpenSubKey(clave, writable: true);
            k?.DeleteValue(Identidad.Nombre, throwOnMissingValue: false);
        }
    }
}
