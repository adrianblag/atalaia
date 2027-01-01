/* El icono de la app: Moucho, la mascota oficial, de guardia en su torre con la luna llena detrás. Con los mismos
 * píxeles que en la app: la mini de la cabecera hasta 24 celdas y, desde 32, el dibujo entero.
 *   node herramientas/icono.js            escribe src/Atalaia/Recursos/Atalaia.ico y herramientas/instalador.png
 *   node herramientas/icono.js muestra.png  y además una muestra con todos los tamaños sobre claro y oscuro
 * Cuatro dibujos (16, 20, 24 y 32 celdas); los demás tamaños son múltiplos exactos, sin suavizar. */
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const RAIZ = path.join(__dirname, '..');
const D = JSON.parse(fs.readFileSync(path.join(RAIZ, 'design/diorama/diorama.json'), 'utf8'));
const Taller = require(path.join(RAIZ, 'design/diorama/src/taller.js'));
const { figure: FIGURA, colors: COLORES } = Taller.elegir(D, D.mascots.default);

const NOCHE = ['#14163A', '#1B1F4C', '#282A62', '#3C3A7C', '#59508F'];
const LUNA = { l: '#FFF1BE', m: '#F4DA8E', halo: '#4A4683' }, ESTRELLA = '#C9D6FF';
const PIEDRA = { borde: '#23263E', luz: '#B9BED2', cara: '#8D93AC', junta: '#6A7090', sombra: '#545A78' };

const hex = c => [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16));
class Lienzo {
  constructor(n, alto = n) { this.n = n; this.alto = alto; this.p = new Uint8Array(n * alto * 4); }
  punto(x, y, c) { if (x < 0 || y < 0 || x >= this.n || y >= this.alto) return; this.p.set([...hex(c), 255], (y * this.n + x) * 4); }
  caja(x, y, w, h, c) { for (let j = y; j < y + h; j++) for (let i = x; i < x + w; i++) this.punto(i, j, c); }
  // La mascota, con los pies en la fila «y» (incluida) y centrada en «x»: entera, o la mini.
  mascota(entera, x, y) {
    const { rows, anchor: [ax, ay] } = entera ? Taller.pose(FIGURA, 'base') : Taller.mini(FIGURA);
    const izquierda = x - (entera ? ax : rows[0].length >> 1);
    rows.forEach((f, j) => [...f].forEach((k, i) => { if (k !== '.') this.punto(izquierda + i, y - (ay - 1) + j, COLORES[k]); }));
  }
  // La luna llena: un disco de «d» celdas con el canto en sombra, sus manchas y un halo de una celda. Por encima de la fila
  // «hasta»: entre las almenas se ve el cielo.
  luna(x, y, d, hasta, manchas = []) {
    const dentro = (i, j, r) => (i - (d - 1) / 2) ** 2 + (j - (d - 1) / 2) ** 2 <= r * r;
    for (let j = -2; y + j < hasta; j++) for (let i = -2; i < d + 2; i++) {
      if (dentro(i, j, d / 2)) this.punto(x + i, y + j, dentro(i + 1, j + 1, d / 2) ? LUNA.l : LUNA.m);
      else if (dentro(i, j, d / 2 + 1)) this.punto(x + i, y + j, LUNA.halo);
    }
    manchas.forEach(([i, j, w, h]) => this.caja(x + i, y + j, w, h, LUNA.m));
  }
  // Las esquinas, en escalones: lo que entra cada fila de arriba y de abajo.
  recortar(pasos) {
    const n = this.n;
    pasos.forEach((s, j) => { for (const y of [j, n - 1 - j]) for (let i = 0; i < s; i++) for (const x of [i, n - 1 - i]) this.p[(y * n + x) * 4 + 3] = 0; });
  }
}

function cielo(L, hasta) { for (let y = 0; y < L.alto; y++) L.caja(0, y, L.n, 1, NOCHE[Math.min(NOCHE.length - 1, Math.floor(y * NOCHE.length / hasta))]); }

// El pretil: almenas de «a» celdas con huecos de «h», su cornisa y el muro hasta abajo.
function atalaya(L, x, y, ancho, a, h, altoAlmena, ladrillo) {
  const abajo = L.alto, muro = y + altoAlmena;
  // El contorno oscuro, como el de la mascota: por fuera de cada almena y del muro.
  for (let i = x; i < x + ancho; i += a + h) L.caja(i - 1, y - 1, a + 2, altoAlmena + 1, PIEDRA.borde);
  L.caja(x - 1, muro - 1, ancho + 2, abajo, PIEDRA.borde);
  L.caja(x, muro, ancho, abajo - muro, PIEDRA.cara);
  for (let i = x; i < x + ancho; i += a + h) {
    L.caja(i, y, a, altoAlmena, PIEDRA.cara);
    L.caja(i, y, a, 1, PIEDRA.luz);
    L.caja(i + a - 1, y + 1, 1, altoAlmena - 1, PIEDRA.sombra);
    if (i + a < x + ancho) L.caja(i + a, muro, h, 1, PIEDRA.luz);
  }
  for (let j = muro + 2, par = 0; j < abajo; j += 3, par ^= 1) {
    L.caja(x, j, ancho, 1, PIEDRA.junta);
    for (let i = x + (par ? ladrillo >> 1 : ladrillo) - 1; i < x + ancho - 1; i += ladrillo) L.caja(i, j + 1, 1, 2, PIEDRA.junta);
  }
  L.caja(x + ancho - 1, muro, 1, abajo, PIEDRA.sombra);
}

const DIBUJOS = {
  16() { const L = new Lienzo(16); L.mascota(false, 8, 13); atalaya(L, 0, 12, 16, 4, 2, 1, 6); return L; },
  20() {
    const L = new Lienzo(20); cielo(L, 15); L.luna(2, 1, 16, 14); L.punto(1, 2, ESTRELLA);
    L.mascota(false, 10, 15); atalaya(L, 0, 15, 20, 4, 4, 2, 6); L.recortar([2, 1]); return L;
  },
  24() {
    const L = new Lienzo(24); cielo(L, 19); L.luna(2, 1, 20, 17, [[1, 6, 1, 2], [4, 2, 2, 1]]); [[2, 3], [21, 2], [22, 17]].forEach(p => L.punto(...p, ESTRELLA));
    L.mascota(false, 12, 18); atalaya(L, 2, 18, 20, 4, 4, 2, 6); L.recortar([3, 1, 1]); return L;
  },
  32() {
    const L = new Lienzo(32); cielo(L, 25); L.luna(3, 1, 26, 23, [[4, 5, 3, 2], [1, 12, 2, 2], [22, 9, 2, 2], [18, 2, 2, 1]]); [[3, 4], [28, 3], [1, 9], [30, 20]].forEach(p => L.punto(...p, ESTRELLA));
    L.mascota(true, 16, 24); atalaya(L, 2, 24, 28, 4, 4, 3, 6); L.recortar([4, 2, 1, 1]); return L;
  }
};
const TAMANOS = [[16, 16], [20, 20], [24, 24], [32, 32], [40, 20], [48, 24], [64, 32], [96, 32], [128, 32], [256, 32]];

function ampliar(L, n) {
  const k = n / L.n, p = new Uint8Array(n * n * 4);
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { const o = ((y / k | 0) * L.n + (x / k | 0)) * 4; p.set(L.p.subarray(o, o + 4), (y * n + x) * 4); }
  return p;
}
function ancha(L, k) {
  const w = L.n * k, h = L.alto * k, p = new Uint8Array(w * h * 4);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { const o = ((y / k | 0) * L.n + (x / k | 0)) * 4; p.set(L.p.subarray(o, o + 4), (y * w + x) * 4); }
  return png(p, w, h);
}
function png(p, w, h) {
  const trozo = (t, d) => {
    const b = Buffer.alloc(12 + d.length); b.writeUInt32BE(d.length, 0); b.write(t, 4, 'latin1'); d.copy(b, 8);
    b.writeUInt32BE(zlib.crc32(b.subarray(4, 8 + d.length)), 8 + d.length); return b;
  };
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr.set([8, 6, 0, 0, 0], 8);
  const filas = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) filas.set(p.subarray(y * w * 4, (y + 1) * w * 4), y * (w * 4 + 1) + 1);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), trozo('IHDR', ihdr), trozo('IDAT', zlib.deflateSync(filas, { level: 9 })), trozo('IEND', Buffer.alloc(0))]);
}
// Los pequeños, como mapa de bits de 32 bits (lo que esperan todos los lectores de .ico); el de 256, como PNG.
function dib(p, n) {
  const mascara = Math.ceil(n / 32) * 4, b = Buffer.alloc(40 + n * n * 4 + mascara * n);
  b.writeUInt32LE(40, 0); b.writeInt32LE(n, 4); b.writeInt32LE(n * 2, 8); b.writeUInt16LE(1, 12); b.writeUInt16LE(32, 14); b.writeUInt32LE(n * n * 4 + mascara * n, 20);
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
    const o = ((n - 1 - y) * n + x) * 4, a = p[o + 3], d = 40 + (y * n + x) * 4;
    if (a) b.set([p[o + 2], p[o + 1], p[o], a], d);
    else b[40 + n * n * 4 + y * mascara + (x >> 3)] |= 128 >> (x & 7);
  }
  return b;
}

// Lo que enseña el instalador mientras trabaja: la misma escena, apaisada (96 × 54 celdas a ×5).
function portada() {
  const L = new Lienzo(96, 54); cielo(L, 40);
  [[6, 8], [14, 20], [21, 5], [27, 27], [30, 9], [64, 6], [70, 15], [69, 28], [88, 24], [91, 9], [10, 33], [85, 36], [79, 5]].forEach(p => L.punto(...p, ESTRELLA));
  L.luna(34, 4, 28, 33, [[3, 7, 3, 3], [2, 15, 2, 2], [22, 5, 2, 2], [23, 19, 2, 2], [7, 3, 2, 1]]);
  L.mascota(true, 48, 34); atalaya(L, 34, 34, 28, 4, 4, 4, 6);
  return L;
}

const imagenes = TAMANOS.map(([n, d]) => ({ n, p: ampliar(DIBUJOS[d](), n) }));
const datos = imagenes.map(({ n, p }) => (n >= 256 ? png(p, n, n) : dib(p, n)));
const cabecera = Buffer.alloc(6 + 16 * datos.length); cabecera.writeUInt16LE(1, 2); cabecera.writeUInt16LE(datos.length, 4);
let donde = cabecera.length;
datos.forEach((d, i) => {
  const o = 6 + 16 * i, n = imagenes[i].n;
  cabecera.set([n & 255, n & 255], o); cabecera.writeUInt16LE(1, o + 4); cabecera.writeUInt16LE(32, o + 6); cabecera.writeUInt32LE(d.length, o + 8); cabecera.writeUInt32LE(donde, o + 12);
  donde += d.length;
});
const salida = path.join(RAIZ, 'src/Atalaia/Recursos/Atalaia.ico');
fs.writeFileSync(salida, Buffer.concat([cabecera, ...datos]));
fs.writeFileSync(path.join(__dirname, 'instalador.png'), ancha(portada(), 5));
console.log(salida, donde, 'bytes');

if (process.argv[2]) {
  const W = 820, H = 640, m = new Uint8Array(W * H * 4);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) m.set(y < H / 2 ? [243, 243, 243, 255] : [32, 32, 32, 255], (y * W + x) * 4);
  for (const base of [0, H / 2]) {
    let x0 = 12;
    for (const { n, p } of imagenes) {
      for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { const o = (y * n + x) * 4; if (p[o + 3]) m.set(p.subarray(o, o + 4), ((base + 20 + y) * W + x0 + x) * 4); }
      x0 += n + 8;
    }
    // Los cuatro dibujos, ampliados.
    x0 = 12;
    for (const d of [16, 20, 24]) {
      const p = ampliar(DIBUJOS[d](), d * 6);
      for (let y = 0; y < d * 6; y++) for (let x = 0; x < d * 6; x++) { const o = (y * d * 6 + x) * 4; if (p[o + 3]) m.set(p.subarray(o, o + 4), ((base + 165 + y) * W + x0 + x) * 4); }
      x0 += d * 6 + 12;
    }
  }
  fs.writeFileSync(process.argv[2], png(m, W, H));
}
