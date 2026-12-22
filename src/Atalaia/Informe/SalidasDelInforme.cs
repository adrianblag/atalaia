using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Atalaia.Comun;
using Atalaia.Idioma;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Atalaia.Informe;

/// <summary>Cómo ha quedado el envío después de elegir una vía.</summary>
public enum FinDeEnvio
{
    /// <summary>El borrador está abierto y el ZIP, en el portapapeles: falta pegarlo y enviar.</summary>
    Copiado,

    /// <summary>El borrador está abierto, pero otra app tiene cogido el portapapeles: el ZIP hay que adjuntarlo desde su carpeta.</summary>
    SinCopiar,

    /// <summary>El borrador está abierto y no hay ZIP: no se ha podido escribir.</summary>
    SinZip,

    /// <summary>La incidencia está escrita en el navegador. El ZIP no va: la lee cualquiera.</summary>
    EnGitHub,

    /// <summary>Windows no tiene programa de correo: no se ha abierto nada.</summary>
    SinCorreo,

    /// <summary>No se ha podido abrir el borrador.</summary>
    NoSeAbre,
}

/// <summary>
/// Lo que se toca de Windows al enviar un informe: el programa de correo, el navegador, el portapapeles y el Explorador. No
/// envía nada: abre un borrador y deja el ZIP listo para pegarlo. En las pruebas, dobles.
/// </summary>
public sealed record SalidasDelInforme
{
    private const int Intentos = 3;

    public static SalidasDelInforme DeWindows { get; } = new()
    {
        HayCorreo = TieneProgramaDeCorreo,
        AbrirEnlace = enlace => Envio.EsSuyo(enlace) && Abrir(enlace, "el borrador"),
        AbrirCarpeta = carpeta => Directory.Exists(carpeta) && Abrir(carpeta, "la carpeta del informe"),
        PonerArchivo = ruta => Poner(d =>
        {
            d.SetFileDropList([ruta]);
            // Copiar: sin esto, al pegarlo en una carpeta podría moverse.
            d.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes((int)DragDropEffects.Copy)));
        }),
        PonerTexto = texto => Poner(d => d.SetText(texto)),
    };

    public required Func<bool> HayCorreo { get; init; }

    /// <summary>Abre un enlace de <see cref="Envio"/>. False si no se puede.</summary>
    public required Func<string, bool> AbrirEnlace { get; init; }

    public required Func<string, bool> AbrirCarpeta { get; init; }

    /// <summary>Pone un archivo en el portapapeles, para pegarlo en el correo. False si otra app lo tiene cogido.</summary>
    public required Func<string, bool> PonerArchivo { get; init; }

    public required Func<string, bool> PonerTexto { get; init; }

    /// <summary>Entre un intento y otro de usar el portapapeles.</summary>
    public TimeSpan Pausa { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Hace el ZIP, lo deja en el portapapeles y abre el borrador. En un hilo STA, por el portapapeles.</summary>
    /// <param name="delAgente">El informe del agente, si se envía ese.</param>
    public async Task<FinDeEnvio> EnviarAsync(InformePreparado informe, string? delAgente, ViaDeEnvio via)
    {
        if (via == ViaDeEnvio.Correo && !HayCorreo()) return FinDeEnvio.SinCorreo;
        var zip = via == ViaDeEnvio.GitHub ? null : await informe.EmpaquetarAsync();
        var copiado = zip is not null && await CopiarArchivoAsync(zip);
        var contenido = informe.ParaEnviar(delAgente, conZip: copiado);
        // Hay navegadores que no admiten de fuera direcciones tan largas: antes de rendirse, más corto.
        if (!AbrirEnlace(Envio.Preparar(contenido, via).Enlace)
            && (via == ViaDeEnvio.Correo || !AbrirEnlace(Envio.Preparar(contenido, via, Envio.MaximoDelCorreo).Enlace))) return FinDeEnvio.NoSeAbre;
        Registro.Info("Informe", $"Borrador abierto por {via}{(copiado ? ", con el ZIP copiado" : "")}");
        return via == ViaDeEnvio.GitHub ? FinDeEnvio.EnGitHub : copiado ? FinDeEnvio.Copiado : zip is null ? FinDeEnvio.SinZip : FinDeEnvio.SinCopiar;
    }

    /// <summary>Lo que se le dice a la persona.</summary>
    public static string Dice(FinDeEnvio fin) => fin switch
    {
        FinDeEnvio.Copiado => T.Envio_Copiado,
        FinDeEnvio.SinCopiar => Idiomas.Con(T.Envio_SinCopiar, CarpetaDeInforme.Zip),
        FinDeEnvio.SinZip => T.Envio_SinZip,
        FinDeEnvio.EnGitHub => T.Envio_EnGitHub,
        FinDeEnvio.SinCorreo => T.Envio_SinCorreo,
        _ => Idiomas.Con(T.Envio_NoSeAbre, Envio.Direccion),
    };

    public Task<bool> CopiarArchivoAsync(string ruta) => InsistirAsync(() => PonerArchivo(ruta));

    public Task<bool> CopiarTextoAsync(string texto) => InsistirAsync(() => PonerTexto(texto));

    // Otra app puede tener abierto el portapapeles un momento (un historial, el Escritorio remoto).
    private async Task<bool> InsistirAsync(Func<bool> poner)
    {
        for (var i = 1; ; i++)
        {
            if (poner()) return true;
            if (i == Intentos) return false;
            await Task.Delay(Pausa);
        }
    }

    private static bool Poner(Action<DataObject> llenar)
    {
        try
        {
            var datos = new DataObject();
            llenar(datos);
            // Se queda aunque Atalaia se cierre.
            Clipboard.SetDataObject(datos, copy: true);
            return true;
        }
        catch (ExternalException ex)
        {
            Registro.Aviso("Informe", $"El portapapeles está ocupado (0x{ex.HResult:X8})");
            return false;
        }
    }

    // Sin programa, Windows no falla: enseña una ventana para buscar uno en la tienda. Hay que mirarlo antes.
    private static unsafe bool TieneProgramaDeCorreo()
    {
        // Un programa clásico tiene orden; una app de la tienda, a veces solo su identificador.
        foreach (var que in (ASSOCSTR[])[ASSOCSTR.ASSOCSTR_COMMAND, ASSOCSTR.ASSOCSTR_PROGID])
        {
            uint largo = 0;
            if (PInvoke.AssocQueryString(ASSOCF.ASSOCF_IS_PROTOCOL, que, "mailto", null, null, ref largo).Succeeded && largo > 1) return true;
        }
        return false;
    }

    private static bool Abrir(string que, string nombre)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(que) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            // Sin el mensaje del fallo: lleva el enlace, y en él, el informe.
            Registro.Aviso("Informe", $"No se ha podido abrir {nombre}: {ex.GetType().Name} (0x{ex.HResult:X8}{(ex is System.ComponentModel.Win32Exception w ? $", {w.NativeErrorCode}" : "")})");
            return false;
        }
    }
}
