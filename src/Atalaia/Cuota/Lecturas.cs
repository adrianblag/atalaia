using System.ComponentModel;
using System.IO;
using System.Text.Json;
using Atalaia.Comun;
using Atalaia.Idioma;

namespace Atalaia.Cuota;

public enum TipoDeLectura
{
    /// <summary>Hay uso (si no es <see cref="ResultadoDeLectura.Fresco"/>, es el último que se pudo leer).</summary>
    Leido,

    /// <summary>Falta el permiso para leer el uso (la sesión de Claude Code propia de Atalaia, o la de agy).</summary>
    SinSesion,

    /// <summary>El permiso está guardado pero ya no vale: caduca a los 29 días de darlo, se use o no.</summary>
    Caducada,

    /// <summary>La sesión de uso es de otra cuenta, no de la del perfil.</summary>
    OtraCuenta,

    /// <summary>Falta el programa que lo lee (Claude Code o agy): hasta que aparezca no hay nada que reintentar.</summary>
    SinPrograma,

    /// <summary>Hay sesión, pero el servicio no da límites para ese plan (empresa, consola): no es un fallo.</summary>
    PlanSinUso,

    /// <summary>No se ha podido leer: <see cref="ResultadoDeLectura.Causa"/> dice por qué.</summary>
    Fallo,
}

/// <summary>Una lectura del uso de una cuenta.</summary>
/// <param name="DatoDe">Cuándo se leyó del servicio lo que trae <paramref name="Lectura"/>.</param>
/// <param name="Fresco">False si es el último dato guardado porque el servicio no ha contestado (un fallo con dato).</param>
/// <param name="SinRed">Ha fallado porque no hay conexión.</param>
public sealed record ResultadoDeLectura(TipoDeLectura Tipo, LecturaDeUso? Lectura = null, DateTimeOffset? DatoDe = null, bool Fresco = true, string? Causa = null, bool SinRed = false)
{
    public static ResultadoDeLectura Fallo(string causa) => new(TipoDeLectura.Fallo, Causa: causa);

    public static ResultadoDeLectura FalloDeRed => new(TipoDeLectura.Fallo, Causa: T.Cuota_CausaSinRed, SinRed: true);
}

public enum TipoDeInicio { Iniciada, OtraCuenta, Fallo, Cancelado }

/// <summary>Cómo ha acabado un «Dar permiso» y, si ha fallado, la frase que lo dice.</summary>
public sealed record ResultadoDeInicio(TipoDeInicio Tipo, string? Causa = null);

/// <summary>
/// El Claude Code de la app con una carpeta propia por cuenta (<c>CLAUDE_CONFIG_DIR</c> =
/// <c>%LOCALAPPDATA%\Atalaia\claude\&lt;cuenta&gt;</c>): leer el uso con <c>get_usage</c>, iniciar y
/// cerrar la sesión. Los tokens viven en esa carpeta y los lleva Claude Code (también la renovación): la app solo mira si
/// existe <c>.credentials.json</c> y nunca lo abre. Ni Desktop ni el CLI del usuario usan esa carpeta, así que renovar
/// ahí no puede cerrarles la sesión.
/// </summary>
public sealed class ClaudeCodeDeLaApp(IEjecutorDeProcesos ejecutor, Programas programas, string carpetaDeCuentas, TimeProvider? reloj = null)
{
    public static readonly TimeSpan LimiteDeLectura = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan LimiteDeInicio = TimeSpan.FromMinutes(10);

    // Claude Code guarda el uso 60 s y, si no llega al servicio, contesta con lo guardado sin avisar: un dato que no se
    // ha renovado en este rato (más un margen) es un fallo.
    private static readonly TimeSpan Frescura = TimeSpan.FromSeconds(90);

    // Entre lecturas de la cuenta recién iniciada, si aún no se sabe (cinco: un segundo en total).
    private static readonly TimeSpan EsperaDeCuenta = TimeSpan.FromMilliseconds(200);

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    /// <summary><c>%LOCALAPPDATA%\Atalaia\claude</c>.</summary>
    public static string CarpetaPorDefecto => Path.Combine(RutasApp.CarpetaDatos, "claude");

    /// <summary>La carpeta de una cuenta: su id sin «:» (<c>claude</c>, <c>claude-trabajo2</c>).</summary>
    public string CarpetaDe(string cuenta)
    {
        var nombre = string.Concat(cuenta.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c == ':' ? '-' : char.ToLowerInvariant(c)));
        return Path.Combine(carpetaDeCuentas, nombre);
    }

    /// <summary>¿Hay sesión de uso guardada? Solo mira si existe el archivo de credenciales.</summary>
    public bool TieneSesion(string cuenta) => File.Exists(Path.Combine(CarpetaDe(cuenta), ".credentials.json"));

    /// <summary>¿Está Claude Code, el que lee el uso y pide el permiso?</summary>
    public bool TienePrograma => programas.ClaudeCode() is not null;

    /// <summary>El correo con el que se dio el permiso, para decirlo en pantalla al renovarlo (nunca en el registro); null si no se sabe.</summary>
    public string? Correo(string cuenta) => ConfigDeClaudeCode.Leer(CarpetaDe(cuenta), conCorreo: true).Correo;

    /// <summary>Lee el uso. <paramref name="cuentaDelPerfil"/> es la cuenta del perfil de Desktop (null si no se sabe).</summary>
    public async Task<ResultadoDeLectura> LeerAsync(string cuenta, string? cuentaDelPerfil, CancellationToken cancelar = default)
    {
        var carpeta = CarpetaDe(cuenta);
        if (!TieneSesion(cuenta)) return new ResultadoDeLectura(TipoDeLectura.SinSesion);
        if (programas.ClaudeCode() is not { } exe) return new ResultadoDeLectura(TipoDeLectura.SinPrograma);

        var inicio = _reloj.GetUtcNow();
        SalidaDeProceso salida;
        try
        {
            salida = await ejecutor.EjecutarAsync(Orden(exe, carpeta, ["-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose"],
                LectorDeClaude.Peticion, LimiteDeLectura), cancelar).ConfigureAwait(false);
        }
        catch (TiempoAgotadoException)
        {
            return ResultadoDeLectura.Fallo(Idiomas.Con(T.Cuota_CausaSinRespuesta, "Claude Code", (int)LimiteDeLectura.TotalSeconds));
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            Registro.Aviso("Uso", "No se ha podido lanzar Claude Code: " + ex.Message);
            return ResultadoDeLectura.Fallo(Idiomas.Con(T.Cuota_CausaNoArranca, "Claude Code"));
        }

        var respuesta = LectorDeClaude.Leer(salida.Salida);
        if (!respuesta.Entendida)
        {
            if (salida.Codigo != 0) Registro.Aviso("Uso", $"Claude Code ha salido con {salida.Codigo}");
            return ResultadoDeLectura.Fallo(respuesta.Fallo!);
        }
        var config = ConfigDeClaudeCode.Leer(carpeta);
        if (cuentaDelPerfil is not null && config.CuentaUuid is not null && !string.Equals(cuentaDelPerfil, config.CuentaUuid, StringComparison.OrdinalIgnoreCase))
            return new ResultadoDeLectura(TipoDeLectura.OtraCuenta);
        if (respuesta.Lectura is not { } lectura)
        {
            return await ConSesionAsync(exe, carpeta, cancelar).ConfigureAwait(false) switch
            {
                false => new ResultadoDeLectura(TipoDeLectura.Caducada),
                // Con sesión y diciendo que no hay límites, es el plan; si dice que los hay y no los da, un fallo pasajero.
                true when !respuesta.Disponible => new ResultadoDeLectura(TipoDeLectura.PlanSinUso),
                _ => ResultadoDeLectura.Fallo(T.Cuota_CausaServicio),
            };
        }
        // Límites, pero ninguno con valor (los planes que se pagan por uso): sin barras no hay nada que enseñar.
        if (lectura.Ventanas.IsEmpty) return new ResultadoDeLectura(TipoDeLectura.PlanSinUso, lectura);

        var datoDe = config.UsoLeidoEn ?? inicio;
        var fresco = datoDe >= inicio - Frescura;
        return new ResultadoDeLectura(TipoDeLectura.Leido, lectura, datoDe, fresco, fresco ? null : T.Cuota_CausaServicio);
    }

    /// <summary>
    /// Inicia la sesión de uso: Claude Code abre el navegador y espera a que el usuario entre (hasta 10 min). Después
    /// comprueba que la cuenta es la del perfil; si no, la cierra (si no se sabe cuál es, la deja: la lectura vuelve a
    /// mirarlo). Cancelar mata a Claude Code, no al navegador. Por <paramref name="canal"/> van el enlace de respaldo y el
    /// código, si hacen falta.
    /// </summary>
    public async Task<ResultadoDeInicio> IniciarSesionAsync(string cuenta, string? cuentaDelPerfil, CanalDeInicio canal, CancellationToken cancelar)
    {
        if (programas.ClaudeCode() is not { } exe) return new ResultadoDeInicio(TipoDeInicio.Fallo, T.Cuota_InicioSinPrograma);
        var carpeta = CarpetaDe(cuenta);
        try
        {
            Directory.CreateDirectory(carpeta);
            // Su salida lleva el enlace: del fallo solo se apunta el código.
            var salida = await ejecutor.EjecutarAsync(Orden(exe, carpeta, ["auth", "login", "--claudeai"], null, LimiteDeInicio) with
            {
                MatarArbol = false, EntradaViva = canal.Entrada, AlEscribir = canal.AlEscribir,
            }, cancelar).ConfigureAwait(false);
            if (salida.Codigo != 0 || !TieneSesion(cuenta))
            {
                Registro.Aviso("Uso", $"{cuenta}: el inicio de sesión ha acabado con {salida.Codigo}");
                return new ResultadoDeInicio(TipoDeInicio.Fallo, T.Cuota_InicioFallido);
            }
        }
        catch (TiempoAgotadoException)
        {
            return new ResultadoDeInicio(TipoDeInicio.Fallo, Idiomas.Con(T.Cuota_InicioSinRespuesta, (int)LimiteDeInicio.TotalMinutes));
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Registro.Aviso("Uso", $"{cuenta}: no se ha podido lanzar el inicio de sesión: " + ex.Message);
            return new ResultadoDeInicio(TipoDeInicio.Fallo, T.Cuota_InicioNoArranca);
        }

        var entrada = ConfigDeClaudeCode.Leer(carpeta).CuentaUuid;
        // Recién escrito, el archivo puede estar a medias o cogido por el antivirus. No saber quién es no es ser otro.
        for (var i = 0; entrada is null && cuentaDelPerfil is not null && i < 5; i++)
        {
            await Task.Delay(EsperaDeCuenta, CancellationToken.None).ConfigureAwait(false);
            entrada = ConfigDeClaudeCode.Leer(carpeta).CuentaUuid;
        }
        if (entrada is null && cuentaDelPerfil is not null) Registro.Aviso("Uso", $"{cuenta}: no se sabe con qué cuenta se ha entrado; se acepta");
        if (cuentaDelPerfil is not null && entrada is not null && !string.Equals(cuentaDelPerfil, entrada, StringComparison.OrdinalIgnoreCase))
        {
            Registro.Info("Uso", $"{cuenta}: se ha entrado con otra cuenta; se cierra esa sesión");
            await CerrarSesionAsync(cuenta).ConfigureAwait(false);
            return new ResultadoDeInicio(TipoDeInicio.OtraCuenta);
        }
        Registro.Info("Uso", $"{cuenta}: permiso para leer el uso guardado");
        return new ResultadoDeInicio(TipoDeInicio.Iniciada);
    }

    /// <summary>Cierra la sesión de uso y borra la carpeta de la cuenta (no queda ni el correo).</summary>
    public async Task CerrarSesionAsync(string cuenta)
    {
        var carpeta = CarpetaDe(cuenta);
        if (!Directory.Exists(carpeta)) return;
        if (programas.ClaudeCode() is { } exe)
        {
            try
            {
                await ejecutor.EjecutarAsync(Orden(exe, carpeta, ["auth", "logout"], null, TimeSpan.FromSeconds(20))).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is TiempoAgotadoException or Win32Exception or IOException or InvalidOperationException)
            {
                Registro.Aviso("Uso", $"{cuenta}: «auth logout» ha fallado ({ex.GetType().Name}); se borra la carpeta igual");
            }
        }
        try
        {
            Directory.Delete(carpeta, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Aviso("Uso", $"{cuenta}: no se ha podido borrar su carpeta: " + ex.Message);
        }
        Registro.Info("Uso", $"{cuenta}: permiso para leer el uso retirado");
    }

    // ¿Hay sesión? (claude auth status: loggedIn). Null si no se sabe.
    private async Task<bool?> ConSesionAsync(string exe, string carpeta, CancellationToken cancelar)
    {
        try
        {
            var s = await ejecutor.EjecutarAsync(Orden(exe, carpeta, ["auth", "status", "--json"], null, TimeSpan.FromSeconds(20)), cancelar).ConfigureAwait(false);
            var i = s.Salida.IndexOf('{', StringComparison.Ordinal);
            if (i < 0) return null;
            using var doc = JsonDocument.Parse(s.Salida[i..]);
            return doc.RootElement.TryGetProperty("loggedIn", out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
        }
        catch (Exception ex) when (ex is TiempoAgotadoException or Win32Exception or IOException or InvalidOperationException or JsonException)
        {
            return null;
        }
    }

    private static OrdenDeProceso Orden(string exe, string carpeta, string[] argumentos, string? entrada, TimeSpan limite) =>
        new(exe, argumentos, carpeta)
        {
            Entorno = new Dictionary<string, string> { ["CLAUDE_CONFIG_DIR"] = carpeta },
            Entrada = entrada,
            Limite = limite,
        };
}

/// <summary>
/// agy (Antigravity): <c>agy usage --json</c>, sin ventana, sin actualizarse solo, desde una carpeta neutra de la app (si
/// no, apuntaría la del proceso como espacio de trabajo) y con tiempo límite; si se pasa, se mata con su servidor.
/// </summary>
public sealed class AgyDeLaApp(IEjecutorDeProcesos ejecutor, Programas programas, string carpetaNeutra, TimeProvider? reloj = null)
{
    public static readonly TimeSpan LimiteDeLectura = TimeSpan.FromSeconds(45);

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;

    /// <summary><c>%LOCALAPPDATA%\Atalaia\agy</c>.</summary>
    public static string CarpetaPorDefecto => Path.Combine(RutasApp.CarpetaDatos, "agy");

    public async Task<ResultadoDeLectura> LeerAsync(CancellationToken cancelar = default)
    {
        if (programas.Agy() is not { } exe) return new ResultadoDeLectura(TipoDeLectura.SinPrograma);
        SalidaDeProceso salida;
        try
        {
            Directory.CreateDirectory(carpetaNeutra);
            salida = await ejecutor.EjecutarAsync(new OrdenDeProceso(exe, ["usage", "--json"], carpetaNeutra)
            {
                Entorno = new Dictionary<string, string> { ["AGY_CLI_DISABLE_AUTO_UPDATE"] = "true" },
                Limite = LimiteDeLectura,
            }, cancelar).ConfigureAwait(false);
        }
        catch (TiempoAgotadoException)
        {
            return ResultadoDeLectura.Fallo(Idiomas.Con(T.Cuota_CausaSinRespuesta, "Antigravity", (int)LimiteDeLectura.TotalSeconds));
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Registro.Aviso("Uso", "No se ha podido lanzar agy: " + ex.Message);
            return ResultadoDeLectura.Fallo(Idiomas.Con(T.Cuota_CausaNoArranca, "Antigravity"));
        }
        var respuesta = LectorDeAgy.Leer(salida.Salida);
        if (respuesta.Entendida) return new ResultadoDeLectura(TipoDeLectura.Leido, respuesta.Lectura, _reloj.GetUtcNow());
        if (respuesta.PlanSinUso) return new ResultadoDeLectura(TipoDeLectura.PlanSinUso);
        // La red, antes que la sesión: sin conexión, agy tampoco puede saber si la hay.
        if (respuesta.SinRed || LectorDeAgy.SinRed(salida.Errores)) return ResultadoDeLectura.FalloDeRed;
        if (respuesta.SinSesion || LectorDeAgy.SinSesion(salida.Errores)) return new ResultadoDeLectura(TipoDeLectura.SinSesion);
        if (salida.Codigo != 0) Registro.Aviso("Uso", $"agy ha salido con {salida.Codigo}");
        return ResultadoDeLectura.Fallo(respuesta.Fallo!);
    }
}
