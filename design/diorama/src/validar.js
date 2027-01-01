'use strict';
/* Dueño: arquitecto.
 *
 * Comprobaciones globales del contrato. Devuelve {errores, avisos, info}: un
 * error hace fallar gen.js; un aviso solo se enseña. Las comprobaciones propias
 * de cada dueño están en su módulo (función comprobar) y gen.js las ejecuta
 * aparte, así que este archivo no hace falta tocarlo para añadir otras.
 *
 * Grupos:
 *   A. Forma (protege el cargador de C#): campos conocidos y obligatorios, sin
 *      null, arrays de un solo tipo, mismo tipo en cada campo, enteros, ASCII.
 *   B. Colores y paletas.            C. Sprites.          D. Poses.
 *   E. Ocupantes.                    F. Habitaciones (y composición en el lienzo).
 *   G. Regla de composición.         H. Cielo.            I. Bandeja.
 *   J. Glifos.                       K. Tokens (tipografía y contraste AA; pares sin repetir).
 *   L. Regla P.                      M. Identificadores.  N. Sprites sin usar (aviso).
 *   P. Gorros de la época en las habitaciones.
 *   O. Poses que la app pide por nombre.  K bis. Movimiento (tokens.motion).
 *   D bis. Poses de una vez: solo en los estados de hueco de un ocupante.
 */
const U = require('./util');
const F = require('./formato');

const W = 56, H = 36;
const ESTADOS_SALA = ['cerrada', 'durmiendo', 'activa', 'limite'];
const ESTADOS_HUECO = ['trabajando', 'espera', 'libre', 'terminado'];
const ESTADOS_OCUPANTE = ESTADOS_HUECO.concat(['durmiendo', 'limite']);
const CIELOS = ['dia', 'atardecer', 'noche'];
const BANDEJA_TAMANOS = [16, 20, 24, 28, 32];
const BANDEJA_DERIVADOS = [36, 40, 48];
const BANDEJA_ESTADOS = ['reposo', 'trabajando', 'espera', 'limite'];
const BARRAS = ['claro', 'oscuro'];
const TEMAS = ['light', 'dark'];
const FAMILIAS = ['Segoe UI Variable Text', 'Segoe UI Variable Display'];
const ID = /^[A-Za-z0-9]+([.-][A-Za-z0-9]+)*$/;
const CARACTER = /^[A-Za-z0-9]$/;
// Poses que la app pide por su id (no salen de ningún diccionario del contrato): el mini Clawd de
// la cabecera y de «Esperando al navegador…».
const POSES_APP = ['mini.parpadeo'];

function validar(D) {
  const errores = [], avisos = [], info = { contraste: [] };
  const err = m => { errores.push(m); };
  const esEntero = v => Number.isInteger(v);
  const par2 = v => Array.isArray(v) && v.length === 2 && v.every(esEntero);

  /* ── A. forma ── */
  const tipos = {};
  function tipo(v) { return v === null ? 'null' : Array.isArray(v) ? 'array' : typeof v; }
  function recorrer(v, ruta, real) {
    const t = tipo(v);
    if (t === 'null') { err('Valor null en ' + real + ' (el cargador de C# no los admite)'); return; }
    if (tipos[ruta] && tipos[ruta] !== t) err('Campo polimórfico ' + ruta + ': ' + tipos[ruta] + ' y ' + t + ' (en ' + real + ')');
    tipos[ruta] = tipos[ruta] || t;
    if (t === 'number') {
      if (!Number.isFinite(v)) err('Número no finito en ' + real);
      else if (!F.DECIMALES.has(ruta) && !esEntero(v)) err('Se espera un entero en ' + real + ': ' + v);
    } else if (t === 'string') {
      if (!/^[\x20-\x7E]*$/.test(v)) err('Texto no ASCII en ' + real + ': ' + JSON.stringify(v));
    } else if (t === 'array') {
      const ts = new Set(v.map(tipo));
      if (ts.size > 1) err('Array con tipos mezclados en ' + real + ': ' + [...ts].join(', '));
      v.forEach((x, i) => recorrer(x, ruta + '[]', real + '[' + i + ']'));
    } else if (t === 'object') {
      if (F.DICCIONARIOS.has(ruta)) {
        for (const k in v) recorrer(v[k], F.hijo(ruta, k), real + '.' + k);
      } else if (F.REGISTROS[ruta]) {
        const permitidos = F.campos(ruta);
        for (const k in v) if (permitidos.indexOf(k) < 0) err('Campo desconocido «' + k + '» en ' + (real || 'la raíz'));
        F.obligatorios(ruta).forEach(k => { if (!(k in v)) err('Falta el campo «' + k + '» en ' + (real || 'la raíz')); });
        for (const k in v) recorrer(v[k], F.hijo(ruta, k), real ? real + '.' + k : k);
      } else err('Objeto fuera del esquema en ' + real + ' (ruta ' + ruta + ')');
    }
  }
  recorrer(D, '', '');
  if (D.version !== F.VERSION) err('version tiene que ser ' + F.VERSION);
  if (errores.length) return { errores, avisos, info };   // sin forma no sigue: el resto daría errores en cadena

  const PAL = D.palettes, SPR = D.sprites, POS = D.poses;
  const salaEstados = D.composition.roomStates, huecoEstados = D.composition.slotStates;

  /* ── M. identificadores ── */
  [['palettes', PAL], ['sprites', SPR], ['poses', POS], ['occupants', D.occupants], ['rooms', D.rooms], ['glyphs', D.glyphs],
    ['tokens.colors', D.tokens.colors], ['tokens.fonts', D.tokens.fonts], ['tokens.sizes', D.tokens.sizes], ['tokens.pixels', D.tokens.pixels],
    ['tokens.motion', D.tokens.motion || {}]].forEach(([s, o]) => {
    for (const k in o) if (!ID.test(k)) err('Identificador no válido en ' + s + ': «' + k + '»');
  });

  /* ── B. colores y paletas ── */
  function colorOk(c, donde) {
    if (!Array.isArray(c) || c.length < 1 || c.length > 2) { err('Color con ' + (Array.isArray(c) ? c.length : 0) + ' entradas en ' + donde + ' (se esperan 1 o 2)'); return false; }
    let ok = true;
    c.forEach(x => { if (typeof x !== 'string' || !U.HEX.test(x)) { err('Color no válido en ' + donde + ': ' + x + ' (se espera #RRGGBB, sin alfa, en mayúsculas)'); ok = false; } });
    return ok;
  }
  for (const p in PAL) {
    if (!Object.keys(PAL[p]).length) err('Paleta vacía: ' + p);
    for (const ch in PAL[p]) {
      if (!CARACTER.test(ch)) err('Carácter de paleta no válido en ' + p + ': «' + ch + '» (solo letras y cifras)');
      colorOk(PAL[p][ch], 'palettes.' + p + '.' + ch);
    }
  }
  const existePal = (id, donde) => { if (!PAL[id]) { err('Paleta inexistente «' + id + '» en ' + donde); return false; } return true; };
  // Cada carácter de unas filas tiene color en la paleta que le toca.
  function filasOk(rows, palId, donde, opciones) {
    const o = opciones || {};
    if (!Array.isArray(rows) || !rows.length) { if (!o.vacias) err('Sin filas en ' + donde); return null; }
    const w = rows[0].length;
    if (!w) { err('Filas vacías en ' + donde); return null; }
    let mal = false;
    rows.forEach((r, j) => { if (r.length !== w) { err('Filas irregulares en ' + donde + ' (fila ' + j + ': ' + r.length + ' en vez de ' + w + ')'); mal = true; } });
    if (mal) return null;
    const pal = palId ? PAL[palId] : null, sin = new Set();
    let opacos = 0;
    rows.forEach(r => { for (const c of r) { if (c === '.') { if (o.completo) sin.add('.'); continue; } opacos++; if (pal && !(c in pal)) sin.add(c); } });
    if (sin.has('.')) { err('Hueco transparente en ' + donde + ' (tiene que ser completo)'); sin.delete('.'); }
    if (sin.size) err('Caracteres sin color en ' + donde + ' (paleta ' + palId + '): ' + [...sin].join(''));
    if (!opacos && !o.vacias) err('Sin ningún píxel opaco en ' + donde);
    return [w, rows.length];
  }

  /* ── C. sprites ── */
  const dims = {};
  for (const id in SPR) {
    const s = SPR[id];
    if (!existePal(s.palette, 'sprite ' + id)) continue;
    const d = filasOk(s.rows, s.palette, 'sprite ' + id);
    if (d) dims[id] = d;
    if (!par2(s.anchor)) err('Ancla no válida en ' + id);
    else if (d && (s.anchor[0] < 0 || s.anchor[1] < 0 || s.anchor[0] > d[0] || s.anchor[1] > d[1])) err('Ancla fuera del sprite en ' + id + ': ' + s.anchor.join(',') + ' (va de 0,0 a ' + d.join(',') + ')');
  }
  // Píxeles opacos de un sprite, relativos a su esquina.
  const opacos = {};
  function pix(id) {
    if (opacos[id]) return opacos[id];
    const out = []; SPR[id].rows.forEach((r, j) => { for (let i = 0; i < r.length; i++) if (r.charAt(i) !== '.') out.push([i, j]); });
    return (opacos[id] = out);
  }
  // ¿Pinta algo fuera de [0,w)×[0,h) un sprite con su ancla en (x, y)? Devuelve el primer píxel fuera o null.
  function fuera(id, x, y, w, h) {
    const s = SPR[id], x0 = x - s.anchor[0], y0 = y - s.anchor[1];
    for (const [i, j] of pix(id)) { const X = x0 + i, Y = y0 + j; if (X < 0 || Y < 0 || X >= w || Y >= h) return [X, Y]; }
    return null;
  }

  /* ── D. poses ── */
  const poseOk = {};
  for (const id in POS) {
    const P = POS[id], donde = 'pose ' + id;
    let ok = true;
    if (!esEntero(P.fps) || P.fps < 1 || P.fps > 60) { err('fps fuera de 1-60 en ' + donde); ok = false; }
    if (!P.frames.length) { err('Pose sin fotogramas: ' + id); continue; }
    if (!P.seq.length) { err('Pose sin secuencia: ' + id); continue; }
    P.seq.forEach(i => { if (!esEntero(i) || i < 0 || i >= P.frames.length) { err('seq apunta a un fotograma que no existe en ' + donde + ': ' + i); ok = false; } });
    P.frames.forEach((fr, i) => { if (P.seq.indexOf(i) < 0) err('Fotograma ' + i + ' sin usar en la secuencia de ' + donde); });
    if (!esEntero(P.still) || P.still < 0 || P.still >= P.seq.length) { err('still no válido en ' + donde + ' (índice dentro de seq, 0-' + (P.seq.length - 1) + ')'); ok = false; }
    if (P.once && !('then' in P)) err('Pose de una vez sin «then» en ' + donde);
    if (!P.once && 'then' in P) err('«then» en una pose en bucle: ' + id);
    if ('then' in P && huecoEstados.indexOf(P.then) < 0) err('«then» tiene que ser un estado de hueco (' + huecoEstados.join(', ') + ') en ' + donde + ': ' + P.then);
    if (P.once && esEntero(P.still) && P.still !== P.seq.length - 1) err('En una pose de una vez, still es el último paso (' + (P.seq.length - 1) + '), el estado final que la sustituye sin movimiento: ' + donde + ' tiene ' + P.still);
    if (!par2(P.box) || P.box[0] < 1 || P.box[1] < 1) { err('Caja no válida en ' + donde); continue; }
    if (!par2(P.origin) || P.origin[0] < 0 || P.origin[1] < 0 || P.origin[0] > P.box[0] || P.origin[1] > P.box[1]) err('origin fuera de la caja en ' + donde);
    P.frames.forEach((fr, fi) => fr.forEach(c => {
      if (!SPR[c.sprite]) { err('Sprite inexistente «' + c.sprite + '» en ' + donde + ', fotograma ' + fi); ok = false; return; }
      const f = fuera(c.sprite, c.x, c.y, P.box[0], P.box[1]);
      if (f) { err('Fuera de la caja ' + P.box.join(' × ') + ' en ' + donde + ', fotograma ' + fi + ': ' + c.sprite + ' pinta en ' + f.join(',')); ok = false; }
    }));
    poseOk[id] = ok;
  }
  const existePose = (id, donde) => { if (!POS[id]) { err('Pose inexistente «' + id + '» en ' + donde); return false; } return true; };
  // Pinta una pose con su origin en (ox, oy) de un lienzo w × h: ¿sale algo?
  function poseEn(poseId, ox, oy, w, h, donde) {
    const P = POS[poseId]; if (!P || !poseOk[poseId]) return;
    const dx = ox - P.origin[0], dy = oy - P.origin[1];
    for (let fi = 0; fi < P.frames.length; fi++) for (const c of P.frames[fi]) {
      const f = fuera(c.sprite, c.x + dx, c.y + dy, w, h);
      if (f) { err('Fuera de la habitación (' + w + ' × ' + h + ') en ' + donde + ': ' + poseId + ', fotograma ' + fi + ', ' + c.sprite + ' en ' + f.join(',')); return; }
    }
  }
  function capasOk(capas, donde) {
    capas.forEach((L, i) => {
      if (L.z !== 'back' && L.z !== 'front') err('z no válido en ' + donde + '[' + i + ']: ' + L.z);
      existePose(L.pose, donde + '[' + i + ']');
      if (L.when) whenOk(L.when, donde + '[' + i + ']');
    });
  }
  function whenOk(w, donde) {
    // Una lista presente tiene al menos un valor: vacía no se cumpliría nunca (el motor no la pinta),
    // y un cargador que lea «falta» como «[]» la tomaría por «sin condición». Sin listas, sin when.
    if (!Object.keys(w).length) err('when vacío en ' + donde + ' (sin condiciones, quítalo)');
    for (const k in w) if (Array.isArray(w[k]) && !w[k].length) err('Lista vacía en el when de ' + donde + ': ' + k + ' (no se cumpliría nunca; si no filtra, quítala)');
    (w.theme || []).forEach(t => { if (TEMAS.indexOf(t) < 0) err('Tema desconocido en ' + donde + ': ' + t); });
    (w.sky || []).forEach(t => { if (D.sky.names.indexOf(t) < 0) err('Cielo desconocido en ' + donde + ': ' + t); });
    (w.state || []).forEach(t => { if (salaEstados.indexOf(t) < 0) err('Estado de habitación desconocido en ' + donde + ': ' + t); });
  }

  // Dónde se usa cada pose: las de una vez solo pueden ir en los estados de hueco de un ocupante,
  // que es el único sitio donde se aplica «then».
  const enHueco = new Set(), otrosUsos = {};
  const usar = (id, otro) => { if (!POS[id]) return; if (!otro) enHueco.add(id); else (otrosUsos[id] = otrosUsos[id] || []).push(otro); };

  /* ── E. ocupantes ── */
  for (const oc in D.occupants) {
    const O = D.occupants[oc];
    existePal(O.palette, 'ocupante ' + oc);
    ESTADOS_OCUPANTE.forEach(e => { if (!O.states[e] || !O.states[e].length) err('El ocupante ' + oc + ' no tiene imagen para «' + e + '»'); });
    for (const e in O.states) {
      if (ESTADOS_OCUPANTE.indexOf(e) < 0) err('Estado desconocido «' + e + '» en el ocupante ' + oc);
      const q = 'occupants.' + oc + '.states.' + e;
      capasOk(O.states[e], q);
      const unaVez = O.states[e].filter(L => POS[L.pose] && POS[L.pose].once);
      if (unaVez.length > 1) err('Como mucho una capa de una vez por estado: ' + q + ' tiene ' + unaVez.length);
      O.states[e].forEach(L => usar(L.pose, huecoEstados.indexOf(e) >= 0 ? null : q));
    }
  }

  /* ── G. regla de composición ── */
  const C = D.composition;
  const mismos = (a, b) => a.length === b.length && a.every(x => b.indexOf(x) >= 0);
  if (!mismos(C.roomStates, ESTADOS_SALA)) err('composition.roomStates tiene que ser ' + ESTADOS_SALA.join(', '));
  if (!mismos(C.slotStates, ESTADOS_HUECO)) err('composition.slotStates tiene que ser ' + ESTADOS_HUECO.join(', '));
  if (!mismos(C.priority, C.slotStates) || C.priority.join() !== 'espera,trabajando,terminado,libre') err('composition.priority tiene que ser espera > trabajando > terminado > libre');
  if (!esEntero(C.maxVisible) || C.maxVisible < 1) err('composition.maxVisible no válido');
  C.slotStates.forEach(e => { if (C.lights.indexOf(C.lightBySlotState[e]) < 0) err('Sin luz válida para el estado de hueco ' + e); });
  ['lightEmptySlot', 'lightClosed', 'lightAsleep', 'lightAtLimit'].forEach(k => { if (C.lights.indexOf(C[k]) < 0) err('composition.' + k + ' no es una luz: ' + C[k]); });
  const B = C.badge;
  [B.board, B.plus].concat(B.digits).forEach(s => {
    if (!SPR[s]) err('Sprite del cartel inexistente: ' + s);
    else if (SPR[s].anchor[0] !== 0 || SPR[s].anchor[1] !== 0) err('Los sprites del cartel van con el ancla en 0,0: ' + s + ' la tiene en ' + SPR[s].anchor.join(','));
  });
  if (B.digits.length !== 10) err('El cartel necesita 10 cifras');
  if (!esEntero(B.max) || B.max < 1 || B.max > 9) err('composition.badge.max tiene que estar entre 1 y 9');
  const tabla = dims[B.board];
  if (tabla) [[B.plus, B.plusAt]].concat(B.digits.map(d => [d, B.digitAt])).forEach(([s, at]) => {
    if (SPR[s] && fuera(s, at[0], at[1], tabla[0], tabla[1])) err('El cartel: ' + s + ' no cabe en la tabla');
  });

  /* ── F. habitaciones ── */
  for (const id in D.rooms) {
    const R = D.rooms[id], donde = 'habitación ' + id;
    if (!D.occupants[R.occupant]) err('Ocupante inexistente «' + R.occupant + '» en ' + donde);
    if (R.size[0] !== W || R.size[1] !== H) err('La ' + donde + ' no mide 56 × 36');
    if (!existePal(R.palette, donde) || !existePal(R.closedPalette, donde)) continue;
    const a = Object.keys(PAL[R.palette]).sort().join(''), b = Object.keys(PAL[R.closedPalette]).sort().join('');
    if (a !== b) err('La paleta cerrada de ' + id + ' no tiene los mismos caracteres que la normal');
    // Fondo completo.
    if (R.back.x !== 0 || R.back.y !== 0 || R.back.rows.length !== H || R.back.rows.some(r => r.length !== W)) err('El fondo de ' + id + ' tiene que ser de 56 × 36 en 0,0');
    filasOk(R.back.rows, R.palette, donde + ' (fondo)', { completo: true });
    if ('z' in R.back || 'when' in R.back) err('El fondo de ' + id + ' no lleva z ni when');
    // Parches dentro de la habitación.
    function parcheOk(p, que, conZ) {
      if (conZ && p.z !== 'back' && p.z !== 'front') err('z no válido en ' + que);
      if (!conZ && ('z' in p || 'when' in p)) err('Este parche no lleva z ni when: ' + que);
      const d = filasOk(p.rows, R.palette, que);
      if (d && (p.x < 0 || p.y < 0 || p.x + d[0] > W || p.y + d[1] > H)) err('Parche fuera de la habitación: ' + que);
      if (p.when) whenOk(p.when, que);
      return d;
    }
    R.windows.forEach((v, i) => {
      const q = donde + ', ventana ' + i;
      if (v.x < 0 || v.y < 0 || v.x + v.w > W || v.y + v.h > H || v.w < 3 || v.h < 3) err('Ventana fuera de la habitación: ' + q);
      if (!mismos(Object.keys(v.skies), D.sky.names)) err('La ' + q + ' necesita los cielos ' + D.sky.names.join(', '));
      for (const c in v.skies) {
        const p = v.skies[c], d = parcheOk(p, q + ', cielo ' + c, false);
        if (d && (p.x !== v.x + 1 || p.y !== v.y + 1 || d[0] !== v.w - 2 || d[1] !== v.h - 2)) err('El cielo ' + c + ' de la ' + q + ' tiene que cubrir el interior de la ventana');
        if (p.rows.some(r => r.indexOf('.') >= 0)) err('El cielo ' + c + ' de la ' + q + ' tiene huecos transparentes (tiene que ser completo)');
      }
    });
    R.patches.forEach((p, i) => parcheOk(p, donde + ', parche ' + i, true));
    // Huecos y luces.
    if (R.slots.length !== C.maxVisible) err('La ' + donde + ' tiene ' + R.slots.length + ' huecos y la regla dice ' + C.maxVisible);
    R.slots.forEach((s, i) => {
      const q = donde + ', hueco ' + i;
      if (s.x < 0 || s.y < 0 || s.x > W || s.y > H) err('Hueco fuera de la habitación: ' + q);
      C.lights.forEach(nv => { if (!s.lights[nv]) err('Falta la luz «' + nv + '» en ' + q); });
      for (const nv in s.lights) {
        if (C.lights.indexOf(nv) < 0) err('Luz desconocida «' + nv + '» en ' + q);
        const L = s.lights[nv];
        for (const oc in L.lit) {
          const lit = L.lit[oc], q2 = q + ', luz ' + nv;
          if (oc !== R.occupant) { err('La clave de lit es el ocupante de la habitación (' + R.occupant + '), no «' + oc + '»: ' + q2); continue; }
          const Oc = D.occupants[oc];
          if (!Oc || !PAL[Oc.palette] || !existePal(lit, q2)) continue;
          const faltan = Object.keys(PAL[Oc.palette]).filter(k => !(k in PAL[lit]));
          if (faltan.length) err('La paleta iluminada ' + lit + ' no tiene todos los caracteres de ' + Oc.palette + ' (la de ' + oc + '): ' + faltan.join('') + ' en ' + q2);
        }
        L.patches.forEach((p, j) => parcheOk(p, q + ', luz ' + nv + ', parche ' + j, true));
      }
      // Cada estado del ocupante, colocado en este hueco, cabe en la habitación.
      const O = D.occupants[R.occupant];
      // (en un hueco solo hay estados de hueco y «limite»; «durmiendo» va en el durmiente)
      if (O) huecoEstados.concat(['limite']).forEach(e => (O.states[e] || []).forEach(L => poseEn(L.pose, s.x + L.x, s.y + L.y, W, H, q + ' (' + e + ')')));
    });
    // Durmiente: sus capas, si las hay, sustituyen a occupants[ocupante].states.durmiendo en esta habitación.
    const O = D.occupants[R.occupant];
    capasOk(R.sleeper.layers, donde + ', durmiente');
    R.sleeper.layers.forEach(L => usar(L.pose, 'rooms.' + id + '.sleeper.layers'));
    const capasSueno = R.sleeper.layers.length ? R.sleeper.layers : (O ? O.states.durmiendo || [] : []);
    capasSueno.forEach(L => poseEn(L.pose, R.sleeper.x + L.x, R.sleeper.y + L.y, W, H, donde + ' (durmiente)'));
    // Ambiente.
    capasOk(R.ambient, donde + ', ambiente');
    R.ambient.forEach(L => usar(L.pose, 'rooms.' + id + '.ambient'));
    R.ambient.forEach(L => poseEn(L.pose, L.x, L.y, W, H, donde + ' (ambiente ' + L.pose + ')'));
    // Cartel «+N».
    if (tabla && (R.badge.x < 0 || R.badge.y < 0 || R.badge.x + tabla[0] > W || R.badge.y + tabla[1] > H)) err('El cartel «+N» no cabe en ' + donde);
  }

  /* ── H. cielo ── */
  if (D.sky.names.join() !== CIELOS.join()) err('sky.names tiene que ser ' + CIELOS.join(', '));
  if (D.sky.months.length !== 12) err('sky.months necesita 12 meses');
  D.sky.months.forEach((m, i) => ['sunrise', 'sunset'].forEach(k => { if (!/^([01]\d|2[0-3]):[0-5]\d$/.test(m[k])) err('Hora no válida en sky.months[' + i + '].' + k + ': ' + m[k]); }));
  ['dawn', 'dusk'].forEach(k => ['before', 'after'].forEach(j => { if (!esEntero(D.sky[k][j]) || D.sky[k][j] < 0) err('sky.' + k + '.' + j + ' tiene que ser un entero ≥ 0'); }));

  /* ── I. bandeja ── */
  const T = D.tray;
  BANDEJA_TAMANOS.forEach(n => { if (T.drawn.indexOf(n) < 0) err('Falta el tamaño dibujado ' + n + ' en la bandeja'); });
  if (T.bars.join() !== BARRAS.join()) err('tray.bars tiene que ser ' + BARRAS.join(', '));
  BANDEJA_ESTADOS.forEach(e => { if (T.states.indexOf(e) < 0) err('Falta el estado ' + e + ' en la bandeja'); });
  const todosEstados = T.states.concat(T.optionalStates);
  if (!mismos(Object.keys(T.barColors), T.bars)) err('tray.barColors necesita un color para cada barra (' + T.bars.join(', ') + ')');
  for (const b in T.barColors) if (!U.HEX.test(T.barColors[b])) err('Color no válido en tray.barColors.' + b + ': ' + T.barColors[b]);
  for (const n in T.icons) for (const b in T.icons[n]) {
    if (T.bars.indexOf(b) < 0) { err('Barra desconocida en tray.icons.' + n + ': ' + b); continue; }
    for (const e in T.icons[n][b]) if (todosEstados.indexOf(e) < 0) err('Estado desconocido en tray.icons.' + n + '.' + b + ': ' + e);
  }
  T.drawn.forEach(n => T.bars.forEach(b => todosEstados.forEach(e => {
    const q = 'bandeja ' + n + ' px, barra ' + b + ', ' + e, id = ((T.icons[n] || {})[b] || {})[e];
    if (!id) { err('Falta el icono: ' + q); return; }
    if (!existePose(id, q)) return;
    usar(id, 'tray.icons.' + n + '.' + b + '.' + e);
    const P = POS[id];
    if (P.box[0] !== n || P.box[1] !== n) err('Cada fotograma tiene que medir ' + n + ' × ' + n + ': ' + q + ' (' + id + ' mide ' + P.box.join(' × ') + ')');
    if (P.origin[0] !== 0 || P.origin[1] !== 0) err('Los iconos van con origin 0,0: ' + id);
  })));
  for (const n in T.icons) if (T.drawn.indexOf(+n) < 0) err('Icono de un tamaño no declarado en tray.drawn: ' + n);
  BANDEJA_DERIVADOS.forEach(n => { if (!T.derived.some(d => d.size === n)) err('Falta la regla del tamaño derivado ' + n); });
  T.derived.forEach(d => {
    if (T.drawn.indexOf(d.from) < 0) err('El tamaño derivado ' + d.size + ' sale de uno no dibujado: ' + d.from);
    if (d.from * d.scale + 2 * d.pad !== d.size) err('Regla mal hecha para ' + d.size + ': ' + d.from + ' × ' + d.scale + ' + 2 × ' + d.pad);
  });

  /* ── D bis. poses de una vez: solo en estados de hueco (fuera de ellos, «then» no tendría efecto) ── */
  for (const id in POS) {
    if (!POS[id].once) continue;
    if (!enHueco.has(id)) err('La pose de una vez ' + id + ' no es de ningún estado de hueco de un ocupante: fuera de los huecos, las poses van en bucle');
    (otrosUsos[id] || []).forEach(o => err('Una pose de una vez solo puede ir en los estados de hueco (' + huecoEstados.join(', ') + '): ' + id + ' está en ' + o));
  }

  /* ── J. glifos ── */
  for (const id in D.glyphs) {
    const G = D.glyphs[id], q = 'glifo ' + id;
    if (!par2(G.box) || G.box[0] < 1 || G.box[1] < 1) { err('Caja no válida en ' + q); continue; }
    if (G.mono) {
      if ('palette' in G) err('Un glifo monocromo no lleva paleta: ' + id);
      if (G.rows.some(r => !/^[#.]+$/.test(r))) err('Un glifo monocromo solo usa «#» y «.»: ' + id);
      filasOk(G.rows, null, q);
    } else if (!('palette' in G)) err('Un glifo de color necesita paleta: ' + id);
    else if (existePal(G.palette, q)) filasOk(G.rows, G.palette, q);
    if (G.rows.length !== G.box[1] || G.rows.some(r => r.length !== G.box[0])) err('La caja del glifo ' + id + ' (' + G.box.join(' × ') + ') tiene que medir lo mismo que sus filas');
  }

  /* ── K. tokens ── */
  const TK = D.tokens;
  for (const k in TK.colors) colorOk(TK.colors[k], 'tokens.colors.' + k);
  for (const k in TK.fonts) {
    const f = TK.fonts[k], q = 'tokens.fonts.' + k;
    if (FAMILIAS.indexOf(f.family) < 0) err('Familia no permitida en ' + q + ': ' + f.family + ' (' + FAMILIAS.join(' o ') + ')');
    if (!(f.size >= 12)) err('Texto por debajo de 12 px en ' + q + ': ' + f.size);
    if ([400, 600, 700].indexOf(f.weight) < 0) err('Peso no permitido en ' + q + ': ' + f.weight);
    if (!(f.lineHeight >= f.size)) err('lineHeight menor que el tamaño en ' + q);
  }
  for (const k in TK.sizes) if (!(TK.sizes[k] >= 0)) err('Medida negativa: tokens.sizes.' + k);
  for (const k in TK.pixels) {
    if (!(TK.pixels[k] >= 0)) err('Medida negativa: tokens.pixels.' + k);
    if (k in TK.sizes) err('La medida «' + k + '» está a la vez en tokens.sizes (DIP) y en tokens.pixels (unidades P)');
  }
  /* ── K bis. movimiento: duración en ms (≥ 1), pasos (0 = continuo; n = en n saltos) y repeticiones (≥ 1) ── */
  const MOV = TK.motion || {};
  for (const k in MOV) {
    const m = MOV[k], q = 'tokens.motion.' + k;
    if (!(Number.isInteger(m.ms) && m.ms >= 1)) err('Duración no válida en ' + q + ': ' + m.ms + ' ms (un entero, al menos 1)');
    if (!(Number.isInteger(m.steps) && m.steps >= 0)) err('steps no válido en ' + q + ': ' + m.steps + ' (0 = continuo; n = en n saltos)');
    if (!(Number.isInteger(m.repeat) && m.repeat >= 1)) err('repeat no válido en ' + q + ': ' + m.repeat + ' (un entero, al menos 1)');
  }
  const paresVistos = {};
  TK.contrast.forEach((p, i) => {
    const q = 'tokens.contrast[' + i + '] (' + p.fg + ' / ' + p.bg + ')', par = p.fg + ' / ' + p.bg;
    // Un par, una entrada: si un color va como texto y como borde sobre el mismo fondo, basta el de texto (4,5:1 ≥ 3:1).
    if (par in paresVistos) err('Par de contraste repetido: ' + par + ' en tokens.contrast[' + paresVistos[par] + '] y [' + i + '] (si es texto y glifo a la vez, basta el de texto)');
    else paresVistos[par] = i;
    if (!TK.colors[p.fg] || !TK.colors[p.bg]) { err('Token inexistente en ' + q); return; }
    if (['texto', 'glifo'].indexOf(p.kind) < 0) err('kind tiene que ser texto o glifo en ' + q);
    if (p.kind === 'texto' && p.min < 4.5) err('Un par de texto necesita 4,5:1 como mínimo: ' + q);
    if (p.kind === 'glifo' && p.min < 3) err('Un par de glifo (o de borde de control) necesita 3:1 como mínimo: ' + q);
    TEMAS.forEach(t => {
      const a = U.deTema(TK.colors[p.fg], t), b = U.deTema(TK.colors[p.bg], t), r = U.contraste(a, b);
      info.contraste.push({ fg: p.fg, bg: p.bg, tema: t, ratio: r, min: p.min, kind: p.kind });
      if (r < p.min) err('Contraste insuficiente en ' + q + ', tema ' + t + ': ' + a + ' sobre ' + b + ' = ' + r.toFixed(2) + ':1 (mínimo ' + p.min + ':1)');
    });
  });

  /* ── L. regla P ── */
  if (D.pixel.base !== 2 || D.pixel.rounding !== 'awayFromZero') err('pixel: base 2 y redondeo awayFromZero');
  [[1, 2], [1.25, 3], [1.5, 3], [1.75, 4]].forEach(([s, p]) => {
    const e = D.pixel.table.find(x => x.scale === s);
    if (!e || e.p !== p) err('pixel.table: a ' + s * 100 + ' % P tiene que ser ' + p);
  });
  D.pixel.table.forEach(e => { if (e.p !== F.pixelP(e.scale)) err('pixel.table: ' + e.scale + ' → ' + e.p + ' no sigue la regla'); });

  /* ── O. poses que la app pide por nombre (ESQUEMA §2): existen y van en bucle ── */
  POSES_APP.forEach(id => {
    if (!POS[id]) err('Falta la pose ' + id + ', que la app pide por nombre (ESQUEMA §2): renombrarla rompe la app');
    else if (POS[id].once) err('La pose ' + id + ' la pide la app por nombre y va siempre en bucle (once = false)');
  });

  /* ── P. gorros de la época en las habitaciones ── (las mascotas, en la función comprobar de src/mascotas.js) */
  for (const e in D.seasons) {
    if (!/^[a-z]+$/.test(e)) err('Época no válida: ' + e);
    const H = D.seasons[e].hats;
    for (const k in H) { if (!SPR[k]) err('Gorro de un sprite que no existe en seasons.' + e + ': ' + k); if (!SPR[H[k].sprite]) err('Sprite inexistente «' + H[k].sprite + '» en seasons.' + e + '.hats.' + k); }
    // Nadie se queda sin gorro: todo sprite de ocupante que sale en una pose suya lo lleva
    for (const oc in D.occupants) for (const id in SPR) if (id.startsWith(oc + '.') && SPR[id].rows.length > 10 && !H[id]) err('Sin gorro de ' + e + ': ' + id);
  }

  /* ── N. sprites sin usar (aviso) ── */
  const usados = new Set([B.board, B.plus].concat(B.digits));
  for (const id in POS) POS[id].frames.forEach(fr => fr.forEach(c => usados.add(c.sprite)));
  for (const e in D.seasons) for (const k in D.seasons[e].hats) usados.add(D.seasons[e].hats[k].sprite);
  const sinUsar = Object.keys(SPR).filter(k => !usados.has(k));
  if (sinUsar.length) avisos.push('Sprites sin usar en ninguna pose (' + sinUsar.length + '): ' + sinUsar.join(', '));

  return { errores, avisos, info };
}

module.exports = { validar, ESTADOS_SALA, ESTADOS_HUECO, ESTADOS_OCUPANTE, CIELOS, BANDEJA_TAMANOS, BANDEJA_DERIVADOS, BANDEJA_ESTADOS };
