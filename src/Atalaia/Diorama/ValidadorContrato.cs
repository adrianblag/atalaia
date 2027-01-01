using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Atalaia.Mascotas;
using static Atalaia.Diorama.EstadoOcupante;

namespace Atalaia.Diorama;

/// <summary>
/// Las comprobaciones de ESQUEMA §14 que protegen a la app al leer el contrato: referencias que existen, índices
/// dentro de rango, nada fuera de su lienzo, los conjuntos cerrados completos y los ids que la app pide por nombre.
/// Las de diseño (contraste, ritmo, tono de la luz, legibilidad en gris…) son de gen.js y no se repiten.
/// Los mensajes siguen a los de <c>src/validar.js</c>.
/// </summary>
internal static partial class ValidadorContrato
{
    public const int VersionEsperada = 3;

    /// <summary>Medidas de una habitación, en píxeles de arte.</summary>
    public const int Ancho = 56, Alto = 36;

    private static readonly EstadoOcupante[] EstadosDeHueco = [Trabajando, Espera, Libre, Terminado];
    private static readonly EstadoOcupante[] EstadosEnHueco = [Trabajando, Espera, Libre, Terminado, Limite];
    private static readonly EstadoOcupante[] EstadosDeOcupante = [Trabajando, Espera, Libre, Terminado, Durmiendo, Limite];
    private static readonly int[] TamanosDibujados = [16, 20, 24, 28, 32];
    private static readonly int[] TamanosDerivados = [36, 40, 48];

    [GeneratedRegex(@"^[A-Za-z0-9]+([.-][A-Za-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex Identificador();

    public static List<string> Validar(Contrato contrato)
    {
        var v = new Validacion(contrato);
        v.Todo();
        return v.Errores;
    }

    // Caja de lo opaco de un sprite, relativa a su esquina: basta para saber si algo sale de un lienzo.
    private readonly record struct CajaOpaca(int MinX, int MinY, int MaxX, int MaxY)
    {
        public bool Vacia => MaxX < MinX;

        public static CajaOpaca De(ImmutableArray<string> filas)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (var y = 0; y < filas.Length; y++)
                for (var x = 0; x < filas[y].Length; x++)
                {
                    if (filas[y][x] == '.') continue;
                    minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                }
            return new CajaOpaca(minX, minY, maxX, maxY);
        }
    }

    private sealed class Validacion(Contrato c)
    {
        public List<string> Errores { get; } = [];

        private readonly Dictionary<string, Tamano> _medidas = new(StringComparer.Ordinal);
        private readonly Dictionary<string, CajaOpaca> _opacos = new(StringComparer.Ordinal);
        private readonly HashSet<string> _posesBien = new(StringComparer.Ordinal);
        private readonly HashSet<string> _enHueco = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _otrosUsos = new(StringComparer.Ordinal);

        private void Error(string mensaje) => Errores.Add(mensaje);

        public void Todo()
        {
            if (c.Version != VersionEsperada)
            {
                Error($"version tiene que ser {VersionEsperada} (es {c.Version}): es un contrato de otro esquema");
                return;
            }
            Identificadores();
            Paletas();
            Sprites();
            Poses();
            Ocupantes();
            Composicion();
            Habitaciones();
            Cielo();
            Bandeja();
            PosesDeUnaVez();
            Epocas();
            Mascotas();
            Glifos();
            Tokens();
            Pixel();
            IdsDeLaAppPresentes();
        }

        private static IEnumerable<KeyValuePair<string, T>> Ordenadas<T>(ImmutableDictionary<string, T> d) =>
            d.OrderBy(kv => kv.Key, StringComparer.Ordinal);

        private static bool MismoConjunto<T>(IReadOnlyCollection<T> a, IReadOnlyCollection<T> b) =>
            a.Count == b.Count && a.All(b.Contains) && b.All(a.Contains);

        // ── M. identificadores, y que dos tokens no den la misma clave de recurso ──
        private void Identificadores()
        {
            void Ids<T>(string seccion, ImmutableDictionary<string, T> d)
            {
                foreach (var k in d.Keys.Order(StringComparer.Ordinal))
                    if (!Identificador().IsMatch(k)) Error($"Identificador no válido en {seccion}: «{k}»");
            }
            void Claves<T>(string seccion, ImmutableDictionary<string, T> d)
            {
                var vistas = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var k in d.Keys.Order(StringComparer.Ordinal))
                {
                    var pascal = NombresDeRecurso.Pascal(k);
                    if (vistas.TryGetValue(pascal, out var otro)) Error($"«{otro}» y «{k}» de {seccion} darían la misma clave de recurso ({pascal})");
                    else vistas[pascal] = k;
                }
            }
            Ids("palettes", c.Paletas);
            Ids("sprites", c.Sprites);
            Ids("poses", c.Poses);
            Ids("occupants", c.Ocupantes);
            Ids("rooms", c.Habitaciones);
            Ids("seasons", c.Epocas);
            Ids("mascots.figures", c.Mascotas.Figuras);
            foreach (var (id, a) in Ordenadas(c.Mascotas.Creador.Apartados)) Ids($"mascots.builder.slots.{id}", a.Opciones);
            foreach (var (id, a) in Ordenadas(c.Mascotas.Creador.Colores)) Ids($"mascots.builder.colors.{id}", a);
            Ids("glyphs", c.Glifos);
            var t = c.Tokens;
            Ids("tokens.colors", t.Colores); Claves("tokens.colors", t.Colores);
            Ids("tokens.fonts", t.Fuentes); Claves("tokens.fonts", t.Fuentes);
            Ids("tokens.sizes", t.Medidas); Claves("tokens.sizes", t.Medidas);
            Ids("tokens.pixels", t.Pixeles); Claves("tokens.pixels", t.Pixeles);
            Ids("tokens.motion", t.Movimientos); Claves("tokens.motion", t.Movimientos);
        }

        // ── B. paletas (los colores y los caracteres los comprueba ya la lectura) ──
        private void Paletas()
        {
            foreach (var (id, p) in Ordenadas(c.Paletas))
                if (p.Cantidad == 0) Error($"Paleta vacía: {id}");
        }

        private bool ExistePaleta(string id, string donde)
        {
            if (c.Paletas.ContainsKey(id)) return true;
            Error($"Paleta inexistente «{id}» en {donde}");
            return false;
        }

        // Filas rectangulares y cada carácter con color en su paleta (sin paleta: glifos monocromos).
        private Tamano? FilasOk(ImmutableArray<string> filas, string? paletaId, string donde, bool completo = false)
        {
            if (filas.IsDefaultOrEmpty) { Error($"Sin filas en {donde}"); return null; }
            var ancho = filas[0].Length;
            if (ancho == 0) { Error($"Filas vacías en {donde}"); return null; }
            for (var j = 0; j < filas.Length; j++)
                if (filas[j].Length != ancho) { Error($"Filas irregulares en {donde} (fila {j}: {filas[j].Length} en vez de {ancho})"); return null; }
            var paleta = paletaId is null ? null : c.Paletas.GetValueOrDefault(paletaId);
            var sinColor = new SortedSet<char>();
            var transparente = false;
            foreach (var fila in filas)
                foreach (var ch in fila)
                {
                    if (ch == '.') { transparente |= completo; continue; }
                    if (paleta is not null && !paleta.Contiene(ch)) sinColor.Add(ch);
                }
            if (transparente) Error($"Hueco transparente en {donde} (tiene que ser completo)");
            if (sinColor.Count > 0) Error($"Caracteres sin color en {donde} (paleta {paletaId}): {string.Concat(sinColor)}");
            return new Tamano(ancho, filas.Length);
        }

        // ── C. sprites ──
        private void Sprites()
        {
            foreach (var (id, s) in Ordenadas(c.Sprites))
            {
                var donde = $"sprite {id}";
                if (!ExistePaleta(s.Paleta, donde)) continue;
                if (FilasOk(s.Filas, s.Paleta, donde) is not { } t) continue;
                _medidas[id] = t;
                _opacos[id] = CajaOpaca.De(s.Filas);
                if (s.Ancla.X < 0 || s.Ancla.Y < 0 || s.Ancla.X > t.Ancho || s.Ancla.Y > t.Alto)
                    Error($"Ancla fuera del sprite en {id}: {s.Ancla} (va de 0,0 a {t.Ancho},{t.Alto})");
            }
        }

        // ¿Pinta algo fuera de [0, w) × [0, h) el sprite con su ancla en (x, y)?
        private bool Fuera(string sprite, int x, int y, int w, int h)
        {
            if (!c.Sprites.TryGetValue(sprite, out var s) || !_opacos.TryGetValue(sprite, out var caja) || caja.Vacia) return false;
            int x0 = x - s.Ancla.X, y0 = y - s.Ancla.Y;
            return x0 + caja.MinX < 0 || y0 + caja.MinY < 0 || x0 + caja.MaxX >= w || y0 + caja.MaxY >= h;
        }

        // ── D. poses ──
        private void Poses()
        {
            foreach (var (id, p) in Ordenadas(c.Poses))
            {
                var donde = $"pose {id}";
                var bien = true;
                if (p.Fps is < 1 or > 60) { Error($"fps fuera de 1-60 en {donde}: {p.Fps}"); bien = false; }
                if (p.Fotogramas.IsDefaultOrEmpty) { Error($"Pose sin fotogramas: {id}"); continue; }
                if (p.Secuencia.IsDefaultOrEmpty) { Error($"Pose sin secuencia: {id}"); continue; }
                foreach (var i in p.Secuencia)
                    if (i < 0 || i >= p.Fotogramas.Length) { Error($"seq apunta a un fotograma que no existe en {donde}: {i}"); bien = false; }
                if (p.Quieto < 0 || p.Quieto >= p.Secuencia.Length)
                {
                    Error($"still no válido en {donde}: {p.Quieto} (índice dentro de seq, 0-{p.Secuencia.Length - 1})");
                    bien = false;
                }
                if (p.UnaVez && p.Despues is null) Error($"Pose de una vez sin «then» en {donde}");
                if (!p.UnaVez && p.Despues is not null) Error($"«then» en una pose en bucle: {id}");
                if (p.Despues is { } despues && !despues.EsDeHueco())
                    Error($"«then» tiene que ser un estado de hueco (trabajando, espera, libre, terminado) en {donde}: {despues.ComoJson()}");
                if (p.UnaVez && p.Quieto != p.Secuencia.Length - 1)
                    Error($"En una pose de una vez, still es el último paso ({p.Secuencia.Length - 1}): {donde} tiene {p.Quieto}");
                if (p.Caja.Ancho < 1 || p.Caja.Alto < 1) { Error($"Caja no válida en {donde}"); continue; }
                if (p.Origen.X < 0 || p.Origen.Y < 0 || p.Origen.X > p.Caja.Ancho || p.Origen.Y > p.Caja.Alto)
                    Error($"origin fuera de la caja en {donde}");
                for (var f = 0; f < p.Fotogramas.Length; f++)
                    foreach (var sc in p.Fotogramas[f])
                    {
                        if (!c.Sprites.ContainsKey(sc.Sprite)) { Error($"Sprite inexistente «{sc.Sprite}» en {donde}, fotograma {f}"); bien = false; }
                        else if (Fuera(sc.Sprite, sc.X, sc.Y, p.Caja.Ancho, p.Caja.Alto))
                        {
                            Error($"Fuera de la caja {p.Caja} en {donde}, fotograma {f}: {sc.Sprite}");
                            bien = false;
                        }
                    }
                if (bien) _posesBien.Add(id);
            }
        }

        private bool ExistePose(string id, string donde)
        {
            if (c.Poses.ContainsKey(id)) return true;
            Error($"Pose inexistente «{id}» en {donde}");
            return false;
        }

        // Una pose colocada con su origin en (ox, oy) cabe en la habitación, en todos sus fotogramas.
        private void PoseEn(string poseId, int ox, int oy, string donde)
        {
            if (!c.Poses.TryGetValue(poseId, out var p) || !_posesBien.Contains(poseId)) return;
            int dx = ox - p.Origen.X, dy = oy - p.Origen.Y;
            for (var f = 0; f < p.Fotogramas.Length; f++)
                foreach (var sc in p.Fotogramas[f])
                    if (Fuera(sc.Sprite, sc.X + dx, sc.Y + dy, Ancho, Alto))
                    {
                        Error($"Fuera de la habitación ({Ancho} × {Alto}) en {donde}: {poseId}, fotograma {f}, {sc.Sprite}");
                        return;
                    }
        }

        private void CapasOk(ImmutableArray<Capa> capas, string donde)
        {
            for (var i = 0; i < capas.Length; i++)
            {
                ExistePose(capas[i].Pose, $"{donde}[{i}]");
                if (capas[i].Cuando is { } cuando) CuandoOk(cuando, $"{donde}[{i}]");
            }
        }

        // Una lista presente tiene al menos un valor (vacía no se cumpliría nunca) y un when lleva al menos una lista.
        private void CuandoOk(Condicion w, string donde)
        {
            if (w.Temas is null && w.Cielos is null && w.Estados is null) Error($"when vacío en {donde} (sin condiciones, quítalo)");
            if (w.Temas is { IsEmpty: true }) Error($"Lista vacía en el when de {donde}: theme (no se cumpliría nunca; si no filtra, quítala)");
            if (w.Cielos is { IsEmpty: true }) Error($"Lista vacía en el when de {donde}: sky (no se cumpliría nunca; si no filtra, quítala)");
            if (w.Estados is { IsEmpty: true }) Error($"Lista vacía en el when de {donde}: state (no se cumpliría nunca; si no filtra, quítala)");
        }

        // Dónde va cada pose: las de una vez solo en estados de hueco, el único sitio donde se aplica «then».
        private void Usar(string pose, string? otroUso)
        {
            if (!c.Poses.ContainsKey(pose)) return;
            if (otroUso is null) _enHueco.Add(pose);
            else if (_otrosUsos.TryGetValue(pose, out var lista)) lista.Add(otroUso);
            else _otrosUsos[pose] = [otroUso];
        }

        // ── E. ocupantes ──
        private void Ocupantes()
        {
            foreach (var (oc, o) in Ordenadas(c.Ocupantes))
            {
                ExistePaleta(o.Paleta, $"ocupante {oc}");
                foreach (var e in EstadosDeOcupante)
                    if (!o.Estados.TryGetValue(e, out var capas) || capas.IsDefaultOrEmpty)
                        Error($"El ocupante {oc} no tiene imagen para «{e.ComoJson()}»");
                foreach (var (e, capas) in o.Estados.OrderBy(kv => kv.Key))
                {
                    var q = $"occupants.{oc}.states.{e.ComoJson()}";
                    CapasOk(capas, q);
                    var unaVez = capas.Count(l => c.Poses.TryGetValue(l.Pose, out var p) && p.UnaVez);
                    if (unaVez > 1) Error($"Como mucho una capa de una vez por estado: {q} tiene {unaVez}");
                    foreach (var l in capas) Usar(l.Pose, e.EsDeHueco() ? null : q);
                }
            }
        }

        // ── G. regla de composición ──
        private void Composicion()
        {
            var k = c.Composicion;
            if (!MismoConjunto(k.EstadosSala, [EstadoSala.Cerrada, EstadoSala.Durmiendo, EstadoSala.Activa, EstadoSala.Limite]))
                Error("composition.roomStates tiene que ser cerrada, durmiendo, activa, limite");
            if (!MismoConjunto(k.EstadosHueco, EstadosDeHueco)) Error("composition.slotStates tiene que ser trabajando, espera, libre, terminado");
            if (!k.Prioridad.SequenceEqual(new[] { Espera, Trabajando, Terminado, Libre }))
                Error("composition.priority tiene que ser espera > trabajando > terminado > libre");
            if (k.MaxVisibles < 1) Error($"composition.maxVisible no válido: {k.MaxVisibles}");
            if (k.Luces.Distinct().Count() != k.Luces.Length) Error("composition.lights tiene luces repetidas");
            foreach (var e in EstadosDeHueco)
                if (!k.LuzPorEstado.TryGetValue(e, out var luz) || !k.Luces.Contains(luz)) Error($"Sin luz válida para el estado de hueco {e.ComoJson()}");
            foreach (var (campo, luz) in new[] { ("lightEmptySlot", k.LuzHuecoVacio), ("lightClosed", k.LuzCerrada), ("lightAsleep", k.LuzDurmiendo), ("lightAtLimit", k.LuzLimite) })
                if (!k.Luces.Contains(luz)) Error($"composition.{campo} no es una luz de composition.lights: {luz.ComoJson()}");
            var b = k.Cartel;
            foreach (var s in b.Cifras.Prepend(b.Mas).Prepend(b.Tabla))
            {
                if (!c.Sprites.TryGetValue(s, out var sprite)) Error($"Sprite del cartel inexistente: {s}");
                else if (sprite.Ancla != new Punto(0, 0)) Error($"Los sprites del cartel van con el ancla en 0,0: {s} la tiene en {sprite.Ancla}");
            }
            if (b.Cifras.Length != 10) Error($"El cartel necesita 10 cifras (tiene {b.Cifras.Length})");
            if (b.Maximo is < 1 or > 9) Error($"composition.badge.max tiene que estar entre 1 y 9: {b.Maximo}");
            if (_medidas.TryGetValue(b.Tabla, out var tabla))
            {
                if (Fuera(b.Mas, b.PosicionMas.X, b.PosicionMas.Y, tabla.Ancho, tabla.Alto)) Error($"El cartel: {b.Mas} no cabe en la tabla");
                foreach (var d in b.Cifras)
                    if (Fuera(d, b.PosicionCifra.X, b.PosicionCifra.Y, tabla.Ancho, tabla.Alto)) Error($"El cartel: {d} no cabe en la tabla");
            }
        }

        // ── F. habitaciones ──
        private void Habitaciones()
        {
            var k = c.Composicion;
            var hayTabla = _medidas.TryGetValue(k.Cartel.Tabla, out var tabla);
            foreach (var (id, r) in Ordenadas(c.Habitaciones))
            {
                var donde = $"habitación {id}";
                var ocupante = c.Ocupantes.GetValueOrDefault(r.Ocupante);
                if (ocupante is null) Error($"Ocupante inexistente «{r.Ocupante}» en {donde}");
                if (r.Tamano != new Tamano(Ancho, Alto)) Error($"La {donde} no mide {Ancho} × {Alto}");
                if (!ExistePaleta(r.Paleta, donde) | !ExistePaleta(r.PaletaCerrada, donde)) continue;
                if (!c.Paletas[r.Paleta].Caracteres.SequenceEqual(c.Paletas[r.PaletaCerrada].Caracteres))
                    Error($"La paleta cerrada de {id} no tiene los mismos caracteres que la normal");

                // Fondo completo, sin z ni when.
                var fondo = r.Fondo;
                if (fondo.X != 0 || fondo.Y != 0 || fondo.Filas.Length != Alto || fondo.Filas.Any(f => f.Length != Ancho))
                    Error($"El fondo de {id} tiene que ser de {Ancho} × {Alto} en 0,0");
                FilasOk(fondo.Filas, r.Paleta, $"{donde} (fondo)", completo: true);
                if (fondo.Plano is not null || fondo.Cuando is not null) Error($"El fondo de {id} no lleva z ni when");

                for (var i = 0; i < r.Ventanas.Length; i++)
                {
                    var v = r.Ventanas[i];
                    var q = $"{donde}, ventana {i}";
                    if (v.X < 0 || v.Y < 0 || v.X + v.Ancho > Ancho || v.Y + v.Alto > Alto || v.Ancho < 3 || v.Alto < 3)
                        Error($"Ventana fuera de la habitación: {q}");
                    if (!MismoConjunto(v.Cielos.Keys.ToArray(), c.HorarioCielo.Nombres))
                        Error($"La {q} necesita los cielos {string.Join(", ", c.HorarioCielo.Nombres.Select(n => n.ComoJson()))}");
                    foreach (var (cielo, p) in v.Cielos.OrderBy(kv => kv.Key))
                    {
                        var qc = $"{q}, cielo {cielo.ComoJson()}";
                        if (ParcheOk(p, r.Paleta, qc, conZ: false) is { } t
                            && (p.X != v.X + 1 || p.Y != v.Y + 1 || t.Ancho != v.Ancho - 2 || t.Alto != v.Alto - 2))
                            Error($"El cielo {cielo.ComoJson()} de la {q} tiene que cubrir el interior de la ventana");
                        if (p.Filas.Any(f => f.Contains('.'))) Error($"El cielo {cielo.ComoJson()} de la {q} tiene huecos transparentes (tiene que ser completo)");
                    }
                }
                for (var i = 0; i < r.Parches.Length; i++) ParcheOk(r.Parches[i], r.Paleta, $"{donde}, parche {i}", conZ: true);

                // Huecos y luces.
                if (r.Huecos.Length != k.MaxVisibles) Error($"La {donde} tiene {r.Huecos.Length} huecos y la regla dice {k.MaxVisibles}");
                for (var i = 0; i < r.Huecos.Length; i++)
                {
                    var s = r.Huecos[i];
                    var q = $"{donde}, hueco {i}";
                    if (s.X < 0 || s.Y < 0 || s.X > Ancho || s.Y > Alto) Error($"Hueco fuera de la habitación: {q}");
                    foreach (var nivel in k.Luces)
                        if (!s.Luces.ContainsKey(nivel)) Error($"Falta la luz «{nivel.ComoJson()}» en {q}");
                    foreach (var (nivel, luz) in s.Luces.OrderBy(kv => kv.Key))
                    {
                        var q2 = $"{q}, luz {nivel.ComoJson()}";
                        if (!k.Luces.Contains(nivel)) Error($"Luz desconocida «{nivel.ComoJson()}» en {q}");
                        foreach (var (oc, lit) in Ordenadas(luz.Iluminacion))
                        {
                            if (oc != r.Ocupante) { Error($"La clave de lit es el ocupante de la habitación ({r.Ocupante}), no «{oc}»: {q2}"); continue; }
                            if (ocupante is null || !c.Paletas.TryGetValue(ocupante.Paleta, out var propia) || !ExistePaleta(lit, q2)) continue;
                            var faltan = propia.Caracteres.Where(ch => !c.Paletas[lit].Contiene(ch)).ToArray();
                            if (faltan.Length > 0) Error($"La paleta iluminada {lit} no tiene todos los caracteres de {ocupante.Paleta} (la de {oc}): {new string(faltan)} en {q2}");
                        }
                        for (var j = 0; j < luz.Parches.Length; j++) ParcheOk(luz.Parches[j], r.Paleta, $"{q2}, parche {j}", conZ: true);
                    }
                    // Cada estado que puede ir en un hueco (los de hueco y «limite»), colocado aquí, cabe en la habitación.
                    if (ocupante is not null)
                        foreach (var e in EstadosEnHueco)
                            if (ocupante.Estados.TryGetValue(e, out var capas))
                                foreach (var l in capas) PoseEn(l.Pose, s.X + l.X, s.Y + l.Y, $"{q} ({e.ComoJson()})");
                }

                // Durmiente: sus capas, si las hay, sustituyen a las de «durmiendo».
                CapasOk(r.Durmiente.Capas, $"{donde}, durmiente");
                foreach (var l in r.Durmiente.Capas) Usar(l.Pose, $"rooms.{id}.sleeper.layers");
                var sueno = !r.Durmiente.Capas.IsDefaultOrEmpty ? r.Durmiente.Capas
                    : ocupante is not null && ocupante.Estados.TryGetValue(Durmiendo, out var dormido) ? dormido : [];
                foreach (var l in sueno) PoseEn(l.Pose, r.Durmiente.X + l.X, r.Durmiente.Y + l.Y, $"{donde} (durmiente)");

                CapasOk(r.Ambiente, $"{donde}, ambiente");
                foreach (var l in r.Ambiente)
                {
                    Usar(l.Pose, $"rooms.{id}.ambient");
                    PoseEn(l.Pose, l.X, l.Y, $"{donde} (ambiente {l.Pose})");
                }

                if (hayTabla && (r.Cartel.X < 0 || r.Cartel.Y < 0 || r.Cartel.X + tabla.Ancho > Ancho || r.Cartel.Y + tabla.Alto > Alto))
                    Error($"El cartel «+N» no cabe en {donde}");
            }
        }

        private Tamano? ParcheOk(Parche p, string paletaId, string que, bool conZ)
        {
            if (conZ && p.Plano is null) Error($"Falta z (back o front) en {que}");
            if (!conZ && (p.Plano is not null || p.Cuando is not null)) Error($"Este parche no lleva z ni when: {que}");
            var d = FilasOk(p.Filas, paletaId, que);
            if (d is { } t && (p.X < 0 || p.Y < 0 || p.X + t.Ancho > Ancho || p.Y + t.Alto > Alto)) Error($"Parche fuera de la habitación: {que}");
            if (p.Cuando is { } cuando) CuandoOk(cuando, que);
            return d;
        }

        // ── H. cielo (el formato HH:MM lo comprueba ya la lectura) ──
        private void Cielo()
        {
            var h = c.HorarioCielo;
            if (!h.Nombres.SequenceEqual(new[] { Diorama.Cielo.Dia, Diorama.Cielo.Atardecer, Diorama.Cielo.Noche }))
                Error("sky.names tiene que ser dia, atardecer, noche");
            if (h.Meses.Length != 12) Error($"sky.months necesita 12 meses (tiene {h.Meses.Length})");
            for (var i = 0; i < h.Meses.Length; i++)
                if (h.Meses[i].Salida >= h.Meses[i].Puesta) Error($"sky.months[{i}]: el sol sale ({h.Meses[i].Salida:HH\\:mm}) después de ponerse ({h.Meses[i].Puesta:HH\\:mm})");
            foreach (var (nombre, m) in new[] { ("dawn", h.Alba), ("dusk", h.Ocaso) })
                if (m.Antes < 0 || m.Despues < 0) Error($"sky.{nombre}: before y after tienen que ser enteros ≥ 0");
        }

        // ── I. bandeja ──
        private void Bandeja()
        {
            var b = c.Bandeja;
            foreach (var n in TamanosDibujados)
                if (!b.Dibujados.Contains(n)) Error($"Falta el tamaño dibujado {n} en la bandeja");
            if (!b.Barras.SequenceEqual(new[] { Barra.Claro, Barra.Oscuro })) Error("tray.bars tiene que ser claro, oscuro");
            foreach (var e in new[] { EstadoIcono.Reposo, EstadoIcono.Trabajando, EstadoIcono.Espera, EstadoIcono.Limite })
                if (!b.Estados.Contains(e)) Error($"Falta el estado {e.ComoJson()} en la bandeja");
            var todos = b.Estados.Concat(b.EstadosOpcionales).Distinct().ToArray();
            if (!todos.Contains(EstadoIcono.Terminado)) Error("Falta el estado terminado en la bandeja (la app lo enseña con general.terminado)");
            if (!MismoConjunto(b.ColoresBarra.Keys.ToArray(), b.Barras)) Error("tray.barColors necesita un color para cada barra (claro, oscuro)");
            foreach (var (n, porBarra) in b.Iconos.OrderBy(kv => kv.Key))
            {
                if (!b.Dibujados.Contains(n)) Error($"Icono de un tamaño no declarado en tray.drawn: {n}");
                foreach (var (barra, porEstado) in porBarra.OrderBy(kv => kv.Key))
                {
                    if (!b.Barras.Contains(barra)) Error($"Barra desconocida en tray.icons.{n}: {barra.ComoJson()}");
                    foreach (var e in porEstado.Keys.Order())
                        if (!todos.Contains(e)) Error($"Estado desconocido en tray.icons.{n}.{barra.ComoJson()}: {e.ComoJson()}");
                }
            }
            foreach (var n in b.Dibujados)
                foreach (var barra in b.Barras)
                    foreach (var e in todos)
                    {
                        var q = $"bandeja {n} px, barra {barra.ComoJson()}, {e.ComoJson()}";
                        if (b.Pose(n, barra, e) is not { } id) { Error($"Falta el icono: {q}"); continue; }
                        if (!ExistePose(id, q)) continue;
                        Usar(id, $"tray.icons.{n}.{barra.ComoJson()}.{e.ComoJson()}");
                        var p = c.Poses[id];
                        if (p.Caja != new Tamano(n, n)) Error($"Cada fotograma tiene que medir {n} × {n}: {q} ({id} mide {p.Caja})");
                        if (p.Origen != new Punto(0, 0)) Error($"Los iconos van con origin 0,0: {id}");
                    }
            foreach (var n in TamanosDerivados)
                if (!b.Derivados.Any(d => d.Tamano == n)) Error($"Falta la regla del tamaño derivado {n}");
            foreach (var d in b.Derivados)
            {
                if (!b.Dibujados.Contains(d.Desde)) Error($"El tamaño derivado {d.Tamano} sale de uno no dibujado: {d.Desde}");
                if (d.Escala < 1 || d.Margen < 0 || d.Desde * d.Escala + 2 * d.Margen != d.Tamano)
                    Error($"Regla mal hecha para {d.Tamano}: {d.Desde} × {d.Escala} + 2 × {d.Margen}");
            }
        }

        // ── D bis. poses de una vez: solo en estados de hueco (fuera de ellos, «then» no tendría efecto) ──
        private void PosesDeUnaVez()
        {
            foreach (var (id, p) in Ordenadas(c.Poses))
            {
                if (!p.UnaVez) continue;
                if (!_enHueco.Contains(id))
                    Error($"La pose de una vez {id} no es de ningún estado de hueco de un ocupante: fuera de los huecos, las poses van en bucle");
                foreach (var otro in _otrosUsos.GetValueOrDefault(id) ?? [])
                    Error($"Una pose de una vez solo puede ir en los estados de hueco (trabajando, espera, libre, terminado): {id} está en {otro}");
            }
        }

        // ── P. gorros de la época en las habitaciones ──
        private void Epocas()
        {
            foreach (var (epoca, e) in Ordenadas(c.Epocas))
                foreach (var (id, g) in Ordenadas(e.Gorros))
                {
                    if (!c.Sprites.ContainsKey(id)) Error($"El gorro de {epoca} es de un sprite inexistente: {id}");
                    if (!c.Sprites.ContainsKey(g.Sprite)) Error($"Sprite inexistente «{g.Sprite}» en los gorros de {epoca}");
                }
        }

        // ── Q. mascotas: todo lo que el taller busca por nombre está, y cada letra tiene color ──
        private void Mascotas()
        {
            var m = c.Mascotas;
            var b = m.Creador;
            var gorro = ExistePaleta(m.PaletaDelGorro, "mascots.hat") ? c.Paletas[m.PaletaDelGorro].Caracteres : [];
            foreach (var (donde, id) in m.Orden.Select(id => ("mascots.order", id)).Prepend(("mascots.default", m.DeSerie)))
                if (!m.Figuras.ContainsKey(id) && !b.DeSerie.ContainsKey(id)) Error($"Mascota inexistente «{id}» en {donde}");
            if (!m.Orden.Contains(m.DeSerie)) Error($"mascots.order no trae la mascota de serie, {m.DeSerie}");

            foreach (var (id, f) in Ordenadas(m.Figuras))
            {
                var q = $"mascota {id}";
                if (f.Paleta is null) Error($"Falta la paleta de la {q}");
                else if (ExistePaleta(f.Paleta, q)) FiguraOk(f, [.. c.Paletas[f.Paleta].Caracteres, .. gorro], q);
            }

            if (!MismoConjunto(b.Apartados.Keys.ToArray(), Personaje.Apartados)) Error($"mascots.builder.slots tiene que ser {string.Join(", ", Personaje.Apartados)}");
            else if (!MismoConjunto(b.Gamas.Keys.ToArray(), Personaje.Gamas) || !MismoConjunto(b.Colores.Keys.ToArray(), Personaje.Gamas)
                || !MismoConjunto(b.OrdenDeColores.Keys.ToArray(), Personaje.Gamas)) Error($"Las gamas de mascots.builder tienen que ser {string.Join(", ", Personaje.Gamas)}");
            else CreadorOk(b, gorro);
        }

        private void CreadorOk(Creador b, ImmutableArray<char> gorro)
        {
            if (!MismoConjunto(b.Capas, Personaje.Apartados)) Error("mascots.builder.layers no trae todos los apartados");
            foreach (var letra in b.Tintas.Keys.Concat(b.Apartados["top"].Opciones.Values.SelectMany(o => o.Mangas.SelectMany(m => new[] { m.Key, m.Value }))).Distinct())
                if (letra.Length != 1 || !Paleta.EsCaracterValido(letra[0])) Error($"Letra no válida en mascots.builder: «{letra}»");
            foreach (var (gama, colores) in Ordenadas(b.Colores))
            {
                if (!MismoConjunto(colores.Keys.ToArray(), b.OrdenDeColores[gama])) Error($"mascots.builder.colorOrder.{gama} no trae todos los colores");
                foreach (var (id, tonos) in Ordenadas(colores))
                    if (tonos.Length != b.Gamas[gama].Length) Error($"El color {id} de {gama} tiene {tonos.Length} tonos y la gama, {b.Gamas[gama].Length} letras");
            }
            HashSet<char> letras = [.. gorro, .. b.Tintas.Keys.Concat(b.Gamas.Values).SelectMany(x => x), .. b.Apartados["top"].Opciones.Values.SelectMany(o => o.Mangas.Keys).SelectMany(x => x)];
            FiguraOk(b.Cuerpo, letras, "mascots.builder.body");
            foreach (var (apartado, a) in Ordenadas(b.Apartados))
            {
                if (a.Orden.IsDefaultOrEmpty || !MismoConjunto(a.Orden, a.Opciones.Keys.ToArray())) Error($"mascots.builder.slots.{apartado}.order no trae todas las opciones");
                foreach (var (id, o) in Ordenadas(a.Opciones))
                    foreach (var (pieza, cuerpo, donde) in new (TrozosDePieza, DibujoDeMascota, string)[] { (o, b.Cuerpo, $"pieza {apartado} {id}"), (o.Mini, b.Cuerpo.Mini, $"pieza {apartado} {id}, mini") })
                    {
                        // Los del cuerpo lo cambian: no pueden salirse de él
                        TrozosOk(pieza.Cuerpo, letras, donde, cuerpo, margen: 0);
                        TrozosOk([.. pieza.Detras, .. pieza.Encima, .. pieza.Delante], letras, donde, cuerpo);
                    }
            }
            if (!b.DeSerie.ContainsKey(Creador.Inicio)) Error($"Falta el personaje «{Creador.Inicio}», con el que empieza el creador");
            foreach (var (id, p) in Ordenadas(b.DeSerie))
                if (b.Apartados.Values.All(a => !a.Orden.IsDefaultOrEmpty) && b.Ajustar(p) != p) Error($"El personaje {id} pide una pieza o un color que no existe");
        }

        private void FiguraOk(Figura f, HashSet<char> letras, string donde)
        {
            DibujoOk(f, letras, donde);
            DibujoOk(f.Mini, letras, donde + ", mini");
            foreach (var (lado, d) in f.Tallas.OrderBy(kv => kv.Key)) DibujoOk(d, letras, $"{donde}, {lado} px");
            if (f.Filas.IsDefaultOrEmpty) return;
            if (f.Talle < 0 || f.Talle >= f.Filas.Length) Error($"waist fuera del dibujo en {donde}: {f.Talle}");
            TrozosOk([.. f.Brazos.Medio, .. f.Brazos.Arriba, .. f.EnIcono], letras, donde, f);
            foreach (var (pose, p) in Ordenadas(f.Propias))
            {
                if (!Enum.GetValues<PoseDeMascota>().Any(x => Taller.Nombre(x) == pose)) Error($"Pose desconocida en {donde}: {pose}");
                TrozosOk([new Trozo { X = 0, Y = 0, Filas = p.Filas }], letras, $"{donde}, {pose}", f);
            }
        }

        private void DibujoOk(DibujoDeMascota d, HashSet<char> letras, string donde)
        {
            if (FilasOk(d.Filas, null, donde) is null) return;
            TrozosOk([new Trozo { X = 0, Y = 0, Filas = d.Filas }], letras, donde, d);
            TrozosOk([.. d.Detras, .. d.Encima, .. d.Delante, .. d.Ojos.Cerrados, .. d.Ojos.Cansados, .. d.Ojos.Felices, .. d.Gorros.Values.SelectMany(t => t), .. d.Gestos?.Values.SelectMany(t => t) ?? []], letras, donde, d);
            if (d.Ojos.Cerrados.IsDefaultOrEmpty) Error($"Sin ojos cerrados en {donde}");
            foreach (var epoca in c.Epocas.Keys.Order(StringComparer.Ordinal))
                if (!d.Gorros.ContainsKey(epoca)) Error($"Falta el gorro de {epoca} en {donde}");
            foreach (var (de, a) in Ordenadas(d.Apaga))
                if (de.Length != 1 || a.Length != 1 || !letras.Contains(a[0])) Error($"off no válido en {donde}: {de} → {a}");
        }

        // Cada trozo cabe en la rejilla del taller (el dibujo y su margen) y cada letra tiene color; el espacio y el punto no pintan
        private void TrozosOk(ImmutableArray<Trozo> trozos, HashSet<char> letras, string donde, DibujoDeMascota d, int margen = Taller.Margen)
        {
            if (d.Filas.IsDefaultOrEmpty) return;
            var sinColor = new SortedSet<char>(trozos.SelectMany(t => t.Filas).SelectMany(f => f).Where(ch => ch is not (' ' or '.') && !letras.Contains(ch)));
            if (sinColor.Count > 0) Error($"Caracteres sin color en {donde}: {string.Concat(sinColor)}");
            if (trozos.Any(t => t.X < -margen || t.Y < -margen || t.Y + t.Filas.Length > d.Filas.Length + margen || t.Filas.Any(f => t.X + f.Length > d.Filas[0].Length + margen)))
                Error($"Un trozo se sale del dibujo en {donde}");
        }

        // ── J. glifos ──
        private void Glifos()
        {
            foreach (var (id, g) in Ordenadas(c.Glifos))
            {
                var q = $"glifo {id}";
                if (g.Caja.Ancho < 1 || g.Caja.Alto < 1) { Error($"Caja no válida en {q}"); continue; }
                if (g.Mono)
                {
                    if (g.Paleta is not null) Error($"Un glifo monocromo no lleva paleta: {id}");
                    if (g.Filas.Any(f => f.Any(ch => ch is not ('#' or '.')))) Error($"Un glifo monocromo solo usa «#» y «.»: {id}");
                    FilasOk(g.Filas, null, q);
                }
                else if (g.Paleta is null) Error($"Un glifo de color necesita paleta: {id}");
                else if (ExistePaleta(g.Paleta, q)) FilasOk(g.Filas, g.Paleta, q);
                if (g.Filas.Length != g.Caja.Alto || g.Filas.Any(f => f.Length != g.Caja.Ancho))
                    Error($"La caja del glifo {id} ({g.Caja}) tiene que medir lo mismo que sus filas");
            }
        }

        // ── K. tokens (el contraste lo comprueba gen.js; la app no lo usa) ──
        private void Tokens()
        {
            var t = c.Tokens;
            foreach (var (k, f) in Ordenadas(t.Fuentes))
            {
                var q = $"tokens.fonts.{k}";
                if (string.IsNullOrWhiteSpace(f.Familia) || string.IsNullOrWhiteSpace(f.Respaldo)) Error($"Familia vacía en {q}");
                if (!(f.Tamano > 0)) Error($"Tamaño no válido en {q}: {f.Tamano}");
                if (!(f.AltoLinea >= f.Tamano)) Error($"lineHeight menor que el tamaño en {q}");
                if (f.Peso is < 1 or > 999) Error($"Peso no válido en {q}: {f.Peso} (1-999)");
            }
            foreach (var (k, v) in Ordenadas(t.Medidas))
                if (!(v >= 0)) Error($"Medida negativa: tokens.sizes.{k}");
            foreach (var (k, v) in Ordenadas(t.Pixeles))
            {
                if (v < 0) Error($"Medida negativa: tokens.pixels.{k}");
                if (t.Medidas.ContainsKey(k)) Error($"La medida «{k}» está a la vez en tokens.sizes (DIP) y en tokens.pixels (unidades P)");
            }
            foreach (var (k, m) in Ordenadas(t.Movimientos))
            {
                var q = $"tokens.motion.{k}";
                if (m.Ms < 1) Error($"Duración no válida en {q}: {m.Ms} ms (un entero, al menos 1)");
                if (m.Pasos < 0) Error($"steps no válido en {q}: {m.Pasos} (0 = continuo; n = en n saltos)");
                if (m.Repeticiones < 1) Error($"repeat no válido en {q}: {m.Repeticiones} (un entero, al menos 1)");
            }
        }

        // ── L. regla P: la tabla del contrato cuadra con la que calcula la app ──
        private void Pixel()
        {
            var px = c.Pixel;
            if (px.Base != EscalaPixel.Base || px.Redondeo != "awayFromZero") Error("pixel: base 2 y redondeo awayFromZero (así calcula P la app)");
            foreach (var (escala, p) in new[] { (1.0, 2), (1.25, 3), (1.5, 3), (1.75, 4) })
            {
                var fila = px.Tabla.FirstOrDefault(f => f.Escala == escala);
                if (fila is null || fila.P != p) Error($"pixel.table: a {escala * 100} % P tiene que ser {p}");
            }
            foreach (var fila in px.Tabla)
                if (!(fila.Escala > 0) || fila.P != EscalaPixel.P(fila.Escala)) Error($"pixel.table: {fila.Escala} → {fila.P} no sigue la regla P = round(2 × escala)");
        }

        // ── O. lo que la app pide por nombre (ESQUEMA §2) ──
        private void IdsDeLaAppPresentes()
        {
            foreach (var id in IdsDeLaApp.Poses)
            {
                if (!c.Poses.TryGetValue(id, out var p)) Error($"Falta la pose {id}, que la app pide por nombre (ESQUEMA §2)");
                else if (p.UnaVez) Error($"La pose {id} la pide la app por nombre y va siempre en bucle (once = false)");
            }
            foreach (var id in IdsDeLaApp.Glifos)
                if (!c.Glifos.ContainsKey(id)) Error($"Falta el glifo «{id}», que la app pide por nombre (ESQUEMA §12)");
            void Tokens<T>(string seccion, ImmutableArray<string> ids, ImmutableDictionary<string, T> d)
            {
                foreach (var id in ids)
                    if (!d.ContainsKey(id)) Error($"Falta el token «{id}» en {seccion}, que la app pide por nombre (ESQUEMA §13)");
            }
            var t = c.Tokens;
            Tokens("tokens.colors", IdsDeLaApp.Colores, t.Colores);
            Tokens("tokens.fonts", IdsDeLaApp.Fuentes, t.Fuentes);
            Tokens("tokens.sizes", IdsDeLaApp.Medidas, t.Medidas);
            Tokens("tokens.pixels", IdsDeLaApp.Pixeles, t.Pixeles);
            Tokens("tokens.motion", IdsDeLaApp.Movimientos, t.Movimientos);
        }
    }
}
