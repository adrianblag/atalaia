/* Datos ficticios de la ventana grande: los del panel (design/diorama/src/demo.js) con más detalle, y cuatro cuentas más
 * para ver la ventana con ocho. Reloj de la ficción: jueves 3 de diciembre de 2026, 12:41.
 *   DATOS.cuentas(n, escenario) → n = 4 | 8 · escenario = 'normal' | 'limite' | 'calma' | 'cerrado'
 *   DATOS.bitacora(n, escenario) → [{hora, dia, cuenta (id), tipo, texto}]   lo último, primero
 * cuenta: {id, nombre, corto, plan, app: 'claude' | 'antigravity', sala, estadoApp: 'abierta' | 'segundo' | 'cerrada', limite?: '14:21',
 *   sesiones: [{titulo, carpeta, estado: 'trabajando' | 'espera' | 'libre' | 'terminado', hace (min), empezo: '11:52', pide?: 'permiso' | 'pregunta'}],
 *   uso: [{etiqueta, corta, v: 0..100 | null, reinicio, sinEmpezar?}], notaUso?, historial: {corto: [...], semana: [...]}}
 * historial.corto = % de la ventana de 5 h cada 30 min, las últimas 24 h (49 puntos, el último es ahora; los reinicios caen a 0).
 * historial.semana = % semanal al acabar cada uno de los últimos 14 días. */
'use strict';
const DATOS = (() => {
  const S = (titulo, carpeta, estado, hace, empezo, pide) => ({ titulo, carpeta, estado, hace, empezo, pide });
  const U = (etiqueta, corta, v, reinicio) => ({ etiqueta, corta, v, reinicio, sinEmpezar: v === null });
  // Curva de las 24 h: tramos de 5 h que suben hasta un tope y se reinician. topes = de lo más antiguo a ahora.
  const curva = (topes, semilla) => { const a = K.azar(semilla), out = []; let i = 0; topes.forEach(([n, tope], k) => { let v = 0; const pasos = Array.from({ length: n }, () => 0.3 + a()), s = pasos.reduce((x, y) => x + y, 0); pasos.forEach(p => { v += p / s * tope; out.push(Math.round(v)); i++; }); }); return out.slice(-49); };
  const BASE = {
    trabajo1: { nombre: 'Claude · Trabajo 1', corto: 'Trabajo 1', plan: 'Claude Team', app: 'claude', sala: 'estudio', uso: [U('5 h', '5 h', 62, '1 h 40 min'), U('Semana', 'Sem.', 34, 'jue 07:59')], historial: { corto: curva([[10, 48], [12, 3], [10, 0], [10, 71], [7, 62]], 11), semana: [12, 25, 39, 44, 58, 63, 70, 4, 9, 13, 19, 24, 30, 34] },
      sesiones: [S('Revisión del artículo', 'articulo', 'trabajando', 12, '11:52'), S('Tabla de resultados', 'articulo', 'terminado', 1, '10:15'), S('Sección de robustez', 'articulo\\tex', 'trabajando', 3, '12:20')] },
    trabajo2: { nombre: 'Claude · Trabajo 2', corto: 'Trabajo 2', plan: 'Claude Team', app: 'claude', sala: 'despacho', uso: [U('5 h', '5 h', 18, '3 h 05 min'), U('Semana', 'Sem.', 9, 'lun 10:00')], historial: { corto: curva([[12, 22], [14, 0], [11, 35], [8, 12], [4, 18]], 23), semana: [30, 38, 47, 52, 66, 71, 80, 88, 91, 2, 4, 6, 7, 9] },
      sesiones: [S('Botón destacado', 'web-grupo', 'libre', 7, '09:48'), S('Página de reservas', 'reservas', 'espera', 2, '10:36', 'permiso')] },
    personal: { nombre: 'Claude · Personal', corto: 'Personal', plan: 'Claude Pro', app: 'claude', sala: 'dormitorio', estadoApp: 'segundo', uso: [U('5 h', '5 h', null, ''), U('Semana', 'Sem.', 41, 'lun 10:00')], historial: { corto: curva([[11, 82], [10, 64], [28, 0]], 31), semana: [5, 11, 18, 26, 40, 55, 61, 3, 8, 15, 22, 30, 36, 41] }, sesiones: [] },
    google: { nombre: 'Google AI Pro', corto: 'Google', plan: 'Google AI Pro', app: 'antigravity', sala: 'espacio', gemini: true, notaUso: 'Claude y GPT: sin usar', uso: [U('Gemini 5 h', '5 h', 2, '3 h 14 min'), U('Gemini semana', 'Sem.', 9, 'mar 09:00')], historial: { corto: curva([[14, 12], [16, 0], [14, 26], [5, 2]], 47), semana: [2, 3, 3, 8, 12, 14, 15, 1, 1, 3, 5, 5, 8, 9] },
      sesiones: [S('Refactor del lector de datos', 'lector-datos', 'trabajando', 5, '12:36')] },
    laboratorio: { nombre: 'Claude · Laboratorio', corto: 'Laboratorio', plan: 'Claude Team', app: 'claude', sala: 'despacho', uso: [U('5 h', '5 h', 78, '52 min'), U('Semana', 'Sem.', 57, 'vie 08:00')], historial: { corto: curva([[9, 66], [12, 0], [10, 40], [10, 91], [8, 78]], 53), semana: [20, 33, 41, 55, 62, 74, 86, 90, 11, 19, 28, 37, 48, 57] },
      sesiones: [S('Limpieza de datos', 'encuesta', 'trabajando', 41, '09:05'), S('Gráficas del póster', 'poster-enero', 'trabajando', 8, '12:01'), S('Script de calibrado', 'calibrado', 'libre', 26, '08:40'), S('Inventario de muestras', 'inventario', 'libre', 58, '08:12')] },
    docencia: { nombre: 'Claude · Docencia', corto: 'Docencia', plan: 'Claude Pro', app: 'claude', sala: 'estudio', uso: [U('5 h', '5 h', 27, '2 h 20 min'), U('Semana', 'Sem.', 22, 'mié 09:30')], historial: { corto: curva([[10, 15], [18, 0], [13, 20], [8, 27]], 61), semana: [8, 8, 15, 21, 30, 30, 34, 2, 6, 9, 9, 14, 18, 22] },
      sesiones: [S('Prácticas de la semana 12', 'clase-2', 'terminado', 4, '11:10')] },
    proyectos: { nombre: 'Claude · Proyectos', corto: 'Proyectos', plan: 'Claude Max', app: 'claude', sala: 'dormitorio', estadoApp: 'cerrada', uso: [U('5 h', '5 h', null, ''), U('Semana', 'Sem.', 15, 'dom 18:00')], historial: { corto: curva([[20, 30], [29, 0]], 71), semana: [40, 44, 52, 52, 60, 3, 3, 5, 9, 9, 12, 12, 15, 15] }, sesiones: [] },
    equipo: { nombre: 'Google · Equipo', corto: 'Equipo', plan: 'Google AI Ultra', app: 'antigravity', sala: 'espacio', uso: [U('Gemini 5 h', '5 h', 44, '1 h 08 min'), U('Gemini semana', 'Sem.', 31, 'sáb 12:00')], historial: { corto: curva([[12, 58], [15, 0], [14, 33], [8, 44]], 83), semana: [6, 10, 17, 25, 31, 38, 40, 4, 7, 12, 18, 23, 27, 31] },
      sesiones: [S('Panel de sensores', 'sensores-web', 'trabajando', 17, '11:58'), S('Pruebas de carga', 'sensores-web', 'libre', 33, '11:20')] }
  };
  const ORDEN = ['trabajo1', 'trabajo2', 'personal', 'google', 'laboratorio', 'docencia', 'proyectos', 'equipo'];
  // Lleva el último tramo del historial (desde el último reinicio) hasta el uso de ahora, para que la gráfica y la cifra digan lo mismo
  function hasta(h, v) { const u = h.length - 1; let i = u; while (i > 0 && h[i - 1] <= h[i]) i--; if (!h[u]) { h[u - 2] = Math.round(v / 3); h[u - 1] = Math.round(v * 0.7); } else for (let j = i; j < u; j++) h[j] = Math.min(100, Math.round(h[j] * v / h[u])); h[u] = v; }
  function cuentas(n, escenario) {
    return ORDEN.slice(0, n).map(id => {
      const c = JSON.parse(JSON.stringify(Object.assign({ id, estadoApp: 'abierta' }, BASE[id]))), u = (i, v) => { c.uso[i].v = v; c.uso[i].sinEmpezar = false; if (!c.uso[i].reinicio) c.uso[i].reinicio = '4 h 12 min'; hasta(i ? c.historial.semana : c.historial.corto, v); };
      if (escenario === 'limite') {
        if (id === 'trabajo1') { c.limite = '14:21'; u(0, 100); u(1, 81); c.sesiones.forEach(s => { s.estado = 'libre'; s.hace = 4; }); }
        if (id === 'trabajo2') { u(0, 92); u(1, 78); c.sesiones[0].estado = 'trabajando'; c.sesiones[1].pide = 'pregunta'; }
        if (id === 'personal') { u(0, 12); u(1, 96); } if (id === 'google') u(0, 76);
      }
      if (escenario === 'calma') c.sesiones.forEach(s => { if (s.estado === 'espera') { s.estado = 'trabajando'; delete s.pide; } });
      if (escenario === 'cerrado') { c.estadoApp = 'cerrada'; c.sesiones = []; }
      return c;
    });
  }
  const B = [
    ['12:40', 'trabajo1', 'terminado', 'terminó «Tabla de resultados»'], ['12:39', 'trabajo2', 'espera', 'pide permiso en «Página de reservas»'], ['12:37', 'docencia', 'terminado', 'terminó «Prácticas de la semana 12»'],
    ['12:36', 'google', 'empieza', 'empezó «Refactor del lector de datos»'], ['12:34', 'trabajo2', 'libre', '«Botón destacado» quedó libre'], ['12:20', 'trabajo1', 'empieza', 'empezó «Sección de robustez»'], ['12:01', 'laboratorio', 'empieza', 'empezó «Gráficas del póster»'],
    ['11:58', 'equipo', 'empieza', 'empezó «Panel de sensores»'], ['11:52', 'trabajo1', 'empieza', 'empezó «Revisión del artículo»'], ['11:47', 'laboratorio', 'uso', 'pasó del 75 % en la ventana de 5 h'], ['10:46', 'trabajo2', 'reinicio', 'reinició su ventana de 5 h'],
    ['10:41', 'trabajo2', 'respondida', 'respondiste en «Página de reservas»'], ['10:15', 'trabajo1', 'empieza', 'empezó «Tabla de resultados»'], ['09:21', 'trabajo1', 'reinicio', 'reinició su ventana de 5 h'], ['08:58', 'personal', 'segundo', 'pasó a segundo plano'], ['08:40', 'laboratorio', 'empieza', 'empezó «Script de calibrado»'], ['23:52', 'personal', 'terminado', 'terminó «Lista de la mudanza»', 'ayer'], ['23:10', 'personal', 'uso', 'pasó del 75 % en la ventana de 5 h', 'ayer'], ['21:34', 'google', 'terminado', 'terminó «Resumen del vídeo»', 'ayer']
  ];
  function bitacora(n, escenario) {
    const ids = ORDEN.slice(0, n); let l = B.filter(b => ids.includes(b[1])).map(([hora, cuenta, tipo, texto, dia]) => ({ hora, cuenta, tipo, texto, dia: dia || 'hoy' }));
    if (escenario === 'limite') { l = l.filter(b => !(b.cuenta === 'trabajo1' && b.hora === '12:40')); l.splice(l.findIndex(b => b.hora <= '12:37'), 0, { hora: '12:37', dia: 'hoy', cuenta: 'trabajo1', tipo: 'limite', texto: 'llegó al límite de 5 h: sigue a las 14:21' }); }
    if (escenario === 'cerrado' || escenario === 'calma') l = l.filter(b => b.tipo !== 'espera'); return l;
  }
  // Estado de una habitación del diorama a partir de la cuenta (la misma regla que el panel)
  const nacidas = {};
  function estadoSala(c) {
    if (c.limite) return { room: 'limite', slots: c.sesiones.map(() => ({ state: 'libre', desde: 0 })) }; if (c.estadoApp === 'cerrada') return { room: 'cerrada', slots: [] }; if (!c.sesiones.length) return { room: 'durmiendo', slots: [] };
    const t = performance.now(); return { room: 'activa', slots: c.sesiones.map((s, i) => { const k = c.id + i; if (s.estado === 'terminado') { if (nacidas[k] == null || t - nacidas[k] > 6000) nacidas[k] = t; } return { state: s.estado, desde: s.estado === 'terminado' ? (K.quieto ? 0 : nacidas[k]) : 0 }; }) };
  }
  const cuantas = (c, e) => c.sesiones.filter(s => s.estado === e).length;
  // El estado de la cuenta en una palabra: 'espera' > 'limite' > 'trabajando' > 'libre' > 'duerme' > 'cerrada'
  const estado = c => (cuantas(c, 'espera') ? 'espera' : c.limite ? 'limite' : cuantas(c, 'trabajando') ? 'trabajando' : c.estadoApp === 'cerrada' ? 'cerrada' : c.sesiones.length ? 'libre' : 'duerme');
  const nivel = v => (v == null ? 'nada' : v >= 90 ? 'rojo' : v >= 75 ? 'ambar' : 'madera');
  const hace = m => (m < 1 ? 'ahora' : m < 60 ? m + ' min' : Math.floor(m / 60) + ' h ' + String(m % 60).padStart(2, '0') + ' min');
  return { cuentas, bitacora, estadoSala, estado, cuantas, nivel, hace, ORDEN };
})();
window.DATOS = DATOS;
