using Atalaia.Diorama;

namespace Atalaia.Motor;

/// <summary>
/// Qué paso de una pose toca y cuándo cambia (ESQUEMA §6): el port de <c>paso()</c>, <c>siguiente()</c> y
/// <c>duracion()</c> de <c>pagina/10-motor.js</c>, con las mismas operaciones en coma flotante para que el paso salga
/// igual. <c>t</c> y <c>desde</c> son milisegundos del reloj del motor.
/// </summary>
internal static class TiempoDePose
{
    /// <summary>El índice dentro de <c>seq</c>. Sin movimiento, el <c>still</c>.</summary>
    public static int Paso(Pose pose, double desde, double t, bool conMovimiento)
    {
        if (!conMovimiento) return pose.Quieto;
        var n = pose.Secuencia.Length;
        var k = Math.Floor(Math.Max(0, t - desde) * pose.Fps / 1000);
        // k ≥ 0, así que el módulo nunca es negativo. Más allá de int no se llega (meses de reloj), pero se acota igual.
        return pose.UnaVez ? (int)Math.Min(k, n - 1) : (int)(k % n);
    }

    /// <summary>El fotograma (índice de <c>frames</c>) que toca.</summary>
    public static int Fotograma(Pose pose, double desde, double t, bool conMovimiento) =>
        pose.Secuencia[Paso(pose, desde, t, conMovimiento)];

    /// <summary>
    /// El próximo instante en que cambia la imagen de la pose, o <see cref="double.PositiveInfinity"/> si ya no cambia.
    /// Un milisegundo después del cambio, para caer ya dentro del fotograma nuevo (como la página).
    /// </summary>
    public static double Siguiente(Pose pose, double desde, double t, bool conMovimiento)
    {
        var seq = pose.Secuencia;
        var n = seq.Length;
        if (!conMovimiento || n < 2 || pose.Fps == 0) return double.PositiveInfinity;
        var k = Math.Floor(Math.Max(0, t - desde) * pose.Fps / 1000);
        var ahora = seq[pose.UnaVez ? (int)Math.Min(k, n - 1) : (int)(k % n)];
        for (var j = k + 1; j <= k + n; j++)
        {
            if (pose.UnaVez && j >= n) return double.PositiveInfinity;
            if (seq[(int)(j % n)] != ahora) return desde + j * 1000 / pose.Fps + 1;
        }
        return double.PositiveInfinity;
    }

    /// <summary>Lo que dura la secuencia entera: pasos × 1000 / fps.</summary>
    public static double Duracion(Pose pose) => (double)pose.Secuencia.Length * 1000 / pose.Fps;
}
