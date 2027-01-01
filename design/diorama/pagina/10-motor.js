/* Dueño: habitaciones.
 *
 * Motor de referencia del diorama: lo que la app de C# tiene que hacer igual.
 * Se pinta siempre a 1 píxel de arte = 1 píxel de un búfer RGBA y al final se
 * amplía P veces sin suavizado, con P = redondear(2 × escala) y los medios hacia
 * arriba (100 % → 2, 125 % → 3, 150 % → 3, 175 % → 4). Los iconos de la bandeja
 * no llevan P: cada píxel del icono es un píxel físico.
 *
 * API para las vistas (estable: el panel, la bandeja, las escalas y las pantallas la usan a la vez;
 * se puede ampliar, pero no cambiar ni quitar nada de lo que sigue):
 *   Motor.iniciar(datos, {escala, tema, quieto, hora, epoca})   lo llama el arranque
 *   Motor.datos · Motor.escala · Motor.quieto            (solo lectura)
 *   Motor.P(escala?)                píxeles físicos por píxel de arte
 *   Motor.css(px, escala?)          píxeles físicos → px de CSS (px / escala)
 *   Motor.tema() · Motor.ponerTema(t)    'light' | 'dark'; ponerTema repinta todo
 *   Motor.epoca() · Motor.ponerEpoca(e)  una de seasons, o null; con ella, Clawd y Arco llevan su gorro
 *   Motor.cielo(fecha?)             'dia' | 'atardecer' | 'noche' (o el de ?hora)
 *   Motor.color(valor, tema?)       ["#claro", "#oscuro"] → "#RRGGBB"
 *   Motor.componer(sala, estado, {tema, cielo, t})   la regla, pura → {capas, ocupantes, luces, mas, cielo, tema, cambio}
 *                                   ocupantes = [{hueco, sesion, state, desde}] (sesion = índice en estado.slots)
 *   Motor.lienzoSala(sala, estado, {escala, cielo, tema})  <canvas> con .cambiar(estado); con «tema» el
 *                                   lienzo se queda en ese tema (si no, sigue a Motor.tema())
 *   Motor.lienzoPose(pose, {escala, P, desde, rejilla, tema})   <canvas>
 *   Motor.lienzoIcono(tamano, barra, estado, {escala})          <canvas> de tamano × tamano px físicos (el de Clawd;
 *                                   el de las demás mascotas lo hace el Taller con sus avisos y sus tiempos)
 *   Motor.lienzoMini({quien, eleccion, escala, P, epoca})       <canvas>: la miniatura de una mascota, parpadeando
 *   Motor.glifoSVG(id, {escala, etiqueta, color})    cadena <svg> (los monocromos usan currentColor)
 *   Motor.arrancar() · Motor.parar()                 reloj único
 * Estado de una habitación: {room: 'activa', slots: [{state: 'trabajando', desde: ms}]}.
 * «desde» es la hora (performance.now) en que la sesión entró en ese estado: hace
 * falta para «terminado», que se reproduce una vez desde ese momento y pasa a «then».
 * El reloj t es el mismo (ms desde el arranque); el ambiente y el durmiente usan desde = 0.
 */
'use strict';
const Motor = (() => {
  let D = null, escalaBase = 1, temaActual = 'light', quieto = false, horaFija = null, epocaActual = null;
  const horneados = new Map();          // sprite|paleta|tema → horneado
  const deParches = new WeakMap();      // parche → Map(paleta|tema → horneado)
  const vivos = [];                     // lienzos animados o que dependen del tema o del cielo
  const porLienzo = new WeakMap();
  let reloj = null, enMarcha = false, cieloVisto = null, observador = null;

  /* ───────────── escala, tema, color y cielo ───────────── */
  const escalaDe = e => (e == null ? escalaBase : e);
  function P(escala) { return Math.floor(2 * escalaDe(escala) + 0.5); }
  function css(px, escala) { return px / escalaDe(escala); }
  function color(v, tema) { return v.length > 1 && (tema || temaActual) === 'dark' ? v[1] : v[0]; }
  function rgba(hex) {          // "#RRGGBB" → píxel de ImageData en Uint32 (little-endian: AABBGGRR)
    const n = parseInt(hex.slice(1), 16);
    return (0xFF000000 | ((n & 0xFF) << 16) | (n & 0xFF00) | (n >>> 16)) >>> 0;
  }
  const hm = s => +s.slice(0, 2) * 60 + +s.slice(3, 5);
  // Cielo por la hora local (ESQUEMA §10). La tabla da la salida y la puesta del sol del día 15
  // de cada mes en hora ESTÁNDAR (sin horario de verano). Para un día cualquiera se interpola
  // entre los dos días 15 que lo rodean y, si el reloj está en horario de verano, se resta una
  // hora a la hora local antes de comparar: así no hay saltos de un mes a otro ni una hora de
  // error en las semanas del cambio de hora. Márgenes en minutos; el atardecer cubre también
  // el alba. No depende del tema.
  function cielo(fecha) {
    if (horaFija) return horaFija;
    const d = fecha || new Date(), S = D.sky, sol = solDel(d);
    const min = d.getHours() * 60 + d.getMinutes() - (deVerano(d) ? 60 : 0), sale = sol[0], pone = sol[1];
    if (min < sale - S.dawn.before || min >= pone + S.dusk.after) return 'noche';
    if (min < sale + S.dawn.after || min >= pone - S.dusk.before) return 'atardecer';
    return 'dia';
  }
  // Salida y puesta del sol (minutos, hora estándar) de la fecha: interpolación lineal entre el
  // día 15 anterior y el siguiente (de diciembre a enero, cruzando el año).
  function solDel(d) {
    const M = D.sky.months;
    let a = new Date(d.getFullYear(), d.getMonth(), 15);
    if (d < a) a = new Date(d.getFullYear(), d.getMonth() - 1, 15);
    const b = new Date(a.getFullYear(), a.getMonth() + 1, 15), f = (d - a) / (b - a);
    const m0 = M[a.getMonth()], m1 = M[b.getMonth()];
    return ['sunrise', 'sunset'].map(k => hm(m0[k]) + (hm(m1[k]) - hm(m0[k])) * f);
  }
  // Horario de verano: el desfase con UTC de la fecha es menor que el mayor del año (el de
  // enero o el de julio, según el hemisferio). En C#: TimeZoneInfo.Local.IsDaylightSavingTime(fecha).
  function deVerano(d) {
    const y = d.getFullYear(), ene = new Date(y, 0, 1).getTimezoneOffset(), jul = new Date(y, 6, 1).getTimezoneOffset();
    return d.getTimezoneOffset() < Math.max(ene, jul);
  }

  /* ───────────── horneado: filas de caracteres → píxeles ───────────── */
  function hornearFilas(rows, paleta, tema, ax, ay) {
    const w = rows[0].length, h = rows.length, px = new Uint32Array(w * h), tabla = {};
    for (const c in paleta) tabla[c] = rgba(color(paleta[c], tema));
    for (let y = 0; y < h; y++) {
      const r = rows[y];
      for (let x = 0; x < w; x++) { const c = r[x]; if (c !== '.') px[y * w + x] = tabla[c]; }
    }
    return { w, h, ax, ay, px };
  }
  function hornear(spriteId, paletaId, tema) {
    const S = D.sprites[spriteId], pal = paletaId || S.palette, k = spriteId + '|' + pal + '|' + tema;
    let b = horneados.get(k);
    if (!b) { b = hornearFilas(S.rows, D.palettes[pal], tema, S.anchor[0], S.anchor[1]); horneados.set(k, b); }
    return b;
  }
  function hornearParche(p, pal, tema) {
    let m = deParches.get(p);
    if (!m) { m = new Map(); deParches.set(p, m); }
    const k = pal + '|' + tema;
    let b = m.get(k);
    if (!b) { b = hornearFilas(p.rows, D.palettes[pal], tema, 0, 0); m.set(k, b); }
    return b;
  }

  /* ───────────── búfer a 1× ───────────── */
  const bufer = (w, h) => ({ w, h, px: new Uint32Array(w * h) });
  // Copia «b» con su esquina en (x0, y0). Las filas con y ≥ corte salen de «otro»
  // (la misma imagen con la paleta iluminada por la pantalla). 0 = transparente.
  function estampar(B, b, x0, y0, otro, corte) {
    for (let y = 0; y < b.h; y++) {
      const Y = y0 + y;
      if (Y < 0 || Y >= B.h) continue;
      const src = otro && Y >= corte ? otro.px : b.px;
      for (let x = 0; x < b.w; x++) {
        const X = x0 + x;
        if (X < 0 || X >= B.w) continue;
        const v = src[y * b.w + x];
        if (v) B.px[Y * B.w + X] = v;
      }
    }
  }

  /* ───────────── poses: qué fotograma toca y cuándo cambia ───────────── */
  // Índice dentro de seq. Sin movimiento, el fotograma «still».
  function paso(Po, desde, t) {
    if (quieto) return Po.still;
    const k = Math.floor(Math.max(0, t - desde) * Po.fps / 1000);
    return Po.once ? Math.min(k, Po.seq.length - 1) : k % Po.seq.length;
  }
  // Próximo instante en que la imagen de la pose cambia (Infinity si ya no cambia).
  function siguiente(Po, desde, t) {
    if (quieto || Po.seq.length < 2 || !Po.fps) return Infinity;
    const n = Po.seq.length, k = Math.floor(Math.max(0, t - desde) * Po.fps / 1000);
    const ahora = Po.seq[Po.once ? Math.min(k, n - 1) : k % n];
    for (let j = k + 1; j <= k + n; j++) {
      if (Po.once && j >= n) return Infinity;
      if (Po.seq[j % n] !== ahora) return desde + j * 1000 / Po.fps + 1;   // +1 ms: ya dentro del fotograma
    }
    return Infinity;
  }
  const duracion = Po => Po.seq.length * 1000 / Po.fps;
  // El gorro de la época, encima del sprite que lo lleva (x, y: donde cae su ancla). Por encima del corte de la luz: no cambia.
  function gorro(B, spriteId, x, y, tema) {
    const g = epocaActual && D.seasons[epocaActual].hats[spriteId]; if (!g) return;
    const b = hornear(g.sprite, null, tema); estampar(B, b, x + g.x - b.ax, y + g.y - b.ay, null, 0);
  }
  // Pinta un fotograma con la esquina de la caja de la pose en (x0, y0). Las
  // coordenadas de cada sprite en el fotograma son las de su ancla.
  function pintarPose(B, poseId, x0, y0, desde, t, tema, luz) {
    const Po = D.poses[poseId];
    Po.frames[Po.seq[paso(Po, desde, t)]].forEach(c => {
      const S = D.sprites[c.sprite], b = hornear(c.sprite, S.palette, tema);
      const otro = luz && S.palette === luz.de ? hornear(c.sprite, luz.a, tema) : null;
      estampar(B, b, x0 + c.x - b.ax, y0 + c.y - b.ay, otro, luz ? luz.corte : Infinity);
      gorro(B, c.sprite, x0 + c.x, y0 + c.y, tema);
    });
  }

  /* ───────────── la regla de composición (pura) ───────────── */
  function componer(salaId, estado, op) {
    op = op || {};
    const R = D.rooms[salaId], C = D.composition, occ = D.occupants[R.occupant];
    const tema = op.tema || temaActual, sky = op.cielo || cielo(), t = op.t == null ? performance.now() : op.t;
    const er = estado.room, cerrada = er === 'cerrada', pal = cerrada ? R.closedPalette : R.palette;
    const vale = w => !w || ((!w.theme || w.theme.indexOf(tema) >= 0) && (!w.sky || w.sky.indexOf(sky) >= 0) && (!w.state || w.state.indexOf(er) >= 0));

    // 1. Quién se ve: la prioridad elige a los maxVisible que se ven (a igual prioridad, el
    //    que entró antes); el resto cuenta para «+N». Los elegidos se sientan por orden de
    //    entrada, no de prioridad, para que nadie cambie de mesa cuando cambia de estado.
    const sesiones = (estado.slots || []).map((s, i) => ({ s, i }))
      .sort((a, b) => C.priority.indexOf(a.s.state) - C.priority.indexOf(b.s.state) || a.i - b.i);
    const ocupantes = [];
    let mas = 0;
    if (er === 'activa' || er === 'limite') {
      const n = Math.min(sesiones.length, C.maxVisible);          // cada habitación tiene maxVisible huecos
      const vistas = sesiones.slice(0, n).sort((a, b) => a.i - b.i);
      vistas.forEach((v, k) => ocupantes.push({ hueco: k, sesion: v.i, state: er === 'limite' ? 'limite' : v.s.state, desde: v.s.desde || 0 }));
      if (er === 'limite' && !n) ocupantes.push({ hueco: 0, sesion: -1, state: 'limite', desde: 0 });
      mas = sesiones.length - n;
    }
    // 2. «Una vez»: acabada la pose, el ocupante pasa al estado «then». También sin movimiento:
    //    entonces no se anima (se ve el still, que es el último paso), pero el cambio llega igual.
    let cambio = Infinity;
    ocupantes.forEach(o => {
      const Po = occ.states[o.state].map(L => D.poses[L.pose]).find(x => x.once);
      if (!Po) return;
      const fin = o.desde + duracion(Po);
      if (t >= fin) { o.state = Po.then; o.desde = fin; } else cambio = Math.min(cambio, fin);
    });
    // 3. Luz de cada hueco.
    const luces = R.slots.map((h, k) => {
      if (cerrada) return C.lightClosed;
      if (er === 'durmiendo') return C.lightAsleep;
      const o = ocupantes.find(x => x.hueco === k);
      if (!o) return C.lightEmptySlot;
      return er === 'limite' ? C.lightAtLimit : C.lightBySlotState[o.state];
    });
    // 4. Capas en orden de pintado.
    const capas = [], parche = p => capas.push({ tipo: 'parche', parche: p, paleta: pal });
    const pose = (L, x, y, desde, luz) => {
      const Po = D.poses[L.pose];
      capas.push({ tipo: 'pose', pose: L.pose, x: x + L.x - Po.origin[0], y: y + L.y - Po.origin[1], desde, luz });
    };
    const deOcupantes = z => {
      ocupantes.forEach(o => {
        const h = R.slots[o.hueco], lit = h.lights[luces[o.hueco]].lit[R.occupant];
        const luz = lit ? { de: occ.palette, a: lit, corte: h.litFromY } : null;
        occ.states[o.state].forEach(L => { if (L.z === z && vale(L.when)) pose(L, h.x, h.y, o.desde, luz); });
      });
      if (er === 'durmiendo') {
        // Las capas del durmiente, si las hay, sustituyen a las de «durmiendo» del ocupante (la cama).
        const s = R.sleeper;
        (s.layers.length ? s.layers : occ.states.durmiendo).forEach(L => { if (L.z === z && vale(L.when)) pose(L, s.x, s.y, 0, null); });
      }
    };
    parche(R.back);                                                                  // fondo (con el cielo de día)
    R.windows.forEach(v => parche(v.skies[sky]));                                     // cielo de cada ventana
    R.patches.forEach(p => { if (p.z === 'back' && vale(p.when)) parche(p); });        // parches de atrás
    R.slots.forEach((h, k) => h.lights[luces[k]].patches.forEach(p => { if (p.z === 'back' && vale(p.when)) parche(p); }));    // halos
    R.ambient.forEach(L => { if (L.z === 'back' && vale(L.when)) pose(L, 0, 0, 0, null); });
    if (mas > 0) {                                     // cartel «+N»: en la pared, los personajes pasan por delante
      const B = C.badge, x = R.badge.x, y = R.badge.y;
      capas.push({ tipo: 'sprite', sprite: B.board, x, y });
      capas.push({ tipo: 'sprite', sprite: B.plus, x: x + B.plusAt[0], y: y + B.plusAt[1] });
      capas.push({ tipo: 'sprite', sprite: B.digits[Math.min(mas, B.max)], x: x + B.digitAt[0], y: y + B.digitAt[1] });
    }
    deOcupantes('back');
    R.patches.forEach(p => { if (p.z === 'front' && vale(p.when)) parche(p); });       // delante: mesa, muebles…
    R.slots.forEach((h, k) => h.lights[luces[k]].patches.forEach(p => { if (p.z === 'front' && vale(p.when)) parche(p); }));   // portátiles
    R.ambient.forEach(L => { if (L.z === 'front' && vale(L.when)) pose(L, 0, 0, 0, null); });
    deOcupantes('front');
    return { capas, ocupantes, luces, mas, cielo: sky, tema, cambio };
  }
  function pintarCapas(B, capas, tema, t) {
    capas.forEach(c => {
      if (c.tipo === 'parche') estampar(B, hornearParche(c.parche, c.paleta, tema), c.parche.x, c.parche.y, null, 0);
      else if (c.tipo === 'pose') pintarPose(B, c.pose, c.x, c.y, c.desde, t, tema, c.luz);
      else { const b = hornear(c.sprite, null, tema); estampar(B, b, c.x - b.ax, c.y - b.ay, null, 0); }
    });
  }

  /* ───────────── lienzos ───────────── */
  let temporal = null;
  function lienzo(w, h, escala) {
    const cv = document.createElement('canvas');
    cv.width = w; cv.height = h; cv.className = 'pixel';
    cv.style.width = css(w, escala) + 'px'; cv.style.height = css(h, escala) + 'px';
    return cv;
  }
  // Vuelca el búfer en el lienzo ampliado k veces (vecino más próximo).
  function volcar(cv, B, k, dx, dy) {
    temporal = temporal || document.createElement('canvas');
    temporal.width = B.w; temporal.height = B.h;
    temporal.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(B.px.buffer), B.w, B.h), 0, 0);
    const g = cv.getContext('2d');
    g.imageSmoothingEnabled = false;
    g.clearRect(0, 0, cv.width, cv.height);
    g.drawImage(temporal, 0, 0, B.w, B.h, dx || 0, dy || 0, B.w * k, B.h * k);
  }
  function rejilla(cv, w, h, p) {
    const g = cv.getContext('2d');
    g.fillStyle = 'rgba(128,128,128,0.35)';
    for (let x = 0; x <= w; x++) g.fillRect(Math.min(x * p, cv.width - 1), 0, 1, cv.height);
    for (let y = 0; y <= h; y++) g.fillRect(0, Math.min(y * p, cv.height - 1), cv.width, 1);
  }
  // Da de alta un lienzo en el reloj: pintar(t) dibuja y devuelve el próximo cambio.
  // conCielo: el lienzo sigue el cielo de la hora (una habitación sin cielo fijo).
  function vivo(cv, pintar, conCielo) {
    const v = { cv, visible: true, sig: Infinity, cielo: !!conCielo };
    v.repintar = t => { v.sig = pintar(t); };
    vivos.push(v); porLienzo.set(cv, v);
    v.repintar(performance.now());
    if (observador) observador.observe(cv);
    programar();
    return v;
  }

  function lienzoSala(salaId, estado, op) {
    op = op || {};
    const R = D.rooms[salaId], p = P(op.escala), cv = lienzo(R.size[0] * p, R.size[1] * p, op.escala);
    const B = bufer(R.size[0], R.size[1]);
    let est = rellenar(estado, null);
    cv.setAttribute('role', 'img');
    const v = vivo(cv, t => {
      const tema = op.tema || temaActual, r = componer(salaId, est, { cielo: op.cielo, tema, t });
      B.px.fill(0); pintarCapas(B, r.capas, tema, t); volcar(cv, B, p);
      cv.setAttribute('aria-label', salaId + ': ' + est.room + (r.ocupantes.length ? ', ' + r.ocupantes.map(o => o.state).join(' y ') : '') + (r.mas ? ', +' + r.mas : ''));
      let sig = r.cambio;
      r.capas.forEach(c => { if (c.tipo === 'pose') sig = Math.min(sig, siguiente(D.poses[c.pose], c.desde, t)); });
      return sig;
    }, !op.cielo);
    cv.cambiar = nuevo => { est = rellenar(nuevo, est); v.repintar(performance.now()); programar(); };
    return cv;
  }
  // Las sesiones sin «desde» lo toman de ahora, salvo que sigan en el mismo estado.
  function rellenar(nuevo, viejo) {
    const ahora = performance.now();
    return { room: nuevo.room, slots: (nuevo.slots || []).map((s, i) => {
      const antes = viejo && viejo.slots[i];
      return { state: s.state, desde: s.desde != null ? s.desde : antes && antes.state === s.state ? antes.desde : ahora };
    }) };
  }

  function lienzoPose(poseId, op) {
    op = op || {};
    const Po = D.poses[poseId], p = op.P || P(op.escala), [w, h] = Po.box;
    const cv = lienzo(w * p, h * p, op.escala), B = bufer(w, h), desde = op.desde || 0;
    cv.setAttribute('role', 'img'); cv.setAttribute('aria-label', poseId);
    vivo(cv, t => {
      B.px.fill(0); pintarPose(B, poseId, 0, 0, desde, t, op.tema || temaActual, null); volcar(cv, B, p);
      if (op.rejilla) rejilla(cv, w, h, p);
      return siguiente(Po, desde, t);
    });
    return cv;
  }

  // La miniatura de la cabecera: la mascota de «quien» (sin él, la oficial; con «eleccion», un personaje a medida), con el
  // parpadeo de la pose mini.parpadeo. Las dos imágenes comparten caja, apoyadas abajo.
  function lienzoMini(op) {
    op = op || {};
    const Q = Taller.elegir(D, op.quien || (op.eleccion ? '' : D.mascots.default), op.eleccion), Po = D.poses['mini.parpadeo'], p = op.P || P(op.escala);
    const epoca = op.epoca === undefined ? epocaActual : op.epoca, fotos = [false, true].map(c => Taller.mini(Q.figure, c, epoca));
    const izq = Math.min(...fotos.map(f => f.anchor[0])), alto = Math.max(...fotos.map(f => f.anchor[1])), w = Math.max(...fotos.map(f => f.anchor[0] - izq + f.rows[0].length));
    const paleta = Object.fromEntries(Object.entries(Q.colors).map(([c, v]) => [c, [v]])), cv = lienzo(w * p, alto * p, op.escala), B = bufer(w, alto);
    const horneadas = fotos.map(f => hornearFilas(f.rows, paleta, 'light', 0, 0));
    cv.setAttribute('role', 'img'); cv.setAttribute('aria-label', 'Atalaia');
    vivo(cv, t => {
      const i = Po.seq[paso(Po, 0, t)];
      B.px.fill(0); estampar(B, horneadas[i], fotos[i].anchor[0] - izq, alto - fotos[i].anchor[1], null, 0); volcar(cv, B, p);
      return siguiente(Po, 0, t);
    });
    return cv;
  }

  // Icono de la bandeja: N × N píxeles físicos. 36 = el de 32 con 2 px de margen;
  // 40 y 48 = los de 20 y 24 al doble. El tema del icono es el de la barra.
  function lienzoIcono(tamano, barra, estado, op) {
    op = op || {};
    const T = D.tray, dv = T.derived.find(d => d.size === tamano);
    const base = dv ? dv.from : tamano, k = dv ? dv.scale : 1, pad = dv ? dv.pad : 0;
    const poseId = T.icons[base][barra][estado], Po = D.poses[poseId];
    const cv = lienzo(tamano, tamano, op.escala), B = bufer(base, base), tema = barra === 'oscuro' ? 'dark' : 'light';
    cv.setAttribute('role', 'img'); cv.setAttribute('aria-label', 'Icono ' + tamano + ' px, barra ' + barra + ', ' + estado);
    vivo(cv, t => { B.px.fill(0); pintarPose(B, poseId, 0, 0, 0, t, tema, null); volcar(cv, B, k, pad, pad); return siguiente(Po, 0, t); });
    return cv;
  }

  // Glifo de interfaz como SVG: un trazo por color, tramos horizontales de 1 px de arte.
  function glifoSVG(id, op) {
    op = op || {};
    const G = D.glyphs[id], w = G.box[0], h = G.box[1], s = css(P(op.escala), op.escala), trazos = {};
    G.rows.forEach((r, y) => {
      for (let x = 0; x < w;) {
        const c = r[x];
        if (c === '.') { x++; continue; }
        let x1 = x; while (x1 < w && r[x1] === c) x1++;
        trazos[c] = (trazos[c] || '') + 'M' + x + ' ' + y + 'h' + (x1 - x) + 'v1h-' + (x1 - x) + 'z';
        x = x1;
      }
    });
    const cs = Object.keys(trazos).sort();
    let cuerpo;
    if (G.mono) cuerpo = '<path d="' + trazos['#'] + '" fill="' + (op.color || 'currentColor') + '"/>';
    else {
      const pal = D.palettes[G.palette], doble = cs.some(c => pal[c].length > 1);
      const capa = (tema, clase) => (clase ? '<g class="' + clase + '">' : '') +
        cs.map(c => '<path d="' + trazos[c] + '" fill="' + color(pal[c], tema) + '"/>').join('') + (clase ? '</g>' : '');
      cuerpo = doble ? capa('light', 'solo-claro') + capa('dark', 'solo-oscuro') : capa('light');
    }
    return '<svg class="glifo" width="' + w * s + '" height="' + h * s + '" viewBox="0 0 ' + w + ' ' + h + '" shape-rendering="crispEdges"' +
      (op.etiqueta ? ' role="img" aria-label="' + op.etiqueta + '"' : ' aria-hidden="true"') + '>' + cuerpo + '</svg>';
  }

  /* ───────────── reloj único ───────────── */
  // Un solo temporizador, programado para el próximo cambio de los lienzos visibles. Si alguno
  // visible sigue el cielo de la hora, también una vez por minuto (el cielo cambia sin aviso).
  // Sin nada visible que vaya a cambiar no hay temporizador. Lo que no se ve no se anima.
  function programar() {
    if (reloj) { clearTimeout(reloj); reloj = null; }
    if (!enMarcha || document.hidden) return;
    let min = Infinity, conCielo = false;
    vivos.forEach(v => { if (!v.visible) return; if (v.sig < min) min = v.sig; if (v.cielo) conCielo = true; });
    let espera = Math.max(0, min - performance.now());
    if (conCielo && !horaFija) espera = Math.min(espera, 60000);
    if (espera === Infinity) return;
    reloj = setTimeout(() => { reloj = null; requestAnimationFrame(tic); }, espera);
  }
  // Con un cielo nuevo se repintan los lienzos visibles que lo siguen; los que no se ven, al
  // volverse visibles (el observador los repinta entonces).
  function tic() {
    if (!enMarcha || document.hidden) return;
    const t = performance.now(), c = cielo(), cambia = c !== cieloVisto;
    cieloVisto = c;
    vivos.forEach(v => { if (v.visible && ((cambia && v.cielo) || v.sig <= t)) v.repintar(t); });
    programar();
  }
  function arrancar() {
    enMarcha = true; cieloVisto = cielo();
    if ('IntersectionObserver' in window && !observador) {
      observador = new IntersectionObserver(es => {
        const t = performance.now();
        es.forEach(e => { const v = porLienzo.get(e.target); if (!v) return; v.visible = e.isIntersecting; if (v.visible) v.repintar(t); });
        programar();
      }, { rootMargin: '64px' });
      vivos.forEach(v => observador.observe(v.cv));
    }
    document.addEventListener('visibilitychange', () => { if (!document.hidden) tic(); });
    programar();
  }
  function parar() { enMarcha = false; if (reloj) clearTimeout(reloj); reloj = null; }

  function iniciar(datos, op) {
    D = datos; op = op || {};
    escalaBase = op.escala || 1; temaActual = op.tema || 'light'; quieto = !!op.quieto;
    horaFija = D.sky.names.indexOf(op.hora) >= 0 ? op.hora : null;
    epocaActual = op.epoca && D.seasons[op.epoca] ? op.epoca : null;
  }
  function repintarTodo() { const ahora = performance.now(); vivos.forEach(v => v.repintar(ahora)); programar(); }
  function ponerTema(t) { temaActual = t; repintarTodo(); }
  function ponerEpoca(e) { epocaActual = e && D.seasons[e] ? e : null; repintarTodo(); }

  return {
    iniciar, P, css, color, cielo, componer, lienzoSala, lienzoPose, lienzoMini, lienzoIcono, glifoSVG, arrancar, parar, ponerTema, ponerEpoca,
    tema: () => temaActual, epoca: () => epocaActual,
    get datos() { return D; }, get escala() { return escalaBase; }, get quieto() { return quieto; }
  };
})();
