'use strict';
/* Lo mínimo para dibujar mascotas a mano y verlas: rejillas de caracteres, contorno y PNG. Sin dependencias. */
const fs = require('fs'), zlib = require('zlib');

const rejilla = filas => filas.map(r => r.split(''));
const filas = g => g.map(r => r.join(''));
function rectangulo(f, nombre) {
  const w = f[0].length;
  f.forEach((r, j) => { if (r.length !== w) throw new Error(nombre + ': la fila ' + j + ' mide ' + r.length + ' y no ' + w); });
  return [w, f.length];
}
// Escribe trozos de fila sobre un dibujo: [x, y, 'texto']. «.» borra; « » deja lo que había.
function retocar(f, cambios, nombre) {
  const g = rejilla(f);
  (cambios || []).forEach(([x, y, t]) => [...t].forEach((c, i) => {
    if (c === ' ') return;
    if (!g[y] || g[y][x + i] === undefined) throw new Error('Retoque fuera de ' + nombre + ': ' + [x, y, t].join(','));
    g[y][x + i] = c;
  }));
  return filas(g);
}
// Un píxel de margen y contorno «o» a cuatro vecinos.
function contornear(f) {
  const H = f.length + 2, W = f[0].length + 2, en = (x, y) => (f[y - 1] && f[y - 1][x - 1]) || '.', lleno = (x, y) => en(x, y) !== '.';
  const s = [];
  for (let y = 0; y < H; y++) { let r = ''; for (let x = 0; x < W; x++) r += lleno(x, y) ? en(x, y) : lleno(x - 1, y) || lleno(x + 1, y) || lleno(x, y - 1) || lleno(x, y + 1) ? 'o' : '.'; s.push(r); }
  return s;
}
const hex = c => [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16));
class Hoja {
  constructor(w, h, fondo) { this.w = w; this.h = h; this.p = new Uint8Array(w * h * 4); if (fondo) this.caja(0, 0, w, h, fondo); }
  caja(x, y, w, h, c) { const v = [...hex(c), 255]; for (let j = Math.max(0, y); j < Math.min(this.h, y + h); j++) for (let i = Math.max(0, x); i < Math.min(this.w, x + w); i++) this.p.set(v, (j * this.w + i) * 4); return this; }
  sprite(f, pal, x, y, k = 1) { f.forEach((r, j) => [...r].forEach((c, i) => { if (c === '.') return; if (!pal[c]) throw new Error('Sin color: ' + c); this.caja(x + i * k, y + j * k, k, k, pal[c]); })); return this; }
  guardar(ruta) { fs.writeFileSync(ruta, png(this.p, this.w, this.h)); return ruta; }
}
function png(p, w, h) {
  const trozo = (t, d) => { const b = Buffer.alloc(12 + d.length); b.writeUInt32BE(d.length, 0); b.write(t, 4, 'latin1'); d.copy(b, 8); b.writeUInt32BE(zlib.crc32(b.subarray(4, 8 + d.length)), 8 + d.length); return b; };
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr.set([8, 6, 0, 0, 0], 8);
  const f = Buffer.alloc((w * 4 + 1) * h); for (let y = 0; y < h; y++) f.set(p.subarray(y * w * 4, (y + 1) * w * 4), y * (w * 4 + 1) + 1);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), trozo('IHDR', ihdr), trozo('IDAT', zlib.deflateSync(f, { level: 6 })), trozo('IEND', Buffer.alloc(0))]);
}
module.exports = { rejilla, filas, rectangulo, retocar, contornear, Hoja, png, hex };
