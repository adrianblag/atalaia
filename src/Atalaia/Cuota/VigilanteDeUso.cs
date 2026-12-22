using System.Collections.Immutable;
using Atalaia.Comun;
using Atalaia.Estado;
using Atalaia.Idioma;

namespace Atalaia.Cuota;

/// <summary>Una cuenta de la que se lee el uso: su id, su app y la cuenta de su perfil (para comprobar la sesión de uso).</summary>
public sealed record CuentaDeUso(string Id, AppDeCuenta App, string? CuentaUuid);

/// <summary>Lo que se sabe del uso de una cuenta, listo para su tarjeta.</summary>
public sealed record UsoDeCuenta
{
    public ImmutableArray<VentanaDeUso> Ventanas { get; init; } = [];
    public DateTimeOffset? Limite { get; init; }
    public string? Plan { get; init; }
    public string? Nota { get; init; }
    public ErrorDeUso? Error { get; init; }
    public SesionDeUso Sesion { get; init; }

    /// <summary>El «Dar permiso» en marcha o el último, si acabó mal.</summary>
    public InicioDePermiso? Inicio { get; init; }

    /// <summary>Se está leyendo porque se ha pedido.</summary>
    public bool Leyendo { get; init; }

    public bool Equivale(UsoDeCuenta? otro) =>
        otro is not null && Ventanas.SequenceEqual(otro.Ventanas) && Limite == otro.Limite && Plan == otro.Plan && Nota == otro.Nota
        && Error == otro.Error && Sesion == otro.Sesion && Inicio == otro.Inicio && Leyendo == otro.Leyendo;
}

/// <summary>El uso de cada cuenta, por id.</summary>
public sealed record FotoDeUso(ImmutableDictionary<string, UsoDeCuenta> PorCuenta)
{
    public static FotoDeUso Vacia { get; } = new(ImmutableDictionary<string, UsoDeCuenta>.Empty);
}

/// <summary>De dónde sale el uso de cada cuenta (en las pruebas, un doble).</summary>
public interface IFuentesDeUso
{
    /// <summary>¿Puede tener sesión de uso? (Claude: si existe su archivo de credenciales, sin abrirlo; Google: siempre.)</summary>
    bool TieneSesion(CuentaDeUso cuenta);

    /// <summary>¿Está el programa que lee el uso y pide el permiso?</summary>
    bool TienePrograma(CuentaDeUso cuenta);

    /// <summary>El correo con el que se dio el permiso, solo para la pantalla; null si no se sabe.</summary>
    string? Correo(CuentaDeUso cuenta);

    Task<ResultadoDeLectura> LeerAsync(CuentaDeUso cuenta, CancellationToken cancelar);

    Task<ResultadoDeInicio> IniciarSesionAsync(CuentaDeUso cuenta, CanalDeInicio canal, CancellationToken cancelar);

    Task CerrarSesionAsync(CuentaDeUso cuenta);
}

/// <summary>Las de verdad: el Claude Code de la app para Claude y agy para Google.</summary>
public sealed class FuentesDeUso(ClaudeCodeDeLaApp claude, AgyDeLaApp agy) : IFuentesDeUso
{
    public bool TieneSesion(CuentaDeUso cuenta) => cuenta.App != AppDeCuenta.Claude || claude.TieneSesion(cuenta.Id);

    // agy se mira al leer: sin él, la lectura misma dice que falta.
    public bool TienePrograma(CuentaDeUso cuenta) => cuenta.App != AppDeCuenta.Claude || claude.TienePrograma;

    public string? Correo(CuentaDeUso cuenta) => cuenta.App == AppDeCuenta.Claude ? claude.Correo(cuenta.Id) : null;

    public Task<ResultadoDeLectura> LeerAsync(CuentaDeUso cuenta, CancellationToken cancelar) =>
        cuenta.App == AppDeCuenta.Claude ? claude.LeerAsync(cuenta.Id, cuenta.CuentaUuid, cancelar) : agy.LeerAsync(cancelar);

    public Task<ResultadoDeInicio> IniciarSesionAsync(CuentaDeUso cuenta, CanalDeInicio canal, CancellationToken cancelar) =>
        cuenta.App == AppDeCuenta.Claude
            ? claude.IniciarSesionAsync(cuenta.Id, cuenta.CuentaUuid, canal, cancelar)
            : Task.FromResult(new ResultadoDeInicio(TipoDeInicio.Fallo, T.Cuota_InicioEnAntigravity));

    public Task CerrarSesionAsync(CuentaDeUso cuenta) => cuenta.App == AppDeCuenta.Claude ? claude.CerrarSesionAsync(cuenta.Id) : Task.CompletedTask;
}

/// <summary>
/// Lee el uso de cada cuenta con su cadencia:
/// <list type="bullet">
/// <item>Cada 10 min y, al abrir el panel, la que tenga el dato de hace más de 60 s. También en cuanto se reinicia una
/// ventana o acaba un límite (+5 s), para que la barra y el estado «límite» no se queden viejos.</item>
/// <item>Una lectura cada vez, en un bucle propio: cada una lanza un proceso (Claude Code o agy, de 150 a 290 MB un par
/// de segundos) y no hace falta que coincidan.</item>
/// <item>Tras un fallo espera 1, 2, 4, 8 y luego 10 min. Abrir el panel no se salta esa espera: la tarjeta dice cuándo
/// es el próximo intento. Sin sesión de uso no se lanza nada: solo se mira si aparece el archivo de credenciales.</item>
/// <item>Un fallo con dato anterior deja el dato y el aviso «Actualizado hace…»; sin dato, «Uso no disponible». No deja
/// más rastro (el registro apunta el primer fallo y la vuelta).</item>
/// <item>Si falta el programa o el plan no da datos de uso, no es un fallo: la tarjeta lo dice y se vuelve a mirar a los
/// 10 min (lo que falta, también al abrir el panel: buscarlo no lanza nada).</item>
/// </list>
/// Y lleva los «Dar permiso» en marcha: siguen aunque se cierre el panel, y la tarjeta enseña en qué están.
/// <see cref="Cambio"/> llega en un hilo del grupo cada vez que cambia lo que se enseña.
/// </summary>
public sealed class VigilanteDeUso : IDisposable
{
    public static readonly TimeSpan Cadencia = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan EdadAlAbrir = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan TrasReinicio = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan[] Esperas = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(8), TimeSpan.FromMinutes(10)];

    private readonly IFuentesDeUso _fuentes;
    private readonly TimeProvider _reloj;
    private readonly Func<bool> _hayInternet;
    private readonly Lock _cerrojo = new();
    private readonly Dictionary<string, Seguimiento> _cuentas = new(StringComparer.Ordinal);
    private readonly Dictionary<string, InicioEnMarcha> _inicios = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _despertar = new(0);
    private readonly CancellationTokenSource _fin = new();
    private FotoDeUso _publicada = FotoDeUso.Vacia;
    private Task? _bucle;

    /// <param name="hayInternet">Si el equipo tiene conexión: se mira solo tras un fallo, para decirlo. Sin ella, se supone.</param>
    public VigilanteDeUso(IFuentesDeUso fuentes, TimeProvider? reloj = null, Func<bool>? hayInternet = null)
    {
        _fuentes = fuentes;
        _reloj = reloj ?? TimeProvider.System;
        _hayInternet = hayInternet ?? (() => true);
    }

    /// <summary>Ha cambiado lo que se enseña de alguna cuenta. En un hilo del grupo.</summary>
    public event EventHandler<FotoDeUso>? Cambio;

    /// <summary>Lo último que se ha publicado.</summary>
    public FotoDeUso Foto
    {
        get { lock (_cerrojo) return _publicada; }
    }

    /// <summary>Empieza el bucle de lecturas. Una vez.</summary>
    public void Iniciar()
    {
        lock (_cerrojo)
        {
            if (_bucle is not null || _fin.IsCancellationRequested) return;
            _bucle = Task.Run(BucleAsync);
        }
    }

    /// <summary>
    /// Las cuentas del equipo (las de la fuente de cuentas, también las ocultas). Las nuevas se leen ya; las que se van
    /// dejan de leerse. Si cambia la cuenta de un perfil, se vuelve a leer (la sesión de uso podría ser de otra).
    /// </summary>
    public void PonerCuentas(IEnumerable<CuentaDeUso> cuentas)
    {
        var ahora = _reloj.GetUtcNow();
        lock (_cerrojo)
        {
            var vistas = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in cuentas)
            {
                vistas.Add(c.Id);
                if (_cuentas.TryGetValue(c.Id, out var s))
                {
                    if (s.Cuenta == c) continue;
                    s.Cuenta = c;
                    s.Siguiente = ahora;
                    s.OtraVez = s.EnCurso;
                }
                else _cuentas[c.Id] = new Seguimiento(c, ahora);
            }
            foreach (var id in _cuentas.Keys.Where(id => !vistas.Contains(id)).ToList()) _cuentas.Remove(id);
        }
        Despertar();
        Publicar();
    }

    /// <summary>
    /// El panel se ha abierto: se lee ya lo que tenga el dato de hace más de 60 s (y no esté esperando tras un fallo). Lo que
    /// falta por poner (Claude Code, el permiso) se mira siempre: puede que venga de arreglarlo.
    /// </summary>
    public void PanelAbierto()
    {
        var ahora = _reloj.GetUtcNow();
        var alguna = false;
        lock (_cerrojo)
        {
            foreach (var s in _cuentas.Values)
            {
                if (s.Fallos > 0 || s.EnCurso || s.Siguiente <= ahora || s.Tipo == TipoDeLectura.PlanSinUso) continue;
                var falta = s.Cuenta.App == AppDeCuenta.Claude && s.Tipo is TipoDeLectura.SinSesion or TipoDeLectura.SinPrograma;
                if (!falta && s.Intento is { } i && ahora - i < EdadAlAbrir) continue;
                s.Siguiente = ahora;
                alguna = true;
            }
        }
        if (alguna) Despertar();
    }

    /// <summary>
    /// Pide el permiso de una cuenta (abre el navegador y espera a que se entre). Si ya se está pidiendo, es el mismo: la
    /// caja que se vuelve a abrir se une a él. Mientras dura y si acaba mal, la tarjeta lo enseña
    /// (<see cref="UsoDeCuenta.Inicio"/>); si acaba bien, se lee el uso enseguida.
    /// </summary>
    public Task<ResultadoDeInicio> IniciarSesionAsync(string id)
    {
        InicioEnMarcha inicio;
        lock (_cerrojo)
        {
            if (_inicios.TryGetValue(id, out var enMarcha)) return enMarcha.Tarea;
            if (!_cuentas.TryGetValue(id, out var s) || _fin.IsCancellationRequested) return Task.FromResult(new ResultadoDeInicio(TipoDeInicio.Fallo, T.Cuota_InicioSinCuenta));
            s.Inicio = new InicioDePermiso(PuntoDelInicio.Esperando);
            var cuenta = s.Cuenta;
            inicio = new InicioEnMarcha(CancellationTokenSource.CreateLinkedTokenSource(_fin.Token));
            inicio.Tarea = Task.Run(() => IniciarAsync(cuenta, inicio));
            _inicios[id] = inicio;
        }
        Publicar();
        return inicio.Tarea;
    }

    private async Task<ResultadoDeInicio> IniciarAsync(CuentaDeUso cuenta, InicioEnMarcha inicio)
    {
        ResultadoDeInicio r;
        try
        {
            r = await _fuentes.IniciarSesionAsync(cuenta, inicio.Canal, inicio.Cancelar.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (inicio.Cancelar.IsCancellationRequested)
        {
            r = new ResultadoDeInicio(TipoDeInicio.Cancelado);
        }
        catch (Exception ex)
        {
            Registro.Error("Uso", $"{cuenta.Id}: el inicio de sesión ha fallado", ex);
            r = new ResultadoDeInicio(TipoDeInicio.Fallo, T.Cuota_InicioFallido);
        }
        inicio.Canal.Acabar();
        lock (_cerrojo)
        {
            _inicios.Remove(cuenta.Id);
            inicio.Cancelar.Dispose();
            if (_cuentas.TryGetValue(cuenta.Id, out var s))
            {
                s.Inicio = r.Tipo switch
                {
                    TipoDeInicio.OtraCuenta => new InicioDePermiso(PuntoDelInicio.OtraCuenta),
                    TipoDeInicio.Fallo => new InicioDePermiso(PuntoDelInicio.Fallo, r.Causa),
                    _ => null,
                };
            }
        }
        // En todos los casos: si no hay sesión, no se lanza nada y se sabe al momento.
        Programar(cuenta.Id, pedida: r.Tipo == TipoDeInicio.Iniciada);
        return r;
    }

    /// <summary>Deja de esperar al navegador (la pestaña que haya abierta se queda).</summary>
    public void CancelarInicio(string id)
    {
        lock (_cerrojo)
        {
            // Dentro del cerrojo, porque al acabar se suelta; y sin esperar, porque es matar un proceso.
            if (_inicios.TryGetValue(id, out var i)) _ = i.Cancelar.CancelAsync();
        }
    }

    /// <summary>El enlace para entrar, por si el navegador no se ha abierto; null si aún no está o ya no se espera. Es un secreto.</summary>
    public string? EnlaceDelInicio(string id) => Canal(id)?.Enlace;

    /// <summary>Manda el código que ha dado la página. False si no puede serlo o ya no se espera.</summary>
    public bool EnviarCodigo(string id, string codigo) => Canal(id)?.Enviar(codigo) == true;

    /// <summary>El correo con el que hay que entrar, si se sabe (solo para la pantalla).</summary>
    public string? Correo(string id)
    {
        CuentaDeUso? cuenta;
        lock (_cerrojo) cuenta = _cuentas.TryGetValue(id, out var s) ? s.Cuenta : null;
        return cuenta is null ? null : _fuentes.Correo(cuenta);
    }

    private CanalDeInicio? Canal(string id)
    {
        lock (_cerrojo) return _inicios.TryGetValue(id, out var i) ? i.Canal : null;
    }

    /// <summary>Cierra la sesión de uso de una cuenta: deja de leerse hasta que se inicie otra.</summary>
    public async Task CerrarSesionAsync(string id)
    {
        CuentaDeUso? cuenta;
        lock (_cerrojo) cuenta = _cuentas.TryGetValue(id, out var s) ? s.Cuenta : null;
        if (cuenta is null) return;
        await _fuentes.CerrarSesionAsync(cuenta).ConfigureAwait(false);
        Programar(id, pedida: false);
    }

    /// <summary>Lee una cuenta ya, aunque esté esperando tras un fallo («Reintentar»): mientras, la tarjeta dice que se lee.</summary>
    public void LeerYa(string id) => Programar(id, pedida: true);

    private void Programar(string id, bool pedida)
    {
        lock (_cerrojo)
        {
            if (!_cuentas.TryGetValue(id, out var s)) return;
            s.Pedida = pedida;
            s.Siguiente = _reloj.GetUtcNow();
            // Si se está leyendo, lo que se lee puede ser de antes (de antes de iniciar la sesión): otra vez al acabar.
            s.OtraVez = s.EnCurso;
        }
        Publicar();
        Despertar();
    }

    public void Dispose()
    {
        // También los inicios de sesión: mata su Claude Code, no el navegador.
        _fin.Cancel();
        Despertar();
        try { _bucle?.Wait(TimeSpan.FromSeconds(3)); }
        catch (AggregateException) { }
    }

    /// <summary>Una vuelta: lee, una a una, las cuentas a las que les toca. Devuelve cuánto esperar hasta la siguiente.</summary>
    internal async Task<TimeSpan> VueltaAsync(CancellationToken cancelar)
    {
        while (!cancelar.IsCancellationRequested)
        {
            Seguimiento? s;
            var ahora = _reloj.GetUtcNow();
            lock (_cerrojo)
            {
                s = _cuentas.Values.Where(x => x.Siguiente <= ahora && !x.EnCurso).OrderBy(x => x.Siguiente).FirstOrDefault();
                if (s is null)
                {
                    var proxima = _cuentas.Values.Where(x => !x.EnCurso).Select(x => x.Siguiente).DefaultIfEmpty(DateTimeOffset.MaxValue).Min();
                    return proxima == DateTimeOffset.MaxValue ? Timeout.InfiniteTimeSpan : proxima - ahora;
                }
                s.EnCurso = true;
            }
            await LeerAsync(s, cancelar).ConfigureAwait(false);
            Publicar();
        }
        return Timeout.InfiniteTimeSpan;
    }

    private async Task BucleAsync()
    {
        var fin = _fin.Token;
        while (!fin.IsCancellationRequested)
        {
            TimeSpan espera;
            try
            {
                espera = await VueltaAsync(fin).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (fin.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                Registro.Error("Uso", "La vuelta de lecturas ha fallado", ex);
                espera = Esperas[0];
            }
            try
            {
                // Un tope de una hora: el reloj del sistema puede saltar (suspensión, cambio de hora).
                var tope = TimeSpan.FromHours(1);
                await _despertar.WaitAsync(espera == Timeout.InfiniteTimeSpan || espera > tope ? tope : espera < TimeSpan.Zero ? TimeSpan.Zero : espera, fin).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void Despertar()
    {
        // Basta con un aviso pendiente: el bucle mira todas las cuentas al despertar.
        if (_despertar.CurrentCount == 0) _despertar.Release();
    }

    private async Task LeerAsync(Seguimiento s, CancellationToken cancelar)
    {
        CuentaDeUso cuenta;
        lock (_cerrojo) cuenta = s.Cuenta;
        ResultadoDeLectura r;
        var conSesion = _fuentes.TieneSesion(cuenta);
        // Sin Claude Code no se puede ni pedir el permiso: es lo primero que falta.
        if (!conSesion) r = new ResultadoDeLectura(_fuentes.TienePrograma(cuenta) ? TipoDeLectura.SinSesion : TipoDeLectura.SinPrograma);
        else
        {
            try
            {
                r = await _fuentes.LeerAsync(cuenta, cancelar).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancelar.IsCancellationRequested)
            {
                lock (_cerrojo) s.EnCurso = false;
                throw;
            }
            catch (Exception ex)
            {
                Registro.Error("Uso", $"{cuenta.Id}: la lectura ha fallado", ex);
                r = ResultadoDeLectura.Fallo(T.Cuota_CausaInesperada);
            }
            // Claude Code no dice si el fallo es de la red: sin conexión, contesta con lo que tenga o no contesta.
            if ((r.Tipo == TipoDeLectura.Fallo || !r.Fresco) && !r.SinRed && !_hayInternet()) r = r with { Causa = T.Cuota_CausaSinRed, SinRed = true };
        }
        var ahora = _reloj.GetUtcNow();
        lock (_cerrojo)
        {
            s.EnCurso = false;
            s.Intento = ahora;
            Apuntar(s, r, conSesion, ahora);
            if (s.OtraVez)
            {
                s.OtraVez = false;
                s.Siguiente = ahora;
            }
            else s.Pedida = false;
        }
    }

    // Lo que deja una lectura: el dato, el estado de la sesión, los fallos y cuándo toca la siguiente.
    private static void Apuntar(Seguimiento s, ResultadoDeLectura r, bool conSesion, DateTimeOffset ahora)
    {
        var id = s.Cuenta.Id;
        // El permiso guardado se sabe aunque la lectura falle: siempre se puede retirar.
        if (s.Cuenta.App == AppDeCuenta.Claude) s.Sesion = conSesion ? SesionDeUso.Iniciada : SesionDeUso.Falta;
        switch (r.Tipo)
        {
            case TipoDeLectura.Leido when r.Lectura is not null:
                // Ya hay permiso y vale: lo que dijera el último intento de darlo ya no importa.
                if (s.Inicio?.Punto != PuntoDelInicio.Esperando) s.Inicio = null;
                s.Ultima = r.Lectura;
                s.DatoDe = r.DatoDe ?? ahora;
                s.Sesion = SesionDeUso.Iniciada;
                s.Tipo = TipoDeLectura.Leido;
                if (r.Fresco)
                {
                    if (s.Fallos > 0) Registro.Info("Uso", $"{id}: el uso vuelve a leerse");
                    s.Fallos = 0;
                    s.Causa = null;
                    s.SinRed = false;
                    s.Siguiente = Siguiente(ahora, r.Lectura);
                }
                else Fallar(s, r, T.Cuota_CausaServicio, ahora);
                break;
            case TipoDeLectura.SinSesion or TipoDeLectura.OtraCuenta or TipoDeLectura.Caducada:
                if (s.Tipo != r.Tipo)
                    Registro.Info("Uso", id + (r.Tipo == TipoDeLectura.SinSesion ? ": sin permiso para leer el uso"
                        : r.Tipo == TipoDeLectura.Caducada ? ": el permiso ha caducado" : ": el permiso es de otra cuenta"));
                s.Tipo = r.Tipo;
                s.Ultima = null;
                s.DatoDe = null;
                s.Fallos = 0;
                s.Causa = null;
                if (s.Cuenta.App != AppDeCuenta.Claude) s.Sesion = SesionDeUso.Falta;
                // Sin sesión no se lanza nada: solo se vuelve a mirar si aparece (y al iniciarla, se lee ya).
                s.Siguiente = ahora + Cadencia;
                break;
            // Si antes ha dado datos, su plan los da: lo de ahora es pasajero.
            case TipoDeLectura.PlanSinUso when s.Ultima is { Ventanas.IsEmpty: false }:
                Fallar(s, r, T.Cuota_CausaServicio, ahora);
                break;
            case TipoDeLectura.SinPrograma or TipoDeLectura.PlanSinUso:
                if (s.Tipo != r.Tipo) Registro.Info("Uso", $"{id}: {(r.Tipo == TipoDeLectura.SinPrograma ? "falta el programa que lee el uso" : "el plan no da datos de uso")}");
                s.Tipo = r.Tipo;
                s.Ultima = r.Lectura;
                s.DatoDe = null;
                s.Fallos = 0;
                s.Causa = null;
                // De Google, sin agy no se sabe.
                if (s.Cuenta.App != AppDeCuenta.Claude) s.Sesion = r.Tipo == TipoDeLectura.PlanSinUso ? SesionDeUso.Iniciada : SesionDeUso.Desconocida;
                s.Siguiente = ahora + Cadencia;
                break;
            default:
                s.Tipo = TipoDeLectura.Fallo;
                Fallar(s, r, T.Cuota_CausaInesperada, ahora);
                break;
        }
    }

    private static void Fallar(Seguimiento s, ResultadoDeLectura r, string porDefecto, DateTimeOffset ahora)
    {
        var causa = r.Causa ?? porDefecto;
        // Si lo ha pedido el usuario, la espera vuelve a empezar desde la más corta.
        if (s.Pedida) s.Fallos = 0;
        if (s.Fallos == 0 || s.Causa != causa) Registro.Aviso("Uso", $"{s.Cuenta.Id}: no se ha podido leer el uso: {causa}");
        s.Causa = causa;
        s.SinRed = r.SinRed;
        s.Siguiente = ahora + Esperas[Math.Min(s.Fallos, Esperas.Length - 1)];
        s.Fallos++;
    }

    /// <summary>Tras una lectura buena: dentro de 10 min o, si antes se reinicia una ventana o acaba el límite, a los 5 s de eso.</summary>
    internal static DateTimeOffset Siguiente(DateTimeOffset ahora, LecturaDeUso lectura)
    {
        var siguiente = ahora + Cadencia;
        foreach (var v in lectura.Ventanas)
            if (v.Reinicio is { } r && r + TrasReinicio > ahora && r + TrasReinicio < siguiente) siguiente = r + TrasReinicio;
        if (lectura.Limite is { } l && l + TrasReinicio > ahora && l + TrasReinicio < siguiente) siguiente = l + TrasReinicio;
        return siguiente;
    }

    /// <summary>Lo que enseña la tarjeta de una cuenta según lo que se sabe de ella.</summary>
    internal static UsoDeCuenta Uso(CuentaDeUso cuenta, Seguimiento s, DateTimeOffset ahora) =>
        Leido(cuenta, s, ahora) with { Inicio = s.Inicio, Leyendo = s.Pedida };

    private static UsoDeCuenta Leido(CuentaDeUso cuenta, Seguimiento s, DateTimeOffset ahora)
    {
        var claude = cuenta.App == AppDeCuenta.Claude;
        switch (s.Tipo)
        {
            case null:
                return new UsoDeCuenta { Sesion = s.Sesion };
            case TipoDeLectura.SinSesion:
                return new UsoDeCuenta
                {
                    Sesion = SesionDeUso.Falta,
                    Error = claude
                        ? new ErrorDeUso(TipoErrorUso.SinSesion, T.Cuota_SinSesion, T.Cuota_SinSesionMotivo)
                        : new ErrorDeUso(TipoErrorUso.SinSesion, T.Cuota_SinSesionGoogle, T.Cuota_SinSesionGoogleMotivo),
                };
            case TipoDeLectura.OtraCuenta:
                return new UsoDeCuenta
                {
                    Sesion = SesionDeUso.Iniciada,
                    Error = new ErrorDeUso(TipoErrorUso.OtraCuenta, T.Cuota_OtraCuenta, T.Cuota_OtraCuentaMotivo),
                };
            case TipoDeLectura.Caducada:
                return new UsoDeCuenta
                {
                    Sesion = SesionDeUso.Iniciada,
                    Error = new ErrorDeUso(TipoErrorUso.Caducado, T.Cuota_Caducado, T.Cuota_CaducadoMotivo),
                };
            case TipoDeLectura.SinPrograma:
                return new UsoDeCuenta
                {
                    Sesion = s.Sesion,
                    Error = claude
                        ? new ErrorDeUso(TipoErrorUso.SinPrograma, T.Cuota_SinPrograma, T.Cuota_SinProgramaMotivo)
                        : new ErrorDeUso(TipoErrorUso.SinPrograma, T.Cuota_SinProgramaGoogle, T.Cuota_SinProgramaGoogleMotivo),
                };
            case TipoDeLectura.PlanSinUso:
                return new UsoDeCuenta
                {
                    Sesion = s.Sesion, Plan = s.Ultima?.Plan,
                    Error = new ErrorDeUso(TipoErrorUso.PlanSinUso, T.Cuota_PlanSinUso, T.Cuota_PlanSinUsoMotivo),
                };
        }
        var plan = s.Ultima?.Plan;
        if (s.Fallos == 0 && s.Ultima is { } l)
            return new UsoDeCuenta { Ventanas = l.Ventanas, Limite = Vigente(l.Limite, ahora), Plan = plan, Nota = l.Nota, Sesion = s.Sesion };
        if (s.Ultima is { } vieja)
        {
            // Con dato: el dato y «Actualizado hace…». El límite, solo si sigue vigente.
            return new UsoDeCuenta
            {
                Ventanas = vieja.Ventanas, Limite = Vigente(vieja.Limite, ahora), Plan = plan, Nota = vieja.Nota, Sesion = s.Sesion,
                Error = new ErrorDeUso(TipoErrorUso.Desactualizado, T.Cuota_Desactualizado, Idiomas.Con(T.Cuota_FalloMotivo, s.Causa))
                {
                    DatoDe = s.DatoDe, Reintento = s.Siguiente, Causa = s.Causa, SinRed = s.SinRed,
                },
            };
        }
        // Sin dato: las barras vacías y «Uso no disponible».
        return new UsoDeCuenta
        {
            Ventanas = [.. new[] { true, false }.Select(cinco => LectorDeClaude.SinDatos(claude ? null : "Gemini", cinco))],
            Sesion = s.Sesion,
            Error = new ErrorDeUso(TipoErrorUso.NoDisponible, T.Cuota_NoDisponible, Idiomas.Con(T.Cuota_FalloMotivo, s.Causa))
            {
                Reintento = s.Siguiente, Causa = s.Causa, SinRed = s.SinRed,
            },
        };
    }

    private static DateTimeOffset? Vigente(DateTimeOffset? limite, DateTimeOffset ahora) => limite > ahora ? limite : null;

    // Publica solo si cambia lo que se enseña de alguna cuenta.
    private void Publicar()
    {
        FotoDeUso foto;
        var ahora = _reloj.GetUtcNow();
        lock (_cerrojo)
        {
            var nueva = _cuentas.Values.ToImmutableDictionary(s => s.Cuenta.Id, s => Uso(s.Cuenta, s, ahora), StringComparer.Ordinal);
            if (nueva.Count == _publicada.PorCuenta.Count && nueva.All(p => _publicada.PorCuenta.TryGetValue(p.Key, out var antes) && p.Value.Equivale(antes))) return;
            _publicada = foto = new FotoDeUso(nueva);
        }
        Cambio?.Invoke(this, foto);
    }

    /// <summary>Lo que se sabe de una cuenta.</summary>
    internal sealed class Seguimiento(CuentaDeUso cuenta, DateTimeOffset siguiente)
    {
        public CuentaDeUso Cuenta { get; set; } = cuenta;
        public DateTimeOffset Siguiente { get; set; } = siguiente;
        public bool EnCurso { get; set; }

        public InicioDePermiso? Inicio { get; set; }

        /// <summary>La próxima lectura la ha pedido el usuario: hasta que acabe, la tarjeta dice que se está leyendo.</summary>
        public bool Pedida { get; set; }

        /// <summary>Se ha pedido otra lectura mientras había una en curso.</summary>
        public bool OtraVez { get; set; }
        public DateTimeOffset? Intento { get; set; }
        public TipoDeLectura? Tipo { get; set; }
        public LecturaDeUso? Ultima { get; set; }
        public DateTimeOffset? DatoDe { get; set; }
        public int Fallos { get; set; }
        public string? Causa { get; set; }
        public bool SinRed { get; set; }
        public SesionDeUso Sesion { get; set; }
    }

    private sealed class InicioEnMarcha(CancellationTokenSource cancelar)
    {
        public CancellationTokenSource Cancelar { get; } = cancelar;
        public CanalDeInicio Canal { get; } = new();
        public Task<ResultadoDeInicio> Tarea { get; set; } = null!;
    }
}
