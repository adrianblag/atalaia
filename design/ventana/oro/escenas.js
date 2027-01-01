/* Pinta la aldea del boceto (a-aldea.js) sin navegador, para comparar la app con ella píxel a píxel:
 *   node design/ventana/oro/escenas.js                    escribe oro.json (la huella de cada escena de LISTA)
 *   node design/ventana/oro/escenas.js --crudo <carpeta>  deja además cada escena en <nombre>.rgba (ancho y alto en 2 × int32, y los píxeles)
 *   node design/ventana/oro/escenas.js --tiempos          cuánto tarda en pintar lo fijo y lo vivo
 * El reloj es fijo (t = 4000 ms, quieto) o el que diga la escena. No cambia nada del boceto: solo abre sus funciones. */
'use strict';
const fs = require('fs'), path = require('path'), vm = require('vm'), crypto = require('crypto'), os = require('os'), { Worker, isMainThread, parentPort, workerData } = require('worker_threads');
const V = path.join(__dirname, '..'), lee = f => fs.readFileSync(path.join(V, f), 'utf8').replace(/\r\n/g, '\n');

// Un mundo por escena: el boceto lee la URL al cargarse
function mundo({ hora, tema, temporada, quieto, mascota }) {
  const nada = () => {}, nodo = () => new Proxy(function () {}, { get: (_, k) => (k === 'style' || k === 'dataset' ? {} : k === 'getContext' ? () => ({ measureText: s => ({ width: s.length * 6.4 }) }) : k === Symbol.toPrimitive ? () => '' : nodo()), set: () => true, apply: () => nodo() });
  const w = { console, URLSearchParams, Uint32Array, Uint8Array, Math, Map, WeakMap, Object, Array, JSON, Date, String, Number, Infinity, parseInt, isNaN, Symbol, Proxy, Set,
    location: { search: '?hora=' + hora + '&theme=' + tema + '&temporada=' + temporada + (quieto ? '&still=1' : '') + (mascota ? '&mascota=' + mascota : '') }, performance: { now: () => 1e9 }, devicePixelRatio: 1, document: nodo(), addEventListener: nada, matchMedia: () => ({ matches: false, addEventListener: nada }),
    requestAnimationFrame: nada, cancelAnimationFrame: nada, setTimeout: nada, clearTimeout: nada, setInterval: () => 0, clearInterval: nada, WeakRef, ResizeObserver: function () { return { observe: nada, disconnect: nada }; } };
  w.window = w; vm.createContext(w);
  const corre = (t, f) => vm.runInContext(t, w, { filename: f });
  corre(lee('base/generado.js') + ';window.Motor=Motor;', 'generado.js'); corre(lee('base/kit.js'), 'kit.js'); corre(lee('base/datos.js'), 'datos.js');
  corre('window.UI={iniciar(){},el(){return {}},esc:s=>s,glifo:()=>"",orden:c=>{const P={espera:0,trabajando:1,terminado:2,libre:3};return c.sesiones.slice().sort((a,b)=>P[a.estado]-P[b.estado]);},plural:(n,u,v)=>n+" "+(n===1?u:v)};', 'ui.js');
  corre(lee('temporada.js') + ';window.TEMP=TEMP;', 'temporada.js');
  const marca = "  UI.iniciar({ titulo: 'La aldea'", codigo = lee('a-aldea.js');
  if (!codigo.includes(marca)) throw new Error('a-aldea.js ha cambiado: no encuentro dónde empieza la ventana');
  corre(codigo.replace(marca, '  window.OBRA = { plan, pintarFijo, pintarVivo, pintarTablon, mirar, lienzo, elegir: (a, b) => { elegida = a; encima = b; } };\n' + marca), 'a-aldea.js');
  corre('Motor.iniciar(DIORAMA, { escala: 1, tema: ' + JSON.stringify(tema) + ', quieto: K.quieto, hora: null, epoca: TEMP.epoca() });', 'inicio.js'); return w;
}

const LISTA = [];
const pon = (nombre, o) => LISTA.push(Object.assign({ nombre, w: 640, h: 333, p: 3, n: 4, hora: 'dia', tema: 'light', temporada: 'verano', escenario: 'normal', quieto: true, t: 4000, tablon: false, elegida: null, encima: null }, o));
const HORAS = ['dia', 'atardecer', 'noche'], EPOCAS = ['navidad', 'invierno', 'primavera', 'verano', 'otono'];
for (const hora of HORAS) for (const tema of ['light', 'dark']) { pon('4-' + hora + '-' + tema, { hora, tema, tablon: true }); pon('8-' + hora + '-' + tema, { hora, tema, n: 8, w: 640, h: 333 }); }
for (const temporada of EPOCAS) for (const hora of HORAS) { pon('4-' + temporada + '-' + hora, { temporada, hora, tablon: hora === 'dia' }); pon('lado-' + temporada + '-' + hora, { temporada, hora, w: 373, h: 229 }); }
for (const temporada of EPOCAS) pon('8-' + temporada, { temporada, n: 8, hora: 'atardecer', tema: 'dark' });
for (const [w, h] of [[640, 333], [480, 289], [373, 229]]) for (const n of [1, 2, 3, 4, 8]) pon('n' + n + '-' + w + 'x' + h, { n, w, h, hora: 'noche', temporada: 'otono', tema: 'dark' });
for (const escenario of ['limite', 'calma', 'cerrado']) for (const n of [4, 8]) pon(n + '-' + escenario, { n, escenario, hora: 'noche' });
for (const t of [0, 1130, 2470, 5210, 9990, 13370, 20500, 31000]) for (const [hora, temporada] of [['dia', 'primavera'], ['noche', 'navidad']]) pon('viva-' + hora + '-' + t, { t, hora, temporada, quieto: false, escenario: t % 20 ? 'normal' : 'calma' });
pon('elegida', { elegida: 'trabajo2', encima: 'google' }); pon('elegida-oscuro', { elegida: 'personal', encima: 'google', tema: 'dark' }); pon('grande-p4', { w: 640, h: 340, p: 4, n: 4, hora: 'atardecer' });

// Cada mascota, haciendo algo distinto: avisar, otear, cansada o dormida
const MASCOTAS = JSON.parse(lee('../diorama/diorama.json')).mascots.order, GUARDIA = [['normal', 4300], ['calma', 2000], ['limite', 1500], ['normal', 4125], ['cerrado', 3000]];
MASCOTAS.forEach((mascota, i) => { const [escenario, t] = GUARDIA[i % 5]; pon('vigia-' + mascota, { mascota, escenario, t, quieto: false, w: 373, h: 229, hora: HORAS[i % 3], temporada: i & 1 ? 'navidad' : 'primavera' }); });

function pinta(e) {
  const m = mundo(e), O = m.OBRA, cs = m.DATOS.cuentas(e.n, e.escenario), d = { cuentas: cs, bitacora: [], vigia: m.K.estadoVigia(cs) };
  // devicePixelRatio 1: P la da la escena, y con ella pxa(); la gráfica usa el píxel de interfaz (2)
  const D = O.plan(e.w, e.h, cs, e.p); O.elegir(e.elegida, e.encima); D.bitacora = [];
  D.anchoLetrero = q => ({ w: Math.ceil((q.txt.length * 6.4 + 40) / e.p) + 2, h: Math.max(10, Math.ceil(26 / e.p)) });
  const F = O.lienzo(e.w, D.h), t0 = process.hrtime.bigint(); O.pintarFijo(F, D); const t1 = process.hrtime.bigint();
  const L = O.lienzo(e.w, D.h); L.px.set(F.px); O.pintarVivo(L, e.t, D, d); const t2 = process.hrtime.bigint();
  const r = { fijo: F, vivo: L, D, msFijo: Number(t1 - t0) / 1e6, msVivo: Number(t2 - t1) / 1e6 };
  if (e.tablon) { r.tablon = O.lienzo(D.tabW, e.h); O.pintarTablon(r.tablon, D); }
  if (e.repite) { const a = process.hrtime.bigint(); for (let i = 0; i < 100; i++) { L.px.set(F.px); O.pintarVivo(L, e.t + i * 100, D, d); } r.msVivo = Number(process.hrtime.bigint() - a) / 1e8; }
  return r;
}
// Los píxeles del boceto van en ABGR; la app los guarda en ARGB. La huella es la de la app
const argb = px => { const b = Buffer.alloc(px.length * 4); for (let i = 0; i < px.length; i++) { const v = px[i]; b.writeUInt32LE(v ? ((0xFF000000 | ((v & 255) << 16) | (v & 0xFF00) | ((v >>> 16) & 255)) >>> 0) : 0, i * 4); } return b; };
const huella = L => crypto.createHash('sha256').update(argb(L.px)).digest('hex').slice(0, 24);

// Una escena entera: sus huellas y, con carpeta, sus píxeles
function hecha(e, carpeta) {
  const r = pinta(e), guarda = (sufijo, L) => { if (!carpeta) return; const c = Buffer.alloc(8); c.writeInt32LE(L.w, 0); c.writeInt32LE(L.h, 4); fs.writeFileSync(path.join(carpeta, e.nombre + sufijo + '.rgba'), Buffer.concat([c, argb(L.px)])); };
  guarda('.fijo', r.fijo); guarda('.vivo', r.vivo); if (r.tablon) guarda('.tablon', r.tablon);
  return { ...e, alto: r.D.h, fijo: huella(r.fijo), vivo: huella(r.vivo), tabla: r.tablon ? huella(r.tablon) : null };
}

if (!isMainThread) parentPort.on('message', i => parentPort.postMessage([i, hecha(LISTA[i], workerData)]));
else if (process.argv.includes('--tiempos')) {
  for (const e of [{ ...LISTA[0], repite: true }, { ...LISTA.find(x => x.nombre === '8-noche-dark'), repite: true, quieto: false }]) { const r = pinta(e); console.log(e.nombre, 'fijo', r.msFijo.toFixed(0) + ' ms', 'vivo', r.msVivo.toFixed(1) + ' ms'); }
} else {
  // Cada escena es un mundo aparte: se reparten entre la mitad de los núcleos (8 como mucho)
  const i = process.argv.indexOf('--crudo'), carpeta = i > 0 ? process.argv[i + 1] : null, salida = [], hilos = Math.max(1, Math.min(8, os.cpus().length >> 1)); let sig = 0, hechas = 0;
  if (carpeta) fs.mkdirSync(carpeta, { recursive: true });
  for (let k = 0; k < hilos; k++) {
    const w = new Worker(__filename, { workerData: carpeta }), otra = () => (sig < LISTA.length ? w.postMessage(sig++) : w.terminate());
    w.on('error', e => { throw e; }); w.on('message', ([n, r]) => { salida[n] = r; otra(); if (++hechas === LISTA.length) { fs.writeFileSync(path.join(__dirname, 'oro.json'), '[\n' + salida.map(x => ' ' + JSON.stringify(x)).join(',\n') + '\n]\n'); console.log(salida.length + ' escenas'); } }); otra();
  }
}
