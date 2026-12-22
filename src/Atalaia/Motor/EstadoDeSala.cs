using System.Collections.Immutable;
using Atalaia.Diorama;
using Atalaia.Estado;

namespace Atalaia.Motor;

/// <summary>
/// La entrada de la composición (ESQUEMA §9): el estado de la habitación y una entrada por sesión, en orden de
/// entrada (el motor elige quién se ve). Se compara por contenido.
/// </summary>
public sealed record EstadoDeSala(EstadoSala Sala, ImmutableArray<SesionEnSala> Sesiones)
{
    /// <summary>
    /// El port de <c>estadoSala</c> (<c>pagina/20-panel.js</c>): app cerrada → <c>cerrada</c>; en el límite →
    /// <c>limite</c>; en segundo plano y sin sesiones → <c>durmiendo</c>; si no, <c>activa</c>. Las sesiones solo
    /// cuentan en <c>activa</c> y <c>limite</c>, con su <c>desde</c> pasado al reloj del motor por <paramref name="instante"/>.
    /// </summary>
    public static EstadoDeSala De(Cuenta cuenta, Func<DateTimeOffset, double> instante)
    {
        var sesiones = cuenta.Sesiones.IsDefault ? [] : cuenta.Sesiones;
        var sala = cuenta.EstadoApp == EstadoApp.Cerrada ? EstadoSala.Cerrada
            : cuenta.EnLimite ? EstadoSala.Limite
            : cuenta.EstadoApp == EstadoApp.SegundoPlano && sesiones.IsEmpty ? EstadoSala.Durmiendo
            : EstadoSala.Activa;
        if (sala is not (EstadoSala.Activa or EstadoSala.Limite)) return new EstadoDeSala(sala, []);
        var huecos = ImmutableArray.CreateBuilder<SesionEnSala>(sesiones.Length);
        foreach (var s in sesiones) huecos.Add(new SesionEnSala(s.Id, s.Estado.ComoOcupante(), instante(s.Desde)));
        return new EstadoDeSala(sala, huecos.MoveToImmutable());
    }

    public bool Equals(EstadoDeSala? otro) =>
        otro is not null && Sala == otro.Sala && Sesiones.AsSpan().SequenceEqual(otro.Sesiones.AsSpan());

    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(Sala);
        foreach (var s in Sesiones) h.Add(s);
        return h.ToHashCode();
    }
}

/// <summary>Una sesión en la habitación: su id, el estado de su ocupante y desde cuándo (ms del reloj del motor).</summary>
public readonly record struct SesionEnSala(string Id, EstadoOcupante Estado, double Desde);
