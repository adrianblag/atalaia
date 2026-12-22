using Atalaia.Estado;

namespace Atalaia.Historial;

/// <summary>Qué se apunta en la bitácora al pasar de una instantánea a la siguiente. Sin estado ni disco: se prueba solo.</summary>
internal static class ReglasDeBitacora
{
    /// <summary>Los porcentajes que se avisan al pasarlos: los mismos en los que la barra cambia de color.</summary>
    public static readonly int[] Topes = [90, 75];

    /// <summary>
    /// Lo que ha pasado en una cuenta entre <paramref name="antes"/> (null la primera vez que se ve) y
    /// <paramref name="c"/>. Las sesiones que ya estaban cuando se abrió Atalaia salen con su hora de inicio; si ya
    /// constaban, las quita <see cref="AlmacenDeHistorial"/>.
    /// </summary>
    public static IEnumerable<Apunte> Comparar(Cuenta? antes, Cuenta c, DateTimeOffset ahora)
    {
        foreach (var s in c.Sesiones.IsDefault ? [] : c.Sesiones)
        {
            Apunte Uno(TipoDeApunte tipo, DateTimeOffset t) => new(t, c.Id, tipo) { Sesion = s.Id, Titulo = s.Titulo };
            if (Buscar(antes, s.Id) is not { } vieja)
            {
                // De la que no se sabe cuándo empezó (Antigravity), solo si aparece con Atalaia ya abierta
                if (s.Empezo is { } empezo) yield return Uno(TipoDeApunte.Empieza, empezo <= ahora ? empezo : ahora);
                else if (antes is not null) yield return Uno(TipoDeApunte.Empieza, ahora);
                if (s.Estado == EstadoSesion.Espera) yield return Uno(TipoDeApunte.Espera, Antes(s.Desde)) with { Pide = s.Pide };
                continue;
            }
            if (vieja.Estado == s.Estado) continue;
            switch (s.Estado)
            {
                case EstadoSesion.Espera: yield return Uno(TipoDeApunte.Espera, Antes(s.Desde)) with { Pide = s.Pide }; break;
                case EstadoSesion.Terminado: yield return Uno(TipoDeApunte.Terminada, Antes(s.Desde)); break;
                case EstadoSesion.Trabajando when vieja.Estado == EstadoSesion.Espera: yield return Uno(TipoDeApunte.Respondida, Antes(s.Desde)); break;
                // De terminada a libre no pasa nada: es que ya la has visto
                case EstadoSesion.Libre when vieja.Estado == EstadoSesion.Espera: yield return Uno(TipoDeApunte.Libre, Antes(s.Desde)); break;
            }
        }
        if (c.Limite is { } hasta && antes?.Limite != hasta) yield return new Apunte(ahora, c.Id, TipoDeApunte.Limite)
        {
            Hasta = hasta,
            Ventana = c.Tope is not { } tope ? null : tope.EsCorta ? SerieDeUso.Corta : tope.EsSemanal ? SerieDeUso.Semana : null,
        };
        // De cerrada a segundo plano no: es lo que se ve al arrancar Atalaia, hasta el primer sondeo
        if (antes is { EstadoApp: not EstadoApp.Cerrada } && c.EstadoApp == EstadoApp.Cerrada) yield return new Apunte(ahora, c.Id, TipoDeApunte.Cerrada);
        else if (antes is { EstadoApp: EstadoApp.Abierta } && c.EstadoApp == EstadoApp.SegundoPlano) yield return new Apunte(ahora, c.Id, TipoDeApunte.SegundoPlano);

        DateTimeOffset Antes(DateTimeOffset t) => t <= ahora ? t : ahora;
    }

    /// <summary>Lo que ha pasado en una ventana de uso: que pase de un tope o que se haya reiniciado.</summary>
    /// <param name="ultimo">El último porcentaje visto, aunque fuera antes de cerrar Atalaia.</param>
    public static Apunte? ComparaUso(string cuenta, SerieDeUso serie, int? ultimo, DateTimeOffset? reinicio, int valor, DateTimeOffset? reinicioNuevo, DateTimeOffset ahora)
    {
        if (ultimo is not int u) return null;
        // El uso solo baja al empezar otra ventana. Que baje un poco con el mismo reinicio es una corrección del servicio
        var otra = reinicio is not { } r || reinicioNuevo is not { } n || (n - r).Duration() > TimeSpan.FromMinutes(10);
        if (valor < u && otra)
            return new Apunte(reinicio is { } t && t <= ahora && ahora - t < TimeSpan.FromDays(1) ? t : ahora, cuenta, TipoDeApunte.Reinicio) { Ventana = serie };
        foreach (var tope in Topes)
            if (u < tope && valor >= tope) return new Apunte(ahora, cuenta, TipoDeApunte.Uso) { Ventana = serie, Porcentaje = tope };
        return null;
    }

    private static Sesion? Buscar(Cuenta? c, string id)
    {
        if (c is null || c.Sesiones.IsDefault) return null;
        foreach (var s in c.Sesiones)
            if (s.Id == id) return s;
        return null;
    }
}
