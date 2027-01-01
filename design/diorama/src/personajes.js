'use strict';
/* Dueño: personajes.
 *
 * Clawd, mini-Clawd, Arco y sus efectos: paletas, sprites, poses y ocupantes por
 * estado. Las máscaras de Clawd salen de la v1 y su silueta canónica no cambia; las caras, el brazo de «te
 * espera», el sueño en la mesa, el salto y Arco están rehechos para la v2.
 *
 * Coordenadas: cada sprite tiene un ancla y una colocación {sprite, x, y} pone el
 * ANCLA en (x, y). Los cuerpos se anclan abajo en el centro (los pies); los efectos,
 * arriba a la izquierda.
 *
 * Geometría del hueco de mesa (la que tienen que respetar las habitaciones de Clawd),
 * respecto al punto del hueco (X, Y), que es donde caen los pies de Clawd:
 *   - tablero: filas Y − 1 (canto de atrás, sobre el que asoma el contorno de los pies) e Y;
 *   - portátil abierto de 10 × 4 en (X − 5, Y − 5) y cerrado de 10 × 2 en (X − 5, Y − 3), delante (z front);
 *   - luz de pantalla (litFromY) desde Y − 7: los brazos y lo que tapa el portátil;
 *   - Clawd ocupa de X − 11 a X + 10 (22 de ancho) y de Y − 12 a Y − 1 de pie; con el
 *     brazo en alto y el bocadillo llega a Y − 26, y en lo alto del salto, a Y − 21.
 * Arco: el punto del hueco es donde quedan sus pies cuando flota en reposo; la sombra
 * cae 4 filas más abajo (Y + 4) y los propulsores, entre medias.
 */
const U = require('./util');

const PREFIJOS = ['clawd', 'mini', 'arco', 'fx'];

/* ───────────── paletas ───────────── */
// Clawd: contorno, luz, cuerpo, sombra y ojos (sin brillo ni colorete: rompen el «ojo hueco» del logo).
const CP = { o: '#4A1D10', h: '#F4A584', c: '#D77757', s: '#A64F35', e: '#2A110A' };
// Clawd iluminado por la pantalla (solo las filas que la miran, litFromY): fría, ámbar y tenue.
const CPq = { h: ['#F6B4A0', '#FBC9BA'], c: ['#E2897A', '#E8A496'], s: ['#B45E4E', '#C47A6C'] };
const CPa = { h: ['#F8BE86', '#FFD08F'], c: ['#E48E5C', '#EDA15F'], s: ['#B5603A', '#C67A40'] };
const CPt = { h: ['#F5AC8F', '#F8BAA2'], c: ['#DB7F62', '#E08C72'], s: ['#AA573D', '#B66A52'] };
// Arco: arco por bandas (verde, lima, clave amarilla, naranja, rojo), patas azules, propulsores y sombra.
const AP = { o: '#1C2547', e: '#1C2547', w: '#FFFFFF', L: '#E4FFB8', k: '#FF8FA0',
  '1': '#2FAE66', '2': '#97C93A', '3': '#F5C431', '4': '#F38A2E', '5': '#E5483B', '6': '#4A8BF5', '7': '#2C5DC2',
  q: '#F2FBFF', '9': ['#8FB8FF', '#7FA8F8'], '0': ['#C4D6FA', '#3F5DA8'], S: ['#B88AB6', '#1B1039'] };
// Efectos de los personajes (los de la habitación están en habitaciones.js).
const FX = { K: '#3A2418', a: '#F4C04E', A: '#FFE6A0', z: ['#6F5DB0', '#D8CCFF'], Z: ['#ABA0D8', '#7A6CAE'], u: '#F2B33B', w: '#FFF7D6',
  b: '#4FA8E0', B: '#D8F1FF', k: ['#3A2418', '#CFC2B5'], E: '#E5483A', g: ['#EFE6DA', '#2B2433'], q: '#62E3E8', Q: '#E6FFFF', p: '#2A9FB0' };
function paleta(p) { const o = {}; for (const k in p) o[k] = U.par(p[k]); return o; }
const PALETAS = {
  clawd: paleta(CP),
  'clawd.fria': paleta(Object.assign({}, CP, CPq)),
  'clawd.ambar': paleta(Object.assign({}, CP, CPa)),
  'clawd.tenue': paleta(Object.assign({}, CP, CPt)),
  arco: paleta(AP),
  fx: paleta(FX)
};

/* ───────────── sprites ───────────── */
const SPRITES = {};
function sprite(id, pal, rows, anchor) {
  if (SPRITES[id]) throw new Error('Sprite repetido: ' + id);
  const [w, h] = U.rectangular(rows, id);
  SPRITES[id] = { palette: pal, anchor: anchor || [0, 0], rows: rows.slice() };
  return [w, h];
}
// Pone caracteres en una máscara: puntos = [[x, y], …].
function marcar(mask, puntos, ch) {
  const g = mask.map(r => r.split(''));
  puntos.forEach(([x, y]) => { if (y >= 0 && y < g.length && x >= 0 && x < g[0].length) g[y][x] = ch; });
  return g.map(r => r.join(''));
}

/* Clawd: máscaras de 20 de ancho (22 en el salto) con el cuerpo de 12 × 8, brazos de 2 y
   cuatro patas. Las caras se ponen aparte: «ojos» = fila de arriba de los ojos y
   columna del ojo izquierdo (el derecho, 7 más allá). */
const CARAS = {
  normal: (x, y) => [[x, y], [x, y + 1], [x + 7, y], [x + 7, y + 1]],
  parpadeo: (x, y) => [[x - 1, y + 1], [x, y + 1], [x + 7, y + 1], [x + 8, y + 1]],
  dormido: (x, y) => [[x - 1, y], [x, y + 1], [x + 1, y], [x + 6, y], [x + 7, y + 1], [x + 8, y]],   // ‿ ‿
  feliz: (x, y) => [[x, y], [x - 1, y + 1], [x + 1, y + 1], [x + 7, y], [x + 6, y + 1], [x + 8, y + 1]], // ^ ^
  cansado: (x, y) => [[x, y + 1], [x + 1, y + 1], [x + 6, y + 1], [x + 7, y + 1], [x + 1, y - 1], [x + 6, y - 1]]   // ojos caídos y cejas
};
const CM = {
  pie: ['....................', '....................', '....############....', '....############....', '....############....', '....############....',
    '..################..', '..################..', '....############....', '....############....', '.....#.#....#.#.....', '.....#.#....#.#.....'],
  // Respira: un píxel más abajo (patas más cortas).
  respira: ['....................', '....................', '....................', '....############....', '....############....', '....############....',
    '....############....', '..################..', '..################..', '....############....', '....############....', '.....#.#....#.#.....'],
  tecleaI: ['....................', '....................', '....############....', '....############....', '....############....', '..##############....',
    '..################..', '....##############..', '....############....', '....############....', '.....#.#....#.#.....', '.....#.#....#.#.....'],
  tecleaD: ['....................', '....................', '....############....', '....############....', '....############....', '....##############..',
    '..################..', '..##############....', '....############....', '....############....', '.....#.#....#.#.....', '.....#.#....#.#.....'],
  // Te espera: el brazo derecho sube recto, separado de la cabeza por una columna de contorno.
  brazoMedio: ['....................', '....................', '....############....', '....############.##.', '....############.##.', '....############.##.',
    '..#################.', '..################..', '....############....', '....############....', '.....#.#....#.#.....', '.....#.#....#.#.....'],
  brazoArriba: ['................###.', '................###.', '....############.##.', '....############.##.', '....############.##.', '....############.##.',
    '..#################.', '..################..', '....############....', '....############....', '.....#.#....#.#.....', '.....#.#....#.#.....'],
  // Estirón al levantarlo: el cuerpo, una fila más alto, y la mano, una más arriba.
  brazoEstiron: ['................###.', '................###.', '....############.##.', '....############.##.', '....############.##.', '....############.##.',
    '....############.##.', '..#################.', '..################..', '....############....', '....############....', '.....#.#....#.#.....', '.....#.#....#.#.....'],
  // Terminado: brazos en V por encima de la cabeza (22 de ancho, cuerpo en las columnas 5-16).
  saltoV: ['##..................##', '##..................##', '.##................##.', '..##.############.##..', '...################...', '.....############.....',
    '.....############.....', '.....############.....', '.....############.....', '.....############.....', '.....############.....', '......#.#....#.#......', '......#.#....#.#......'],
  // Aplastado al aterrizar: una fila más bajo y dos columnas más ancho.
  aterriza: ['....................', '....................', '....................', '....................', '...##############...', '...##############...',
    '...##############...', '.##################.', '.##################.', '...##############...', '...##############...', '.....#.#....#.#.....'],
  // Límite: hundido, con los brazos pegados al cuerpo y las patas abiertas.
  cansado0: ['....................', '....................', '....................', '....############....', '....############....', '....############....',
    '....############....', '....############....', '...##############...', '...##############...', '....############....', '....#.#......#.#....'],
  cansado1: ['....................', '....................', '....................', '....................', '....############....', '....############....',
    '....############....', '....############....', '...##############...', '...##############...', '....############....', '....#.#......#.#....'],
  // Dormido sobre la mesa: hundido tras el portátil cerrado, con los brazos tendidos sobre el tablero.
  mesa0: ['....................', '....................', '....................', '....................', '....................', '....############....',
    '....############....', '....############....', '....############....', '....############....', '.##################.', '.##################.'],
  mesa1: ['....................', '....................', '....................', '....................', '....############....', '....############....',
    '....############....', '....############....', '....############....', '....############....', '.##################.', '.##################.'],
  // En la cama (pose de la v1): tumbado, con los brazos un poco abiertos.
  cama0: ['....................', '....................', '....................', '....................', '....############....', '....############....',
    '....############....', '...##############...', '...##############...', '....############....', '....############....', '.....#.#....#.#.....'],
  cama1: ['....................', '....................', '....................', '....############....', '....############....', '....############....',
    '....############....', '...##############...', '...##############...', '....############....', '....############....', '.....#.#....#.#.....']
};
CM.saltoEstira = CM.saltoV.concat(['......#.#....#.#......']);   // despegue y caída: patas largas
// Sprites de Clawd: [id, máscara, cara, fila de los ojos, columna del ojo izquierdo].
const CLAWD = [
  ['base', 'pie', 'normal', 4, 6], ['parpadeo', 'pie', 'parpadeo', 4, 6], ['respira', 'respira', 'normal', 5, 6],
  ['tecleaI', 'tecleaI', 'normal', 4, 6], ['tecleaD', 'tecleaD', 'normal', 4, 6],
  ['brazoMedio', 'brazoMedio', 'normal', 4, 6], ['brazoArriba', 'brazoArriba', 'normal', 4, 6],
  ['brazoArribaP', 'brazoArriba', 'parpadeo', 4, 6], ['brazoEstiron', 'brazoEstiron', 'normal', 4, 6],
  ['salto', 'saltoEstira', 'normal', 5, 7], ['saltoV', 'saltoV', 'feliz', 5, 7], ['aterriza', 'aterriza', 'feliz', 5, 6],
  ['feliz', 'pie', 'feliz', 4, 6], ['felizRespira', 'respira', 'feliz', 5, 6],
  ['cansado0', 'cansado0', 'cansado', 5, 6], ['cansado1', 'cansado1', 'cansado', 6, 6],
  ['mesa0', 'mesa0', 'dormido', 7, 6], ['mesa1', 'mesa1', 'dormido', 6, 6],
  ['cama.0', 'cama0', 'dormido', 5, 6], ['cama.1', 'cama1', 'dormido', 4, 6]
];
const CB = {};
CLAWD.forEach(([id, m, cara, fy, fx]) => {
  const mask = marcar(CM[m], CARAS[cara](fx, fy), 'e');
  CB[id] = U.hornear(mask, 'full');
  sprite('clawd.' + id, 'clawd', CB[id], [(CB[id][0].length >> 1), CB[id].length]);
});

// Mini-Clawd de la cabecera del panel: 11 × 7 con contorno, a ×2 como el resto del panel.
sprite('mini.base', 'clawd', U.hornear(['.#######.', '.#e###e#.', '#########', '.#######.', '.#.#.#.#.'], 'top'));
sprite('mini.cierra', 'clawd', U.hornear(['.#######.', '.#######.', '#ee###ee#', '.#######.', '.#.#.#.#.'], 'top'));

/* Arco (Antigravity): máscara de 16 × 12. La clave amarilla (columnas 5-10) lleva la cara:
   ojos de 2 × 2 con brillo, mejillas y una sonrisa de 2 px; debajo, una fila entera de
   clave (la barbilla) separa la sonrisa del hueco del arco, que así no hace de boca. */
const AM = {
  base: ['.....######.....', '...##########...', '..############..', '.##############.', '.##############.', '.##############.',
    '.##############.', '.##############.', '.##############.', '.#####....#####.', '.####......####.', '.####......####.', '.####......####.'],
  // Caído: las patas, aplastadas (una fila menos).
  caido: ['.....######.....', '...##########...', '..############..', '.##############.', '.##############.', '.##############.',
    '.##############.', '.##############.', '.##############.', '.#####....#####.', '.####......####.', '.####......####.']
};
const CARAS_ARCO = {
  normal: y => [['w', 5, y], ['e', 6, y], ['e', 5, y + 1], ['e', 6, y + 1], ['w', 9, y], ['e', 10, y], ['e', 9, y + 1], ['e', 10, y + 1]],
  parpadeo: y => [['e', 5, y + 1], ['e', 6, y + 1], ['e', 9, y + 1], ['e', 10, y + 1]],
  mira: y => [['e', 5, y], ['w', 6, y], ['e', 5, y + 1], ['e', 6, y + 1], ['e', 9, y], ['w', 10, y], ['e', 9, y + 1], ['e', 10, y + 1]],
  dormido: y => [['e', 5, y + 1], ['e', 6, y + 1], ['e', 9, y + 1], ['e', 10, y + 1]],
  feliz: y => [['e', 5, y], ['e', 6, y], ['e', 4, y + 1], ['e', 7, y + 1], ['e', 9, y], ['e', 10, y], ['e', 8, y + 1], ['e', 11, y + 1]],
  cansado: y => [['e', 5, y + 1], ['e', 6, y + 1], ['e', 9, y + 1], ['e', 10, y + 1], ['e', 6, y - 1], ['e', 9, y - 1]]
};
const BOCAS_ARCO = {
  sonrisa: y => [[6, y], [9, y], [7, y + 1], [8, y + 1]],
  abierta: y => [[7, y], [8, y], [7, y + 1], [8, y + 1]],
  plana: y => [[7, y + 1], [8, y + 1]]
};
const AB = {};
// Colorea por bandas de columna; las tres últimas filas de la máscara son las patas (azules).
function hornearArco(mask, cara, boca, fy) {
  const mejillas = [[4, fy + 2], [11, fy + 2]];
  let m = mask;
  CARAS_ARCO[cara](fy).forEach(([ch, x, y]) => { m = marcar(m, [[x, y]], ch); });
  m = marcar(m, BOCAS_ARCO[boca](fy + 2), 'e');
  m = marcar(m, mejillas, 'k');
  m = marcar(m, [[4, fy - 3], [5, fy - 3]].filter(([x, y]) => mask[y] && mask[y][x] === '#'), 'L');
  const patas = mask.length - 2;
  return U.hornear(m, 'none').map((r, y) => r.replace(/c/g, (_, x) => {
    const mx = x - 1, my = y - 1;
    if (my >= patas) return my === mask.length - 1 || mx === 1 || mx === 14 ? '7' : '6';
    return mx <= 2 ? '1' : mx <= 4 ? '2' : mx <= 10 ? '3' : mx <= 12 ? '4' : '5';
  }));
}
[
  ['base', 'base', 'normal', 'sonrisa', 4], ['parpadeo', 'base', 'parpadeo', 'sonrisa', 4], ['mira', 'base', 'mira', 'sonrisa', 4],
  ['feliz', 'base', 'feliz', 'abierta', 4], ['dormido', 'base', 'dormido', 'plana', 4], ['cansado', 'caido', 'cansado', 'plana', 4]
].forEach(([id, m, cara, boca, fy]) => { const r = AB[id] = hornearArco(AM[m], cara, boca, fy); sprite('arco.' + id, 'arco', r, [9, r.length]); });
// Propulsores (debajo de cada pata) y sombra en el suelo.
sprite('arco.fuego0', 'arco', ['...qq........qq...', '...q9........9q...', '...99........99...', '...0..........0...'], [9, 0]);
sprite('arco.fuego1', 'arco', ['...qq........qq...', '...9q........q9...', '...99........99...', '....0........0....'], [9, 0]);
sprite('arco.fuegoFlojo', 'arco', ['...99........99...', '....0........0....'], [9, 0]);
sprite('arco.chispa', 'arco', ['...q..........9...', '....0.........0...'], [9, 0]);
[8, 10, 12].forEach(n => sprite('arco.sombra' + n, 'arco', ['.' + 'S'.repeat(n - 2) + '.', 'S'.repeat(n)], [n >> 1, 0]));

/* Efectos de los personajes. */
[
  // Bocadillo «!» redondo, amarillo y con contorno; el pico baja a la izquierda.
  ['bocadillo', ['...KKK...', '.KKaaaKK.', '.KAaKaaK.', 'KAaaKaaaK', 'KaaaKaaaK', 'KaaaaaaaK', '.KaaKaaK.', '.KKaaaKK.', '..KaKKK..', '..KK.....']],
  ['zS', ['zzzz', '..z.', '.z..', 'zzzz']], ['zSd', ['ZZZZ', '..Z.', '.Z..', 'ZZZZ']],
  ['zL', ['zzzzz', '...z.', '..z..', '.z...', 'zzzzz']], ['zLd', ['ZZZZZ', '...Z.', '..Z..', '.Z...', 'ZZZZZ']],
  ['destello5', ['..u..', '..u..', 'uuwuu', '..u..', '..u..']], ['destello3', ['.u.', 'uwu', '.u.']],
  ['gota', ['.b.', '.b.', 'bBb', 'bbb', '.b.']],
  ['pila', ['kkkkkkkk.', 'kEgggggkk', 'kEgggggkk', 'kEgggggkk', 'kkkkkkkk.']],
  ['pilaVacia', ['kkkkkkkk.', 'kggggggkk', 'kggggggkk', 'kggggggkk', 'kkkkkkkk.']],
  ['cubo', ['QQq', 'Qqp', 'qpp']]
].forEach(([k, rows]) => sprite('fx.' + k, 'fx', rows));

/* ───────────── poses ───────────── */
// Clawd en la mesa: caja de 30 × 28 con los pies (el punto del hueco) en 15, 26.
const MESA = { box: [30, 28], origin: [15, 26] };
const PIES = [15, 26];
const pie = (p, id, lift, dx) => p('clawd.' + id, PIES[0] + (dx || 0), PIES[1] - (lift || 0));
const op = (fps, n, still, extra) => Object.assign({ fps, n, still }, MESA, extra || {});

// Una «z» tranquila: nace tenue junto a la cabeza, sube despacio, crece y se apaga (24 pasos).
const ZETA = [null, null, ['zSd', 0, 0], ['zSd', 0, 0], ['zS', 1, -1], ['zS', 1, -1], ['zS', 1, -2], ['zS', 1, -2], ['zL', 1, -4], ['zL', 1, -4],
  ['zL', 2, -5], ['zL', 2, -5], ['zL', 2, -6], ['zL', 2, -6], ['zLd', 3, -7], ['zLd', 3, -7], ['zLd', 3, -8], ['zLd', 3, -8], null, null, null, null, null, null];
function zeta(p, f, x0, y0) { const z = ZETA[f % ZETA.length]; if (z) p('fx.' + z[0], x0 + z[1], y0 + z[2]); }

const LIBRE = ['base', 'base', 'base', 'base', 'respira', 'respira', 'base', 'base', 'base', 'parpadeo', 'base', 'base'];
// Te espera (16 pasos): baja el brazo un instante, lo sube recto con un estirón y lo mantiene; parpadea una vez.
const ESPERA = ['base', 'brazoMedio', 'brazoEstiron', 'brazoArriba', 'brazoArriba', 'brazoArriba', 'brazoArriba', 'brazoArriba',
  'brazoArriba', 'brazoArriba', 'brazoArribaP', 'brazoArriba', 'brazoArriba', 'brazoArriba', 'brazoArriba', 'brazoArriba'];
// Terminado (12 fps, 30 pasos): se agacha, despega estirado, arriba con los brazos en V y ^^,
// cae, aterriza aplastado y se queda contento en el suelo (el último paso es el still).
const SALTO = [['base', 0], ['respira', 0], ['respira', 0], ['salto', 2], ['saltoV', 4], ['saltoV', 5], ['saltoV', 6], ['saltoV', 6], ['saltoV', 5],
  ['saltoV', 4], ['salto', 2], ['aterriza', 0], ['aterriza', 0], ['felizRespira', 0]];
// Trabajando, a ráfagas (20 pasos a 8 fps = 2,5 s): teclea por turnos 1,5 s y mira la pantalla 1 s,
// con un parpadeo. Es el mismo ciclo que el de Arco, y la bandeja también teclea a ráfagas.
const TECLEO = ['tecleaI', 'base', 'tecleaD', 'base', 'tecleaI', 'base', 'tecleaD', 'base', 'tecleaI', 'base', 'tecleaD', 'base',
  'base', 'base', 'base', 'base', 'parpadeo', 'base', 'base', 'base'];

const POSES = {
  'clawd.trabajando': U.pose(op(8, 20, 0), (f, p) => pie(p, TECLEO[f])),
  'clawd.libre': U.pose(op(6, 12, 0), (f, p) => pie(p, LIBRE[f])),
  'clawd.espera': U.pose(op(6, 16, 5), (f, p) => { pie(p, ESPERA[f]); p('fx.bocadillo', 9, 0); }),
  'clawd.terminado': U.pose(op(12, 30, 29, { once: true, then: 'libre' }), (f, p) => {
    const j = SALTO[f] || ['feliz', 0];
    pie(p, j[0], j[1]);
    if (f >= 4 && f < 12) { const d = f - 4; p('fx.destello' + (d % 4 < 2 ? 5 : 3), 1, 12 - (d >> 2)); p('fx.destello' + (d % 4 < 2 ? 3 : 5), 25, 11 - (d >> 2)); }
  }),
  'clawd.limite': U.pose(op(6, 12, 2), (f, p) => {
    pie(p, f % 6 < 3 ? 'cansado0' : 'cansado1');
    p(f < 6 ? 'fx.pila' : 'fx.pilaVacia', 11, 8);
    p('fx.gota', 22, 13 + ((f >> 1) % 3));
  }),
  // Dormido sobre la mesa: respira cada 2 s y suelta una «z» tranquila (24 pasos, 4 s).
  'clawd.durmiendo': U.pose(op(6, 24, 9), (f, p) => { pie(p, f % 12 < 6 ? 'mesa0' : 'mesa1'); zeta(p, f, 21, 13); }),
  // En la cama del dormitorio (habitaciones la pone en rooms.dormitorio.sleeper.layers): caja de la v1.
  'clawd.cama': U.pose({ fps: 6, n: 24, still: 9, box: [30, 26], origin: [15, 24] }, (f, p) => {
    p('clawd.cama.' + (f % 12 < 6 ? 0 : 1), 15, 24); zeta(p, f, 21, 11);
  }),

  // Mini-Clawd de la cabecera: parpadea 1 de cada 16 pasos.
  'mini.parpadeo': U.pose({ fps: 6, n: 16, still: 0, box: [11, 7], origin: [0, 0] }, (f, p) => p(f === 15 ? 'mini.cierra' : 'mini.base', 0, 0))
};

/* Arco: caja de 30 × 30 con los pies (el punto del hueco) en 15, 20; la sombra, en las filas 23 y 24. */
const ARCO = { box: [30, 30], origin: [15, 20] };
const PA = [15, 20];
const opA = (fps, n, still, extra) => Object.assign({ fps, n, still }, ARCO, extra || {});
// Arco flotando a una altura (bob: + = más bajo), con sus propulsores y la sombra que crece al bajar.
function arco(p, id, bob, fuego) {
  p('arco.sombra' + (bob < 0 ? 8 : bob > 0 ? 12 : 10), PA[0], PA[1] + 3);
  if (fuego) p('arco.' + fuego, PA[0], PA[1] + bob);
  p('arco.' + id, PA[0], PA[1] + bob);
}
const VAIVEN = [0, 0, -1, -1, -1, -1, 0, 0, 1, 1, 1, 1];
// Trabajando, a ráfagas como Clawd (20 pasos a 8 fps = 2,5 s): el cubo de datos da una vuelta en 1,5 s
// (detrás arriba, delante abajo) mientras Arco lo sigue con la mirada; luego descansa 1 s a su lado,
// Arco se queda quieto y parpadea, y los propulsores titilan más despacio.
const ORBITA = [[22, 6], [20, 9], [16, 11], [11, 11], [6, 11], [2, 9], [0, 6], [2, 3], [6, 2], [11, 2], [16, 2], [20, 3]];
Object.assign(POSES, {
  'arco.trabajando': U.pose(opA(8, 20, 0), (f, p) => {
    const vuelta = f < ORBITA.length, bob = vuelta ? VAIVEN[f] : 0, o = ORBITA[vuelta ? f : 0];
    if (o[1] < 6) p('fx.cubo', 2 + o[0], 6 + o[1] + bob);
    arco(p, vuelta ? (f > 2 && f < 8 ? 'mira' : 'base') : (f === 16 ? 'parpadeo' : 'base'), bob, 'fuego' + (vuelta ? (f >> 1) % 2 : (f >> 2) % 2));
    if (o[1] >= 6) p('fx.cubo', 2 + o[0], 6 + o[1] + bob);
  }),
  'arco.libre': U.pose(opA(6, 12, 0), (f, p) => arco(p, f === 8 ? 'parpadeo' : 'base', VAIVEN[f], 'fuego' + ((f >> 1) % 2))),
  // La app no detecta «te espera» en Antigravity en la v1; la pose existe por si llega.
  'arco.espera': U.pose(opA(6, 12, 3), (f, p) => {
    const bob = [0, -1, -2, -2, -1, 0, 0, -1, -2, -2, -1, 0][f];
    arco(p, 'base', bob, 'fuego' + (f % 2)); p('fx.bocadillo', 21, 0);
  }),
  'arco.terminado': U.pose(opA(12, 24, 23, { once: true, then: 'libre' }), (f, p) => {
    const bob = [0, 1, 0, -2, -4, -5, -5, -5, -5, -4, -2, 0, 1, 0][f] || 0;
    arco(p, f >= 3 ? 'feliz' : 'base', bob, 'fuego' + (f % 2));
    if (f >= 4 && f < 12) { const d = f - 4; p('fx.destello' + (d % 4 < 2 ? 5 : 3), 2, 6 - (d >> 2)); p('fx.destello' + (d % 4 < 2 ? 3 : 5), 24, 5 - (d >> 2)); }
  }),
  // Durmiendo: flota más bajo y más despacio, con los ojos cerrados, propulsores flojos y una «z».
  'arco.durmiendo': U.pose(opA(6, 24, 9), (f, p) => { arco(p, 'dormido', f % 12 < 6 ? 1 : 2, 'fuegoFlojo'); zeta(p, f, 22, 10); }),
  // Límite: caído en el suelo, con los propulsores que chisporrotean y la pila vacía.
  'arco.limite': U.pose(opA(6, 12, 2), (f, p) => {
    p('arco.sombra12', PA[0], PA[1] + 3);
    if (f === 3 || f === 9) p('arco.chispa', PA[0], PA[1] + 3);
    p('arco.cansado', PA[0], PA[1] + 3);
    p(f < 6 ? 'fx.pila' : 'fx.pilaVacia', 11, 3);
  })
});

/* ───────────── ocupantes por estado ───────────── */
const capa = pose => [{ z: 'back', pose, x: 0, y: 0 }];
function ocupante(nombre, pal) {
  const st = {};
  ['trabajando', 'espera', 'libre', 'terminado', 'durmiendo', 'limite'].forEach(e => { st[e] = capa(nombre + '.' + e); });
  return { palette: pal, states: st };
}
const OCUPANTES = { clawd: ocupante('clawd', 'clawd'), arco: ocupante('arco', 'arco') };

/* ───────────── comprobaciones propias ───────────── */
function comprobar(datos) {
  const errores = [], avisos = [];
  // Clawd no lleva brillo ni colorete: solo contorno, luz, cuerpo, sombra y ojos.
  Object.keys(datos.sprites).filter(k => k.startsWith('clawd.') || k.startsWith('mini.')).forEach(k => {
    const extra = [...U.usados(datos.sprites[k].rows)].filter(c => 'ohcse'.indexOf(c) < 0);
    if (extra.length) errores.push('Clawd con caracteres fuera de o/h/c/s/e (brillo o colorete) en ' + k + ': ' + extra.join(''));
  });
  // El fotograma fijo de cada pose de ocupante (y de la cama) enseña al personaje.
  const enseña = (pose, oc) => {
    const P = datos.poses[pose]; if (!P) return;
    const fr = P.frames[P.seq[P.still]] || [];
    if (!fr.some(c => c.sprite.startsWith(oc + '.'))) errores.push('El fotograma fijo de ' + pose + ' no enseña a ' + oc);
  };
  for (const oc in datos.occupants) for (const st in datos.occupants[oc].states) datos.occupants[oc].states[st].forEach(L => enseña(L.pose, oc));
  enseña('clawd.cama', 'clawd');
  // Ritmo tranquilo: 6-8 fps; 12 solo en los saltos de «terminado».
  for (const id in datos.poses) {
    if (!PREFIJOS.some(p => id.startsWith(p + '.'))) continue;
    const P = datos.poses[id], salto = /\.terminado$/.test(id);
    if (salto ? P.fps !== 12 : P.fps < 6 || P.fps > 8) errores.push('Ritmo fuera de lo acordado en ' + id + ': ' + P.fps + ' fps (6-8; 12 solo en el salto)');
    // Trabajar va a ráfagas: con su pausa, como mucho 6 cambios de imagen por segundo de media.
    if (/\.trabajando$/.test(id)) {
      const n = P.seq.length, cambios = P.seq.filter((s, i) => s !== P.seq[(i + 1) % n]).length * P.fps / n;
      if (cambios > 6) errores.push(id + ' no va a ráfagas: ' + cambios.toFixed(1) + ' cambios por segundo (máximo 6)');
    }
  }
  // Las paletas iluminadas tienen los mismos caracteres que la de Clawd.
  ['clawd.fria', 'clawd.ambar', 'clawd.tenue'].forEach(id => {
    const a = Object.keys(datos.palettes.clawd).sort().join(''), b = Object.keys(datos.palettes[id] || {}).sort().join('');
    if (a !== b) errores.push('La paleta iluminada ' + id + ' no tiene los caracteres de clawd');
  });
  return { errores, avisos };
}

module.exports = {
  dueno: 'personajes',
  prefijos: PREFIJOS,
  construir() {
    return { palettes: PALETAS, sprites: SPRITES, poses: POSES, occupants: OCUPANTES };
  },
  comprobar,
  figuras: { CLAWD: CB, ARCO: AB }   // las usa src/mascotas.js: también pueden hacer la guardia
};
