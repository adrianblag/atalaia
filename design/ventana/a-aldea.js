/* A aldea (boceto A de la ventana grande). Dos partes: AL, los dibujos; y debajo, la ventana (reparto, escena, carteles y tablón).
 *
 * AL · los dibujos: hierba, bancales, losas, casas, observatorio, carteles y torre. Todo a 1 píxel de arte sobre un Lienzo del kit.
 * Convenio: g = y del suelo (la primera fila de hierba bajo la casa). La habitación (56 × 36) va de g-40 a g-5. */
'use strict';
const AL = (() => {
  const { amb, mezcla, picadillo, azar, trama, quieto, int } = K, O = '#2A2238';
  const lim = (v, a, b) => Math.max(a, Math.min(b, v)), suave = f => f * f * (3 - 2 * f);
  const ruido = (x, y, s) => { const i = Math.floor(x), j = Math.floor(y), u = suave(x - i), v = suave(y - j); return (picadillo(i, j, s) * (1 - u) + picadillo(i + 1, j, s) * u) * (1 - v) + (picadillo(i, j + 1, s) * (1 - u) + picadillo(i + 1, j + 1, s) * u) * v; };
  const oscuro = () => Motor.tema() === 'dark', noche = () => K.hora() === 'noche', dia = () => K.hora() === 'dia';

  /* ── terreno ── */
  const PASTO = ['#C3DC78', '#92C25C', '#6FA94F', '#4F8D49', '#3A7043'];
  // Hierba entre dos perfiles: matas de luz y de sombra con borde tramado, sin puntos sueltos
  function hierba(L, x0, x1, arriba, abajo, op) {
    const d = op.d || 0, s = op.s || 1, C = (op.c || TEMP.pasto(PASTO)).map(c => amb(c, { d })), frio = TEMP.nieva() && !op.c ? [amb('#A9C4A4', { d }), amb('#8BAE8C', { d })] : null, hondo = op.hondo == null ? 9 : op.hondo;
    for (let x = x0; x < x1; x++) { const a = arriba(x), b = Math.min(L.h, abajo(x));
      for (let y = Math.max(0, a); y < b; y++) { const k = y - a, n = ruido(x / 26, y / 8, s) * 0.72 + ruido(x / 8, y / 3, s + 5) * 0.28;
        const l = (n - 0.6) * 5 + Math.max(0, 1 - k / 6) * 1.1, o = (0.36 - n) * 5 + Math.max(0, (y - b + hondo) / hondo) * 0.9;
        L.p(x, y, k === 0 ? C[0] : k === 1 && picadillo(x >> 1, a, s) > 0.45 ? C[0] : frio && k > 3 && trama(x, y, (n - 0.69) * 6) ? frio[picadillo(x, y, 4) > 0.6 ? 1 : 0] : trama(x, y, l) ? C[1] : trama(x, y, o) ? C[3] : C[2]); } }
    const az = azar(s + 40), n = Math.round((x1 - x0) * (op.matas == null ? 0.5 : op.matas));
    for (let i = 0; i < n; i++) { const x = x0 + Math.floor(az() * (x1 - x0)), a = arriba(lim(x, x0, x1 - 1)), b = abajo(lim(x, x0, x1 - 1)), y = a + 3 + Math.floor(az() * Math.max(1, b - a - 6)); if (y >= b - 2) continue;
      if (az() > 0.42) { if (frio) L.p(x, y, frio[1]).p(x + 1, y - 1, frio[0]).p(x + 2, y, frio[1]); else L.p(x, y, C[1]).p(x + 1, y - 1, C[0]).p(x + 2, y, C[1]).p(x + 1, y, C[3]); } else L.r(x, y, 3, 1, C[3]).p(x + 1, y - 1, C[1]);
      if (TEMP.es('otono') && picadillo(x, y, 9) > 0.3) L.r(x + 2, y + 1, 2, 1, amb(['#E58B3A', '#C2542C', '#F6C558'][i % 3], { d })).p(x - 2, y, amb(['#D9742A', '#F6C558', '#A8482C'][i % 3], { d }));
      if (TEMP.es('primavera') && picadillo(x, y, 9) > 0.45) L.p(x + 1, y - 2, amb(['#FFFFFF', '#FFE27A', '#F3A6C4'][i % 3], { d })).p(x + 3, y - 1, amb(['#FFFFFF', '#FFE27A', '#F3A6C4'][(i + 1) % 3], { d })); }
  }
  // Muro de piedra seca que sigue un perfil: lo que sujeta cada bancal
  function bancal(L, x0, x1, arriba, alto, op) {
    const d = op.d || 0, A = c => amb(c, { d }), s = op.s || 3, G = ['#A7A8B4', '#9697A8', '#B7B6BC', '#898BA0', '#A39E9C'], hueco = op.hueco || (() => false);
    for (let x = x0; x < x1; x++) if (!hueco(x)) L.r(x, arriba(x), 1, alto + 1, A('#4A4660'));
    for (let f = 0, y = 0; y < alto; f++) { const hh = Math.min(alto - y, f ? 3 : 4); for (let x = x0 - Math.floor(picadillo(f, 2, s) * 6), n = 0; x < x1; n++) { const an = 4 + Math.floor(picadillo(n, f, s) * 5), m = x + (an >> 1);
      if (!hueco(x) && !hueco(x + an - 1)) { const Y = arriba(lim(m, x0, x1 - 1)) + y; L.r(x, Y, an - 1, hh - 1, A(G[Math.floor(picadillo(n, f, s + 3) * 5)])).r(x, Y, an - 1, 1, A('#CDCCCB')); if (picadillo(n, f, s + 8) > 0.86) L.r(x, Y + hh - 2, 2, 1, A('#6F9A58')); } x += an; } y += hh; }
    for (let x = x0; x < x1; x++) if (!hueco(x)) { const Y = arriba(x), r = picadillo(x, 9, s); L.p(x, Y - 1, A(PASTO[0])); if (r > 0.45) L.p(x, Y, A(PASTO[1])); if (r > 0.8) L.p(x, Y + 1, A(PASTO[2])); L.tenir(x, Y + alto + 1, 1, 2, amb('#24304A', { d }), 0.34); }
  }
  const LOSA = ['#D8CFBE', '#C4BCB2', '#E2DAC8', '#B3ACAC'];
  // Una losa: 3 filas con las esquinas comidas, luz arriba y canto abajo
  function losa(L, x, y, w, s, A) { const c = LOSA[Math.floor(picadillo(x, y, s) * 4)]; if (w < 3) return L.r(x, y + 1, w, 2, A(c)); L.r(x, y, w, 3, A(c)).r(x + 1, y, w - 2, 1, A('#F1EADB')).r(x + 1, y + 2, w - 2, 1, A('#A39A98')); [[0, 0], [w - 1, 0], [0, 2], [w - 1, 2]].forEach(([i, j]) => L.p(x + i, y + j, A(TEMP.verde('#7C9158')))); if (w > 5 && picadillo(x, y, s + 2) > 0.7) L.p(x + 2, y + 1, A('#9A9196')); }
  // Camino de losas cuesta arriba: x(y), ancho de w0 (arriba) a w1 (abajo)
  function camino(L, y0, y1, xDe, w0, w1, op) {
    const s = 21, en = y => { const f = (y - y0) / (y1 - y0), w = Math.round(w0 + (w1 - w0) * f), d = (op.d0 || 0) * (1 - f); return { w, x: Math.round(xDe(y) - w / 2), A: c => amb(c, { d }) }; };
    for (let y = y0; y < y1; y++) { const { w, x, A } = en(y); L.r(x, y, w, 1, A(TEMP.verde('#7F9455'))); if (picadillo(1, y, s) > 0.4) L.p(x - 1, y, A(TEMP.verde('#6F8E4E'))); if (picadillo(2, y, s) > 0.4) L.p(x + w, y, A(TEMP.verde('#5F8248'))); }
    for (let y = y0, n = 0; y < y1; n++) { const { w, x, A } = en(y); if (w <= 7) { const an = Math.max(3, w - (n % 3)); losa(L, x + (n & 1 ? w - an : 0), y, an, s, A); y += 3; continue; } const c = Math.round(w * (n & 1 ? 0.38 : 0.6) + (picadillo(n, 4, s) - 0.5) * 2); losa(L, x, y, c, s, A); losa(L, x + c + 1, y + (n % 3 === 0 ? 1 : 0), w - c - 1, s, A); y += 4; }
  }
  // Senda llana que sigue el suelo: dos hiladas de losas con huecos por los que asoma la hierba
  function senda(L, x0, x1, yDe, op) {
    const A = c => amb(c, { d: op.d || 0 }), s = op.s || 7;
    for (let x = x0, n = 0; x < x1; n++) { const an = 5 + Math.floor(picadillo(n, 0, s) * 5), y = yDe(lim(x + (an >> 1), x0, x1 - 1)) + (picadillo(n, 1, s) > 0.6 ? 1 : 0); if (picadillo(n, 2, s) > 0.08) { L.r(x, y + 3, an, 1, A(TEMP.verde('#5F8248'))); losa(L, x, y, an, s, A); } if (picadillo(n, 3, s) > 0.42) { const b = 3 + Math.floor(picadillo(n, 4, s) * 4); L.r(x + 2, y + 7, b, 1, A(TEMP.verde('#5F8248'))); losa(L, x + 2, y + 4, b, s + 1, A); } x += an + 1 + (picadillo(n, 5, s) > 0.75 ? 2 : 0); }
  }
  function escalera(L, cx, y, w, n, d) { const A = c => amb(c, { d: d || 0 }), x = Math.round(cx - w / 2); L.r(x - 3, y - 1, w + 6, n * 3 + 2, A('#4A4660')); for (let i = 0; i < n; i++) { L.r(x, y + i * 3, w, 1, A('#EFE8D8')).r(x, y + i * 3 + 1, w, 1, A('#C4BCB2')).r(x, y + i * 3 + 2, w, 1, A('#8F8890')); } [x - 3, x + w].forEach(X => L.r(X, y - 2, 3, n * 3 + 2, A('#A7A8B4')).r(X, y - 2, 3, 1, A('#CDCCCB')).r(X + 2, y, 1, n * 3, A('#898BA0'))); }

  /* ── plantas y enseres ── */
  function hortensia(L, x, y, c, r) { const A = k => amb(k), [a, b, e] = c; r = r || 4; L.elipse(x, y - r, r + 2, r, A('#2F6A45')); L.elipse(x - 1, y - r - 1, r, r - 1, A('#4C9155')); [[-r, -2], [0, -r - 1], [r - 1, -3], [-2, -1], [2, -r + 1]].forEach(([i, j], n) => { L.r(x + i - 1, y + j - 2, 3, 3, A(n & 1 ? b : a)).p(x + i - 1, y + j - 2, A(e)).p(x + i + 1, y + j, A(mezcla(b, O, 0.25))); }); }
  const AZUL = ['#7FA3E8', '#5F80CF', '#C9DAFF'], ROSA = ['#EE9ABF', '#CC6F9F', '#FFD3E4'], TOJO = ['#F4CE4B', '#D9A62B', '#FFF0A0'], BREZO = ['#B884C9', '#8E5FAA', '#E3BDEB'];
  function brezo(L, x, y, c, n, d) { const A = k => amb(k, { d: d || 0 }), az = azar(x * 7 + y); for (let i = 0; i < n; i++) { const X = x + Math.floor(az() * n * 1.3), Y = y - Math.floor(az() * 3); L.p(X, Y + 1, A('#4C8A4C')).p(X, Y, A(c[i % 2])).p(X, Y - 1, A(i % 3 ? c[0] : c[2])); } }
  function tiesto(L, x, y, c) { const A = k => amb(k); L.r(x, y - 4, 6, 4, A(O)).r(x + 1, y - 4, 4, 3, A('#C96F47')).r(x + 1, y - 4, 4, 1, A('#E89A6C')); L.r(x, y - 7, 6, 3, A('#4C9155')).p(x + 1, y - 8, A(c[0])).p(x + 4, y - 8, A(c[0])).p(x + 2, y - 7, A(c[2])).p(x + 5, y - 6, A(c[1])).p(x, y - 6, A(c[0])); }
  function lena(L, x, y, n) { const A = k => amb(k); n = n || 3; for (let f = 0; f < 3; f++) for (let i = 0; i < n - (f === 2 ? 1 : 0); i++) { const X = x + i * 4 + (f === 2 ? 2 : 0), Y = y - 4 - f * 3; L.r(X, Y, 4, 4, A(O)).r(X + 1, Y + 1, 2, 2, A(i + f & 1 ? '#D9A871' : '#C08A55')).p(X + 1, Y + 1, A('#F0CD98')); } }
  function barril(L, x, y) { const A = k => amb(k); L.caja(x, y - 10, 8, 10, A('#A8703F'), A(O)).r(x + 1, y - 9, 2, 8, A('#C98D55')).r(x, y - 8, 8, 1, A('#5E6480')).r(x, y - 3, 8, 1, A('#5E6480')); }
  // Hórreo: pies de granito con tornarratos, cámara de madera y tejado de pizarra. 30 × 28
  function horreo(L, x, y, d) {
    const A = c => amb(c, { d: d || 0 }); [x + 5, x + 21].forEach(X => { L.r(X - 1, y - 9, 6, 9, A(O)).r(X, y - 9, 4, 9, A('#A3A9BD')).r(X, y - 9, 1, 9, A('#C9CDDA')); L.r(X - 3, y - 11, 10, 3, A(O)).r(X - 2, y - 10, 8, 1, A('#C9CDDA')); });
    L.r(x + 1, y - 22, 28, 12, A(O)); L.r(x + 2, y - 21, 26, 10, A('#9A5B3C')); for (let i = 0; i < 26; i += 3) L.r(x + 2 + i, y - 20, 1, 8, A('#6B3A2C')).p(x + 3 + i, y - 20, A('#C07E55')); [x + 2, x + 13, x + 25].forEach(X => L.r(X, y - 21, 3, 10, A('#A3A9BD')).r(X, y - 21, 1, 10, A('#C9CDDA'))); L.r(x + 2, y - 12, 26, 1, A('#C9CDDA'));
    pizarra(L, x - 1, y - 22, 32, 7, { k: 1.3, d, s: 5 }); L.r(x + 8, y - 32, 1, 3, A(O)).r(x + 7, y - 31, 3, 1, A(O)).r(x + 22, y - 32, 1, 3, A(O)).r(x + 21, y - 31, 3, 1, A(O));
  }
  function pozo(L, x, y) { const A = k => amb(k); L.r(x + 1, y - 20, 2, 13, A('#6B4630')).r(x + 13, y - 20, 2, 13, A('#6B4630')); pizarra(L, x - 2, y - 19, 20, 5, { k: 1.4, s: 9 }); L.r(x + 7, y - 19, 1, 6, A(O)).r(x + 6, y - 13, 3, 3, A('#C08A55')); L.r(x - 1, y - 8, 18, 8, A(O)); K.muro(L, x, y - 7, 16, 7, { semilla: 4, alto: 3, ancho: 5 }); L.r(x - 1, y - 9, 18, 2, A('#C9CDDA')); }
  function tendal(L, x, y, w, t) { const A = k => amb(k); [x, x + w].forEach(X => L.r(X, y - 15, 1, 15, A('#6B4630')).p(X, y - 16, A(O))); for (let i = 0; i <= w; i++) L.p(x + i, y - 14 + Math.round(Math.sin(i / w * Math.PI) * 2), A('#E9E2D0')); const R = [['#E8785A', 5, 6], ['#F1EBDC', 6, 8], ['#5F80CF', 4, 5], ['#F2C94C', 5, 6], ['#F1EBDC', 4, 7]]; let X = x + 3; R.forEach(([c, a, h], i) => { if (X + a > x + w - 1) return; const Y = y - 13 + Math.round(Math.sin((X - x) / w * Math.PI) * 2), m = quieto ? 0 : (Math.floor(t / 420) + i) % 4 === 0 ? 1 : 0; L.r(X, Y, a, h, A(c)).r(X + m, Y + h, a - 1, 1, A(mezcla(c, O, 0.25))).p(X, Y, A(O)); X += a + 2; }); }
  const GATO = [['o.o......', 'ooo......', 'aoa......', 'oooo.....', '.oooo...o', '.oooooo.o', '.ooooooo.', '.oo.oo...'], ['o.o......', 'ooo......', 'aoa.....o', 'oooo....o', '.oooo...o', '.oooooo.o', '.ooooooo.', '.oo.oo...']];
  function gato(L, x, y, t) { const k = quieto ? 0 : Math.floor(t / 700) % 5 === 0 ? 1 : 0, ciega = !quieto && Math.floor(t / 180) % 21 === 0; L.filas(GATO[k], { o: amb('#3A3048'), a: ciega ? amb('#3A3048') : noche() ? '#FFE08A' : amb('#F4C04E') }, x, y - 8); L.p(x, y - 4, amb('#6B5E80')); }
  function farola(L, x, y, on, d) { const A = c => amb(c, { d: d || 0 }); L.r(x + 2, y - 13, 1, 13, A(O)).r(x + 1, y - 1, 3, 1, A(O)).p(x + 3, y - 12, A('#5E6480')); L.r(x + 1, y - 21, 3, 1, A(O)); K.farol(L, x, y - 20, on); }

  /* ── tejados ── */
  const PIZ = ['#66718F', '#586281', '#75809D', '#4D5674'];
  // Faldón de pizarra: (x, y) = esquina izquierda de la fila justo encima del alero; k = cuánto entra cada fila por los lados
  function pizarra(L, x, y, w, h, op) {
    op = op || {}; const A = op.A || (c => amb(c, { d: op.d || 0 })), s = op.s || 1, k = op.k == null ? 0.7 : op.k, C = op.c || PIZ;
    for (let j = 0; j < h; j++) { const e = Math.round((h - 1 - j) * k), Y = y - h + 1 + j, a = x + e, an = w - 2 * e; if (an < 3) continue; const f = Math.floor((h - 1 - j) / 3), r = (h - 1 - j) % 3;
      for (let i = 0; i < an; i++) { const X = a + i, u = X - x + (f & 1 ? 2 : 0), n = Math.floor(u / 5), c = C[Math.floor(picadillo(n, f, s) * 3.4) & 3]; L.p(X, Y, A(r === 0 ? mezcla(c, O, 0.34) : u % 5 === 0 ? mezcla(c, O, 0.24) : r === 2 ? mezcla(c, '#D6DEF2', 0.2) : c)); if (op.musgo && r !== 0 && picadillo(n, f, s + 6) > 1 - op.musgo && (u % 5) < 4) L.p(X, Y, A(r === 2 ? '#8FB062' : '#6F9450')); }
      if (TEMP.nieva()) for (let i = 1; i < an - 1; i++) { const m = TEMP.manto(a + i, s) * h, q = j - m; if (q < 0) L.p(a + i, Y, A(TEMP.NIEVE[q > -1.2 ? 2 : j < 2 || picadillo((a + i) >> 1, j, s) > 0.18 ? 0 : 1])); }
      L.p(a, Y, A(O)).p(a + an - 1, Y, A(O)); }
    const e = Math.round((h - 1) * k); L.r(x + e - 1, y - h - 1, w - 2 * e + 2, 3, A(O)).r(x + e, y - h, w - 2 * e, 1, A('#A9B2CB')); for (let i = 3; i < w - 2 * e; i += 5) L.p(x + e + i, y - h, A('#7E88A6'));
    if (TEMP.nieva()) L.r(x + e, y - h - 2, w - 2 * e, 1, A(O)).r(x + e - 1, y - h - 1, w - 2 * e + 2, 2, A(TEMP.NIEVE[0])).r(x + e, y - h + 1, w - 2 * e, 1, A(TEMP.NIEVE[1]));
    L.r(x - 1, y + 1, w + 2, 1, A(O)).r(x, y, w, 1, A(mezcla(C[3], O, 0.25)));
  }
  // Hastial: el tejado visto por la punta. Pinta el triángulo de pared y las dos aguas en ángulo
  function hastial(L, x, y, w, h, pared, A) {
    const m = (w - 1) / 2; for (let j = 0; j <= h; j++) { const a = Math.round(m * j / h), Y = y - h + j; if (a > 4) pared(x + Math.round(m) - a + 4, Y, 2 * a - 7); }
    for (let i = 0; i < w; i++) { const Y = y - h + Math.round(Math.abs(i - m) / m * h), c = PIZ[(i / 4 | 0) % 3]; L.r(x + i, Y - 2, 1, 6, A(O)).r(x + i, Y - 1, 1, 1, A('#A9B2CB')).r(x + i, Y, 1, 2, A(i % 4 ? c : mezcla(c, O, 0.3))).p(x + i, Y + 2, A(mezcla(c, O, 0.35))); }
    if (TEMP.nieva()) for (let i = 1; i < w - 1; i++) { const Y = y - h + Math.round(Math.abs(i - m) / m * h); L.p(x + i, Y - 3, A(O)).r(x + i, Y - 2, 1, 2, A(TEMP.NIEVE[0])).p(x + i, Y, A(TEMP.NIEVE[picadillo((x + i) >> 1, 4, 2) > 0.4 ? 1 : 2])); if (picadillo((x + i) >> 2, 6, 3) > 0.5) L.p(x + i, Y + 1, A(TEMP.NIEVE[2])); }
    L.r(x + Math.floor(m) - 2, y - h - 4, 6, 3, A(O)).r(x + Math.floor(m) - 1, y - h - 3, 4, 1, A(TEMP.nieva() ? TEMP.NIEVE[0] : '#C9CDDA'));
  }
  function chimenea(L, x, y, h, enc) { const A = c => amb(c); L.r(x, y - h, 9, h, A(O)); if (enc) L.r(x + 1, y - h, 7, h, A('#EFE7D6')).r(x + 6, y - h, 2, h, A('#CFC3B2')); else K.muro(L, x + 1, y - h, 7, h, { semilla: x, alto: 3, ancho: 4 }); L.r(x - 1, y - h - 2, 11, 3, A(O)).r(x, y - h - 1, 9, 1, A('#C9CDDA')).r(x + 2, y - h - 4, 5, 2, A(O)).r(x + 3, y - h - 3, 3, 1, A('#A8553C')); if (TEMP.nieva()) L.r(x - 1, y - h - 2, 3, 1, A(TEMP.NIEVE[0])).r(x + 7, y - h - 2, 3, 1, A(TEMP.NIEVE[0])); }

  /* ── ventanas: la luz no pasa por la hora ── */
  const LUZ = { abierta: ['#FFD97E', '#FFF2B8'], segundo: ['#B9825A', '#D9A36C'], cerrada: null };
  function ventana(L, x, y, w, h, est, pint, op) {
    const A = c => amb(c), v = LUZ[est], ct = op && op.sinHojas ? 0 : 3; L.r(x - 1, y - 1, w + 2, h + 2, A(O));
    if (!v) { L.r(x, y, w, h, A(pint[0])); for (let i = 1; i < w; i += 2) L.r(x + i, y, 1, h, A(pint[1])); L.r(x, y + (h >> 1), w, 1, A(pint[2])); }
    else { L.r(x, y, w, h, v[0]).r(x, y, w, Math.max(1, h >> 2), v[1]).r(x + (w >> 1), y, 1, h, A('#6B4630')).r(x, y + (h >> 1), w, 1, A('#6B4630')); if (ct) [x - 1 - ct, x + w + 1].forEach(X => { L.r(X, y - 1, ct, h + 2, A(O)).r(X + (X < x ? 0 : 0), y, ct - 1, h, A(pint[0])); for (let j = 1; j < h; j += 2) L.r(X, y + j, ct - 1, 1, A(pint[1])); }); }
    L.r(x - 2, y + h + 1, w + 4, 1, A('#C9CDDA'));
  }
  /* ── la casa ──
   * V: {tipo: 'aguas' | 'hastial' | 'cupula', enc (encalada), pint [clara, oscura, luz], chim: -1 | 1, buhardilla, musgo, hiedra, campana, c (cúpula)}
   * op: {m: pared a cada lado, ala: ancho del ala con ventana, alaLado: -1 | 1, est: 'abierta' | 'segundo' | 'cerrada', activa} · devuelve los puntos donde ocurre lo vivo */
  function casa(L, cx, g, V, op) {
    const viva = op.est === 'abierta' ? (noche() ? 0.7 : 0.8) : op.est === 'segundo' ? 0.88 : 1, A = c => (dia() || viva === 1 ? amb(c) : mezcla(c, amb(c), viva)), m = op.m, rx = cx - 28, ry = g - 40, alto = op.piso || 0, yB = g - 44, tj = alto ? 4 : 0, alaI = op.alaLado < 0 ? op.ala : 0, alaD = op.alaLado > 0 ? op.ala : 0, X0 = rx - m - alaI, X1 = rx + 56 + m + alaD, W = X1 - X0, yE = yB - alto, s = V.s || 3, P = { rx, ry, X0, X1, yE, yB };
    const pared = (x, y, w, h, sem) => { if (V.enc) { L.r(x, y, w, h, A('#F0E8D8')); for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) { const n = ruido((x + i) / 7, (y + j) / 4, s); if (n > 0.72) L.p(x + i, y + j, A('#E2D7C3')); else if (n < 0.16) L.p(x + i, y + j, A('#FBF6EA')); } } else K.muro(L, x, y, w, h, { semilla: s + (sem || 0), alto: 4, ancho: 7, musgo: 0.06, amb: false, pal: PAL }); }, PAL = Object.fromEntries(Object.entries(K.GRANITO).map(([n, v]) => [n, Array.isArray(v) ? v.map(A) : A(v)]));
    L.r(X0 - 1, yE, W + 2, g - yE, A(O)); pared(X0, yE, W, g - yE - 1);
    if (V.enc) for (let j = 0, f = 0; j < g - yE - 1; j += 4, f++) { const a = f & 1 ? 3 : 5, b = Math.min(3, g - yE - 1 - j); L.r(X0, yE + j, a, b, A('#A3A9BD')).r(X0, yE + j, a, 1, A('#C9CDDA')).r(X1 - a, yE + j, a, b, A('#959BB2')).r(X1 - a, yE + j, a, 1, A('#C9CDDA')); }
    L.r(X0, g - 4, W, 3, A('#8C92AA')).r(X0, g - 4, W, 1, A('#B9BECE')); for (let i = 4; i < W; i += 9) L.r(X0 + i, g - 3, 1, 2, A('#5E6480'));                 // zócalo
    if (V.hiedra) { const x = V.chim > 0 ? X0 : X1 - 6; for (let j = 0; j < 34 + alto; j++) for (let i = 0; i < 6; i++) { const X = V.chim > 0 ? x + i : x + 5 - i; if (picadillo(i, j, s) > 0.15 + i * 0.13 + (j < 8 ? 0.2 : 0)) L.p(X, yE + 6 + j, A(picadillo(i, j, 2) > 0.5 ? '#4C9155' : '#2F6A45')); } }
    /* ala con su ventana */
    if (op.ala) { const wx = op.alaLado < 0 ? X0 : X1 - op.ala, an = op.ala >= 16 ? 6 : 5, x = wx + Math.floor((op.ala - an) / 2) + (op.alaLado < 0 ? 1 : -1); ventana(L, x, yB + 11, an, 10, op.est, V.pint); P.ventana = [x + (an >> 1), yB + 16]; if (op.ala >= 16) { L.r(x - 3, yB + 24, an + 6, 3, A(O)).r(x - 2, yB + 24, an + 4, 2, A('#8A5E40')); for (let i = 0; i < an + 4; i += 2) L.p(x - 2 + i, yB + 23, A(i % 4 ? '#EE9ABF' : '#E8785A')).p(x - 1 + i, yB + 23, A('#4C9155')); } }
    if (alto) piso(L, X0, W, yE, yB, V, op, P, A);
    /* la boca de la casa: marco, dintel, umbral y contraventanas */
    L.r(rx - 1, ry - 1, 58, 38, A(O)); L.r(rx - 4, ry - 4, 64, 3, A('#8A5E40')).r(rx - 4, ry - 4, 64, 1, A('#B98355')).r(rx - 5, ry - 4, 1, 3, A(O)).r(rx + 60, ry - 4, 1, 3, A(O));
    L.r(rx - 3, g - 4, 62, 4, A(O)).r(rx - 2, g - 4, 60, 2, A('#C9CDDA')).r(rx - 2, g - 2, 60, 1, A('#959BB2'));
    const [p0, p1, p2] = V.pint;
    if (op.est === 'cerrada') {
      L.r(rx, ry, 56, 36, A(p0)); for (let i = 0; i < 56; i += 4) L.r(rx + i + 3, ry, 1, 36, A(p1)).r(rx + i, ry, 1, 36, A(p2)); [ry + 5, ry + 28].forEach(y => L.r(rx, y, 56, 3, A(p2)).r(rx, y + 2, 56, 1, A(p1))); L.r(rx + 27, ry, 2, 36, A(O));
      [rx + 12, rx + 40].forEach(x => { L.r(x, ry + 14, 4, 6, A(O)).r(x - 1, ry + 15, 6, 4, A(O)); }); [rx + 24, rx + 30].forEach(x => L.r(x, ry + 17, 2, 3, A('#C9A24A'))); [[rx, 5], [rx, 28], [rx + 50, 5], [rx + 50, 28]].forEach(([x, y]) => L.r(x, ry + y + 1, 6, 1, A(O)));
    } else [rx - 6, rx + 57].forEach(x => { L.r(x, ry, 5, 36, A(O)); L.r(x + 1, ry + 1, 3, 34, A(p0)).r(x + 1, ry + 1, 1, 34, A(p2)); for (let j = 3; j < 34; j += 3) L.r(x + 1, ry + j, 3, 1, A(p1)); });
    /* arriba: tejado o cúpula */
    const vuelo = 3, tx = X0 - vuelo, tw = W + vuelo * 2;
    if (V.tipo === 'cupula') cupula(L, X0, X1, yE, V, op, P, A);
    else if (V.tipo === 'hastial') {
      const ap = 16 + tj; P.cumbre = yE - ap - 1; if (V.chim) { const x = V.chim < 0 ? X0 + 8 : X1 - 17; chimenea(L, x, yE - 2, 13 + tj, V.enc); P.chim = [x + 4, yE - 20 - tj]; }
      hastial(L, tx, yE - 1, tw, ap, (x, y, w) => { if (V.enc) L.r(x, y, w, 1, A((y & 7) ? '#F0E8D8' : '#E2D7C3')); else for (let i = 0; i < w; i++) { const f = y >> 2, n = Math.floor((x + i + (f & 1) * 3) / 6); L.p(x + i, y, A((x + i + (f & 1) * 3) % 6 === 0 || (y & 3) === 3 ? '#5E6480' : (y & 3) === 0 ? '#C9CDDA' : K.GRANITO.cara[Math.floor(picadillo(n, f, s) * 4)])); } }, A);
      const v = LUZ[op.est], ox = X0 + (W >> 1) - 2, oy = yE - 10; L.r(ox - 1, oy, 7, 5, A(O)).r(ox, oy - 1, 5, 7, A(O)).r(ox, oy, 5, 5, v ? v[0] : A(p1)).r(ox + 2, oy, 1, 5, A('#6B4630')).r(ox, oy + 2, 5, 1, A('#6B4630')); P.oculo = [ox + 2, oy + 2];
      if (V.campana) { const x = X0 + (W >> 1), y = P.cumbre - 4; L.r(x - 5, y - 10, 2, 10, A('#A3A9BD')).r(x + 5, y - 10, 2, 10, A('#A3A9BD')).r(x - 6, y - 12, 14, 2, A('#C9CDDA')).marco(x - 6, y - 13, 14, 1, A(O)).r(x - 6, y - 11, 1, 11, A(O)).r(x + 7, y - 11, 1, 11, A(O)).r(x - 3, y - 10, 1, 10, A(O)).r(x + 4, y - 10, 1, 10, A(O)); L.r(x - 1, y - 9, 4, 5, A('#D79A35')).r(x - 2, y - 5, 6, 1, A('#FFD978')).p(x, y - 3, A(O)).p(x + 1, y - 3, A(O)); P.cumbre = y - 13; }
    } else {
      const ht = 14 + tj; P.cumbre = yE - ht - 2; if (V.chim) { const x = V.chim < 0 ? X0 + 10 : X1 - 19; chimenea(L, x, yE - 5, 13 + tj, V.enc); P.chim = [x + 4, yE - 23 - tj]; }
      pizarra(L, tx, yE - 1, tw, ht, { A, s, musgo: V.musgo || 0, k: 0.75 });
      if (V.buhardilla) { const x = V.chim < 0 ? X1 - 28 : X0 + 14, y = yE - 3; L.r(x - 1, y - 8, 12, 8, A(O)).r(x, y - 8, 10, 7, A(V.enc ? '#F0E8D8' : '#A3A9BD')); ventana(L, x + 2, y - 7, 6, 5, op.est, V.pint, { sinHojas: true }); for (let i = 0; i < 14; i++) { const Y = y - 9 - Math.round((6.5 - Math.abs(i - 6.5)) * 0.6); L.r(x - 2 + i, Y - 1, 1, 3, A(O)).p(x - 2 + i, Y, A('#8A94B0')); } P.oculo = [x + 5, y - 5]; }
    }
    L.tenir(X0, yE, W, 2, amb(O), (x, y) => (y === yE ? 0.4 : trama(x, y, 0.5) ? 0.3 : 0));
    /* farolillo junto a la puerta */
    if (op.farol !== 0) { const fx = op.farol < 0 ? X0 - 7 : X1 + 2; L.r(op.farol < 0 ? fx + 2 : fx - 2, yB + 7, 5, 1, A(O)).p(fx + 2, yB + 8, A(O)); if (op.est === 'segundo') { K.farol(L, fx, yB + 8, true, { c: '#C98F5A' }); L.r(fx + 2, yB + 11, 1, 2, '#F0C080'); } else K.farol(L, fx, yB + 8, op.est === 'abierta'); P.farol = [fx + 2, yB + 12]; }
    if (op.est === 'cerrada') TEMP.corona(L, rx + 27, ry + 9);
    return P;
  }
  /* Piso de arriba (solo cuando hay sitio, con pocas cuentas): balconada de madera, galería de cristales blancos o tambor del observatorio.
   * El ancho útil es el de la casa sin las esquinas; las luces siguen el estado, como en las demás ventanas */
  function piso(L, X0, W, yE, yB, V, op, P, A) {
    const v = LUZ[op.est], cx = X0 + (W >> 1), o = A(O), an = Math.min(W - 16, 64) & ~1, x = cx - (an >> 1), F = [A('#E8785A'), A('#EE9ABF'), A('#F4CE4B')], nieve = (a, y, w) => { if (TEMP.nieva()) L.r(a, y, w, 1, A(TEMP.NIEVE[0])); };
    P.altas = [];
    if (V.tipo === 'hastial') {                                                                   // galería
      const y = yE + 5, h = yB - y - 3, n = an >= 60 ? 7 : 6, pw = Math.floor((an - 3) / n), w = n * pw + 1, a = cx - (w >> 1), B = A('#FBF6EA'), S = A('#CFC6B4'), cr = v ? v[0] : A('#7E93B4');
      L.r(a - 2, y - 2, w + 4, h + 4, o).r(a - 1, y - 1, w + 2, h + 2, B).r(a - 1, y + h, w + 2, 1, S);
      for (let i = 0; i < n; i++) { const X = a + 1 + i * pw; L.r(X, y + 1, pw - 1, h - 6, cr); if (v) L.r(X, y + 1, pw - 1, 3, v[1]); else L.r(X, y + 1, pw - 1, 2, A('#A9BCD6')); L.r(X, y + 5, pw - 1, 1, B).r(X + ((pw - 1) >> 1), y + 1, 1, h - 6, B).r(X + pw - 1, y + 1, 1, h - 6, S); L.r(X, y + h - 4, pw - 1, 3, A(V.pint[0])).r(X, y + h - 4, pw - 1, 1, A(V.pint[2])); }
      L.r(a - 3, y + h + 1, w + 6, 2, o).r(a - 2, y + h + 1, w + 4, 1, A('#C9CDDA')); nieve(a - 2, y - 2, w + 4); P.altas.push([cx, y + 8, 30]);
    } else if (V.tipo === 'cupula') {                                                             // tambor: tres ventanas de arco y un aro de latón
      L.r(X0, yB - 3, W, 2, A('#C9CDDA')).r(X0, yB - 1, W, 1, o); L.r(X0, yE + 4, W, 1, A('#D79A35')).r(X0, yE + 5, W, 1, A('#8E5A1E'));
      [-1, 0, 1].forEach(i => { const w = 9, X = cx + i * Math.round(an / 3) - 4, y = yE + 9, h = yB - y - 5; L.r(X - 2, y + 1, w + 4, h + 2, A('#C9CDDA')).r(X, y - 2, w, 2, A('#C9CDDA')).r(X - 1, y - 1, w + 2, 2, A('#C9CDDA')); L.r(X - 1, y + 2, w + 2, h, o).r(X, y, w, 2, o).r(X + 1, y - 1, w - 2, 1, o); const c = v ? (op.est === 'abierta' ? ['#8FA2FF', '#CBD5FF'] : ['#5C6699', '#7F88B8']) : [A('#3B4468'), A('#4A557E')]; L.r(X, y + 2, w, h - 1, c[0]).r(X + 1, y, w - 2, 2, c[1]).r(X, y + 2, w, 3, c[1]).r(X + 4, y, 1, h + 1, o).r(X, y + 6, w, 1, o); nieve(X - 2, y + h + 2, w + 4); P.altas.push([X + 4, y + 6, 11]); });
    } else {                                                                                      // balconada
      const y = yB - 11, ph = 17, pt = yB - 2 - ph; L.r(cx - 6, pt - 1, 13, ph + 1, o); if (v) L.r(cx - 5, pt, 11, ph, v[0]).r(cx - 5, pt, 11, 4, v[1]); else { L.r(cx - 5, pt, 11, ph, A(V.pint[0])); for (let i = 1; i < 11; i += 2) L.r(cx - 5 + i, pt, 1, ph, A(V.pint[1])); } L.r(cx, pt, 1, ph, A('#6B4630')).r(cx - 5, pt + 6, 11, 1, A('#6B4630')); L.r(cx - 7, pt - 2, 15, 1, A('#C9CDDA'));
      const dx = Math.round(an / 2) - 9; [cx - dx - 3, cx + dx - 3].forEach(X => ventana(L, X, pt + 1, 7, 9, op.est, V.pint)); P.altas.push([cx, pt + 6, 12], [cx - dx, pt + 5, 9], [cx + dx, pt + 5, 9]);
      L.r(x - 2, y, an + 4, 2, o).r(x - 1, y, an + 2, 1, A('#B98355')); for (let i = 0; i <= an; i += 3) L.r(x + i, y + 2, 1, 7, A('#8A5E40')).p(x + i, y + 5, A('#B98355')); L.r(x - 2, y + 1, 1, 10, o).r(x + an + 1, y + 1, 1, 10, o).r(x - 3, yB - 3, an + 6, 3, o).r(x - 2, yB - 3, an + 4, 2, A('#8A5E40')).r(x - 2, yB - 3, an + 4, 1, A('#B98355'));
      nieve(x - 2, y - 1, an + 4); [x + 4, x + (an >> 1) - 13, x + (an >> 1) + 9, x + an - 8].forEach((X, i) => { L.r(X, y + 2, 5, 3, A('#C96F47')).r(X, y + 2, 5, 1, A('#E89A6C')); L.r(X - 1, y - 1, 7, 2, A(TEMP.es('otono') ? '#7E8A3C' : '#4C9155')).p(X, y - 2, F[i % 3]).p(X + 2, y - 2, F[(i + 1) % 3]).p(X + 4, y - 2, F[i % 3]).p(X + 3, y - 1, F[(i + 2) % 3]).p(X - 1, y - 1, F[(i + 1) % 3]); if (TEMP.nieva()) L.p(X + 1, y - 2, A('#FFFFFF')).p(X + 3, y - 2, A('#FFFFFF')); });
    }
  }
  // Observatorio: cornisa, cúpula con nervios de latón, rendija y telescopio
  function cupula(L, X0, X1, yE, V, op, P, A) {
    const W = X1 - X0, cx = X0 + (W >> 1), r = (W >> 1) - 3, h = 19, y0 = yE - 4, C = V.c || ['#8FA2CC', '#6379AB', '#4A5C8C', '#38466F'];
    if (op.activa != null) { L.r(X1 - 7, yE - 14, 6, 11, A(O)).r(X1 - 6, yE - 14, 2, 11, A('#8B93A8')).r(X1 - 4, yE - 14, 2, 11, A('#5E6480')).r(X1 - 9, yE - 16, 10, 2, A(O)).r(X1 - 8, yE - 16, 8, 1, A('#A3A9BD')); P.chim = [X1 - 4, yE - 18]; }
    for (let j = 0; j <= h + 1; j++) { const a = Math.floor((r + 1) * Math.sqrt(Math.max(0, 1 - (j / (h + 1)) ** 2))); L.r(cx - a, y0 - j, 2 * a + 1, 1, A(O)); }
    for (let j = 0; j <= h; j++) { const a = Math.floor(r * Math.sqrt(Math.max(0, 1 - (j / h) ** 2))); for (let i = -a; i <= a; i++) { const u = i / Math.max(1, r * Math.sqrt(Math.max(0.02, 1 - (j / h) ** 2))), l = -u * 0.8 + j / h * 0.5, f = l > 0.62 ? 0 : l > 0.45 && trama(cx + i, y0 - j, 0.5) ? 0 : l > -0.12 ? 1 : l > -0.3 && trama(cx + i, y0 - j, 0.5) ? 1 : l > -0.62 ? 2 : 3; L.p(cx + i, y0 - j, A(C[f])); if (TEMP.nieva()) { const m = h * (0.72 - 0.3 * TEMP.manto(cx + i, V.s)) - j; if (m < 0) L.p(cx + i, y0 - j, A(TEMP.NIEVE[m > -1.5 ? 2 : u > 0.5 ? 1 : 0])); } } }
    const nervio = (u, c1, c2) => { for (let j = 0; j <= h; j++) { const a = r * Math.sqrt(Math.max(0, 1 - (j / h) ** 2)), x = cx + Math.round(u * a); L.p(x, y0 - j, A(c1)).p(x + 1, y0 - j, A(c2)); } }; nervio(-0.78, '#E3B355', '#8E5A1E'); nervio(0.72, '#B98030', '#6B4218');
    const on = op.est === 'abierta', cie = op.est === 'cerrada'; for (let j = 0; j <= h - 1; j++) { const a = r * Math.sqrt(Math.max(0, 1 - (j / h) ** 2)), x0 = cx + Math.round(-0.3 * a), x1 = cx + Math.round(0.22 * a); if (!cie) L.r(x0, y0 - j, x1 - x0 + 1, 1, on ? (j < 6 ? '#3C3A86' : '#241F56') : A('#241F46')); L.p(x0 - 1, y0 - j, A('#FFD978')).p(x0, y0 - j, A(O)).p(x1 + 1, y0 - j, A('#D79A35')).p(x1 + 2, y0 - j, A(O)); if (cie && j % 4 === 0) L.r(x0 + 1, y0 - j, x1 - x0, 1, A(C[3])); }
    if (on) { L.p(cx - 4, y0 - 5, '#F4F0FF').p(cx + 1, y0 - 3, '#A9B4E8'); }
    if (!cie) { // telescopio a 45°: tubo claro, dos aros de latón y la lente fuera de la cúpula
      const xb = cx - 5, yb = y0 - 7, n = 15, tubo = (d0, d1, r, c) => { for (let k = d0; k <= d1; k++) for (let i = -r; i <= r; i++) L.r(xb + k + i, yb - k + i, 2, 1, c); }; tubo(-1, n - 4, 2, A(O)); tubo(n - 5, n + 1, 3, A(O)); tubo(0, n - 5, 1, A('#B7BED2')); tubo(n - 4, n, 2, A('#B7BED2'));
      for (let k = 0; k <= n; k++) { const r = k > n - 5 ? 2 : 1; L.r(xb + k - r, yb - k - r, 2, 1, A('#EEF0F6')).r(xb + k + r, yb - k + r, 2, 1, A('#7F88A6')); } [[1, 1], [n - 5, 2], [n, 2]].forEach(([k, r]) => { for (let i = -r; i <= r; i++) L.r(xb + k + i, yb - k + i, 2, 1, k === n ? (on ? '#BFEFFF' : A('#8B93A8')) : A(i < 0 ? '#FFD978' : '#C48A34')); }); }
    L.r(X0 - 3, yE - 4, W + 6, 5, A(O)).r(X0 - 2, yE - 3, W + 4, 2, A('#C9CDDA')).r(X0 - 2, yE - 1, W + 4, 1, A('#8C92AA')); for (let i = 3; i < W; i += 6) L.r(X0 - 2 + i, yE - 1, 3, 2, A(O)).r(X0 - 2 + i, yE - 1, 2, 1, A('#A3A9BD')); P.cumbre = y0 - h - 3; if (TEMP.nieva()) L.r(X0 - 2, yE - 4, W + 4, 1, A(TEMP.NIEVE[0]));
  }
  // Farol grande con «!»: se ve de lejos y de día. (x, y) = gancho; 13 × 20
  function farolEspera(L, x, y, t) {
    const k = quieto ? 0 : Math.floor(t / 180), v = [0, 0, 1, 1, 1, 0, 0, -1, -1, -1][k % 10] * (Math.floor(k / 10) % 3 === 0 ? 1 : 0), o = O, X = x - 6 + v, vivo = quieto || k % 8 < 6;
    L.r(x, y, 1, 3, o).r(X + 4, y + 3, 5, 1, o).r(X + 2, y + 4, 9, 2, o).r(X + 3, y + 4, 7, 1, '#D79A35').r(X, y + 6, 13, 12, o).r(X + 1, y + 6, 11, 1, '#8E5A1E').r(X + 1, y + 7, 11, 10, vivo ? '#FFD45E' : '#F2B848').r(X + 2, y + 8, 9, 8, vivo ? '#FFE99A' : '#FFD97C').r(X + 2, y + 18, 9, 2, o).r(X + 3, y + 18, 7, 1, '#D79A35');
    L.r(X + 5, y + 8, 3, 5, '#4A1D10').r(X + 5, y + 14, 3, 2, '#4A1D10');
  }

  /* ── cartel de madera ── el tema manda en su color; la hora solo lo templa */
  function maderas() { const d = oscuro(), h = K.hora(), q = d ? (h === 'dia' ? 0 : 0.12) : h === 'dia' ? 0 : h === 'atardecer' ? 0.14 : 0.2, T = c => mezcla(c, amb(c), q); return d ? { cara: T('#3D2D2C'), veta: T('#372827'), luz: T('#7A5B49'), som: T('#241819'), canto: T('#5A4238'), clavo: T('#A98A6C') } : { cara: T('#F2DFB9'), veta: T('#ECD6AC'), luz: T('#FFF3D3'), som: T('#B88E5B'), canto: T('#D0A872'), clavo: T('#8A5E40') }; }
  function cartel(L, x, y, w, h, pie, op) {
    const M = maderas(), o = amb(O), esp = op && op.espera, lm = op && op.limite;
    [x + 7, x + w - 10].forEach(X => { L.r(X - 1, y - 3, 5, pie - y + 3, o).r(X, y - 2, 3, pie - y + 1, amb('#8A5E40')).r(X, y - 2, 1, pie - y + 1, amb('#B98355')); L.r(X - 2, pie, 7, 1, amb(TEMP.verde('#3A7043'))).p(X - 2, pie - 1, amb(TEMP.verde('#4F8D49'))).p(X + 4, pie - 1, amb(TEMP.verde('#92C25C'))); });
    L.r(x + 1, y, w - 2, h, o).r(x, y + 1, w, h - 2, o); L.r(x + 1, y + 1, w - 2, h - 2, M.canto).r(x + 1, y + 1, w - 2, 1, M.luz).r(x + 1, y + h - 2, w - 2, 1, M.som).r(x + w - 2, y + 2, 1, h - 3, M.som);
    L.r(x + 2, y + 2, w - 4, h - 4, M.cara); for (let j = 8; j < h - 5; j += 8) L.r(x + 2, y + 2 + j, w - 4, 1, M.veta);
    if (esp || lm) { const a = esp ? '#F4C04E' : '#D56252', b = esp ? '#A66A05' : '#86261B'; L.marco(x + 1, y + 1, w - 2, h - 2, a).r(x + 1, y + h - 2, w - 2, 1, b).r(x + w - 2, y + 2, 1, h - 3, b); if (esp) L.r(x + 2, y + 2, w - 4, h - 4, oscuro() ? '#3F321E' : mezcla(M.cara, '#FFE9A8', 0.55)); }
    else [[x + 2, y + 2], [x + w - 3, y + 2], [x + 2, y + h - 3], [x + w - 3, y + h - 3]].forEach(([i, j]) => L.p(i, j, M.clavo));
    TEMP.sobreTabla(L, x, y, w);
  }

  /* ── la atalaya ── */
  function atalaya(L, cx, ty, base, an) {
    const A = c => amb(c), x = cx - (an >> 1), alto = base - ty, G = K.GRANITO; K.torre(L, x, ty, an, alto, { semilla: 6, sillar: 8, musgo: 0.05 });
    const w = an - 6, n = Math.min(16, alto >> 2); for (let j = 0; j < n; j++) { const e = 1 + Math.floor(j / 3), Y = base - n + j; L.r(x + 3 - e - 1, Y, e + 1, 1, A(O)).r(x + 3 - e, Y, e, 1, A(j % 4 === 3 ? '#7A809A' : '#AEB3C4')); L.r(x + 3 + w, Y, e + 1, 1, A(O)).r(x + 3 + w, Y, e, 1, A(j % 4 === 3 ? '#5E6480' : '#7A809A')); }
    const imp = ty + 10 + Math.round((alto - 24) * 0.42); L.r(x + 2, imp, w + 2, 3, A(O)).r(x + 2, imp, w + 2, 2, A('#C9CDDA')).r(x + 2, imp + 1, w + 2, 1, A('#959BB2'));   // imposta
    const luz = !dia(); [[cx - 1, ty + 14]].concat(alto > 58 ? [[cx - 1, imp + 7]] : []).forEach(([X, Y], i) => { L.r(X - 2, Y - 1, 7, 9, A('#C9CDDA')).r(X - 1, Y, 5, 7, A(O)).r(X, Y + 1, 3, 5, luz ? '#FFD36B' : A('#3B4468')); if (luz) L.p(X + 1, Y + 2, '#FFF7D6'); });
    const px = cx - 5, py = base - 15; L.r(px - 1, py + 2, 13, 13, A('#C9CDDA')).r(px, py + 1, 11, 1, A('#C9CDDA')).r(px + 2, py - 1, 7, 2, A('#C9CDDA')).r(px, py + 3, 11, 12, A(O)).r(px + 1, py + 2, 9, 1, A(O)).r(px + 3, py + 1, 5, 1, A(O)).r(px + 1, py + 4, 9, 11, A('#8A5E40')).r(px + 2, py + 3, 7, 1, A('#8A5E40')); for (let i = 1; i < 9; i += 2) L.r(px + 1 + i, py + 4, 1, 11, A('#6B4630')); L.r(px + 1, py + 7, 9, 1, A('#5E6480')).p(px + 8, py + 9, A('#FFD978'));
    for (let j = 0; j < 24; j++) for (let i = 0; i < 9; i++) if (picadillo(i, j, 8) > 0.2 + Math.abs(i - 3) * 0.13 + (24 - j < 6 ? 0 : j < 9 ? 0.35 - j * 0.02 : 0)) L.p(x + an - 13 + i, base - 24 + j, A(picadillo(i, j, 3) > 0.55 ? '#5C9C55' : '#2F6A45'));  // hiedra
    return { imp };
  }
  function fuego(L, x, y, t, alto) { const k = quieto ? 3 : Math.floor(t / 110), C = ['#D7583A', '#F2994A', '#FFD36B', '#FFF6C8']; [[4, 1], [3, 0.8], [2, 0.58], [1, 0.32]].forEach(([r, f], n) => { for (let i = -r; i <= r; i++) { const h = Math.round(alto * f * (1 - Math.abs(i) / (r + 1)) * (0.75 + 0.5 * picadillo(i + 9, k, n))); L.r(x + i, y - h, 1, h + 1, C[n]); } }); if (!quieto) for (let i = 0; i < 3; i++) { const f = ((k + i * 5) % 14) / 14; L.p(x + Math.round(Math.sin(k * 0.7 + i * 2) * 3 + f * 4), y - alto - Math.round(f * 10), f < 0.5 ? '#FFD36B' : '#F2994A'); } }
  // Banderines de fiesta con el nombre del programa: cuelgan de una cuerda entre dos puntos
  function banderines(L, xa, ya, xb, yb, comba, op) {
    const n = 7, pasoB = 12, cuerda = x => { const f = (x - xa) / (xb - xa); return ya + (yb - ya) * f + Math.sin(f * Math.PI) * comba; }, ini = Math.round((xa + xb) / 2 - (n * pasoB - 2) / 2); for (let x = xa; x <= xb; x++) L.p(x, Math.round(cuerda(x)), amb('#5A4334'));
    [...'ATALAIA'].forEach((k, i) => { const X = ini + i * pasoB, Y = Math.round(cuerda(X + 5)), ai = i === 4 || i === 5, c = ai ? '#D9694A' : i & 1 ? '#F3E3BE' : '#FBF1DA', b = ai ? '#A64F35' : '#D3B98C', q = dia() ? 0 : noche() ? 0.45 : 0.3, T = z => mezcla(z, amb(z), q); L.r(X - 1, Y, 12, 13, T(O)).p(X - 1, Y + 12, 0).p(X + 10, Y + 12, 0); for (let j = 13; j < 16; j++) L.r(X + (j - 12), Y + j, 10 - 2 * (j - 12), 1, T(O)); L.r(X, Y + 1, 10, 11, T(c)).r(X, Y + 1, 10, 1, T(b)).r(X + 1, Y + 12, 8, 1, T(c)).r(X + 2, Y + 13, 6, 1, T(b)).r(X + 3, Y + 14, 4, 1, T(b)); L.texto(k, X + 2, Y + 4, ai ? '#FFF3DC' : '#4A2A3A'); });
  }

  /* ── mar adentro ── */
  function isla(L, x, w, alto, hz, c, d, s) { const A = k => amb(k, { d }), y = i => { const f = i / (w - 1); return hz - Math.round(alto * Math.pow(Math.sin(f * Math.PI), 0.75) * (0.62 + 0.38 * ruido(i / (w / 5), 1, s))); }; for (let i = 0; i < w; i++) { const Y = y(i); L.r(x + i, Y, 1, hz - Y + 1, A(c)).p(x + i, Y, A(mezcla(c, '#FFF2B0', 0.35))); for (let j = Y + 2; j < hz; j++) if (trama(x + i, j, (j - Y) / Math.max(4, alto) * 0.7)) L.p(x + i, j, A(mezcla(c, '#1D2A4A', 0.2))); if (picadillo(i >> 1, 3, s) > 0.3) L.p(x + i, hz + 1, A('#FFFFFF')); } return i => y(lim(i, 0, w - 1)); }
  function dorna(L, x, y, d) { const A = k => amb(k, { d }); L.r(x, y - 2, 11, 2, A('#7A3E30')).r(x + 1, y, 9, 1, A('#4A2A3A')).r(x, y - 3, 1, 1, A('#7A3E30')).r(x + 10, y - 3, 1, 1, A('#7A3E30')).r(x + 5, y - 13, 1, 11, A('#4A2A3A')); for (let j = 0; j < 9; j++) L.r(x + 6, y - 12 + j, 1 + Math.round(j * 0.55), 1, A('#F6EBD2')).r(x + 4 - Math.round(j * 0.35), y - 11 + j, Math.round(j * 0.35), 1, A('#E0CFAE')); }

  /* ── la gaviota mensajera ── 15 × 9 con carta en las patas */
  const GAV = { vuela: [['.w.......w.....', '.gw.....wg.....', '..gww.wwg......', '...gwwwwwwo....', '....wwwwwwbb...', '.....gwwg......'], ['...............', 'www.....www....', '.gwwwwwwwg.....', '...gwwwwwwo....', '....wwwwwwbb...', '.....gwwg......'], ['...............', '...............', '..wwwwwwww.....', 'gwwgwwwwwwo....', 'gg..wwwwwwbb...', '.....gwwg......']], posada: ['....www..', '...wwow..', '...wwwbb.', '.wwwww...', 'ggwwww...', '.gggw....', '...b.....'] };
  function gaviota(L, x, y, t, op) {
    const pal = { w: amb('#FFFFFF'), g: amb('#9FB0C8'), o: amb(O), b: amb('#F2A63B') }, f = [0, 1, 2, 1][quieto ? 0 : Math.floor(t / 130) % 4], B = K.lienzo(19, 15);
    if (op.posada) { B.filas(GAV.posada, pal, 5, 3, { espejo: op.izq }).contorno(amb(O)); return L.copiar(B, x - 9, y - 10); }
    if (op.carta) { const X = op.izq ? 10 : 3, T = c => mezcla(c, amb(c), 0.35); B.r(X, 8, 6, 4, T('#FFF6DC')).p(X, 8, T('#D3B98C')).p(X + 5, 8, T('#D3B98C')).p(X + 1, 9, T('#D3B98C')).p(X + 4, 9, T('#D3B98C')).r(X + 2, 9, 2, 2, T('#C4442E')); }
    B.filas(GAV.vuela[f], pal, 2, 2, { espejo: op.izq }).contorno(amb(O)); L.copiar(B, x - 9, y - 6);
  }
  function pajaro(L, x, y, t, f) { const c = amb('#FFFFFF'), k = [0, 1, 2, 1][quieto ? f % 3 : Math.floor(t / 240 + f) % 4]; L.p(x, y, c); if (k === 0) L.p(x - 1, y - 1, c).p(x + 1, y - 1, c).p(x - 2, y - 2, c).p(x + 2, y - 2, c); else if (k === 1) L.r(x - 2, y - 1, 2, 1, c).r(x + 1, y - 1, 2, 1, c).p(x - 3, y, c).p(x + 3, y, c); else L.r(x - 2, y, 5, 1, c).p(x - 3, y + 1, c).p(x + 3, y + 1, c); }
  // Humo: trabajar se ve de lejos. Bolas que nacen pequeñas, crecen, se tuercen con el viento y se deshacen en trama
  function humo(L, x, y, t, n, op) {
    const C = noche() ? ['#A9B0D6', '#7F88B8', '#5C6699'] : dia() ? ['#FFFFFF', '#E3E8EC', '#B9C3CE'] : ['#FFE6CF', '#E9B9AE', '#B98795'], N = 5 + n, alto = (op && op.alto) || 24, vi = (op && op.viento) || 13, gr = alto < 14 ? 2 : 3, k = quieto ? 0.37 : t / 4200;
    for (let i = N - 1; i >= 0; i--) { const f = (k + i / N) % 1, r = Math.min(gr, f < 0.12 ? 1 : f < 0.32 ? 2 : f < 0.8 ? 3 : 2), X = Math.round(x + (alto < 14 ? f : f * f) * vi + Math.sin(f * 7 + i) * 1.4), Y = Math.round(y - f * alto), op = f > 0.62 ? 1 - (f - 0.62) / 0.42 : 1; for (let j = -r; j <= r; j++) for (let m = -r; m <= r; m++) { if (m * m + j * j > r * r + 0.8 || !trama(X + m, Y + j, op)) continue; const l = m + j * 1.4; L.p(X + m, Y + j, l < -r * 0.3 ? C[0] : l < r * 0.9 ? C[1] : C[2]); } }
  }
  // Halo de luz tramado, en cuatro pasos y sin aro; fuera(i) = píxeles que no toca (los carteles)
  function halo(L, cx, cy, rx, ry, c, fuerza, fuera) {
    const n = parseInt(c.slice(1), 16), R = n >> 16, G = (n >> 8) & 255, B = n & 255; for (let y = Math.max(0, cy - ry); y <= Math.min(L.h - 1, cy + ry); y++) for (let x = Math.max(0, cx - rx); x <= Math.min(L.w - 1, cx + rx); x++) {
      const d = Math.sqrt(((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2); if (d >= 1) continue; const q = (1 - d) * 4.4, b = Math.floor(q), paso = Math.min(4, b + (trama(x, y, q - b) ? 1 : 0)); if (!paso) continue; const i = y * L.w + x, v = L.px[i]; if (!v || (fuera && fuera[i])) continue;
      const f = fuerza * paso / 4 * 0.8, r = v & 255, g = (v >> 8) & 255, z = (v >> 16) & 255; L.px[i] = (0xFF000000 | (Math.round(z + (B - z) * f) << 16) | (Math.round(g + (G - g) * f) << 8) | Math.round(r + (R - r) * f)) >>> 0; }
  }
  // Palleiro: el montón de paja en cono alrededor de un palo
  function palleiro(L, x, y, e) { const A = c => amb(c), h = Math.round(20 * (e || 1)), r = Math.round(8 * (e || 1)); L.r(x, y - h - 4, 1, 6, A('#6B4630')); for (let j = 0; j <= h; j++) { const f = j / h, a = Math.max(1, Math.round(r * Math.pow(f, 0.7) * (f > 0.88 ? 1 - (f - 0.88) * 1.6 : 1))), Y = y - h + j; L.r(x - a - 1, Y, 2 * a + 3, 1, A(O)); for (let i = -a; i <= a; i++) { const n = picadillo(i + 20, Y >> 1, 5), u = i / a; L.p(x + i, Y, A(u < -0.35 ? (n > 0.6 ? '#F7E29A' : '#E9C766') : u < 0.45 ? (n > 0.7 ? '#C99A3E' : '#DDB553') : n > 0.6 ? '#A97B2E' : '#BE9040')); } } L.r(x - r, y + 1, 2 * r + 1, 1, A(O)); [0.35, 0.66].forEach(f => { const a = Math.round(r * Math.pow(f, 0.7)), Y = y - h + Math.round(h * f); L.r(x - a, Y, 2 * a + 1, 1, A('#A97B2E')); }); }
  // La vaca rubia de la aldea: pasta de día y de noche se recoge
  const VACA = ['..oooooooooo..........', '.ohhhhhhhhhhoo........', 'o.occccccccccco..w.w..', 'o.occcccccccccoo.owo..', 'o.occccccccccccooccco.', '..occccccccccccccceco.', '..ocsccccsccooccccccco', '..osoo.ososo.occcccwwo', '..oso..ososo..oocwwwo.', '..oso..ososo....oooo..', '..ooo..ooooo..........'];
  function vaca(L, x, y, espejo) { L.filas(VACA, { o: amb(O), c: amb('#D08F52'), h: amb('#EDB67A'), s: amb('#A86C3A'), w: amb('#F6E3C8'), e: amb(O) }, x, y - 11, { espejo }); }

  function grafica(c, serie, w, h, op) {
    const v = c.historial[serie], tk = DIORAMA.tokens.colors, sep = v.length < 20 ? 1 : 0; const cv = K.dibujo(w, h, L => { const T = oscuro() ? 1 : 0, col = k => tk[k][T] || tk[k][0], y = p => h - 1 - Math.round(p / 100 * (h - 2)); if (!op || !op.lisa) [25, 50, 75, 100].forEach(p => { for (let x = 0; x < w; x += 4) L.p(x, y(p), col(p === 100 ? 'texto-tenue' : 'tarjeta-marco')); }); L.r(0, h - 1, w, 1, col('texto-tenue'));
      v.forEach((p, i) => { const x0 = Math.floor(i * w / v.length), x1 = Math.floor((i + 1) * w / v.length), n = DATOS.nivel(p); if (p > 0) L.r(x0, y(p), x1 - x0 - sep, h - 1 - y(p), col('uso-' + n + '-medio')).r(x0, y(p), x1 - x0 - sep, 1, col('uso-' + n + '-alto')); }); });
    cv.setAttribute('role', 'img'); cv.setAttribute('aria-label', (serie === 'corto' ? 'Uso de la ventana de 5 h en las últimas 24 h' : 'Uso semanal en los últimos 14 días') + ', ' + c.nombre); return cv;
  }
  // Luciérnagas: solo de noche, pocas y a su aire
  function luciernagas(L, x0, y0, w, h, t) { const n = Math.max(4, Math.round(w * h / 1500)), az = azar(12); for (let i = 0; i < n; i++) { const X = x0 + az() * w, Y = y0 + az() * h, f = az() * 6.28, k = quieto ? i * 1.9 : t / 1300 + f; if (Math.sin(k) < 0.1) continue; const x = Math.round(X + Math.sin(k * 0.6 + f) * 5), y = Math.round(Y + Math.cos(k * 0.5) * 3); L.p(x, y, '#F4FF9E'); if (Math.sin(k) > 0.75) L.p(x + 1, y, '#8FA85E').p(x - 1, y, '#8FA85E').p(x, y - 1, '#8FA85E').p(x, y + 1, '#8FA85E'); } }

  const frio = f => (L, x, y, ...o) => TEMP.nevar(L, x, y, (B, X, Y) => f(B, X, Y, ...o), { w: 90, h: 60 });          // lo mismo, con su nieve si es época
  const arbol = (L, x, y, r, op) => TEMP.nevar(L, x, y, (B, X, Y) => K.arbol(B, X, Y, r, Object.assign({ semilla: x + 1, c: TEMP.copa() }, op)), { w: r * 5, h: r * 5, d: op && op.d });
  const pino = (L, x, y, h, op) => TEMP.nevar(L, x, y, (B, X, Y) => K.pino(B, X, Y, h, Object.assign({ c: TEMP.pinocha() }, op)), { w: h + 8, h: h + 14, d: op && op.d });
  // Letrero que cuelga de un brazo de hierro: (x, y) = donde sale el brazo de la pared; (w, h) = la tabla. Devuelve la esquina de la tabla
  function letrero(L, x, y, w, h, espera) {
    const o = amb(O), M = maderas(), X = x + 4, Y = y + 5; L.r(x, y, w + 3, 2, o).r(x, y, w + 2, 1, amb('#6C7290')).p(x + w + 3, y - 1, o).r(x, y + 2, 2, 4, o).p(x + 2, y + 2, o).p(x + 2, y + 3, o); [X + 4, X + w - 6].forEach(i => L.r(i, y + 2, 1, 3, o).r(i + 1, y + 2, 1, 3, amb('#8B93A8')));
    L.r(X + 1, Y, w - 2, h, o).r(X, Y + 1, w, h - 2, o).r(X + 1, Y + 1, w - 2, h - 2, espera ? '#F4C04E' : M.canto).r(X + 2, Y + 2, w - 4, h - 4, espera ? (oscuro() ? '#3F321E' : mezcla(M.cara, '#FFE9A8', 0.55)) : M.cara); if (TEMP.nieva()) L.r(x, y - 1, w + 3, 1, amb(TEMP.NIEVE[0])); return [X, Y];
  }

  return { grafica, luciernagas, letrero, arbol, pino, O, lim, suave, ruido, PASTO, hierba, bancal, camino, senda, escalera, hortensia, brezo, tiesto: frio(tiesto), lena: frio(lena), barril: frio(barril), horreo: frio(horreo), pozo: frio(pozo), tendal, gato, farola: frio(farola), pizarra, casa, farolEspera, humo, halo, vaca, palleiro: frio(palleiro), pajaro, cartel, maderas, atalaya, fuego, banderines, isla, dorna, gaviota, get AZUL() { return TEMP.flor('AZUL', AZUL); }, get ROSA() { return TEMP.flor('ROSA', ROSA); }, TOJO, BREZO, oscuro, noche, dia };
})();

/* ═════════ La ventana: reparto de la ladera, escena, carteles (HTML) y tablón ═════════ */
(() => {
  const { el, esc, glifo } = UI, { amb, mezcla, picadillo, azar, quieto, lienzo, int } = K, { lim, suave, ruido } = AL, q = new URLSearchParams(location.search);
  let elegida = DATOS.ORDEN.includes(q.get('elegida')) ? q.get('elegida') : null, encima = null;
  const pxa = () => K.Pventana() / (window.devicePixelRatio || 1);                                    // px de CSS que mide un píxel de arte
  const pui = () => { const d = window.devicePixelRatio || 1; return Math.max(1, Math.round(2 * d)) / d; };   // y uno de interfaz (el de K.dibujo)

  /* Cada casa, distinta y de la misma familia. cerca = lo que tiene al lado (lo pequeño siempre; lo grande, si cabe) */
  const CASAS = {
    trabajo1: { tipo: 'aguas', s: 3, pint: ['#4B8F74', '#35705A', '#7DB89A'], chim: 1, musgo: 0.1, flor: 'azul', chico: 'lena', grande: 'horreo' },
    trabajo2: { tipo: 'hastial', s: 8, enc: true, pint: ['#4C78B8', '#365A93', '#83A8DC'], chim: -1, flor: 'rosa', chico: 'tiestos', grande: 'pozo' },
    personal: { tipo: 'aguas', s: 5, pint: ['#8A68A8', '#6A4C88', '#B694CE'], chim: 1, buhardilla: true, hiedra: true, gato: true, flor: 'brezo', chico: 'tiestos', grande: 'tendal' },
    google: { tipo: 'cupula', s: 11, pint: ['#3F6FB5', '#2C5190', '#7BA3DE'], flor: 'azul', chico: 'barril', grande: 'pino' },
    laboratorio: { tipo: 'aguas', s: 6, enc: true, pint: ['#B9503F', '#8E3A30', '#DE8069'], chim: -1, buhardilla: true, flor: 'tojo', chico: 'barril', grande: 'horreo' },
    docencia: { tipo: 'hastial', s: 4, pint: ['#D09A3A', '#A67424', '#EFC26A'], chim: 1, campana: true, flor: 'rosa', chico: 'tiestos', grande: 'arbol' },
    proyectos: { tipo: 'aguas', s: 9, pint: ['#3F8A96', '#2C6873', '#7ABAC2'], chim: -1, musgo: 0.22, hiedra: true, flor: 'brezo', chico: 'lena', grande: 'arbol' },
    equipo: { tipo: 'cupula', s: 13, c: ['#9AD0B8', '#63A892', '#458473', '#336457'], pint: ['#5B6FA8', '#43548A', '#8E9FD0'], flor: 'tojo', chico: 'lena', grande: 'pino' }
  };
  const estCasa = c => (c.estadoApp === 'cerrada' ? 'cerrada' : c.estadoApp === 'segundo' && !c.sesiones.length ? 'segundo' : 'abierta');

  /* ── lo que dice cada cartel ── */
  function estadoTxt(c, corto) {
    const e = DATOS.estado(c), n = DATOS.cuantas(c, 'espera'), t = DATOS.cuantas(c, 'trabajando');
    if (e === 'espera') return '<span class="ficha">' + glifo('ficha-espera') + '<span>' + (n > 1 ? n + ' te esperan' : 'Te espera') + '</span></span>';
    if (e === 'limite') return '<span class="ficha limite">' + glifo('ficha-limite') + '<span>' + (corto ? 'Límite ' : 'Límite hasta las ') + c.limite + '</span></span>';
    if (e === 'trabajando') return '<span class="est trab ' + c.app + '">' + glifo(c.app === 'antigravity' ? 'arco' : 'trabajando') + (t > 1 ? t + ' trabajando' : 'Trabajando') + '</span>';
    return '<span class="est">' + (e === 'libre' ? glifo('libre') + 'Libre' : e === 'duerme' ? 'En segundo plano' : 'Cerrada') + '</span>';
  }
  const TXT = s => (s.estado === 'espera' ? (s.pide === 'permiso' ? 'pide permiso' : 'te pregunta') : s.estado === 'libre' ? 'libre' : s.estado === 'terminado' ? 'terminó' : DATOS.hace(s.hace));
  const GLI = (s, c) => glifo(s.estado === 'trabajando' && c.app === 'antigravity' ? 'arco' : s.estado);
  const linea = (s, c, mas) => '<span class="ses ' + s.estado + ' ' + c.app + '"><span class="g">' + GLI(s, c) + '</span><span class="t">' + esc(s.titulo) + '</span><span class="c">' + TXT(s) + (mas ? '<i title="' + UI.plural(mas, 'sesión más', 'sesiones más') + '">+' + mas + '</i>' : '') + '</span></span>';
  const doble = (s, c, junto) => (junto ? '<span class="ses ' + s.estado + ' ' + c.app + '"><span class="g">' + GLI(s, c) + '</span><span class="t dos">' + esc(s.titulo) + '</span><span class="mas"><span class="c">' + TXT(s) + '</span> · ' + esc(s.carpeta) + '</span></span>' : linea(s, c).replace(/<\/span>$/, '<span class="mas">' + esc(s.carpeta) + ' · desde las ' + s.empezo + '</span></span>'));
  // Lo último que pasó en la cuenta: llena el cartel de quien tiene pocas sesiones
  const GB = { terminado: 'terminado', empieza: 'trabajando', respondida: 'terminado', reinicio: 'reinicio', uso: 'atencion', limite: 'critico', segundo: 'libre', libre: 'libre', espera: 'espera' };
  const antes = (c, lista, n) => lista.filter(b => b.cuenta === c.id && !c.sesiones.some(s => b.texto.includes(s.titulo))).slice(0, n).map(b => '<span class="ses pasado"><span class="g">' + glifo(GB[b.tipo]) + '</span><span class="t">' + esc(b.texto[0].toUpperCase() + b.texto.slice(1)) + '</span><span class="c">' + (b.dia === 'ayer' ? 'ayer' : b.hora) + '</span></span>').join('');
  const VACIO = { duerme: 'Sin sesiones: está durmiendo', cerrada: 'Sin sesiones' };
  // Alto del contenido de un cartel, en px de CSS (el mismo que reserva la hoja de estilos)
  const MED = { nombre: 20, estado: 24, sesion: 18, mas: 16, hueco: 6, fila: 18 };
  function medirLado(c, css, max, p) {
    const s = UI.orden(c), junto = css < 230; let n = s.length, h = 0; const marco = 4 * p + 7, de = k => marco + MED.nombre + MED.estado + (k ? k * (MED.sesion + MED.mas) + (k < s.length ? MED.mas : 0) : MED.sesion) + MED.hueco + 2 * MED.fila; while (n > 1 && de(n) > max) n--; h = de(n); const alto = 25 + Math.ceil(21 * pui()), g = h + alto <= max; return { n, junto, graf: g, h: h + (g ? alto : 0) };
  }

  // Cartel alto (una fila de casas): cuántas sesiones caben, y cuánto mide sin gráfica
  function medirAlto(c, css, max, p) {
    const s = UI.orden(c), marco = 4 * p + 12, de = k => marco + 22 + (k ? k * (MED.sesion + MED.mas) + (k < s.length ? MED.mas : 0) : MED.sesion) + MED.hueco + 2 * MED.fila; let n = s.length; while (n > 1 && de(n) > max) n--; return { n, junto: css < 236, h: de(n), libre: k => k - de(n) };
  }

  /* ── reparto: todo en píxeles de arte ── */
  function plan(w, hv, cs, p) {
    const n = cs.length, tabW = lim(Math.round(w * 0.225), 88, 126), tx = w - tabW - 3, W = tx - 2, pasU = W > 460 ? 30 : W > 400 ? 22 : 14, colsU = Math.max(2, n), cwU = Math.floor((W - pasU) / colsU), una = n <= 4 && cwU >= 78 && cwU * p >= 228 && hv >= 232, lado = n <= 4 && !una, D = { w, tabW, tx, W, lado, una, casas: [], G: [] };
    let cols, pas, cw, filas;
    if (una) { cols = colsU; pas = pasU; } else if (lado) { cols = 2; pas = W > 420 ? 30 : W > 320 ? 18 : 8; } else { cols = W >= 4 * 78 + 14 && (W - 14) / 4 * p > 246 ? 4 : W >= 3 * 80 + 8 ? 3 : 2; pas = W > 460 ? 30 : 14; }
    cw = Math.floor((W - pas) / cols); filas = Math.ceil(n / cols); const antes = cols >= 3 ? 2 : 1, xCol = i => i * cw + (i >= antes ? pas : 0) + 1; D.cc = antes * cw + (pas >> 1) + 1; D.pas = pas; D.filas = filas;
    if (lado) {
      const pie = hv > 300 ? 28 : hv > 260 ? 23 : 11; D.cima = Math.round(hv * (hv < 260 ? 0.35 : 0.335)); const g0 = D.cima + lim(Math.round(hv * 0.25), 58, 82), g1 = hv - pie; D.h = Math.max(hv, g0 + 70 + pie); D.G = filas > 1 ? [g0, D.h - pie] : [Math.round((g0 + g1) / 2)];
      const m = cw >= 160 ? 8 : 6, ala = cw >= 200 ? 18 : cw >= 165 ? 13 : 0, casaW = 56 + 2 * m + ala, corto = cw < 160, junta = corto ? -1 : 8, cartW = Math.min(cw - casaW - junta - 2, Math.max(105, Math.ceil(300 / p))), alto = (D.G[1] || D.h) - D.G[0] - (hv < 260 ? 8 : 24);
      cs.forEach((c, i) => { const f = i >> 1, col = i & 1, x0 = xCol(col), casaDentro = f % 2 === 0, casaDer = col === 0 ? casaDentro : !casaDentro, hueco = Math.max(0, cw - casaW - cartW - junta - 2), dy = [[5, -2], [-2, 3]][f % 2][col] * (hv < 260 ? 0.5 : 1) | 0, g = D.G[f] + dy;
        const fuera = Math.round(hueco * 0.86), sep = hueco - fuera, x1 = col === 0 ? x0 + fuera : x0, md = medirLado(c, cartW * p, alto * p, p), ch = Math.ceil(md.h / p);
        const casaX = casaDer ? x1 + cartW + sep + junta : x1 + 3, cartX = casaDer ? x1 : casaX + casaW + sep + junta, alaLado = casaDer ? -1 : 1;
        D.casas.push({ c, i, fila: f, g, m, ala, alaLado: -alaLado, cx: casaX + (-alaLado < 0 ? ala : 0) + m + 28, casaX, casaW, corto, farol: corto ? (casaDentro ? -alaLado : 0) : alaLado, cart: { x: cartX, y: g + 1 - ch, w: cartW, h: ch, md, css: cartW * p }, libreX: col === 0 ? x0 : x1 + casaW + sep + junta + cartW + 3, hueco: fuera, lado: col === 0 ? -1 : 1 }); });
    } else if (una) {
      const pie = hv >= 320 ? 20 : hv >= 270 ? 14 : 9, m = 8, ala = cw >= 130 ? 18 : cw >= 112 ? 16 : 0, casaW = 72 + ala, cartW = Math.min(cw - 4, 136), css = cartW * p, GR = 24 + Math.ceil(21 * pui()), mide = max => cs.map(c => medirAlto(c, css, max, p)), alto = max => Math.max(...mide(max).map(z => z.h));
      let piso = 26, base = 82 + 88; if (hv - pie - base < Math.ceil((alto(1e4) + 24) / p) && hv - pie - base < 84) { piso = 0; base = 82 + 59; }                      // sin altura para dos pisos, casas bajas
      const max = (hv - pie - base) * p, md = mide(max), nec = Math.max(...md.map(z => z.h)), graf = nec + GR <= max, sobra = Math.max(0, max - nec - (graf ? GR : 0)), ch = Math.min(hv - pie - base, Math.ceil((nec + (graf ? GR + Math.min(sobra * 0.4, 24 * pui()) : 0)) / p)), g0 = hv - pie - ch;
      D.h = hv; D.G = [g0]; D.alto = ch; D.piso = piso; D.cima = g0 - (piso ? 88 : 59); const DY = [4, -3, 0, 3];
      cs.forEach((c, i) => { const x0 = xCol(i), dentro = i < antes ? 1 : -1, jx = Math.round((cw - casaW - 8) / 2 * [0.4, -0.3, 0.3, -0.4][i % 4]), casaX = x0 + Math.round((cw - casaW) / 2) + jx, alaLado = i % 3 === 1 ? 1 : -1, g = g0 + DY[i % 4];
        const h = ch - DY[i % 4], z = md[i], hueco = h * p - z.h, ag = graf ? Math.floor((hueco - 24) / pui()) : 0;
        D.casas.push({ c, i, fila: 0, g, m, ala, alaLado, piso, cx: casaX + (alaLado < 0 ? ala : 0) + m + 28, casaX, casaW, farol: dentro, cart: { x: x0 + Math.round((cw - cartW) / 2), y: g + 1, w: cartW, h, css, md: { n: z.n, junto: z.junto, ag: lim(ag, 0, 34), hueco } }, x0, cw, hueco: 0, lado: -dentro }); });
    } else {
      const amplio = hv >= 318, ch = Math.ceil(((amplio ? 79 : 61) + 4 * p) / p), cabe = (g, s) => g + (filas - 1) * (57 + ch + s) + ch + 9 <= hv, prieto = !cabe(145, 18) && cabe(131, 13), g0min = prieto ? 131 : 145, paso0 = 57 + ch + (prieto ? 13 : cabe(145, 18) ? 18 : 34), need = g0min + (filas - 1) * paso0 + ch + 9, extra = Math.max(0, hv - need); D.h = Math.max(hv, need); D.amplio = amplio; D.alto = ch;
      const g0 = g0min + Math.round(extra * (filas > 1 ? (extra < 30 ? 0.2 : 0.45) : 0.7)), paso = paso0 + (filas > 1 ? Math.round(extra * (extra < 30 ? 0.7 : 0.38) / (filas - 1)) : 0); for (let f = 0; f < filas; f++) D.G.push(g0 + f * paso); D.cima = g0 - 59;
      const m = 8, ala = cw >= 112 ? 16 : 0, casaW = 72 + ala, cartW = Math.min(cw - 4, 110), DY = [[4, -4, -1, 3], [-3, 3, -2, 4], [3, -2, 4, -1]];
      cs.forEach((c, i) => { const f = Math.floor(i / cols), col = i % cols, x0 = xCol(col), g = D.G[f] + DY[f % 3][col], dentro = col < antes ? 1 : -1, slack = cw - casaW - 8, jx = Math.round(slack / 2 * [0.5, -0.4, 0.3, -0.5][(i * 3 + f) % 4]), casaX = x0 + Math.round((cw - casaW) / 2) + jx, alaLado = i % 3 === 1 ? 1 : -1;
        D.casas.push({ c, i, fila: f, g, m, ala, alaLado, cx: casaX + (alaLado < 0 ? ala : 0) + m + 28, casaX, casaW, farol: cw < 84 && col !== antes - 1 && col !== antes ? 0 : dentro, cart: { x: x0 + Math.round((cw - cartW) / 2), y: g + 1, w: cartW, h: ch, css: cartW * p }, x0, cw, hueco: 0, lado: -dentro }); });
    }
    D.hz = Math.round(D.cima * 0.72); D.altoTorre = lim(D.cima - 38, 36, una ? 104 : 84); D.anchoTorre = lim(Math.round(D.altoTorre * 0.8), 42, 56); D.ty = D.cima - D.altoTorre; D.tcx = D.cc;
    // El suelo de cada fila ondula: pasa por el pie de cada casa
    D.suelo = (f, x) => { const P = D.casas.filter(k => k.fila === f).map(k => [k.cx, k.g]).sort((a, b) => a[0] - b[0]); if (!P.length) return D.G[f]; if (x <= P[0][0]) return P[0][1]; for (let i = 1; i < P.length; i++) if (x < P[i][0]) { const u = suave((x - P[i - 1][0]) / (P[i][0] - P[i - 1][0])); return Math.round(P[i - 1][1] + (P[i][1] - P[i - 1][1]) * u); } return P[P.length - 1][1]; };
    D.fondo = (f, x) => D.suelo(f, x) - (lado ? 40 : 33) + Math.round((ruido(x / 34, f, 31) - 0.5) * 7);
    const A = lado ? 26 : 22, s = Math.max(60, W * 0.19); D.colina = x => D.cima + Math.round((1 - Math.exp(-(((x - D.tcx) / s) ** 2))) * A + (ruido(x / 22, 2, 17) - 0.5) * 5 * Math.min(1, Math.abs(x - D.tcx) / 40));
    D.camino = y => { const f = (y - D.cima) / Math.max(1, D.G[0] - D.cima); return y < D.G[0] ? D.tcx + Math.sin(f * Math.PI * 1.9) * (lado ? 13 : 7) * (1 - f * 0.35) * Math.sin(Math.min(1, f) * Math.PI) : D.cc + Math.sin((y - D.G[0]) / 24) * Math.min(4, pas / 8); };
    return D;
  }

  /* ── la ladera, quieta ── */
  const MAR = { dia: ['#8CCBE0', '#5FB0D2', '#3F93C0', '#2F7BAA', '#266892'], atardecer: ['#F2A77E', '#C97C86', '#8E5A86', '#5E4476', '#41345F'], noche: ['#3C4F8C', '#2B3A72', '#1F2B5B', '#172148', '#111938'] };
  function pintarFijo(L, D) {
    const { w, h } = L, H = K.hora(), halos = [], hzFin = D.cima + 34; D.halos = halos; D.vivos = [];
    /* cielo y mar */
    K.cielo(L, 0, 0, w, D.hz + 1); const soloCielo = L.px.slice(); D.astro = Math.round(D.W * (D.W > 420 ? 0.79 : 0.8));
    if (H === 'noche') K.luna(L, D.astro, Math.round(D.hz * 0.36), 9); else K.sol(L, D.astro, H === 'dia' ? Math.round(D.hz * 0.34) : D.hz - 6, H === 'dia' ? 9 : 11);
    [[0.1, 0.72, 2, 4], [0.3, 0.3, 2, 9], [0.62, 0.66, 1, 2], [0.93, 0.7, 2, 14], [1.18, 0.42, 3, 6]].forEach(([x, y, n, s]) => K.nube(L, Math.round(D.W * x), Math.round(D.hz * y), n, s));
    L.franjas(0, D.hz, w, hzFin - D.hz, MAR[H], { trama: 0.45 }); const soloMar = L.px.slice();
    D.aparte = Math.abs(D.W * 0.665 - D.tcx) < (D.anchoTorre >> 1) + 74 ? 0.19 : 0;   // si la torre o su letrero caen delante del faro, el faro y los pájaros se van al otro lado
    const xF = Math.round(D.W * (0.61 + D.aparte)), faro = AL.isla(L, xF, Math.round(D.W * 0.2), 9, D.hz, '#6E9A86', 0.55, 5), fx = xF + Math.round(D.W * 0.055), fy = faro(Math.round(D.W * 0.055)); AL.isla(L, Math.round(D.W * 0.04), Math.round(D.W * 0.24), 15, D.hz, '#5E9070', 0.5, 9); AL.isla(L, Math.round(D.W * 0.9), Math.round(D.W * 0.5), 20, D.hz, '#5E9070', 0.42, 3); AL.isla(L, Math.round(D.W * 0.23), Math.round(D.W * 0.12), 7, D.hz, '#6E9A86', 0.62, 7);
    L.r(fx - 1, fy - 9, 4, 10, amb('#EFEBE4', { d: 0.1 })).r(fx + 2, fy - 9, 1, 10, amb('#A9B0C4', { d: 0.1 })).r(fx - 2, fy - 8, 1, 9, amb('#6C7290', { d: 0.3 })).r(fx + 3, fy - 8, 1, 9, amb('#6C7290', { d: 0.3 })).r(fx - 1, fy - 7, 4, 2, amb('#C4543C', { d: 0.1 })).r(fx - 1, fy - 3, 4, 2, amb('#C4543C', { d: 0.1 })).r(fx - 2, fy - 10, 6, 1, amb('#3A4468', { d: 0.15 })).r(fx - 1, fy - 13, 4, 1, amb('#3A4468', { d: 0.15 })).r(fx - 1, fy - 12, 4, 2, amb('#C9D6E6', { d: 0.1 })); D.faro = [fx, fy - 11];
    AL.dorna(L, D.lado ? D.tcx - (D.anchoTorre >> 1) - 72 : Math.round(D.W * 0.33), D.hz + 11, 0.18); if (D.W > 300) { const X = Math.round(D.W * 0.7), Y = D.hz + 6; L.r(X, Y - 1, 5, 1, amb('#4A2A3A', { d: 0.3 })).r(X + 2, Y - 6, 1, 5, amb('#F6EBD2', { d: 0.3 })).r(X + 3, Y - 4, 1, 3, amb('#E0CFAE', { d: 0.3 })); }

    /* tierra: en un lienzo aparte, para saber dónde quedan a la vista el cielo y el mar */
    const T = lienzo(w, h), tcx = D.tcx, yB = f => x => D.fondo(f, x), finTierra = x => (D.filas > 1 ? D.fondo(1, x) : h);
    [[0.02, 20], [0.075, 26], [0.13, 17], [0.9, 18], [0.96, 25], [1.04, 21], [1.12, 27], [1.2, 19]].forEach(([f, a]) => { const x = Math.round(D.W * f); AL.pino(T, x, D.colina(x) + 4, a, { d: 0.24 }); });
    AL.hierba(T, 0, w, D.colina, x => D.fondo(0, x) + 2, { d: 0.2, s: 3, matas: 0.35, hondo: 5 });
    for (let i = 0; i < D.W / 26; i++) { const x = Math.floor(picadillo(i, 1, 77) * w); if (Math.abs(x - tcx) > 34) { const y = D.colina(x) + 5 + Math.floor(picadillo(i, 2, 77) * 9); AL.brezo(T, x, y, [AL.TOJO, AL.BREZO][i & 1], 7, 0.2); } }
    [[-0.13, 9], [0.12, 8]].forEach(([f, r], i) => { if (i && TEMP.es('navidad')) return; const x = Math.round(tcx + f * D.W); AL.arbol(T, x, D.colina(x) + 6, r, { d: 0.18, semilla: 5 + i }); });
    // Adornos grandes de temporada: solo donde no los tape una casa
    const libre = (x0, x1, y0, y1) => D.casas.every(k => { const a = k.casaX - 5, b = k.casaX + k.casaW + 5, arr = k.g - (k.piso ? 92 : 62); return x1 < a || x0 > b || y1 < arr || y0 > k.g; }) && D.casas.every(({ cart: c }) => x1 < c.x || x0 > c.x + c.w || y1 < c.y - 4 || y0 > c.y + c.h);
    if (TEMP.nieva()) { const S = [[tcx - (D.anchoTorre >> 1) - 17, 11], [tcx + (D.anchoTorre >> 1) + 40, 12], [D.cc + 17, D.G[0] - D.cima - 4], [D.cc - 17, D.G[0] - D.cima - 4]].map(([X, dy], i) => [Math.round(X), (i < 2 ? D.colina(X) : D.cima) + dy]).find(([X, Y]) => X > 8 && X < D.W - 10 && libre(X - 8, X + 8, Y - 20, Y)); if (S) D.muneco = S; }
    if (TEMP.es('navidad')) D.abeto = [tcx + (D.anchoTorre >> 1) + 9, 0, Math.min(36, D.altoTorre - 30)];
    const at = AL.atalaya(T, tcx, D.ty, D.cima + 5, D.anchoTorre); D.imp = at.imp; TEMP.corona(T, tcx, D.cima - 7); if (D.abeto) { D.abeto[1] = D.cima + 4; TEMP.abeto(T, ...D.abeto); } AL.brezo(T, tcx - (D.anchoTorre >> 1) - 5, D.cima + 6, AL.TOJO, 8, 0.1); AL.brezo(T, tcx + (D.anchoTorre >> 1) - 6, D.cima + 6, AL.BREZO, 9, 0.1);
    /* bancales: de lejos a cerca */
    const wCam = lim(D.pas - 4, 8, 14), paso = x => Math.abs(x - D.cc) < wCam / 2 + 4;
    for (let f = 0; f < D.filas; f++) {
      const sig = f + 1 < D.filas ? x => D.fondo(f + 1, x) + 2 : () => h, d = D.filas > 1 ? [0.1, 0.03, 0][f] : 0.04, alto = f ? 8 : 5;
      AL.hierba(T, 0, w, x => D.fondo(f, x) + (f ? alto : 0), sig, { d, s: 11 + f * 6 }); AL.bancal(T, 0, w, x => D.fondo(f, x), alto, { d: d + (f ? 0 : 0.06), s: 3 + f, hueco: f ? x => Math.abs(x - D.cc) < wCam / 2 + 1 : paso });
      if (!f) AL.camino(T, D.cima + 5, Math.min(h, D.G[0] + 2), D.camino, 6, wCam - 1, { d0: 0.2 }); else { AL.camino(T, D.G[f - 1], D.fondo(f, D.cc) + 2, D.camino, wCam - 1, wCam, { d0: 0.08 }); AL.escalera(T, D.cc, D.fondo(f, D.cc), wCam, 4, d); AL.camino(T, D.fondo(f, D.cc) + 13, f + 1 < D.filas ? D.G[f] + 1 : h, D.camino, wCam, wCam + 1, {}); }
      if (D.filas === 1) AL.camino(T, D.G[0], h, D.camino, wCam, wCam + 2, {});
      const az = azar(90 + f); for (let i = 0; i < w / 34; i++) { const x = Math.floor(az() * w), y = D.fondo(f, x) + alto + 6 + Math.floor(az() * 14); if (!paso(x) && !paso(x + 8)) AL.brezo(T, x, y, [AL.BREZO, AL.TOJO, AL.BREZO][i % 3], 6 + (i % 4), d); }
      const casas = D.casas.filter(k => k.fila === f), yS = x => D.suelo(f, x) + (D.lado ? 4 : D.alto + 4);
      if (D.lado) casas.forEach(k => grandes(T, D, k, d));
      else if (D.cw0 === undefined) casas.forEach(k => { if (k.cw - k.casaW > 30) grandes(T, D, k, d); });
      AL.senda(T, 2, D.W + 6, yS, { d, s: 7 + f });
      if (!f && D.muneco) TEMP.muneco(T, ...D.muneco);
      casas.forEach(k => { const V = CASAS[k.c.id], est = estCasa(k.c), P = AL.casa(T, k.cx, k.g, V, { m: k.m, ala: k.ala, alaLado: k.alaLado, piso: k.piso, est, activa: true, farol: k.farol }); k.P = P; k.V = V; k.est = est; if (!D.lado && f && P.chim) { const t = D.casas.filter(z => z.fila === f - 1 && z.cart.x - 4 < P.chim[0] + 14 && z.cart.x + z.cart.w > P.chim[0]), s = P.chim[1] - Math.max(0, ...t.map(z => z.cart.y + z.cart.h)) - 2; if (s < 24) k.humo = { alto: Math.max(6, s), viento: 28 }; } chicos(T, D, k);
        const luz = H === 'dia' ? 0 : H === 'atardecer' ? 0.6 : 1; if (luz && est !== 'cerrada') { const u = est === 'segundo' ? 0.45 : 1; if (P.farol) halos.push([P.farol[0], P.farol[1], 17, 13, '#FFC36B', 0.55 * luz * u]); if (P.ventana) halos.push([P.ventana[0], P.ventana[1], 11, 10, '#FFC36B', 0.32 * luz * u]); if (P.oculo) halos.push([P.oculo[0], P.oculo[1], 10, 8, '#FFC36B', 0.3 * luz * u]); (P.altas || []).forEach(([X, Y, R]) => halos.push([X, Y, R + 6, 13, k.V.tipo === 'cupula' ? '#8FA2FF' : '#FFC36B', 0.3 * luz * u])); halos.push([k.cx, k.g + 3, 40, 9, k.c.app === 'antigravity' ? '#8FA2FF' : '#FFC36B', 0.34 * luz * u]); } });
      D.enCartel = () => D.casas.forEach(k => { const e = DATOS.estado(k.c), t = k.cart; AL.cartel(T, t.x, t.y, t.w, t.h, D.lado ? k.g + 3 : t.y + t.h + 3, { espera: e === 'espera', limite: e === 'limite' }); });
      /* farolas del camino */
      const on = H !== 'dia', fx = Math.round(wCam / 2) + 5; (f ? [[D.cc + (wCam >> 1) + 2, D.fondo(f, D.cc) - 2]] : [[Math.round(D.camino(D.cima + 22)) - 11, D.cima + 25]]).forEach(([x, y]) => { if (D.lado ? D.pas > 24 || !f : !f || D.pas > 20) { AL.farola(T, x, y, on, d); if (on) halos.push([x + 2, y - 16, 20, 15, '#FFC36B', H === 'noche' ? 0.6 : 0.4]); } });
    }
    D.enCartel();
    /* en el prado libre, una vaca rubia y un palleiro */
    if (D.lado && D.filas > 1) { const x = Math.round(D.W * 0.27), y = D.suelo(0, x) + 34; if (y + 4 < Math.min(...D.casas.filter(k => k.fila === 1).map(k => Math.min(k.cart.y, k.g - 60)))) { AL.palleiro(T, x, y); if (D.W > 420) AL.palleiro(T, x + 19, y + 3, 0.8); } }
    if (D.lado && D.filas > 1 && H !== 'noche') { const x = Math.round(D.cc + D.pas * 0.5 + D.W * 0.12), y = D.suelo(0, x) + 25; if (y + 6 < Math.min(...D.casas.filter(k => k.fila === 1).map(k => Math.min(k.cart.y, k.g - 60)))) AL.vaca(T, x, y); }
    /* primer plano: matas grandes que enmarcan abajo */
    if (D.una && h - D.G[0] - D.alto > 11) [[3, 'AZUL', 5], [13, 'ROSA', 4], [D.cc - 17, 'ROSA', 4], [D.cc + 17, 'AZUL', 4], [D.W - 13, 'AZUL', 4], [D.W - 2, 'ROSA', 5]].forEach(([x, c, r], i) => AL.hortensia(T, x, h + (i & 1 ? 1 : 0), AL[c], r));
    if (D.lado && h - D.G[D.filas - 1] > 18) [[4, 'AZUL', 6], [16, 'ROSA', 5], [D.W - 14, 'AZUL', 5], [D.W - 2, 'ROSA', 6]].forEach(([x, c, r], i) => AL.hortensia(T, x, h + (i & 1 ? 1 : 0), AL[c], r));
    /* el nombre, en banderines de fiesta entre la torre y un palo */
    const xp = tcx - (D.anchoTorre >> 1) - 98, yp = D.ty + 2; if (xp > 2) { L.r(xp - 1, yp - 3, 3, D.colina(xp) - yp + 6, amb(AL.O, { d: 0.1 })).r(xp, yp - 2, 1, D.colina(xp) - yp + 4, amb('#A8703F', { d: 0.1 })).r(xp - 1, yp - 5, 3, 3, amb('#D79A35')); }
    const pal = lienzo(w, h); D.fiesta = xp > 2 ? [xp, tcx - (D.anchoTorre >> 1), yp - 4] : null; if (xp > 2) AL.banderines(pal, xp, yp - 1, tcx - (D.anchoTorre >> 1), D.ty + 5, 9);

    const n = w * h, cielo = new Uint8Array(n), mar = new Uint8Array(n); for (let i = 0; i < n; i++) if (!T.px[i] && !pal.px[i]) { const y = (i / w) | 0; if (y < D.hz && L.px[i] === soloCielo[i]) cielo[i] = 1; else if (y >= D.hz && L.px[i] === soloMar[i]) mar[i] = 1; }
    L.copiar(T, 0, 0).copiar(pal, 0, 0); const tablas = new Uint8Array(n); D.casas.forEach(({ cart: t }) => { for (let y = Math.max(0, t.y); y < Math.min(h, t.y + t.h); y++) tablas.fill(1, y * w + t.x, y * w + t.x + t.w); }); D.tablas = tablas; halos.forEach(a => AL.halo(L, ...a, tablas)); D.enCielo = velado(L, cielo); D.enMar = velado(L, mar);
    D.enVista = velado(L, tablas.map((v, i) => (v || pal.px[i] ? 0 : 1)));
    D.enHumo = velado(L, tablas.map((v, i) => (v || pal.px[i] ? 0 : 1))); D.trasTablas = velado(L, tablas.map(v => 1 - v));   // el humo no tapa ni los carteles ni el nombre; la gaviota, los carteles
    const prado = tablas.map(v => 1 - v); D.casas.forEach(({ P }) => { for (let y = Math.max(0, P.cumbre - 6); y < Math.min(h, P.ry + 42); y++) prado.fill(0, Math.max(0, y * w + P.X0 - 4), y * w + P.X1 + 4); }); D.enPrado = velado(L, prado); D.hzFin = hzFin;
  }
  // Un «Lienzo» que solo pinta donde la máscara deja: lo animado queda detrás de lo que tiene delante
  function velado(L0, m) { return L => { const M = Object.create(L); M.p = (x, y, c) => { x |= 0; y |= 0; if (x >= 0 && y >= 0 && x < L.w && y < L.h && m[y * L.w + x]) L.px[y * L.w + x] = int(c); return M; }; M.r = (x, y, w, h, c) => { for (let j = 0; j < (h | 0); j++) for (let i = 0; i < (w | 0); i++) M.p((x | 0) + i, (y | 0) + j, c); return M; }; M.copiar = (o, x, y) => { for (let j = 0; j < o.h; j++) for (let i = 0; i < o.w; i++) { const v = o.px[j * o.w + i]; if (v) M.p(x + i, y + j, v); } return M; }; return M; }; }
  const FLOR = { azul: 'AZUL', rosa: 'ROSA', tojo: 'TOJO', brezo: 'BREZO' };
  function grandes(T, D, k, d) {
    const V = CASAS[k.c.id], g = k.g; let x, an; if (D.lado) { an = k.hueco; x = k.lado < 0 ? k.libreX : k.libreX + 6; } else { an = Math.floor((k.cw - k.casaW) / 2); x = k.lado < 0 ? k.x0 : k.casaX + k.casaW + 3; }
    if (an < (D.lado ? 20 : 12)) return; const y = g - 14;
    if (!D.lado) { const X = x + (an >> 1); if (V.grande === 'pino' || V.tipo === 'cupula') AL.pino(T, X, g - 12, 34, { d }); else AL.arbol(T, X, g - 12, 9, { d, semilla: k.i + 3 }); return; }
    if (V.grande === 'horreo' && an >= 32) { AL.horreo(T, x + 2, y + 4, d); } else if (V.grande === 'pozo') { AL.pozo(T, x + 6, y + 6); if (an > 40) AL.arbol(T, x + 34, y - 4, 10, { d, semilla: 8 }); } else if (V.grande === 'tendal') { AL.tendal(T, x + 2, y + 6, Math.min(34, an - 6), 0); } else if (V.grande === 'pino') { AL.pino(T, x + 10, y, 40, { d }); AL.pino(T, x + 24, y + 6, 28, { d }); } else AL.arbol(T, x + (an >> 1), y, 11, { d, semilla: 6 });
  }
  function chicos(T, D, k) {
    const V = k.V, g = k.g, P = k.P, izq = (k.farol || -k.lado) > 0, x = izq ? P.X0 - 6 : P.X1 + 5, c = AL[FLOR[V.flor]];
    if (V.flor === 'tojo' || V.flor === 'brezo') AL.brezo(T, izq ? P.X0 - 7 : P.X1 - 1, g, c, 8); else AL.hortensia(T, izq ? P.X0 - 1 : P.X1 + 1, g + 1, c, 4);
    if (TEMP.es('otono')) { const X = izq ? P.X0 + 3 : P.X1 - 4; TEMP.calabaza(T, X, g + 1, izq); if (k.i % 2) TEMP.calabaza(T, X + (izq ? -8 : 8), g + 2, !izq); }
    const y = g + 1, X = izq ? P.X1 + 1 : P.X0 - 13; if (D.lado || k.cw - k.casaW > 26) { if (V.chico === 'lena') AL.lena(T, izq ? X : X, y, 3); else if (V.chico === 'barril') AL.barril(T, izq ? X + 1 : X + 4, y); else AL.tiesto(T, izq ? X + 1 : X + 5, y, c); } else if (V.chico !== 'tiestos') AL.barril(T, izq ? X : X + 4, y); else AL.tiesto(T, izq ? X : X + 6, y, c);
  }

  /* ── lo que se mueve ── */
  function pintarVivo(L, t, D, d) {
    const H = K.hora(), M = D.enCielo(L), A = D.enMar(L), S = D.enHumo(L), tcx = D.tcx, an = D.anchoTorre, x = tcx - (an >> 1);
    K.estrellas(M, 0, 0, L.w, D.hz - 6, t, { cada: 190 }); K.mar(A, 0, D.hz, L.w, D.hzFin - D.hz, t, { solo: true, rx: H === 'dia' ? null : D.astro });
    if (H !== 'dia') { const on = quieto || Math.floor(t / 1000) % 4 === 0; if (on) L.r(D.faro[0] - 1, D.faro[1] - 1, 4, 2, '#FFF6C8').r(D.faro[0] - 5, D.faro[1], 3, 1, '#FFD36B').r(D.faro[0] + 4, D.faro[1], 3, 1, '#FFD36B').r(D.faro[0] - 9, D.faro[1], 2, 1, '#B98F5A').r(D.faro[0] + 9, D.faro[1], 2, 1, '#B98F5A'); }
    /* la torre: mástil, brasero (arde cuando alguien te espera) y Clawd de guardia */
    const mx = x + an - 6, ty = D.ty, arde = d.vigia === 'espera', bx = x - 6, by = ty + 7; L.r(mx - 1, ty - 27, 3, 24, amb(AL.O)).r(mx, ty - 26, 1, 23, amb('#A8703F')).r(mx - 1, ty - 28, 3, 2, amb('#D79A35')); K.bandera(L, mx + 2, ty - 25, 13, 8, t, ['#D9694A', '#A64F35', '#E8855F']);
    const mira = mirar(D, d, t); guardia(L, D, d, t, mira, arde); if (TEMP.es('navidad')) { TEMP.guirnalda(L, x + 2, x + an - 3, () => ty + 10, t, 2); if (D.abeto) TEMP.abetoVivo(L, ...D.abeto, t); }
    if (mira) { const b = D.let = D.anchoLetrero(mira); [b.x, b.y] = AL.letrero(L, x + an, ty + 13, b.w, b.h, mira.espera); } if (D.alMirar) D.alMirar(mira);
    L.r(bx, by, 7, 1, amb(AL.O)).r(bx - 4, by - 7, 9, 2, amb(AL.O)).r(bx - 3, by - 6, 7, 4, amb(AL.O)).r(bx - 2, by - 5, 5, 3, amb('#6A6684')).p(bx - 1, by - 5, amb(AL.O)).p(bx + 1, by - 4, amb(AL.O)).r(bx - 1, by - 2, 3, 3, amb(AL.O)); if (arde) { AL.halo(L, bx + 6, by - 10, 34, 24, '#FFB347', H === 'dia' ? 0.3 : 0.62); AL.fuego(L, bx, by - 7, t, 12); } else L.r(bx - 3, by - 8, 7, 1, amb('#6B4630')).r(bx - 1, by - 9, 4, 1, amb('#8A5E40'));
    /* las casas */
    D.casas.forEach(k => { const c = k.c, P = k.P, e = DATOS.estado(c), nT = DATOS.cuantas(c, 'trabajando');
      if (k.est !== 'cerrada') L.sala(c.sala, DATOS.estadoSala(c), P.rx, P.ry, t);
      if (k.V.gato) AL.gato(L, P.X0 + (k.V.chim > 0 ? 34 : 24), P.cumbre + 1, t);
      if (nT && P.chim) AL.humo(S, P.chim[0], P.chim[1] - 1, t + k.i * 700, Math.min(3, nT), k.humo);
      if (k.est !== 'cerrada') TEMP.guirnalda(L, P.X0 - 2, P.X1 + 1, () => P.yE + (k.piso ? 1 : -1), t, k.i);
      if (e === 'espera') { const [X, Y] = puntoEspera(D, k); AL.halo(L, X, Y + 12, 34, 27, '#FFC94F', H === 'dia' ? 0.42 : 0.62, D.tablas); AL.farolEspera(L, X, Y, t); }
      const s = c.id === elegida, o = c.id === encima; if (s || o) { const b = k.cart, col = s ? (AL.oscuro() ? '#FFB08F' : '#B4532F') : '#FFF3D3'; L.marco(b.x - 1, b.y - 1, b.w + 2, b.h + 2, col); if (s) L.marco(b.x - 2, b.y - 2, b.w + 4, b.h + 4, AL.O); } });
    if (AL.noche()) D.G.forEach((g, f) => { if (f) AL.luciernagas(D.enPrado(L), 8, D.fondo(f, D.cc) - (D.lado ? 24 : 14), D.W - 16, D.lado ? 34 : 24, t); });
    mensajera(L, t, D, d);
    TEMP.aire(D.enPrado(L), t, D.W, D.h); TEMP.mariposas(D.enPrado(L), t, [[tcx - (an >> 1) - 26, D.cima + 6], [tcx + (an >> 1) + 30, D.cima + 9], [D.cc - 10, D.G[0] + 6]]);
  }
  /* ── Clawd de guardia ── a quién mira: primero, quien te espera (por turnos, si son varias); si no, quien acaba de terminar, mientras vuela la gaviota */
  const TURNO = 5000, VUELO = 18000;
  function mirar(D, d, t) {
    const esp = D.casas.filter(k => DATOS.estado(k.c) === 'espera'); if (esp.length) { const k = esp[Math.floor(quieto ? 0 : t / TURNO) % esp.length], F = puntoEspera(D, k); return { k, espera: true, x: F[0], y: F[1] + 11, txt: k.c.corto + ' te espera' }; }
    const fin = D.casas.filter(k => k.c.sesiones.some(s => s.estado === 'terminado')); if (!fin.length || (!quieto && t % VUELO > 7000)) return null; const k = fin[Math.floor(quieto ? 0 : t / VUELO) % fin.length]; return { k, espera: false, x: k.cx, y: k.P.cumbre + 4, txt: k.c.corto + ' ha terminado' };
  }
  const puntoEspera = (D, k) => { const P = k.P; return [D.lado ? (k.corto ? (k.lado < 0 ? P.X0 + 8 : P.X1 - 8) : k.farol > 0 ? P.X1 - 1 : P.X0) : k.farol > 0 ? P.X1 + 1 : P.X0 - 2, P.yB - 1]; };
  // Catalejo de latón, según hacia dónde mira: recto (otea), tendido (casas de los extremos) o a 45° (las de al lado de la torre)
  const TUBO = {
    recto: ['.........oooooo', '...ooooooocccco', 'oooccccobbbbbvo', 'oabbbbbobbbbbvo', 'ooaaaaaoaaaaavo', '...oooooaaaaaao', '.........oooooo'],
    lejos: ['.oo..............', 'obcooo...........', 'oabbccoooooo.....', '.ooaabbocccccoo..', '...oooaobbbbbccoo', '......ooabbbbbbvo', '........oaabbbbvo', '.........oooaabvo', '............ooavo', '..............oo.'],
    cerca: ['.ooo..........', 'oabco.........', 'oaabco........', '.oaabcooo.....', '..oaaboccoo...', '...ooobbbcco..', '....oabbbbbco.', '....oaabbbbbvo', '.....oaabbbvvo', '......oaabvvo.', '.......oavvo..', '........ooo...']
  }, LATON = { o: '#3A1A18', a: '#B87A22', b: '#F2BE48', c: '#FFF0B0', v: '#BFEFFF' };
  let saluda = -1e9;
  function guardia(L, D, d, t, mira, arde) {
    const lado = mira ? Math.sign(mira.x - D.tcx) || 1 : 0, x = D.tcx + lado * Math.round(D.anchoTorre * 0.14), y = D.ty - 3, n = (AL.dia() ? 0 : AL.noche() ? 0.42 : 0.35) * (arde ? 0.4 : 1), k = quieto ? 0 : Math.floor(t / 125), pal = Object.fromEntries(Object.entries(LATON).map(([a, c]) => [a, a === 'v' ? c : mezcla(c, amb(c), n)])), alm = () => { const a = D.tcx - (D.anchoTorre >> 1); K.almenas(L, a, D.ty, D.anchoTorre); TEMP.almenas(L, a, D.ty, D.anchoTorre); };
    // El vigía es la mascota de window.VIGIA (design/mascotas: cada pose con su ancla en los pies y el gorro ya puesto) o, sin ella, Clawd
    const M = window.VIGIA || null, alto = M ? M.alto : 14, [ox, oy] = M ? M.catalejo : [5, -12];
    const mascota = (pose, dx, dy, e) => { const S = (TEMP.es('navidad') ? M.navidad : M.normal)[pose], w = S.filas[0].length; L.filas(S.filas, M.colores(n), x + dx - (e ? w - S.ancla[0] : S.ancla[0]), y + dy - S.ancla[1], { espejo: e }); };
    const clawd = (id, e, dy) => { if (M) return mascota(id.slice(6), 0, -(dy || 0), e); L.sprite(id, x - 11, y - 14 - (dy || 0), { amb: n, espejo: e }); TEMP.gorro(L, x, y - (dy || 0), id === 'clawd.respira' ? 11 : 12, e, arde); };
    if (performance.now() - saluda < 1600) { const f = Math.floor((performance.now() - saluda) / 130); clawd(f % 4 < 2 ? 'clawd.brazoArriba' : 'clawd.brazoMedio', false, f % 4 === 1 ? 2 : 0); return alm(); }   // le has pulsado y no hay nada: te saluda
    if (!mira && d.vigia !== 'calma') { K.vigia(L, x, y, d.vigia, t, { luz: arde, alto, mascota: M && mascota }); return alm(); }
    if (!mira) {                                                                                   // otea a un lado y a otro, 6 s cada vez
      const c = quieto ? 60 : k % 96, izq = c >= 48, f = c % 48; clawd(f === 20 || f === 21 ? 'clawd.parpadeo' : (f >> 3) & 1 ? 'clawd.respira' : 'clawd.base', izq); alm();
      if (f > 3 && f < 45) L.filas(TUBO.recto, pal, izq ? x - ox - 15 : x + ox, y + oy - ((f >> 4) & 1), { espejo: izq }); return;
    }
    const der = lado > 0, salto = mira.espera && !quieto && k % 14 < 2 ? 1 : 0; if (mira.espera) clawd(k % 4 < 2 ? 'clawd.brazoArriba' : 'clawd.brazoMedio', der, salto); else clawd((k >> 3) & 1 ? 'clawd.respira' : 'clawd.base', !der);
    alm(); const inc = Math.abs(mira.x - x) / Math.max(1, mira.y - y), F = TUBO[inc > 1.15 ? 'lejos' : 'cerca'], a = F[0].length, fx = der ? x + ox - 1 : x - ox + 1 - a, fy = y + oy - 1 - salto; L.filas(F, pal, fx, fy, { espejo: !der }); if (mira.espera) L.sprite('fx.bocadillo', x - 4 + (der ? -3 : 3), M ? Math.max(1, y - alto - 11 - (k % 12 < 6 ? 0 : 1)) : y - alto - 11 - (k % 12 < 6 ? 0 : 1) + (TEMP.es('navidad') ? -3 : 0), { espejo: der });
    // la mirada: guiones que caminan en arco del catalejo a la casa, por detrás de carteles y banderines
    const V = D.enVista(L), sg = der ? 1 : -1, x0 = der ? fx + a : fx - 1, y0 = fy + F.length, dx = mira.x - x0, dy = mira.y - y0, cx = x0 + sg * Math.max(16, Math.min(34, Math.abs(dx) * 0.7)), cy = y0 + dy * 0.28, lar = Math.hypot(dx, dy) * 1.06, fase = quieto ? 0 : (t / 110) % 8, c1 = mira.espera ? '#FFE27A' : '#FFF6E0', c2 = amb('#5A3A4A');
    for (let q = 2 + fase; q < lar - (mira.espera ? 14 : 8); q += 8) for (let e = 0; e < 3; e++) { const f = (q + e) / lar, v = 1 - f, X = Math.round(v * v * x0 + 2 * v * f * cx + f * f * mira.x), Y = Math.round(v * v * y0 + 2 * v * f * cy + f * f * mira.y); V.p(X, Y + 1, c2).p(X, Y, c1); }
  }
  // Cuando una sesión termina, una gaviota lleva la carta de su casa al palo de los banderines (o a la torre, si no hay sitio para él). Si no hay ninguna, descansa allí.
  function mensajera(L, t, D, d) {
    const de = D.casas.filter(k => k.c.sesiones.some(s => s.estado === 'terminado')), m = mirar(D, d, t), [mx, my] = D.fiesta ? [D.fiesta[0], D.fiesta[2] - 1] : [D.tcx + (D.anchoTorre >> 1) * (m && m.x > D.tcx ? -1 : 1) + (m && m.x > D.tcx ? 5 : -13), D.ty - 5], T = VUELO; if (D.W > 250 && !AL.noche()) [[0.66, 0.5, 0], [0.7, 0.42, 1], [0.735, 0.55, 2]].forEach(([fx, fy, f]) => { const k = quieto ? 0 : t / 4000 + f; AL.pajaro(D.enCielo(L), Math.round(D.W * (fx + D.aparte) + Math.sin(k) * 9), Math.round(D.hz * fy + Math.cos(k * 1.7) * 3), t, f); });
    if (!de.length) { if (D.casas.some(k => k.est !== 'cerrada')) AL.gaviota(L, mx, my, t, { posada: true }); return; }
    const k = de[Math.floor(quieto ? 0 : t / T) % de.length], f = (quieto ? 0.4 * 6000 : t % T) / 6000, x0 = k.cx, y0 = k.P.cumbre - 6; if (f >= 1) { AL.gaviota(L, mx, my, t, { posada: true, izq: k.cx < D.tcx }); return; }
    const izq = mx < x0, xt = mx + (izq ? 9 : -3), yt = my - 7, xc = x0 + (xt - x0) * 0.35, yc = Math.max(6, yt - 34), en = g => { const u = suave(g), v = 1 - u; return [Math.round(v * v * x0 + 2 * u * v * xc + u * u * xt), Math.max(8, Math.round(v * v * y0 + 2 * u * v * yc + u * u * yt))]; }; let g = f; if (quieto) { const B = D.fiesta, fx = D.tcx - (D.anchoTorre >> 1) - 6, libre = ([a, b]) => (!B || a + 10 < B[0] || a - 10 > B[1] || b + 9 < B[2] || b - 8 > B[2] + 36) && !(Math.abs(a - D.tcx + 0.13 * D.W) < 20 && b > D.cima - 24) && !(Math.abs(a - fx) < 17 && b > D.ty - 28) && !(Math.abs(a - D.tcx) < 24 && b > D.ty - 40); g = [0.5, 0.46, 0.54, 0.42, 0.38, 0.34, 0.3, 0.26, 0.22, 0.18, 0.14, 0.1].find(v => libre(en(v)) && en(v)[1] < D.cima + 8); if (!g) { AL.gaviota(L, mx, my, t, { posada: true, izq: true }); return; } } AL.gaviota(D.trasTablas(L), ...en(g), t, { izq, carta: true });
  }

  /* ── HTML: carteles y tablón ── */
  function cartelHTML(k, D) {
    const c = k.c, t = k.cart, S = UI.orden(c), e = DATOS.estado(c), b = el('button', 'casa ' + e + (D.una ? ' una' : D.lado ? ' lado' : D.amplio ? ' bajo amplio' : ' bajo')); b.dataset.id = c.id; const tx = el('span', 'cartel');
    const nada = '<span class="ses vacia"><span class="t">' + (VACIO[e] || 'Sin sesiones') + '</span></span>';
    if (D.una) {
      const md = t.md, extra = Math.max(0, Math.floor((md.hueco - (md.ag ? 24 + md.ag * pui() : 0) - 4) / MED.sesion)), pasado = extra && md.n === S.length ? antes(c, D.bitacora, Math.min(extra, S.length ? 1 : 2)) : '';
      tx.innerHTML = '<span class="fn"><span class="nom">' + esc(c.nombre) + '</span>' + estadoTxt(c, true) + '</span>' + (S.length ? S.slice(0, md.n).map(s => doble(s, c, md.junto)).join('') + (md.n < S.length ? '<span class="otras">y ' + UI.plural(S.length - md.n, 'sesión más', 'sesiones más') + '</span>' : '') : nada) + pasado; tx.append(UI.usos(c, { corto: true, sinReinicio: t.css < 236 }));
      if (md.ag > 8) { const an = Math.floor((t.css - 4 * pxa() - 14) / pui()), g = el('span', 'graf', '<span class="pie"><span>Últimas 24 h</span><span>ahora</span></span>'); g.prepend(AL.grafica(c, 'corto', an, md.ag)); g.style.width = an * pui() + 'px'; tx.append(g); }
    } else if (D.lado) { const md = t.md; tx.innerHTML = '<span class="nom">' + esc(c.nombre) + '</span><span class="fe">' + estadoTxt(c, t.css < 250) + '</span>' + (S.length ? S.slice(0, md.n).map(s => doble(s, c, md.junto)).join('') + (md.n < S.length ? '<span class="otras">y ' + UI.plural(S.length - md.n, 'sesión más', 'sesiones más') + '</span>' : '') : nada); tx.append(UI.usos(c, { corto: true, sinReinicio: t.css < 230 }));
      if (md.graf) { const an = Math.floor((t.css - 4 * pxa() - 14) / pui()), g = el('span', 'graf', '<span class="pie"><span>Últimas 24 h</span><span>ahora</span></span>'); g.prepend(AL.grafica(c, 'corto', an, 21)); g.style.width = an * pui() + 'px'; tx.append(g); } }
    else { tx.innerHTML = '<span class="fn"><span class="nom">' + esc(c.nombre) + '</span>' + estadoTxt(c, true) + '</span>' + (S.length ? linea(S[0], c, S.length - 1) : nada); tx.append(UI.usos(c, { corto: true, sinReinicio: !D.amplio })); }
    b.append(tx); const n = DATOS.cuantas(c, 'trabajando'); b.setAttribute('aria-label', c.nombre + ': ' + ({ espera: 'te espera', limite: 'en el límite hasta las ' + c.limite, trabajando: n + ' trabajando', libre: 'libre', duerme: 'en segundo plano', cerrada: 'cerrada' })[e] + (S.length ? '. ' + S[0].titulo : '') + '. ' + c.uso.map(u => u.etiqueta + ' ' + (u.v == null ? 'sin empezar' : u.v + ' %')).join(', ')); b.setAttribute('aria-pressed', c.id === elegida); return b;
  }
  const chincheta = c => { const i = K.dibujo(5, 6, L => { L.r(1, 0, 3, 1, AL.O).r(0, 1, 5, 3, AL.O).r(1, 4, 3, 1, AL.O).p(2, 5, AL.O).r(1, 1, 3, 3, c).p(1, 1, mezcla(c, '#FFFFFF', 0.55)).p(3, 3, mezcla(c, AL.O, 0.3)); }); i.classList.add('chincheta'); return i; };
  function papel(clase, tit, c) { const p = el('section', 'papel ' + (clase || '')); p.append(chincheta(c || '#C4543C')); if (tit) p.append(el('h2', '', tit)); return p; }
  function eje(txts) { return el('div', 'eje', txts.map(t => '<span>' + t + '</span>').join('')); }
  function grafica(c, serie, an, alto, tit, ahora, txts) { const w = Math.floor(an / pui()), d = el('div', 'gr', '<div class="cab"><span>' + tit + '</span><b>' + ahora + '</b></div>'); d.append(AL.grafica(c, serie, w, alto), eje(txts)); return d; }

  function tablon(nodo, d, D, elegir, abrir) {
    const an = D.tabW * pxa() - 2 * 5 * pxa() - 8 - 28, dentro = el('div', 'dentro'), c = d.cuentas.find(x => x.id === elegida); nodo.querySelectorAll('.dentro').forEach(n => n.remove());
    if (c) {
      const e = DATOS.estado(c), S = UI.orden(c), p = papel('una' + (e === 'espera' ? ' espera' : ''), null, CASAS[c.id].pint[0]), b = el('button', 'volver', glifo('chevron') + '<span>Bitácora de todas</span>'); b.onclick = () => elegir(null); p.append(b, el('h2', '', esc(c.nombre)), el('p', 'plan', '<span>' + esc(c.plan) + '</span>' + estadoTxt(c)));
      const l = el('div', 'lista'); if (S.length) S.forEach(s => l.append(UI.sesion(s, c, { detalle: true }))); else l.append(el('p', 'suave', e === 'cerrada' ? 'La app está cerrada. No hay sesiones.' : 'La app sigue en segundo plano, sin sesiones abiertas.')); p.append(el('h3', '', S.length ? UI.plural(S.length, 'sesión', 'sesiones') : 'Sesiones'), l);
      const ab = el('button', 'abrir', c.app === 'claude' ? 'Abrir Claude con esta cuenta' : 'Abrir Antigravity con esta cuenta'); ab.onclick = () => abrir(c); p.append(ab);
      const u = papel('', 'Uso', '#5F80CF'); u.append(UI.usos(c)); if (c.notaUso) u.append(el('p', 'suave', esc(c.notaUso))); const v = c.uso;
      const alto = lim(Math.round((nodo.clientHeight - 600 - Math.max(0, S.length - 2) * 36) / 7), 22, 44); u.append(grafica(c, 'corto', an, alto, 'Ventana de 5 h, últimas 24 h', v[0].v == null ? '—' : v[0].v + ' %', ['ayer 12:41', '00:41', 'ahora']), grafica(c, 'semana', an, alto, 'Semana, últimos 14 días', v[1].v + ' %', ['20 nov', '26 nov', 'hoy'])); dentro.append(p, u); const suyo = d.bitacora.filter(x => x.cuenta === c.id); if (suyo.length && nodo.clientHeight > 700) { const m = papel('crece corta', 'Lo último aquí', '#4B8F74'), l = UI.bitacora(suyo, d.cuentas); l.classList.add('propia'); l.tabIndex = 0; l.setAttribute('aria-label', 'Lo último de ' + c.nombre); m.append(l); dentro.append(m); }
    } else {
      ['espera', 'limite'].flatMap(z => d.cuentas.filter(x => DATOS.estado(x) === z)).forEach(x => { const e = DATOS.estado(x); const s = UI.orden(x)[0], b = el('button', 'papel aviso ' + e, '<span class="q">' + estadoTxt(x, true) + '<b>' + esc(x.corto) + '</b></span><span class="de">' + (e === 'espera' ? '«' + esc(s.titulo) + '» ' + TXT(s) : 'Llegó al tope de 5 h. Sigue a las ' + x.limite) + '</span>'); b.prepend(chincheta(e === 'espera' ? '#F4C04E' : '#C4543C')); b.onclick = () => elegir(x.id); dentro.append(b); });
      const p = papel('crece', 'Bitácora', '#4B8F74'), l = UI.bitacora(d.bitacora, d.cuentas); l.tabIndex = 0; l.setAttribute('aria-label', 'Bitácora de todas las cuentas'); p.append(l); dentro.append(p);
      const alta = nodo.clientHeight > 940 && d.cuentas.length <= 4, ag = alta ? 15 + Math.max(0, Math.floor((nodo.clientHeight - 1010) / 22)) : 9; [['corto', 'Ventana de 5 h, últimas 24 h', '#5F80CF', 0]].concat(alta ? [['semana', 'Semana, últimos 14 días', '#8A68A8', 1]] : []).forEach(([serie, tit, col, iu]) => { const m = papel('dia', tit, col), g = el('div', 'mini' + (alta ? ' alta' : nodo.clientHeight < 720 && d.cuentas.length > 4 ? ' baja' : '')); d.cuentas.forEach(x => { const f = el('button', 'mf', '<span>' + esc(x.corto) + '</span>'); if (alta) f.style.height = Math.ceil(ag * pui()) + 2 + 'px'; f.append(AL.grafica(x, serie, Math.floor((an - 74 - 36 - 12) / pui()), ag, { lisa: true }), el('b', DATOS.nivel(x.uso[iu].v), x.uso[iu].v == null ? '—' : x.uso[iu].v + ' %')); f.onclick = () => elegir(x.id); g.append(f); }); m.append(g); dentro.append(m); });
    }
    nodo.append(dentro); dentro.querySelectorAll('.bit').forEach(l => {
      const cabal = () => { l.style.maxHeight = ''; const a = l.getBoundingClientRect().top, h = l.clientHeight, s0 = l.scrollTop; let u = 0; for (const x of l.children) { const f = x.getBoundingClientRect().bottom - a + s0; if (f > h + 1) break; if (!x.querySelector('.dia')) u = f; } if (u && u < l.scrollHeight - 1) l.style.maxHeight = Math.ceil(u) + 'px'; };
      cabal(); new ResizeObserver(cabal).observe(l.closest('.papel') || l.parentNode);
    });   // sin renglones partidos
  }
  function pintarTablon(L, D) {
    const { w, h } = L, A = c => amb(c), o = A(AL.O), y0 = 13, fin = h - 13; [7, w - 13].forEach(x => { L.r(x, y0, 7, h - y0, o).r(x + 1, y0, 5, h - y0, A('#7A4E36')).r(x + 1, y0, 1, h - y0, A('#A8703F')).r(x + 5, y0, 1, h - y0, A('#5A3828')); for (let i = 0; i < 9; i++) L.r(x - 2 + i + (i & 1), h - 2 - (picadillo(i, x, 3) * 5 | 0), 1, 8, A(TEMP.verde(i & 1 ? '#4F8D49' : '#92C25C'))); });
    L.r(1, y0, w - 2, fin - y0, o).r(0, y0 + 1, w, fin - y0 - 2, o); L.r(1, y0 + 1, w - 2, fin - y0 - 2, A('#9A6440')).r(1, y0 + 1, 1, fin - y0 - 2, A('#C98D55')).r(1, fin - 2, w - 2, 1, A('#6B4030')).r(w - 2, y0 + 1, 1, fin - y0 - 2, A('#6B4030'));
    const x = 5, W = w - 10, Y = y0 + 4, H = fin - y0 - 9; L.r(x - 1, Y - 1, W + 2, H + 2, o); for (let i = 0; i < W; i += 13) { const c = ['#6E4632', '#64402F', '#74492F'][(i / 13 | 0) % 3]; L.r(x + i, Y, Math.min(13, W - i), H, A(c)).r(x + i, Y, 1, H, A('#4A2E26')); for (let j = 0; j < H; j += 1) if (picadillo(i + 3, j >> 3, 4) > 0.6) L.p(x + Math.min(W - 1, i + 4 + (picadillo(i, j >> 4, 6) * 5 | 0)), Y + j, A('#5A3828')); } L.r(x, Y, W, 2, A('#4A2E26'));
    [[2, y0 + 2], [w - 4, y0 + 2], [2, fin - 5], [w - 4, fin - 5]].forEach(([i, j]) => L.r(i, j, 2, 2, A('#C9CDDA')).p(i + 1, j + 1, A('#5E6480')));
    AL.pizarra(L, 0, y0 - 1, w, 10, { k: 0.8, s: 4, musgo: 0.06 }); L.tenir(1, y0 + 1, w - 2, 2, o, 0.35);
  }

  UI.iniciar({ titulo: 'La aldea', controles: [['Época', [['navidad', 'Navidad'], ['invierno', 'Invierno'], ['primavera', 'Primavera'], ['verano', 'Verano'], ['otono', 'Otoño']], TEMP.epoca(), e => TEMP.poner(e)]], montar(v, d) {
    if (elegida && !d.cuentas.some(c => c.id === elegida)) elegida = null; encima = null;
    v.append(UI.barraTitulo(d.cuentas)); const cuerpo = el('div', 'cuerpo'), vista = el('div', 'vista'), pais = el('div', 'paisaje'), capa = el('div', 'capa'), tab = el('aside', 'tablon'), mas = el('button', 'mas-casas'); tab.setAttribute('aria-label', 'Tablón'); pais.append(capa); vista.append(pais); cuerpo.append(vista, tab, mas); v.append(cuerpo);
    let D, E, mirada = '', mira = null; const aviso = el('div', 'aviso-demo'); aviso.setAttribute('role', 'status'); cuerpo.append(aviso);
    const abrir = c => { aviso.textContent = 'Aquí se abre ' + (c.app === 'claude' ? 'Claude' : 'Antigravity') + ' con ' + c.corto; aviso.classList.add('ve'); clearTimeout(aviso.t); aviso.t = setTimeout(() => aviso.classList.remove('ve'), 2600); };
    /* Clawd y su letrero son un solo mando: llevan a la cuenta que señala. Si no señala a nadie, saluda */
    const guarda = el('button', 'guarda'), letr = el('button', 'letrero'), LH = 10, medir = document.createElement('canvas').getContext('2d'); letr.tabIndex = -1; letr.setAttribute('aria-hidden', 'true');
    guarda.onclick = letr.onclick = () => { if (mira) { elegir(mira.k.c.id); abrir(mira.k.c); } else { saluda = performance.now(); E && E.pintar(); } };
    const ponerGuardia = D => { D.bitacora = d.bitacora; D.anchoLetrero = m => { const p = pxa(); medir.font = '600 12px "Segoe UI Variable Text","Segoe UI"'; const alto = Math.max(LH, Math.ceil(26 / p)); return { w: Math.ceil((medir.measureText(m.txt).width + 40) / p) + 2, h: alto }; };
      D.alMirar = m => { const clave = m ? m.txt + m.espera + D.let.x + ',' + D.let.y + ',' + D.let.w : 'nadie'; if (clave === mirada) return; mirada = clave; mira = m; const p = pxa(), px = v => v * p + 'px'; Object.assign(guarda.style, { left: px(D.tcx - 16), top: px(D.ty - 28), width: px(32), height: px(30) }); const t = m ? (m.espera ? m.txt : m.txt + ' una sesión') + '. Abrir la cuenta' : 'Clawd de guardia: sin novedad'; guarda.setAttribute('aria-label', t); guarda.title = m ? m.txt : 'Sin novedad'; letr.hidden = !m; if (m) { letr.className = 'letrero' + (m.espera ? ' espera' : ''); letr.innerHTML = glifo(m.espera ? 'espera' : 'terminado') + '<span>' + esc(m.txt) + '</span>'; letr.title = 'Abrir ' + m.k.c.nombre; Object.assign(letr.style, { left: px(D.let.x), top: px(D.let.y), width: px(D.let.w), height: px(D.let.h) }); } }; };
    const elegir = id => { const antes = elegida; elegida = id; capa.querySelectorAll('.casa').forEach(b => b.setAttribute('aria-pressed', b.dataset.id === elegida)); tablon(tab, d, D, elegir, abrir); if (E && quieto) E.pintar(); if (!elegida && antes && tab.contains(document.activeElement)) { const b = capa.querySelector('[data-id=' + antes + ']'); b && b.focus(); } };
    v.onkeydown = e => { if (e.key === 'Escape' && elegida) { const b = capa.querySelector('[data-id=' + elegida + ']'); elegir(null); b && b.focus(); } };
    pais.onclick = e => { if (!e.target.closest('button') && elegida) elegir(null); };                    // un clic en el campo cierra la ficha
    // La escena solo cambia de plano al repintar lo fijo (D); al cambiar de tamaño, aquí solo se ajusta el alto y el sitio del tablón
    const calcular = () => { const p = pxa(), D = plan(Math.ceil(cuerpo.clientWidth / p), Math.ceil(cuerpo.clientHeight / p), d.cuentas, p); pais.style.height = D.h * p > cuerpo.clientHeight + p ? D.h * p + 'px' : '100%'; tab.style.left = D.tx * p + 'px'; tab.style.width = D.tabW * p + 'px'; ponerGuardia(D); return D; };
    const guia = () => { const falta = vista.scrollHeight - vista.clientHeight; mas.hidden = falta < 8; if (mas.hidden) return; const abajo = vista.scrollTop < falta - 30; mas.innerHTML = glifo('chevron') + '<span>' + (abajo ? 'Más casas abajo' : 'Volver a la torre') + '</span>'; mas.classList.toggle('sube', !abajo); mas.onclick = () => vista.scrollTo({ top: abajo ? falta : 0, behavior: quieto ? 'auto' : 'smooth' }); mas.style.left = D.cc * pxa() + 'px'; };
    D = calcular();
    const colocar = () => { const p = pxa(); mirada = ''; capa.replaceChildren(guarda, letr); D.casas.forEach(k => { const b = cartelHTML(k, D), t = k.cart, x0 = Math.min(t.x, k.casaX - 3), y0 = Math.min(t.y, k.P.cumbre), x1 = Math.max(t.x + t.w, k.casaX + k.casaW + 3), y1 = Math.max(t.y + t.h, k.g); Object.assign(b.style, { left: x0 * p + 'px', top: y0 * p + 'px', width: (x1 - x0) * p + 'px', height: (y1 - y0) * p + 'px' }); Object.assign(b.firstChild.style, { left: (t.x - x0) * p + 'px', top: (t.y - y0) * p + 'px', width: t.w * p + 'px', height: t.h * p + 'px' }); b.onclick = () => elegir(k.c.id); b.ondblclick = () => abrir(k.c); b.onmouseenter = b.onfocus = () => { encima = k.c.id; }; b.onmouseleave = b.onblur = () => { encima = null; }; capa.append(b); }); tablon(tab, d, D, elegir, abrir); guia(); };
    E = K.escena(pais, { fijo(L) { D = calcular(); pintarFijo(L, D); }, vivo: (L, t) => pintarVivo(L, t, D, d), alMedir: colocar }); K.escena(tab, { fijo: L => pintarTablon(L, D), fps: 1 });
    vista.onscroll = guia; new ResizeObserver(calcular).observe(cuerpo);
  } });
})();
