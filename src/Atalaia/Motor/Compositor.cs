using Atalaia.Diorama;

namespace Atalaia.Motor;

internal enum TipoDeCapa : byte { Parche, Pose, Sprite }

/// <summary>Una capa de la escena, ya horneada: un parche o un sprite en su esquina, o una pose con su <c>desde</c> y su luz.</summary>
internal struct CapaCompuesta
{
    public TipoDeCapa Tipo;

    /// <summary>El parche o el sprite (con su paleta y su tema).</summary>
    public Horneado? Imagen;

    /// <summary>La pose (con la paleta iluminada, si la lleva).</summary>
    public PoseHorneada? Pose;

    /// <summary>Esquina en la habitación: la del parche, la del sprite (ya sin el ancla) o la de la caja de la pose.</summary>
    public int X, Y;

    public double Desde;

    /// <summary>Desde esta fila de la habitación, la pose se pinta con la paleta iluminada (int.MaxValue si no hay luz).</summary>
    public int Corte;
}

/// <summary>Quién se ve en un hueco: su sesión (índice en las sesiones; −1, el del límite sin sesiones), su estado y su <c>desde</c>.</summary>
internal readonly record struct OcupanteCompuesto(int Hueco, int Sesion, EstadoOcupante Estado, double Desde);

/// <summary>
/// El resultado de <see cref="Compositor.Componer"/>: las capas en orden de pintado, los ocupantes, las luces, «+N» y
/// el próximo cambio de estado. Se reutiliza de una composición a otra para no reservar memoria.
/// </summary>
internal sealed class Escena
{
    public List<CapaCompuesta> Capas { get; } = new(48);

    public List<OcupanteCompuesto> Ocupantes { get; } = new(4);

    public Luz[] Luces { get; set; } = [];

    /// <summary>N de «+N»: las sesiones que no se ven.</summary>
    public int Mas { get; set; }

    /// <summary>El próximo instante en que un ocupante pasa a <c>then</c> (<see cref="double.PositiveInfinity"/> si ninguno).</summary>
    public double Cambio { get; set; } = double.PositiveInfinity;

    public Tema Tema { get; set; }

    public Cielo Cielo { get; set; }

    /// <summary>La época de los gorros (una de <c>seasons</c>), o null.</summary>
    public string? Epoca { get; set; }

    /// <summary>
    /// Pinta las capas a 1 × sobre el búfer, que se vacía antes (<c>pintarCapas()</c>), y devuelve el próximo instante en
    /// que cambia la imagen: el de los «then» o el del primer fotograma que cambie.
    /// </summary>
    public double Pintar(uint[] bufer, int ancho, int alto, double t, bool conMovimiento)
    {
        Array.Clear(bufer);
        var siguiente = Cambio;
        foreach (ref readonly var c in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Capas))
        {
            if (c.Tipo == TipoDeCapa.Pose)
            {
                c.Pose!.Pintar(bufer, ancho, alto, c.X, c.Y, c.Desde, t, conMovimiento, c.Corte);
                siguiente = Math.Min(siguiente, TiempoDePose.Siguiente(c.Pose.Pose, c.Desde, t, conMovimiento));
            }
            else Horno.Estampar(bufer, ancho, alto, c.Imagen!, c.X, c.Y);
        }
        return siguiente;
    }
}

/// <summary>
/// La regla de composición (ESQUEMA §9): el port de <c>componer()</c> de <c>pagina/10-motor.js</c>. Pura salvo por la
/// caché del horno, y sin reservar memoria una vez hecha la primera composición de cada habitación.
/// </summary>
internal static class Compositor
{
    public static void Componer(Horno horno, string salaId, EstadoDeSala estado, Tema tema, Cielo cielo, double t, Escena escena, string? epoca = null)
    {
        var contrato = horno.Contrato;
        var R = contrato.Habitaciones[salaId];
        var C = contrato.Composicion;
        var ocupante = contrato.Ocupantes[R.Ocupante];
        var er = estado.Sala;
        var cerrada = er == EstadoSala.Cerrada;
        var paleta = cerrada ? R.PaletaCerrada : R.Paleta;
        escena.Tema = tema;
        escena.Cielo = cielo;
        escena.Epoca = epoca;
        bool Vale(Condicion? cuando) => cuando is null || cuando.Cumple(tema, cielo, er);

        // 1. Quién se ve: la prioridad elige a los maxVisible que se ven (a igual prioridad, el que entró antes); el
        //    resto cuenta para «+N». Los elegidos se sientan por orden de entrada, no de prioridad.
        var sesiones = estado.Sesiones;
        var ocupantes = escena.Ocupantes;
        ocupantes.Clear();
        escena.Mas = 0;
        if (er is EstadoSala.Activa or EstadoSala.Limite)
        {
            Span<int> orden = sesiones.Length <= 32 ? stackalloc int[sesiones.Length] : new int[sesiones.Length];
            for (var i = 0; i < orden.Length; i++) orden[i] = i;
            // Inserción: estable y sin reservar; son pocas sesiones.
            for (var i = 1; i < orden.Length; i++)
            {
                var x = orden[i];
                var px = C.Prioridad.IndexOf(sesiones[x].Estado);
                var j = i - 1;
                while (j >= 0 && C.Prioridad.IndexOf(sesiones[orden[j]].Estado) > px) { orden[j + 1] = orden[j]; j--; }
                orden[j + 1] = x;
            }
            var n = Math.Min(sesiones.Length, C.MaxVisibles);
            var vistas = orden[..n];
            vistas.Sort();
            for (var k = 0; k < n; k++)
            {
                var s = sesiones[vistas[k]];
                ocupantes.Add(new OcupanteCompuesto(k, vistas[k], er == EstadoSala.Limite ? EstadoOcupante.Limite : s.Estado, s.Desde));
            }
            if (er == EstadoSala.Limite && n == 0) ocupantes.Add(new OcupanteCompuesto(0, -1, EstadoOcupante.Limite, 0));
            escena.Mas = sesiones.Length - n;
        }

        // 2. «Una vez»: acabada la pose, el ocupante pasa a «then». También sin movimiento (se ve el still, que es el
        //    último paso, pero el cambio llega igual). Un solo paso: la pose de «then» no se comprueba ahora.
        var cambio = double.PositiveInfinity;
        for (var i = 0; i < ocupantes.Count; i++)
        {
            var o = ocupantes[i];
            Pose? unaVez = null;
            foreach (var capa in ocupante.Estados[o.Estado])
            {
                var pose = contrato.Poses[capa.Pose];
                if (pose.UnaVez) { unaVez = pose; break; }
            }
            if (unaVez is null) continue;
            var fin = o.Desde + TiempoDePose.Duracion(unaVez);
            if (t >= fin) ocupantes[i] = o with { Estado = unaVez.Despues!.Value, Desde = fin };
            else cambio = Math.Min(cambio, fin);
        }
        escena.Cambio = cambio;

        // 3. Luz de cada hueco.
        var huecos = R.Huecos;
        if (escena.Luces.Length != huecos.Length) escena.Luces = new Luz[huecos.Length];
        for (var k = 0; k < huecos.Length; k++)
        {
            Luz luz;
            if (cerrada) luz = C.LuzCerrada;
            else if (er == EstadoSala.Durmiendo) luz = C.LuzDurmiendo;
            else if (Buscar(ocupantes, k) is not { } o) luz = C.LuzHuecoVacio;
            else luz = er == EstadoSala.Limite ? C.LuzLimite : C.LuzPorEstado[o.Estado];
            escena.Luces[k] = luz;
        }

        // 4. Capas en orden de pintado.
        var capas = escena.Capas;
        capas.Clear();
        void Parche(Parche p) => capas.Add(new CapaCompuesta { Tipo = TipoDeCapa.Parche, Imagen = horno.Parche(p, paleta, tema), X = p.X, Y = p.Y });
        void PoseEn(Capa L, int x, int y, double desde, string? de, string? a, int corte)
        {
            var pose = contrato.Poses[L.Pose];
            capas.Add(new CapaCompuesta
            {
                Tipo = TipoDeCapa.Pose,
                Pose = horno.Pose(L.Pose, tema, de, a, epoca),
                X = x + L.X - pose.Origen.X,
                Y = y + L.Y - pose.Origen.Y,
                Desde = desde,
                Corte = corte,
            });
        }
        void Sprite(string id, int x, int y)
        {
            var b = horno.Sprite(id, null, tema);
            capas.Add(new CapaCompuesta { Tipo = TipoDeCapa.Sprite, Imagen = b, X = x - b.AnclaX, Y = y - b.AnclaY });
        }
        void DeOcupantes(Plano z)
        {
            foreach (var o in ocupantes)
            {
                var h = huecos[o.Hueco];
                var lit = h.Luces[escena.Luces[o.Hueco]].Iluminacion.TryGetValue(R.Ocupante, out var a) ? a : null;
                foreach (var L in ocupante.Estados[o.Estado])
                    if (L.Plano == z && Vale(L.Cuando))
                        PoseEn(L, h.X, h.Y, o.Desde, lit is null ? null : ocupante.Paleta, lit, lit is null ? int.MaxValue : h.IluminadoDesdeY);
            }
            if (er == EstadoSala.Durmiendo)
            {
                // Las capas del durmiente, si las hay, sustituyen a las de «durmiendo» del ocupante (la cama).
                var s = R.Durmiente;
                foreach (var L in s.Capas.IsEmpty ? ocupante.Estados[EstadoOcupante.Durmiendo] : s.Capas)
                    if (L.Plano == z && Vale(L.Cuando)) PoseEn(L, s.X, s.Y, 0, null, null, int.MaxValue);
            }
        }

        Parche(R.Fondo);                                                     // fondo (con el cielo de día)
        foreach (var v in R.Ventanas) Parche(v.Cielos[cielo]);              // cielo de cada ventana
        foreach (var p in R.Parches)                                         // parches de atrás
            if (p.Plano == Plano.Detras && Vale(p.Cuando)) Parche(p);
        for (var k = 0; k < huecos.Length; k++)                              // halos
            foreach (var p in huecos[k].Luces[escena.Luces[k]].Parches)
                if (p.Plano == Plano.Detras && Vale(p.Cuando)) Parche(p);
        foreach (var L in R.Ambiente)
            if (L.Plano == Plano.Detras && Vale(L.Cuando)) PoseEn(L, 0, 0, 0, null, null, int.MaxValue);
        if (escena.Mas > 0)
        {
            // Cartel «+N»: en la pared, los personajes pasan por delante.
            var B = C.Cartel;
            int x = R.Cartel.X, y = R.Cartel.Y;
            Sprite(B.Tabla, x, y);
            Sprite(B.Mas, x + B.PosicionMas.X, y + B.PosicionMas.Y);
            Sprite(B.Cifras[Math.Min(escena.Mas, B.Maximo)], x + B.PosicionCifra.X, y + B.PosicionCifra.Y);
        }
        DeOcupantes(Plano.Detras);
        foreach (var p in R.Parches)                                         // delante: mesa, muebles…
            if (p.Plano == Plano.Delante && Vale(p.Cuando)) Parche(p);
        for (var k = 0; k < huecos.Length; k++)                              // portátiles
            foreach (var p in huecos[k].Luces[escena.Luces[k]].Parches)
                if (p.Plano == Plano.Delante && Vale(p.Cuando)) Parche(p);
        foreach (var L in R.Ambiente)
            if (L.Plano == Plano.Delante && Vale(L.Cuando)) PoseEn(L, 0, 0, 0, null, null, int.MaxValue);
        DeOcupantes(Plano.Delante);
    }

    /// <summary>
    /// Si la imagen de la habitación puede depender del cielo: tiene ventanas o algo con <c>when.sky</c>. El espacio no:
    /// así no se sondea el cielo por él.
    /// </summary>
    public static bool DependeDelCielo(Contrato contrato, string salaId)
    {
        var R = contrato.Habitaciones[salaId];
        static bool Mira(Condicion? c) => c?.Cielos is not null;
        if (!R.Ventanas.IsEmpty) return true;
        if (R.Parches.Any(p => Mira(p.Cuando)) || R.Ambiente.Any(L => Mira(L.Cuando)) || R.Durmiente.Capas.Any(L => Mira(L.Cuando))) return true;
        if (R.Huecos.Any(h => h.Luces.Values.Any(l => l.Parches.Any(p => Mira(p.Cuando))))) return true;
        return contrato.Ocupantes[R.Ocupante].Estados.Values.Any(capas => capas.Any(L => Mira(L.Cuando)));
    }

    private static OcupanteCompuesto? Buscar(List<OcupanteCompuesto> ocupantes, int hueco)
    {
        foreach (var o in ocupantes)
            if (o.Hueco == hueco) return o;
        return null;
    }
}
