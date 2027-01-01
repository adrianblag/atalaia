/* Dueño: arquitecto.
 *
 * Arranque de la página: lee el contrato (el JSON incrustado en #datos), guarda
 * el registro de vistas y, cuando ya se han cargado todos los guiones, arranca el
 * motor y monta las vistas.
 *
 * Cada vista se registra sola desde su archivo:
 *   Pagina.registrar({ id: 'bandeja', titulo: 'Iconos de la bandeja', nota: '…',
 *                      construir(host, ctx) { … } });
 * ctx = { Motor, Pagina, datos, escala, P, tema, sola }; «sola» es true con ?vista=.
 * Si construir lanza un error, la vista muestra el fallo y sale la franja roja.
 *
 * Ámbito: cada archivo de pagina/ va dentro de una IIFE. Los únicos nombres globales son
 * Pagina (este archivo), Taller (src/taller.js, que gen.js pone delante), Motor (10-motor.js) y Panel
 * (20-panel.js); gen.js lo comprueba.
 * --p (CSS) = P píxeles físicos en px de CSS: lo fija montar() en la raíz (y el panel en
 * cada copia con otra escala); las medidas de tokens.pixels son múltiplos de --p.
 */
'use strict';
const Pagina = (() => {
  const PARAM = window.PARAMETROS;
  const R = document.documentElement;
  const datos = JSON.parse(document.getElementById('datos').textContent);
  const vistas = [];

  function el(tag, clase, html) {
    const e = document.createElement(tag);
    if (clase) e.className = clase;
    if (html != null) e.innerHTML = html;
    return e;
  }
  function fallo(msg) { window.franjaError(msg); }
  function registrar(v) {
    if (!v || !/^[a-z]+$/.test(v.id) || typeof v.titulo !== 'string' || typeof v.construir !== 'function') {
      fallo('Vista mal registrada: hace falta {id, titulo, construir}'); return;
    }
    if (vistas.some(x => x.id === v.id)) { fallo('La vista «' + v.id + '» está registrada dos veces'); return; }
    vistas.push(v);
  }
  // Enlace a esta misma página cambiando parámetros (null quita el parámetro).
  function enlace(cambios) {
    const q = new URLSearchParams(location.search);
    for (const k in cambios) { if (cambios[k] == null) q.delete(k); else q.set(k, cambios[k]); }
    const s = q.toString();
    return location.pathname + (s ? '?' + s : '');
  }
  function tema() { return R.getAttribute('data-theme'); }

  // Cabecera de la página completa: título y mandos (son enlaces: cada cambio recarga).
  function cabecera() {
    const q = new URLSearchParams(location.search), cab = el('header', 'cabecera');
    const logo = Motor.lienzoMini({ P: 2 * Motor.P() });
    const t = el('div', 'cabecera-texto', '<h1>Atalaia · Diorama v' + datos.version + '</h1><p>Contrato <b>diorama.json</b> v' + datos.version +
      ' y motor de referencia. Escala ' + Math.round(Motor.escala * 100) + ' % · P = ' + Motor.P() + ' · cielo «' + Motor.cielo() + '».</p>');
    cab.appendChild(logo); cab.appendChild(t);
    const mandos = el('nav', 'mandos');
    const grupo = (titulo, clave, opciones) => {
      const g = el('div', 'mando', '<span>' + titulo + '</span>'), actual = q.get(clave);
      opciones.forEach(([valor, texto]) => {
        const a = el('a', null, texto); a.href = enlace({ [clave]: valor });
        if ((actual || null) === valor) a.setAttribute('aria-current', 'true');
        g.appendChild(a);
      });
      mandos.appendChild(g);
    };
    grupo('Tema', 'theme', [[null, 'Sistema'], ['light', 'Claro'], ['dark', 'Oscuro']]);
    grupo('Cielo', 'hora', [[null, 'Real'], ['dia', 'Día'], ['atardecer', 'Atardecer'], ['noche', 'Noche']]);
    grupo('Época', 'temporada', [[null, 'Ninguna']].concat(Object.keys(datos.seasons).map(e => [e, e[0].toUpperCase() + e.slice(1)])));
    grupo('Escala', 'escala', [[null, 'Real'], ['1', '100 %'], ['1.25', '125 %'], ['1.5', '150 %'], ['1.75', '175 %']]);
    grupo('Movimiento', 'still', [[null, 'Sí'], ['1', 'No']]);
    const indice = el('div', 'mando', '<span>Vistas</span>');
    vistas.forEach(v => { const a = el('a', null, v.id); a.href = enlace({ vista: v.id }); indice.appendChild(a); });
    mandos.appendChild(indice);
    cab.appendChild(mandos);
    return cab;
  }

  function montarVista(v, host, sola) {
    const sec = el('section', 'vista'); sec.id = 'vista-' + v.id; sec.setAttribute('data-id', v.id);
    if (!sola) {
      const h = el('div', 'vista-h', '<b>' + v.id + '</b><h2></h2>' + (v.nota ? '<span></span>' : ''));
      h.querySelector('h2').textContent = v.titulo;
      if (v.nota) h.querySelector('span').textContent = v.nota;
      sec.appendChild(h);
    }
    const cuerpo = el('div', 'vista-cuerpo'); sec.appendChild(cuerpo); host.appendChild(sec);
    try { v.construir(cuerpo, { Motor, Pagina: api, datos, escala: Motor.escala, P: Motor.P(), tema: tema(), sola }); } catch (e) {
      console.error(e);
      cuerpo.appendChild(el('pre', 'vista-fallo')).textContent = e.stack || String(e);
      fallo('La vista «' + v.id + '» falla: ' + e.message);
    }
  }

  function montar() {
    Motor.iniciar(datos, {
      escala: PARAM.escala || window.devicePixelRatio || 1,
      tema: tema(), quieto: PARAM.quieto, hora: PARAM.hora, epoca: new URLSearchParams(location.search).get('temporada')
    });
    R.style.setProperty('--p', Motor.css(Motor.P()) + 'px');   // P píxeles físicos (tokens.pixels)
    const host = document.getElementById('vistas');
    if (PARAM.vista) {
      const v = vistas.find(x => x.id === PARAM.vista);
      if (v) montarVista(v, host, true);
      else fallo('No hay ninguna vista «' + PARAM.vista + '». Vistas: ' + vistas.map(x => x.id).join(', '));
    } else {
      host.appendChild(cabecera());
      vistas.forEach(v => montarVista(v, host, false));
    }
    // Tema del sistema en vivo (solo si la URL no fija uno).
    if (!PARAM.tema && window.matchMedia) {
      matchMedia('(prefers-color-scheme: dark)').addEventListener('change', e => {
        R.setAttribute('data-theme', e.matches ? 'dark' : 'light'); Motor.ponerTema(tema());
      });
    }
    Motor.arrancar();
  }
  document.addEventListener('DOMContentLoaded', montar);

  const api = { parametros: PARAM, datos, vistas, registrar, el, fallo, enlace, tema };
  return api;
})();
