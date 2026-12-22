/* Dueño: panel.
 *
 * Panel v2: una tarjeta por cuenta con su habitación (la pinta el motor desde
 * diorama.json), sus sesiones y su uso. Menos ruido que la v1:
 * sin pie, cabecera de una línea con píldora solo si hay algo que atender, ficha
 * solo para «te espera» y «límite», indicador corto junto al nombre, reinicios
 * cortos con ⟲, barras de madera / ámbar / rojo y «›» tenue al pasar el ratón.
 *
 * Medidas: Panel.construir redondea cada --medida-* a píxeles físicos enteros para la
 * escala de su copia, con los medios hacia arriba (en WPF, un diccionario de medidas por escala
 * con MidpointRounding.AwayFromZero), y fija --p (P píxeles
 * físicos). Con eso, y con el pixel art pintado con rectángulos de fondo en vez de
 * clip-path, los marcos escalonados salen nítidos a 125, 150 y 175 %.
 *
 * API (la usan las escalas, los errores y las pantallas: el panel puede cambiar por
 * dentro, pero estos enganches se conservan; ESQUEMA.md §16):
 *   Panel.construir(host, {escala, cuentas, alMenu, alAjustes, alLogin, cuerpo, altoMax}) → elemento .panel
 *     escala                       escala propia (zoom + P); sin ella, la de la página
 *     cuentas                      lista de cuentas (abajo); sin ella, las del escenario de la URL
 *     alMenu(cuenta, boton, panel, extra)  clic en «⋯» de una tarjeta (extra: el de panel.abrirMenu)
 *     alAjustes(panel, boton, extra)       clic en el engranaje de la cabecera (boton = el engranaje)
 *                                  Con alMenu o alAjustes, su botón lleva aria-haspopup="menu".
 *     alLogin(cuenta, panel)       clic en «Iniciar sesión» de una tarjeta sin sesión de uso
 *                                  (sin él, un aviso de lo que haría la app)
 *     cuerpo(host, volver)         si está, el panel abre con esa vista en lugar de las tarjetas
 *     altoMax                      alto del área de trabajo menos los márgenes, en DIP: el panel mide como
 *                                  mucho min(panel-alto-max, altoMax) y, si no cabe, la lista se desplaza
 *   panel.mostrar(construir)       cambia las tarjetas por otra vista: construir(host, volver)
 *   panel.volver()                 vuelve a las tarjetas (y el foco, a donde estaba)
 *   panel.capa(nodo, {foco}) → quitar()  pone nodo encima del panel, dentro de él (menús, confirmaciones);
 *                                  Esc quita la última capa y el foco vuelve a donde estaba (con foco: false, no lo toca)
 *   panel.avisar(texto)            aviso breve abajo del panel (lo que haría un clic en la app)
 *   panel.botonMenu(id)            el «⋯» de la cuenta id (o null), para anclar menús y cajas
 *   panel.abrirMenu(id, extra)     como pulsar ese «⋯»: llama a alMenu(cuenta, boton, panel, extra)
 *   panel.abrirAjustes(extra)      como pulsar el engranaje: llama a alAjustes(panel, boton, extra)
 *   Panel.escritorio(host, {escala, cuentas, alMenu, alAjustes, alLogin, cuerpo, alMenuBandeja}) → .desk,
 *     con .panel, .icono, .pintarIcono({terminado}) (repinta el icono al cambiar la opción) y .altoMax();
 *     alMenuBandeja(icono, panel, evento) = clic derecho en el icono
 *   Panel.tamanoIcono(escala)      tamaño del icono de la bandeja para esa escala
 *   Panel.CUENTAS                  datos ficticios del escenario «normal»
 *   Panel.cuentas(escenario)       datos de un escenario: Panel.ESCENARIOS = [[id, nombre]]
 *   Panel.estadoIcono(cuentas, op) estado del icono: espera > limite > trabajando > terminado > reposo
 *                                  («terminado» solo con op.terminado, la opción de Ajustes, encendida por defecto)
 *
 * Una cuenta: {id, nombre, plan, app: 'claude'|'antigravity', sala, abrir (texto),
 *   estadoApp: 'abierta'|'segundo'|'cerrada', limite?: {corto, exacto} (como un reinicio: «14:21» si es hoy, si no «lun 10:00»),
 *   sesiones: [{titulo, estado: 'trabajando'|'espera'|'libre'|'terminado', hace (min), pide?: 'permiso'|'pregunta'}]
 *   (en orden de entrada), uso: [{etiqueta, v (0-100 | null), reinicio?: {corto, exacto} | sinEmpezar: true}],
 *   notaUso?, error?: {tipo: 'uso'|'viejo'|'login', ...}, gemini?: true (botón «Abrir Gemini»)}.
 * La habitación (sala) es un ajuste: solo las de su ocupante (Claude → clawd, Antigravity → arco).
 *
 * Teclado: flechas arriba y abajo entre filas (cabecera, nombre de cada cuenta, sus sesiones),
 * izquierda y derecha dentro de una fila (nombre · Gemini · ⋯), Inicio y Fin, Intro o Espacio
 * para abrir y Esc para cerrar la capa o la vista abierta (en la app, también el panel).
 */
'use strict';
const Panel = (() => {
  const NB = ' ';
  const el = (tag, clase, html) => Pagina.el(tag, clase, html);

  /* ───────────── datos ficticios ───────────── */
  // En src/demo.js: gen.js comprueba su forma, los escribe en demo.json y los incrusta aquí como #demo (C-10).
  const DEMO = JSON.parse(document.getElementById('demo').textContent);
  const NOMBRES = DEMO.nombres;
  function cuentas(id) { return JSON.parse(JSON.stringify(DEMO.escenarios[id] || DEMO.escenarios.normal)); }
  function escenarioURL() { const e = new URLSearchParams(location.search).get('escenario'); return DEMO.escenarios[e] && e !== 'errores' ? e : 'normal'; }

  /* ───────────── reglas ───────────── */
  const PRIO = { espera: 0, trabajando: 1, terminado: 2, libre: 3 };   // la de composition.priority
  const MIN = 60000;
  const cuantas = (c, estado) => c.sesiones.filter(s => s.estado === estado).length;
  // Estado de la habitación para el motor: las sesiones en orden de entrada; el motor elige quién se ve.
  function estadoSala(c) {
    const room = c.estadoApp === 'cerrada' ? 'cerrada' : c.limite ? 'limite' : c.estadoApp === 'segundo' && !c.sesiones.length ? 'durmiendo' : 'activa';
    return { room, slots: room === 'activa' || room === 'limite' ? c.sesiones.map(s => ({ state: s.estado, desde: -s.hace * MIN })) : [] };
  }
  function estadoIcono(lista, op) {
    if (lista.some(c => cuantas(c, 'espera'))) return 'espera';
    if (lista.some(c => c.limite)) return 'limite';
    if (lista.some(c => cuantas(c, 'trabajando') && c.estadoApp !== 'cerrada')) return 'trabajando';
    if ((!op || op.terminado !== false) && lista.some(c => cuantas(c, 'terminado'))) return 'terminado';
    return 'reposo';
  }
  // Tooltip del icono: una línea por estado, en el orden del icono, con los nombres cortos de las cuentas.
  // Windows lo corta a 127 caracteres: con muchas cuentas, «y N más».
  function tooltip(lista, op) {
    const corto = c => c.nombre.replace(/^Claude · /, '');
    const quien = xs => { const n = xs.map(corto); return n.length < 3 ? n.join(' y ') : n.slice(0, 2).join(', ') + ' y ' + (n.length - 2) + ' más'; };
    const filas = [['Te espera', lista.filter(c => cuantas(c, 'espera'))], ['En el límite', lista.filter(c => c.limite)],
      ['Trabajando', lista.filter(c => c.estadoApp !== 'cerrada' && cuantas(c, 'trabajando'))],
      ['Terminado', !op || op.terminado !== false ? lista.filter(c => cuantas(c, 'terminado')) : []]]
      .filter(f => f[1].length).map(([t, xs]) => t + ': ' + quien(xs));
    const t = 'Atalaia' + (filas.length ? '\n' + filas.join('\n') : ' · sin actividad');
    return t.length > 127 ? t.slice(0, 126) + '…' : t;
  }
  const appNombre = c => (c.app === 'antigravity' ? 'Antigravity' : 'Claude Desktop');
  // «hasta las 14:21» si el límite acaba hoy; si no, «hasta el lun 10:00».
  const hasta = l => (/^\d/.test(l.corto) ? 'hasta las ' : 'hasta el ') + l.corto;
  const plural = (n, uno, varios) => n + ' ' + (n === 1 ? uno : varios);
  function hace(m) { return m < 1 ? 'ahora' : m < 60 ? m + NB + 'min' : Math.floor(m / 60) + NB + 'h ' + String(m % 60).padStart(2, '0') + NB + 'min'; }
  function resumen(c) {
    const e = cuantas(c, 'espera'), w = cuantas(c, 'trabajando'), t = cuantas(c, 'terminado'), l = cuantas(c, 'libre');
    if (c.estadoApp === 'cerrada') return appNombre(c) + ' cerrado';
    if (!c.sesiones.length) return c.estadoApp === 'segundo' ? 'En segundo plano, sin sesiones' : 'Sin sesiones';
    const partes = [];
    if (c.limite) partes.push('en el límite ' + hasta(c.limite));
    if (e) partes.push(plural(e, 'sesión te espera', 'sesiones te esperan'));
    if (w) partes.push(plural(w, 'trabajando', 'trabajando'));
    if (t) partes.push(plural(t, 'terminada', 'terminadas'));
    if (l) partes.push(plural(l, 'libre', 'libres'));
    return partes.join(', ');
  }
  const ESTADO_SESION = {
    trabajando: s => ({ glifo: s.app === 'antigravity' ? 'arco' : 'trabajando', clase: s.app === 'antigravity' ? 'ag' : 'work', der: hace(s.hace), dice: 'trabajando desde hace ' + hace(s.hace) }),
    espera: s => { const d = s.pide === 'pregunta' ? 'te pregunta' : 'pide permiso'; return { glifo: 'espera', clase: 'wait', der: d, dice: d }; },
    libre: () => ({ glifo: 'libre', clase: 'free', der: 'libre', dice: 'libre' }),
    terminado: s => ({ glifo: 'terminado', clase: 'done', der: 'terminó', dice: 'terminó hace ' + hace(s.hace) })
  };

  /* ───────────── panel ───────────── */
  function construir(host, op) {
    op = op || {};
    const escala = op.escala || Motor.escala, lista = op.cuentas || cuentas(escenarioURL());
    const g = (id, etiqueta) => Motor.glifoSVG(id, { escala, etiqueta });
    const p = el('div', 'panel');
    p.setAttribute('role', 'dialog'); p.setAttribute('aria-label', 'Atalaia');
    // Medidas de esta copia: DIP redondeados a píxeles físicos enteros y P píxeles físicos.
    const S = Motor.datos.tokens.sizes;
    for (const k in S) p.style.setProperty('--medida-' + k, Math.round(S[k] * escala) / escala + 'px');
    // Alto máximo: min(panel-alto-max, área de trabajo − 2 × panel-margen); el área la da quien coloca el panel.
    if (op.altoMax) p.style.maxHeight = Math.round(Math.min(op.altoMax, S['panel-alto-max']) * escala) / escala + 'px';
    if (escala !== Motor.escala) {
      p.style.zoom = String(escala / Motor.escala);
      p.style.setProperty('--p', Motor.css(Motor.P(escala), escala) + 'px');   // P de esta copia (tokens.pixels)
    }

    /* aviso breve (lo que haría el clic en la app) */
    let quitarAviso = null;
    p.avisar = texto => {
      if (quitarAviso) quitarAviso();
      const n = el('div', 'p-aviso'); n.setAttribute('role', 'status'); n.textContent = texto;
      const q = p.capa(n, { foco: false }); quitarAviso = q;
      setTimeout(() => { q(); if (quitarAviso === q) quitarAviso = null; }, 2200);
    };

    /* cabecera de una línea */
    const head = el('div', 'p-head');
    head.appendChild(Motor.lienzoPose('mini.parpadeo', { escala }));
    head.lastChild.setAttribute('aria-hidden', 'true'); head.lastChild.title = 'Atalaia';
    head.appendChild(el('h3', null, 'Atalaia'));
    const nEspera = lista.reduce((n, c) => n + cuantas(c, 'espera'), 0), nLimite = lista.filter(c => c.limite).length;
    // Con algo que atender, las píldoras ocupan el sitio del título (el nombre sigue en el panel y en el mini-Clawd):
    // así caben dos esperas y dos límites a cualquier escala y el engranaje no se mueve.
    if (nEspera || nLimite) head.classList.add('con-pildoras');
    const pildora = (clase, glifo, texto, titulo, destino) => {
      const b = el('button', 'pildora ' + clase, g(glifo) + '<span>' + texto + '</span>'); b.type = 'button'; b.title = titulo;
      // Con Ajustes o un menú abiertos, primero vuelve a las tarjetas.
      b.onclick = () => { p.cerrarCapas(); p.volver(); const d = p.querySelector(destino); if (d) { d.scrollIntoView({ block: 'nearest' }); d.focus(); } };
      head.appendChild(b);
    };
    if (nEspera) pildora('espera', 'espera', nEspera + NB + (nEspera === 1 ? 'te espera' : 'te esperan'), 'Ir a la sesión que te espera', '.s.wait');
    if (nLimite) pildora('limite', 'ficha-limite', nLimite + NB + 'en el límite', 'Ir a la cuenta en el límite', '.card.limite .acc');
    head.appendChild(el('span', 'sp'));
    const gs = el('button', 'ibtn', g('engranaje')); gs.type = 'button'; gs.title = 'Ajustes'; gs.setAttribute('aria-label', 'Ajustes');
    if (op.alAjustes) gs.setAttribute('aria-haspopup', 'menu');
    gs.onclick = () => { if (op.alAjustes) op.alAjustes(p, gs); };
    head.appendChild(gs);
    p.appendChild(head);

    /* tarjetas */
    const menus = {};   // id de cuenta → {cuenta, boton «⋯»}: para panel.botonMenu y panel.abrirMenu
    function tarjeta(c) {
      const sesiones = c.sesiones.map((s, i) => Object.assign({ app: c.app, i }, s)).sort((a, b) => PRIO[a.estado] - PRIO[b.estado] || a.i - b.i);
      const ficha = cuantas(c, 'espera') ? 'espera' : c.limite ? 'limite' : null;
      const card = el('li', 'card' + (ficha === 'espera' ? ' wait' : '') + (c.limite ? ' limite' : '') + (c.estadoApp === 'cerrada' ? ' cerrada' : ''));
      card.setAttribute('data-cuenta', c.id);
      card.appendChild(el('div', 'repisa'));
      const marco = el('div', 'marco'); marco.title = c.abrir + ' · ' + c.plan;
      const abrir = () => p.avisar(c.abrir.replace(/^Abrir/, 'Se abriría'));
      marco.onclick = e => { if (!e.target.closest('button') || e.target.closest('.acc')) abrir(); };
      const top = el('div', 'c-top');
      const dio = el('div', 'dio'); dio.setAttribute('aria-hidden', 'true');
      dio.appendChild(Motor.lienzoSala(c.sala, estadoSala(c), { escala }));
      top.appendChild(dio);
      const info = el('div', 'info');

      // Fila del nombre: nombre (es el botón de abrir) · indicador · Gemini · › · ⋯
      const nm = el('div', 'nm');
      const acc = el('button', 'acc'); acc.type = 'button'; acc.textContent = c.nombre;
      acc.setAttribute('aria-label', c.nombre + ' (' + c.plan + '). ' + resumen(c) + '. ' + c.abrir);
      nm.appendChild(acc);
      // Lo que se ve y el lector no tendría: el uso de cada ventana con su nivel y el motivo de un error
      // (en WPF, AutomationProperties.HelpText del botón).
      const desc = el('span', 'p-oculto'); desc.id = 'p-desc-' + (++nDesc);
      desc.textContent = (c.uso || []).map(u => u.etiqueta + ': ' + (u.v == null ? (u.sinEmpezar ? 'sin empezar' : 'sin datos') : u.v + ' %' + nivelTexto(u.v)) +
        (u.reinicio ? ', se reinicia ' + u.reinicio.exacto : '')).join(' · ') + (c.error ? '. ' + c.error.texto + (c.error.motivo ? ': ' + c.error.motivo : '') : '');
      nm.appendChild(desc); acc.setAttribute('aria-describedby', desc.id);
      if (!ficha && c.estadoApp !== 'cerrada') {
        const w = cuantas(c, 'trabajando'), t = cuantas(c, 'terminado');
        if (w || t) {
          const ag = c.app === 'antigravity', clase = w ? (ag ? 'ag' : 'work') : 'done', n = w || t;
          const ind = el('span', 'ind ' + clase, g(w ? (ag ? 'arco' : 'trabajando') : 'terminado') + (n > 1 ? '<span>×' + n + '</span>' : ''));
          ind.title = w ? plural(w, 'sesión trabajando', 'sesiones trabajando') + (ag ? ' en Antigravity' : '') : plural(t, 'sesión terminada', 'sesiones terminadas');
          ind.setAttribute('aria-hidden', 'true');
          nm.appendChild(ind);
        }
      }
      nm.appendChild(el('span', 'sp'));
      if (c.gemini) {
        const gb = el('button', 'tbtn gem', g('gemini')); gb.type = 'button'; gb.title = 'Abrir Gemini'; gb.setAttribute('aria-label', 'Abrir Gemini');
        gb.onclick = () => p.avisar('Se abriría Gemini');
        nm.appendChild(gb);
      }
      const go = el('span', 'go', g('flecha')); go.setAttribute('aria-hidden', 'true'); nm.appendChild(go);
      const mb = el('button', 'tbtn more', g('puntos')); mb.type = 'button'; mb.title = 'Más acciones'; mb.setAttribute('aria-label', 'Más acciones de ' + c.nombre);
      if (op.alMenu) mb.setAttribute('aria-haspopup', 'menu');
      mb.onclick = () => { if (op.alMenu) op.alMenu(c, mb, p); };
      menus[c.id] = { cuenta: c, boton: mb };
      nm.appendChild(mb);
      info.appendChild(nm);

      // Ficha de estado: solo «te espera» y «límite».
      if (ficha === 'espera') info.appendChild(el('div', 'chip espera', g('ficha-espera') + '<span>Te espera</span>'));
      else if (ficha === 'limite') {
        const ch = el('div', 'chip limite', g('ficha-limite') + '<span>Límite ' + hasta(c.limite) + '</span>');
        ch.title = 'En el límite: se puede volver a usar ' + c.limite.exacto;
        info.appendChild(ch);
      }

      // Sesiones (pulsables: abren esa sesión en su cuenta) o una línea.
      if (sesiones.length && c.estadoApp !== 'cerrada') {
        const ul = el('ul', 'ses'); ul.setAttribute('aria-label', 'Sesiones de ' + c.nombre);
        sesiones.forEach(s => {
          const E = ESTADO_SESION[s.estado](s), li = el('li');
          const b = el('button', 's ' + E.clase, '<span class="sg">' + g(E.glifo) + '</span><span class="st"></span><span class="tm">' + E.der + '</span>');
          b.type = 'button'; b.querySelector('.st').textContent = s.titulo;
          b.title = s.titulo + ' · ' + E.dice + ' · Abrir esta sesión en ' + c.nombre;
          b.setAttribute('aria-label', s.titulo + ', ' + E.dice + '. Abrir esta sesión');
          b.onclick = () => p.avisar('Se abriría «' + s.titulo + '» en ' + c.nombre);
          li.appendChild(b); ul.appendChild(li);
        });
        info.appendChild(ul);
      } else {
        const t = c.estadoApp === 'cerrada' ? appNombre(c) + ' cerrado' : c.estadoApp === 'segundo' ? 'En segundo plano · sin sesiones' : 'Sin sesiones';
        info.appendChild(el('div', 'linea', t));
      }
      top.appendChild(info);
      marco.appendChild(top);

      // Uso: una fila por barra y, si hace falta, una línea tenue o un aviso.
      const use = el('div', 'use'); use.setAttribute('aria-label', 'Uso de ' + c.nombre);
      const err = c.error && c.error.tipo;
      if (err === 'login') {
        const fila = el('div', 'sin-login', '<span class="lt"></span>');
        fila.querySelector('.lt').textContent = c.error.texto; fila.title = c.error.motivo;
        // Google AI Pro lee el uso con la sesión de agy: su salida es abrir Antigravity, no un inicio de sesión propio.
        const ag = c.app === 'antigravity', b = el('button', 'bprim', ag ? 'Abrir Antigravity' : 'Iniciar sesión'); b.type = 'button';
        b.setAttribute('aria-label', ag ? 'Abrir Antigravity para iniciar sesión en agy' : 'Iniciar sesión para ver el uso de ' + c.nombre);
        b.onclick = () => ag ? p.avisar('Se abriría Antigravity para que inicies sesión') : op.alLogin ? op.alLogin(c, p) : p.avisar('Se abriría el inicio de sesión de Claude Code para ' + c.nombre.replace(/^Claude · /, ''));
        fila.appendChild(b); use.appendChild(fila);
      }
      c.uso.forEach(u => use.appendChild(filaUso(u, g)));
      if (c.notaUso) use.appendChild(el('div', 'nota-uso', c.notaUso));
      if (err === 'uso' || err === 'viejo') {
        const a = el('div', 'aviso ' + err, g('atencion') + '<span></span>');
        a.querySelector('span').textContent = c.error.texto; a.title = c.error.motivo;
        use.appendChild(a);
      }
      marco.appendChild(use);
      card.appendChild(marco);
      return card;
    }
    const lc = el('ul', 'cards'); lc.setAttribute('aria-label', 'Cuentas');
    lista.forEach(c => lc.appendChild(tarjeta(c)));
    p.appendChild(lc);
    // Pista abajo cuando hay más tarjetas de las que caben: una raya del marco y «›» hacia abajo; un clic baja.
    // Mira la parte que se ve: la lista de tarjetas o la vista abierta (Ajustes, primeros pasos), y escucha su desplazamiento.
    const mas = el('div', 'p-mas', g('chevron')); mas.setAttribute('aria-hidden', 'true'); mas.title = 'Hay más abajo';
    const desplazable = () => (vista && lc.hidden ? vista : lc);
    mas.onclick = () => { const s = desplazable(); s.scrollBy({ top: s.clientHeight * 0.75, behavior: 'smooth' }); };
    p.appendChild(mas);
    const marcarMas = () => { const s = desplazable(); p.classList.toggle('hay-mas', s.scrollTop + s.clientHeight < s.scrollHeight - 1); };
    lc.addEventListener('scroll', marcarMas);

    /* enganches: otra vista en lugar de las tarjetas y capas encima */
    let vista = null, focoVista = null;
    const capas = [];
    p.volver = () => {
      if (!vista) return;
      vista.remove(); vista = null; lc.hidden = false; marcarMas(); if (p.alinear) p.alinear();
      if (focoVista && p.contains(focoVista)) focoVista.focus();
      focoVista = null;
    };
    p.mostrar = construirVista => {
      const f = document.activeElement;
      p.volver(); focoVista = p.contains(f) ? f : null; lc.hidden = true;
      vista = el('div', 'p-vista'); lc.after(vista); construirVista(vista, p.volver); marcarMas();
      vista.addEventListener('scroll', () => { marcarMas(); p.alinear(); }); if (p.alinear) p.alinear();
      return vista;
    };
    p.capa = (nodo, opc) => {
      const c = el('div', 'p-capa'), antes = document.activeElement;
      c.appendChild(nodo); p.appendChild(c);
      const item = { c, quitar: null };
      item.quitar = () => {
        const i = capas.indexOf(item); if (i < 0) return;
        capas.splice(i, 1); c.remove();
        if (!(opc && opc.foco === false) && antes && p.contains(antes)) antes.focus();
      };
      capas.push(item);
      if (p.alinear) p.alinear();
      return item.quitar;
    };
    p.cerrarCapas = () => { while (capas.length) capas[capas.length - 1].quitar(); };
    // El «⋯» de una cuenta y el engranaje, sin depender del marcado: para anclar menús y cajas, y para
    // abrirlos como si se pulsaran (escenas fijas de las pantallas).
    p.botonMenu = id => (menus[id] ? menus[id].boton : null);
    p.abrirMenu = (id, extra) => (menus[id] && op.alMenu ? op.alMenu(menus[id].cuenta, menus[id].boton, p, extra) : undefined);
    p.abrirAjustes = extra => (op.alAjustes ? op.alAjustes(p, gs, extra) : undefined);

    /* teclado */
    const visible = b => b.offsetParent !== null && !b.disabled;
    function filas() {
      const out = [[...head.querySelectorAll('button')]];
      if (lc.hidden) return out;
      lc.querySelectorAll('.card').forEach(card => {
        out.push([...card.querySelectorAll('.nm button')]);
        card.querySelectorAll('.s, .bprim').forEach(b => out.push([b]));
      });
      return out.map(f => f.filter(visible)).filter(f => f.length);
    }
    p.addEventListener('keydown', e => {
      if (e.key === 'Escape') {
        if (capas.length) capas[capas.length - 1].quitar();
        else if (vista) p.volver();
        else p.avisar('Esc cierra el panel');
        e.preventDefault(); return;
      }
      if (['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Home', 'End'].indexOf(e.key) < 0) return;
      if (e.target.closest('.p-capa, .p-vista')) return;   // las capas y las vistas llevan su propio teclado
      const F = filas(), fi = F.findIndex(f => f.indexOf(e.target) >= 0);
      if (fi < 0) return;
      const ci = F[fi].indexOf(e.target);
      let destino = null;
      if (e.key === 'ArrowLeft' || e.key === 'ArrowRight') {
        const n = F[fi].length; if (n > 1) destino = F[fi][(ci + (e.key === 'ArrowRight' ? 1 : n - 1)) % n];
      } else if (e.key === 'Home' || e.key === 'End') {
        const tarjetas = F.filter(f => f[0].classList.contains('acc'));
        destino = tarjetas.length ? (e.key === 'Home' ? tarjetas[0][0] : tarjetas[tarjetas.length - 1][0]) : null;
      } else {
        const fj = fi + (e.key === 'ArrowDown' ? 1 : -1);
        if (fj >= 0 && fj < F.length) destino = F[fj][Math.min(ci, F[fj].length - 1)];
      }
      if (destino) { destino.focus(); destino.scrollIntoView({ block: 'nearest' }); e.preventDefault(); }
    });

    host.appendChild(p);
    if (op.cuerpo) p.mostrar(op.cuerpo);
    p.marcarMas = marcarMas;
    // La columna de etiquetas de uso («5 h», «Semana»…) mide lo mismo en todas las tarjetas: así las barras empiezan y
    // acaban a la vez. En WPF, Grid.IsSharedSizeScope en la lista y SharedSizeGroup en la columna.
    p.medirUso = () => {
      const z = p.currentCSSZoom || 1; let w = 0;
      p.style.removeProperty('--uso-etiqueta');
      p.querySelectorAll('.u .lab').forEach(l => { w = Math.max(w, l.getBoundingClientRect().width / z); });
      if (w > 0) p.style.setProperty('--uso-etiqueta', Math.ceil(w * escala) / escala + 'px');
    };
    // Cada glifo empieza en un píxel físico entero (si no, a 175 % los puntos del «⋯» salen de 4 × 3). En WPF lo hace
    // UseLayoutRounding; aquí, un translate con la fracción de píxel, tras montar, al cambiar de vista y al desplazarse.
    let alineando = false;
    p.alinear = () => {
      if (alineando) return;
      alineando = true;
      requestAnimationFrame(() => {
        alineando = false;
        const gs = [...p.querySelectorAll('svg')], dpr = window.devicePixelRatio || 1, z = p.currentCSSZoom || 1;
        gs.forEach(s => { s.style.translate = ''; });
        gs.map(s => s.getBoundingClientRect()).forEach((r, i) => {
          const fx = r.left * dpr - Math.round(r.left * dpr), fy = r.top * dpr - Math.round(r.top * dpr);
          if (Math.abs(fx) > 0.01 || Math.abs(fy) > 0.01) gs[i].style.translate = -fx / (dpr * z) + 'px ' + -fy / (dpr * z) + 'px';
        });
      });
    };
    const ajustar = () => { marcarMas(); p.medirUso(); p.alinear(); };
    requestAnimationFrame(ajustar);
    if (document.fonts) document.fonts.ready.then(ajustar);
    lc.addEventListener('scroll', () => p.alinear());
    return p;
  }

  let nDesc = 0;
  const nivelTexto = v => (v >= 90 ? ', crítico' : v >= 75 ? ', alto' : '');
  // Una fila de uso: etiqueta · barra (madera, ámbar ≥ 75 %, rojo ≥ 90 %) · cifra · reinicio.
  function filaUso(u, g) {
    const v = u.v, lv = v == null ? 'off' : v >= 90 ? 'crit' : v >= 75 ? 'warn' : 'ok';
    const fila = el('div', 'u ' + lv);
    const cifra = v == null ? '—' : v + NB + '%';
    const rs = u.reinicio ? 'se reinicia ' + u.reinicio.exacto : u.sinEmpezar ? 'la ventana empieza con el primer mensaje' : '';
    fila.setAttribute('role', 'meter'); fila.setAttribute('aria-label', u.etiqueta);
    fila.setAttribute('aria-valuemin', '0'); fila.setAttribute('aria-valuemax', '100'); fila.setAttribute('aria-valuenow', String(v || 0));
    fila.setAttribute('aria-valuetext', (v == null ? (u.sinEmpezar ? 'sin empezar' : 'sin datos') : v + ' % usado' + nivelTexto(v)) + (rs ? ', ' + rs : ''));
    fila.title = u.etiqueta + ': ' + (v == null ? (u.sinEmpezar ? 'sin empezar' : 'sin datos') : v + ' % usado') + (rs ? ' · ' + rs : '');
    const lleno = v != null && v >= 100, ancho = v == null ? 0 : Math.max(0, Math.min(100, v)) / 100;
    fila.innerHTML = '<span class="lab"></span><span class="bar">' + (ancho > 0 ? '<i class="' + (lleno ? 'lleno' : '') + '" style="--v:' + ancho + '"></i>' : '') + '</span>' +
      '<span class="val">' + (lv === 'crit' ? g('critico') : lv === 'warn' ? g('atencion') : '') + '<b>' + cifra + '</b></span>' +
      '<span class="rs">' + (u.reinicio ? g('reinicio') + '<span>' + u.reinicio.corto + '</span>' : u.sinEmpezar ? '<span>sin empezar</span>' : '') + '</span>';
    fila.querySelector('.lab').textContent = u.etiqueta;
    return fila;
  }

  /* ───────────── escritorio de muestra ───────────── */
  // Tamaño del icono de la bandeja para una escala: 16 px × escala, el mayor que exista.
  function tamanoIcono(escala) {
    const T = Motor.datos.tray, hay = T.drawn.concat(T.derived.map(d => d.size)).sort((a, b) => a - b);
    return hay.filter(n => n <= Math.round(16 * escala)).pop() || hay[0];
  }
  function escritorio(host, op) {
    op = op || {};
    const escala = op.escala || Motor.escala, barra = Pagina.tema() === 'dark' ? 'oscuro' : 'claro';
    const lista = op.cuentas || cuentas(escenarioURL());
    const desk = el('div', 'desk'), fly = el('div', 'flyout');
    desk.appendChild(fly);
    const tb = el('div', 'taskbar', '<div class="tb-apps"><i class="a1"></i><i class="a2 on"></i><i class="a3"></i></div>' +
      '<div class="tray"><div class="ti" title="Mostrar iconos ocultos"><svg width="16" height="16" viewBox="0 0 16 16"><path d="M3.5 10 8 5.5 12.5 10" fill="none" stroke="currentColor" stroke-width="1.2" stroke-linecap="round" stroke-linejoin="round"/></svg></div>' +
      '<div class="ti hot"></div><div class="grp">' +
      '<svg width="16" height="16" viewBox="0 0 16 16" aria-label="Wi-Fi"><path d="M1.6 6.2a9.2 9.2 0 0 1 12.8 0M3.7 8.4a6.2 6.2 0 0 1 8.6 0M5.8 10.6a3.2 3.2 0 0 1 4.4 0" fill="none" stroke="currentColor" stroke-width="1.15" stroke-linecap="round"/><circle cx="8" cy="12.9" r="1" fill="currentColor"/></svg>' +
      '<svg width="16" height="16" viewBox="0 0 16 16" aria-label="Sonido"><path d="M2.5 6h2.2L8 3.2v9.6L4.7 10H2.5z" fill="none" stroke="currentColor" stroke-width="1.1" stroke-linejoin="round"/><path d="M10.4 5.6a3.4 3.4 0 0 1 0 4.8M12.2 3.9a5.8 5.8 0 0 1 0 8.2" fill="none" stroke="currentColor" stroke-width="1.1" stroke-linecap="round"/></svg>' +
      '<svg width="16" height="16" viewBox="0 0 16 16" aria-label="Batería"><rect x="1.5" y="4.5" width="11.5" height="7" rx="1.5" fill="none" stroke="currentColor" stroke-width="1.1"/><rect x="3" y="6" width="7" height="4" rx=".6" fill="currentColor"/><path d="M14.3 6.6v2.8" stroke="currentColor" stroke-width="1.2" stroke-linecap="round"/></svg>' +
      '</div><div class="clock"><span>12:41</span><span>03/12/2026</span></div><div class="showdesk"></div></div>');
    // El icono sigue la prioridad del contrato (espera > limite > trabajando > terminado > reposo); se repinta al cambiar
    // la opción «terminado» de Ajustes (desk.pintarIcono({ terminado })).
    const ti = tb.querySelector('.ti.hot');
    desk.pintarIcono = o => {
      if (o) Object.assign(op, o);
      ti.title = tooltip(lista, op);
      ti.replaceChildren(Motor.lienzoIcono(tamanoIcono(escala), barra, estadoIcono(lista, op), { escala }));
    };
    desk.pintarIcono();
    desk.appendChild(tb);
    const panel = construir(fly, { escala, cuentas: lista, alMenu: op.alMenu, alAjustes: op.alAjustes, alLogin: op.alLogin, cuerpo: op.cuerpo });
    ti.oncontextmenu = e => { e.preventDefault(); if (op.alMenuBandeja) op.alMenuBandeja(ti, panel, e); };
    desk.panel = panel; desk.icono = ti;
    host.appendChild(desk);
    // El área de trabajo del escritorio de muestra (sin la barra) limita el alto del panel.
    desk.altoMax = () => { const z = desk.currentCSSZoom || 1, S = Motor.datos.tokens.sizes, a = desk.getBoundingClientRect().height / z - tb.getBoundingClientRect().height / z;
      return a > 0 ? a - 2 * S['panel-margen'] : 0; };
    const am = desk.altoMax(); if (am) { const P0 = desk.panel; P0.style.maxHeight = Math.round(Math.min(am, Motor.datos.tokens.sizes['panel-alto-max']) * escala) / escala + 'px'; P0.marcarMas(); }
    return desk;
  }

  // Selector de escenario (de la página, no de la app): ?escenario=normal|limite|cerrado
  function selector() {
    const actual = escenarioURL(), nav = el('nav', 'panel-escenarios', '<span>Escenario</span>');
    nav.setAttribute('aria-label', 'Escenario de los datos ficticios');
    NOMBRES.forEach(([id, texto]) => {
      const a = el('a', null, texto); a.href = Pagina.enlace({ escenario: id === 'normal' ? null : id });
      if (id === actual) a.setAttribute('aria-current', 'true');
      nav.appendChild(a);
    });
    return nav;
  }

  Pagina.registrar({
    id: 'panel', titulo: 'Panel en el escritorio', nota: 'anclado a 12 px de la barra y del borde · ?escenario=normal|limite|cerrado',
    construir(host, ctx) {
      // Con pantallas cargada, el escritorio lleva conectados los menús, Ajustes y el inicio de sesión.
      const esc = h => (typeof Pantallas !== 'undefined' ? Pantallas.escritorio(h, { cuentas: cuentas(escenarioURL()) }) : escritorio(h));
      if (ctx.sola) { const d = esc(host); d.appendChild(selector()); return; }
      host.appendChild(selector());
      const fila = el('div', 'escena-panel');
      esc(fila);
      host.appendChild(fila);
      host.appendChild(el('p', 'pie', 'El icono de la bandeja va a ' + tamanoIcono(ctx.escala) + ' px reales; el pixel art del panel, a P = ' + ctx.P + '.'));
    }
  });

  return { construir, escritorio, tamanoIcono, estadoIcono, cuentas, CUENTAS: cuentas('normal'), ESCENARIOS: NOMBRES };
})();
