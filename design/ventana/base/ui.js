/* Piezas de interfaz comunes (HTML sobre la escena). Todas devuelven un nodo.
 *   UI.iniciar({titulo, montar(raiz, {n, escenario, cuentas, bitacora}) })   monta la barra del boceto y la ventana; vuelve a llamar a montar al cambiar datos
 *   UI.barraTitulo(cuentas) · UI.ficha(c) · UI.sesion(s, c, {detalle}) · UI.usos(c, {corto}) · UI.bitacora(lista, cuentas) · UI.grafica(c, {w, h, serie, estilo}) · UI.glifo(id) · UI.resumen(cuentas)
 * URL: ?hora=dia|atardecer|noche  ?theme=light|dark  ?cuentas=4|8  ?escenario=normal|limite|calma|cerrado  ?still=1  ?marco=0 (sin la barra del boceto)  ?medida=1440x900 */
'use strict';
const UI = (() => {
  const q = new URLSearchParams(location.search), R = document.documentElement;
  const el = (tag, clase, html) => { const n = document.createElement(tag); if (clase) n.className = clase; if (html != null) n.innerHTML = html; return n; };
  const esc = s => String(s).replace(/[&<>"]/g, k => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[k]));
  const glifo = (id, etiqueta) => Motor.glifoSVG(id, { escala: 1, etiqueta });
  const GL = { trabajando: 'trabajando', espera: 'espera', libre: 'libre', terminado: 'terminado', empieza: 'trabajando', respondida: 'terminado', reinicio: 'reinicio', uso: 'atencion', limite: 'critico', segundo: 'libre' };
  const PRIO = { espera: 0, trabajando: 1, terminado: 2, libre: 3 }, orden = c => c.sesiones.slice().sort((a, b) => PRIO[a.estado] - PRIO[b.estado]);
  const plural = (n, u, v) => n + ' ' + (n === 1 ? u : v);
  function resumen(cs) { const t = cs.reduce((n, c) => n + DATOS.cuantas(c, 'trabajando'), 0), e = cs.reduce((n, c) => n + DATOS.cuantas(c, 'espera'), 0); return { trabajando: t, espera: e, texto: (t ? plural(t, 'agente trabajando', 'agentes trabajando') : 'Nadie trabajando') + (e ? ' · ' + plural(e, 'te espera', 'te esperan') : '') }; }
  function ficha(c) { const e = DATOS.estado(c); if (e === 'espera') return el('span', 'ficha', glifo('ficha-espera') + '<span>Te espera</span>'); if (e === 'limite') return el('span', 'ficha limite', glifo('ficha-limite') + '<span>Límite hasta las ' + c.limite + '</span>'); return null; }
  function sesion(s, c, op) {
    const b = el('button', 'ses ' + s.estado + ' ' + c.app), g = s.estado === 'trabajando' && c.app === 'antigravity' ? 'arco' : GL[s.estado];
    b.innerHTML = '<span class="g">' + glifo(g) + '</span><span class="t">' + esc(s.titulo) + '</span><span class="c">' + (s.estado === 'espera' ? (s.pide === 'permiso' ? 'pide permiso' : 'te pregunta') : s.estado === 'libre' ? 'libre' : s.estado === 'terminado' ? 'terminó' : DATOS.hace(s.hace)) + '</span>' + (op && op.detalle ? '<span class="mas">' + esc(s.carpeta) + ' · desde las ' + s.empezo + '</span>' : '');
    b.title = s.titulo + '\n' + s.carpeta + ' · empezó a las ' + s.empezo + ' · ' + DATOS.hace(s.hace) + ' así'; return b;
  }
  function usos(c, op) {
    const d = el('div', 'usos'); c.uso.forEach(u => { const n = DATOS.nivel(u.v), f = el('div', 'fila ' + n); f.innerHTML = '<span class="e">' + (op && op.corto ? u.corta : u.etiqueta) + '</span><span class="barra"><i style="--v:' + (u.v || 0) + '"></i></span><span class="v">' + (u.v == null ? '—' : u.v + ' %') + '</span>' + (op && op.sinReinicio ? '' : '<span class="r">' + (u.v == null ? 'sin empezar' : glifo('reinicio') + u.reinicio) + '</span>'); f.title = u.etiqueta + ': ' + (u.v == null ? 'sin empezar' : u.v + ' % usado, se reinicia: ' + u.reinicio); d.append(f); }); return d;
  }
  function bitacora(lista, cs) {
    const ol = el('ol', 'bit'); let dia = 'hoy'; lista.forEach(b => { if (b.dia !== dia) { dia = b.dia; ol.append(el('li', '', '<span class="dia" style="grid-column:1/-1">Ayer</span>')); } const c = cs.find(x => x.id === b.cuenta); ol.append(el('li', b.tipo, '<span class="h">' + b.hora + '</span><span class="g">' + glifo(GL[b.tipo]) + '</span><span><b>' + esc(c ? c.corto : '') + '</b> ' + esc(b.texto) + '</span>')); }); return ol;
  }
  // Gráfica en píxel: columnas de 1..n px de arte con los colores del uso; serie 'corto' (24 h) o 'semana' (14 días)
  function grafica(c, op) {
    op = Object.assign({ w: 98, h: 30, serie: 'corto' }, op); const v = c.historial[op.serie], T = Motor.tema() === 'dark' ? 1 : 0, tk = DIORAMA.tokens.colors, col = k => tk[k][T] || tk[k][0];
    const cv = K.dibujo(op.w, op.h, L => { const a = Math.max(1, Math.floor(op.w / v.length)), x0 = op.w - a * v.length, y = p => op.h - 1 - Math.round(p / 100 * (op.h - 2)); [25, 50, 75].forEach(p => { for (let x = 0; x < op.w; x += 4) L.p(x, y(p), col('barra-borde')); }); L.r(0, op.h - 1, op.w, 1, col('texto-tenue'));
      v.forEach((p, i) => { const n = DATOS.nivel(p), x = x0 + i * a, s = a > 3 ? 1 : 0; if (p > 0) { L.r(x, y(p), a - s, op.h - 1 - y(p), col('uso-' + n + '-medio')); L.r(x, y(p), a - s, 1, col('uso-' + n + '-alto')); } }); });
    cv.setAttribute('role', 'img'); cv.setAttribute('aria-label', 'Historial de uso de ' + c.nombre); return cv;
  }
  function barraTitulo(cs, op) {
    const t = el('header', 'titulo'), r = resumen(cs), ico = K.dibujo(16, 16, L => { const M = K.foto('mini', null); K.pintarMascota(L, 'mini', 8 - (M.rows[0].length >> 1) + M.anchor[0], M.anchor[1]); K.muro(L, 0, 11, 16, 5, { alto: 3, ancho: 6, amb: false }); L.r(0, 10, 4, 1, '#C9CDDA').r(6, 10, 4, 1, '#C9CDDA').r(12, 10, 4, 1, '#C9CDDA'); }, { P: Math.max(1, Math.round(window.devicePixelRatio || 1)) });
    t.append(ico, el('span', 'nombre', 'Atalaia'), el('span', 'dato', '<span style="color:var(--texto-suave)">' + r.texto + '</span>'), el('span', 'hueco')); const ib = (g, txt, tip) => { const b = el('button', 'ib', g + (txt ? '<span>' + txt + '</span>' : '')); b.title = tip; return b; };
    t.append(ib(glifo('chevron'), 'Volver al panel', 'Cierra esta ventana y abre el panel pequeño'), ib(glifo('engranaje'), '', 'Ajustes')); [['\uE921', 'Minimizar'], ['\uE922', 'Maximizar'], ['\uE8BB', 'Cerrar']].forEach(([g, n], i) => { const b = el('button', 'caption' + (i === 2 ? ' cerrar' : ''), g); b.title = n; t.append(b); }); return t;
  }
  function iniciar(op) {
    const est = { n: q.get('cuentas') === '8' ? 8 : 4, escenario: ['limite', 'calma', 'cerrado'].includes(q.get('escenario')) ? q.get('escenario') : 'normal', tema: q.get('theme') === 'light' ? 'light' : q.get('theme') === 'dark' ? 'dark' : matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light' };
    R.dataset.theme = est.tema; Motor.iniciar(DIORAMA, { escala: window.devicePixelRatio || 1, tema: est.tema, quieto: K.quieto, hora: null, epoca: TEMP.epoca() }); Motor.arrancar();
    const mesa = el('div'); mesa.id = 'mesa'; const esc_ = el('div'); esc_.id = 'escritorio'; const v = el('div', 'ventana'); esc_.append(v);
    if (q.get('marco') !== '0') {
      const c = el('div'); c.id = 'controles'; c.append(el('b', '', op.titulo)); const grupo = (n, vs, act, f) => { const s = el('fieldset', '', '<legend>' + n + '</legend>'); vs.forEach(([id, t]) => { const l = el('label', '', '<input type="radio" name="' + n + '"' + (id === act ? ' checked' : '') + '>' + t); l.firstChild.onchange = () => f(id); s.append(l); }); c.append(s); };
      grupo('Hora', [['dia', 'Día'], ['atardecer', 'Atardecer'], ['noche', 'Noche']], K.hora(), h => { K.ponerHora(h); montar(); }); grupo('Tema', [['light', 'Claro'], ['dark', 'Oscuro']], est.tema, t => { est.tema = t; R.dataset.theme = t; Motor.ponerTema(t); montar(); }); grupo('Cuentas', [[4, '4'], [8, '8']], est.n, n => { est.n = n; montar(); }); grupo('Situación', [['normal', 'Normal'], ['calma', 'Sin esperas'], ['limite', 'Límite'], ['cerrado', 'Todo cerrado']], est.escenario, e => { est.escenario = e; montar(); }); (op.controles || []).forEach(([n, vs, act, f]) => grupo(n, vs, act, x => { f(x); montar(); })); c.append(el('a', '', 'Todos los bocetos')); c.lastChild.href = 'index.html'; mesa.append(c);
    }
    mesa.append(esc_); document.body.append(mesa); const m = /^(\d+)x(\d+)$/.exec(q.get('medida') || ''); if (m) { esc_.classList.add('con-medida'); v.style.width = m[1] + 'px'; v.style.height = m[2] + 'px'; }
    function montar() { const cs = DATOS.cuentas(est.n, est.escenario); v.replaceChildren(); v.className = 'ventana'; op.montar(v, { n: est.n, escenario: est.escenario, tema: est.tema, hora: K.hora(), cuentas: cs, bitacora: DATOS.bitacora(est.n, est.escenario), vigia: K.estadoVigia(cs) }); }
    montar();
  }
  return { iniciar, el, esc, glifo, ficha, sesion, usos, bitacora, grafica, barraTitulo, resumen, orden, plural };
})();
window.UI = UI;
addEventListener('error', e => { const f = document.body.appendChild(document.createElement('div')); f.id = 'fallo'; f.style.cssText = 'position:fixed;inset:auto 0 0 0;z-index:99;padding:6px 12px;background:#C4231B;color:#FFF;font:600 12px Segoe UI'; f.textContent = 'Error: ' + e.message + ' (' + (e.filename || '').split('/').pop() + ':' + e.lineno + ')'; });
