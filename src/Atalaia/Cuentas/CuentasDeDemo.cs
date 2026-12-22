using System.Collections.Immutable;
using Atalaia.Ajustes;
using Atalaia.Estado;

namespace Atalaia.Cuentas;

/// <summary>
/// La fuente de <c>--demo</c> con los ajustes de las cuentas aplicados, como hace <see cref="FuenteDeCuentas"/> con las
/// reales: el nombre que ha puesto el usuario, el orden de Ajustes y sin las ocultas. Así Ajustes se puede probar entero
/// con los datos de demo.json (los ajustes de <c>--demo</c> viven en memoria y no se escriben).
/// </summary>
public sealed class CuentasDeDemo : FuenteDeEstado
{
    private readonly IFuenteDeEstado _demo;
    private readonly AlmacenDeAjustes _ajustes;

    /// <param name="demo">Las cuentas de demo.json, tal cual (con su escenario).</param>
    /// <param name="ajustes">Los ajustes de <c>--demo</c>, en memoria.</param>
    /// <param name="hiloInterfaz">Donde se publica y se avisa.</param>
    public CuentasDeDemo(IFuenteDeEstado demo, AlmacenDeAjustes ajustes, SynchronizationContext hiloInterfaz)
        : base(Aplicar(demo.Instantanea, ajustes.Actuales), hiloInterfaz)
    {
        _demo = demo;
        _ajustes = ajustes;
        _demo.Cambio += AlCambiarLaDemo;
        _ajustes.Cambio += AlCambiarLosAjustes;
    }

    /// <summary>
    /// Todas las cuentas de la demo, también las ocultas, en el orden del panel y con sus ajustes (para Ajustes ›
    /// Cuentas), como <see cref="FuenteDeCuentas.Fichas"/>. El nombre por defecto es el de demo.json.
    /// </summary>
    public ImmutableArray<FichaDeCuenta> Fichas => Fichar(_demo.Instantanea, _ajustes.Actuales);

    /// <summary>Han cambiado las <see cref="Fichas"/> (otro escenario o los ajustes de una cuenta). En el hilo de la interfaz.</summary>
    public event EventHandler? FichasCambiadas;

    /// <summary>
    /// Las cuentas visibles, en el orden de los ajustes (las que no tienen ajustes, detrás y en su orden), con el nombre
    /// y la habitación elegidos.
    /// </summary>
    internal static Instantanea Aplicar(Instantanea demo, AjustesApp ajustes)
    {
        var cuentas = ImmutableArray.CreateBuilder<Cuenta>(demo.Cuentas.Length);
        foreach (var a in ajustes.PorCuenta)
            if (!a.Oculta && demo.Buscar(a.Id) is { } c) cuentas.Add(c with { Nombre = a.Nombre ?? c.Nombre, Sala = a.Sala ?? c.Sala });
        foreach (var c in demo.Cuentas)
            if (ajustes.De(c.Id) is null) cuentas.Add(c);
        return new Instantanea(cuentas.ToImmutable());
    }

    internal static ImmutableArray<FichaDeCuenta> Fichar(Instantanea demo, AjustesApp ajustes)
    {
        var todas = ajustes.PorCuenta.Where(a => a.Oculta).Aggregate(ajustes, (aj, a) => aj.ConOculta(a.Id, false));
        return [.. Aplicar(demo, todas).Cuentas.Select(c => new FichaDeCuenta
        {
            Id = c.Id,
            App = c.App,
            Nombre = c.Nombre,
            NombrePorDefecto = demo.Buscar(c.Id)!.Nombre,
            Sala = c.Sala,
            Oculta = ajustes.De(c.Id)?.Oculta ?? false,
            EstadoApp = c.EstadoApp,
            Preparacion = c.Preparacion,
        })];
    }

    protected override void Cerrar()
    {
        _demo.Cambio -= AlCambiarLaDemo;
        _ajustes.Cambio -= AlCambiarLosAjustes;
        _demo.Dispose();
    }

    private void AlCambiarLaDemo(object? sender, Instantanea demo)
    {
        Publicar(Aplicar(demo, _ajustes.Actuales));
        FichasCambiadas?.Invoke(this, EventArgs.Empty);
    }

    private void AlCambiarLosAjustes(object? sender, CambioDeAjustes e)
    {
        // Un ajuste general (animaciones, atajo…) no cambia las cuentas.
        if (e.Antes.PorCuenta.SequenceEqual(e.Ahora.PorCuenta)) return;
        Publicar(Aplicar(_demo.Instantanea, e.Ahora));
        FichasCambiadas?.Invoke(this, EventArgs.Empty);
    }
}
