'use strict';
/* Los iconos de cada mascota: el de la bandeja (16 px, en barra clara y oscura) y el de la app (en su atalaya, de noche). Lienzos de color, sin suavizar. */
const D = require('./dibujo.js'), P = require('./poses.js');
class Lienzo {
  constructor(n, h = n) { this.w = n; this.h = h; this.g = Array.from({ length: h }, () => Array(n).fill(null)); }
  p(x, y, c) { if (this.g[y] && x >= 0 && x < this.w) this.g[y][x] = c; return this; }
  r(x, y, w, h, c) { for (let j = y; j < y + h; j++) for (let i = x; i < x + w; i++) this.p(i, j, c); return this; }
  filas(f, pal, x, y) { f.forEach((r, j) => [...r].forEach((k, i) => { if (k !== '.') this.p(x + i, y + j, pal[k]); })); return this; }
  png(k = 1) { const S = new D.Hoja(this.w * k, this.h * k); this.g.forEach((r, y) => r.forEach((c, x) => { if (c) S.caja(x * k, y * k, k, k, c); })); return D.png(S.p, S.w, S.h); }
}
// Colores y dibujos de los avisos, los de design/diorama/src/bandeja.js
const AV = { K: '#2E1C12', k: '#2E1C12', a: '#F6C24A', A: '#FFE7A3', X: '#5A140E', r: '#E5483A', R: '#FF8F7E', W: '#FFFFFF' };
const INSIGNIA = ['..KKK..', '.KAaaK.', 'KAakaaK', 'KaakaaK', 'KaaaaaK', 'KaakaaK', '.KaaaK.', '..KKK..'], PAUSA = ['..XXXX..', '.XrrrrX.', 'XrWrrWrX', 'XrWrrWrX', 'XrWrrWrX', 'XrWrrWrX', '.XrrrrX.', '..XXXX..'];
const pelado = f => f.slice(1, -1).map(r => r.slice(1, -1));   // sin el contorno, que en barra oscura no se ve
// Los ojos de cada icono pequeño: cerrados (reposo) y cansados (límite)
const OJOS = {
  moucho: { cerrados: [[2, 3, 'bbb'], [9, 3, 'bbb'], [2, 4, 'bbb'], [9, 4, 'bbb'], [2, 5, 'eee'], [9, 5, 'eee']], cansados: [[2, 3, 'bbb'], [9, 3, 'bbb'], [2, 4, 'eee'], [9, 4, 'eee'], [2, 5, 'yey'], [9, 5, 'yey']] },
  lince: { cerrados: [[2, 6, 'ccc'], [9, 6, 'ccc'], [2, 7, 'eee'], [9, 7, 'eee']], cansados: [[2, 6, 'ccc'], [9, 6, 'ccc'], [2, 7, 'eee'], [9, 7, 'eee'], [3, 8, 'y'], [10, 8, 'y']] },
  torre: { cerrados: [[3, 5, 'SS'], [8, 5, 'SS'], [3, 6, 'SS'], [8, 6, 'SS'], [3, 7, 'ee'], [8, 7, 'ee']], cansados: [[3, 5, 'SS'], [8, 5, 'SS'], [3, 6, 'ee'], [8, 6, 'ee']] },
  faro: { cerrados: [[4, 5, 'y'], [9, 5, 'y'], [3, 6, 'eee'], [8, 6, 'eee']], cansados: [[4, 5, 'y'], [9, 5, 'y'], [4, 6, 'ee'], [8, 6, 'ee']], apaga: { y: 'N', Y: 'N', q: 'n', p: 'N' } },
  trasno: { cerrados: [[3, 6, 'gg'], [9, 6, 'gg'], [2, 7, 'geeg'], [8, 7, 'geeg']], cansados: [[3, 6, 'gg'], [9, 6, 'gg']] },
  meiga: { cerrados: [[4, 6, 's'], [9, 6, 's'], [3, 7, 'eee'], [8, 7, 'eee']], cansados: [[4, 6, 's'], [9, 6, 's'], [4, 7, 'ee'], [8, 7, 'ee']] },
  anima: { cerrados: [[7, 5, 'n'], [10, 5, 'n'], [6, 6, 'yy'], [10, 6, 'yy']], cansados: [[7, 5, 'n'], [10, 5, 'n']] },
  ollo: { cerrados: [[4, 4, 'tttttt'], [3, 5, 'tttttttt'], [3, 6, 'tttttttt'], [3, 7, 'etttttte'], [3, 8, 'teeeeeet'], [4, 9, 'tttttt']], cansados: [[4, 4, 'tttttt'], [3, 5, 'dddddddd'], [3, 6, 'eeeeeeee']] },
  vagalume: { cerrados: [[4, 5, 'aa'], [8, 5, 'aa'], [4, 6, 'ee'], [8, 6, 'ee']], cansados: [[4, 5, 'dd'], [8, 5, 'dd']], apaga: { y: 'Q', Y: 'q', q: 'Q' } }
};
OJOS.marineiro = { cerrados: [[2, 4, 'bbb'], [9, 4, 'bbb'], [2, 5, 'bbb'], [9, 5, 'bbb'], [2, 6, 'eee'], [9, 6, 'eee']], cansados: [[2, 4, 'bbb'], [9, 4, 'bbb'], [2, 5, 'eee'], [9, 5, 'eee'], [2, 6, 'yey'], [9, 6, 'yey']] };
// Con algo que decir, la mascota se agacha unos píxeles y el aviso cabe encima sin taparle los ojos
function bandeja(id, barra, estado, paso) {
  const c = P.C[id], pal = P.paleta(id), o = OJOS[id], L = new Lienzo(16), claro = barra === 'claro'; if (claro) L.pega = true;
  let f = estado === 'reposo' ? D.retocar(c.mini, o.cerrados, id) : estado === 'limite' ? D.retocar(c.mini, o.cansados, id) : c.mini;
  if (estado === 'reposo' && o.apaga) f = f.map(r => r.replace(/./g, k => o.apaga[k] || k));
  const baja = { reposo: 0, trabajando: 2, espera: 3, limite: 3 }[estado] - (claro ? 0 : 1) * (estado === 'reposo' ? 0 : 1), bota = estado === 'trabajando' && paso % 2 ? 1 : estado === 'espera' && paso === 1 ? -1 : 0;
  const s = claro ? D.contornear(f) : f, y = 16 - s.length + baja + bota; L.filas(s, pal, claro ? 0 : 1, Math.max(0, y));
  if (estado === 'trabajando') { const n = paso >= 4 ? 3 : 1 + (paso >> 1); for (let i = 0; i < n; i++) L.r(3 + i * 4, 0, 2, 2, claro ? '#5A4A6E' : '#E8E4F4'); }
  const aviso = (g, x) => { const h = claro ? g : g.map(r => r); L.filas(h, claro ? AV : Object.assign({}, AV, { K: '#1F1F21', X: '#1F1F21' }), x, 0); };
  if (estado === 'espera') aviso(INSIGNIA, 9); if (estado === 'limite') aviso(PAUSA, 0);
  return L;
}
const NOCHE = ['#141B40', '#1B2552', '#253268', '#344583', '#4A5E9F'], LUNA = { l: '#FFF1BE', m: '#F2D27C' }, ESTRELLA = '#C9D6FF', PIEDRA = { borde: '#23263E', luz: '#B9BED2', cara: '#8D93AC', junta: '#6A7090', sombra: '#545A78' };
function cielo(L, hasta) { for (let y = 0; y < L.h; y++) L.r(0, y, L.w, 1, NOCHE[Math.min(4, Math.floor(y * 5 / hasta))]); }
// La atalaya de herramientas/icono.js: almenas de a píxeles con huecos de h
function atalaya(L, x, y, ancho, alto, a, h, ladrillo) {
  const b = L.h, muro = y + alto; L.r(x - 1, muro - 1, ancho + 2, b, PIEDRA.borde); for (let i = x; i < x + ancho; i += a + h) L.r(i - 1, y - 1, Math.min(a, x + ancho - i) + 2, alto + 2, PIEDRA.borde);
  L.r(x, muro, ancho, b, PIEDRA.cara); for (let i = x; i < x + ancho; i += a + h) { const w = Math.min(a, x + ancho - i); L.r(i, y, w, alto, PIEDRA.cara).r(i, y, w, 1, PIEDRA.luz).r(i + w - 1, y + 1, 1, alto - 1, PIEDRA.sombra); if (i + a < x + ancho) L.r(i + a, muro, h, 1, PIEDRA.luz); }
  for (let j = muro + 2, par = 0; j < b; j += 3, par ^= 1) { L.r(x, j, ancho, 1, PIEDRA.junta); for (let i = x + (par ? ladrillo >> 1 : ladrillo) - 1; i < x + ancho - 1; i += ladrillo) L.r(i, j + 1, 1, 2, PIEDRA.junta); } L.r(x + ancho - 1, muro, 1, b, PIEDRA.sombra);
}
function recortar(L, pasos) { const n = L.w; pasos.forEach((s, j) => { for (const y of [j, n - 1 - j]) for (let i = 0; i < s; i++) { L.g[y][i] = null; L.g[y][n - 1 - i] = null; } }); }
function app(id, n) {
  const pal = P.paleta(id), G = P.todas(id).base, L = new Lienzo(n);
  if (n === 16) { L.filas(D.contornear(P.C[id].mini), pal, 0, 0); atalaya(L, 0, 12, 16, 2, 4, 2, 6); return L; }
  cielo(L, 22); [[3, 9], [5, 4], [28, 13], [29, 7], [2, 16]].forEach(([x, y]) => L.p(x, y, ESTRELLA)); L.r(25, 2, 3, 5, LUNA.l).r(24, 3, 5, 3, LUNA.l).r(27, 5, 2, 1, LUNA.m).r(26, 6, 2, 1, LUNA.m);
  L.filas(G.filas, pal, 16 - G.ancla[0], 25 - G.ancla[1]); atalaya(L, 2, 22, 28, 3, 4, 4, 6); recortar(L, [4, 2, 1, 1]); return L;
}
module.exports = { Lienzo, bandeja, app, OJOS };
if (require.main === module) {
  const ids = Object.keys(P.C), k = 4, S = new D.Hoja(1010, ids.length * 136, '#8A8F9E');
  const pega = (L, x, y, q) => L.g.forEach((r, j) => r.forEach((c, i) => { if (c) S.caja(x + i * q, y + j * q, q, q, c); }));
  ids.forEach((id, j) => { let x = 4; const y = j * 136 + 4; for (const [b, f] of [['claro', '#EEEDEB'], ['oscuro', '#1F1F21']]) { S.caja(x, y, 300, 128, f); [['reposo', 0], ['trabajando', 4], ['espera', 0], ['limite', 0]].forEach(([e, p], i) => { const L = bandeja(id, b, e, p); pega(L, x + 6 + i * 74, y + 6, k); pega(L, x + 20 + i * 74, y + 84, 1); pega(L, x + 40 + i * 74, y + 78, 2); }); x += 306; } pega(app(id, 32), x, y, 4); pega(app(id, 32), x + 134, y, 2); pega(app(id, 32), x + 204, y, 1); pega(app(id, 16), x + 134, y + 70, 3); pega(app(id, 16), x + 204, y + 70, 1); });
  console.log(S.guardar(process.argv[2]));
}
