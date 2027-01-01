/* Kit de escena de la ventana grande: pinta a 1 píxel de arte en un búfer y lo amplía P veces sin suavizar,
 * igual que el motor del diorama. Todo sale de primitivas enteras, así que la app podrá hacer lo mismo.
 * Los colores se escriben como se ven de DÍA; K.amb() los pasa a la hora que toque (lo que da luz no pasa por ahí).
 *
 *   K.hora()                       'dia' | 'atardecer' | 'noche'   ·  K.ponerHora(h)  (null = la del reloj)
 *   K.amb('#5B8C4A', {hora, d})    color a la luz de esa hora; d = 0..1, distancia (bruma hacia el horizonte)
 *   K.lienzo(w, h)                 búfer con primitivas (ver la clase Lienzo)
 *   K.escena(nodo, {P?, fps = 10, fijo(L, E), vivo(L, t, E), alMedir(E)?})
 *                                  <canvas> a pantalla completa del nodo: «fijo» se guarda y «vivo» se pinta encima
 */
'use strict';
const K = (() => {
  const q = new URLSearchParams(location.search);
  const quieto = q.get('still') === '1';
  let horaFija = ['dia', 'atardecer', 'noche'].includes(q.get('hora')) ? q.get('hora') : null;
  const alCambiar = [];
  const hora = () => horaFija || Motor.cielo();
  function ponerHora(h) { horaFija = h; for (let i = alCambiar.length - 1; i >= 0; i--) if (alCambiar[i]() === false) alCambiar.splice(i, 1); }

  /* ── color ── */
  const memo = new Map(), largo = c => (c.length === 4 ? '#' + c[1] + c[1] + c[2] + c[2] + c[3] + c[3] : c);
  const int = c => {
    if (typeof c === 'number') return c;
    let v = memo.get(c);
    if (v === undefined) { const n = parseInt(largo(c).slice(1), 16); v = (0xFF000000 | ((n & 255) << 16) | (n & 0xFF00) | (n >>> 16)) >>> 0; memo.set(c, v); }
    return v;
  };
  const rgb = c => { const n = parseInt(largo(c).slice(1), 16); return [n >> 16, (n >> 8) & 255, n & 255]; };
  const hex = a => '#' + a.map(v => Math.max(0, Math.min(255, Math.round(v))).toString(16).padStart(2, '0')).join('');
  const mezcla = (a, b, t) => { const x = rgb(a), y = rgb(b); return hex(x.map((v, i) => v + (y[i] - v) * t)); };
  // La luz de cada hora: multiplica cada canal, sube o baja la saturación y tira hacia un tinte.
  const LUZ = {
    dia: { m: [1, 1, 1], s: 1, tinte: '#FFFFFF', f: 0, bruma: '#C9E4F2' },
    atardecer: { m: [0.98, 0.76, 0.70], s: 1.08, tinte: '#E8785A', f: 0.12, bruma: '#F2A97E' },
    noche: { m: [0.36, 0.42, 0.66], s: 0.82, tinte: '#26306E', f: 0.24, bruma: '#36427E' }
  };
  const memoAmb = new Map();
  function amb(c, op) {
    const h = (op && op.hora) || hora(), d = (op && op.d) || 0, k = c + h + d;
    let v = memoAmb.get(k);
    if (v) return v;
    const L = LUZ[h]; let a = rgb(c); const g = 0.3 * a[0] + 0.59 * a[1] + 0.11 * a[2];
    a = a.map((x, i) => (g + (x - g) * L.s) * L.m[i]);
    v = hex(a); if (L.f) v = mezcla(v, L.tinte, L.f); if (d) v = mezcla(v, L.bruma, d);
    memoAmb.set(k, v); return v;
  }
  /* ── azar con semilla y ruido ── */
  function azar(semilla) { let s = (semilla * 2654435761) >>> 0 || 1; return () => { s ^= s << 13; s >>>= 0; s ^= s >>> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; }; }
  const picadillo = (x, y, s) => { let n = Math.imul(x, 374761393) + Math.imul(y, 668265263) + Math.imul(s || 0, 1274126177); n = Math.imul(n ^ (n >>> 13), 1274126177); return ((n ^ (n >>> 16)) >>> 0) / 4294967296; };
  // Perfil de un monte: alturas enteras, suaves, para x = 0..w-1. paso = tamaño de la ondulación mayor.
  function perfil(w, base, amplitud, semilla, paso) {
    const out = [], v = (x, p, s) => { const i = Math.floor(x / p), f = x / p - i, u = f * f * (3 - 2 * f); return picadillo(i, 0, s) * (1 - u) + picadillo(i + 1, 0, s) * u; };
    for (let x = 0; x < w; x++) out.push(Math.round(base - amplitud * (0.62 * v(x, paso, semilla) + 0.26 * v(x, paso / 2.3, semilla + 7) + 0.12 * v(x, paso / 5, semilla + 13))));
    return out;
  }
  const BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]];
  const trama = (x, y, f) => f > (BAYER[y & 3][x & 3] + 0.5) / 16;       // ¿pinta este píxel con densidad f (0..1)?

  /* ── tipografía de píxel (mayúsculas, cifras y signos; para rótulos dentro de la escena, no para texto de interfaz) ── */
  const F5 = { A: '01110100011000111111100011000110001', B: '11110100011000111110100011000111110', C: '01111100001000010000100001000001111', D: '11110100011000110001100011000111110', E: '11111100001000011110100001000011111', F: '11111100001000011110100001000010000', G: '01111100001000010011100011000101111', H: '10001100011000111111100011000110001', I: '11111001000010000100001000010011111', J: '00111000100001000010000101001001100', K: '10001100101010011000101001001010001', L: '10000100001000010000100001000011111', M: '10001110111010110101100011000110001', N: '10001110011010110011100011000110001', O: '01110100011000110001100011000101110', P: '11110100011000111110100001000010000', Q: '01110100011000110001101011001001101', R: '11110100011000111110101001001010001', S: '01111100001000001110000010000111110', T: '11111001000010000100001000010000100', U: '10001100011000110001100011000101110', V: '10001100011000110001100010101000100', W: '10001100011000110101101011101110001', X: '10001100010101000100010101000110001', Y: '10001100010101000100001000010000100', Z: '11111000010001000100010001000011111', 0: '01110100011001110101110011000101110', 1: '00100011000010000100001000010001110', 2: '01110100010000100110010001000011111', 3: '11110000010000101110000010000111110', 4: '00010001100101010010111110001000010', 5: '11111100001111000001000011000101110', 6: '01110100001000011110100011000101110', 7: '11111000010001000100010000100001000', 8: '01110100011000101110100011000101110', 9: '01110100011000101111000010000101110', '!': '00100001000010000100001000000000100', '?': '01110100010000100110001000000000100', '·': '00000000000000000100000000000000000', '-': '00000000000000011111000000000000000', '+': '00000001000010011111001000010000000', ':': '00000001000000000000001000000000000', '%': '11001110010001000100010001001110011' };
  const F3 = { 0: '111101101101111', 1: '010110010010111', 2: '111001111100111', 3: '111001011001111', 4: '101101111001001', 5: '111100111001111', 6: '111100111101111', 7: '111001010010010', 8: '111101111101111', 9: '111101111001111', '%': '101001010100101', '!': '010010010000010', '+': '000010111010000', ':': '000010000010000', A: '010101111101101', B: '110101110101110', C: '011100100100011', D: '110101101101110', E: '111100110100111', F: '111100110100100', G: '011100101101011', H: '101101111101101', I: '111010010010111', J: '001001001101010', K: '101101110101101', L: '100100100100111', M: '101111111101101', N: '110101101101101', O: '010101101101010', P: '110101110100100', Q: '010101101110011', R: '110101110101101', S: '011100010001110', T: '111010010010010', U: '101101101101111', V: '101101101101010', W: '101101111111101', X: '101101010101101', Y: '101101010010010', Z: '111001010100111', '·': '000000010000000' };

  /* ── el lienzo ── */
  class Lienzo {
    constructor(w, h) { this.w = w; this.h = h; this.px = new Uint32Array(w * h); }
    limpiar() { this.px.fill(0); return this; }
    p(x, y, c) { x |= 0; y |= 0; if (x >= 0 && y >= 0 && x < this.w && y < this.h) this.px[y * this.w + x] = int(c); return this; }
    lee(x, y) { return x >= 0 && y >= 0 && x < this.w && y < this.h ? this.px[y * this.w + x] : 0; }
    r(x, y, w, h, c) {                                                                          // rectángulo relleno
      c = int(c); const x0 = Math.max(0, x | 0), x1 = Math.min(this.w, (x | 0) + (w | 0)), y1 = Math.min(this.h, (y | 0) + (h | 0));
      if (x1 > x0) for (let j = Math.max(0, y | 0); j < y1; j++) this.px.fill(c, j * this.w + x0, j * this.w + x1);
      return this;
    }
    marco(x, y, w, h, c) { return this.r(x, y, w, 1, c).r(x, y + h - 1, w, 1, c).r(x, y, 1, h, c).r(x + w - 1, y, 1, h, c); }
    caja(x, y, w, h, c, borde) { return this.r(x + 1, y, w - 2, h, borde).r(x, y + 1, w, h - 2, borde).r(x + 1, y + 1, w - 2, h - 2, c); }   // esquinas recortadas
    linea(x0, y0, x1, y1, c) {
      x0 |= 0; y0 |= 0; x1 |= 0; y1 |= 0; const dx = Math.abs(x1 - x0), dy = -Math.abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1; let e = dx + dy;
      for (;;) { this.p(x0, y0, c); if (x0 === x1 && y0 === y1) return this; const f = 2 * e; if (f >= dy) { e += dy; x0 += sx; } if (f <= dx) { e += dx; y0 += sy; } }
    }
    elipse(cx, cy, rx, ry, c) { for (let y = Math.ceil(-ry); y <= ry; y++) { const a = Math.floor(rx * Math.sqrt(Math.max(0, 1 - (y * y) / (ry * ry)))); this.r(cx - a, cy + y, 2 * a + 1, 1, c); } return this; }
    poli(pts, c) {                                                                               // polígono relleno [[x, y], …]
      let y0 = Infinity, y1 = -Infinity; pts.forEach(p => { y0 = Math.min(y0, p[1]); y1 = Math.max(y1, p[1]); });
      for (let y = Math.floor(y0); y <= y1; y++) {
        const xs = []; pts.forEach((a, i) => { const b = pts[(i + 1) % pts.length]; if ((a[1] <= y + 0.5 && b[1] > y + 0.5) || (b[1] <= y + 0.5 && a[1] > y + 0.5)) xs.push(a[0] + (y + 0.5 - a[1]) / (b[1] - a[1]) * (b[0] - a[0])); });
        xs.sort((a, b) => a - b); for (let i = 0; i + 1 < xs.length; i += 2) this.r(Math.round(xs[i]), y, Math.round(xs[i + 1]) - Math.round(xs[i]), 1, c);
      }
      return this;
    }
    franjas(x, y, w, h, colores, op) {                                                           // degradado por franjas con tramado entre ellas (nunca suave)
      const n = colores.length, alto = h / n, banda = op && op.trama != null ? op.trama : 0.5;    // banda = parte de la franja que va tramada con la siguiente
      for (let j = 0; j < h; j++) {
        const i = Math.min(n - 1, Math.floor(j / alto)), f = j / alto - i, sig = colores[Math.min(n - 1, i + 1)], den = banda ? (f - (1 - banda)) / banda : 0;
        this.r(x, y + j, w, 1, colores[i]);
        if (den > 0) for (let k = 0; k < w; k++) if (trama(x + k, y + j, den * 0.94)) this.p(x + k, y + j, sig);
      }
      return this;
    }
    filas(rows, pal, x, y, op) {                                                                 // sprite escrito a mano: filas de caracteres; '.' transparente
      const e = op && op.espejo;
      rows.forEach((f, j) => { for (let i = 0; i < f.length; i++) { const k = f[e ? f.length - 1 - i : i]; if (k !== '.') { const c = pal[k]; if (c) this.p(x + i, y + j, Array.isArray(c) ? Motor.color(c) : c); } } });
      return this;
    }
    copiar(o, x, y, op) {                                                                        // estampa otro lienzo (0 = transparente)
      x |= 0; y |= 0; const e = op && op.espejo;
      for (let j = 0; j < o.h; j++) { const Y = y + j; if (Y < 0 || Y >= this.h) continue; for (let i = 0; i < o.w; i++) { const X = x + i, v = o.px[j * o.w + (e ? o.w - 1 - i : i)]; if (v && X >= 0 && X < this.w) this.px[Y * this.w + X] = v; } }
      return this;
    }
    sprite(id, x, y, op) {                                                                       // sprite del diorama con su esquina en (x, y); op.amb = a la luz de la hora
      const S = DIORAMA.sprites[id], P = DIORAMA.palettes[(op && op.paleta) || S.palette], pal = {}, t = (op && op.tema) || Motor.tema();
      for (const k in P) { const c = Motor.color(P[k], t); pal[k] = op && op.amb ? mezcla(c, amb(c), op.amb === true ? 1 : op.amb) : c; }
      return this.filas(S.rows, pal, x, y, op);
    }
    pose(id, x, y, t, op) { Motor.piezas.pintarPose(this, id, x, y, (op && op.desde) || 0, t, (op && op.tema) || Motor.tema(), null); return this; }   // pose del diorama: esquina de su caja en (x, y)
    sala(id, estado, x, y, t, op) {                                                              // una habitación entera de 56 × 36, viva
      const B = salaDe(id), r = Motor.componer(id, estado, { t, cielo: hora(), tema: (op && op.tema) || Motor.tema() });
      B.px.fill(0); Motor.piezas.pintarCapas(B, r.capas, r.tema, t); return this.copiar(B, x, y);
    }
    contorno(c) {                                                                                // rodea lo opaco con 1 px (para sprites propios en un lienzo aparte)
      c = int(c); const o = this.px.slice(), W = this.w, H = this.h;
      for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) if (!o[y * W + x] && ((x && o[y * W + x - 1]) || (x < W - 1 && o[y * W + x + 1]) || (y && o[(y - 1) * W + x]) || (y < H - 1 && o[(y + 1) * W + x]))) this.px[y * W + x] = c;
      return this;
    }
    // Luz de un farol o una ventana: óvalo de dos niveles con el anillo exterior tramado (como los halos del diorama). fuerza 0..1
    luz(cx, cy, rx, ry, c, fuerza) {
      const [R, G, B] = rgb(c), W = this.w; fuerza = fuerza == null ? 0.5 : fuerza;
      for (let y = Math.max(0, Math.floor(cy - ry)); y <= Math.min(this.h - 1, cy + ry); y++) for (let x = Math.max(0, Math.floor(cx - rx)); x <= Math.min(W - 1, cx + rx); x++) {
        const d = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2; if (d >= 1) continue;
        const f = d < 0.22 ? fuerza : d < 0.55 ? fuerza * 0.6 : trama(x, y, (1 - d) * 1.6) ? fuerza * 0.34 : 0; if (!f) continue;
        const i = y * W + x, v = this.px[i]; if (!v) continue;
        const r = v & 255, g = (v >> 8) & 255, b = (v >> 16) & 255;                               // aclarar hacia la luz sin quemar
        this.px[i] = (0xFF000000 | (Math.round(b + (B - b) * f * 0.8) << 16) | (Math.round(g + (G - g) * f * 0.8) << 8) | Math.round(r + (R - r) * f * 0.8)) >>> 0;
      }
      return this;
    }
    // Oscurece o tiñe una zona (sombra propia, haz de luz…): prueba(x, y) → 0..1 y color
    tenir(x, y, w, h, c, prueba) {
      const [R, G, B] = rgb(c), W = this.w;
      for (let j = Math.max(0, y | 0); j < Math.min(this.h, y + h); j++) for (let i = Math.max(0, x | 0); i < Math.min(W, x + w); i++) {
        const f = typeof prueba === 'number' ? prueba : prueba(i, j); if (!f) continue; const k = j * W + i, v = this.px[k]; if (!v) continue;
        const r = v & 255, g = (v >> 8) & 255, b = (v >> 16) & 255;
        this.px[k] = (0xFF000000 | (Math.round(b + (B - b) * f) << 16) | (Math.round(g + (G - g) * f) << 8) | Math.round(r + (R - r) * f)) >>> 0;
      }
      return this;
    }
    texto(s, x, y, c, op) {                                                                      // op.f = 5 (5 × 7, por defecto) o 3 (3 × 5); op.sombra = color; op.centro
      const f = (op && op.f) || 5, F = f === 3 ? F3 : F5, h = f === 3 ? 5 : 7, a = f + 1; s = String(s).toUpperCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
      if (op && op.centro) x -= Math.floor((s.length * a - 1) / 2);
      const uno = (dx, dy, col) => [...s].forEach((k, n) => { const g = F[k]; if (g) for (let j = 0; j < h; j++) for (let i = 0; i < f; i++) if (g[j * f + i] === '1') this.p(x + n * a + i + dx, y + j + dy, col); });
      if (op && op.sombra) uno(0, 1, op.sombra); uno(0, 0, c); return this;
    }
  }
  const salas = {}, salaDe = id => salas[id] || (salas[id] = new Lienzo(...DIORAMA.rooms[id].size));
  const lienzo = (w, h) => new Lienzo(w, h);

  /* ── piezas de paisaje: punto de partida; cada boceto puede dibujar las suyas ── */
  const CIELOS = {
    dia: ['#4FA3DC', '#6FB7E6', '#8FCAEE', '#B0DAF3', '#CFE8F5', '#E9F3EE'],
    atardecer: ['#3B3B78', '#6A4A8C', '#A85A8A', '#DE7A78', '#F5A46C', '#FFD08A'],
    noche: ['#0E1330', '#141B40', '#1B2552', '#253268', '#344583', '#4A5E9F']
  };
  function cielo(L, x, y, w, h) { return L.franjas(x, y, w, h, CIELOS[hora()], { trama: 0.45 }); }
  function estrellas(L, x, y, w, h, t, op) {                                                     // solo de noche (y pocas al atardecer); titilan
    const H = hora(); if (H === 'dia') return L; const n = Math.round(w * h / ((op && op.cada) || 240) * (H === 'noche' ? 1 : 0.25)), a = azar((op && op.semilla) || 5);
    for (let i = 0; i < n; i++) { const X = x + Math.floor(a() * w), Y = y + Math.floor(a() * a() * h * 1.2), b = a(), f = Math.floor(a() * 40); if (Y >= y + h) continue;
      const on = quieto || (Math.floor(t / 250) + f) % 40 > 2; if (!on) continue; L.p(X, Y, b > 0.75 ? '#F4F0FF' : b > 0.4 ? '#A9B4E8' : '#6C79B8');
      if (b > 0.965) { L.p(X - 1, Y, '#8C98D4').p(X + 1, Y, '#8C98D4').p(X, Y - 1, '#8C98D4').p(X, Y + 1, '#8C98D4'); } }
    return L;
  }
  function luna(L, x, y, r) { L.elipse(x, y, r, r, '#FFF1BE'); a(-r * 0.35, -r * 0.2, r * 0.22); a(r * 0.25, r * 0.3, r * 0.3); a(r * 0.3, -r * 0.45, r * 0.14); function a(dx, dy, s) { L.elipse(Math.round(x + dx), Math.round(y + dy), Math.max(1, Math.round(s)), Math.max(1, Math.round(s)), '#F2D27C'); } return L; }
  function sol(L, x, y, r) { const A = hora() === 'atardecer'; L.elipse(x, y, r, r, A ? '#FFE08A' : '#FFF3B0'); L.elipse(x, y, r - 2, r - 2, A ? '#FFF0B8' : '#FFFBE0'); return L; }
  // Nube de cúmulos: (x, y) es el centro de la base; n = tamaño (1..4)
  function nube(L, x, y, n, semilla) {
    const a = azar(semilla || 3), H = hora(), c = H === 'dia' ? ['#FFFFFF', '#DCEBF5', '#B9D3E6'] : H === 'atardecer' ? ['#FFD9A8', '#E9988A', '#A8628C'] : ['#5A6BA8', '#3E4C86', '#2C3868'], w = 9 + n * 9;
    const T = lienzo(w * 2 + 8, 8 + n * 6), cx = w + 4, by = T.h - 3, bolas = [];
    for (let i = 0; i < 3 + n * 2; i++) { const f = i / (2 + n * 2) * 2 - 1; bolas.push([cx + Math.round(f * w * 0.72), by - Math.round((1 - f * f) * n * 3 * (0.6 + a() * 0.5)), 3 + Math.round((1 - Math.abs(f)) * n * 1.7 + a() * 2)]); }
    [[0, 2], [0, 1], [-1, 0]].forEach(([d, k], v) => bolas.forEach(b => T.elipse(b[0] + (v === 2 ? -1 : 0), b[1] - v, b[2] + (v === 0 ? 1 : 0) - (v === 2 ? 1 : 0), Math.max(1, b[2] - (v ? 1 : 0) - (v === 2 ? 1 : 0)), c[k])));
    T.r(cx - w, by, w * 2, T.h - by, 0); for (let i = 0; i < T.w; i++) for (let j = by; j < T.h; j++) T.px[j * T.w + i] = 0;
    return L.copiar(T, Math.round(x - cx), Math.round(y - by));
  }
  // Monte relleno desde un perfil: cara, borde iluminado, sombra tramada y motas. d = distancia (0 cerca, 1 lejos)
  function monte(L, x, alturas, hasta, c, op) {
    const d = (op && op.d) || 0, A = k => amb(k, { d }), cara = A(c), luz = A(mezcla(c, '#FFF2B0', 0.28)), som = A(mezcla(c, '#1D2A4A', 0.24)), s = (op && op.semilla) || 1;
    alturas.forEach((y, i) => { const X = x + i; L.r(X, y, 1, hasta - y, cara); const cuesta = (alturas[i + 1] || y) - (alturas[i - 1] || y);
      L.p(X, y, luz); if (cuesta <= 0) L.p(X, y + 1, luz);
      if (op && op.liso) return;
      const banda = 7 + Math.floor(picadillo(X >> 3, 5, s) * 6); for (let j = y + 2; j < Math.min(hasta, y + banda); j++) if (trama(X, j, 0.55 * (1 - (j - y) / banda))) L.p(X, j, luz);
      for (let j = y + banda; j < hasta; j++) { const r = picadillo(X, j, s); if (r > 0.9965) L.r(X, j, 3, 1, luz).p(X + 1, j - 1, luz); else if (r < 0.006) L.r(X, j, 3, 1, som); else if (trama(X, j, Math.max(0, (j - hasta + 26) / 40) + (cuesta > 0 ? 0.12 : 0)) && picadillo(X >> 2, j >> 1, s + 4) > 0.45) L.p(X, j, som); }
    });
    return L;
  }
  // Mar entre y e y + h, con brillos que se mueven y el reflejo del sol o la luna en rx
  function mar(L, x, y, w, h, t, op) {
    const H = hora(), C = H === 'dia' ? ['#8CCBE0', '#5FB0D2', '#3F93C0', '#2F7BAA', '#266892'] : H === 'atardecer' ? ['#F2A77E', '#C97C86', '#8E5A86', '#5E4476', '#41345F'] : ['#3C4F8C', '#2B3A72', '#1F2B5B', '#172148', '#111938'];
    if (!(op && op.solo)) L.franjas(x, y, w, h, C, { trama: 0.4 }); const br = H === 'dia' ? '#E8F8FF' : H === 'atardecer' ? '#FFDFA0' : '#7F93D6', k = quieto ? 0 : Math.floor(t / 300);
    for (let j = 1; j < h; j += 2) { const paso = 9 + (j >> 1) * 2; for (let i = 0; i < w; i += paso) { const r = picadillo(i, j, 9), f = (Math.floor(r * 12) + k) % 12; if (f < 4) L.r(x + i + Math.floor(r * 7) + (f >> 1), y + j, 1 + Math.min(5, j >> 3) + (f & 1), 1, mezcla(C[Math.min(4, Math.floor(j / h * 5))], br, 0.35)); } }
    if (op && op.rx != null) for (let j = 0; j < h; j += 1) { const an = 2 + j * 0.22, r = picadillo(3, j, k); if (r > 0.35) L.r(Math.round(op.rx - an * r), y + j, Math.max(1, Math.round(an * 2 * r * 0.8)), 1, mezcla(C[Math.min(4, Math.floor(j / h * 5))], br, 0.75)); }
    return L;
  }
  // Muro de sillares o mampostería: piedras de tamaño irregular, junta oscura, luz arriba y sombra abajo.
  const GRANITO = { junta: '#5E6480', cara: ['#A3A9BD', '#959BB2', '#AEB3C4', '#8C92AA'], luz: '#C9CDDA', sombra: '#7A809A', borde: '#2A2740', musgo: '#6F8F5A' };
  function muro(L, x, y, w, h, op) {
    op = op || {}; const p = op.pal || GRANITO, A = op.amb === false ? c => c : c => amb(c), s = op.semilla || 1, alto = op.alto || 5, medio = op.ancho || 9;
    L.r(x, y, w, h, A(p.junta));
    for (let f = 0, j = 0; j < h; f++, j += alto) for (let i = -Math.floor(picadillo(f, 1, s) * medio), n = 0; i < w; n++) {
      const an = Math.max(3, Math.round(medio * (0.65 + picadillo(n, f, s) * 0.7))), a0 = Math.max(0, i), a1 = Math.min(w, i + an - 1), hh = Math.min(alto - 1, h - j);
      if (a1 > a0 && hh > 0) { L.r(x + a0, y + j, a1 - a0, hh, A(p.cara[Math.floor(picadillo(n, f, s + 3) * p.cara.length)])); L.r(x + a0, y + j, a1 - a0, 1, A(p.luz)); if (hh > 2) L.p(x + a1 - 1, y + j + hh - 1, A(p.sombra)).p(x + a1 - 1, y + j + 1, A(p.sombra)); if (p.musgo && picadillo(n, f, s + 9) > (op.musgo == null ? 0.93 : 1 - op.musgo)) L.r(x + a0, y + j + hh - 1, Math.min(3, a1 - a0), 1, A(p.musgo)); }
      i += an;
    }
    return L;
  }
  // Tejado a dos aguas visto de frente (pizarra por defecto): (x, y) = esquina izquierda del alero; h = altura
  function tejado(L, x, y, w, h, op) {
    op = op || {}; const c = op.c || ['#5B6684', '#4B5572', '#6D7896'], A = k => amb(k), vuelo = op.vuelo == null ? h : op.vuelo;
    for (let j = 0; j < h; j++) { const e = Math.round((h - 1 - j) * (vuelo / h)), a = x + e, an = w - 2 * e; if (an <= 0) continue; L.r(a, y - h + j + 1, an, 1, A(c[(j >> 1) & 1]));
      for (let i = (j >> 1) & 1 ? 2 : 0; i < an; i += 4) L.p(a + i, y - h + j + 1, A(c[2 - 2 * (j & 1)] || c[1])); L.p(a, y - h + j + 1, A('#2A2740')).p(a + an - 1, y - h + j + 1, A('#2A2740')); }
    L.r(x + vuelo, y - h, w - 2 * vuelo, 1, A('#2A2740')); L.r(x, y + 1, w, 1, A('#2A2740')); return L;
  }
  function pino(L, x, y, h, op) {                                                                // (x, y) = pie del tronco
    const d = (op && op.d) || 0, A = k => amb(k, { d }), c = (op && op.c) || ['#2F6B4F', '#3F8560', '#5BA070'], an = Math.max(3, Math.round(h * 0.36));
    L.r(x, y - Math.round(h * 0.2), Math.max(1, h >> 4), Math.round(h * 0.2) + 1, A('#5A3A28')); const pisos = Math.max(2, Math.round(h / 7));
    for (let k = 0; k < pisos; k++) { const y0 = y - h + Math.round(k * h * 0.8 / pisos), hh = Math.round(h * 0.8 / pisos) + 2, a = Math.round(an * (k + 1.3) / (pisos + 0.6));
      for (let j = 0; j < hh; j++) { const m = Math.round(a * j / hh); L.r(x - m, y0 + j, 2 * m + 1, 1, A(c[1])); L.r(x + Math.ceil(m * 0.2), y0 + j, m - Math.ceil(m * 0.2) + 1, 1, A(c[0])); if (m > 0) L.p(x - m, y0 + j, A(c[2])); } }
    return L;
  }
  function arbol(L, x, y, r, op) {                                                               // copa redonda (castaño, roble); (x, y) = pie
    const c = (op && op.c) || ['#3C7A4A', '#5A9A56', '#86BE68'], d = (op && op.d) || 0, A = k => amb(k, { d }), a = azar((op && op.semilla) || x + 1), alto = Math.round(r * 1.1);
    L.r(x - 1, y - alto, Math.max(2, r >> 2), alto + 1, A('#6B4630')).p(x - 1, y - 1, A('#8A5E40')); const cy = y - alto - Math.round(r * 0.6);
    [[0, 0], [-0.55, 0.25], [0.55, 0.25], [-0.25, -0.35], [0.3, -0.3]].forEach(([i, j], n) => { const X = Math.round(x + i * r), Y = Math.round(cy + j * r), R = Math.round(r * (n ? 0.62 : 0.85)); L.elipse(X, Y, R, R, A(c[0])); });
    [[0, -0.1], [-0.5, 0.12], [0.45, 0.1], [-0.25, -0.42]].forEach(([i, j]) => { const X = Math.round(x + i * r) - 1, Y = Math.round(cy + j * r) - 1, R = Math.round(r * 0.5); L.elipse(X, Y, R, R, A(c[1])); });
    for (let i = 0; i < r * 1.6; i++) { const X = Math.round(x - r * 0.9 + a() * r * 1.4), Y = Math.round(cy - r * 0.8 + a() * r); if (L.lee(X, Y) === int(A(c[1]))) L.r(X, Y, 2, 1, A(c[2])); }
    return L;
  }
  function mata(L, x, y, op) { const c = (op && op.c) || ['#4C8A4C', '#7DB45E'], A = k => amb(k); L.p(x, y, A(c[0])).p(x + 1, y - 1, A(c[1])).p(x + 2, y, A(c[0])).p(x - 1, y - 1, A(c[1])).p(x + 1, y, A(c[0])); if (op && op.flor) L.p(x + 1, y - 2, A(op.flor)); return L; }
  function humo(L, x, y, t, op) {                                                                // chimenea: volutas que suben y se deshacen
    const k = quieto ? 6 : t / 260, c = hora() === 'noche' ? ['#6E78A8', '#56608F'] : hora() === 'atardecer' ? ['#F1C9B0', '#C79A9C'] : ['#F2F2EE', '#D3DAE0'], n = (op && op.n) || 4;
    for (let i = 0; i < n; i++) { const f = ((k + i * 24 / n) % 24) / 24, X = Math.round(x + Math.sin(f * 5 + i) * 2 + f * 5), Y = Math.round(y - f * 18), r = f < 0.25 ? 1 : f < 0.7 ? 2 : 1; if (f > 0.85) { L.p(X, Y, c[1]).p(X + 2, Y - 1, c[1]); continue; } if (r === 1) L.r(X, Y, 2, 2, c[0]).p(X + 1, Y + 1, c[1]); else L.r(X, Y - 1, 3, 5, c[1]).r(X - 1, Y, 5, 3, c[1]).r(X, Y - 1, 2, 3, c[0]).p(X - 1, Y, c[0]); }
    return L;
  }
  function farol(L, x, y, on, op) {                                                              // farolillo de 5 × 7 con la esquina en (x, y)
    const o = amb('#2A2740'); L.r(x + 1, y, 3, 1, o).r(x, y + 1, 5, 1, o).r(x, y + 6, 5, 1, o).r(x, y + 1, 1, 5, o).r(x + 4, y + 1, 1, 5, o); L.r(x + 1, y + 2, 3, 4, on ? (op && op.c) || '#FFD36B' : amb('#8B93A8')); if (on) L.r(x + 2, y + 3, 1, 2, '#FFF7D6'); return L;
  }
  function bandera(L, x, y, w, h, t, c) {                                                        // ondea hacia la derecha desde el mástil (x, y)
    const k = quieto ? 0 : Math.floor(t / 160); for (let i = 0; i < w; i++) { const d = Math.round(Math.sin((i - k) * 0.55) * Math.min(1.4, i * 0.25)); L.r(x + i, y + d, 1, h, amb(c[(i >> 2) & 1 && c.length > 2 ? 2 : 0])); L.p(x + i, y + d + h - 1, amb(c[1])); } return L;
  }
  function gaviota(L, x, y, t, op) { const c = hora() === 'noche' ? '#9AA6D8' : '#FFFFFF', s = '#8FA0B8', f = quieto ? 0 : Math.floor(t / 220 + (op && op.f || 0)) % 4; const a = [0, -1, 0, 1][f]; L.p(x, y, s).p(x - 1, y - (a < 0 ? 0 : 1) + (a > 0 ? 0 : 0), c).p(x + 1, y - (a < 0 ? 0 : 1), c).p(x - 2, y - 1 + a, c).p(x + 2, y - 1 + a, c).p(x - 3, y - 1 + a * 2, c).p(x + 3, y - 1 + a * 2, c); return L; }

  /* ── la torre: almenas, cornisa y fuste de granito. (x, y) = esquina izquierda del suelo del adarve (donde pisa el vigía) ── */
  function torre(L, x, y, ancho, alto, op) {
    op = op || {}; const p = op.pal || GRANITO, b = amb(p.borde), v = op.vuelo == null ? 3 : op.vuelo, a = op.almena || 5, hueco = op.hueco || 4;
    L.r(x + v - 1, y, ancho - 2 * v + 2, alto, b); muro(L, x + v, y, ancho - 2 * v, alto, { semilla: op.semilla || 4, pal: p, ancho: op.sillar || 8, alto: 5, musgo: op.musgo });
    for (let j = 0; j < alto; j++) { const s = Math.round((ancho - 2 * v) * 0.24); for (let i = 0; i < s; i++) if (trama(x + ancho - v - 1 - i, y + j, 1 - i / s)) { const X = x + ancho - v - 1 - i; L.tenir(X, y + j, 1, 1, amb('#4A4E70'), 0.45); } }
    for (let i = 0; i < ancho; i += 4) { L.r(x + i, y + 6, 3, 4, b).r(x + i, y + 6, 2, 3, amb(p.cara[3])); }                      // matacanes
    L.caja(x - 1, y, ancho + 2, 7, amb(p.cara[1]), b); L.r(x, y + 1, ancho, 1, amb(p.luz)); L.r(x, y + 5, ancho, 1, amb(p.sombra));
    return L;
  }
  // Almenas por delante del vigía: se pintan después de él. Mismos x, y y ancho que torre().
  function almenas(L, x, y, ancho, op) {
    op = Object.assign({ h: 4 }, op); const p = op.pal || GRANITO, b = amb(p.borde), a = op.almena || 6, n = Math.max(2, Math.round((ancho + 3) / (a + 3))), hueco = (ancho - n * a) / (n - 1), h = op.h || 6;
    for (let i = 0; i < n; i++) { const X = Math.round(x + i * (a + hueco)); L.r(X - 1, y - h, a + 2, h + 2, b).r(X, y - h + 1, a, h + 1, amb(p.cara[(i * 7) % 3])).r(X, y - h + 1, a, 1, amb(p.luz)).r(X + a - 1, y - h + 2, 1, h - 1, amb(p.sombra)); }
    L.r(x, y, ancho, 2, amb(p.cara[0])).r(x, y, ancho, 1, amb(p.luz)); return L;
  }

  /* ── la mascota de guardia ── la de ?mascota= (una de mascots.order) o, sin ella, la oficial. Sus dibujos salen del taller
   * del diorama (src/taller.js), con el gorro de la época puesto. */
  let guarda = null; const fotos = new Map();
  function ponerMascota(quien, eleccion) { const M = DIORAMA.mascots; guarda = Taller.elegir(DIORAMA, eleccion || M.order.includes(quien) ? quien : M.default, eleccion); fotos.clear(); }
  function foto(nombre, epoca) { if (!guarda) ponerMascota(q.get('mascota')); epoca = epoca && DIORAMA.seasons[epoca] ? epoca : null; const k = nombre + '|' + epoca; if (!fotos.has(k)) fotos.set(k, nombre === 'mini' ? Taller.mini(guarda.figure, false, epoca) : Taller.pose(guarda.figure, nombre, epoca)); return fotos.get(k); }
  // Por dónde sale el catalejo mirando a la derecha y lo que levanta del suelo (con dos píxeles de aire, para lo que lleva encima)
  const mascota = epoca => ({ alto: foto('base', epoca).anchor[1] + 2, catalejo: guarda.figure.spyglass });
  // Una pose con los pies en (x, y); op.amb = 0..1, cuánta luz de la hora le llega
  function pintarMascota(L, nombre, x, y, op) {
    const S = foto(nombre, op && op.epoca), n = (op && op.amb) || 0, e = op && op.espejo, pal = {}; for (const c in guarda.colors) pal[c] = n ? mezcla(guarda.colors[c], amb(guarda.colors[c]), n) : guarda.colors[c];
    return L.filas(S.rows, pal, x - (e ? S.rows[0].length - S.anchor[0] : S.anchor[0]), y - S.anchor[1], { espejo: e });
  }

  /* ── el vigía en su torre. (x, y) = suelo, centro de los pies; pinta(pose, dy) = la mascota; alto = lo que levanta ──
   * estado: 'limite' (cansado), 'duerme', 'nadie' (con alguien que espera o en calma lo lleva la escena, que sabe a quién mira) */
  function vigia(L, x, y, estado, t, pinta, alto) {
    const k = quieto ? 0 : Math.floor(t / 125);
    if (estado === 'duerme') { pinta('mesa' + (Math.floor(k / 8) & 1)); const f = quieto ? 4 : (k >> 1) % 12; if (f > 2) L.sprite('fx.zS', x + 9, y - alto - (f >> 2)); if (f > 6) L.sprite('fx.zL', x + 13, y - alto - 6 - (f >> 2)); }
    if (estado === 'limite') { pinta('cansado' + (Math.floor(k / 6) & 1)); if ((k >> 2) % 6 < 3) L.sprite('fx.gota', x + 9, y - alto + 1); }
    return L;
  }
  // El estado del vigía sale de todas las cuentas: alguien te espera > límite > trabajando o libre > todo dormido
  function estadoVigia(cuentas) {
    const hay = e => cuentas.some(c => c.sesiones.some(s => s.estado === e));
    return hay('espera') ? 'espera' : hay('trabajando') || hay('terminado') || hay('libre') ? 'calma' : cuentas.some(c => c.limite) ? 'limite' : 'duerme';
  }
  // Rótulo «ATALAIA» de 11 px de alto con «AI» en otro color (el guiño del nombre). Devuelve su ancho.
  const ROT = { A: ['..##..', '.####.', '##..##', '##..##', '##..##', '######', '######', '##..##', '##..##', '##..##'], T: ['######', '######', '..##..', '..##..', '..##..', '..##..', '..##..', '..##..', '..##..', '..##..'], L: ['##....', '##....', '##....', '##....', '##....', '##....', '##....', '##....', '######', '######'], I: ['####', '####', '.##.', '.##.', '.##.', '.##.', '.##.', '.##.', '####', '####'] };
  function rotulo(L, x, y, op) {
    op = op || {}; const c = op.c || '#FFF1CF', ai = op.ai || '#F39A78', o = op.borde || '#2A1B2E', som = op.sombra || '#A64F35', T = lienzo(56, 14); let X = 2;
    [...'ATALAIA'].forEach((k, i) => { const es = i === 4 || i === 5, g = ROT[k]; g.forEach((f, j) => { for (let n = 0; n < f.length; n++) if (f[n] === '#') T.p(X + n, 2 + j, j > 6 ? (es ? som : op.bajo || '#E5C28C') : es ? ai : c); }); X += g[0].length + 1; });
    T.contorno(o); L.copiar(T, x, y); return X + 1;
  }
  const ANCHO_ROTULO = 7 + 7 + 7 + 7 + 7 + 5 + 7 + 3;

  /* ── escena viva sobre un nodo ── */
  // Píxel de la escena: 3 × escala (entero); uno más cuando la ventana es muy grande. Todas las escenas de una ventana usan el mismo.
  function Pventana() { const d = window.devicePixelRatio || 1, base = Math.round(3 * d), v = document.querySelector('.ventana'), r = v ? v.getBoundingClientRect() : { width: innerWidth, height: innerHeight }; return Math.min(base + 1, Math.max(base, Math.floor(Math.min(r.width * d / 480, r.height * d / 300)))); }
  const escenas = [];
  function escena(nodo, op) {
    const cv = document.createElement('canvas'); cv.className = 'pixel escena'; cv.setAttribute('aria-hidden', 'true'); nodo.prepend(cv);
    const E = { cv, P: 3, w: 0, h: 0, listo: false }; let fijo, B, tmp = document.createElement('canvas'), id;
    const dpr = () => window.devicePixelRatio || 1;
    E.css = n => n * E.P / dpr();                                                                // píxeles de arte → px de CSS (para colocar HTML sobre la escena)
    E.medir = () => {
      const c = nodo.getBoundingClientRect(); if (!c.width || !c.height) return; E.P = typeof op.P === 'function' ? op.P(c.width * dpr(), c.height * dpr()) : op.P || Pventana();
      const w = Math.ceil(c.width * dpr() / E.P), h = Math.ceil(c.height * dpr() / E.P); if (w === E.w && h === E.h && E.listo && !E.sucia) return;
      E.w = w; E.h = h; cv.width = w * E.P; cv.height = h * E.P; cv.style.width = E.css(w) + 'px'; cv.style.height = E.css(h) + 'px'; tmp.width = w; tmp.height = h;
      nodo.style.setProperty('--px', E.P / dpr() + 'px'); fijo = lienzo(w, h); B = lienzo(w, h); op.fijo && op.fijo(fijo, E); E.listo = true; E.sucia = false; op.alMedir && op.alMedir(E); E.pintar();
    };
    E.pintar = t => { if (!E.listo) return; t = quieto ? 4000 : t == null ? performance.now() : t; B.px.set(fijo.px); op.vivo && op.vivo(B, t, E); tmp.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(B.px.buffer), B.w, B.h), 0, 0); const g = cv.getContext('2d'); g.imageSmoothingEnabled = false; g.drawImage(tmp, 0, 0, B.w * E.P, B.h * E.P); };
    E.rehacer = () => { E.sucia = true; E.medir(); };
    const ro = new ResizeObserver(() => E.medir()); ro.observe(nodo); let visto = nodo.isConnected; const nace = performance.now(), vive = () => { if (nodo.isConnected) visto = true; else if (visto || performance.now() - nace > 2000) { E.destruir(); return false; } return !E.muerta; };
    E.destruir = () => { if (E.muerta) return; E.muerta = true; cancelAnimationFrame(id); ro.disconnect(); const i = escenas.indexOf(E); if (i >= 0) escenas.splice(i, 1); }; alCambiar.push(() => (vive() ? (E.rehacer(), true) : false));
    const ms = 1000 / (op.fps || 10); let ultimo = 0; const tic = t => { if (!vive()) return; id = requestAnimationFrame(tic); if (t - ultimo >= ms - 2 && !document.hidden) { ultimo = t; E.pintar(t); } }; if (!quieto) id = requestAnimationFrame(tic);
    escenas.push(E); E.medir(); return E;
  }
  // Un lienzo pequeño suelto (icono, sello, gráfica…): pinta(L, t) cada vez; fps 0 = quieto
  function dibujo(w, h, pinta, op) {
    op = op || {}; const d = window.devicePixelRatio || 1, P = op.P || Math.max(1, Math.round(2 * d)), cv = document.createElement('canvas'), L = lienzo(w, h), tmp = document.createElement('canvas'); cv.className = 'pixel'; cv.width = w * P; cv.height = h * P; cv.style.width = w * P / d + 'px'; cv.style.height = h * P / d + 'px'; tmp.width = w; tmp.height = h;
    const f = t => { L.limpiar(); pinta(L, quieto ? 4000 : t); tmp.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(L.px.buffer), w, h), 0, 0); const g = cv.getContext('2d'); g.imageSmoothingEnabled = false; g.clearRect(0, 0, cv.width, cv.height); g.drawImage(tmp, 0, 0, w * P, h * P); };
    f(performance.now()); cv.repintar = () => f(performance.now()); const r = new WeakRef(cv); alCambiar.push(() => { const c = r.deref(); return c ? (c.repintar(), true) : false; });
    if (op.fps && !quieto) { let visto = false; const i = setInterval(() => { const c = r.deref(); if (!c || (visto && !c.isConnected)) return clearInterval(i); if (c.isConnected) { visto = true; if (!document.hidden) c.repintar(); } }, 1000 / op.fps); } return cv;
  }

  return { hora, ponerHora, alCambiar, quieto, amb, mezcla, int, azar, picadillo, perfil, trama, lienzo, Lienzo, CIELOS, GRANITO, LUZ,
    cielo, estrellas, luna, sol, nube, monte, mar, muro, tejado, pino, arbol, mata, humo, farol, bandera, gaviota, torre, almenas, ponerMascota, foto, mascota, pintarMascota, vigia, estadoVigia, rotulo, ANCHO_ROTULO, escena, escenas, dibujo, Pventana };
})();
window.K = K;
