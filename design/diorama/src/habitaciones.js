'use strict';
/* Dueño: habitaciones.
 *
 * Las cuatro habitaciones (estudio, despacho, dormitorio y espacio), con sus
 * huecos, luces de pantalla, ventanas y cielos, ambiente y cartel «+N»; el
 * horario del cielo y la regla de composición (composition). Salen de las
 * escenas de la v1, sin los
 * personajes pintados dentro: ahora son ocupantes que se colocan en los huecos.
 *
 * Cada habitación se dibuja como código sobre una rejilla de 56 × 36 y se guarda como datos:
 *   - back: el fondo completo, sin huecos, con el cielo de día en las ventanas;
 *   - windows[].skies: el interior de cada ventana para día, atardecer y noche;
 *   - patches: capas con condición (tema, cielo, estado) y el frente (z front);
 *   - slots[].lights: por hueco y nivel de luz, el halo de la pantalla en la pared
 *     (z back), el portátil (z front) y la paleta iluminada del ocupante (lit);
 *   - ambient: poses en coordenadas de la habitación (estrellas, vapor, led, reloj de arena).
 *
 * Criterio de luz (ESQUEMA §8 y §10):
 *   - el TEMA decide la paleta de la habitación (clara u oscura, por el contraste con el panel);
 *   - la HORA decide lo que se ve por las ventanas (día, atardecer o noche), las estrellas, la
 *     luz de luna y si las lámparas están encendidas (al atardecer y de noche, si hay alguien
 *     despierto: activa o límite);
 *   - el espacio no tiene día ni noche: nada suyo depende del cielo.
 * Estados de la habitación:
 *   - cerrada: paleta en penumbra (mismo matiz, más oscura), portátiles cerrados, nadie y nada
 *     animado; la ventana sigue dando su cielo;
 *   - durmiendo: el durmiente (en la mesa o en la cama), portátiles cerrados y el led del
 *     portátil del durmiente que respira (la app sigue en segundo plano); sin lámparas ni vapor;
 *   - activa: la luz de cada hueco según su ocupante; vapor en la taza;
 *   - límite: luz tenue y un reloj de arena (esperar al reinicio) en lugar de la taza.
 */
const U = require('./util');

const PREFIJOS = ['sala', 'cartel'];
const W = 56, H = 36;
const CIELOS_NOMBRES = ['dia', 'atardecer', 'noche'];
const DESPIERTA = ['activa', 'limite'];
// Lámpara encendida: la hora la enciende y solo si hay alguien despierto.
const ENCENDIDA = { sky: ['atardecer', 'noche'], state: DESPIERTA };

/* ───────────── colores comunes (ENV de la v1, sin el cielo) ───────────── */
const ENV = {
  K: ['#4A3328', '#120C16'],
  D: ['#DDA56B', '#8C5D3E'], d: ['#BD7E48', '#6B432B'], F: ['#9C6438', '#53321F'], X: ['#7E4C2A', '#3A2317'],
  T: ['#FFFFFF', '#F6EBC4'],
  N: ['#E68A6A', '#B25A4A'], n: ['#F2B39A', '#C8735F'],
  i: '#D25F4C', j: '#4F7CC9', u: '#E7B54A', v: '#5BAA7A', r: '#D77757', w: ['#FFF4DC', '#3A3046']
};
// Cielos de las ventanas: siguen la hora, no el tema (un solo color cada uno) y no se apagan
// con la habitación cerrada (la ventana sigue dando luz). Ninguno se usa en otro sitio.
const CIELOS = {
  dia: { bandas: ['#8DCBF2', '#B2E0F8'], sol: '#FFDE6E', nube: '#FFFFFE' },
  atardecer: { bandas: ['#8A78C2', '#EE9A8E', '#FFCC88'], sol: '#FFF2B8', nube: '#F7B7B0' },
  noche: { bandas: ['#1D2756', '#24306A'], luna: '#F2E3A6', estrella: '#B4BCE6' }
};
const COLORES_CIELO = new Set();
for (const k in CIELOS) for (const c in CIELOS[k]) [].concat(CIELOS[k][c]).forEach(x => COLORES_CIELO.add(U.color(x)));

/* ───────────── utilidades de color propias ───────────── */
// Mezcla con un color de luz distinto por tema: luz = [claro, oscuro], t = [claro, oscuro].
// La luz ámbar se mezcla en OKLCH (mezclaOklch); las demás, en sRGB como siempre.
function tintePar(p, luz, t) {
  const q = U.par(p), o = luz === LUZ.ambar.color ? [OKLCH.ambar, OKLCH.ambar] : luz === LUZ.fria.color ? [null, OKLCH.fria] : [null, null];
  const mezcla = (a, b, tt, m) => m ? mezclaOklch(a, b, tt, m) : U.mezcla(a, b, tt);
  return U.par([mezcla(q[0], luz[0], t[0], o[0]), mezcla(q[q.length - 1], luz[1], t[1], o[1])]);
}
// Mezcla en OKLCH por luz. En sRGB, una luz sobre una pared de color casi complementario pasa por el
// gris: la ámbar sobre azul o violeta, la fría sobre el suelo cálido del dormitorio. En OKLCH, la
// luminosidad y el croma van con la fuerza t, y el tono gira hacia el de la luz con peso min(1, giro · t):
// el halo toma el tono de la luz desde el anillo de fuera. El croma tiene un tope (sobre un cielo muy
// saturado saldría óxido) y, si el color no cabe en sRGB, se baja el croma, no el tono. La fría va solo
// en oscuro, con giro 6 (también el nivel 2 llega entero al tono de la luz, sin pasar por verdes) y un
// tope bajo para no saturar las otras salas; en claro, casi blanca, sigue la mezcla lineal.
const OKLCH = { ambar: { giro: 4, croma: 0.1 }, fria: { giro: 6, croma: 0.05 } };
const aLin = v => { v /= 255; return v <= 0.04045 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); };
const aGam = v => 255 * (v <= 0.0031308 ? 12.92 * v : 1.055 * Math.pow(v, 1 / 2.4) - 0.055);
function aOklab(c) {
  const [r, g, b] = U.rgb(c).map(aLin);
  const l = Math.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
  const m = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
  const s = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
  return [0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s, 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s];
}
function deOklab(L, a, b) {           // → sRGB lineal (puede salirse de [0, 1])
  const l = Math.pow(L + 0.3963377774 * a + 0.2158037573 * b, 3), m = Math.pow(L - 0.1055613458 * a - 0.0638541728 * b, 3), s = Math.pow(L - 0.0894841775 * a - 1.2914855480 * b, 3);
  return [4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s, -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s, -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s];
}
function mezclaOklch(pared, luz, t, o) {
  const A = aOklab(pared), B = aOklab(luz), Ca = Math.hypot(A[1], A[2]), Cb = Math.hypot(B[1], B[2]);
  const Hb = Math.atan2(B[2], B[1]), Ha = Ca < 0.02 ? Hb : Math.atan2(A[2], A[1]);
  let dh = Hb - Ha; if (dh > Math.PI) dh -= 2 * Math.PI; if (dh < -Math.PI) dh += 2 * Math.PI;
  const L = A[0] + (B[0] - A[0]) * t, H = Ha + dh * Math.min(1, o.giro * t);
  let C = Math.min(Ca + (Cb - Ca) * t, o.croma), lin = deOklab(L, C * Math.cos(H), C * Math.sin(H));
  for (let i = 0; i < 60 && lin.some(v => v < -1e-6 || v > 1 + 1e-6); i++) { C *= 0.97; lin = deOklab(L, C * Math.cos(H), C * Math.sin(H)); }
  return U.hex(lin.map(v => aGam(Math.max(0, Math.min(1, v)))));
}
// tenir() con colores: {carácter: [par nivel 1, par nivel 2…]} pasa a caracteres de la paleta.
function tintar(g, S, prueba, mapa) {
  const m = {}; for (const k in mapa) m[k] = mapa[k].map(c => S.ch(c));
  U.tenir(g, prueba, m);
}
// Mapa de tintes para unos caracteres de la paleta de la sala: niveles = [[t claro, t oscuro], …].
function mapaLuz(pal, chars, luz, niveles) {
  const m = {}; chars.forEach(k => { m[k] = niveles.map(t => tintePar(pal[k], luz, t)); }); return m;
}

/* ───────────── muebles ───────────── */
const PROPS = {
  lapShutOff: { pal: { K: ['#3E3A45', '#0E0B12'], L: ['#A9B1C2', '#5B6480'], G: ['#7E8799', '#303648'] }, rows: ['KKKKKKKKKK', 'KLLLLLLLGK'] },
  mug: { pal: { K: ['#4A3328', '#120C16'], m: ['#F7EEDF', '#D9CDBB'], M: ['#D9CBB6', '#A99C8A'], r: '#D77757' }, rows: ['KKKKK..', 'KmmmKKK', 'KmrMK.K', 'KmmMKKK', '.KKK...'] },
  clock: { pal: { K: ['#4A3328', '#120C16'], w: ['#FFF8EA', '#E9DDC6'], h: '#3A2418', r: '#D25F4C' }, rows: ['..KKK..', '.KwwwK.', 'KwwhwwK', 'KwwhrrK', 'KwwwwwK', '.KwwwK.', '..KKK..'] },
  // Flexo del estudio (a la izquierda, lejos del brazo en alto del hueco 1).
  lamp: { pal: { K: ['#4A3328', '#120C16'], Y: '#E9B949', Z: '#B8862A', y: ['#F4E3AE', '#C9B27A'] }, rows: ['.KKK.', 'KYYYK', 'KZZZK', '.KyK.', '..K..', '.K...', '.K...', '..K..', 'KKKK.'] },
  lampOn: { pal: { K: ['#4A3328', '#120C16'], Y: '#FFDE6E', Z: '#FFF2B8', y: ['#FFFFFF', '#F6EBC4'] }, rows: ['.KKK.', 'KYYYK', 'KZZZK', '.KyK.'] },
  // Planta del estudio, baja a la derecha: no tapa el brazo en alto (x ≤ 50).
  plantita: { pal: { K: ['#4A3328', '#120C16'], g: '#6DBA5E', G: '#3E8A47', p: '#C8643F', P: '#9A4630' }, rows: ['..g..', '.gGg.', '.gGgg', 'gGgG.', 'KKKKK', 'KppPK', '.KKK.'] },
  // Sansevieria del despacho, estrecha, a la izquierda.
  sanse: { pal: { K: ['#4A3328', '#120C16'], g: '#7CC36A', G: '#3E8A47', e: '#C9D86A', p: ['#E8E1D6', '#B9B0A4'], P: ['#C2B8AA', '#8F8578'] }, rows: ['.g..g', '.gGeg', 'gGegG', 'gGgGg', 'GgGgG', '.GgG.', 'KKKKK', 'KppPK', 'KppPK', '.KKK.'] },
  // Lámpara de banquero del despacho (pantalla verde), baja a la derecha.
  banquero: { pal: { K: ['#4A3328', '#120C16'], G: '#2F7A4E', g: '#55A774', y: ['#D9D2B4', '#8F8A70'], b: '#C9A04A' }, rows: ['.GGG.', 'GgggG', '.yyy.', '..b..', '.KKK.'] },
  banqueroOn: { pal: { K: ['#4A3328', '#120C16'], G: '#2F7A4E', g: ['#7BC796', '#73C08E'], y: '#FFF2B8' }, rows: ['.GGG.', 'GgggG', '.yyy.'] },
  moon: { pal: { M: '#F2E3A6' }, rows: ['.MM.', 'MM..', 'MM..', '.MM.'] },
  planet: { pal: { K: ['#3C3470', '#120C24'], p: '#F0A36B', P: '#C8714A', l: '#FFD3A6', r: ['#B5E0FF', '#9FB6FF'] },
    rows: ['....KKKKK....', '..KKllpppKK..', '.KllpppppPPK.', '.KlppppppPPrr', 'KlppppprrrPPK', 'KpprrrrPPPPPK', 'rrrKPPPPPPPK.', '..KKPPPPPKK..', '....KKKKK....'] },
  rock: { pal: { K: ['#3C3470', '#120C24'], l: ['#B9AEE6', '#8778B5'], m: ['#8C80C4', '#5A4D86'], M: ['#6E62A6', '#40355F'] },
    rows: ['.KKKK..', 'KllmmK.', 'KlmmmMK', 'KmmMMMK', '.KKKKK.'] }
};
function mueble(g, S, k, x, y) { U.estampar(g, PROPS[k].rows, x, y, S.traductor(PROPS[k].pal)); }
// Portátil abierto visto por detrás: tapa gris y el logo, que la pantalla enciende con su luz.
const LOGO = { fria: ['#E8F7FF', '#BDE8FF'], ambar: ['#FFE6A0', '#FFD06E'], tenue: ['#C7CEDA', '#76809D'] };
function portatil(g, S, nivel, x, y) {
  U.estampar(g, ['KKKKKKKKKK', 'KLLLnnLLLK', 'KLLLLLLLLK', 'KllllllllK'], x, y,
    S.traductor({ K: ['#3E3A45', '#0E0B12'], L: ['#A9B1C2', '#5B6480'], l: ['#858EA2', '#3F465D'], n: LOGO[nivel] }));
}

/* ───────────── piezas comunes ───────────── */
function pared(g, alto) { U.rect(g, 0, 0, 56, alto, 'A'); for (let x = 2; x < 56; x += 6) U.rect(g, x, 0, 1, alto, 'B'); U.rect(g, 0, 0, 56, 1, 'B'); }
// Ventana con el cielo pedido: marco, degradado, sol y nube, sol bajo o luna y estrellas,
// cruz, cortinas y alféizar. v = {x, y, w, h, sol, luna, nube, estrellas, cortinas}.
function ventana(g, S, cielo, v) {
  const C = CIELOS[cielo], x0 = v.x + 1, y0 = v.y + 1, w = v.w - 2, h = v.h - 2, nb = C.bandas.length;
  U.caja(g, v.x, v.y, v.w, v.h, S.ch(C.bandas[0]), 'K');
  for (let j = 0; j < h; j++) U.rect(g, x0, y0 + j, w, 1, S.ch(C.bandas[Math.floor(j * nb / h)]));
  if (cielo === 'dia') {
    U.rect(g, v.sol[0], v.sol[1], 3, 3, S.ch(C.sol));
    U.estampar(g, v.nube[2], v.nube[0], v.nube[1], c => S.ch(c === 'C' ? C.nube : C.bandas[1]));
  } else if (cielo === 'atardecer') {
    // Sol bajo: medio disco sobre el horizonte, abajo en el mismo cristal que el sol de día.
    U.estampar(g, ['.S.', 'SSS'], v.sol[0], y0 + h - 2, () => S.ch(C.sol));
    U.estampar(g, ['CCC.', '.CCC'], v.nube[0], v.nube[1] - 5, () => S.ch(C.nube));
  } else {
    U.estampar(g, PROPS.moon.rows, v.luna[0], v.luna[1], () => S.ch(C.luna));
    v.estrellas.forEach(([x, y]) => U.poner(g, x, y, S.ch(C.estrella)));
  }
  const mx = v.x + (v.w >> 1), my = v.y + (v.h >> 1);
  U.rect(g, mx, y0, 1, h, 'K'); U.rect(g, x0, my, w, 1, 'K');
  if (v.cortinas) {
    U.rect(g, x0, y0, 2, h, 'N'); U.rect(g, v.x + v.w - 3, y0, 2, h, 'N');
    U.rect(g, x0 + 1, y0, 1, h, 'n'); U.rect(g, v.x + v.w - 3, y0, 1, h, 'n');
  }
  U.rect(g, v.x - 1, v.y + v.h, v.w + 2, 1, 'D'); U.rect(g, v.x - 1, v.y + v.h + 1, v.w + 2, 1, 'X');
}
// Mesa corrida de la v1 (estudio y despacho): tablero en las filas 26-27, canto y frente con cajones.
function mesa(g) {
  U.rect(g, 0, 26, 56, 2, 'D'); U.rect(g, 0, 28, 56, 1, 'X'); U.rect(g, 0, 29, 56, 7, 'd');
  U.rect(g, 3, 30, 16, 5, 'K'); U.rect(g, 4, 31, 14, 3, 'd'); U.rect(g, 10, 32, 2, 1, 'D');
  U.rect(g, 37, 30, 16, 5, 'K'); U.rect(g, 38, 31, 14, 3, 'd'); U.rect(g, 44, 32, 2, 1, 'D');
  U.rect(g, 22, 31, 10, 1, 'F'); U.rect(g, 25, 33, 7, 1, 'F'); U.rect(g, 6, 26, 9, 1, 'F'); U.rect(g, 33, 27, 11, 1, 'F');
}

/* ───────────── sprites de la habitación ───────────── */
const PAL_FX = {
  T: ['#FFFFFF', '#FFF6D8'], t: ['#E9EEFF', '#C9CCEA'],          // estrellas: brillo y medio
  V: ['#FFFFFF', '#8A939E'],                                      // vapor
  L: ['#5BD06A', '#6BE07A'], l: ['#3C8A48', '#2E6B39'],           // led: encendido y a media luz
  '1': ['#F4F0FF', '#C9C3E6'], '2': ['#DDD6F5', '#8D86B8'], '3': ['#C6BFEA', '#5B5590'],   // estela de la estrella fugaz
  K: ['#4A3328', '#120C16'], g: ['#E6F4FA', '#9FB8C8'], y: ['#E9B949', '#F2C55A'], Y: ['#C98F2A', '#C98F2A']   // reloj de arena
};
// Cartel «+N»: tabla de 11 × 9 en la pared (detrás de los personajes), con «+» y una cifra de 3 × 5
// y un píxel de margen alrededor: a ×2, ni las cifras se pegan al marco ni el «+» a la cifra.
const PAL_CARTEL = { K: ['#4A3328', '#120C16'], w: ['#FFF4DC', '#3A3046'], t: ['#4A3328', '#F4EBDF'] };
const CIFRAS = {
  0: ['ttt', 't.t', 't.t', 't.t', 'ttt'], 1: ['.t.', 'tt.', '.t.', '.t.', 'ttt'], 2: ['tt.', '..t', '.t.', 't..', 'ttt'],
  3: ['tt.', '..t', '.t.', '..t', 'tt.'], 4: ['t.t', 't.t', 'ttt', '..t', '..t'], 5: ['ttt', 't..', 'tt.', '..t', 'tt.'],
  6: ['.tt', 't..', 'ttt', 't.t', 'ttt'], 7: ['ttt', '..t', '.t.', '.t.', '.t.'], 8: ['ttt', 't.t', 'ttt', 't.t', 'ttt'],
  9: ['ttt', 't.t', 'ttt', '..t', 'tt.']
};
const SPRITES = {};
function sprite(id, pal, rows, anchor) { U.rectangular(rows, id); SPRITES[id] = { palette: pal, anchor: anchor || [0, 0], rows: rows.slice() }; }
[['star1', ['T']], ['starDim', ['t']], ['starX', ['.T.', 'TTT', '.T.']],
  ['steam0', ['..V', '.V.', 'V..', '.V.']], ['steam1', ['.V.', '..V', '.V.', 'V..']],
  ['ledOn', ['L']], ['ledTenue', ['l']], ['trail0', ['TT']], ['trail1', ['11']], ['trail2', ['22']], ['trail3', ['33']],
  // Reloj de arena (5 × 7): la arena baja de arriba abajo; el grano del cuello cae a ratos.
  ['reloj0', ['KKKKK', 'KyyyK', '.KyK.', '..y..', '.KgK.', 'KgYgK', 'KKKKK']],
  ['reloj1', ['KKKKK', 'KgyyK', '.KyK.', '..g..', '.KgK.', 'KyYyK', 'KKKKK']]
].forEach(([k, rows]) => sprite('sala.fx.' + k, 'sala.fx', rows));
sprite('cartel.tabla', 'cartel', ['.KKKKKKKKK.'].concat(Array(7).fill('KwwwwwwwwwK'), ['.KKKKKKKKK.']));
sprite('cartel.mas', 'cartel', ['...', '.t.', 'ttt', '.t.', '...']);
for (let i = 0; i <= 9; i++) sprite('cartel.' + i, 'cartel', CIFRAS[i]);

/* ───────────── capas de ambiente (poses en coordenadas de la habitación) ───────────── */
const CAJA = [W, H];
// Estrellas de la ventana (solo con cielo de noche): una a una se encienden del todo un momento.
function estrellasVentana(estrellas) {
  return U.pose({ fps: 2, n: 12, still: 0, box: CAJA }, (f, p) => estrellas.forEach((s, i) => { if (f === i * 4 || f === i * 4 + 1) p('sala.fx.star1', s[0], s[1]); }));
}
// Vapor de la taza a 4 fps (más tranquilo que en la v1).
const vapor = (x, y, invertido) => U.pose({ fps: 4, n: 2, still: 0, box: CAJA }, (f, p) => p('sala.fx.steam' + (invertido ? 1 - f : f), x, y));
// Led del portátil del durmiente: respira despacio (4 s), la app sigue en segundo plano.
const led = (x, y) => U.pose({ fps: 2, n: 8, still: 2, box: CAJA }, (f, p) => { const k = [0, 1, 2, 2, 1, 0, 0, 0][f]; if (k) p(k === 2 ? 'sala.fx.ledOn' : 'sala.fx.ledTenue', x, y); });
// Reloj de arena del límite: dos imágenes a 1 fps (calma: esperar al reinicio, sin alarma).
const reloj = (x, y, flota) => U.pose({ fps: 1, n: 4, still: 0, box: CAJA }, (f, p) => p('sala.fx.reloj' + (f % 2), x, y + (flota ? [0, 0, 1, 1][f] : 0)));
// Espacio: seis estrellas que titilan (cada una se apaga a medias un paso de 24, a 4 fps).
const ESTRELLAS_ESPACIO = [[18, 4, 1], [35, 2, 0], [37, 11, 1], [28, 17, 0], [52, 21, 0], [3, 18, 1]];
const POSES = {
  'sala.estudio.estrellas': estrellasVentana([[23, 4], [28, 9], [21, 10]]),
  'sala.estudio.vapor': vapor(26, 16, false),
  'sala.estudio.led': led(18, 25),
  'sala.estudio.reloj': reloj(26, 19, false),
  'sala.despacho.estrellas': estrellasVentana([[26, 4], [31, 9], [25, 10]]),
  'sala.despacho.vapor': vapor(26, 16, true),
  'sala.despacho.led': led(18, 25),
  'sala.despacho.reloj': reloj(26, 19, false),
  'sala.dormitorio.estrellas': estrellasVentana([[10, 5], [6, 11], [11, 10]]),
  'sala.dormitorio.led': led(17, 29),
  'sala.dormitorio.reloj': reloj(26, 23, false),
  'sala.espacio.estrellas': U.pose({ fps: 4, n: 24, still: 0, box: CAJA }, (f, p) => ESTRELLAS_ESPACIO.forEach((s, k) => {
    const fase = (f + k * 4) % 24;
    if (fase === 0) return;                                   // un instante apagada
    if (s[2] && fase >= 10 && fase < 14) p('sala.fx.starX', s[0] - 1, s[1] - 1);
    else p(fase === 1 || fase === 23 ? 'sala.fx.starDim' : 'sala.fx.star1', s[0], s[1]);
  })),
  // Estrella fugaz: cruza en 8 pasos a 12 fps y descansa el resto: una cada 8 s.
  'sala.espacio.fugaz': U.pose({ fps: 12, n: 96, still: 95, box: CAJA }, (f, p) => {
    if (f < 8) for (let j = 0; j < 4; j++) { if (f - j < 0) continue; p('sala.fx.trail' + j, 38 - (f - j) * 2, 1 + (f - j)); }
  }),
  'sala.espacio.reloj': reloj(26, 3, true)
};

/* ───────────── luces de pantalla ───────────── */
// Niveles: fria (trabajando), ambar (te espera), tenue (libre o terminado), apagada (vacío, durmiendo o cerrada).
const LUCES = ['fria', 'ambar', 'tenue', 'apagada'];
// Color de la luz en cada tema y fuerza de los dos niveles del halo ([claro, oscuro]).
const LUZ = {
  fria: { color: ['#F2FBFF', '#8CC4E6'], niveles: [[0.62, 0.34], [0.34, 0.19]] },
  ambar: { color: ['#FFE08A', '#F0B44E'], niveles: [[0.66, 0.5], [0.4, 0.27]] }
};
// Halo en la pared: un óvalo alrededor del ocupante, más ancho que él (para que se vea a los
// lados y por encima de la cabeza) y con el borde tramado: luz, no un rectángulo pegado.
function haloPantalla(X, Y) {
  const cx = X, cy = Y - 7, rx = 15.5, ry = 11.5;
  return (x, y) => {
    const d = Math.pow((x - cx) / rx, 2) + Math.pow((y - cy) / ry, 2);
    return d < 0.42 ? 1 : d < 0.74 ? 2 : d < 1 ? ((x + y) % 2 ? 0 : 2) : 0;
  };
}

/* ───────────── habitaciones ───────────── */
// Franjas del cielo del espacio, de arriba abajo.
const BANDAS = [['#6F7FD0', '#0E1233'], ['#8E8EDB', '#18194A'], ['#B49EE0', '#2A1E5C'], ['#E3B4CF', '#3B2466']];
// Aura de un Arco: más pequeña que el halo de una pantalla y centrada en su cuerpo.
function auraArco(X, Y) {
  const cx = X, cy = Y - 8, rx = 12.5, ry = 10.5;
  return (x, y) => {
    const d = Math.pow((x - cx) / rx, 2) + Math.pow((y - cy) / ry, 2);
    return d < 0.4 ? 1 : d < 0.72 ? 2 : d < 1 ? ((x + y) % 2 ? 0 : 2) : 0;
  };
}
const SALAS = {
  estudio: {
    occupant: 'clawd',
    pal: { A: ['#CFE0C3', '#2E3B38'], B: ['#C1D5B3', '#29342F'] },
    ventanas: [{ x: 19, y: 2, w: 13, h: 11, sol: [27, 3], luna: [20, 3], nube: [20, 9, ['.CCC.', 'CsssC']], estrellas: [[23, 4], [28, 9], [21, 10]] }],
    fondo(g, S) {
      pared(g, 26);
      ventana(g, S, 'dia', this.ventanas[0]);
      // Estante con cuatro libros (de la v1).
      U.rect(g, 2, 10, 14, 1, 'F'); U.rect(g, 2, 11, 14, 1, 'X'); U.rect(g, 3, 12, 1, 2, 'X'); U.rect(g, 14, 12, 1, 2, 'X');
      U.caja(g, 3, 4, 3, 6, 'i'); U.caja(g, 6, 5, 3, 5, 'j'); U.caja(g, 9, 3, 3, 7, 'u'); U.caja(g, 12, 6, 3, 4, 'v');
      // Cuadro con el asterisco, a la izquierda del sitio del cartel «+N».
      U.caja(g, 34, 3, 9, 9, 'w');
      U.rect(g, 38, 5, 1, 5, 'r'); U.rect(g, 36, 7, 5, 1, 'r'); [[36, 5], [40, 5], [36, 9], [40, 9]].forEach(([x, y]) => U.poner(g, x, y, 'r'));
      mesa(g);
    },
    frente(g, S) { mueble(g, S, 'lamp', 0, 17); mueble(g, S, 'plantita', 51, 19); },
    parches: [
      // La taza (en el límite la sustituye el reloj de arena).
      { z: 'front', when: { state: ['cerrada', 'durmiendo', 'activa'] }, vacio: true, dibujar(g, S) { mueble(g, S, 'mug', 25, 21); } },
      // El flexo encendido y su cono en la pared y en la mesa.
      { z: 'back', when: ENCENDIDA, dibujar(g, S, pal) {
        const cono = (x, y) => { if (y < 20 || y > 27) return 0; const e = 2 + Math.round((y - 19) * 1.7); return x <= e - 4 ? 1 : x <= e ? 2 : 0; };
        tintar(g, S, cono, Object.assign(mapaLuz(pal, ['A', 'B'], LUZ.ambar.color, LUZ.ambar.niveles),
          mapaLuz(pal, ['D', 'F'], ['#FFEDB0', '#F2C673'], [[0.42, 0.36], [0.22, 0.18]])));
      } },
      { z: 'front', when: ENCENDIDA, vacio: true, dibujar(g, S) { mueble(g, S, 'lampOn', 0, 17); } }
    ],
    huecos: [{ x: 15, y: 27, litFromY: 20 }, { x: 41, y: 27, litFromY: 20 }],
    durmiente: { x: 15, y: 27 },
    ambiente: [
      { z: 'back', when: { sky: ['noche'], state: ['durmiendo', 'activa', 'limite'] }, pose: 'sala.estudio.estrellas' },
      { z: 'front', when: { state: ['activa'] }, pose: 'sala.estudio.vapor' },
      { z: 'front', when: { state: ['durmiendo'] }, pose: 'sala.estudio.led' },
      { z: 'front', when: { state: ['limite'] }, pose: 'sala.estudio.reloj' }
    ],
    cartel: { x: 44, y: 1 }
  },
  despacho: {
    occupant: 'clawd',
    pal: { A: ['#C9D8EC', '#2B3149'], B: ['#BACBE3', '#262B41'] },
    ventanas: [{ x: 23, y: 2, w: 11, h: 11, sol: [29, 3], luna: [24, 3], nube: [24, 9, ['.CC.', 'CssC']], estrellas: [[26, 4], [31, 9], [25, 10]] }],
    fondo(g, S) {
      pared(g, 26);
      ventana(g, S, 'dia', this.ventanas[0]);
      mueble(g, S, 'clock', 2, 3);
      // Corcho con notas; el cartel «+N» se clava encima, a la derecha.
      U.caja(g, 40, 1, 16, 12, 'D');
      U.rect(g, 41, 2, 3, 4, 'w'); U.rect(g, 41, 3, 2, 1, 'X'); U.rect(g, 41, 7, 3, 4, 'v');
      U.rect(g, 46, 3, 4, 4, 'u'); U.rect(g, 50, 7, 4, 3, 'w'); U.rect(g, 45, 8, 4, 2, 'i');
      U.poner(g, 42, 2, 'i'); U.poner(g, 47, 3, 'j'); U.poner(g, 42, 7, 'j');
      mesa(g);
    },
    frente(g, S) { mueble(g, S, 'sanse', 0, 16); mueble(g, S, 'banquero', 51, 21); },
    parches: [
      { z: 'front', when: { state: ['cerrada', 'durmiendo', 'activa'] }, vacio: true, dibujar(g, S) { mueble(g, S, 'mug', 25, 21); } },
      // La lámpara de banquero encendida: charco de luz en la mesa y algo de pared.
      { z: 'back', when: ENCENDIDA, dibujar(g, S, pal) {
        const luz = (x, y) => {
          if (y >= 26 && y <= 27) { const dx = Math.abs(x - 53); return dx <= 3 ? 1 : dx <= 6 ? 2 : 0; }
          const d = Math.pow((x - 53) / 7, 2) + Math.pow((y - 23) / 4, 2);
          return y < 26 && d < 0.45 ? 1 : y < 26 && d < 1 ? 2 : 0;
        };
        tintar(g, S, luz, Object.assign(mapaLuz(pal, ['A', 'B'], LUZ.ambar.color, LUZ.ambar.niveles),
          mapaLuz(pal, ['D', 'F'], ['#FFEDB0', '#F2C673'], [[0.42, 0.36], [0.22, 0.18]])));
      } },
      { z: 'front', when: ENCENDIDA, vacio: true, dibujar(g, S) { mueble(g, S, 'banqueroOn', 51, 21); } }
    ],
    huecos: [{ x: 15, y: 27, litFromY: 20 }, { x: 41, y: 27, litFromY: 20 }],
    durmiente: { x: 15, y: 27 },
    ambiente: [
      { z: 'back', when: { sky: ['noche'], state: ['durmiendo', 'activa', 'limite'] }, pose: 'sala.despacho.estrellas' },
      { z: 'front', when: { state: ['activa'] }, pose: 'sala.despacho.vapor' },
      { z: 'front', when: { state: ['durmiendo'] }, pose: 'sala.despacho.led' },
      { z: 'front', when: { state: ['limite'] }, pose: 'sala.despacho.reloj' }
    ],
    cartel: { x: 44, y: 1 }
  },
  dormitorio: {
    occupant: 'clawd',
    pal: { A: ['#E4D2EA', '#2F2541'], B: ['#D8C3E0', '#2A213A'], N: ['#B98BC9', '#5A4473'], n: ['#CDA6DA', '#6C5488'], H: ['#7FA0DA', '#3E5592'], h: ['#A3BDEA', '#5671B0'] },
    sinEnv: ['T', 'i', 'j', 'u', 'v', 'r'],
    ventanas: [{ x: 2, y: 3, w: 13, h: 11, sol: [9, 4], luna: [5, 4], nube: [5, 10, ['CC.', 'Css']], estrellas: [[10, 5], [6, 11], [11, 10]], cortinas: true }],
    fondo(g, S) {
      // Pared hasta la fila 20, zócalo y suelo de madera: la cama, contra la pared; las mesas, delante.
      pared(g, 21);
      U.rect(g, 0, 21, 56, 1, 'X'); U.rect(g, 0, 22, 56, 14, 'D');
      U.rect(g, 2, 24, 11, 1, 'F'); U.rect(g, 46, 23, 9, 1, 'F'); U.rect(g, 26, 30, 4, 1, 'F'); U.rect(g, 0, 27, 6, 1, 'F'); U.rect(g, 49, 28, 7, 1, 'F');
      ventana(g, S, 'dia', this.ventanas[0]);
      // Guirnalda de bombillas sobre la cama (se encienden con la lámpara: atardecer y noche).
      for (let x = 17; x <= 41; x++) U.poner(g, x, 2 + Math.round(2.2 * (1 - Math.pow((x - 29) / 12, 2))), 'X');
      this.bombillas.forEach(([x, y]) => U.poner(g, x, y, S.ch(['#EDE3F0', '#5C4E6E'])));
      // Cama de la v1, cuatro filas más arriba: cabecero, almohada, colcha a rayas y patas.
      U.caja(g, 17, 7, 26, 16, 'd'); U.rect(g, 18, 7, 24, 1, 'D'); U.poner(g, 17, 7, 'A'); U.poner(g, 42, 7, 'A');
      almohadas(g, S);
      colcha(g);
      U.rect(g, 15, 27, 2, 3, 'X'); U.rect(g, 43, 27, 2, 3, 'X');
      // Dos mesas blancas delante (huecos en 14,31 y 41,31): tablero en 30-31, canto, faldón y patas.
      [[3, 23], [30, 23]].forEach(([x0, w]) => mesita(g, S, x0, w));
    },
    bombillas: [[19, 4], [24, 5], [29, 6], [34, 5], [39, 4]],
    parches: [
      // La colcha tapa al durmiente en la cama (solo durmiendo: despiertos, los de las mesas van delante).
      { z: 'front', when: { state: ['durmiendo'] }, vacio: true, dibujar(g) { colcha(g); } },
      // Luz de luna en el suelo, desde la ventana (solo con cielo de noche, en los dos temas).
      { z: 'back', when: { sky: ['noche'] }, dibujar(g, S, pal) {
        const luna = (x, y) => { if (y < 22 || y > 29) return 0; const x0 = 3 + (y - 22); return x >= x0 + 2 && x < x0 + 8 ? 1 : x >= x0 && x < x0 + 10 ? 2 : 0; };
        tintar(g, S, luna, mapaLuz(pal, ['D', 'F'], LUZ.fria.color, LUZ.fria.niveles));
      } },
      // Guirnalda encendida: bombillas de colores y un poco de luz en la pared.
      { z: 'back', when: ENCENDIDA, dibujar(g, S, pal) {
        const cerca = (x, y) => this.bombillas.some(([bx, by]) => Math.abs(x - bx) + Math.abs(y - by) === 1) ? 1 : 0;
        tintar(g, S, cerca, mapaLuz(pal, ['A', 'B'], LUZ.ambar.color, [LUZ.ambar.niveles[1]]));
        const col = ['#FFDE6E', '#FF9FB2', '#B2E0F8', '#FFDE6E', '#B8F59A'];
        this.bombillas.forEach(([x, y], i) => U.poner(g, x, y, S.ch(col[i])));
      } }
    ],
    huecos: [{ x: 14, y: 31, litFromY: 24 }, { x: 41, y: 31, litFromY: 24 }],
    luzEn: (pal, L) => Object.assign(mapaLuz(pal, ['A', 'B', 'D', 'F'], L.color, L.niveles), mapaLuz(pal, ['H', 'h'], L.color, [L.niveles[1], L.niveles[1]])),
    durmiente: { x: 30, y: 22, capas: [{ z: 'back', pose: 'clawd.cama', x: 0, y: 0 }] },
    ambiente: [
      { z: 'back', when: { sky: ['noche'], state: ['durmiendo', 'activa', 'limite'] }, pose: 'sala.dormitorio.estrellas' },
      { z: 'front', when: { state: ['durmiendo'] }, pose: 'sala.dormitorio.led' },
      { z: 'front', when: { state: ['limite'] }, pose: 'sala.dormitorio.reloj' }
    ],
    cartel: { x: 44, y: 1 }
  },
  espacio: {
    occupant: 'arco',
    pal: {},
    ventanas: [],
    // Sin ventana ni día y noche: el fondo de estrellas no cambia con la hora (solo con el tema).
    fondo(g, S) {
      const bandas = BANDAS.map(b => S.ch(b));
      const y0 = [0, 9, 18, 27];
      for (let i = 0; i < 4; i++) {
        U.rect(g, 0, y0[i], 56, 9, bandas[i]);
        if (i) for (let x = 0; x < 56; x += 2) { U.poner(g, x + (i % 2), y0[i] - 1, bandas[i]); U.poner(g, x + 1 - (i % 2), y0[i], bandas[i - 1]); }
      }
      // Estrellas quietas y tenues, lejos de los Arcos (las que titilan van en el ambiente).
      [[23, 1], [33, 7], [54, 13], [8, 31], [16, 34], [44, 34]].forEach(([x, y]) => U.poner(g, x, y, S.ch(['#E9EEFF', '#B9B6E6'])));
      mueble(g, S, 'planet', 43, 0); mueble(g, S, 'rock', 0, 30);
    },
    parches: [],
    // Dos Arcos a la misma altura, separados 24 px; las sombras caen en la franja de abajo.
    huecos: [{ x: 16, y: 28, litFromY: 36 }, { x: 40, y: 28, litFromY: 36 }],
    // Sin pantallas: la luz del estado es un aura en el cielo alrededor de cada Arco (fría o ámbar).
    halo: auraArco,
    luzEn: (pal, L, S) => { const m = {}; BANDAS.forEach(b => { m[S.ch(b)] = L.niveles.map(t => tintePar(b, L.color, t)); }); return m; },
    durmiente: { x: 28, y: 27 },
    ambiente: [
      { z: 'back', when: { state: ['durmiendo', 'activa', 'limite'] }, pose: 'sala.espacio.estrellas' },
      { z: 'back', when: { state: ['activa'] }, pose: 'sala.espacio.fugaz' },
      { z: 'front', when: { state: ['limite'] }, pose: 'sala.espacio.reloj' }
    ],
    cartel: { x: 1, y: 1 }
  }
};
// Colcha del dormitorio (en el fondo y, durmiendo, también delante del durmiente).
function colcha(g) {
  U.caja(g, 15, 18, 30, 9, 'H'); U.rect(g, 16, 19, 28, 1, 'h');
  for (let x = 18; x < 44; x += 5) U.rect(g, x, 21, 2, 5, 'h');
}
// Dos almohadas lila claro sobre el cabecero (redondeadas, con su sombra).
function almohadas(g, S) {
  const a = S.ch(['#FBF6FC', '#BFAED0']), s = S.ch(['#E4D4EC', '#8F7DA6']);
  [[21, 9], [30, 9]].forEach(([x, w]) => { U.rect(g, x, 12, w, 4, a); U.rect(g, x, 15, w, 1, s); U.rect(g, x + w - 1, 13, 1, 2, s); U.poner(g, x, 12, 'd'); U.poner(g, x + w - 1, 12, 'd'); });
  U.rect(g, 21, 16, 18, 1, 'w');
}
// Mesa blanca del dormitorio: tablero (filas 30-31), canto y patas, con el suelo entre ellas.
function mesita(g, S, x0, w) {
  const tab = S.ch(['#F6F0EA', '#6A5B7E']), canto = S.ch(['#D2C2B4', '#463A59']);
  U.rect(g, x0, 30, w, 2, tab); U.rect(g, x0, 32, w, 1, canto);
  U.rect(g, x0 - 1, 30, 1, 3, 'K'); U.rect(g, x0 + w, 30, 1, 3, 'K'); U.rect(g, x0, 33, w, 1, 'K');
  [x0, x0 + w - 3].forEach(x => { U.rect(g, x, 34, 3, 2, 'K'); U.rect(g, x + 1, 34, 1, 2, canto); });
}

/* ───────────── construcción ───────────── */
// Habitación cerrada: la luz apagada. Cada color se multiplica por un mismo factor en los tres
// canales, así conserva el matiz (se lee «no hay nadie», no «avería»); los colores del cielo se quedan.
const PENUMBRA = [0.63, 0.74];                         // [claro, oscuro]
function apagar(p) {
  const q = U.par(p);
  if (q.length === 1 && COLORES_CIELO.has(q[0])) return q;
  const mul = (c, f) => U.hex(U.rgb(c).map(v => v * f));
  return U.par([mul(q[0], PENUMBRA[0]), mul(q[q.length - 1], PENUMBRA[1])]);
}

function construirSala(id, def) {
  // Colores fijos: los comunes (menos los que la habitación no usa: hay 62 caracteres) y los suyos.
  const fijos = Object.assign({}, ENV, def.pal);
  (def.sinEnv || []).forEach(k => delete fijos[k]);
  const S = new U.PaletaAuto(fijos);
  const pal = S.pal;                                   // pares por carácter (para los tintes)
  const base = U.rejilla(W, H);
  def.fondo(base, S);
  base.forEach((r, y) => r.forEach((c, x) => { if (c === '.') throw new Error('Fondo con hueco en ' + id + ' ' + x + ',' + y); }));
  const filasUsadas = [U.filasDe(base)];

  // Ventanas: el interior completo para cada cielo.
  const windows = def.ventanas.map(v => {
    const skies = {};
    CIELOS_NOMBRES.forEach(c => {
      const g = U.copia(base); ventana(g, S, c, v);
      skies[c] = U.trozo(g, v.x + 1, v.y + 1, v.w - 2, v.h - 2);
      filasUsadas.push(skies[c].rows);
    });
    return { x: v.x, y: v.y, w: v.w, h: v.h, skies };
  });

  // Frente (siempre) y parches con condición, en orden de pintado. Los de «vacio» se dibujan
  // sobre una rejilla vacía (se guardan enteros: van delante de alguien); los demás, como la
  // diferencia con el fondo (tintes de luz).
  const patches = [];
  const recorte = (dibujar, que) => { const f = U.rejilla(W, H); dibujar(f); const r = U.recorte(f); if (!r) throw new Error('Parche vacío: ' + que); return r; };
  if (def.frente) {
    const r = recorte(f => def.frente(f, S), id + ' frente');
    patches.push({ z: 'front', x: r.x, y: r.y, rows: r.rows }); filasUsadas.push(r.rows);
  }
  def.parches.forEach((pd, i) => {
    let d;
    if (pd.vacio) d = recorte(f => pd.dibujar.call(def, f, S, pal), id + ' parche ' + i);
    else {
      const g = U.copia(base); pd.dibujar.call(def, g, S, pal);
      d = U.diferencia(base, g, id + ' parche ' + i);
      if (!d) throw new Error('Parche vacío en ' + id + ' (' + i + ')');
    }
    patches.push(Object.assign({ z: pd.z }, pd.when ? { when: pd.when } : {}, { x: d.x, y: d.y, rows: d.rows }));
    filasUsadas.push(d.rows);
  });

  // Huecos: por nivel de luz, halo (back), portátil (front) y paleta iluminada.
  const clawd = def.occupant === 'clawd';
  const slots = def.huecos.map((h, hi) => {
    const lights = {};
    LUCES.forEach(nv => {
      const parches = [];
      const luzEn = def.luzEn || (clawd ? (p, L) => mapaLuz(p, ['A', 'B'], L.color, L.niveles) : null);
      if (luzEn && LUZ[nv]) {
        const g = U.copia(base);
        tintar(g, S, (def.halo || haloPantalla)(h.x, h.y), luzEn(pal, LUZ[nv], S));
        const d = U.diferencia(base, g, id + ' halo ' + hi + ' ' + nv);
        if (d) { parches.push({ z: 'back', x: d.x, y: d.y, rows: d.rows }); filasUsadas.push(d.rows); }
      }
      if (clawd) {
        const r = recorte(f => nv === 'apagada' ? mueble(f, S, 'lapShutOff', h.x - 5, h.y - 3) : portatil(f, S, nv, h.x - 5, h.y - 5), id + ' portátil');
        parches.push({ z: 'front', x: r.x, y: r.y, rows: r.rows }); filasUsadas.push(r.rows);
      }
      const lit = {};
      if (clawd && nv !== 'apagada') lit.clawd = 'clawd.' + nv;
      lights[nv] = { lit, patches: parches };
    });
    return { x: h.x, y: h.y, litFromY: h.litFromY, lights };
  });

  const usados = U.usados(...filasUsadas);
  const exp = S.exportar(usados), cerrada = {};
  for (const k in exp) cerrada[k] = apagar(exp[k]);
  const palId = 'sala.' + id;
  return {
    palettes: { [palId]: exp, [palId + '.cerrada']: cerrada },
    room: {
      occupant: def.occupant,
      size: [W, H],
      palette: palId,
      closedPalette: palId + '.cerrada',
      back: { x: 0, y: 0, rows: U.filasDe(base) },
      windows,
      patches,
      slots,
      sleeper: { x: def.durmiente.x, y: def.durmiente.y, layers: (def.durmiente.capas || []).map(c => Object.assign({}, c)) },
      ambient: def.ambiente.map(a => Object.assign({ z: a.z }, a.when ? { when: a.when } : {}, { pose: a.pose, x: 0, y: 0 })),
      badge: { x: def.cartel.x, y: def.cartel.y }
    }
  };
}

/* ───────────── regla de composición y horario del cielo ───────────── */
const COMPOSICION = {
  roomStates: ['cerrada', 'durmiendo', 'activa', 'limite'],
  slotStates: ['trabajando', 'espera', 'libre', 'terminado'],
  priority: ['espera', 'trabajando', 'terminado', 'libre'],
  maxVisible: 2,
  lights: LUCES,
  lightBySlotState: { trabajando: 'fria', espera: 'ambar', libre: 'tenue', terminado: 'tenue' },
  lightEmptySlot: 'apagada',
  lightClosed: 'apagada',
  lightAsleep: 'apagada',
  lightAtLimit: 'tenue',
  badge: { board: 'cartel.tabla', plus: 'cartel.mas', digits: ['cartel.0', 'cartel.1', 'cartel.2', 'cartel.3', 'cartel.4', 'cartel.5', 'cartel.6', 'cartel.7', 'cartel.8', 'cartel.9'], plusAt: [2, 2], digitAt: [6, 2], max: 9 }
};
// Salida y puesta del sol en Madrid el día 15 de cada mes, en HORA ESTÁNDAR (CET, sin horario de
// verano), calculadas con el algoritmo de la NOAA (refracción −0,833°). El motor interpola entre
// meses por el día y suma una hora si el reloj del sistema está en horario de verano (ESQUEMA §10).
// Madrid sirve para la península: en Barcelona el sol va ~25 min antes y en A Coruña ~25 min después,
// dentro de los márgenes del atardecer. En Canarias se desvía hasta ~1 h (más al sur y al oeste): si
// hiciera falta, la app puede elegir otra tabla por la zona horaria del sistema.
const CIELO = {
  names: CIELOS_NOMBRES,
  dawn: { before: 30, after: 20 },
  dusk: { before: 45, after: 30 },
  months: [
    { sunrise: '08:36', sunset: '18:11' }, { sunrise: '08:10', sunset: '18:48' }, { sunrise: '07:28', sunset: '19:21' },
    { sunrise: '06:38', sunset: '19:52' }, { sunrise: '05:59', sunset: '20:23' }, { sunrise: '05:44', sunset: '20:46' },
    { sunrise: '05:56', sunset: '20:45' }, { sunrise: '06:25', sunset: '20:14' }, { sunrise: '06:54', sunset: '19:26' },
    { sunrise: '07:24', sunset: '18:37' }, { sunrise: '08:00', sunset: '17:59' }, { sunrise: '08:31', sunset: '17:49' }
  ]
};

/* ───────────── comprobaciones propias ───────────── */
const SIN_VENTANA = ['espacio'];
function minutos(hhmm) { const m = /^(\d\d):(\d\d)$/.exec(hhmm); return m ? +m[1] * 60 + +m[2] : NaN; }
// Píxeles (x,y en la habitación) que pinta una pose colocada con su origin en (ox, oy), en todos sus fotogramas.
function pixelesPose(datos, poseId, ox, oy) {
  const P = datos.poses[poseId], out = new Set();
  if (!P) return out;
  P.frames.forEach(fr => fr.forEach(c => {
    const S = datos.sprites[c.sprite]; if (!S) return;
    const x0 = ox - P.origin[0] + c.x - S.anchor[0], y0 = oy - P.origin[1] + c.y - S.anchor[1];
    S.rows.forEach((r, j) => { for (let i = 0; i < r.length; i++) if (r[i] !== '.') out.add((x0 + i) + ',' + (y0 + j)); });
  }));
  return out;
}
// Tono (grados) y saturación (0-1) HSL de un color.
function tonoSat(c) {
  const [r, g, b] = U.rgb(c).map(v => v / 255), M = Math.max(r, g, b), m = Math.min(r, g, b), d = M - m, l = (M + m) / 2;
  if (!d) return [0, 0];
  const h = M === r ? ((g - b) / d) % 6 : M === g ? (b - r) / d + 2 : (r - g) / d + 4;
  return [(h * 60 + 360) % 360, d / (1 - Math.abs(2 * l - 1))];
}
function pixelesParche(p) { const out = []; p.rows.forEach((r, j) => { for (let i = 0; i < r.length; i++) if (r[i] !== '.') out.push((p.x + i) + ',' + (p.y + j)); }); return out; }
function comprobar(datos) {
  const errores = [], avisos = [];
  const C = datos.composition, tabla = datos.sprites[C.badge.board];
  for (const id in datos.rooms) {
    const R = datos.rooms[id], O = datos.occupants[R.occupant];
    if (!R.windows.length && SIN_VENTANA.indexOf(id) < 0) errores.push('La habitación ' + id + ' no tiene ventana');
    // Cada hueco tiene portátil en todos los niveles o en ninguno.
    R.slots.forEach((s, i) => {
      const conFrente = LUCES.filter(nv => s.lights[nv] && s.lights[nv].patches.some(p => p.z === 'front'));
      if (conFrente.length && conFrente.length < LUCES.length) avisos.push(id + ' hueco ' + i + ': solo hay portátil en ' + conFrente.join(', '));
    });
    if (!O) continue;
    // Lo que va delante (muebles, taza, lámparas) no tapa a ningún ocupante despierto en ningún
    // fotograma (por ejemplo, el brazo en alto de «te espera»); el cartel «+N» (en la pared,
    // detrás de los personajes) tampoco queda tapado. «terminado» salta y pasa: no cuenta.
    // (solo los parches que pueden verse con alguien en los huecos: activa o límite)
    const conHuecos = p => !p.when || !p.when.state || p.when.state.some(e => DESPIERTA.indexOf(e) >= 0);
    const delante = new Set(); R.patches.filter(p => p.z === 'front' && conHuecos(p)).forEach(p => pixelesParche(p).forEach(k => delante.add(k)));
    const cartel = new Set(); tabla.rows.forEach((r, j) => { for (let i = 0; i < r.length; i++) if (r[i] !== '.') cartel.add((R.badge.x + i) + ',' + (R.badge.y + j)); });
    R.slots.forEach((s, i) => ['trabajando', 'espera', 'libre', 'limite'].forEach(e => (O.states[e] || []).forEach(L => {
      const px = pixelesPose(datos, L.pose, s.x + L.x, s.y + L.y);
      const tapa = [...px].filter(k => delante.has(k)), sobre = [...px].filter(k => cartel.has(k));
      if (tapa.length) errores.push(id + ' hueco ' + i + ' (' + e + '): el frente tapa al ocupante en ' + tapa.slice(0, 3).join(' ') + (tapa.length > 3 ? '…' : ''));
      if (sobre.length) errores.push(id + ' hueco ' + i + ' (' + e + '): el ocupante tapa el cartel «+N» en ' + sobre.slice(0, 3).join(' ') + (sobre.length > 3 ? '…' : ''));
    })));
  }
  // La luz ámbar («te espera») se lee como luz cálida y no como gris: dentro del halo (nivel 1), la
  // pared iluminada tiene tono HSL de 30° a 50° y saturación ≥ 35 %, en los dos temas.
  for (const id in datos.rooms) {
    const R = datos.rooms[id], def = SALAS[id], pal = datos.palettes[R.palette];
    if (!def) continue;
    const paredes = new Set((def.occupant === 'clawd' ? [def.pal.A, def.pal.B] : BANDAS).map(c => JSON.stringify(U.par(c))));
    R.slots.forEach((s, i) => {
      const p = s.lights.ambar && s.lights.ambar.patches.find(x => x.z === 'back'), nivel = (def.halo || haloPantalla)(s.x, s.y), malos = new Set();
      if (!p) return;
      p.rows.forEach((r, j) => [...r].forEach((c, k) => {
        const x = p.x + k, y = p.y + j;
        if (c === '.' || nivel(x, y) !== 1 || !paredes.has(JSON.stringify(pal[R.back.rows[y][x]]))) return;
        pal[c].forEach((h, t) => { const [tono, sat] = tonoSat(h); if (tono < 30 || tono > 50 || sat < 0.35) malos.add((pal[c].length > 1 ? ['claro', 'oscuro'][t] : 'los dos') + ' ' + h + ' (' + Math.round(tono) + '°, ' + Math.round(sat * 100) + ' %)'); });
      }));
      if (malos.size) errores.push(id + ' hueco ' + i + ': la luz ámbar no se lee cálida en ' + [...malos].join(', '));
    });
    // La luz fría se lee fría en oscuro (§14): en el nivel 1 del halo, matiz OKLCH a ±35° del de la luz y croma
    // entre 0,02 y 0,06 (ni gris sobre los suelos cálidos ni chillona).
    const lch = c => { const [, a, b] = aOklab(c); return [(Math.atan2(b, a) * 180 / Math.PI + 360) % 360, Math.hypot(a, b)]; };
    const [tonoFria] = lch(LUZ.fria.color[1]);
    R.slots.forEach((s, i) => {
      const p = s.lights.fria && s.lights.fria.patches.find(x => x.z === 'back'), nivel = (def.halo || haloPantalla)(s.x, s.y), malos = new Set();
      if (!p) return;
      p.rows.forEach((r, j) => [...r].forEach((c, k) => {
        if (c === '.' || nivel(p.x + k, p.y + j) !== 1) return;
        const h = pal[c][pal[c].length - 1], [tono, croma] = lch(h), d = Math.abs(tono - tonoFria);
        if (Math.min(d, 360 - d) > 35 || croma < 0.02 || croma > 0.06) malos.add(h + ' (' + Math.round(tono) + '°, C ' + croma.toFixed(3) + ')');
      }));
      if (malos.size) errores.push(id + ' hueco ' + i + ': la luz fría no se lee fría en oscuro en ' + [...malos].slice(0, 4).join(', ') + (malos.size > 4 ? '… (' + malos.size + ')' : ''));
    });
    // «cerrada» conserva el matiz de cada color (ESQUEMA §4): como mucho 10° en los que tienen saturación ≥ 15 %.
    const cerrada = datos.palettes[R.closedPalette], giros = [];
    for (const c in pal) pal[c].forEach((h, t) => {
      const o = cerrada[c][Math.min(t, cerrada[c].length - 1)], [h1, s1] = tonoSat(h), [h2] = tonoSat(o), d = Math.abs(h1 - h2);
      if (s1 >= 0.15 && Math.min(d, 360 - d) > 10) giros.push(h + ' → ' + o + ' (' + Math.round(Math.min(d, 360 - d)) + '°)');
    });
    if (giros.length) errores.push(id + ': la penumbra de «cerrada» gira el matiz en ' + giros.slice(0, 3).join(', ') + (giros.length > 3 ? '… (' + giros.length + ')' : ''));
  }
  const sk = datos.sky;
  if (sk.months.length !== 12) errores.push('El horario del cielo no tiene 12 meses');
  sk.months.forEach((m, i) => {
    const a = minutos(m.sunrise), b = minutos(m.sunset);
    if (isNaN(a) || isNaN(b)) errores.push('Hora no válida en el mes ' + (i + 1) + ' (se espera HH:MM)');
    else if (a + sk.dawn.after >= b - sk.dusk.before) errores.push('Mes ' + (i + 1) + ': el amanecer y el atardecer se pisan');
  });
  return { errores, avisos };
}

module.exports = {
  dueno: 'habitaciones',
  prefijos: PREFIJOS,
  construir() {
    const palettes = { 'sala.fx': {}, cartel: {} }, rooms = {};
    for (const k in PAL_FX) palettes['sala.fx'][k] = U.par(PAL_FX[k]);
    for (const k in PAL_CARTEL) palettes.cartel[k] = U.par(PAL_CARTEL[k]);
    for (const id in SALAS) {
      const r = construirSala(id, SALAS[id]);
      Object.assign(palettes, r.palettes);
      rooms[id] = r.room;
    }
    return { palettes, sprites: SPRITES, poses: POSES, rooms, composition: COMPOSICION, sky: CIELO };
  },
  comprobar
};
