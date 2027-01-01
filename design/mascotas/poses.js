'use strict';
/* De un dibujo base a todas las poses del vigía. Las coordenadas de los retoques son las del dibujo base (pueden salirse de él).
 *   ojos: {cerrados, cansados, felices}   retoques [x, y, 'texto'] · brazos: {medio, arriba} · talle: fila del cuerpo que se quita al encoger
 *   gorro: retoques del gorro de Navidad · apaga: caracteres que cambian al dormir (la luz del faro, la de la luciérnaga) */
const D = require('./dibujo.js'), C = require('./candidatas.js');
const GORRO = { 1: '#D8344A', 2: '#A3203A', 3: '#F4737C', 4: '#FFF8EC', 5: '#D5CDE0' };
const par = (dx, filas) => filas.concat(filas.map(([x, y, t]) => [x + dx, y, t]));      // el mismo retoque en los dos ojos
const bloque = (x, y, filas) => filas.map((t, i) => [x, y + i, t.replace(/\./g, ' ')]);  // un dibujo pequeño encima; aquí «.» no borra
const gorroM = (x, y) => bloque(x, y, ['....33111....', '...3111111...', '..31111112...', '..31111122.4.', '.31111112.444', '.311111112.45', '4444444444445', '5444444444455']);

const R = {
  moucho: { talle: 12, catalejo: [4, -15], ojos: { cerrados: par(8, [[3, 5, 'bbbb'], [3, 6, 'bbbb'], [3, 7, 'ebbe'], [3, 8, 'feef']]), cansados: par(8, [[3, 5, 'bbbb'], [3, 6, 'eeee'], [3, 7, 'yeey']]), felices: par(8, [[3, 5, 'ffff'], [3, 6, 'feef'], [3, 7, 'effe'], [3, 8, 'ffff']]) },
    brazos: { arriba: [[16, 10, 'bbbd'], [16, 11, 'bbd'], [16, 12, 'd.'], [16, 13, 'd.'], [16, 14, '..'], ...bloque(18, 2, ['.lb', 'lbbd', 'lbbd', 'lbbd', 'lbbd', 'lbbd', 'bbd', 'bbd'])], medio: [[16, 10, 'bbbd'], [16, 11, 'bbd'], [16, 12, 'd.'], [16, 13, 'd.'], [16, 14, '..'], ...bloque(18, 6, ['..lbd', '.lbbd', 'lbbd', 'bbd'])] },
    gorro: gorroM(3, -5) },
  lince: { talle: 15, catalejo: [4, -13], ojos: { cerrados: par(7, [[4, 8, 'ccc'], [4, 9, 'ccc'], [4, 10, 'eee']]), cansados: par(7, [[4, 8, 'ccc'], [4, 9, 'eee'], [4, 10, 'yey']]), felices: par(7, [[4, 8, 'ccc'], [4, 9, 'cec'], [4, 10, 'ece']]) },
    brazos: { arriba: bloque(14, 6, ['....cc', '....ccc', '....aad', '....aad', '....aad', '....aad', '...aad', '..aad', 'aaad']), medio: bloque(14, 10, ['.....cc', '....aac', '...aad', '..aad', 'aaad']) },
    gorro: bloque(4, -3, ['...331....', '..31112...', '.3111122..', '.311112.44', '4444444444', '.54444445.']) },
  torre: { talle: 10, catalejo: [4, -13], ojos: { cerrados: par(7, [[4, 6, 'SSS'], [4, 7, 'SSS'], [4, 8, 'eee']]), cansados: par(7, [[4, 6, 'SSS'], [4, 7, 'eee'], [4, 8, 'yee']]), felices: par(7, [[4, 6, 'ccc'], [4, 7, 'cec'], [4, 8, 'ece']]) },
    brazos: { arriba: bloque(16, 1, ['...LL', '..LccS', '..LccS', '...cS', '...cS', '...cS', '..LcS', '.LcS', 'LcS', 'cS']), medio: bloque(16, 6, ['...LLS', '...LcS', '..LcS', 'LccS', 'cS']) },
    gorro: bloque(0, -5, ['......33111.......', '....33111111......', '...3311111112.....', '..331111111122....', '..3111111111.22...', '.31111111112..444.', '.444444444444444 5'.replace(' ', '4'), '444444444444444455', '.5555555555555555.']) },
  faro: { talle: 12, catalejo: [4, -15], apaga: { y: 'N', Y: 'N', q: 'n', p: 'N' }, ojos: { cerrados: par(6, [[5, 6, 'yy'], [5, 7, 'ee']]), cansados: par(6, [[5, 6, 'pp'], [5, 7, 'ee']]), felices: par(6, [[5, 6, 'ee'], [4, 7, 'eyye'.slice(0, 3)]]) },
    brazos: { arriba: bloque(15, 2, ['...ww', '..wwws', '..wwws', '...ws', '...Nn', '...Nn', '..Nn', 'NNn']), medio: bloque(15, 6, ['....ww', '...wwws', '..Nwws', 'NNn']) },
    gorro: bloque(3, -3, ['....33111....', '..331111112..', '.33111111122.', '.3111111112.44', '331111111122445', '31111111111124 '.replace(' ', '.'), '4444444444455', '5555555555555'].map(r => r.slice(0, 15))) },
  trasno: { talle: 15, catalejo: [5, -13], ojos: { cerrados: par(9, [[4, 9, 'ggg'], [4, 10, 'ggg'], [4, 11, 'eee']]), cansados: [[4, 9, 'ggg'], [4, 10, 'eee'], [4, 11, 'wee'], [13, 9, 'ggg'], [13, 10, 'eee'], [13, 11, 'eew']], felices: par(9, [[4, 9, 'geg'], [4, 10, 'ege'], [4, 11, 'ggg']]) },
    brazos: { arriba: bloque(15, 10, ['.....Gg', '....Ggd', '....gg.', '...gd', '..gd', 'ggd']), medio: bloque(15, 12, ['....Ggd', '...ggg', '..gd', 'ggd']) },
    gorro: [[13, -1, '44'], [12, 0, '4444'], [12, 1, ' 4445'], [13, 2, '455'], [4, 6, '444444444445'], [4, 5, '444444444444'], [4, 7, '555555555555']].concat([[14, 0, '445'], [14, 1, '455']]) },
  meiga: { talle: 15, catalejo: [4, -13], ojos: { cerrados: [[5, 10, 'ss'], [11, 10, 'ss'], [4, 11, 'eee'], [11, 11, 'eee']], cansados: [[5, 10, 'SS'], [11, 10, 'SS'], [4, 11, 'eee'], [11, 11, 'eee']], felices: [[5, 10, 'ee'], [11, 10, 'ee'], [4, 11, 'ess'], [11, 11, 'sse']] },
    brazos: { arriba: bloque(15, 8, ['...ss', '...sS', '..Vvx', '..Vvx', '..Vx', '..vx', '.vx', 'vx']), medio: bloque(15, 11, ['....ss', '..VvvS', '.Vvx', 'vvx']) },
    gorro: bloque(0, -1, ['.............44...', '...........34445..', '.........3112455..', '.......331112.....', '......331112......', '.....33111112.....', '....3311111112....', '.4444444444444444.', '444444444444444455']) },
  anima: { talle: 12, catalejo: [4, -13], sinFarol: true, ojos: { cerrados: [[7, 7, 'nn'], [11, 7, 'nn'], [7, 8, 'nn'], [11, 8, 'nn'], [6, 9, 'yyy'], [11, 9, 'yyy']], cansados: [[7, 7, 'nn'], [11, 7, 'nn'], [6, 8, 'nyy'], [11, 8, 'yyn'], [7, 9, 'qq'], [11, 9, 'qq']], felices: [[7, 7, 'yy'], [11, 7, 'yy'], [6, 8, 'ynny'], [10, 8, 'ynny'], [7, 9, 'nn'], [11, 9, 'nn']] },
    brazos: { arriba: bloque(15, 2, ['..BBB', '.BYYyb', '.BYyyb', '.BYyyb', '.Byqqb', '..bbb', '...A', '..Aad', '.Aad', 'aad', 'ad']), medio: bloque(15, 6, ['...BBB', '..BYYyb', '..BYyyb', '..Byqqb', '.Aabbb', 'aaad', 'ad']) },
    gorro: [[10, -2, '44'], [9, -1, '4445'], [9, 0, '4455'], [8, 1, '3311 '], [6, 2, '3311112'], [5, 3, '331111112'], [4, 4, '444444444445'], [4, 5, '555555555555']] },
  ollo: { talle: 13, catalejo: [3, -13], ojos: { cerrados: [[6, 5, 'tttttt'], [5, 6, 'tttttttt'], [4, 7, 'tttttttttt'], [4, 8, 'tttttttttt'], [4, 9, 'tttttttttt'], [4, 10, 'etttttttte'], [4, 11, 'teetttteet'], [5, 12, 'tteeeett'], [6, 13, 'tttttt']], cansados: [[6, 5, 'tttttt'], [5, 6, 'tttttttt'], [4, 7, 'dddddddddd'], [4, 8, 'eeeeeeeeee']], felices: [[6, 5, 'tttttt'], [5, 6, 'tttttttt'], [4, 7, 'ttteeeettt'], [4, 8, 'teetttteet'], [4, 9, 'etttttttte'], [4, 10, 'tttttttttt'], [4, 11, 'tttttttttt'], [5, 12, 'tttttttt'], [6, 13, 'tttttt']] },
    brazos: { arriba: bloque(16, 3, ['...Tt', '..Tttd', '..Tttd', '...td', '...td', '..ttd', '..td', '.td']), medio: bloque(16, 7, ['....Tt', '...Tttd', '..tttd', '.td']) },
    gorro: [[8, 0, '.......'], [8, 1, '.......'], [8, 2, '.......']].concat(bloque(3, -3, ['....33111....', '...3111111...', '..31111112...', '..31111122.4.', '.31111112.444', '.311111112.45', '4444444444445', '.55555555555.'])) },
  vagalume: { talle: 11, catalejo: [4, -13], apaga: { y: 'Q', Y: 'q', q: 'Q' }, ojos: { cerrados: par(7, [[4, 6, 'aaa'], [4, 7, 'aaa'], [4, 8, 'eee'], [4, 9, 'aaa']]), cansados: par(7, [[4, 6, 'ddd'], [4, 7, 'eee'], [4, 8, 'wee']]), felices: par(7, [[4, 6, 'aaa'], [4, 7, 'aea'], [4, 8, 'eae'], [4, 9, 'aaa']]) },
    brazos: { arriba: bloque(14, 5, ['....Aa', '....Aad', '....Aad', '....ad', '....ad', '...ad', '.aad']), medio: bloque(14, 8, ['.....Aa', '....Aad', '...ad', '.aad']) },
    gorro: gorroM(3, -4) }
};

R.marineiro = Object.assign({}, R.moucho);

// Compone una pose: dibujo base + retoques, quitando filas del talle para encoger; recorta y devuelve {filas, ancla} con el ancla en los pies
function componer(id, retoques, encoge, cambia, sinTocado) {
  const c = C[id], M = 8, H = c.filas.length, W = c.filas[0].length, g = Array.from({ length: H + 2 * M }, () => Array(W + 2 * M).fill('.'));
  c.filas.forEach((r, y) => [...r].forEach((k, x) => { g[y + M][x + M] = k; }));
  const pon = (lista, encima) => (lista || []).forEach(([x, y, t]) => [...t].forEach((k, i) => { if (k !== ' ' && (encima || g[y + M][x + M + i] === '.')) g[y + M][x + M + i] = k; }));
  pon(c.detras, false); if (!sinTocado) pon(c.encima, true); pon(retoques, true);
  const pies = H + M;
  for (let i = 0; i < (encoge || 0); i++) { g.splice(R[id].talle + M, 1); g.unshift(Array(W + 2 * M).fill('.')); }
  let f = g.slice(0, pies).map(r => r.join('')); if (cambia) f = f.map(r => r.replace(/./g, k => cambia[k] || k));
  f = D.contornear(f); const usadas = f.map(r => /[^.]/.test(r)), y0 = usadas.indexOf(true), y1 = usadas.lastIndexOf(true); let x0 = 99, x1 = 0; f.forEach(r => { const m = r.search(/[^.]/); if (m >= 0) { x0 = Math.min(x0, m); x1 = Math.max(x1, r.search(/[^.]\.*$/)); } });
  return { filas: f.slice(y0, y1 + 1).map(r => r.slice(x0, x1 + 1)), ancla: [M + 1 + (W >> 1) - x0, y1 + 1 - y0] };
}
function todas(id, navidad) {
  const r = R[id], o = r.ojos, b = r.brazos, G = navidad ? r.gorro : [], farol = r.sinFarol ? [[0, 10, '...'], [0, 11, '...'], [0, 12, '...'], [0, 13, '...'], [0, 14, '...'], [0, 15, '...']] : [];
  const p = (ret, enc, cam) => componer(id, [...ret, ...G], enc, cam, navidad);
  return { base: p([]), parpadeo: p(o.cerrados), respira: p([], 1), brazoMedio: p([...farol, ...b.medio]), brazoArriba: p([...farol, ...b.arriba]), feliz: p(o.felices), mesa0: p(o.cerrados, 2, r.apaga), mesa1: p(o.cerrados, 1, r.apaga), cansado0: p(o.cansados, 1), cansado1: p(o.cansados, 2) };
}
const paleta = id => Object.assign({}, GORRO, C[id].pal);
module.exports = { C, R, GORRO, todas, componer, paleta };
if (require.main === module) {
  // node poses.js salida.png: una fila por candidata; arriba lo normal y, a la derecha, con gorro
  const ids = Object.keys(C), k = 3, W = 30 * k, H = 30 * k, L = ['base', 'parpadeo', 'brazoMedio', 'brazoArriba', 'mesa0', 'cansado0', 'feliz'];
  const S = new D.Hoja(W * (L.length + 4), H * ids.length, '#7FB3DE');
  ids.forEach((id, j) => { const N = todas(id), V = todas(id, true), pal = paleta(id); if (j % 2) S.caja(0, j * H, S.w, H, '#25305F');
    [...L.map(l => N[l]), V.base, V.brazoArriba, V.mesa0, V.cansado0].forEach((s, i) => S.sprite(s.filas, pal, i * W + 15 * k - s.ancla[0] * k, (j + 1) * H - 2 * k - s.ancla[1] * k, k)); });
  console.log(S.guardar(process.argv[2]));
}
