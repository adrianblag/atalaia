/* Dueño: pantallas.
 *
 * Pantallas aparte del panel: menú del icono de la bandeja, menú del
 * engranaje, menú «⋯» de cada tarjeta con la confirmación de «Cerrar del todo», inicio de sesión
 * de uso, Ajustes como vista del panel y primera ejecución. Se montan con los enganches del panel
 * (ESQUEMA.md §16), sin copiar su marcado:
 *   Panel.construir / Panel.escritorio con alMenu, alAjustes, alLogin, cuerpo y alMenuBandeja;
 *   panel.mostrar / panel.volver (Ajustes y primera ejecución), panel.capa (menús y confirmaciones:
 *   el panel quita la última capa con Esc y devuelve el foco), panel.avisar (lo que haría la app) y,
 *   en las escenas fijas, panel.botonMenu / abrirMenu / abrirAjustes (el «⋯» y el engranaje).
 * Reutiliza del panel sus tokens, sus glifos (Motor.glifoSVG) y sus botones (.bprim, .ibtn, .tbtn).
 * Da Pantallas.escritorio(host, op) (en window): el escritorio de la escena 1 con todo enganchado (menú del
 * icono, «⋯», engranaje con Ajustes e inicio de sesión); la vista «panel» lo usa si existe.
 *
 * Menús (role=menu): ↑/↓ con vuelta, Inicio/Fin, → abre el submenú y ← lo cierra, Intro o Espacio,
 * la letra subrayada (tecla de acceso), Esc cierra el nivel de arriba y Tab cierra el menú. El ratón
 * resalta la fila (y le da el foco); «Más» abre su submenú a los 300 ms o al pulsar. Un clic fuera
 * cierra el menú sin llegar a lo de debajo, como en Windows. El menú del icono es una ventana aparte
 * (en la página, encima del escritorio de muestra y a 12 DIP de la barra, como el panel).
 * Confirmaciones e inicio de sesión: caja flotante junto a «⋯», con el foco dentro (Tab da la vuelta).
 * Ajustes y primera ejecución: ↑/↓ entre filas, ←/→ dentro de una fila y en los grupos de opciones,
 * Alt+↑/↓ cambia el orden de la cuenta enfocada y Esc vuelve a las tarjetas. Lo que se ve en las
 * tarjetas (nombre, orden, ocultar, habitación, sesión de uso) se aplica al momento: la página
 * reconstruye el panel con Panel.construir y la vista abierta.
 *
 * Ajustes de la app (los guarda la app; no son del contrato):
 *   por cuenta: nombre, orden, oculta, sala (solo las de su ocupante: Claude → clawd, Antigravity →
 *     arco), segundo (Claude: preferences.menuBarEnabled del perfil; solo se escribe con esa instancia
 *     cerrada), conWindows (abre oculta con --startup) y login (Claude: sesión de uso propia del widget;
 *     Google AI Pro: la sesión de agy, que el widget no gestiona: si falta, la salida es abrir Antigravity).
 *     En «Cuentas» se añade una cuenta de Claude (nombre y nota; empieza «Sin iniciar»).
 *   generales: animaciones (siempre | windows | nunca), terminado (el estado «terminado» del icono;
 *     encendido por defecto), arranque (HKCU\…\Run), atajo (Win+Mayús+I; si
 *     otra app lo tiene, se avisa), iconos (IsPromoted = 0 en Claude, Antigravity y Gemini) y
 *     actualizaciones (gh): al día, buscando, nueva o sin gh.
 */
'use strict';
// Global de primer nivel, como Panel: Pantallas.escritorio(host, op).
const Pantallas = (() => {
  const el = (tag, clase, html) => Pagina.el(tag, clase, html);
  let contador = 0;
  const uid = p => 'pantalla-' + p + '-' + (++contador);
  const SALAS = { estudio: 'Estudio', despacho: 'Despacho', dormitorio: 'Dormitorio', espacio: 'Espacio' };
  const ORDEN_SALAS = ['estudio', 'despacho', 'dormitorio', 'espacio'];
  const OCUPANTE = { claude: 'clawd', antigravity: 'arco' };
  const BARRA = 48;   // alto de la barra de tareas del escritorio de muestra (la de la página)
  const corto = c => c.nombre.replace(/^Claude · /, '');
  const sala = id => SALAS[id] || id.charAt(0).toUpperCase() + id.slice(1);
  const glifo = (escala, id) => Motor.glifoSVG(id, { escala });
  const glifoEn = (escala, id) => '<span class="pantalla-g">' + glifo(escala, id) + '</span>';   // centrado en la primera línea
  const zoomDe = n => n.currentCSSZoom || 1;
  const limitar = (v, a, b) => Math.max(a, Math.min(v, b));
  const conTeclado = n => !!(n && n.matches && n.matches(':focus-visible'));
  const ENFOCABLE = 'button:not([disabled]):not([tabindex="-1"]), input:not([disabled]), [tabindex="0"]';
  function boton(clase, html, clave) {
    const b = el('button', clase, html); b.type = 'button';
    if (clave) b.dataset.clave = clave;
    return b;
  }
  const SESION = {
    trabajando: (s, c) => (c.app === 'antigravity' ? { glifo: 'arco', clase: 'pantalla-ses-ag', dice: 'trabajando' } : { glifo: 'trabajando', clase: 'pantalla-ses-trabaja', dice: 'trabajando' }),
    espera: s => ({ glifo: 'espera', clase: 'pantalla-ses-espera', dice: s.pide === 'pregunta' ? 'te pregunta' : 'pide permiso' })
  };

  /* ───────────── datos: cuentas del panel con sus ajustes ───────────── */
  function sinLogin(c) {
    c.ajustes.login = false; c.uso = [];
    c.error = c.app === 'antigravity'
      ? { tipo: 'login', texto: 'agy no tiene sesión', motivo: 'El uso de Google AI Pro se lee con la sesión de agy, que no está iniciada. Abre Antigravity e inicia sesión.' }
      : { tipo: 'login', texto: 'Inicia sesión para ver el uso', motivo: 'El widget lee el uso con su propio inicio de sesión de Claude Code, que falta o ha caducado.' };
  }
  function conLogin(c) {
    c.ajustes.login = true;
    if (c.error && c.error.tipo === 'login') delete c.error;
    if (!c.uso.length) c.uso = c.usoGuardado;
  }
  function conAjustes(c, extra) {
    const a = Object.assign({ oculta: false, segundo: c.app === 'claude', conWindows: false, login: !(c.error && c.error.tipo === 'login') }, extra);
    if (a.segundoGuardado === undefined) a.segundoGuardado = a.segundo;
    const x = Object.assign({}, c, { ajustes: a, usoGuardado: c.uso });
    if (!a.login) sinLogin(x);
    return x;
  }
  // Un controlador por copia del panel: sus cuentas, los ajustes generales y los enganches.
  function controlador(op) {
    op = op || {};
    const ctl = {
      escala: op.escala || Motor.escala,
      datos: (op.cuentas || Panel.cuentas('normal')).map(c => conAjustes(c, op.ajustes && op.ajustes[c.id])),
      general: Object.assign({ animaciones: 'siempre', windowsAnima: false, arranque: true, terminado: true, atajo: 'Win+Mayús+I', atajoOcupado: false,
        iconos: true, version: '0.1.0', actualizacion: 'aldia', nueva: '0.2.0' }, op.general),
      panel: null, desk: null, vista: null
    };
    ctl.anfitrion = { raiz: () => ctl.panel, capa: (n, o) => ctl.panel.capa(n, o), esc: false, escala: ctl.escala };
    const de = c => ctl.datos.find(x => x.id === c.id) || c;   // la cuenta propia, aunque el panel dé una copia
    ctl.opciones = extra => Object.assign({
      escala: ctl.escala, cuentas: ctl.datos.filter(c => !c.ajustes.oculta), altoMax: ctl.desk && ctl.desk.altoMax ? ctl.desk.altoMax() : undefined, terminado: ctl.general.terminado,
      // extra.teclado (de panel.abrirMenu / abrirAjustes) fuerza el aspecto de teclado en las escenas fijas.
      alMenu: (c, b, p, extra) => menuCuenta(ctl, de(c), b, extra && extra.teclado != null ? extra.teclado : conTeclado(b)),
      alAjustes: (p, b, extra) => menuEngranaje(ctl, extra && extra.teclado != null ? extra.teclado : conTeclado(b), b),
      alLogin: c => {
        const a = document.activeElement, dentro = a && ctl.panel.contains(a);
        login(ctl, de(c), dentro ? rectEn(a, ctl.panel) : null, conTeclado(a), ok => { if (ok) ctl.reconstruir(); });
      }
    }, extra);
    ctl.montar = (host, extra) => (ctl.panel = Panel.construir(host, ctl.opciones(extra)));
    // Algo que se ve en las tarjetas ha cambiado: panel nuevo (con la vista abierta, si la hay).
    ctl.reconstruir = cuerpo => {
      const viejo = ctl.panel, oculto = viejo.style.display === 'none';
      ctl.panel = Panel.construir(viejo.parentNode, ctl.opciones(cuerpo ? { cuerpo } : {}));
      viejo.remove();
      if (oculto) ctl.panel.style.display = 'none';
      if (ctl.desk) ctl.desk.panel = ctl.panel;
      return ctl.panel;
    };
    ctl.verPanel = si => { ctl.panel.style.display = si ? '' : 'none'; };
    ctl.avisar = texto => {
      if (ctl.desk && ctl.panel.style.display === 'none') avisoEscritorio(ctl.desk, texto);
      else ctl.panel.avisar(texto);
    };
    ctl.enVista = tipo => !!(ctl.vista && ctl.vista.tipo === tipo && ctl.vista.host.isConnected);
    return ctl;
  }

  /* ───────────── geometría: coordenadas locales (px de CSS sin zoom) de la raíz ───────────── */
  function rectEn(nodo, raiz) {
    const r = nodo.getBoundingClientRect(), b = raiz.getBoundingClientRect(), z = zoomDe(raiz);
    return { x: (r.left - b.left) / z, y: (r.top - b.top) / z, w: r.width / z, h: r.height / z };
  }
  // modo: 'debajo' (bajo el ancla y alineada a su derecha; si no cabe, encima), 'lado' (submenú: a la
  // derecha del menú o, si no cabe, a la izquierda) o 'punto' (menú del icono: encima de la barra).
  // Sin ancla, centrada. La posición se redondea a píxeles físicos.
  function colocar(caja, raiz, ancla, modo, op) {
    op = op || {};
    const z = zoomDe(raiz), b = raiz.getBoundingClientRect(), W = b.width / z, H = b.height / z;
    const r = caja.getBoundingClientRect(), w = r.width / z, h = r.height / z;
    const m = op.margen != null ? op.margen : Motor.datos.tokens.sizes['menu-margen'], abajo = op.abajo || 0, s = op.solape || 0, g = op.hueco || 0;
    let x, y;
    if (!ancla) { x = (W - w) / 2; y = (H - h) / 3; }
    else if (modo === 'lado') { x = ancla.x + ancla.w - s; if (x + w > W - m) x = ancla.x - w + s; y = ancla.y - (op.arriba || 0); }
    else if (modo === 'punto') { x = ancla.x; if (x + w > W - m) x = ancla.x + ancla.w - w; y = H - abajo - h; }
    else { x = ancla.x + ancla.w - w; y = ancla.y + ancla.h + g; if (y + h > H - m && ancla.y - g - h >= m) y = ancla.y - g - h; }
    x = limitar(x, m, W - m - w); y = limitar(y, m, H - m - abajo - h);
    const k = z * (window.devicePixelRatio || 1);
    caja.style.left = Math.round(x * k) / k + 'px'; caja.style.top = Math.round(y * k) / k + 'px';
  }
  // Desplaza solo el contenedor (nunca la página) para que se vea el nodo.
  function asomar(host, nodo) {
    const h = host.getBoundingClientRect(), r = nodo.getBoundingClientRect(), z = zoomDe(host);
    if (r.bottom > h.bottom) host.scrollTop += Math.min(r.bottom - h.bottom, r.top - h.top) / z + 4;
    else if (r.top < h.top) host.scrollTop -= (h.top - r.top) / z + 4;
  }

  /* ───────────── capas en el escritorio y aviso de escritorio ───────────── */
  function capaEscritorio(desk) {
    return (nodo, opc) => {
      const c = el('div', 'pantalla-capa'), antes = document.activeElement;
      let fuera = false;
      c.appendChild(nodo); desk.appendChild(c);
      return () => {
        if (fuera) return;
        fuera = true; c.remove();
        if (!(opc && opc.foco === false) && antes && antes !== document.body && antes.isConnected) antes.focus({ preventScroll: true });
      };
    };
  }
  function avisoEscritorio(desk, texto) {
    const previo = desk.querySelector('.pantalla-aviso');
    if (previo) previo.remove();
    const n = el('div', 'pantalla-aviso'); n.setAttribute('role', 'status'); n.textContent = texto;
    desk.appendChild(n);
    setTimeout(() => n.remove(), 2400);
  }

  /* ───────────── menús ───────────── */
  // «A&justes» → texto con la tecla de acceso subrayada.
  function conTecla(texto) {
    const i = texto.indexOf('&'), plano = texto.replace('&', ''), s = el('span', 'pantalla-texto');
    if (i < 0) { s.textContent = plano; return { nodo: s, tecla: null, plano }; }
    const u = el('u'); u.textContent = texto[i + 1];
    s.append(texto.slice(0, i), u, texto.slice(i + 2));
    return { nodo: s, tecla: texto[i + 1].toLowerCase(), plano };
  }
  // items: [{texto (con «&»), glifo?, atajo?, pista?, pistaAviso?, defecto?, desactivado?, sub?: () => items, accion?(teclado)}] y '-'.
  function cajaMenu(items, etiqueta, escala) {
    const caja = el('div', 'pantalla-menu'), filas = [], iconos = items.some(it => it !== '-' && it.glifo);
    caja.setAttribute('role', 'menu'); caja.tabIndex = -1;
    if (etiqueta) caja.setAttribute('aria-label', etiqueta);
    items.forEach(it => {
      if (it === '-') { const s = el('div', 'pantalla-sep'); s.setAttribute('role', 'separator'); caja.appendChild(s); return; }
      // Rótulo (p. ej. «En Terminal» arriba de «Más»): no se elige y el teclado lo salta, como a los separadores.
      if (it.rotulo) {
        const r = el('div', 'pantalla-rotulo'); r.setAttribute('role', 'presentation');
        if (iconos) r.appendChild(el('span', 'pantalla-ico', it.glifo ? glifo(escala, it.glifo) : ''));
        r.appendChild(el('span', 'pantalla-texto', it.rotulo)); caja.appendChild(r); return;
      }
      const f = el('div', 'pantalla-item' + (it.defecto ? ' pantalla-defecto' : ''));
      f.setAttribute('role', 'menuitem'); f.tabIndex = -1;
      if (iconos) f.appendChild(el('span', 'pantalla-ico', it.glifo ? glifo(escala, it.glifo) : ''));
      const t = conTecla(it.texto); f.appendChild(t.nodo);
      const lado = it.atajo || it.pista;
      if (lado) { const a = el('span', 'pantalla-atajo' + (it.pistaAviso ? ' pantalla-alerta' : '')); a.textContent = lado; f.appendChild(a); }
      if (it.sub) { f.setAttribute('aria-haspopup', 'menu'); f.setAttribute('aria-expanded', 'false'); f.appendChild(el('span', 'pantalla-flecha', glifo(escala, 'flecha'))); }
      if (it.desactivado) f.setAttribute('aria-disabled', 'true');
      if (t.tecla) f.setAttribute('aria-keyshortcuts', t.tecla.toUpperCase());
      f.setAttribute('aria-label', t.plano + (lado ? ' (' + lado + ')' : ''));
      filas.push({ f, it, tecla: t.tecla });
      caja.appendChild(f);
    });
    return { caja, filas };
  }
  // Abre un menú en una capa del anfitrión (panel o escritorio). op: {etiqueta, ancla, modo, abajo,
  // margen, teclado, abridor}. Devuelve {cerrar, abrirSub(i)} (abrirSub: para las escenas fijas).
  function menu(anf, items, op) {
    // Las letras de acceso se subrayan si el menú se abrió con el teclado o en cuanto se usa (como en Windows).
    const raiz = anf.raiz(), velo = el('div', 'pantalla-velo'), arbol = { vivo: true, teclas: !!op.teclado };
    const n0 = nivel(items, op.etiqueta, null);
    velo.appendChild(n0.caja);
    n0.quitar = anf.capa(velo);
    colocar(n0.caja, raiz, op.ancla, op.modo, { abajo: op.abajo, margen: op.margen, hueco: Motor.datos.tokens.sizes['espaciado-2'] });
    if (op.abridor) { op.abridor.setAttribute('aria-haspopup', 'menu'); op.abridor.setAttribute('aria-expanded', 'true'); }
    velo.addEventListener('pointerdown', e => { if (e.target === velo) { e.preventDefault(); cerrarTodo(); } });
    velo.addEventListener('contextmenu', e => e.preventDefault());
    if (op.teclado) n0.enfocar(0, true); else n0.caja.focus({ preventScroll: true });

    function cerrado() { arbol.vivo = false; if (op.abridor) op.abridor.setAttribute('aria-expanded', 'false'); }
    function cerrarTodo() { if (!arbol.vivo) return; cerrarSub(n0); n0.quitar(); cerrado(); }
    function masHondo(N) { return N.abierto ? masHondo(N.abierto.nivel) : N; }
    function nivel(lista, etiqueta, padre) {
      const { caja, filas } = cajaMenu(lista, etiqueta, anf.escala);
      caja.classList.add('pantalla-flota');
      if (arbol.teclas) caja.classList.add('pantalla-teclas');
      const N = { caja, filas, padre, abierto: null, reloj: 0, quitar: null };
      // La fila elegida lleva .sel (ratón o teclado) y el foco; .tecleando dibuja además el marco del foco.
      N.enfocar = (i, teclado) => { const x = filas[i]; if (x) elegir(N, x, teclado); };
      filas.forEach(fila => {
        fila.f.addEventListener('pointerenter', () => sobre(N, fila));
        fila.f.addEventListener('pointermove', () => { if (!fila.f.classList.contains('pantalla-sel') || caja.classList.contains('pantalla-tecleando')) elegir(N, fila, false); });
        fila.f.addEventListener('click', () => activar(N, fila, false));
      });
      caja.addEventListener('pointerenter', () => { if (N.padre) clearTimeout(N.padre.reloj); });
      caja.addEventListener('pointerleave', () => {
        clearTimeout(N.reloj);
        if (N.abierto) return;
        elegir(N, null, false);
        if (caja.contains(document.activeElement)) caja.focus({ preventScroll: true });
      });
      caja.addEventListener('keydown', e => tecla(N, e));
      return N;
    }
    function elegir(N, fila, teclado) {
      N.filas.forEach(x => x.f.classList.toggle('pantalla-sel', x === fila));
      N.caja.classList.toggle('pantalla-tecleando', !!(fila && teclado));
      if (fila && document.activeElement !== fila.f) fila.f.focus({ preventScroll: true });
    }
    function sobre(N, fila) {
      elegir(N, fila, false);
      clearTimeout(N.reloj);
      if (N.abierto && N.abierto.fila === fila) return;
      if (fila.it.sub && !fila.it.desactivado) N.reloj = setTimeout(() => abrirSub(N, fila, false), 300);
      else if (N.abierto) N.reloj = setTimeout(() => cerrarSub(N), 300);
    }
    function abrirSub(N, fila, teclado) {
      clearTimeout(N.reloj);
      if (!arbol.vivo || !N.caja.isConnected) return;
      if (N.abierto && N.abierto.fila === fila) { if (teclado) N.abierto.nivel.enfocar(0, true); return; }
      cerrarSub(N);
      const S = nivel(fila.it.sub(), conTecla(fila.it.texto).plano, N);
      S.quitar = anf.capa(S.caja, { foco: false });   // al cerrarlo, el foco lo pone quien lo cierra
      const m = rectEn(N.caja, raiz), r = rectEn(fila.f, raiz);
      const relleno = parseFloat(getComputedStyle(S.caja).paddingTop) || 0;
      colocar(S.caja, raiz, { x: m.x, y: r.y, w: m.w, h: r.h }, 'lado', { abajo: op.abajo, margen: op.margen, solape: Motor.datos.tokens.sizes['submenu-solape'], arriba: relleno });
      fila.f.setAttribute('aria-expanded', 'true');
      N.abierto = { fila, nivel: S };
      if (teclado) S.enfocar(0, true);
    }
    function cerrarSub(N) {
      clearTimeout(N.reloj);
      if (!N.abierto) return;
      const { fila, nivel: S } = N.abierto;
      cerrarSub(S); S.quitar();
      fila.f.setAttribute('aria-expanded', 'false'); N.abierto = null;
    }
    function alPadre(N) { const P = N.padre, fila = P.abierto && P.abierto.fila; cerrarSub(P); if (fila) elegir(P, fila, true); }
    function activar(N, fila, teclado) {
      if (fila.it.desactivado) return;
      if (fila.it.sub) { abrirSub(N, fila, teclado); return; }
      cerrarTodo();
      if (fila.it.accion) fila.it.accion(teclado);
    }
    function tecla(N, e) {
      const k = e.key, n = N.filas.length, i = N.filas.findIndex(x => x.f.classList.contains('pantalla-sel')), fila = N.filas[i];
      if (!arbol.teclas && k !== 'Tab' && k !== 'Escape') {
        arbol.teclas = true;
        for (let x = n0; x; x = x.abierto && x.abierto.nivel) x.caja.classList.add('pantalla-teclas');
      }
      if (k === 'ArrowDown') N.enfocar(i < 0 ? 0 : (i + 1) % n, true);
      else if (k === 'ArrowUp') N.enfocar(i < 0 ? n - 1 : (i + n - 1) % n, true);
      else if (k === 'Home' || k === 'PageUp') N.enfocar(0, true);
      else if (k === 'End' || k === 'PageDown') N.enfocar(n - 1, true);
      else if (k === 'ArrowRight') { if (fila && fila.it.sub && !fila.it.desactivado) abrirSub(N, fila, true); }
      else if (k === 'ArrowLeft') { if (N.padre) alPadre(N); }
      else if (k === 'Enter' || k === ' ') { if (fila) activar(N, fila, true); }
      else if (k === 'Escape') {
        const D = masHondo(n0);
        if (anf.esc) { if (D === n0) cerrarTodo(); else alPadre(D); }
        else {   // en el panel, Esc lo gestiona él (quita la capa de arriba); aquí solo se apunta
          if (D === n0) cerrado();
          else { const P = D.padre, fp = P.abierto.fila; fp.f.setAttribute('aria-expanded', 'false'); P.abierto = null; elegir(P, fp, true); }
          return;
        }
      } else if (k === 'Tab') cerrarTodo();
      else if (k.length === 1 && !e.ctrlKey && !e.altKey && !e.metaKey) {
        const x = N.filas.find(y => y.tecla === k.toLowerCase() && !y.it.desactivado);
        if (!x) return;
        elegir(N, x, true); activar(N, x, true);
      } else return;
      e.preventDefault(); e.stopPropagation();
    }
    return {
      cerrar: cerrarTodo,
      abrirSub(i) { const fila = n0.filas[i]; elegir(n0, fila, false); abrirSub(n0, fila, false); }
    };
  }

  // Terminales: Claude Code de cada cuenta de Claude y agy de la de Antigravity.
  function terminales(ctl) {
    // Rótulo con el glifo de terminal; cada entrada conserva el de su app (Claude o agy), que es lo que las distingue.
    const usadas = new Set(), out = [{ rotulo: 'En Terminal', glifo: 'terminal' }];
    const marcar = (texto, desde) => {
      let i = /\d$/.test(texto) && !usadas.has(texto.slice(-1)) ? texto.length - 1 : -1;
      for (let j = desde; i < 0 && j < texto.length; j++) { const ch = texto[j].toLowerCase(); if (/[a-z0-9ñ]/.test(ch) && !usadas.has(ch)) i = j; }
      if (i < 0) return texto;
      usadas.add(texto[i].toLowerCase());
      return texto.slice(0, i) + '&' + texto.slice(i);
    };
    ctl.datos.filter(c => c.app === 'claude').forEach(c => {
      const pre = 'Claude Code · ';
      out.push({ texto: marcar(pre + corto(c), pre.length), glifo: 'claude', accion: () => ctl.avisar('Se abriría Claude Code de ' + corto(c) + ' en Terminal') });
    });
    const ag = ctl.datos.filter(c => c.app === 'antigravity');
    if (ag.length && out.length > 1) out.push('-');
    ag.forEach(c => out.push({ texto: marcar('agy · ' + c.nombre, 0), glifo: 'antigravity', accion: () => ctl.avisar('Se abriría agy de ' + c.nombre + ' en Terminal') }));
    return out;
  }

  // Menú del icono (clic derecho): una ventana aparte, encima de la barra y junto al puntero.
  function menuBandeja(ctl, ev) {
    const desk = ctl.desk, z = zoomDe(desk), b = desk.getBoundingClientRect();
    const anf = { raiz: () => desk, capa: capaEscritorio(desk), esc: true, escala: ctl.escala };
    const ancla = ev.ancla || { x: (ev.clientX - b.left) / z, y: (ev.clientY - b.top) / z, w: 0, h: 0 };
    return menu(anf, [
      { texto: '&Abrir panel', atajo: ctl.general.atajo, defecto: true, accion: () => ctl.verPanel(true) },
      '-',
      { texto: 'A&justes', accion: t => { ctl.verPanel(true); mostrarAjustes(ctl, {}, t); } },
      { texto: '&Más', sub: () => terminales(ctl) },
      '-',
      { texto: '&Salir', accion: () => avisoEscritorio(desk, 'Se cerraría Atalaia; las apps siguen abiertas.') }
    ], { etiqueta: 'Atalaia', ancla, modo: 'punto', abajo: BARRA, margen: Motor.datos.tokens.sizes['panel-margen'], teclado: !!ev.teclado });
  }
  // Menú del engranaje: bajo el engranaje (su sitio sale de los tokens de la cabecera). «abridor» es el
  // engranaje (lo da el panel en alAjustes), que lleva aria-expanded mientras el menú está abierto.
  function menuEngranaje(ctl, teclado, abridor) {
    const S = Motor.datos.tokens.sizes, p = ctl.panel, W = p.getBoundingClientRect().width / zoomDe(p), b = S['boton-icono'];
    const ancla = { x: W - S['cabecera-relleno-derecha'] - b, y: (S['cabecera-alto'] - b) / 2, w: b, h: b };
    return menu(ctl.anfitrion, [
      { texto: 'A&justes', accion: t => { if (!ctl.enVista('ajustes')) mostrarAjustes(ctl, {}, t); } },
      { texto: '&Más', sub: () => terminales(ctl) },
      '-',
      { texto: '&Salir', accion: () => ctl.avisar('Se cerraría Atalaia; las apps siguen abiertas.') }
    ], { etiqueta: 'Menú de Atalaia', ancla, modo: 'debajo', teclado, abridor });
  }
  // Menú «⋯» de una tarjeta.
  function itemsCuenta(ctl, c, ancla) {
    const ag = c.app === 'antigravity', abierta = c.estadoApp !== 'cerrada', se = c.abrir.replace(/^Abrir/, 'Se abriría');
    const av = t => { if (ctl) ctl.avisar(t); };
    const items = [{ texto: ag ? '&Abrir Antigravity' : '&Abrir', defecto: true, accion: () => av(se) }];
    if (c.gemini) items.push({ texto: 'Abrir &Gemini', accion: () => av('Se abriría Gemini') });
    if (!ag) items.push({ texto: 'Abrir en &segundo plano', desactivado: abierta, pista: abierta ? (c.estadoApp === 'segundo' ? 'ya lo está' : 'ya abierta') : null, accion: () => av(se + ' en segundo plano') });
    items.push({ texto: '&Cerrar del todo', desactivado: !abierta, pista: abierta ? null : 'ya cerrada', accion: t => cerrarDelTodo(ctl, c, ancla, t) });
    items.push('-');
    // La sesión de uso propia es solo de Claude y solo sale cuando falta (iniciada, se gestiona en Ajustes de la cuenta).
    if (!ag && !c.ajustes.login) items.push({ texto: '&Iniciar sesión de uso…', pista: 'falta', pistaAviso: true,
      accion: t => login(ctl, c, ancla, t, ok => { if (ok) ctl.reconstruir(); }) });
    items.push({ texto: 'A&justes de la cuenta', accion: t => mostrarAjustes(ctl, { abierta: c.id }, t) });
    return items;
  }
  function menuCuenta(ctl, c, boton, teclado) {
    const ancla = rectEn(boton, ctl.panel);
    return menu(ctl.anfitrion, itemsCuenta(ctl, c, ancla), { etiqueta: 'Acciones de ' + c.nombre, ancla, modo: 'debajo', teclado, abridor: boton });
  }

  /* ───────────── cajas flotantes: confirmación e inicio de sesión ───────────── */
  function atrapar(caja, e) {
    const f = [...caja.querySelectorAll(ENFOCABLE)].filter(x => x.offsetParent !== null);
    if (!f.length) return;
    const i = f.indexOf(document.activeElement);
    f[e.shiftKey ? (i <= 0 ? f.length - 1 : i - 1) : (i + 1) % f.length].focus();
    e.preventDefault();
  }
  // op: {ancla, rol, construir(caja, api) → nodo con el foco inicial}. api: {cerrar, vivo, recolocar}.
  function flotante(anf, op) {
    const raiz = anf.raiz(), velo = el('div', 'pantalla-velo'), caja = el('div', 'pantalla-flotante pantalla-flota');
    caja.setAttribute('role', op.rol || 'dialog'); caja.setAttribute('aria-modal', 'true');
    velo.appendChild(caja);
    const quitar = anf.capa(velo);
    let abierto = true;
    const api = {
      caja,
      vivo: () => abierto && caja.isConnected,
      cerrar() { if (!abierto) return; abierto = false; quitar(); },
      recolocar() { colocar(caja, raiz, op.ancla, 'debajo', { hueco: Motor.datos.tokens.sizes['espaciado-2'] }); }
    };
    velo.addEventListener('pointerdown', e => { if (e.target === velo) { e.preventDefault(); api.cerrar(); } });
    caja.addEventListener('keydown', e => {
      if (e.key === 'Tab') atrapar(caja, e);
      else if (e.key === 'Escape' && anf.esc) { api.cerrar(); e.preventDefault(); e.stopPropagation(); }
    });
    const foco = op.construir(caja, api);
    api.recolocar();
    if (foco) foco.focus({ preventScroll: true });
    return api;
  }
  function filaSesion(escala, c, s) {
    const E = SESION[s.estado](s, c);
    const li = el('li', 'pantalla-ses ' + E.clase, '<span class="pantalla-ses-g">' + glifo(escala, E.glifo) + '</span><span class="pantalla-ses-t"></span><span class="pantalla-ses-e"></span>');
    li.querySelector('.pantalla-ses-t').textContent = s.titulo; li.querySelector('.pantalla-ses-e').textContent = E.dice;
    return li;
  }
  // «Cerrar del todo»: con sesiones trabajando o esperándote, confirmación dentro del panel.
  function cerrarDelTodo(ctl, c, ancla) {
    const medias = c.sesiones.filter(s => s.estado === 'trabajando' || s.estado === 'espera');
    const hecho = () => ctl.avisar(c.abrir.replace(/^Abrir/, 'Se cerraría del todo'));
    if (!medias.length) { hecho(); return null; }
    return flotante(ctl.anfitrion, { ancla, rol: 'alertdialog', construir(caja, api) {
      const id = uid('conf');
      caja.setAttribute('aria-labelledby', id + 't'); caja.setAttribute('aria-describedby', id + 'd');
      const t = el('div', 'pantalla-titulo', glifoEn(ctl.escala, 'atencion') + '<span></span>'); t.id = id + 't';
      t.lastChild.textContent = '¿Cerrar ' + c.nombre + ' del todo?';
      const d = el('div', 'pantalla-desc'); d.id = id + 'd';
      d.appendChild(el('p', null, medias.length === 1 ? 'Se interrumpirá esta sesión:' : 'Se interrumpirán estas ' + medias.length + ' sesiones:'));
      const ul = el('ul', 'pantalla-sesiones');
      medias.forEach(s => ul.appendChild(filaSesion(ctl.escala, c, s)));
      d.appendChild(ul);
      const bot = el('div', 'pantalla-botones'), si = boton('pantalla-boton pantalla-peligro', 'Cerrar del todo'), no = boton('bprim', 'Cancelar');
      si.onclick = () => { api.cerrar(); hecho(); };
      no.onclick = () => api.cerrar();
      bot.append(si, no);
      caja.append(t, d, bot);
      return no;   // el foco empieza en lo seguro
    } });
  }
  // Inicio de sesión de uso: navegador y comprobación de que la cuenta es la del perfil.
  // demo: 'espera' u 'otra' para las escenas fijas (sin temporizador).
  function login(ctl, c, ancla, teclado, alAcabar, demo) {
    // Solo cuentas de Claude: Google AI Pro usa la sesión de agy.
    return flotante(ctl.anfitrion, { ancla, rol: 'dialog', construir(caja, api) {
      const id = uid('login');
      caja.setAttribute('aria-labelledby', id);
      let estado = demo || 'inicio';
      const navegador = () => {
        estado = 'espera'; pintar(true);
        setTimeout(() => {
          if (!api.vivo()) return;
          api.cerrar(); conLogin(c);
          ctl.avisar('Sesión iniciada: ya se ve el uso de ' + corto(c));
          if (alAcabar) alAcabar(true);
        }, 2000);
      };
      function pintar(enfocar) {
        caja.textContent = '';
        const t = el('div', 'pantalla-titulo', '<span></span>'); t.id = id; t.firstChild.textContent = 'Iniciar sesión de uso';
        const sub = el('div', 'pantalla-cuenta-linea', glifoEn(ctl.escala, c.app) + '<span></span>'); sub.lastChild.textContent = c.nombre;
        caja.append(t, sub);
        const bot = el('div', 'pantalla-botones'), cancelar = boton('pantalla-boton', 'Cancelar');
        cancelar.onclick = () => api.cerrar();
        let foco = cancelar;
        if (estado === 'espera') {
          const f = el('div', 'pantalla-esperando'); f.setAttribute('role', 'status');
          const m = Motor.lienzoPose('mini.parpadeo', { escala: ctl.escala }); m.setAttribute('aria-hidden', 'true');
          f.append(m, el('span', null, 'Esperando al navegador…'));
          caja.appendChild(f); bot.append(cancelar);
        } else {
          if (estado === 'otra') {
            const a = el('p', 'pantalla-nota pantalla-alerta', glifoEn(ctl.escala, 'atencion') + '<span></span>'); a.setAttribute('role', 'alert');
            a.lastChild.textContent = 'Has entrado con otra cuenta: tiene que ser la de este perfil de Claude.';
            caja.appendChild(a);
          } else {
            caja.appendChild(el('p', null, 'Se abrirá el navegador. Entra con la cuenta de este perfil de Claude: solo se usa para leer el uso.'));
          }
          foco = boton('bprim', estado === 'otra' ? 'Reintentar' : 'Abrir el navegador');
          foco.onclick = navegador;
          bot.append(foco, cancelar);
        }
        caja.appendChild(bot);
        if (enfocar) { api.recolocar(); foco.focus(); }
        return foco;
      }
      return pintar(false);
    } });
  }

  // Google AI Pro sin sesión en agy: lo dice y su salida es abrir Antigravity (no hay inicio de sesión propio).
  function agySinSesion(ctl, clave) {
    const s = el('span', 'pantalla-uso'); s.appendChild(el('span', 'pantalla-falta', 'agy no tiene sesión'));
    const x = boton('pantalla-enlace', 'Abrir Antigravity', clave); x.onclick = () => ctl.avisar('Se abriría Antigravity para que inicies sesión');
    s.appendChild(x);
    return s;
  }
  // «Añadir cuenta de Claude»: crea un perfil nuevo (ClaudeProfiles\<nombre>) y lo abre para iniciar sesión.
  function anadirCuenta(ctl, ancla) {
    return flotante(ctl.anfitrion, { ancla, rol: 'dialog', construir(caja, api) {
      const id = uid('nueva');
      caja.setAttribute('aria-labelledby', id);
      const t = el('div', 'pantalla-titulo', '<span>Añadir una cuenta de Claude</span>'); t.id = id;
      caja.appendChild(t);
      const inp = el('input', 'pantalla-campo'); inp.type = 'text'; inp.maxLength = 32; inp.spellcheck = false; inp.autocomplete = 'off'; inp.placeholder = 'Trabajo 3';
      fila(caja, 'nueva-nombre', 'Nombre', inp);
      nota(caja, 'Se crea un perfil nuevo de Claude y se abre para que inicies sesión. Después, inicia también su sesión de uso.');
      const bot = el('div', 'pantalla-botones'), si = boton('bprim', 'Crear y abrir Claude'), no = boton('pantalla-boton', 'Cancelar');
      si.onclick = () => {
        const nombre = inp.value.trim() || inp.placeholder;
        api.cerrar();
        const usadas = new Set(ctl.datos.map(x => x.sala)), sala = ['estudio', 'despacho', 'dormitorio'].find(s => !usadas.has(s)) || 'estudio';
        const nid = 'nueva-' + (++contador);
        ctl.datos.push(conAjustes({ id: nid, nombre: 'Claude · ' + nombre, plan: 'Claude', app: 'claude', sala, abrir: 'Abrir Claude Desktop con el perfil ' + nombre,
          estadoApp: 'cerrada', sesiones: [], uso: [] }, { login: false }));
        ctl.reconstruir(ajustes(ctl, { abierta: nid, enfocar: true }));
        ctl.avisar('Se crearía el perfil «' + nombre + '» y se abriría Claude para que inicies sesión');
      };
      no.onclick = () => api.cerrar();
      inp.addEventListener('keydown', e => { if (e.key === 'Enter') { si.click(); e.preventDefault(); } });
      bot.append(si, no); caja.appendChild(bot);
      return inp;
    } });
  }

  /* ───────────── controles de Ajustes y primera ejecución ───────────── */
  function interruptor(activo, alCambiar, clave) {
    const b = boton('pantalla-interruptor', '', clave);
    b.setAttribute('role', 'switch'); b.setAttribute('aria-checked', String(!!activo));
    b.onclick = () => { const v = b.getAttribute('aria-checked') !== 'true'; b.setAttribute('aria-checked', String(v)); alCambiar(v); };
    return b;
  }
  // Grupo de opciones (radio): ←/→ (o ↑/↓) cambia y elige.
  function radios(grupo) {
    grupo.setAttribute('role', 'radiogroup');
    grupo.addEventListener('keydown', e => {
      const d = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key];
      if (!d || e.altKey || e.ctrlKey || e.metaKey) return;
      const rs = [...grupo.querySelectorAll('[role="radio"]')], i = rs.indexOf(document.activeElement);
      if (i < 0) return;
      rs[(i + d + rs.length) % rs.length].click();
      e.preventDefault(); e.stopPropagation();
    });
    return grupo;
  }
  function segmentos(valores, actual, alCambiar, clave) {
    const g = el('div', 'pantalla-segmentos');
    valores.forEach(([v, texto]) => {
      const b = boton('pantalla-segmento', null, clave + '-' + v); b.textContent = texto;
      b.setAttribute('role', 'radio'); b.setAttribute('aria-checked', String(v === actual)); b.tabIndex = v === actual ? 0 : -1;
      b.onclick = () => { if (v !== actual) alCambiar(v); };
      g.appendChild(b);
    });
    return radios(g);
  }
  // Miniatura de una habitación: P/2 píxeles físicos por píxel de arte (redondeado hacia arriba, mínimo 1).
  function miniatura(escala, id) {
    const pT = Math.max(1, Math.round(Motor.P(escala) / 2)), [w, h] = Motor.datos.rooms[id].size;
    const cv = Motor.lienzoSala(id, { room: 'activa', slots: [{ state: 'libre', desde: 0 }] }, { escala: pT / 2 });
    cv.style.width = Motor.css(w * pT, escala) + 'px'; cv.style.height = Motor.css(h * pT, escala) + 'px';
    cv.setAttribute('aria-hidden', 'true');
    return cv;
  }
  function nota(padre, texto, aviso, escala) {
    const p = el('p', 'pantalla-nota' + (aviso ? ' pantalla-alerta' : ''), (aviso ? glifoEn(escala, 'atencion') : '') + '<span></span>');
    p.lastChild.textContent = texto; p.id = uid('nota');
    padre.appendChild(p);
    return p;
  }
  // Una fila: texto a la izquierda y control a la derecha (con su nombre accesible).
  function fila(padre, clave, texto, control, desc) {
    const f = el('div', 'pantalla-fila'); f.dataset.fila = clave;
    const input = control.tagName === 'INPUT', lab = el(input ? 'label' : 'span', 'pantalla-lab'); lab.textContent = texto; lab.id = uid('l');
    if (input) { control.id = uid('in'); lab.htmlFor = control.id; }
    else control.setAttribute('aria-labelledby', lab.id);
    if (desc) control.setAttribute('aria-describedby', desc);
    f.append(lab, control); padre.appendChild(f);
    return f;
  }
  // ↑/↓ entre filas ([data-fila]), ←/→ dentro de la fila, Inicio y Fin (como en el panel).
  function navegar(raiz, e) {
    if (e.altKey || e.ctrlKey || e.metaKey || e.defaultPrevented) return;
    const k = e.key, t = e.target;
    if (['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Home', 'End'].indexOf(k) < 0) return;
    if (t.closest('[role="radiogroup"]') || (t.tagName === 'INPUT' && k !== 'ArrowUp' && k !== 'ArrowDown')) return;
    const grupos = [], donde = new Map();
    raiz.querySelectorAll(ENFOCABLE).forEach(n => {
      if (n.offsetParent === null) return;
      const f = n.closest('[data-fila]') || n;
      if (!donde.has(f)) { donde.set(f, grupos.length); grupos.push([]); }
      grupos[donde.get(f)].push(n);
    });
    const gi = grupos.findIndex(x => x.indexOf(t) >= 0);
    if (gi < 0) return;
    const G = grupos[gi], ci = G.indexOf(t);
    let d = null;
    if (k === 'ArrowLeft' || k === 'ArrowRight') { if (G.length > 1) d = G[(ci + (k === 'ArrowRight' ? 1 : G.length - 1)) % G.length]; }
    else if (k === 'Home') d = grupos[0][0];
    else if (k === 'End') d = grupos[grupos.length - 1][0];
    else { const gj = gi + (k === 'ArrowDown' ? 1 : -1); if (gj >= 0 && gj < grupos.length) d = grupos[gj][Math.min(ci, grupos[gj].length - 1)]; }
    if (d) { d.focus(); e.preventDefault(); }
  }

  /* ───────────── Ajustes: una vista del panel ───────────── */
  function mostrarAjustes(ctl, est) { ctl.panel.mostrar(ajustes(ctl, Object.assign({ enfocar: true }, est))); }
  // est: {abierta (id de la cuenta desplegada), scroll, foco (data-clave), enfocar, grabando}
  function ajustes(ctl, est) {
    est = Object.assign({ abierta: null, scroll: 0, foco: null, enfocar: false, grabando: false }, est);
    return (host, volver) => {
      ctl.vista = { tipo: 'ajustes', host };
      const esc = ctl.escala, g = id => glifo(esc, id), G = ctl.general;
      const raiz = el('div', 'pantalla-ajustes');
      raiz.addEventListener('keydown', e => {
        if (est.grabando) { grabar(e); return; }
        navegar(raiz, e);
      });
      host.appendChild(raiz);
      const claveActiva = () => { const f = document.activeElement; return f && raiz.contains(f) ? f.dataset.clave : null; };
      // Cambia algo que se ve en las tarjetas: panel nuevo con esta vista abierta, en el mismo sitio.
      const rehacer = clave => ctl.reconstruir(ajustes(ctl, { abierta: est.abierta, scroll: host.scrollTop, foco: clave || claveActiva(), enfocar: true, grabando: est.grabando }));
      function pintar(clave) {
        const top = host.scrollTop;
        raiz.textContent = ''; construir();
        host.scrollTop = top;
        const f = clave && raiz.querySelector('[data-clave="' + clave + '"]');
        if (f) f.focus({ preventScroll: true });
      }
      function seccion(titulo) {
        const s = el('section', 'pantalla-seccion'), h = el('h5', null, titulo); h.id = uid('s');
        s.setAttribute('aria-labelledby', h.id); s.appendChild(h); raiz.appendChild(s);
        return s;
      }
      function construir() {
        const cab = el('div', 'pantalla-vista-cab'); cab.dataset.fila = 'cab';
        const atras = boton('ibtn pantalla-atras', '<span class="pantalla-espejo">' + g('flecha') + '</span>', 'volver');
        atras.title = 'Volver'; atras.setAttribute('aria-label', 'Volver a las cuentas'); atras.onclick = () => volver();
        const h = el('h4', 'pantalla-vista-titulo', 'Ajustes'); h.id = uid('t');
        cab.append(atras, h); raiz.appendChild(cab);
        raiz.setAttribute('role', 'region'); raiz.setAttribute('aria-labelledby', h.id);
        const ul = el('ul', 'pantalla-cuentas'), sc = seccion('Cuentas');
        sc.appendChild(ul);
        ctl.datos.forEach((c, i) => ul.appendChild(cuenta(c, i)));
        const nueva = el('div', 'pantalla-fila pantalla-anadir'); nueva.dataset.fila = 'anadir';
        const an = boton('pantalla-enlace', 'Añadir cuenta de Claude…', 'anadir');
        an.onclick = () => anadirCuenta(ctl, rectEn(an, ctl.panel));
        nueva.appendChild(an); sc.appendChild(nueva);
        general(tarjeta(seccion('General')));
        version();
      }
      // Lo general va en una tarjeta como las de las cuentas, sin cabecera.
      function tarjeta(padre) {
        const t = el('div', 'pantalla-cuenta pantalla-abierta'), m = el('div', 'pantalla-marco'), b = el('div', 'pantalla-cuenta-cuerpo pantalla-solo');
        t.append(el('span', 'pantalla-repisa'), m); m.appendChild(b); padre.appendChild(t);
        return b;
      }
      function mover(c, d, clave) {
        const i = ctl.datos.indexOf(c), j = i + d;
        if (j < 0 || j >= ctl.datos.length) return;
        ctl.datos.splice(i, 1); ctl.datos.splice(j, 0, c);
        rehacer(clave);
      }
      function cuenta(c, i) {
        const a = c.ajustes, abierta = est.abierta === c.id, cuerpoId = uid('c');
        const li = el('li', 'pantalla-cuenta' + (abierta ? ' pantalla-abierta' : '') + (a.oculta ? ' pantalla-oculta' : '')), marco = el('div', 'pantalla-marco');
        li.append(el('span', 'pantalla-repisa'), marco);
        const cab = boton('pantalla-cuenta-cab', '<span class="pantalla-app">' + g(c.app) + '</span><span class="pantalla-nombre"></span>' +
          (a.oculta ? '<span class="pantalla-marca">oculta</span>' : '') + '<span class="pantalla-sala"></span><span class="pantalla-chevron">' + g('chevron') + '</span>', 'cuenta-' + c.id);
        cab.dataset.fila = 'c-' + c.id;
        cab.querySelector('.pantalla-nombre').textContent = c.nombre;
        cab.querySelector('.pantalla-sala').textContent = sala(c.sala);
        cab.setAttribute('aria-expanded', String(abierta)); cab.setAttribute('aria-controls', cuerpoId);
        cab.setAttribute('aria-label', c.nombre + ', ' + sala(c.sala) + (a.oculta ? ', oculta en el panel' : ''));
        cab.setAttribute('aria-keyshortcuts', 'Alt+ArrowUp Alt+ArrowDown');
        cab.onclick = () => {
          est.abierta = abierta ? null : c.id; pintar('cuenta-' + c.id);
          const n = raiz.querySelector('[data-clave="cuenta-' + c.id + '"]');
          if (n && !abierta) asomar(host, n.closest('li'));
        };
        cab.addEventListener('keydown', e => {
          if (!e.altKey || (e.key !== 'ArrowUp' && e.key !== 'ArrowDown')) return;
          e.preventDefault(); e.stopPropagation(); mover(c, e.key === 'ArrowUp' ? -1 : 1, 'cuenta-' + c.id);
        });
        marco.appendChild(cab);
        if (abierta) marco.appendChild(detalle(c, i, cuerpoId));
        return li;
      }
      function detalle(c, i, id) {
        const a = c.ajustes, k = s => s + '-' + c.id, b = el('div', 'pantalla-cuenta-cuerpo');
        b.id = id; b.setAttribute('role', 'group'); b.setAttribute('aria-label', 'Ajustes de ' + c.nombre);
        // Nombre: se aplica al salir del campo o con Intro; Esc lo deja como estaba.
        const inp = el('input', 'pantalla-campo'); inp.type = 'text'; inp.value = c.nombre; inp.maxLength = 32; inp.spellcheck = false; inp.autocomplete = 'off';
        inp.dataset.clave = k('nombre');
        inp.addEventListener('change', () => { const v = inp.value.trim(); if (!v) { inp.value = c.nombre; return; } if (v !== c.nombre) { c.nombre = v; rehacer(k('nombre')); } });
        inp.addEventListener('keydown', e => {
          if (e.key === 'Enter') { inp.dispatchEvent(new Event('change')); e.preventDefault(); }
          else if (e.key === 'Escape' && inp.value !== c.nombre) { inp.value = c.nombre; e.preventDefault(); e.stopPropagation(); }
        });
        fila(b, k('f-nombre'), 'Nombre', inp);
        // Habitación: solo las de su ocupante.
        const R = Motor.datos.rooms, ids = Object.keys(R).filter(x => R[x].occupant === OCUPANTE[c.app])
          .sort((x, y) => ORDEN_SALAS.indexOf(x) - ORDEN_SALAS.indexOf(y));
        if (ids.length < 2) {
          const s = el('span', 'pantalla-sola'); s.textContent = sala(c.sala) + ' · la única de ' + (c.app === 'antigravity' ? 'Antigravity' : 'Claude');
          fila(b, k('f-sala'), 'Habitación', s);
        } else {
          const grupo = el('div', 'pantalla-salas');
          ids.forEach(x => {
            const sel = x === c.sala, r = boton('pantalla-salita', null, k('sala-' + x));
            r.setAttribute('role', 'radio'); r.setAttribute('aria-checked', String(sel)); r.tabIndex = sel ? 0 : -1;
            const m = el('span', 'pantalla-miniatura'); m.appendChild(miniatura(esc, x));
            const t = el('span', 'pantalla-salita-nombre', (sel ? g('terminado') : '') + '<span></span>'); t.lastChild.textContent = sala(x);
            r.append(m, t);
            r.onclick = () => { if (c.sala !== x) { c.sala = x; rehacer(k('sala-' + x)); } };
            grupo.appendChild(r);
          });
          fila(b, k('f-sala'), 'Habitación', radios(grupo)).classList.add('pantalla-alta');
        }
        fila(b, k('f-panel'), 'Mostrar en el panel', interruptor(!a.oculta, v => { a.oculta = !v; rehacer(k('panel')); }, k('panel')));
        const ord = el('div', 'pantalla-orden'), pos = el('span', 'pantalla-posicion'); ord.setAttribute('role', 'group');
        pos.textContent = (i + 1) + ' de ' + ctl.datos.length;
        const sube = boton('tbtn', '<span class="pantalla-volteo">' + g('chevron') + '</span>', k('subir')), baja = boton('tbtn', g('chevron'), k('bajar'));
        sube.title = 'Subir'; sube.setAttribute('aria-label', 'Subir ' + c.nombre); sube.onclick = () => mover(c, -1, i === 1 ? k('bajar') : k('subir'));
        baja.title = 'Bajar'; baja.setAttribute('aria-label', 'Bajar ' + c.nombre); baja.onclick = () => mover(c, 1, i === ctl.datos.length - 2 ? k('subir') : k('bajar'));
        sube.disabled = i === 0; baja.disabled = i === ctl.datos.length - 1;
        ord.append(pos, sube, baja);
        fila(b, k('f-orden'), 'Orden', ord);
        if (c.app === 'claude') {
          const pend = a.segundo !== a.segundoGuardado && c.estadoApp !== 'cerrada', n = pend ? uid('nota') : null;
          fila(b, k('f-segundo'), 'Seguir en segundo plano al cerrar', interruptor(a.segundo, v => { a.segundo = v; pintar(k('segundo')); }, k('segundo')), n);
          if (pend) nota(b, 'Se guarda cuando cierres ' + c.nombre + '.').id = n;
        }
        fila(b, k('f-windows'), c.app === 'claude' ? 'Abrir con Windows, en segundo plano' : 'Abrir con Windows',
          interruptor(a.conWindows, v => { a.conWindows = v; }, k('windows')));
        let uso = el('div', 'pantalla-uso');
        if (c.app === 'antigravity') {
          if (a.login) uso.appendChild(el('span', 'pantalla-hecho', g('terminado') + '<span>Con la sesión de agy</span>'));
          else uso = agySinSesion(ctl, k('agy'));
        } else if (a.login) {
          uso.appendChild(el('span', 'pantalla-hecho', g('terminado') + '<span>Iniciada</span>'));
          const x = boton('pantalla-enlace', 'Cerrar sesión', k('salir'));
          x.onclick = () => { sinLogin(c); rehacer(k('entrar')); };
          uso.appendChild(x);
        } else {
          uso.appendChild(el('span', 'pantalla-falta', 'Sin iniciar'));
          const x = boton('bprim', 'Iniciar sesión', k('entrar'));
          x.onclick = () => login(ctl, c, rectEn(x, ctl.panel), conTeclado(x), ok => { if (ok) rehacer(k('salir')); });
          uso.appendChild(x);
        }
        uso.setAttribute('role', 'group');
        fila(b, k('f-uso'), 'Sesión de uso', uso);
        return b;
      }
      function general(s) {
        fila(s, 'g-anim', 'Animaciones', segmentos([['siempre', 'Siempre'], ['windows', 'Como Windows'], ['nunca', 'Nunca']], G.animaciones,
          v => { G.animaciones = v; pintar('anim-' + v); }, 'anim'));
        if (G.animaciones === 'windows') nota(s, G.windowsAnima ? 'Windows tiene las animaciones activadas: se moverán.' : 'En este PC, Windows tiene las animaciones desactivadas: no se moverá nada.');
        else if (G.animaciones === 'nunca') nota(s, 'Sin movimiento, el estado se entiende igual.');
        fila(s, 'g-arranque', 'Arrancar con Windows', interruptor(G.arranque, v => { G.arranque = v; }, 'arranque'));
        const caja = el('div', 'pantalla-atajo-caja');
        if (est.grabando) {
          caja.appendChild(el('span', 'pantalla-grabando', 'Pulsa la combinación nueva…'));
          const x = boton('pantalla-enlace', 'Cancelar', 'atajo-cancelar'); x.onclick = () => { est.grabando = false; pintar('atajo'); };
          caja.appendChild(x);
        } else {
          G.atajo.split('+').forEach(t => { const kb = el('kbd', 'pantalla-tecla'); kb.textContent = t; caja.appendChild(kb); });
          const x = boton('pantalla-enlace', 'Cambiar', 'atajo'); x.onclick = () => { est.grabando = true; pintar('atajo-cancelar'); };
          caja.appendChild(x);
        }
        caja.setAttribute('role', 'group');
        const n = G.atajoOcupado && !est.grabando ? uid('nota') : null;
        fila(s, 'g-atajo', 'Atajo del panel', caja, n);
        if (n) nota(s, 'Otra app ya usa ' + G.atajo + '. Ciérrala o elige otro.', true, esc).id = n;
        const d = uid('nota');
        fila(s, 'g-iconos', 'Ocultar sus iconos en la bandeja', interruptor(G.iconos, v => { G.iconos = v; }, 'iconos'), d);
        nota(s, 'Claude, Antigravity y Gemini pasan a la flecha ^, junto al reloj.').id = d;
        // «Terminado» en el icono: encendido por defecto; apagado, el icono pasa de «trabajando» a reposo.
        const dt = uid('nota');
        fila(s, 'g-terminado', 'Marcar en el icono lo que termine', interruptor(G.terminado, v => { G.terminado = v; if (ctl.desk && ctl.desk.pintarIcono) ctl.desk.pintarIcono({ terminado: v }); }, 'terminado'), dt);
        nota(s, 'Cuando una sesión acaba, el icono lo marca hasta que abres el panel.').id = dt;
      }
      // Atajo nuevo: al menos un modificador y una tecla; Esc cancela (sin cerrar la vista).
      function grabar(e) {
        if (e.key === 'Tab') return;
        e.preventDefault(); e.stopPropagation();
        if (e.key === 'Escape') { est.grabando = false; pintar('atajo'); return; }
        if (['Control', 'Alt', 'Shift', 'Meta', 'OS'].indexOf(e.key) >= 0) return;
        const mods = [e.metaKey && 'Win', e.ctrlKey && 'Ctrl', e.altKey && 'Alt', e.shiftKey && 'Mayús'].filter(Boolean);
        if (!mods.length) return;
        G.atajo = mods.concat(e.key.length === 1 ? e.key.toUpperCase() : e.key).join('+');
        G.atajoOcupado = G.atajo === 'Win+Mayús+S';   // en la página, el de Recortes; la app lo sabe al registrarlo
        est.grabando = false; pintar('atajo');
      }
      function version() {
        const v = el('div', 'pantalla-version'); v.dataset.fila = 'version';
        const t = el('span', 'pantalla-version-texto'); v.appendChild(t);
        const base = 'Atalaia ' + G.version;
        if (G.actualizacion === 'buscando') t.textContent = base + ' · buscando…';
        else if (G.actualizacion === 'nueva') {
          t.textContent = base + ' · hay una nueva, la ' + G.nueva;
          const x = boton('bprim', 'Actualizar', 'actualizar'); x.onclick = () => ctl.avisar('Se instalaría la ' + G.nueva + ' y Atalaia se reiniciaría');
          v.appendChild(x);
        } else if (G.actualizacion === 'singh') t.textContent = base;
        else {
          t.textContent = base + ' · al día';
          const x = boton('pantalla-enlace', 'Buscar', 'buscar');
          x.onclick = () => {
            G.actualizacion = 'buscando'; pintar('volver');
            setTimeout(() => { G.actualizacion = 'aldia'; if (raiz.isConnected) pintar('buscar'); }, 1200);
          };
          v.appendChild(x);
        }
        raiz.appendChild(v);
        if (G.actualizacion === 'singh') nota(raiz, 'Para buscar versiones nuevas hace falta gh con la sesión iniciada.');
        const pp = boton('pantalla-enlace', 'Ver los primeros pasos', 'primeros');
        pp.onclick = () => ctl.panel.mostrar(primera(ctl, { enfocar: true }));
        const f = el('div', 'pantalla-fila'); f.dataset.fila = 'primeros'; f.appendChild(pp); raiz.appendChild(f);
      }
      construir();
      if (est.scroll) host.scrollTop = est.scroll;
      let f = est.foco && raiz.querySelector('[data-clave="' + est.foco + '"]');
      if (!f && est.abierta) {
        f = raiz.querySelector('[data-clave="cuenta-' + est.abierta + '"]');
        if (f && !est.scroll) asomar(host, f.closest('li'));
      }
      if (est.enfocar) (f || raiz.querySelector('[data-clave="volver"]')).focus({ preventScroll: true });
    };
  }

  /* ───────────── primera ejecución: pasos cortos dentro del panel ───────────── */
  function primera(ctl, est) {
    est = Object.assign({ paso: 0, foco: null, enfocar: false }, est);
    return (host, volver) => {
      ctl.vista = { tipo: 'primera', host };
      const esc = ctl.escala, g = id => glifo(esc, id), G = ctl.general;
      const raiz = el('div', 'pantalla-primera');
      raiz.addEventListener('keydown', e => navegar(raiz, e));
      host.appendChild(raiz);
      const rehacer = clave => ctl.reconstruir(primera(ctl, { paso: est.paso, foco: clave, enfocar: true }));
      const PASOS = [icono, logins, segundo, iconos];
      // Barra de tareas de muestra: flecha de ocultos, iconos de las apps, el de Atalaia y la hora.
      function barra(apps, resaltar) {
        const b = el('div', 'pantalla-barra'); b.setAttribute('aria-hidden', 'true');
        b.appendChild(el('span', 'pantalla-barra-mas', '<span class="pantalla-volteo">' + g('chevron') + '</span>'));
        apps.forEach(id => b.appendChild(el('span', 'pantalla-barra-app', g(id))));
        const ic = el('span', 'pantalla-barra-icono' + (resaltar ? ' pantalla-resalta' : ''));
        ic.appendChild(Motor.lienzoIcono(Panel.tamanoIcono(esc), Pagina.tema() === 'dark' ? 'oscuro' : 'claro', 'reposo', { escala: esc }));
        b.append(ic, el('span', 'pantalla-barra-hora', '12:41'));
        return b;
      }
      function texto(padre, t, clase) { const p = el('p', clase || null); p.textContent = t; padre.appendChild(p); return p; }
      function icono(c, t) {
        // Si Windows lo deja entre los iconos ocultos: el desplegable de la ^ con el Clawd, una flecha y la barra con el
        // Clawd junto al reloj. En la app, con el icono ya en la barra, solo la barra y el texto.
        const ilu = el('div', 'pantalla-ocultos'), caja = el('span', 'pantalla-ocultos-caja');
        ilu.setAttribute('aria-hidden', 'true');
        caja.appendChild(Motor.lienzoIcono(Panel.tamanoIcono(esc), Pagina.tema() === 'dark' ? 'oscuro' : 'claro', 'reposo', { escala: esc }));
        ilu.append(caja, el('span', 'pantalla-ocultos-flecha', glifoEn(esc, 'flecha')), barra([], true));
        c.appendChild(ilu); t.textContent = 'Tu Clawd, junto al reloj'; c.appendChild(t);
        texto(c, 'Atalaia vive en la bandeja. Un clic abre este panel y el clic derecho, el menú.');
        texto(c, '¿No lo ves? Está en la flecha ^: arrástralo junto al reloj.', 'pantalla-nota');
        const ab = boton('pantalla-boton pantalla-ocultos-ajustes', 'Abrir los ajustes de la barra', 'barra-ajustes');
        ab.onclick = () => ctl.avisar('Se abriría Configuración › Personalización › Barra de tareas');
        c.appendChild(ab);
      }
      function logins(c, t) {
        t.textContent = 'Inicia sesión para ver el uso'; c.appendChild(t);
        texto(c, 'Cada cuenta de Claude necesita su propio inicio de sesión para leer cuánto uso le queda; solo se usa para eso. Google AI Pro usa la sesión que ya tiene agy.');
        const ul = el('ul', 'pantalla-lista');
        ctl.datos.forEach((x, i) => {
          const li = el('li', null, '<span class="pantalla-app">' + g(x.app) + '</span><span class="pantalla-lab"></span>'); li.dataset.fila = 'login-' + x.id;
          li.querySelector('.pantalla-lab').textContent = x.nombre;
          if (x.app === 'antigravity') li.appendChild(x.ajustes.login ? el('span', 'pantalla-hecho', g('terminado') + '<span>Con la sesión de agy</span>') : agySinSesion(ctl, 'login-' + x.id));
          else if (x.ajustes.login) li.appendChild(el('span', 'pantalla-hecho', g('terminado') + '<span>Hecho</span>'));
          else {
            // Botones secundarios: el único de acento de la vista es «Siguiente».
            const b = boton('pantalla-boton', 'Iniciar sesión', 'login-' + x.id); b.setAttribute('aria-label', 'Iniciar sesión de uso de ' + x.nombre);
            b.onclick = () => login(ctl, x, rectEn(b, ctl.panel), conTeclado(b), ok => {
              if (!ok) return;
              const sig = ctl.datos.slice(i + 1).concat(ctl.datos.slice(0, i)).find(y => !y.ajustes.login && y.app === 'claude');
              rehacer(sig ? 'login-' + sig.id : 'siguiente');
            });
            li.appendChild(b);
          }
          ul.appendChild(li);
        });
        c.appendChild(ul);
        texto(c, 'Puedes hacerlo luego desde el menú «⋯» de cada tarjeta.', 'pantalla-nota');
      }
      function segundo(c, t) {
        t.textContent = 'Claude, en segundo plano'; c.appendChild(t);
        texto(c, 'Al cerrar su ventana, Claude puede seguir en la bandeja: así sus sesiones siguen a la vista aquí.');
        const ul = el('ul', 'pantalla-lista'), pend = [];
        ctl.datos.filter(x => x.app === 'claude').forEach(x => {
          const li = el('li', null, '<span class="pantalla-app">' + g('claude') + '</span>'); li.dataset.fila = 'seg-' + x.id;
          const lab = el('span', 'pantalla-lab'); lab.id = uid('l'); lab.textContent = x.nombre; li.appendChild(lab);
          const s = interruptor(x.ajustes.segundo, v => { x.ajustes.segundo = v; pintar('seg-' + x.id, true); }, 'seg-' + x.id);
          s.setAttribute('aria-labelledby', lab.id); li.appendChild(s);
          if (x.ajustes.segundo !== x.ajustes.segundoGuardado && x.estadoApp !== 'cerrada') pend.push(x);
          ul.appendChild(li);
        });
        c.appendChild(ul);
        if (pend.length) texto(c, pend.length === 1 ? 'Se guarda cuando cierres ' + pend[0].nombre + '.' : 'Se guarda cuando cierres cada una.', 'pantalla-nota');
      }
      function iconos(c, t) {
        c.appendChild(barra(G.iconos ? [] : ['claude', 'antigravity', 'gemini'], false));
        t.textContent = 'Menos iconos en la bandeja'; c.appendChild(t);
        texto(c, 'Claude, Antigravity y Gemini tienen su propio icono. Si van a la flecha ^, aquí ya los tienes todos.');
        const ul = el('ul', 'pantalla-lista'), li = el('li'); li.dataset.fila = 'iconos';
        const lab = el('span', 'pantalla-lab', 'Ocultar sus iconos'); lab.id = uid('l');
        const s = interruptor(G.iconos, v => { G.iconos = v; pintar('iconos', true); }, 'iconos'); s.setAttribute('aria-labelledby', lab.id);
        li.append(lab, s); ul.appendChild(li); c.appendChild(ul);
      }
      function pintar(clave, enfocar) {
        raiz.textContent = '';
        const cab = el('div', 'pantalla-vista-cab'); cab.dataset.fila = 'cab';
        const h = el('h4', 'pantalla-vista-titulo', 'Primeros pasos'); h.id = uid('t');
        const saltar = boton('pantalla-enlace', 'Saltar', 'saltar'); saltar.setAttribute('aria-label', 'Saltar los primeros pasos'); saltar.onclick = () => volver();
        cab.append(h, el('span', 'pantalla-sp'), saltar); raiz.appendChild(cab);
        raiz.setAttribute('role', 'region'); raiz.setAttribute('aria-labelledby', h.id);
        const paso = el('div', 'pantalla-paso'), t = el('h5', 'pantalla-paso-titulo');
        t.tabIndex = -1; t.id = uid('p'); paso.setAttribute('role', 'group'); paso.setAttribute('aria-labelledby', t.id);
        PASOS[est.paso](paso, t);
        raiz.appendChild(paso);
        const pie = el('div', 'pantalla-pie'); pie.dataset.fila = 'pie';
        if (est.paso > 0) { const a = boton('pantalla-enlace', 'Atrás', 'atras'); a.onclick = () => ir(est.paso - 1); pie.appendChild(a); }
        else pie.appendChild(el('span'));
        const puntos = el('div', 'pantalla-puntos'); puntos.setAttribute('role', 'img'); puntos.setAttribute('aria-label', 'Paso ' + (est.paso + 1) + ' de ' + PASOS.length);
        PASOS.forEach((_, i) => puntos.appendChild(el('i', i === est.paso ? 'pantalla-punto-actual' : i < est.paso ? 'pantalla-punto-hecho' : null)));
        const ultimo = est.paso === PASOS.length - 1, sig = boton('bprim', ultimo ? 'Listo' : 'Siguiente', 'siguiente');
        sig.onclick = () => (ultimo ? volver() : ir(est.paso + 1));
        pie.append(puntos, sig); raiz.appendChild(pie);
        if (enfocar) { const f = clave && raiz.querySelector('[data-clave="' + clave + '"]'); (f || t).focus({ preventScroll: true }); }
      }
      function ir(i) { est.paso = i; host.scrollTop = 0; pintar(null, true); }
      pintar(est.foco, est.enfocar);
    };
  }

  /* ───────────── vistas de la página ───────────── */
  function escena(fila, titulo, nota) {
    const e = el('figure', 'pantalla-escena'), cap = el('figcaption', 'pantalla-cap', '<b></b>' + (nota ? '<span></span>' : ''));
    cap.firstChild.textContent = titulo;
    if (nota) cap.lastChild.textContent = nota;
    e.appendChild(cap); fila.appendChild(e);
    return e;
  }
  // La vista «panel» usa este escritorio cuando está: el de la escena 1 de «Menús», con el menú del icono, el «⋯»,
  // el engranaje (Ajustes como vista), el inicio de sesión y el clic en el icono.
  function escritorioCompleto(host, op) {
    const c = controlador(op);
    const desk = Panel.escritorio(host, c.opciones({ alMenuBandeja: (icono, panel, ev) => menuBandeja(c, ev) }));
    c.desk = desk; c.panel = desk.panel;
    desk.icono.addEventListener('click', () => c.verPanel(c.panel.style.display === 'none'));
    return desk;
  }

  const filas = host => host.appendChild(el('div', 'pantalla-escenas'));

  Pagina.registrar({
    id: 'menu', titulo: 'Menús', nota: 'icono de la bandeja · engranaje · «⋯» de cada tarjeta · cerrar del todo · inicio de sesión de uso',
    construir(host) {
      const fila = filas(host);
      // Clic derecho en el icono: el panel se cierra (pierde el foco) y sale el menú, con «Más» abierto.
      const e1 = escena(fila, 'Clic derecho en el icono', 'Abrir panel (en negrita: lo mismo que el clic), Ajustes, Más › terminales y Salir. El clic izquierdo abre o cierra el panel.');
      const c1 = controlador();
      // Escritorio ancho, como una pantalla real: el submenú «Más» cabe a la izquierda del menú sin taparlo.
      e1.classList.add('pantalla-ancha');
      const desk = Panel.escritorio(e1, c1.opciones({ alMenuBandeja: (icono, panel, ev) => menuBandeja(c1, ev) }));
      desk.classList.add('desk-ancho');
      c1.desk = desk; c1.panel = desk.panel; c1.verPanel(false);
      desk.icono.addEventListener('click', () => c1.verPanel(c1.panel.style.display === 'none'));
      menuBandeja(c1, { ancla: rectEn(desk.icono, desk) }).abrirSub(2);
      // Engranaje: Ajustes, Más › y Salir.
      const c2 = controlador();
      c2.montar(escena(fila, 'Engranaje del panel', 'Ajustes, Más › terminales y Salir: lo que antes iba en el pie.'));
      c2.panel.abrirAjustes({ teclado: false });
      // «⋯» de Trabajo 1 (como si se pulsara con el teclado).
      const c3 = controlador();
      c3.montar(escena(fila, '«⋯» de una tarjeta, con el teclado', 'Abrir (en negrita: lo mismo que el clic en la tarjeta), en segundo plano, cerrar del todo, sesión de uso y ajustes de la cuenta. Con el teclado se subrayan las letras de acceso.'));
      c3.panel.abrirMenu(c3.datos[0].id, { teclado: true });
      // Cerrar del todo con dos sesiones trabajando (la caja se ancla al «⋯» de la cuenta).
      const c4 = controlador();
      c4.montar(escena(fila, 'Cerrar del todo, con sesiones a medias', 'Dice cuántas y cuáles. El foco empieza en Cancelar; Esc o un clic fuera también cancelan.'));
      cerrarDelTodo(c4, c4.datos[0], rectEn(c4.panel.botonMenu(c4.datos[0].id), c4.panel));
      // Inicio de sesión de uso: la cuenta del navegador no es la del perfil.
      const c5 = controlador({ ajustes: { personal: { login: false } } });
      c5.montar(escena(fila, 'Inicio de sesión de uso', 'Abre el navegador y comprueba que la cuenta es la del perfil. Aquí, con otra cuenta.'));
      login(c5, c5.datos[2], rectEn(c5.panel.botonMenu(c5.datos[2].id), c5.panel), false, null, 'otra');
      // Variantes del «⋯» (fijas).
      const e6 = escena(fila, 'Variantes del «⋯»', 'Lo que no se puede hacer sale atenuado y dice por qué.');
      e6.classList.add('pantalla-ancha');
      const gal = el('div', 'pantalla-galeria'); gal.inert = true; e6.appendChild(gal);
      [[controlador({ cuentas: Panel.cuentas('cerrado') }).datos[0], 'Trabajo 1, cerrada'], [controlador().datos[3], 'Google AI Pro'],
        [controlador({ ajustes: { personal: { login: false } } }).datos[2], 'Personal, sin sesión de uso']].forEach(([c, t]) => {
        const f = el('figure', 'pantalla-variante');
        f.appendChild(cajaMenu(itemsCuenta(null, c, null), 'Acciones de ' + c.nombre, Motor.escala).caja);
        f.appendChild(el('figcaption', null, t));
        gal.appendChild(f);
      });
    }
  });

  Pagina.registrar({
    id: 'ajustes', titulo: 'Ajustes', nota: 'una vista del panel, con volver (‹ o Esc): cuentas y lo general',
    construir(host) {
      const fila = filas(host);
      const c1 = controlador();
      c1.montar(escena(fila, 'Desde el engranaje', 'Las cuentas, plegadas, y lo general. Cada cuenta se despliega con un clic.'), { cuerpo: ajustes(c1, {}) });
      const c2 = controlador();
      c2.montar(escena(fila, 'Ajustes de la cuenta (desde «⋯»)', 'Nombre, habitación (solo las de Clawd), mostrar, orden, segundo plano, abrir con Windows y sesión de uso.'),
        { cuerpo: ajustes(c2, { abierta: 'trabajo1' }) });
      const c3 = controlador({ ajustes: { personal: { login: false, segundo: false, segundoGuardado: true } } });
      c3.montar(escena(fila, 'Una cuenta con avisos', 'Segundo plano pendiente (se escribe al cerrar esa instancia de Claude) y sin sesión de uso.'),
        { cuerpo: ajustes(c3, { abierta: 'personal' }) });
      const c4 = controlador({ general: { animaciones: 'windows', atajoOcupado: true, actualizacion: 'nueva' } });
      c4.montar(escena(fila, 'Lo general, con avisos', '«Como Windows» (en este PC, sin animaciones), el atajo ocupado por otra app y una versión nueva.'),
        { cuerpo: ajustes(c4, {}) });
      c4.vista.host.scrollTop = c4.vista.host.scrollHeight;
      const c5 = controlador({ general: { animaciones: 'nunca' } });
      c5.montar(escena(fila, 'Antigravity, cambiando el atajo', 'Una sola habitación (la de Arco), sin segundo plano (es cosa de Claude), el uso con la sesión de agy y grabando la combinación nueva.'),
        { cuerpo: ajustes(c5, { abierta: 'google', grabando: true }) });
      const c6 = controlador();
      c6.montar(escena(fila, 'Añadir una cuenta', 'Al final de «Cuentas»: crea un perfil nuevo de Claude y lo abre para iniciar sesión.'), { cuerpo: ajustes(c6, {}) });
      const an6 = c6.panel.querySelector('[data-clave="anadir"]');
      if (an6) anadirCuenta(c6, rectEn(an6, c6.panel));
      const c7 = controlador({ general: { actualizacion: 'singh' } });
      c7.montar(escena(fila, 'Sin gh', 'Sin gh (o sin su sesión) no se buscan versiones nuevas: solo se dice por qué.'), { cuerpo: ajustes(c7, {}) });
      c7.vista.host.scrollTop = c7.vista.host.scrollHeight;
    }
  });

  Pagina.registrar({
    id: 'primera', titulo: 'Primera ejecución', nota: 'cuatro pasos cortos dentro del panel; Saltar (o Esc) lleva a las tarjetas',
    construir(host) {
      const fila = filas(host);
      const base = { ajustes: { trabajo1: { login: false }, personal: { login: false }, trabajo2: { segundo: false } } };
      ['1 · El icono, a la vista', '2 · Logins de uso', '3 · Segundo plano', '4 · Iconos repetidos'].forEach((t, i) => {
        const c = controlador(base);
        c.montar(escena(fila, t), { cuerpo: primera(c, { paso: i }) });
      });
      const c5 = controlador(base);
      const p5 = c5.montar(escena(fila, '2 · Con el navegador abierto', 'El inicio de sesión de Trabajo 1, esperando al navegador.'), { cuerpo: primera(c5, { paso: 1 }) });
      const b = p5.querySelector('[data-clave="login-trabajo1"]');
      login(c5, c5.datos[0], b ? rectEn(b, p5) : null, false, null, 'espera');
    }
  });

  return { escritorio: escritorioCompleto };
})();
