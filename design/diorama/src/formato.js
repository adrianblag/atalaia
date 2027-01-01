'use strict';
/* Dueño: arquitecto.
 *
 * Esquema del contrato (diorama.json v3), ensamblado de los módulos y escritor
 * del JSON con diffs legibles:
 *   - una fila de sprite por línea («rows»), un fotograma por línea («frames»);
 *   - arrays de números siempre en una línea;
 *   - objetos y arrays cortos en una línea si caben en 100 columnas;
 *   - claves de diccionario en orden alfabético (por unidad de código) y campos
 *     de registro en el orden del esquema.
 * Misma entrada, mismos bytes: sin fechas ni azar.
 */
const U = require('./util');

const VERSION = 3;
const ANCHO = 100;

/* ───────────── esquema ─────────────
 * Rutas normalizadas: «.*» = clave de diccionario, «[]» = elemento de array.
 * Un campo con «?» es opcional; el resto es obligatorio. */
const PATCH = ['z?', 'when?', 'x', 'y', 'rows'];
const LAYER = ['z', 'when?', 'pose', 'x', 'y'];
const WHEN = ['theme?', 'sky?', 'state?'];
// Un trozo de dibujo de una mascota: sin plano ni condiciones (en sus filas, el espacio deja lo que había).
const TROZO = ['x', 'y', 'rows'];
const DICCIONARIOS = new Set([
  'palettes', 'palettes.*', 'sprites', 'poses', 'occupants', 'occupants.*.states', 'rooms',
  'rooms.*.windows[].skies', 'rooms.*.slots[].lights', 'rooms.*.slots[].lights.*.lit',
  'composition.lightBySlotState', 'tray.icons', 'tray.icons.*', 'tray.icons.*.*', 'tray.barColors',
  'glyphs', 'tokens.colors', 'tokens.fonts', 'tokens.sizes', 'tokens.pixels', 'tokens.motion',
  'seasons', 'seasons.*.hats', 'mascots.figures', 'mascots.figures.*.drawn', 'mascots.figures.*.sizes',
  'mascots.builder.inks', 'mascots.builder.ramps', 'mascots.builder.colors', 'mascots.builder.colors.*', 'mascots.builder.colorOrder', 'mascots.builder.slots',
  'mascots.builder.slots.*.options', 'mascots.builder.slots.*.options.*.sleeves', 'mascots.builder.presets'
]);
const REGISTROS = {
  '': ['version', 'pixel', 'palettes', 'sprites', 'poses', 'occupants', 'rooms', 'composition', 'sky', 'tray', 'seasons', 'mascots', 'glyphs', 'tokens'],
  'pixel': ['base', 'rounding', 'table'],
  'pixel.table[]': ['scale', 'p'],
  'sprites.*': ['palette', 'anchor', 'rows'],
  'poses.*': ['fps', 'seq', 'still', 'once', 'then?', 'box', 'origin', 'frames'],
  'poses.*.frames[][]': ['sprite', 'x', 'y'],
  'occupants.*': ['palette', 'states'],
  'occupants.*.states.*[]': LAYER,
  'rooms.*': ['occupant', 'size', 'palette', 'closedPalette', 'back', 'windows', 'patches', 'slots', 'sleeper', 'ambient', 'badge'],
  'rooms.*.back': PATCH,
  'rooms.*.windows[]': ['x', 'y', 'w', 'h', 'skies'],
  'rooms.*.windows[].skies.*': PATCH,
  'rooms.*.patches[]': PATCH,
  'rooms.*.slots[]': ['x', 'y', 'litFromY', 'lights'],
  'rooms.*.slots[].lights.*': ['lit', 'patches'],
  'rooms.*.slots[].lights.*.patches[]': PATCH,
  'rooms.*.sleeper': ['x', 'y', 'layers'],
  'rooms.*.sleeper.layers[]': LAYER,
  'rooms.*.ambient[]': LAYER,
  'rooms.*.badge': ['x', 'y'],
  'composition': ['roomStates', 'slotStates', 'priority', 'maxVisible', 'lights', 'lightBySlotState', 'lightEmptySlot', 'lightClosed', 'lightAsleep', 'lightAtLimit', 'badge'],
  'composition.badge': ['board', 'plus', 'digits', 'plusAt', 'digitAt', 'max'],
  'sky': ['names', 'dawn', 'dusk', 'months'],
  'sky.dawn': ['before', 'after'],
  'sky.dusk': ['before', 'after'],
  'sky.months[]': ['sunrise', 'sunset'],
  'tray': ['drawn', 'bars', 'barColors', 'states', 'optionalStates', 'icons', 'derived'],
  'tray.derived[]': ['size', 'from', 'scale', 'pad'],
  'seasons.*': ['hats'],
  'seasons.*.hats.*': ['sprite', 'x', 'y'],
  'mascots': ['default', 'order', 'hat', 'figures', 'builder'],
  'mascots.figures.*.drawn.*': ['drop', 'rows'],
  'mascots.builder': ['inks', 'ramps', 'colors', 'colorOrder', 'layers', 'slots', 'body', 'presets'],
  'mascots.builder.slots.*': ['order', 'options'],
  'mascots.builder.presets.*': ['skin', 'hair', 'hairColor', 'face', 'beard', 'glasses', 'hat', 'hatColor', 'top', 'topColor', 'bottom', 'bottomColor', 'extra', 'extraColor'],
  'glyphs.*': ['mono', 'palette?', 'box', 'rows'],
  'tokens': ['colors', 'fonts', 'sizes', 'pixels', 'motion', 'contrast'],
  'tokens.fonts.*': ['family', 'fallback', 'size', 'weight', 'lineHeight', 'tabular'],
  'tokens.motion.*': ['ms', 'steps', 'repeat'],
  'tokens.contrast[]': ['fg', 'bg', 'min', 'kind']
};
// Toda capa y todo parche admite «when» con la misma forma (en el fondo y en los cielos,
// validar.js lo prohíbe con un mensaje propio).
Object.keys(REGISTROS).forEach(r => { if (REGISTROS[r] === PATCH || REGISTROS[r] === LAYER) REGISTROS[r + '.when'] = WHEN; });
// Las mascotas: una figura entera, su miniatura, sus tallas de la bandeja y las piezas del creador.
const PIEZA = ['body?', 'behind?', 'crown?', 'front?'];
function dibujo(ruta, extra) {   // lo que tienen en común una figura y sus dibujos pequeños
  REGISTROS[ruta] = ['rows', 'behind?', 'over?', 'front?', 'eyes', 'hats', 'off?'].concat(extra);
  ['behind', 'over', 'front', 'icon', 'eyes.closed', 'eyes.tired', 'eyes.happy', 'arms.half', 'arms.up', 'hats.*', 'moves.*'].forEach(k => { REGISTROS[ruta + '.' + k + '[]'] = TROZO; });
  REGISTROS[ruta + '.eyes'] = ['closed', 'tired', 'happy']; REGISTROS[ruta + '.arms'] = ['half', 'up'];
  ['hats', 'off', 'moves'].forEach(k => DICCIONARIOS.add(ruta + '.' + k));
}
['mascots.figures.*', 'mascots.builder.body'].forEach(r => {
  dibujo(r, ['palette?', 'waist', 'spyglass', 'arms', 'drawn?', 'icon?', 'mini', 'sizes?']); dibujo(r + '.mini', ['moves?']); dibujo(r + '.sizes.*', ['moves?']);
});
REGISTROS['mascots.builder.slots.*.options.*'] = PIEZA.concat('shows?', 'sleeves?', 'mini'); REGISTROS['mascots.builder.slots.*.options.*.mini'] = PIEZA;
['', 'mini.'].forEach(m => ['body', 'behind', 'crown', 'front'].forEach(k => { REGISTROS['mascots.builder.slots.*.options.*.' + m + k + '[]'] = TROZO; }));
// Números que pueden llevar decimales; los demás tienen que ser enteros.
const DECIMALES = new Set(['pixel.table[].scale', 'tokens.fonts.*.size', 'tokens.fonts.*.lineHeight', 'tokens.sizes.*', 'tokens.contrast[].min']);

function campos(ruta) { const r = REGISTROS[ruta]; return r ? r.map(c => c.replace('?', '')) : null; }
function obligatorios(ruta) { const r = REGISTROS[ruta]; return r ? r.filter(c => !c.endsWith('?')) : []; }
function hijo(ruta, k) { return DICCIONARIOS.has(ruta) ? ruta + '.*' : (ruta ? ruta + '.' + k : k); }
function claves(obj, ruta) {
  const ks = Object.keys(obj);
  if (DICCIONARIOS.has(ruta)) return ks.sort(U.cmp);
  const orden = campos(ruta);
  if (!orden) return ks.sort(U.cmp);
  return orden.filter(k => k in obj).concat(ks.filter(k => orden.indexOf(k) < 0).sort(U.cmp));
}

/* ───────────── regla del pixel ───────────── */
// P = redondear(2 × escala), con los medios hacia arriba (MidpointRounding.AwayFromZero).
function pixelP(escala) { return Math.floor(2 * escala + 0.5); }
const PIXEL = { base: 2, rounding: 'awayFromZero', table: [1, 1.25, 1.5, 1.75, 2, 2.25, 2.5, 3].map(s => ({ scale: s, p: pixelP(s) })) };

/* ───────────── ensamblado ───────────── */
const COMPARTIDAS = ['palettes', 'sprites', 'poses'];
const EXCLUSIVAS = ['occupants', 'rooms', 'composition', 'sky', 'tray', 'seasons', 'mascots', 'glyphs', 'tokens'];
// partes: [{dueno, prefijos, salida}] → {datos, errores}
function ensamblar(partes) {
  const errores = [], datos = { version: VERSION, pixel: PIXEL };
  COMPARTIDAS.forEach(s => { datos[s] = {}; });
  const deQuien = {};
  partes.forEach(({ dueno, prefijos, salida }) => {
    for (const s in salida) {
      if (COMPARTIDAS.indexOf(s) >= 0) {
        for (const id in salida[s]) {
          if (!prefijos.some(p => id === p || id.startsWith(p + '.'))) errores.push(dueno + ': «' + id + '» (' + s + ') no empieza por sus prefijos (' + prefijos.join(', ') + ')');
          if (id in datos[s]) errores.push(dueno + ': «' + id + '» (' + s + ') ya lo define ' + deQuien[s + ':' + id]);
          datos[s][id] = salida[s][id]; deQuien[s + ':' + id] = dueno;
        }
      } else if (EXCLUSIVAS.indexOf(s) >= 0) {
        if (s in datos) errores.push(dueno + ': la sección «' + s + '» ya la da ' + deQuien[s]);
        datos[s] = salida[s]; deQuien[s] = dueno;
      } else errores.push(dueno + ': sección desconocida «' + s + '»');
    }
  });
  EXCLUSIVAS.forEach(s => { if (!(s in datos)) errores.push('Falta la sección «' + s + '» (nadie la genera)'); });
  // Orden de la raíz y copia limpia (solo datos JSON).
  const out = {};
  campos('').forEach(k => { if (k in datos) out[k] = U.clonar(datos[k]); });
  return { datos: out, errores, deQuien };
}

/* ───────────── escritor ───────────── */
function enLinea(v, ruta) {
  if (v === null || typeof v !== 'object') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(x => enLinea(x, ruta + '[]')).join(', ') + ']';
  return '{' + claves(v, ruta).map(k => JSON.stringify(k) + ': ' + enLinea(v[k], hijo(ruta, k))).join(', ') + '}';
}
function conFilas(v) {
  if (v === null || typeof v !== 'object') return false;
  if (Array.isArray(v)) return v.some(conFilas);
  return Object.keys(v).some(k => k === 'rows' || k === 'frames' || conFilas(v[k]));
}
function bloque(v, ruta, ind, clave, prefijo) {
  if (v === null || typeof v !== 'object') return JSON.stringify(v);
  const L = enLinea(v, ruta), cabe = ind.length + prefijo + L.length <= ANCHO && !conFilas(v);
  const sub = ind + '  ';
  if (Array.isArray(v)) {
    if (v.every(x => typeof x === 'number')) return L;                     // números: siempre compactos
    if (clave === 'frames') return '[\n' + v.map(f => sub + enLinea(f, ruta + '[]')).join(',\n') + '\n' + ind + ']';
    if (clave === 'rows') return v.length < 2 ? L : '[\n' + v.map(r => sub + JSON.stringify(r)).join(',\n') + '\n' + ind + ']';
    if (cabe || !v.length) return L;
    return '[\n' + v.map(x => sub + bloque(x, ruta + '[]', sub, null, 0)).join(',\n') + '\n' + ind + ']';
  }
  const ks = claves(v, ruta);
  if (cabe || !ks.length) return L;
  return '{\n' + ks.map(k => {
    const pre = JSON.stringify(k) + ': ';
    return sub + pre + bloque(v[k], hijo(ruta, k), sub, k, pre.length);
  }).join(',\n') + '\n' + ind + '}';
}
function escribir(datos) { return bloque(datos, '', '', null, 0) + '\n'; }

module.exports = {
  VERSION, PIXEL, pixelP, DICCIONARIOS, REGISTROS, DECIMALES, PATCH, LAYER, WHEN,
  campos, obligatorios, hijo, claves, ensamblar, escribir, COMPARTIDAS, EXCLUSIVAS
};
