/* La aldea de temporada (boceto A): qué época es y cómo cambia el paisaje. Se carga antes que a-aldea.js y usa sus dibujos (AL).
 *   ?temporada=navidad|invierno|primavera|verano|otono   (sin ella, la de hoy). «verano» es la aldea de siempre: la que queda al desactivarla.
 * Solo cambian la escena y sus adornos: carteles, letra y colores de estado son siempre los mismos. */
'use strict';
const TEMP = (() => {
  const { amb, mezcla, azar, picadillo, quieto } = K, O = '#2A2238', LISTA = ['navidad', 'invierno', 'primavera', 'verano', 'otono'];
  // Navidad, del 8 de diciembre a Reyes; lo demás, por estaciones
  function deFecha(f) { const n = (f.getMonth() + 1) * 100 + f.getDate(); return n >= 1208 || n <= 106 ? 'navidad' : n <= 320 ? 'invierno' : n <= 620 ? 'primavera' : n <= 920 ? 'verano' : 'otono'; }
  const pedida = new URLSearchParams(location.search).get('temporada'); let ep = LISTA.includes(pedida) ? pedida : deFecha(new Date());
  const nieva = () => ep === 'navidad' || ep === 'invierno', es = e => ep === e;

  /* ── colores ── */
  const PASTOS = { nieve: ['#FFFFFF', '#F1F6FC', '#DFE9F4', '#C2D2E6', '#A2B7D2'], primavera: ['#D6EA80', '#A2D662', '#7ABB50', '#549C4A', '#3B7B44'], otono: ['#DCD27C', '#B4B65A', '#8F9F4C', '#6A8342', '#4B6538'] };
  const pasto = base => (nieva() ? PASTOS.nieve : PASTOS[ep] || base);
  // Un verde suelto (junta de losas, mata al pie de un poste) llevado a la época
  const verde = c => (nieva() ? mezcla(c, '#D5E1EF', 0.78) : es('otono') ? mezcla(c, '#A8893F', 0.35) : c);
  const COPA = { nieve: ['#8497B4', '#D5E1EF', '#FFFFFF'], primavera: ['#C96F98', '#EFA5C3', '#FFDCE9'], otono: ['#A8482C', '#D9822F', '#F6C558'] };
  const copa = () => (nieva() ? COPA.nieve : COPA[ep]);
  const pinocha = () => (nieva() ? ['#2C6350', '#4C8A73', '#F4F8FF'] : undefined);
  const FLORES = { nieve: { AZUL: ['#D8425A', '#A62C46', '#FFA3B0'], ROSA: ['#F6E3EA', '#E3A9BC', '#FFFFFF'] }, otono: { AZUL: ['#B87A9E', '#8E5A80', '#E0B4C8'], ROSA: ['#E58B3A', '#B9552C', '#FACB70'] } };   // en invierno, camelias; en otoño, hortensias secas y crisantemos
  const flor = (n, base) => ((nieva() ? FLORES.nieve : FLORES[ep]) || {})[n] || base;
  const NIEVE = ['#FFFFFF', '#E6EEF8', '#C6D5E8'];

  /* ── nieve posada ── */
  // Dibuja algo en un lienzo aparte y le pone nieve en todo lo que mira al cielo; después lo copia en su sitio
  function nevar(L, x, y, pinta, op) {
    if (!nieva()) return pinta(L, x, y); op = op || {}; const w = op.w || 76, h = op.h || 64, ax = w >> 1, ay = h - 8, B = K.lienzo(w, h), r = pinta(B, ax, ay), px = B.px.slice(), A = c => K.int(amb(c, { d: op.d || 0 }));
    for (let i = 0; i < w; i++) for (let j = 1; j < h; j++) if (px[j * w + i] && !px[(j - 1) * w + i]) { const g = picadillo(i >> 1, j, 5) > 0.45 ? 2 : 1; for (let k = 0; k < g && j + k < h; k++) if (px[(j + k) * w + i]) B.px[(j + k) * w + i] = A(NIEVE[k]); }
    L.copiar(B, x - ax, y - ay); return r;
  }
  const manto = (x, s) => 0.5 + 0.34 * (picadillo(x >> 2, 1, s) * 0.6 + picadillo(x >> 1, 2, s) * 0.4);   // hasta dónde llega la nieve de un faldón (0..1)
  // Nieve sobre las tablas de un cartel: una línea irregular por encima del canto
  function sobreTabla(L, x, y, w) { if (!nieva()) return; for (let i = 1; i < w - 1; i++) { const n = picadillo((x + i) >> 2, 3, 8); if (n < 0.12) continue; L.p(x + i, y, amb(NIEVE[1])); if (n > 0.3) L.p(x + i, y - 1, amb(NIEVE[0])); } }
  function almenas(L, x, y, an) { if (!nieva()) return; const a = 6, n = Math.max(2, Math.round((an + 3) / (a + 3))), hu = (an - n * a) / (n - 1); for (let i = 0; i < n; i++) { const X = Math.round(x + i * (a + hu)); L.r(X, y - 6, a, 1, amb(NIEVE[0])).r(X - 1, y - 5, a + 2, 1, amb(NIEVE[0])).r(X, y - 4, a, 1, amb(NIEVE[1])); } }

  /* ── adornos ── */
  const GORRO = ['.....ww', '..rrrww', '.rrrrd.', 'rrrrrd.', 'wwwwwww'];
  function gorro(L, x, y, alto, izq, luz) { if (!es('navidad')) return; const A = c => mezcla(c, amb(c), luz ? 0.2 : 0.4), B = K.lienzo(11, 8); B.filas(GORRO, { w: A('#FFF8EC'), r: A('#D8344A'), d: A('#A3203A') }, 2, 2, { espejo: izq }).contorno(amb(O)); L.copiar(B, x - 5 + (izq ? -1 : 1), y - alto - 6); }
  const BOMBILLAS = [['#F0523D', '#FFC0A8'], ['#FFC83D', '#FFF3BF'], ['#4FC46A', '#CFFFD6'], ['#5B9BFF', '#D6E8FF']];
  // Guirnalda de luces entre dos puntos, prendida cada 14 px; se encienden por turnos, despacio
  function guirnalda(L, x0, x1, yDe, t, s) {
    if (!es('navidad')) return; const k = quieto ? 0 : Math.floor(t / 900), n = Math.max(1, Math.round((x1 - x0) / 14)), tr = (x1 - x0) / n, y = x => { const f = ((x - x0) % tr) / tr; return Math.round(yDe(x) + Math.sin(f * Math.PI) * 2); };
    for (let x = x0; x <= x1; x++) L.p(x, y(x), amb('#2C5A44')); for (let x = x0 + 2, i = 0; x < x1; x += 5, i++) { const c = BOMBILLAS[(i + (s || 0)) % 4], on = (i + k) % 3 !== 0, Y = y(x) + 1; if (on && K.hora() !== 'dia') L.luz(x, Y + 1, 4, 4, c[0], 0.5); L.r(x, Y, 2, 2, on ? c[0] : mezcla(c[0], O, 0.45)); if (on) L.p(x, Y, c[1]); }
  }
  function corona(L, x, y) { if (!es('navidad')) return; const V = ['..vvv..', '.vgvgv.', 'vg...vv', 'vv...gv', 'vg...vv', '.vvrvv.', '..rrr..'], B = K.lienzo(9, 9); B.filas(V, { v: amb('#2F7A4C'), g: amb('#5DB06A'), r: amb('#D8344A') }, 1, 1).contorno(amb(O)); L.copiar(B, x - 4, y - 4); }
  function abeto(L, x, y, h) { nevar(L, x, y, (B, X, Y) => K.pino(B, X, Y, h, { c: ['#2F7A54', '#4BA06E', '#E6EEF8'] }), { h: h + 14, w: h + 10 }); }
  function abetoVivo(L, x, y, h, t) {
    const k = quieto ? 0 : Math.floor(t / 900), an = h * 0.32; for (let i = 0; i < 15; i++) { const f = 0.2 + (i / 15) * 0.62, m = Math.max(1, an * (f - 0.08)), X = Math.round(x + Math.sin(i * 2.4) * m * 0.85), Y = Math.round(y - h + f * h), c = BOMBILLAS[i % 4], on = (i + k) % 3 !== 0; if (on && K.hora() !== 'dia') L.luz(X, Y, 4, 3, c[0], 0.45); L.r(X, Y, 2, 2, on ? c[0] : mezcla(c[0], O, 0.4)); if (on) L.p(X, Y, c[1]); }
    const s = '#FFD95A'; if (K.hora() !== 'dia') L.luz(x, y - h - 1, 9, 8, '#FFD36B', 0.5); L.r(x, y - h - 4, 1, 7, s).r(x - 3, y - h - 1, 7, 1, s).r(x - 1, y - h - 2, 3, 3, s).p(x, y - h - 1, '#FFFBE0').p(x - 2, y - h + 1, s).p(x + 2, y - h + 1, s);
  }
  function muneco(L, x, y) { const A = c => amb(c), B = K.lienzo(20, 26), n = [NIEVE[0], NIEVE[1], NIEVE[2]].map(A); [[10, 19, 6, 5], [10, 11, 4, 4]].forEach(([X, Y, a, b]) => { B.elipse(X, Y, a, b, n[2]); B.elipse(X - 1, Y - 1, a - 1, b - 1, n[1]); B.elipse(X - 1, Y - 1, a - 2, b - 2, n[0]); }); B.r(6, 14, 9, 2, A('#D9694A')).r(12, 15, 2, 5, A('#D9694A')).r(12, 19, 2, 1, A('#A64F35')).p(8, 10, A(O)).p(11, 10, A(O)).r(9, 12, 4, 1, A('#F2944A')).p(9, 18, A(O)).p(9, 21, A(O)).r(6, 7, 9, 1, A('#4A4E70')).r(8, 3, 5, 4, A('#5E6480')).r(8, 6, 5, 1, A('#D9694A')); B.contorno(A(O)); B.r(1, 15, 3, 1, A('#6B4630')).p(1, 14, A('#6B4630')).r(17, 14, 2, 1, A('#6B4630')).p(18, 13, A('#6B4630')); L.copiar(B, x - 10, y - 24); }
  const CALABAZA = ['....v...', '...vv...', '.aababa.', 'aababbab', 'cababbac', '.cacbac.'];
  function calabaza(L, x, y, esp) { const B = K.lienzo(12, 10); B.filas(CALABAZA, { v: amb('#5F7A3A'), a: amb('#EE9136'), b: amb('#D9742A'), c: amb('#A8501F') }, 2, 2, { espejo: esp }).contorno(amb(O)); L.copiar(B, x - 6, y - 9); }

  /* ── lo que cae o vuela: poco y despacio. L ya viene con la máscara puesta (no pasa por delante de casas ni carteles) ── */
  function aire(L, t, w, h) {
    const s = quieto ? 9 : t / 1000, az = azar(71), H = K.hora();
    if (nieva()) { const n = Math.round(w * h / 1500), c = [amb('#FFFFFF'), mezcla(amb('#FFFFFF'), '#FFFFFF', 0.6)]; for (let i = 0; i < n; i++) { const x0 = az() * w, y0 = az() * h, v = 5 + az() * 6, f = az() * 6.28, g = i % 4 === 0, x = Math.round((x0 + Math.sin(s * 0.5 + f) * 5 + s * 1.5) % w), y = Math.round((y0 + s * v) % h); L.p(x, y, c[g ? 1 : 0]); if (g) L.p(x + 1, y, c[1]).p(x, y + 1, c[1]).p(x + 1, y + 1, c[1]); } return; }
    if (es('verano')) return; const O_ = es('otono'), C = O_ ? ['#E58B3A', '#C2542C', '#F6C558'] : ['#FFD3E3', '#F3A6C4', '#FFFFFF'], n = Math.round(w / (O_ ? 26 : 30));
    for (let i = 0; i < n; i++) { const x0 = az() * w, y0 = az() * h, v = 3 + az() * 4, f = az() * 6.28, x = Math.round((x0 + Math.sin(s * 0.9 + f) * 8 + s * 3) % w), y = Math.round((y0 + s * v) % h), m = Math.floor(s * 2 + f) % 3, c = amb(C[i % 3]); if (m === 0) L.r(x, y, 2, 1, c); else if (m === 1) L.p(x, y, c).p(x + 1, y + 1, c); else L.r(x, y, 1, 2, c); if (O_ && i % 2) L.p(x + 1, y, amb(C[(i + 1) % 3])); }
  }
  function mariposas(L, t, sitios) { if (!es('primavera') || K.hora() !== 'dia') return; const k = quieto ? 1 : t / 1000; sitios.forEach(([x, y], i) => { const X = Math.round(x + Math.sin(k * 0.5 + i * 2) * 15), Y = Math.round(y + Math.sin(k * 1.1 + i) * 6), c = ['#FFB03A', '#7FB2FF', '#FFFFFF'][i % 3], ab = quieto || Math.floor(k * 6) % 2; if (ab) L.r(X - 2, Y - 1, 2, 2, c).r(X + 1, Y - 1, 2, 2, c).p(X - 1, Y + 1, c).p(X + 1, Y + 1, c); else L.r(X - 1, Y - 1, 1, 2, c).r(X + 1, Y - 1, 1, 2, c); L.r(X, Y - 1, 1, 3, O); }); }

  return { LISTA, NIEVE, hoy: () => deFecha(new Date()), epoca: () => ep, poner: e => { ep = LISTA.includes(e) ? e : deFecha(new Date()); }, es, nieva, pasto, verde, copa, pinocha, flor, nevar, manto, sobreTabla, almenas, gorro, guirnalda, corona, abeto, abetoVivo, muneco, calabaza, aire, mariposas };
})();
