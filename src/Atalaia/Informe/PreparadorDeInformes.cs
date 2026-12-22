using System.Collections.Immutable;
using System.IO;
using System.Text.RegularExpressions;
using Atalaia.Comun;
using Atalaia.Idioma;

namespace Atalaia.Informe;

/// <summary>De dónde sale lo que lleva un informe. Solo hay que dar la foto; lo demás se cambia en las pruebas.</summary>
public sealed record EntradasDelInforme
{
    /// <summary>Lo de otras áreas. Se pide en el hilo de quien prepara el informe.</summary>
    public required Func<FotoParaElInforme> Foto { get; init; }

    /// <summary>Escribe ya lo que el registro tenga en cola, para que el informe lleve lo último.</summary>
    public Action? VolcarRegistro { get; init; }

    /// <summary>Donde están <c>registro.log</c> y <c>ultimo-fallo.txt</c>.</summary>
    public string CarpetaDeDatos { get; init; } = RutasApp.CarpetaDatos;

    /// <summary>Donde se hacen las carpetas de los informes, por orden.</summary>
    public ImmutableArray<string> Raices { get; init; } = CarpetaDeInforme.RaicesDelUsuario();

    public Func<FotoParaElInforme, DatosPersonales> Personales { get; init; } = DatosPersonales.DelEquipo;

    public Func<FotoParaElInforme, DatosDelEquipo> Equipo { get; init; } = DatosDelEquipo.Leer;

    public TimeProvider Reloj { get; init; } = TimeProvider.System;
}

/// <summary>
/// «Algo va mal»: prepara la carpeta con lo que hace falta para entender un fallo, sin datos personales, y el informe básico.
/// No envía ni abre nada: eso lo decide la persona en la pantalla.
/// </summary>
public sealed class PreparadorDeInformes(EntradasDelInforme entradas)
{
    /// <summary>Lo más reciente del registro que se lleva.</summary>
    internal const int MaximoDelRegistro = 300 * 1024;

    /// <summary>
    /// Prepara un informe, en otro hilo. No falla por un dato que no se pueda leer; si no se puede escribir en ningún sitio,
    /// el informe sale sin carpeta (<see cref="InformePreparado.Carpeta"/>) y se puede enviar igual. Borra los de hace más de
    /// 30 días.
    /// </summary>
    /// <param name="loQueHaPasado">Lo que cuenta la persona, o null.</param>
    public async Task<InformePreparado> PrepararAsync(string? loQueHaPasado, CancellationToken cancelar = default)
    {
        FotoParaElInforme foto;
        try
        {
            foto = entradas.Foto();
        }
        catch (Exception ex)
        {
            // Puede ser justo lo que se ha roto.
            Registro.Error("Informe", "No se sabe cómo están las cuentas", ex);
            foto = FotoParaElInforme.Vacia;
        }
        return await Task.Run(() => Preparar(foto, loQueHaPasado), cancelar).ConfigureAwait(false);
    }

    /// <summary>Borra todos los informes hechos en este equipo (al desinstalar).</summary>
    public static void BorrarTodo() => CarpetaDeInforme.BorrarTodo(CarpetaDeInforme.RaicesDelUsuario());

    private InformePreparado Preparar(FotoParaElInforme foto, string? loQueHaPasado)
    {
        var depurador = new Depurador(entradas.Personales(foto));
        var equipo = entradas.Equipo(foto);
        equipo = equipo with { Cuentas = [.. equipo.Cuentas.Select(c => c with { Causa = c.Causa is null ? null : depurador.Limpiar(c.Causa) })] };
        var cuenta = string.IsNullOrWhiteSpace(loQueHaPasado) ? null : depurador.Limpiar(EsperaDelInforme.TextoPlano(loQueHaPasado));
        var registro = depurador.Limpiar(LeerRegistro());
        var fallo = new Fallos(entradas.CarpetaDeDatos, "", "", reloj: entradas.Reloj).Leer() is { } f ? depurador.Limpiar(f) : null;
        var errores = InformeBasico.Errores(registro.Split('\n').Select(l => l.TrimEnd('\r')));
        var basico = InformeBasico.Escribir(cuenta, equipo, fallo, errores);

        var ahora = TimeZoneInfo.ConvertTime(entradas.Reloj.GetUtcNow(), entradas.Reloj.LocalTimeZone);
        CarpetaDeInforme.BorrarViejos(entradas.Raices, ahora);
        var carpeta = CarpetaDeInforme.Crear(entradas.Raices, ahora);
        if (carpeta is not null)
        {
            try
            {
                carpeta.Escribir(CarpetaDeInforme.Guia, GuiaParaElAgente.Guia(Idiomas.EnIngles));
                carpeta.Escribir(CarpetaDeInforme.Problemas, GuiaParaElAgente.Problemas(Idiomas.EnIngles));
                carpeta.Escribir(CarpetaDeInforme.Basico, basico);
                carpeta.Escribir(CarpetaDeInforme.Equipo, depurador.Limpiar(equipo.ComoJson()));
                carpeta.Escribir(CarpetaDeInforme.RegistroDepurado, registro);
                if (fallo is not null) carpeta.Escribir(CarpetaDeInforme.UltimoFallo, fallo);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // El disco lleno: el informe sigue sirviendo sin carpeta.
                Registro.Aviso("Informe", "No se ha podido escribir la carpeta del informe: " + ex.GetType().Name);
                carpeta = null;
            }
        }
        Registro.Info("Informe", $"Informe preparado{(carpeta is null ? ", sin carpeta" : "")}");
        return new InformePreparado(carpeta, depurador, cuenta, equipo, basico, fallo, errores);
    }

    private string LeerRegistro()
    {
        try
        {
            entradas.VolcarRegistro?.Invoke();
            var actual = Path.Combine(entradas.CarpetaDeDatos, "registro.log");
            var lineas = Fallos.FinalDe(actual, MaximoDelRegistro);
            // Recién cambiado de archivo, lo de antes está en el otro.
            var falta = MaximoDelRegistro - lineas.Sum(l => (long)l.Length);
            return string.Join('\n', falta > 1024 ? [.. Fallos.FinalDe(Path.ChangeExtension(actual, ".1.log"), falta), .. lineas] : lineas);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Informe", "No se ha podido leer el registro: " + ex.GetType().Name);
            return "";
        }
    }
}

/// <summary>Un informe listo: lo que se enseña, su carpeta y lo que se puede hacer con él.</summary>
public sealed partial class InformePreparado
{
    private readonly CarpetaDeInforme? _carpeta;
    private readonly EsperaDelInforme? _espera;
    private readonly Depurador _depurador;
    private readonly string? _loQueHaPasado;
    private readonly string? _fallo;
    private readonly ImmutableArray<string> _errores;

    internal InformePreparado(CarpetaDeInforme? carpeta, Depurador depurador, string? loQueHaPasado, DatosDelEquipo equipo, string textoBasico, string? fallo,
        ImmutableArray<string> errores)
    {
        (_carpeta, _depurador, _loQueHaPasado, _fallo, _errores) = (carpeta, depurador, loQueHaPasado, fallo, errores);
        _espera = carpeta is null ? null : new EsperaDelInforme(carpeta);
        (Equipo, TextoBasico) = (equipo, textoBasico);
    }

    /// <summary>La carpeta; null si no se ha podido escribir en ningún sitio (sin ella no hay agente ni ZIP).</summary>
    public string? Carpeta => _carpeta?.Ruta;

    /// <summary>El informe básico, para enseñarlo ya.</summary>
    public string TextoBasico { get; }

    public DatosDelEquipo Equipo { get; }

    /// <summary>El enlace de «Que lo mire Claude»; lo abre <c>AbridorDeApps.AbrirEnlaceDeCodeAsync</c>. Null sin carpeta.</summary>
    public string? EnlaceDeClaude => Carpeta is { } ruta ? AbrirConClaude.Enlace(ruta) : null;

    /// <summary>
    /// Espera a que el agente termine su informe y lo devuelve ya depurado: ha podido mirar en el equipo y escribir algo que no
    /// debe salir. Sin límite de tiempo; se cancela al empezar otro o al elegir el básico.
    /// </summary>
    public async Task<string> EsperarAsync(CancellationToken cancelar)
    {
        if (_espera is null) throw new InvalidOperationException("Sin carpeta no hay informe que esperar");
        return _depurador.Limpiar(await _espera.EsperarAsync(cancelar).ConfigureAwait(false));
    }

    /// <summary>El informe del agente como esté ahora («Ya ha terminado», o si lo ha cambiado después); null si no hay.</summary>
    public string? LeerDelAgente() => _espera?.LeerAhora() is { } texto ? _depurador.Limpiar(texto) : null;

    /// <summary>
    /// Hace el ZIP, con el informe del agente si lo hay, y devuelve su ruta (para ponerlo en el portapapeles como archivo); null
    /// si no se puede.
    /// </summary>
    public Task<string?> EmpaquetarAsync() => Task.Run(() =>
    {
        try
        {
            return _carpeta?.Empaquetar(_depurador.Limpiar);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Informe", "No se ha podido hacer el ZIP: " + ex.GetType().Name);
            return null;
        }
    });

    /// <summary>Lo que va en el correo.</summary>
    /// <param name="delAgente">El informe del agente, si se envía ese: de él salen el resumen y la causa.</param>
    /// <param name="conZip">El ZIP está en el portapapeles.</param>
    public ContenidoDelEnvio ParaEnviar(string? delAgente, bool conZip) => new()
    {
        QueHaPasado = _loQueHaPasado,
        Version = Equipo.Atalaia ?? "",
        Windows = Equipo.Windows ?? T.Informe_NoSeSabe,
        Resumen = Seccion(delAgente, "Resumen", "Summary"),
        CausaProbable = Seccion(delAgente, "Causa probable", "Likely cause"),
        UltimoCierre = _fallo is null ? null : InformeBasico.ResumenDelFallo(_fallo),
        Errores = _errores,
        ConZip = conZip,
    };

    /// <summary>El texto de un apartado del informe del agente, que lleva los títulos de la guía; null si no está.</summary>
    internal static string? Seccion(string? informe, params ReadOnlySpan<string> titulos)
    {
        if (informe is null) return null;
        var texto = new List<string>();
        var dentro = false;
        foreach (var linea in informe.Split('\n'))
        {
            if (Titulo().Match(linea) is { Success: true } m)
            {
                if (dentro) break;
                foreach (var t in titulos) dentro |= m.Groups[1].Value.StartsWith(t, StringComparison.OrdinalIgnoreCase);
            }
            else if (dentro) texto.Add(linea);
        }
        var limpio = string.Join('\n', texto).Trim();
        return limpio.Length == 0 ? null : limpio;
    }

    [GeneratedRegex(@"^#{1,4}\s*(.+?)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex Titulo();
}
