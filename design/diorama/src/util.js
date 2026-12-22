'use strict';
/* Dueño: arquitecto.
 *
 * Utilidades comunes del generador del diorama: colores y pares claro/oscuro,
 * contraste WCAG, horneado de máscaras (contorno y sombreado), rejillas de
 * dibujo para las habitaciones, paleta automática, recortes y diferencias, y el
 * constructor de poses.
 *
 * Este archivo queda fijo: los dueños lo usan pero no lo
 * cambian. Si alguien necesita otra utilidad, la define en su propio módulo.
 */

/* ───────────── colores ───────────── */

const HEX = /^#[0-9A-F]{6}$/;

// Normaliza un color «#rrggbb» (mayúsculas). Lanza si no es válido o lleva alfa.
function color(v) {
  if (typeof v !== 'string') throw new Error('Color no válido: ' + JSON.stringify(v));
  const c = v.toUpperCase();
  if (!HEX.test(c)) throw new Error('Color no válido (se espera #RRGGBB, sin alfa): ' + v);
  return c;
}

// Par de color del contrato: '#X' | ['#X'] | ['#X', '#Y'] → ['#X'] o ['#X', '#Y'].
// Índice 0 = tema claro (o barra clara); índice 1 = tema oscuro. Si los dos son
// iguales, queda uno solo.
function par(v) {
  const a = Array.isArray(v) ? v : [v];
  if (a.length < 1 || a.length > 2) throw new Error('Par de color con ' + a.length + ' entradas: ' + JSON.stringify(v));
  const p = a.map(color);
  return p.length === 2 && p[0] === p[1] ? [p[0]] : p;
}
// El color de un par para un tema ('light' | 'dark').
function deTema(p, tema) { const q = par(p); return tema === 'dark' && q.length > 1 ? q[1] : q[0]; }
// Clave estable de un par (para comparar).
function clavePar(v) { return par(v).join('|'); }

function rgb(h) { const c = color(h); return [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16)); }
function hex(c) {
  return '#' + c.map(v => Math.max(0, Math.min(255, Math.round(v))).toString(16).padStart(2, '0')).join('').toUpperCase();
}
// Mezcla lineal en sRGB: t = 0 → a; t = 1 → b.
function mezcla(a, b, t) { const x = rgb(a), y = rgb(b); return hex(x.map((v, i) => v + (y[i] - v) * t)); }
// Un color con alfa compuesto sobre un fondo opaco (para quitar el alfa de la v1).
function sobre(frente, alfa, fondo) { return mezcla(fondo, frente, alfa); }
// Mezcla aplicada a los dos lados de un par.
function mezclaPar(p, q, t) {
  const a = par(p), b = par(q), n = Math.max(a.length, b.length);
  const out = []; for (let i = 0; i < n; i++) out.push(mezcla(a[Math.min(i, a.length - 1)], b[Math.min(i, b.length - 1)], t));
  return par(out);
}

// Luminancia relativa y contraste, según WCAG 2.x.
function luminancia(h) {
  const [r, g, b] = rgb(h).map(v => { v /= 255; return v <= 0.04045 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}
function contraste(a, b) {
  const la = luminancia(a), lb = luminancia(b);
  return (Math.max(la, lb) + 0.05) / (Math.min(la, lb) + 0.05);
}

/* ───────────── filas y máscaras ───────────── */

// Comprueba que unas filas formen un rectángulo; devuelve [ancho, alto].
function rectangular(filas, nombre) {
  if (!Array.isArray(filas) || !filas.length) throw new Error('Sin filas: ' + nombre);
  const w = filas[0].length;
  filas.forEach((r, j) => {
    if (typeof r !== 'string') throw new Error('Fila no es texto en ' + nombre);
    if (r.length !== w) throw new Error('Filas irregulares en ' + nombre + ' (fila ' + j + ': ' + r.length + ' en vez de ' + w + ')');
  });
  return [w, filas.length];
}

// Hornea una máscara: 1 px de margen, contorno 'o' (4 vecinos) y sombreado.
// '#' → 'h' (luz arriba), 's' (sombra abajo o a la derecha) o 'c' (cuerpo).
// sombreado: 'full' (luz y sombra), 'top' (solo luz) o 'none' (todo 'c').
// Los demás caracteres de la máscara se respetan (ojos 'e', etc.).
function hornear(mascara, sombreado) {
  const modo = sombreado || 'full';
  rectangular(mascara, 'máscara');
  const H = mascara.length + 2, W = mascara[0].length + 2, g = [];
  for (let y = 0; y < H; y++) { g.push([]); for (let x = 0; x < W; x++) { const m = mascara[y - 1]; g[y].push((m && m.charAt(x - 1)) || '.'); } }
  const lleno = (x, y) => y >= 0 && y < H && x >= 0 && x < W && g[y][x] !== '.' && g[y][x] !== 'o';
  const out = [];
  for (let y = 0; y < H; y++) {
    let s = '';
    for (let x = 0; x < W; x++) {
      let ch = g[y][x];
      if (ch === '.') ch = (lleno(x - 1, y) || lleno(x + 1, y) || lleno(x, y - 1) || lleno(x, y + 1)) ? 'o' : '.';
      else if (ch === '#') {
        if (modo === 'none') ch = 'c';
        else if (!lleno(x, y - 1)) ch = 'h';
        else if (modo === 'top') ch = 'c';
        else if (!lleno(x, y + 1) || !lleno(x + 1, y)) ch = 's';
        else ch = 'c';
      }
      s += ch;
    }
    out.push(s);
  }
  return out;
}

// Espejo horizontal de unas filas.
function espejo(filas) { return filas.map(r => r.split('').reverse().join('')); }
// Ampliación entera por vecino más próximo.
function escalar(filas, k) {
  const out = [];
  filas.forEach(r => { const s = r.split('').map(c => c.repeat(k)).join(''); for (let i = 0; i < k; i++) out.push(s); });
  return out;
}
// Cambia caracteres según un mapa {viejo: nuevo}.
function recolorear(filas, mapa) { return filas.map(r => r.replace(/./g, c => (c in mapa ? mapa[c] : c))); }
// Índice de la última fila con algún píxel opaco.
function ultimaFila(filas) { let j = filas.length - 1; while (j >= 0 && !/[^.]/.test(filas[j])) j--; return j; }
// Caja de los píxeles opacos: {x0, y0, x1, y1} (inclusiva) o null.
function cajaOpaca(filas) {
  let x0 = Infinity, y0 = Infinity, x1 = -1, y1 = -1;
  filas.forEach((r, j) => { for (let i = 0; i < r.length; i++) if (r.charAt(i) !== '.') { x0 = Math.min(x0, i); x1 = Math.max(x1, i); y0 = Math.min(y0, j); y1 = Math.max(y1, j); } });
  return x1 < 0 ? null : { x0, y0, x1, y1 };
}

/* ───────────── rejillas de dibujo (habitaciones) ───────────── */

function rejilla(w, h, relleno) { const g = []; for (let y = 0; y < h; y++) g.push(Array(w).fill(relleno || '.')); return g; }
function copia(g) { return g.map(r => r.slice()); }
function filasDe(g) { return g.map(r => r.join('')); }
function poner(g, x, y, k) { if (y >= 0 && y < g.length && x >= 0 && x < g[0].length) g[y][x] = k; }
function rect(g, x, y, w, h, k) { for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) poner(g, x + i, y + j, k); }
// Caja con borde de 1 px (borde: carácter, por defecto 'K') y relleno k.
function caja(g, x, y, w, h, k, borde) { rect(g, x, y, w, h, borde || 'K'); rect(g, x + 1, y + 1, w - 2, h - 2, k); }
// Estampa unas filas: cada carácter pasa por traducir(c) (por ejemplo, la paleta
// automática de la habitación); '.' no pinta.
function estampar(g, filas, x, y, traducir) {
  filas.forEach((r, j) => r.split('').forEach((c, i) => { if (c !== '.') poner(g, x + i, y + j, traducir ? traducir(c) : c); }));
}
// Luz: cambia los caracteres de las casillas donde prueba(x, y) da un nivel
// 1, 2… por mapa[carácter][nivel - 1] (que ya es un carácter de paleta).
function tenir(g, prueba, mapa) {
  for (let y = 0; y < g.length; y++) for (let x = 0; x < g[0].length; x++) {
    const nv = prueba(x, y); if (!nv) continue;
    const m = mapa[g[y][x]]; if (!m || m[nv - 1] === undefined) continue;
    g[y][x] = m[nv - 1];
  }
}
// Halo elíptico en dos niveles (interior 1, exterior 2), como en la v1.
function halo(cx, cy, rx, ry) {
  return (x, y) => { const d = Math.pow((x - cx) / rx, 2) + Math.pow((y - cy) / ry, 2); return d < 0.45 ? 1 : d < 1 ? 2 : 0; };
}
// Recorte a los píxeles no transparentes: {x, y, rows} o null.
function recorte(g) {
  let x0 = Infinity, y0 = Infinity, x1 = -1, y1 = -1;
  g.forEach((r, y) => r.forEach((c, x) => { if (c !== '.') { x0 = Math.min(x0, x); y0 = Math.min(y0, y); x1 = Math.max(x1, x); y1 = Math.max(y1, y); } }));
  if (x1 < 0) return null;
  const rows = []; for (let y = y0; y <= y1; y++) rows.push(g[y].slice(x0, x1 + 1).join(''));
  return { x: x0, y: y0, rows };
}
// Parche con lo que cambia de base a otra: {x, y, rows} con '.' donde no
// cambia, o null si son iguales. Un parche no puede borrar (pasar a '.').
function diferencia(base, otra, nombre) {
  let x0 = Infinity, y0 = Infinity, x1 = -1, y1 = -1;
  for (let y = 0; y < base.length; y++) for (let x = 0; x < base[0].length; x++) if (base[y][x] !== otra[y][x]) {
    if (otra[y][x] === '.') throw new Error('Un parche no puede borrar (' + (nombre || '?') + ' ' + x + ',' + y + ')');
    x0 = Math.min(x0, x); y0 = Math.min(y0, y); x1 = Math.max(x1, x); y1 = Math.max(y1, y);
  }
  if (x1 < 0) return null;
  const rows = [];
  for (let y = y0; y <= y1; y++) { let s = ''; for (let x = x0; x <= x1; x++) s += base[y][x] !== otra[y][x] ? otra[y][x] : '.'; rows.push(s); }
  return { x: x0, y: y0, rows };
}
// Rectángulo completo de una rejilla (sin transparencias si la rejilla no las tiene).
function trozo(g, x, y, w, h) {
  const rows = []; for (let j = 0; j < h; j++) rows.push(g[y + j].slice(x, x + w).join(''));
  return { x, y, rows };
}

/* ───────────── paleta automática ───────────── */

// Asigna un carácter a cada color (o par claro/oscuro) según se va pidiendo.
// fija: {carácter: color o par} reservados de antemano.
const POOL = 'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789';
class PaletaAuto {
  constructor(fija) {
    this.pal = {};
    for (const k in (fija || {})) this.pal[k] = par(fija[k]);
  }
  // Carácter para un color o par; lo crea si hace falta.
  ch(v) {
    const p = par(v), key = p.join('|');
    for (const k in this.pal) if (this.pal[k].join('|') === key) return k;
    for (const c of POOL) if (!(c in this.pal)) { this.pal[c] = p; return c; }
    throw new Error('Paleta automática llena (62 colores)');
  }
  // Traductor para estampar(): carácter de una paleta local → carácter propio.
  traductor(local) { const self = this; return c => { if (!(c in local)) throw new Error('Carácter sin color: ' + c); return self.ch(local[c]); }; }
  // Paleta exportable con solo los caracteres usados (orden de carácter).
  exportar(usados) {
    const out = {};
    Object.keys(this.pal).sort(cmp).forEach(k => { if (!usados || usados.has(k)) out[k] = this.pal[k]; });
    return out;
  }
}
// Caracteres usados en unas filas (o en varias listas de filas).
function usados(...listas) {
  const s = new Set();
  listas.forEach(filas => (filas || []).forEach(r => { for (const c of r) if (c !== '.') s.add(c); }));
  return s;
}

/* ───────────── poses ───────────── */

// Construye una pose recorriendo sus fotogramas. Los fotogramas iguales se
// guardan una vez y seq los repite.
//   op: {fps, n (fotogramas de la secuencia), still (índice en seq), box: [w, h],
//        origin: [x, y] (punto de la caja que cae en el hueco), once, then}
//   fn(f, poner): poner(sprite, x, y) coloca el ANCLA del sprite en (x, y).
function pose(op, fn) {
  const frames = [], vistos = {}, seq = [];
  for (let f = 0; f < op.n; f++) {
    const P = [];
    fn(f, (sprite, x, y) => {
      if (typeof sprite !== 'string') throw new Error('Sprite sin nombre en una pose');
      if (!Number.isInteger(x) || !Number.isInteger(y)) throw new Error('Coordenadas no enteras para ' + sprite + ': ' + x + ',' + y);
      P.push({ sprite, x, y });
    });
    const j = JSON.stringify(P);
    if (!(j in vistos)) { vistos[j] = frames.length; frames.push(P); }
    seq.push(vistos[j]);
  }
  const out = { fps: op.fps, seq, still: op.still || 0, once: !!op.once };
  if (op.once) out.then = op.then;
  out.box = op.box.slice();
  out.origin = (op.origin || [0, 0]).slice();
  out.frames = frames;
  return out;
}
// Desplaza todas las colocaciones de una pose (para reutilizarla en otra caja).
function desplazarPose(p, dx, dy, box) {
  const q = JSON.parse(JSON.stringify(p));
  q.frames.forEach(fr => fr.forEach(c => { c.x += dx; c.y += dy; }));
  q.origin = [q.origin[0] + dx, q.origin[1] + dy];
  if (box) q.box = box.slice();
  return q;
}

/* ───────────── varios ───────────── */

// Comparación de textos por unidad de código (estable, sin configuración regional).
function cmp(a, b) { return a < b ? -1 : a > b ? 1 : 0; }
// Copia profunda de datos JSON.
function clonar(v) { return JSON.parse(JSON.stringify(v)); }

module.exports = {
  HEX, color, par, deTema, clavePar, rgb, hex, mezcla, sobre, mezclaPar, luminancia, contraste,
  rectangular, hornear, espejo, escalar, recolorear, ultimaFila, cajaOpaca,
  rejilla, copia, filasDe, poner, rect, caja, estampar, tenir, halo, recorte, diferencia, trozo,
  POOL, PaletaAuto, usados,
  pose, desplazarPose,
  cmp, clonar
};
