using System.IO;
using Atalaia.Comun;

namespace Atalaia.Tests.Comun;

/// <summary>El registro se rota al pasar del máximo: el anterior queda como <c>.1.log</c> y sustituye al de antes.</summary>
public class RegistroTests
{
    [Fact]
    public void Un_fallo_de_disco_no_lo_acaba_y_volcar_escribe_en_el_acto()
    {
        var carpeta = Directory.CreateTempSubdirectory("am-registro-");
        try
        {
            // Donde iría la carpeta del registro hay un archivo: no se puede crear.
            var estorbo = Path.Combine(carpeta.FullName, "datos");
            File.WriteAllText(estorbo, "");
            var archivo = Path.Combine(estorbo, "registro.log");
            var r = new EscritorDeRegistro(archivo, 1000, TimeSpan.FromMilliseconds(20));
            r.Anotar("uno");
            Assert.False(r.Volcar(TimeSpan.FromSeconds(5)));
            File.Delete(estorbo);
            // Sin que nadie apunte nada más: el siguiente intento lo escribe.
            Assert.True(SpinWait.SpinUntil(() => File.Exists(archivo) && new FileInfo(archivo).Length > 0, 5000));
            r.Anotar("dos");
            Assert.True(r.Volcar(TimeSpan.FromSeconds(5)));
            r.Cerrar(TimeSpan.FromSeconds(5));
            Assert.Equal(["uno", "dos"], File.ReadAllLines(archivo));
        }
        finally
        {
            carpeta.Delete(recursive: true);
        }
    }

    [Fact]
    public void Sin_poder_escribir_la_cola_tiene_tope_y_dice_cuanto_falta()
    {
        var carpeta = Directory.CreateTempSubdirectory("am-registro-");
        try
        {
            var estorbo = Path.Combine(carpeta.FullName, "datos");
            File.WriteAllText(estorbo, "");
            var archivo = Path.Combine(estorbo, "registro.log");
            var r = new EscritorDeRegistro(archivo, 1024 * 1024, TimeSpan.FromMinutes(5));
            r.Anotar("0");
            Assert.False(r.Volcar(TimeSpan.FromSeconds(5)));
            for (var i = 1; i <= 5000; i++) r.Anotar(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            File.Delete(estorbo);
            Assert.True(r.Volcar(TimeSpan.FromSeconds(5)));
            r.Cerrar(TimeSpan.FromSeconds(5));
            var lineas = File.ReadAllLines(archivo);
            // La que ya se había sacado de la cola, el aviso y las últimas.
            Assert.Equal(["0", "(faltan 3000 líneas: no se podía escribir)", "3001"], lineas[..3]);
            Assert.Equal((2002, "5000"), (lineas.Length, lineas[^1]));
        }
        finally
        {
            carpeta.Delete(recursive: true);
        }
    }

    [Fact]
    public void Si_no_se_puede_rotar_sigue_en_el_mismo()
    {
        var carpeta = Directory.CreateTempSubdirectory("am-registro-");
        try
        {
            var archivo = Path.Combine(carpeta.FullName, "registro.log");
            var r = new EscritorDeRegistro(archivo, 50, TimeSpan.FromMinutes(5));
            r.Anotar(new string('a', 60));
            Assert.True(r.Volcar(TimeSpan.FromSeconds(5)));
            // Alguien lo lee sin dejar que se renombre.
            using (new FileStream(archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                r.Anotar("sigue");
                Assert.True(r.Volcar(TimeSpan.FromSeconds(5)));
            }
            Assert.False(File.Exists(Path.Combine(carpeta.FullName, "registro.1.log")));
            r.Anotar(new string('b', 60));
            r.Volcar(TimeSpan.FromSeconds(5));
            r.Anotar("nuevo");
            r.Volcar(TimeSpan.FromSeconds(5));
            r.Cerrar(TimeSpan.FromSeconds(5));
            Assert.Equal(["nuevo"], File.ReadAllLines(archivo));
            Assert.Equal(3, File.ReadAllLines(Path.Combine(carpeta.FullName, "registro.1.log")).Length);
        }
        finally
        {
            carpeta.Delete(recursive: true);
        }
    }

    [Fact]
    public void Dos_a_la_vez_no_se_pisan()
    {
        var carpeta = Directory.CreateTempSubdirectory("am-registro-");
        try
        {
            var archivo = Path.Combine(carpeta.FullName, "registro.log");
            File.WriteAllText(archivo, "cero ");
            using (var app = Registro.Abrir(archivo))
            using (var otra = Registro.Abrir(archivo))
            {
                foreach (var (flujo, texto) in new[] { (app, "uno "), (otra, "dos largo "), (app, "tres "), (otra, "cuatro") })
                {
                    flujo.Write(System.Text.Encoding.UTF8.GetBytes(texto));
                    flujo.Flush();
                }
            }
            Assert.Equal("cero uno dos largo tres cuatro", File.ReadAllText(archivo));
        }
        finally
        {
            carpeta.Delete(recursive: true);
        }
    }

    [Fact]
    public void Rota_al_pasar_del_maximo_y_no_antes()
    {
        var carpeta = Directory.CreateTempSubdirectory("am-registro-");
        try
        {
            var archivo = Path.Combine(carpeta.FullName, "registro.log");
            var anterior = Path.Combine(carpeta.FullName, "registro.1.log");

            Registro.Rotar(archivo, 10);   // sin archivo, nada
            Assert.False(File.Exists(anterior));

            File.WriteAllText(archivo, "0123456789");
            Registro.Rotar(archivo, 10);   // justo en el máximo, se queda
            Assert.True(File.Exists(archivo));
            Assert.False(File.Exists(anterior));

            File.WriteAllText(anterior, "viejo");
            File.AppendAllText(archivo, "!");
            Registro.Rotar(archivo, 10);
            Assert.False(File.Exists(archivo));
            Assert.Equal("0123456789!", File.ReadAllText(anterior));
        }
        finally
        {
            carpeta.Delete(recursive: true);
        }
    }
}
