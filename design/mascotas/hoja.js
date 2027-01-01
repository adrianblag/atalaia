'use strict';
/* Una hoja con todo lo de unas mascotas, para mirarlas de cerca:
 *   node design/mascotas/hoja.js salida.png [poses|iconos] [id,id…] [ampliación]   */
const D = require('./dibujo.js'), T = require('../diorama/src/taller.js'), M = require('../diorama/src/mascotas.js');
const datos = JSON.parse(require('fs').readFileSync(require('path').join(__dirname, '../diorama/diorama.json'), 'utf8')), S = M.construir();
const [, , salida, que = 'poses', cuales = '', amp = '4'] = process.argv, ids = cuales ? cuales.split(',') : S.mascots.order, k = +amp;
Object.assign(datos.palettes, S.palettes); datos.mascots = S.mascots;
const pal = id => T.elegir(datos, id).colors, fig = id => T.elegir(datos, id).figure;
const B = S.mascots.builder, GORRO = Object.fromEntries(Object.entries(S.palettes['mascota.gorro']).map(([c, v]) => [c, v[0]]));
const pega = (H, g, x, y, q) => g.forEach((r, j) => r.forEach((c, i) => { if (c) H.caja(x + i * q, y + j * q, q, q, c); }));
let H;
if (que === 'poses') {
  const L = T.POSES, W = 30 * k, A = 30 * k; H = new D.Hoja(W * (L.length + 2), A * ids.length * 2, '#7FB3DE');
  ids.forEach((id, j) => [null, 'navidad'].forEach((ep, e) => {
    const y = (j * 2 + e) * A, F = fig(id); if (e) H.caja(0, y, H.w, A, '#25305F');
    L.forEach((n, i) => { const s = T.pose(F, n, ep); H.sprite(s.rows, pal(id), i * W + 15 * k - s.anchor[0] * k, y + A - 2 * k - s.anchor[1] * k, k); });
    [false, true].forEach((c, i) => { const s = T.mini(F, c, ep); H.sprite(s.rows, pal(id), (L.length + i) * W + 4 * k, y + A - 2 * k - s.anchor[1] * k, k); });
  }));
} else if (que === 'piezas') {
  // Una fila por apartado (o solo los de la lista), con todas sus piezas; debajo, lo mismo en Navidad
  const quien = Object.assign({}, B.presets.adrian, { hat: 'nada', extra: 'nada', topColor: 'azul', hatColor: 'rojo', extraColor: 'verde' }), filas = (cuales ? ids : Object.keys(B.slots)), W = 24 * k, A = 28 * k, n = Math.max(...filas.map(a => B.slots[a].order.length));
  H = new D.Hoja(W * n, filas.length * 3 * A, '#7FB3DE');
  filas.forEach((a, j) => B.slots[a].order.forEach((id, i) => {
    const R = T.armar(B, Object.assign({}, quien, { [a]: id })), c = Object.assign({}, GORRO, R.colors);
    [[() => T.pose(R.figure, 'base', null)], [() => T.pose(R.figure, 'brazoArriba', 'navidad')], [() => T.mini(R.figure, false, null), true]].forEach(([f, m], e) => { const s = f(); H.sprite(s.rows, c, i * W + (m ? 3 * k : 11 * k - s.anchor[0] * k), (j * 3 + e + 1) * A - 2 * k - s.anchor[1] * k, k); });
  }));
} else {
  const N = [16, 20, 24, 28, 32], E = [['reposo', 0], ['trabajando', 4], ['espera', 0], ['espera', 1], ['limite', 0], ['terminado', 0]], W = N.reduce((a, n) => a + n + 3, 0) * k, A = 35 * k;
  H = new D.Hoja(E.length * W, A * ids.length * 4, '#8A8F9E');
  ids.forEach((id, j) => [['claro', null], ['claro', 'navidad'], ['oscuro', null], ['oscuro', 'navidad']].forEach(([b, ep], e) => {
    const y = (j * 4 + e) * A; H.caja(0, y, H.w, A, b === 'claro' ? '#EEEDEB' : '#1F1F21'); let x = k;
    E.forEach(([est, i]) => N.forEach(n => { pega(H, T.icono(datos, fig(id), pal(id), n, b, est, i, ep), x, y + (33 - n) * k, k); x += (n + 3) * k; }));
  }));
}
console.log(H.guardar(salida), H.w + '×' + H.h);
