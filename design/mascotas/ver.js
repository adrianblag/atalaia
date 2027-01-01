'use strict';
// node ver.js salida.png [escala]: cada candidata grande y su icono de 16 px a tamaño real y ampliado, en barra oscura y clara
const D = require('./dibujo.js'), P = require('./poses.js'), C = P.C, k = +process.argv[3] || 7, ids = Object.keys(C), col = 3, W = 46 * k, H = 24 * k;
// En barra oscura el contorno de fuera no se ve: se quita (como hace la app a 16 px)
const S = new D.Hoja(col * W, Math.ceil(ids.length / col) * H, '#7FB3DE');
ids.forEach((id, i) => {
  const c = C[id]; D.rectangulo(c.filas, id); const f = P.todas(id).base.filas, x = (i % col) * W, y = (i / col | 0) * H; if ((i + (i / col | 0)) % 2) S.caja(x, y, W, H, '#25305F');
  S.sprite(f, c.pal, x + k, y + H - (f.length + 1) * k, k);
  D.rectangulo(c.mini, id + ' mini'); const m = D.contornear(c.mini), q = 5, X = x + 24 * k;
  [['#EEEDEB', m], ['#1F1F21', c.mini]].forEach(([fondo, s], j) => { const Y = y + 4 + j * (H >> 1); S.caja(X, Y, W - 24 * k - 4, (H >> 1) - 6, fondo); S.sprite(s, c.pal, X + 6, Y + (H >> 1) - 8 - s.length * q, q); S.sprite(s, c.pal, X + 100, Y + 30, 1); S.sprite(s, c.pal, X + 122, Y + 14, 2); });
});
console.log(S.guardar(process.argv[2]));
