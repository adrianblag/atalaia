// Referencias de oro del motor: fotogramas sacados del motor JS del boceto (design/diorama/pagina/10-motor.js) con
// Edge sin ventana y CDP. Las pruebas de Motor/OroTests.cs comparan el motor de C# con ellas píxel a píxel.
//
//   node tests/Atalaia.Tests/Motor/Oro/generar.js
//
// Se regeneran si cambia el diseño (diorama.json o el motor JS). Sin dependencias de npm (Node 24: fetch y WebSocket).
// Escribe oro.json (los casos y dónde está cada imagen) y los PNG de salas/, iconos/, glifos/, mini/ y panel/. Los PNG
// salen de un codificador propio y determinista: mismos píxeles, mismos bytes.
// Edge va con un perfil temporal, la zona Europe/Madrid (la del cielo) y sRGB. Solo cierra el Edge que lanza.
'use strict';
const fs = require('fs');
const os = require('os');
const path = require('path');
const zlib = require('zlib');
const { spawn, execFileSync } = require('child_process');

const AQUI = __dirname;
const RAIZ = path.resolve(AQUI, '..', '..', '..', '..');
const PAGINA = 'file:///' + path.join(RAIZ, 'design', 'diorama', 'boceto-v2.html').replace(/\\/g, '/');
const EDGE = process.env.EDGE || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const ESCALAS = { 2: 1, 3: 1.25, 4: 1.75 };          // P → una escala que la da
const espera = ms => new Promise(r => setTimeout(r, ms));

/* ───────────── PNG (RGBA de 8 bits, sin entrelazar) ───────────── */
const CRC = (() => {
  const t = new Uint32Array(256);
  for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; }
  return t;
})();
function crc32(buf) { let c = 0xFFFFFFFF; for (const b of buf) c = CRC[(c ^ b) & 0xFF] ^ (c >>> 8); return (c ^ 0xFFFFFFFF) >>> 0; }
function trozo(tipo, datos) {
  const t = Buffer.from(tipo, 'ascii'), largo = Buffer.alloc(4), crc = Buffer.alloc(4);
  largo.writeUInt32BE(datos.length); crc.writeUInt32BE(crc32(Buffer.concat([t, datos])));
  return Buffer.concat([largo, t, datos, crc]);
}
// Filtro por fila: el que deja la menor suma de valores absolutos (None, Sub o Up). Las filas repetidas del arte
// ampliado salen con Up a cero y se comprimen casi del todo.
function png(w, h, rgba) {
  const fila = w * 4, crudo = Buffer.alloc((fila + 1) * h);
  for (let y = 0; y < h; y++) {
    const o = y * fila, cand = [];
    for (const f of [0, 1, 2]) {
      const b = Buffer.alloc(fila);
      for (let i = 0; i < fila; i++) {
        const x = rgba[o + i], a = i >= 4 ? rgba[o + i - 4] : 0, u = y ? rgba[o - fila + i] : 0;
        b[i] = (x - (f === 1 ? a : f === 2 ? u : 0)) & 0xFF;
      }
      let s = 0; for (const v of b) s += v < 128 ? v : 256 - v;
      cand.push({ f, b, s });
    }
    const mejor = cand.reduce((m, c) => (c.s < m.s ? c : m));
    crudo[y * (fila + 1)] = mejor.f; mejor.b.copy(crudo, y * (fila + 1) + 1);
  }
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), trozo('IHDR', ihdr),
    trozo('IDAT', zlib.deflateSync(crudo, { level: 9 })), trozo('IEND', Buffer.alloc(0))]);
}
// Junta imágenes RGBA en una tira horizontal (con 1 px de separación) y dice dónde empieza cada una.
function tira(imagenes) {
  const alto = Math.max(...imagenes.map(i => i.h)), ancho = imagenes.reduce((s, i) => s + i.w + 1, -1);
  const px = Buffer.alloc(ancho * alto * 4), xs = [];
  let x0 = 0;
  for (const im of imagenes) {
    xs.push(x0);
    for (let y = 0; y < im.h; y++) im.px.copy(px, (y * ancho + x0) * 4, y * im.w * 4, (y + 1) * im.w * 4);
    x0 += im.w + 1;
  }
  return { w: ancho, h: alto, px, xs };
}

/* ───────────── Edge y CDP ───────────── */
async function lanzarEdge() {
  // Puerto 0: Edge elige uno libre y lo apunta en DevToolsActivePort, dentro de su perfil. Así solo se habla con este
  // Edge (con un puerto fijo o al azar podría responder el de otro proceso).
  const perfil = fs.mkdtempSync(path.join(os.tmpdir(), 'oro-motor-'));
  const proc = spawn(EDGE, ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--no-first-run', '--no-default-browser-check',
    '--user-data-dir=' + perfil, '--remote-debugging-port=0', '--force-device-scale-factor=1',
    '--force-color-profile=srgb', '--window-size=1400,1000', 'about:blank'], { stdio: 'ignore' });
  const matar = () => { try { execFileSync('taskkill', ['/PID', String(proc.pid), '/T', '/F'], { stdio: 'ignore' }); } catch { } };
  let ws = null;
  for (let i = 0; i < 200 && !ws; i++) {
    await espera(150);
    try {
      const [puerto, ruta] = fs.readFileSync(path.join(perfil, 'DevToolsActivePort'), 'utf8').split(/\r?\n/);
      if (puerto && ruta) ws = 'ws://127.0.0.1:' + puerto.trim() + ruta.trim();
      if (ws && [8765, 8791, 8792].includes(Number(puerto))) { matar(); throw new Error('Edge eligió un puerto vedado: ' + puerto); }
    } catch (e) { if (/vedado/.test(e.message)) throw e; }
  }
  if (!ws) { matar(); throw new Error('Edge no arranca'); }
  const sock = new WebSocket(ws);
  await new Promise((res, rej) => { sock.onopen = res; sock.onerror = rej; });
  let id = 0; const pend = new Map(), oyentes = [];
  sock.onmessage = m => {
    const d = JSON.parse(m.data);
    if (d.id && pend.has(d.id)) { const { res, rej } = pend.get(d.id); pend.delete(d.id); d.error ? rej(new Error(d.error.message)) : res(d.result); }
    else if (d.method) oyentes.forEach(f => f(d));
  };
  const send = (method, params = {}, sessionId) => new Promise((res, rej) => {
    const i = ++id; pend.set(i, { res, rej });
    sock.send(JSON.stringify(sessionId ? { id: i, method, params, sessionId } : { id: i, method, params }));
  });
  // Una pestaña con la página: «antes» corre antes que los scripts de la página (para fijar performance.now).
  async function pagina(url, antes) {
    const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
    const { sessionId } = await send('Target.attachToTarget', { targetId, flatten: true });
    const s = (m, p) => send(m, p, sessionId);
    const errores = [];
    oyentes.push(d => { if (d.sessionId === sessionId && d.method === 'Runtime.exceptionThrown') errores.push(d.params.exceptionDetails.text); });
    await s('Runtime.enable'); await s('Page.enable');
    await s('Emulation.setTimezoneOverride', { timezoneId: 'Europe/Madrid' });
    if (antes) await s('Page.addScriptToEvaluateOnNewDocument', { source: antes });
    const carga = new Promise(res => { const f = d => { if (d.sessionId === sessionId && d.method === 'Page.loadEventFired') { oyentes.splice(oyentes.indexOf(f), 1); res(); } }; oyentes.push(f); });
    await s('Page.navigate', { url });
    await carga;
    const ev = async expr => {
      const r = await s('Runtime.evaluate', { expression: expr, returnByValue: true, awaitPromise: true });
      if (r.exceptionDetails) throw new Error('eval: ' + (r.exceptionDetails.exception ? r.exceptionDetails.exception.description : r.exceptionDetails.text));
      return r.result.value;
    };
    // La página termina de montarse después de «load» (y más tarde con la máquina cargada): se espera a que esté.
    for (let i = 0; ; i++) {
      if (await ev("typeof Motor !== 'undefined' && !!Motor.datos && (!document.querySelector('.panel') || " +
        "document.querySelectorAll('.panel .card[data-cuenta] .dio canvas').length > 0)")) break;
      if (i === 100) throw new Error('La página no termina de montarse: ' + url);
      await espera(100);
    }
    await espera(200);
    return { ev, errores, cerrar: () => send('Target.closeTarget', { targetId }) };
  }
  async function cerrar() {
    try { await send('Browser.close'); } catch { }
    await espera(500);
    matar();
    try { fs.rmSync(perfil, { recursive: true, force: true }); } catch { }
  }
  return { pagina, cerrar };
}

/* ───────────── los casos ───────────── */
const T0 = 100000;   // instante de las composiciones: el reloj ya lleva un rato en marcha
// Estados de habitación (ESQUEMA §9): cada uno se pinta en las cuatro habitaciones. «desde» en ms del mismo reloj.
const ESCENAS = [
  { id: 'cerrada', room: 'cerrada', slots: [] },
  { id: 'durmiendo', room: 'durmiendo', slots: [] },
  { id: 'vacia', room: 'activa', slots: [] },
  { id: 'trabajando', room: 'activa', slots: [{ state: 'trabajando', desde: 0 }] },
  { id: 'trabajando-quieto', room: 'activa', slots: [{ state: 'trabajando', desde: 0 }], quieto: true },
  { id: 'espera', room: 'activa', slots: [{ state: 'espera', desde: -5000 }] },
  { id: 'libre', room: 'activa', slots: [{ state: 'libre', desde: -60000 }] },
  { id: 'terminado-salto', room: 'activa', slots: [{ state: 'terminado', desde: T0 - 300 }] },
  { id: 'terminado-quieto', room: 'activa', slots: [{ state: 'terminado', desde: T0 - 300 }], quieto: true },
  { id: 'terminado-luego', room: 'activa', slots: [{ state: 'terminado', desde: T0 - 60000 }] },
  { id: 'dos', room: 'activa', slots: [{ state: 'trabajando', desde: -60 }, { state: 'espera', desde: -9000 }] },
  { id: 'tres', room: 'activa', slots: [{ state: 'libre', desde: -1000 }, { state: 'terminado', desde: -99000 }, { state: 'espera', desde: -2000 }] },
  { id: 'cinco', room: 'activa', slots: [{ state: 'trabajando', desde: 0 }, { state: 'trabajando', desde: -310 }, { state: 'trabajando', desde: -170 }, { state: 'libre', desde: 0 }, { state: 'espera', desde: 0 }] },
  { id: 'doce', room: 'activa', slots: Array.from({ length: 12 }, (_, i) => ({ state: ['libre', 'trabajando', 'terminado'][i % 3], desde: -i * 777 })) },
  { id: 'limite', room: 'limite', slots: [] },
  { id: 'limite-dos', room: 'limite', slots: [{ state: 'trabajando', desde: 0 }, { state: 'libre', desde: -400 }] },
  { id: 'limite-cuatro', room: 'limite', slots: [{ state: 'espera', desde: 0 }, { state: 'trabajando', desde: -50 }, { state: 'libre', desde: 0 }, { state: 'libre', desde: 0 }] },
  // Tecleo y pausa de las ráfagas de «trabajando» (8 fps, 20 pasos): pasos 3, 7 y 13, con los dos huecos desfasados.
  ...[3, 7, 13].map(s => ({ id: 'rafaga-' + s, room: 'activa', t: T0 + s * 125 + 10, slots: [{ state: 'trabajando', desde: 0 }, { state: 'trabajando', desde: -375 }] })),
  // Con el gorro de la época: dos sesiones, saltando, en el límite y durmiendo.
  { id: 'navidad-dos', epoca: 'navidad', room: 'activa', slots: [{ state: 'trabajando', desde: -60 }, { state: 'espera', desde: -9000 }] },
  { id: 'navidad-salto', epoca: 'navidad', room: 'activa', slots: [{ state: 'terminado', desde: T0 - 300 }, { state: 'libre', desde: 0 }] },
  { id: 'navidad-limite', epoca: 'navidad', room: 'limite', slots: [{ state: 'espera', desde: 0 }] },
  { id: 'navidad-durmiendo', epoca: 'navidad', room: 'durmiendo', slots: [] },
];
const TEMAS = ['light', 'dark'], CIELOS = ['dia', 'atardecer', 'noche'];

function casosDeSalas(salas) {
  const casos = [];
  ESCENAS.forEach((esc, s) => salas.forEach((sala, r) => {
    // Muestra representativa: cada caso a una sola P. Con k = escena + habitación, tema y P van por turnos (seis k
    // seguidos cubren los seis pares tema × P), así que cada habitación pasa por los seis a lo largo de las escenas;
    // el cielo, por turnos aparte (escena + 2 × habitación), pasa por los tres en cada habitación.
    const k = s + r;
    casos.push({ id: esc.id + '.' + sala, sala, room: esc.room, slots: esc.slots, t: esc.t || T0, quieto: !!esc.quieto, epoca: esc.epoca || null,
      tema: TEMAS[k % 2], cielo: CIELOS[(s + 2 * r) % 3], p: [2, 3, 4][k % 3] });
  }));
  return casos;
}

/* ───────────── lo que corre en la página ───────────── */
// Devuelve píxeles RGBA en base64. performance.now se fija con window.__t (lo pone el script «antes»).
async function enPagina(casos, ESCALAS) {
  const D = Motor.datos;
  const b64 = u8 => { let s = ''; for (let i = 0; i < u8.length; i += 0x8000) s += String.fromCharCode.apply(null, u8.subarray(i, i + 0x8000)); return btoa(s); };
  const leer = cv => ({ w: cv.width, h: cv.height, px: b64(new Uint8Array(cv.getContext('2d').getImageData(0, 0, cv.width, cv.height).data.buffer)) });
  const r = { salas: [], iconos: [], glifos: [], mini: [], cielo: null };

  for (const c of casos.salas) {
    Motor.iniciar(D, { escala: 1, tema: c.tema, quieto: c.quieto, epoca: c.epoca });
    window.__t = c.t;
    r.salas.push(leer(Motor.lienzoSala(c.sala, { room: c.room, slots: c.slots }, { escala: ESCALAS[c.p], cielo: c.cielo, tema: c.tema })));
  }

  // Iconos: cada fotograma distinto de cada estado (el instante cae dentro de su paso) y el del still.
  const T = D.tray, tamanos = [...T.drawn, ...T.derived.map(d => d.size)];
  for (const tamano of tamanos) for (const barra of T.bars) {
    const dv = T.derived.find(d => d.size === tamano), lado = dv ? dv.from : tamano;
    for (const estado of [...T.states, ...T.optionalStates]) {
      const Po = D.poses[T.icons[lado][barra][estado]], vistos = new Set(), fotos = [];
      Motor.iniciar(D, { escala: 1, quieto: false });
      Po.seq.forEach((f, k) => {
        if (vistos.has(f)) return;
        vistos.add(f);
        window.__t = k * 1000 / Po.fps + 0.5;
        fotos.push(Object.assign({ fotograma: f }, leer(Motor.lienzoIcono(tamano, barra, estado, { escala: 1 }))));
      });
      Motor.iniciar(D, { escala: 1, quieto: true });
      window.__t = 12345;
      const quieto = leer(Motor.lienzoIcono(tamano, barra, estado, { escala: 1 }));
      r.iconos.push({ tamano, barra, estado, still: Po.seq[Po.still], fotos, quieto });
    }
  }

  // Glifos: el SVG de la página rasterizado a P píxeles por píxel. Los de color, con el grupo de su tema (la página
  // esconde el otro con CSS); los mono, de un color fijo.
  for (const p of [2, 3, 4]) for (const id of Object.keys(D.glyphs).sort()) {
    const G = D.glyphs[id];
    for (const tema of G.mono ? ['light'] : TEMAS_GLIFO(G)) {
      Motor.iniciar(D, { escala: 1, tema });
      let s = Motor.glifoSVG(id, { escala: ESCALAS[p], color: '#2B1F14' });
      s = s.replace(tema === 'light' ? /<g class="solo-oscuro">.*?<\/g>/ : /<g class="solo-claro">.*?<\/g>/, '')
        .replace(/ width="[^"]*" height="[^"]*"/, ' width="' + G.box[0] * p + '" height="' + G.box[1] * p + '"')
        .replace('<svg ', '<svg xmlns="http://www.w3.org/2000/svg" ');
      const img = new Image();
      img.src = 'data:image/svg+xml;base64,' + btoa(s);
      await img.decode();
      const cv = document.createElement('canvas');
      cv.width = G.box[0] * p; cv.height = G.box[1] * p;
      const g = cv.getContext('2d'); g.imageSmoothingEnabled = false; g.drawImage(img, 0, 0);
      r.glifos.push(Object.assign({ id, p, tema, mono: G.mono }, leer(cv)));
    }
  }
  function TEMAS_GLIFO(G) { const pal = D.palettes[G.palette]; return Object.values(pal).some(v => v.length > 1) ? ['light', 'dark'] : ['light']; }

  // Mini Clawd: cada fotograma distinto, en los dos temas, a P 2, 3 y 4, y el still.
  const M = D.poses['mini.parpadeo'];
  for (const p of [2, 3, 4]) for (const tema of ['light', 'dark']) {
    const vistos = new Set(), fotos = [];
    Motor.iniciar(D, { escala: 1, tema, quieto: false });
    M.seq.forEach((f, k) => {
      if (vistos.has(f)) return;
      vistos.add(f);
      window.__t = k * 1000 / M.fps + 0.5;
      fotos.push(Object.assign({ fotograma: f, t: window.__t }, leer(Motor.lienzoPose('mini.parpadeo', { escala: ESCALAS[p], tema }))));
    });
    r.mini.push({ p, tema, still: M.seq[M.still], fotos });
  }

  // Cielo: los cambios minuto a minuto de diciembre de 2026 a diciembre de 2027, en Europe/Madrid.
  Motor.iniciar(D, { escala: 1 });
  const desde = Date.UTC(2026, 11, 1), hasta = Date.UTC(2028, 0, 1), cambios = [];
  let antes = Motor.cielo(new Date(desde));
  for (let m = desde + 60000; m < hasta; m += 60000) {
    const c = Motor.cielo(new Date(m));
    if (c !== antes) { cambios.push([m / 60000, c]); antes = c; }
  }
  r.cielo = { desde: desde / 60000, hasta: hasta / 60000, inicial: Motor.cielo(new Date(desde)), cambios };
  return r;
}

// Panel del boceto con --demo: las salas de cada tarjeta, como las pinta la página (estadoSala de 20-panel.js), para
// comprobar de punta a punta la cuenta → estado de la sala → composición.
async function enPanel() {
  const b64 = u8 => { let s = ''; for (let i = 0; i < u8.length; i += 0x8000) s += String.fromCharCode.apply(null, u8.subarray(i, i + 0x8000)); return btoa(s); };
  const salas = [];
  for (const card of document.querySelectorAll('.panel .card[data-cuenta]')) {
    const id = card.getAttribute('data-cuenta'), cv = card.querySelector('.dio canvas');
    if (!cv || salas.some(s => s.cuenta === id)) continue;
    salas.push({ cuenta: id, w: cv.width, h: cv.height, px: b64(new Uint8Array(cv.getContext('2d').getImageData(0, 0, cv.width, cv.height).data.buffer)) });
  }
  return { escenarios: Panel.ESCENARIOS.map(e => e[0]), escala: Motor.escala, salas };
}

/* ───────────── principal ───────────── */
(async () => {
  const edge = await lanzarEdge();
  // Se escribe todo al final y solo si todo ha ido bien: una pasada fallida deja entero el oro anterior.
  const salidas = [];
  const sale = (n, w, h, px) => { salidas.push([n, png(w, h, px)]); return n; };
  const fijo = 'window.__t = 0; performance.now = () => window.__t;';
  try {
    const pag = await edge.pagina(PAGINA + '?vista=habitaciones&still=1', fijo);
    const salasIds = await pag.ev('Object.keys(Motor.datos.rooms).sort()');
    const casos = { salas: casosDeSalas(salasIds) };
    const r = await pag.ev('(' + enPagina.toString() + ')(' + JSON.stringify(casos) + ', ' + JSON.stringify(ESCALAS) + ')');
    if (pag.errores.length) throw new Error('La página dio errores: ' + pag.errores.join(' | '));
    await pag.cerrar();
    const buf = x => Buffer.from(x.px, 'base64');

    const oro = { generado: 'node tests/Atalaia.Tests/Motor/Oro/generar.js', t0: T0, salas: [], iconos: [], glifos: [], mini: [], cielo: r.cielo, panel: [] };
    casos.salas.forEach((c, i) => {
      const im = r.salas[i];
      oro.salas.push(Object.assign({}, c, { png: sale('salas/' + c.id + '.png', im.w, im.h, buf(im)) }));
    });
    // Una tira por tamaño y barra: los fotogramas distintos de cada estado y, detrás, su still.
    for (const clave of [...new Set(r.iconos.map(ic => ic.tamano + '-' + ic.barra))]) {
      const grupo = r.iconos.filter(ic => ic.tamano + '-' + ic.barra === clave);
      const imgs = grupo.flatMap(ic => [...ic.fotos, ic.quieto]).map(f => ({ w: f.w, h: f.h, px: buf(f) }));
      const t = tira(imgs), n = sale('iconos/' + clave + '.png', t.w, t.h, t.px);
      let k = 0;
      for (const ic of grupo) {
        const fotogramas = ic.fotos.map(f => ({ fotograma: f.fotograma, x: t.xs[k++] }));
        oro.iconos.push({ tamano: ic.tamano, barra: ic.barra, estado: ic.estado, still: ic.still, fotogramas, quieto: t.xs[k++], png: n });
      }
    }
    for (const p of [2, 3, 4]) for (const tema of TEMAS) {
      const gs = r.glifos.filter(g => g.p === p && g.tema === tema);
      if (!gs.length) continue;
      const t = tira(gs.map(g => ({ w: g.w, h: g.h, px: buf(g) })));
      const n = sale('glifos/P' + p + '-' + tema + '.png', t.w, t.h, t.px);
      gs.forEach((g, k) => oro.glifos.push({ id: g.id, p, tema, mono: g.mono, color: g.mono ? '#2B1F14' : null, x: t.xs[k], w: g.w, h: g.h, png: n }));
    }
    for (const m of r.mini) {
      const t = tira(m.fotos.map(f => ({ w: f.w, h: f.h, px: buf(f) })));
      oro.mini.push({ p: m.p, tema: m.tema, still: m.still, fotogramas: m.fotos.map((f, k) => ({ fotograma: f.fotograma, t: f.t, x: t.xs[k] })),
        png: sale('mini/P' + m.p + '-' + m.tema + '.png', t.w, t.h, t.px) });
    }

    // El panel de --demo, por escenario y tema, quieto y en movimiento, a 100 % (P 2), de día y con el reloj en TP.
    const TP = 1234567;
    const escenarios = await (async () => { const p = await edge.pagina(PAGINA + '?vista=panel', fijo); const e = await p.ev('Panel.ESCENARIOS.map(e => e[0])'); await p.cerrar(); return e; })();
    for (const esc of escenarios.filter(e => e !== 'errores')) for (const tema of TEMAS) for (const quieto of [true, false]) {
      const p = await edge.pagina(PAGINA + '?vista=panel&escenario=' + esc + '&theme=' + tema + '&hora=dia' + (quieto ? '&still=1' : ''),
        'window.__t = ' + TP + '; performance.now = () => window.__t;');
      const x = await p.ev('(' + enPanel.toString() + ')()');
      if (p.errores.length) throw new Error('El panel dio errores: ' + p.errores.join(' | '));
      await p.cerrar();
      if (x.escala !== 1) throw new Error('El panel no está a 100 %: ' + x.escala);
      if (!x.salas.length) throw new Error('El panel no tiene salas: ' + esc);
      const t = tira(x.salas.map(s => ({ w: s.w, h: s.h, px: buf(s) })));
      oro.panel.push({ escenario: esc, tema, quieto, t: TP, cuentas: x.salas.map((s, k) => ({ id: s.cuenta, x: t.xs[k], w: s.w, h: s.h })),
        png: sale('panel/' + esc + '-' + tema + (quieto ? '-quieto' : '') + '.png', t.w, t.h, t.px) });
    }

    // Un elemento por línea: se lee y se compara bien en un diff.
    const lineas = v => '[\n' + v.map(e => '  ' + JSON.stringify(e)).join(',\n') + '\n ]';
    const cielo = Object.assign({}, oro.cielo, { cambios: '§' });
    const texto = '{\n' + Object.entries(Object.assign({}, oro, { cielo })).map(([k, v]) => ' ' + JSON.stringify(k) + ': ' +
      (Array.isArray(v) ? lineas(v) : JSON.stringify(v).replace('"§"', lineas(oro.cielo.cambios)))).join(',\n') + '\n}\n';
    JSON.parse(texto);
    for (const d of ['salas', 'iconos', 'glifos', 'mini', 'panel']) fs.rmSync(path.join(AQUI, d), { recursive: true, force: true });
    for (const [n, datos] of salidas) { const f = path.join(AQUI, n); fs.mkdirSync(path.dirname(f), { recursive: true }); fs.writeFileSync(f, datos); }
    fs.writeFileSync(path.join(AQUI, 'oro.json'), texto);
    console.log('oro.json: ' + oro.salas.length + ' salas, ' + oro.iconos.length + ' iconos, ' + oro.glifos.length + ' glifos, ' +
      oro.mini.length + ' tiras del mini, ' + oro.cielo.cambios.length + ' cambios de cielo, ' + oro.panel.length + ' paneles');
  } finally {
    await edge.cerrar();
  }
})().catch(e => { console.error(e); process.exit(1); });
