using Atalaia.Conversaciones;
using Atalaia.Hook;

// El hook de Antigravity: lee la entrada del evento, escribe de forma atómica el estado de la
// conversación en %LOCALAPPDATA%\Atalaia\antigravity\<conversationId>.json y contesta «{}». Nunca escribe nada
// más ni hace fallar al agente: cualquier error se calla y sale con 0.
try
{
    HookDeAntigravity.Ejecutar(args);
}
catch
{
    // El agente no debe notar nada.
}
using (var salida = Console.OpenStandardOutput())
{
    try { salida.Write("{}"u8); }
    catch (IOException) { }
}
return 0;

namespace Atalaia.Hook
{
    internal static class HookDeAntigravity
    {
        private const int EntradaMaxima = 64 * 1024 * 1024;

        public static void Ejecutar(string[] args)
        {
            var bytes = LeerEntrada();
            if (FormatoDeConversacion.LeerEntrada(bytes) is not { } e) return;
            var evento = args.Length > 0 && EsNombre(args[0]) ? args[0] : EsNombre(e.Evento) ? e.Evento! : "";
            if (evento.Length == 0) return;

            var anfitrion = ProcesoAnfitrion.Buscar() ?? default;
            var origen = FormatoDeConversacion.Origen(anfitrion.Nombre, e.Transcript);
            var carpeta = FormatoDeConversacion.CarpetaDelUsuario;
            Directory.CreateDirectory(carpeta);
            var ruta = Path.Combine(carpeta, e.Id + ".json");
            var nuevo = FormatoDeConversacion.Siguiente(Anterior(ruta), e, evento, anfitrion, origen, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            Guardar(ruta, Path.Combine(carpeta, $"{e.Id}.{Environment.ProcessId}.tmp"), FormatoDeConversacion.Escribir(nuevo));
        }

        // Toda la entrada (el agente la escribe entera y cierra).
        private static byte[] LeerEntrada()
        {
            using var entrada = Console.OpenStandardInput();
            using var memoria = new MemoryStream(8 * 1024);
            var bufer = new byte[16 * 1024];
            int n;
            while ((n = entrada.Read(bufer, 0, bufer.Length)) > 0)
            {
                if (memoria.Length + n > EntradaMaxima) break;
                memoria.Write(bufer, 0, n);
            }
            return memoria.ToArray();
        }

        private static ArchivoDeConversacion? Anterior(string ruta)
        {
            try
            {
                using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
                if (flujo.Length > FormatoDeConversacion.TamanoMaximo) return null;
                var bytes = new byte[flujo.Length];
                flujo.ReadExactly(bytes);
                return FormatoDeConversacion.Leer(bytes);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        // Atómico: se escribe al lado y se cambia por el bueno. Si el widget lo está leyendo justo entonces (lo abre
        // compartiendo el borrado), el cambio funciona igual; si otro lo tiene bloqueado, se reintenta un poco.
        private static void Guardar(string ruta, string temporal, byte[] contenido)
        {
            try
            {
                File.WriteAllBytes(temporal, contenido);
                for (var intento = 0; ; intento++)
                {
                    try
                    {
                        File.Move(temporal, ruta, overwrite: true);
                        return;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && intento < 5)
                    {
                        Thread.Sleep(10);
                    }
                }
            }
            finally
            {
                try { File.Delete(temporal); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }

        private static bool EsNombre(string? texto)
        {
            if (string.IsNullOrEmpty(texto) || texto.Length > 32) return false;
            foreach (var c in texto)
                if (!char.IsAsciiLetter(c)) return false;
            return true;
        }
    }
}
