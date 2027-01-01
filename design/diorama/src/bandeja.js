'use strict';
/* Dueño: bandeja.
 *
 * Iconos de la bandeja de Windows 11. Clawd dibujado a mano a 16, 20, 24, 28 y 32 px
 * (100, 125, 150, 175 y 200 %), para barra clara y para barra oscura, en cinco estados:
 *   reposo      ojos cerrados y quieto.
 *   trabajando  una ráfaga de 1 s cada 4,5 s: teclea mientras los puntos «…» pasan de 1 a 2;
 *               después, 3 puntos y las manos quietas 3,5 s.
 *   espera      insignia redonda amarilla con «!» arriba a la derecha (el bocadillo de la
 *               habitación), con el «!» separado del contorno, y el brazo arriba, con la mano
 *               hacia ella; cada 3 s lo baja y lo sube dos veces (saluda).
 *   limite      señal de pausa (disco rojo con dos barras blancas, «‖») arriba a la IZQUIERDA y
 *               ojos cansados, quieto: otro sitio, otro dibujo por dentro (barras claras frente al
 *               «!» oscuro de la insignia) y otra cara; en gris se distingue de «te espera» por el
 *               sitio y el dibujo. Es el mismo símbolo de «límite» que el panel.
 *   terminado   (opcional; la app lo enseña si su opción está encendida) ojos ^^ y un destello
 *               de cuatro puntas, quieto.
 * 36, 40 y 48 no se dibujan: salen por regla (tray.derived).
 *
 * Cómo está hecho:
 *   - Clawd: una máscara a mano por tamaño ('#' cuerpo, 'e' ojos) y retoques a mano por
 *     variante (ojos, brazos), horneados con U.hornear (contorno a 4 vecinos y luz).
 *   - Insignia, señal de pausa, puntos y destello: filas a mano por tamaño, con sus colores.
 *   - Barra clara: cada fotograma son capas (Clawd y lo demás), con el contorno oscuro.
 *   - Barra oscura: el mismo dibujo con una regla fija por tamaño:
 *       16 px  «plano»: un fotograma entero sin el contorno oscuro que da a la barra (sobre
 *              ella no se ve y no cabe un borde claro sin encoger a Clawd);
 *       20-32  «pegatina»: debajo de las mismas capas, un sprite de borde claro de 1 px (L)
 *              alrededor de Clawd, la insignia y la señal (bandeja.N.borde.i); Clawd sube
 *              1 px y las insignias entran 1 px para que quepa.
 *     Así ningún píxel del borde de la silueta baja de 3:1 contra la barra (comprobar()).
 *   - Los colores con par son [barra clara, barra oscura]: los elige la barra, no el tema de
 *     la app (el motor pinta el icono con el tema de su barra).
 *
 * Ritmo (cada cambio de fotograma es una llamada a Shell_NotifyIcon): 4 fps; trabajando, ciclos
 * de 4,5 s y 1,1 cambios/s; espera, ciclos de 3 s y 1,3; el resto, quieto. comprobar() no deja
 * pasar de 3 de media, ni que un estado animado se mueva menos que otro de menos prioridad, ni
 * que esté quieto menos del 60 % del ciclo.
 */
const U = require('./util');

const PREFIJOS = ['bandeja'];
const DIBUJADOS = [16, 20, 24, 28, 32];
const BARRAS = ['claro', 'oscuro'];
const ESTADOS = ['reposo', 'trabajando', 'espera', 'limite'];
const OPCIONALES = ['terminado'];   // la app lo enseña si su opción (general.terminado) está encendida
const MAX_CAMBIOS = 3;          // cambios de fotograma por segundo, como mucho
const MIN_QUIETO = 0.6;         // parte del ciclo sin cambio de fotograma, como poco (estados animados)
// Prioridad del estado del icono (ESQUEMA §11), de más a menos.
const PRIORIDAD = ['espera', 'limite', 'trabajando', 'terminado', 'reposo'];

// Colores de referencia de la barra de tareas de Windows 11 (fuente única: tray.barColors).
const BARRA = { claro: '#EEEDEB', oscuro: '#1F1F21' };

// Paleta de los iconos. Un par es [barra clara, barra oscura].
const PALETA = {
  o: '#4A1D10', h: '#F4A584', c: '#D77757', s: '#A64F35', e: '#2A110A',   // Clawd, como en la habitación
  K: '#2E1C12', k: '#2E1C12', a: '#F6C24A', A: '#FFE7A3',                 // insignia: contorno, «!», amarillo y brillo
  X: '#5A140E', r: '#E5483A', R: '#FF8F7E', W: '#FFFFFF',                 // señal de límite: contorno, rojo, brillo y barras
  d: ['#A64F35', '#F4A584'],                                               // puntos de «trabajando»
  y: ['#9A6215', '#FFD75E'], Y: ['#E9B44C', '#FFFFFF'],                    // destello: borde (4,3:1 en barra clara) y brillo; el centro es W
  L: '#CDB4A4'                                                             // borde de pegatina (solo barra oscura)
};
const CONTORNOS = 'oKX';       // los que se quitan en «plano»
const CON_BORDE = ['clawd', 'insignia', 'pausa'];   // lo que lleva borde de pegatina

/* ───────────── el dibujo, tamaño a tamaño ─────────────
 * clawd: máscara sin contorno ('#' cuerpo, 'e' ojos, 'h' mano clara). retoques: [x, y, 'texto'] sobre la
 * máscara (la x y la y son de la máscara). claro/oscura: dónde va cada cosa en el icono
 * (Clawd por la esquina de su máscara horneada, que lleva 1 px de contorno alrededor).
 */
const ARTE = {
  16: {
    sombra: 'top',
    clawd: [
      '..##########..',
      '..##e####e##..',
      '..##e####e##..',
      '##############',
      '##############',
      '..##########..',
      '...#.#..#.#...',
      '...#.#..#.#...'],
    retoques: {
      cerrados: [[4, 1, '#'], [9, 1, '#'], [3, 2, 'ee'], [9, 2, 'ee']],
      cansados: [[4, 1, '#'], [9, 1, '#']],
      felices: [[3, 2, 'e#e'], [8, 2, 'e#e']],
      tecleoI: [[0, 2, '##'], [0, 4, '..']],
      tecleoD: [[12, 2, '##'], [12, 4, '..']],
      saludo: [[13, 0, '#'], [13, 1, '#'], [13, 2, '#'], [12, 4, '..']]
    },
    insignia: [
      '..KKK..',
      '.KAaaK.',
      'KAakaaK',
      'KaakaaK',
      'KaaaaaK',
      'KaakaaK',
      '.KaaaK.',
      '..KKK..'],
    pausa: [
      '..XXXX..',
      '.XrrrrX.',
      'XrWrrWrX',
      'XrWrrWrX',
      'XrWrrWrX',
      'XrWrrWrX',
      '.XrrrrX.',
      '..XXXX..'],
    chispa: [
      '..y..',
      '.yYy.',
      'yYWYy',
      '.yYy.',
      '..y..'],
    punto: 2,
    oscuro: 'plano',
    claro: { clawd: [0, 6], insignia: [9, 0], pausa: [0, 0], puntos: [[3, 7, 11], 2], chispa: [11, 0] }
  },
  20: {
    sombra: 'top',
    clawd: [
      '...############...',
      '...############...',
      '...##e######e##...',
      '...##e######e##...',
      '.################.',
      '.################.',
      '...############...',
      '...############...',
      '....#.#....#.#....',
      '....#.#....#.#....'],
    retoques: {
      cerrados: [[5, 2, '#'], [12, 2, '#'], [4, 3, 'ee'], [12, 3, 'ee']],
      cansados: [[5, 2, '#'], [12, 2, '#']],
      felices: [[4, 3, 'e#e'], [11, 3, 'e#e']],
      tecleoI: [[1, 3, '##'], [1, 5, '..']],
      tecleoD: [[15, 3, '##'], [15, 5, '..']],
      saludo: [[16, 0, '#'], [16, 1, '#'], [16, 2, '#'], [16, 3, '#'], [15, 5, '..']]
    },
    insignia: [
      '..KKK..',
      '.KAaaK.',
      'KAakaaK',
      'KaakaaK',
      'KaaaaaK',
      'KaakaaK',
      '.KaaaK.',
      '..KKK..'],
    pausa: [
      '...XXX...',
      '..XrrrX..',
      '.XrWrWrX.',
      'XrrWrWrrX',
      'XrrWrWrrX',
      'XrrWrWrrX',
      '.XrWrWrX.',
      '..XrrrX..',
      '...XXX...'],
    chispa: [
      '..y..',
      '.yYy.',
      'yYWYy',
      '.yYy.',
      '..y..'],
    punto: 2,
    oscuro: 'pegatina',
    claro: { clawd: [0, 8], insignia: [13, 0], pausa: [0, 0], puntos: [[5, 9, 13], 3], chispa: [14, 1] },
    oscura: { clawd: [0, 7], insignia: [12, 1], pausa: [1, 1], puntos: [[5, 9, 13], 2], chispa: [14, 0] }
  },
  24: {
    sombra: 'full',
    clawd: [
      '....##############....',
      '....##############....',
      '....##############....',
      '....###e######e###....',
      '....###e######e###....',
      '....###e######e###....',
      '.####################.',
      '.####################.',
      '....##############....',
      '....##############....',
      '.....#.#......#.#.....',
      '.....#.#......#.#.....',
      '.....#.#......#.#.....'],
    retoques: {
      cerrados: [[7, 3, '#'], [14, 3, '#'], [7, 4, '#'], [14, 4, '#'], [6, 5, 'ee'], [14, 5, 'ee']],
      cansados: [[7, 3, '#'], [14, 3, '#'], [7, 4, '#'], [14, 4, '#']],
      felices: [[7, 3, '#'], [14, 3, '#'], [6, 5, 'e#e'], [13, 5, 'e#e']],
      tecleoI: [[1, 5, '###'], [1, 7, '...']],
      tecleoD: [[18, 5, '###'], [18, 7, '...']],
      saludo: [[19, 1, 'hh'], [19, 2, 'hh'], [19, 3, '##'], [19, 4, '##'], [19, 5, '##'], [18, 7, '...']]
    },
    insignia: [
      '...KKKK...',
      '.KKAaaaKK.',
      '.KAakkaaK.',
      'KAaakkaaaK',
      'KaaakkaaaK',
      'KaaaaaaaaK',
      'KaaakkaaaK',
      '.KaakkaaK.',
      '.KKaaaaKK.',
      '...KKKK...'],
    pausa: [
      '...XXXX...',
      '..XrrrrX..',
      '.XrWrrWrX.',
      'XrrWrrWrrX',
      'XrrWrrWrrX',
      'XrrWrrWrrX',
      'XrrWrrWrrX',
      '.XrWrrWrX.',
      '..XrrrrX..',
      '...XXXX...'],
    chispa: [
      '...y...',
      '...y...',
      '..yYy..',
      'yyYYYyy',
      '..yYy..',
      '...y...',
      '...y...'],
    punto: 3,
    oscuro: 'pegatina',
    claro: { clawd: [0, 9], insignia: [14, 0], pausa: [0, 0], puntos: [[5, 10, 15], 4], chispa: [16, 1] },
    oscura: { clawd: [0, 8], insignia: [13, 1], pausa: [1, 1], puntos: [[5, 10, 15], 3], chispa: [16, 0] }
  },
  28: {
    sombra: 'full',
    clawd: [
      '....##################....',
      '....##################....',
      '....##################....',
      '....###ee########ee###....',
      '....###ee########ee###....',
      '....###ee########ee###....',
      '.########################.',
      '.########################.',
      '.########################.',
      '....##################....',
      '....##################....',
      '....##################....',
      '.....##..##....##..##.....',
      '.....##..##....##..##.....',
      '.....##..##....##..##.....'],
    retoques: {
      cerrados: [[7, 3, '##'], [17, 3, '##'], [7, 4, '##'], [17, 4, '##'], [6, 5, 'eee'], [17, 5, 'eee']],
      cansados: [[7, 3, '##'], [17, 3, '##'], [7, 4, '##'], [17, 4, '##']],
      felices: [[7, 3, '##'], [17, 3, '##'], [6, 5, 'e##e'], [16, 5, 'e##e']],
      tecleoI: [[1, 5, '###'], [1, 8, '...']],
      tecleoD: [[22, 5, '###'], [22, 8, '...']],
      saludo: [[23, 1, 'hh'], [23, 2, 'hh'], [23, 3, '##'], [23, 4, '##'], [23, 5, '##'], [22, 7, '...'], [22, 8, '...']]
    },
    insignia: [
      '....KKKK....',
      '..KKAaaaKK..',
      '.KAAakkaaaK.',
      '.KAaakkaaaK.',
      'KAaaakkaaaaK',
      'KaaaakkaaaaK',
      'KaaaakkaaaaK',
      'KaaaaaaaaaaK',
      '.KaaakkaaaK.',
      '.KaaakkaaaK.',
      '..KKaaaaKK..',
      '....KKKK....'],
    pausa: [
      '....XXXX....',
      '...XRRrrX...',
      '..XrrrrrrX..',
      '.XrWWrrWWrX.',
      'XrrWWrrWWrrX',
      'XrrWWrrWWrrX',
      'XrrWWrrWWrrX',
      'XrrWWrrWWrrX',
      '.XrWWrrWWrX.',
      '..XrrrrrrX..',
      '...XrrrrX...',
      '....XXXX....'],
    chispa: [
      '...y...',
      '...y...',
      '..yYy..',
      'yyYYYyy',
      '..yYy..',
      '...y...',
      '...y...'],
    punto: 3,
    oscuro: 'pegatina',
    claro: { clawd: [0, 11], insignia: [16, 0], pausa: [0, 0], puntos: [[7, 12, 17], 5], chispa: [19, 2] },
    oscura: { clawd: [0, 10], insignia: [15, 1], pausa: [1, 1], puntos: [[7, 12, 17], 4], chispa: [19, 1] }
  },
  32: {
    sombra: 'full',
    clawd: [
      '.....####################.....',
      '.....####################.....',
      '.....####################.....',
      '.....####################.....',
      '.....###ee##########ee###.....',
      '.....###ee##########ee###.....',
      '.....###ee##########ee###.....',
      '.....###ee##########ee###.....',
      '.############################.',
      '.############################.',
      '.############################.',
      '.....####################.....',
      '.....####################.....',
      '.....####################.....',
      '......##..##......##..##......',
      '......##..##......##..##......',
      '......##..##......##..##......',
      '......##..##......##..##......'],
    retoques: {
      cerrados: [[8, 4, '##'], [20, 4, '##'], [8, 5, '##'], [20, 5, '##'], [8, 6, '##'], [20, 6, '##'], [7, 7, 'eee'], [20, 7, 'eee']],
      cansados: [[8, 4, '##'], [20, 4, '##'], [8, 5, '##'], [20, 5, '##']],
      felices: [[8, 4, '##'], [20, 4, '##'], [7, 6, 'e##e'], [19, 6, 'e##e'], [6, 7, 'e####e'], [18, 7, 'e####e']],
      tecleoI: [[1, 7, '####'], [1, 10, '....']],
      tecleoD: [[25, 7, '####'], [25, 10, '....']],
      saludo: [[26, 2, 'hh'], [26, 3, 'hh'], [26, 4, '##'], [26, 5, '##'], [26, 6, '##'], [26, 7, '##'],
        [25, 9, '....'], [25, 10, '....']]
    },
    insignia: [
      '.....KKKK.....',
      '...KKAaaaKK...',
      '..KAAaaaaaaK..',
      '.KAaaakkaaaaK.',
      '.KAaaakkaaaaK.',
      'KAaaaakkaaaaaK',
      'KaaaaakkaaaaaK',
      'KaaaaakkaaaaaK',
      'KaaaaaaaaaaaaK',
      '.KaaaakkaaaaK.',
      '.KaaaakkaaaaK.',
      '..KaaaaaaaaK..',
      '...KKaaaaKK...',
      '.....KKKK.....'],
    pausa: [
      '.....XXXX.....',
      '....XRRrrX....',
      '...XrrrrrrX...',
      '..XrWWrrWWrX..',
      '.XrrWWrrWWrrX.',
      'XrrrWWrrWWrrrX',
      'XrrrWWrrWWrrrX',
      'XrrrWWrrWWrrrX',
      'XrrrWWrrWWrrrX',
      '.XrrWWrrWWrrX.',
      '..XrWWrrWWrX..',
      '...XrrrrrrX...',
      '....XrrrrX....',
      '.....XXXX.....'],
    chispa: [
      '....y....',
      '....y....',
      '....y....',
      '...yYy...',
      'yyyYYYyyy',
      '...yYy...',
      '....y....',
      '....y....',
      '....y....'],
    punto: ['.dd.', 'dddd', 'dddd', '.dd.'],
    oscuro: 'pegatina',
    claro: { clawd: [0, 12], insignia: [18, 0], pausa: [0, 0], puntos: [[7, 14, 21], 5], chispa: [22, 1] },
    oscura: { clawd: [0, 11], insignia: [17, 1], pausa: [1, 1], puntos: [[7, 14, 21], 4], chispa: [22, 0] }
  }
};

/* ───────────── los estados en el tiempo (4 fps, ciclos de 18 pasos = 4,5 s) ─────────────
 * Cada estado da, para el paso f, la lista de capas [qué, variante]. El still es el paso
 * que mejor lo resume sin movimiento.
 */
const FPS = 4, CICLO = 18, CICLO_ESPERA = 12;   // 4,5 s y 3 s
const TIEMPO = {
  reposo: { fps: 1, n: 1, still: 0, capas: () => [['clawd', 'cerrados']] },
  // Ráfaga en el primer segundo: teclea (I, D, I, D) mientras los puntos pasan de 1 a 2; después,
  // 3 puntos y las manos quietas 3,5 s (el still).
  trabajando: { fps: FPS, n: CICLO, still: 8, capas: f => [['clawd', f < 4 ? ['tecleoI', 'tecleoD'][f % 2] : 'base'], ['puntos', f < 4 ? 1 + (f >> 1) : 3]] },
  // El brazo arriba, con la mano hacia la insignia (el still, también sin movimiento); cada 3 s
  // lo baja y lo sube dos veces (saluda).
  espera: { fps: FPS, n: CICLO_ESPERA, still: 0, capas: f => [['clawd', f < 4 && f % 2 === 1 ? 'base' : 'saludo'], ['insignia']] },
  limite: { fps: 1, n: 1, still: 0, capas: () => [['clawd', 'cansados'], ['pausa']] },
  terminado: { fps: 1, n: 1, still: 0, capas: () => [['clawd', 'felices'], ['chispa']] }
};
const VARIANTES = ['base', 'cerrados', 'cansados', 'felices', 'tecleoI', 'tecleoD', 'saludo'];

/* ───────────── utilidades de rejilla ───────────── */
const N4 = [[1, 0], [-1, 0], [0, 1], [0, -1]];
function retocar(m, cambios, nombre) {
  const g = m.map(r => r.split(''));
  cambios.forEach(([x, y, t]) => {
    if (!g[y] || x < 0 || x + t.length > g[y].length) throw new Error('Retoque fuera de la máscara en ' + nombre + ': ' + [x, y, t].join(','));
    for (let i = 0; i < t.length; i++) g[y][x + i] = t[i];
  });
  return g.map(r => r.join(''));
}
function vacia(N) { const g = []; for (let j = 0; j < N; j++) g.push(Array(N).fill('.')); return g; }
function estampar(g, filas, x, y, nombre) {
  filas.forEach((r, j) => { for (let i = 0; i < r.length; i++) {
    if (r[i] === '.') continue;
    if (!g[y + j] || x + i < 0 || x + i >= g.length) throw new Error('Se sale del icono: ' + nombre);
    g[y + j][x + i] = r[i];
  } });
}
const transparente = (g, x, y) => !g[y] || g[y][x] === undefined || g[y][x] === '.';
// «Plano»: quita, hasta que no quede ninguno, el contorno oscuro que toca lo transparente.
function plano(g) {
  for (let cambio = true; cambio;) {
    cambio = false;
    const quitar = [];
    g.forEach((r, y) => r.forEach((ch, x) => { if (CONTORNOS.indexOf(ch) >= 0 && N4.some(([dx, dy]) => transparente(g, x + dx, y + dy))) quitar.push([x, y]); }));
    quitar.forEach(([x, y]) => { g[y][x] = '.'; cambio = true; });
  }
  return g;
}
// «Pegatina»: solo el borde L de 1 px (lo transparente que toca algo opaco); va debajo de las capas.
function pegatina(g) {
  return g.map((r, y) => r.map((ch, x) => (ch === '.' && N4.some(([dx, dy]) => !transparente(g, x + dx, y + dy)) ? 'L' : '.')).join(''));
}

/* ───────────── construcción ───────────── */
const SPRITES = {}, POSES = {}, ICONOS = {};
function sprite(id, rows) { U.rectangular(rows, id); SPRITES[id] = { palette: 'bandeja', anchor: [0, 0], rows: rows.slice() }; }

DIBUJADOS.forEach(N => {
  const A = ARTE[N], p = 'bandeja.' + N;
  // Filas de cada pieza (para componer la barra oscura) y sus sprites (para la clara).
  const filas = {};
  VARIANTES.forEach(v => {
    const m = v === 'base' ? A.clawd : retocar(A.clawd, A.retoques[v], N + ' ' + v);
    filas['clawd.' + v] = U.hornear(m, A.sombra);
  });
  filas.insignia = A.insignia; filas.pausa = A.pausa; filas.chispa = A.chispa;
  filas.punto = Array.isArray(A.punto) ? A.punto : Array(A.punto).fill('d'.repeat(A.punto));
  for (const k in filas) sprite(p + '.' + k, filas[k]);

  // Capas de un paso → [{sprite, x, y}] con las posiciones de una barra.
  function colocar(estado, f, lugar) {
    const out = [];
    TIEMPO[estado].capas(f).forEach(([que, v]) => {
      if (que === 'clawd') out.push({ que, id: 'clawd.' + v, x: lugar.clawd[0], y: lugar.clawd[1] });
      else if (que === 'puntos') { const [xs, y] = lugar.puntos; for (let i = 0; i < v; i++) out.push({ que, id: 'punto', x: xs[i], y }); }
      else out.push({ que, id: que, x: lugar[que][0], y: lugar[que][1] });
    });
    return out;
  }
  ICONOS[N] = { claro: {}, oscuro: {} };
  const bordes = {};
  ESTADOS.concat(OPCIONALES).forEach(e => {
    const T = TIEMPO[e], op = { fps: T.fps, n: T.n, still: T.still, box: [N, N] };
    const claro = p + '.claro.' + e, oscuro = p + '.oscuro.' + e;
    POSES[claro] = U.pose(op, (f, put) => colocar(e, f, A.claro).forEach(c => put(p + '.' + c.id, c.x, c.y)));
    // Barra oscura, con la regla del tamaño.
    const vistos = {};
    POSES[oscuro] = U.pose(op, (f, put) => {
      const capas = colocar(e, f, A.oscura || A.claro), g = vacia(N);
      if (A.oscuro === 'plano') {          // un fotograma entero, sin el contorno que da a la barra
        capas.forEach(c => estampar(g, filas[c.id], c.x, c.y, oscuro));
        const rows = plano(g).map(r => r.join('')), clave = rows.join('/');
        if (!(clave in vistos)) { vistos[clave] = oscuro + '.' + Object.keys(vistos).length; sprite(vistos[clave], rows); }
        put(vistos[clave], 0, 0);
        return;
      }
      // «pegatina»: el borde de lo que lo lleva, debajo; encima, las mismas capas que en la barra clara.
      capas.filter(c => CON_BORDE.indexOf(c.que) >= 0).forEach(c => estampar(g, filas[c.id], c.x, c.y, oscuro));
      const rows = pegatina(g), clave = rows.join('/');
      if (!(clave in bordes)) { bordes[clave] = p + '.borde.' + Object.keys(bordes).length; sprite(bordes[clave], rows); }
      put(bordes[clave], 0, 0);
      capas.forEach(c => put(p + '.' + c.id, c.x, c.y));
    });
    ICONOS[N].claro[e] = claro; ICONOS[N].oscuro[e] = oscuro;
  });
});

const BANDEJA = {
  drawn: DIBUJADOS,
  bars: BARRAS,
  // Colores de referencia de la barra de tareas de Windows 11: contra ellos se comprueba el
  // borde de los iconos y la página pinta con ellos sus barras (--bandeja-barra-claro/oscuro).
  barColors: BARRA,
  states: ESTADOS,
  optionalStates: OPCIONALES,
  icons: ICONOS,
  derived: [
    { size: 36, from: 32, scale: 1, pad: 2 },
    { size: 40, from: 20, scale: 2, pad: 0 },
    { size: 48, from: 24, scale: 2, pad: 0 }
  ]
};

/* ───────────── comprobaciones propias (sobre el JSON ya montado) ───────────── */
// Compone un fotograma en una rejilla de caracteres (con su paleta) de N × N.
function componer(datos, fr, N) {
  const g = vacia(N), pal = [];
  for (let j = 0; j < N; j++) pal.push(Array(N).fill(null));
  fr.forEach(c => {
    const S = datos.sprites[c.sprite];
    S.rows.forEach((r, j) => { for (let i = 0; i < r.length; i++) {
      const x = c.x - S.anchor[0] + i, y = c.y - S.anchor[1] + j;
      if (r[i] !== '.' && g[y] && x >= 0 && x < N) { g[y][x] = r[i]; pal[y][x] = S.palette; }
    } });
  });
  return { g, pal };
}
// Cambios de imagen por segundo de una pose en bucle.
function cambiosPorSegundo(P) {
  const n = P.seq.length;
  let c = 0; for (let k = 0; k < n; k++) if (P.seq[k] !== P.seq[(k + n - 1) % n]) c++;
  return c * P.fps / n;
}
// Parte de los pasos de un ciclo en que el fotograma no cambia respecto al anterior.
function quieto(P) {
  const n = P.seq.length;
  let q = 0; for (let k = 0; k < n; k++) if (P.seq[k] === P.seq[(k + n - 1) % n]) q++;
  return q / n;
}
const gris = hex => { const l = U.luminancia(hex); return l <= 0.0031308 ? 12.92 * l : 1.055 * Math.pow(l, 1 / 2.4) - 0.055; };

function comprobar(datos) {
  const errores = [], avisos = [], T = datos.tray;
  const estados = T.states.concat(T.optionalStates);
  estados.forEach(e => { if (PRIORIDAD.indexOf(e) < 0) errores.push('El estado del icono ' + e + ' no tiene prioridad'); });
  T.drawn.forEach(N => T.bars.forEach(b => {
    const tema = b === 'oscuro' ? 'dark' : 'light', fondo = T.barColors[b];
    const color = (k, c) => U.deTema(datos.palettes[k.pal[c[1]][c[0]]][k.g[c[1]][c[0]]], tema);
    const quietos = {}, ritmo = {};
    estados.forEach(e => {
      const id = T.icons[N][b][e], P = datos.poses[id];
      if (!P) return;
      // Ritmo: pocos cambios por segundo (cada uno es una llamada a Shell_NotifyIcon).
      const cps = cambiosPorSegundo(P);
      if (cps > MAX_CAMBIOS) errores.push('Icono ' + id + ': ' + cps.toFixed(2) + ' cambios/s (más de ' + MAX_CAMBIOS + ')');
      // Lo animado descansa: quieto al menos MIN_QUIETO del ciclo (un icono junto al reloj no debe moverse sin parar).
      if (P.frames.length > 1) {
        ritmo[e] = cps;
        if (quieto(P) < MIN_QUIETO) errores.push('Icono ' + id + ': quieto el ' + Math.round(quieto(P) * 100) + ' % del ciclo (menos del ' + Math.round(MIN_QUIETO * 100) + ' %)');
      }
      P.frames.forEach((fr, i) => {
        if (!fr.length) { errores.push('Icono vacío: ' + id + ' fotograma ' + i); return; }
        const k = componer(datos, fr, N), malos = [];
        // Borde de la silueta (lo opaco que toca lo transparente o el canto): ≥ 3:1 contra la barra.
        k.g.forEach((r, y) => r.forEach((ch, x) => {
          if (ch === '.' || !N4.some(([dx, dy]) => transparente(k.g, x + dx, y + dy))) return;
          const q = U.contraste(color(k, [x, y]), fondo);
          if (q < 3) malos.push(x + ',' + y + ' ' + q.toFixed(2) + ':1');
        }));
        if (malos.length) errores.push('Borde del icono sin contraste con la barra ' + b + ' (' + id + ', fotograma ' + i + ', ' + malos.length + ' px; p. ej. ' + malos.slice(0, 3).join('; ') + ')');
        // El «!» (k) no toca el contorno de la insignia (K): si lo toca se lee como una «H».
        k.g.forEach((r, y) => r.forEach((ch, x) => {
          if (ch === 'k' && N4.some(([dx, dy]) => (k.g[y + dy] || [])[x + dx] === 'K')) errores.push('El «!» toca el contorno de la insignia en ' + id + ' (' + x + ',' + y + ')');
        }));
      });
      quietos[e] = componer(datos, P.frames[P.seq[P.still]], N);
    });
    // Lo que más importa no se mueve menos: entre los estados animados, uno de más prioridad no tiene
    // menos cambios por segundo que otro de menos (límite y terminado son quietos: los separa la forma).
    const animados = PRIORIDAD.filter(e => e in ritmo);
    animados.forEach((e1, i) => animados.slice(i + 1).forEach(e2 => {
      if (ritmo[e1] < ritmo[e2]) errores.push('Icono de ' + N + ' px, barra ' + b + ': ' + e1 + ' se mueve menos que ' + e2 + ' (' + ritmo[e1].toFixed(2) + ' frente a ' + ritmo[e2].toFixed(2) + ' cambios/s)');
    }));
    // De reojo y en gris: el still de cada par de estados difiere en bastantes píxeles.
    const minimo = Math.ceil(8 * (N / 16) * (N / 16)), fg = gris(fondo);
    const tono = (k, x, y) => (k.g[y][x] === '.' ? fg : gris(color(k, [x, y])));
    estados.forEach((e1, i) => estados.slice(i + 1).forEach(e2 => {
      const a = quietos[e1], z = quietos[e2];
      if (!a || !z) return;
      let d = 0;
      for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) if (Math.abs(tono(a, x, y) - tono(z, x, y)) >= 0.12) d++;
      if (d < minimo) errores.push('En gris, ' + e1 + ' y ' + e2 + ' casi no se distinguen a ' + N + ' px sobre la barra ' + b + ' (' + d + ' px distintos; mínimo ' + minimo + ')');
    }));
  }));
  return { errores, avisos };
}

module.exports = {
  dueno: 'bandeja',
  prefijos: PREFIJOS,
  construir() {
    const pal = {}; for (const k in PALETA) pal[k] = U.par(PALETA[k]);
    return { palettes: { bandeja: pal }, sprites: SPRITES, poses: POSES, tray: BANDEJA };
  },
  comprobar,
  arte: ARTE   // los Clawd de cada tamaño, para src/mascotas.js
};
