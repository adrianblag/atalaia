/* Dueño: panel.
 * Datos ficticios del panel: los escenarios de la página (normal, límite y todo cerrado) y las tres tarjetas con
 * error de la vista «errores». No son del contrato (la app no los lee): gen.js comprueba su forma, los escribe en
 * demo.json y los incrusta en la página como #demo, de donde los lee 20-panel.js (Panel.cuentas). La forma de una
 * cuenta está en la cabecera de 20-panel.js. */
'use strict';

// Reloj de la ficción: jueves 3 de diciembre de 2026, 12:41 (el de la barra de tareas).
// Reinicios: «corto» es lo que se ve (relativo si falta menos de un día; si no, día y hora) y
// «exacto», el tooltip.
const R = {
  t1h: { corto: '1 h 40 min', exacto: 'hoy a las 14:21' },
  t1s: { corto: 'jue 07:59', exacto: 'el jueves 10 de diciembre a las 07:59' },
  t2h: { corto: '3 h 05 min', exacto: 'hoy a las 15:46' },
  t2s: { corto: 'lun 10:00', exacto: 'el lunes 7 de diciembre a las 10:00' },
  p5h: { corto: '4 h 12 min', exacto: 'hoy a las 16:53' },
  pss: { corto: 'lun 10:00', exacto: 'el lunes 7 de diciembre a las 10:00' },
  g5h: { corto: '3 h 14 min', exacto: 'hoy a las 15:55' },
  gse: { corto: 'mar 09:00', exacto: 'el martes 8 de diciembre a las 09:00' }
};
const T1 = { id: 'trabajo1', nombre: 'Claude · Trabajo 1', plan: 'Claude Team', app: 'claude', sala: 'estudio', abrir: 'Abrir Claude Desktop con el perfil Trabajo 1' };
const T2 = { id: 'trabajo2', nombre: 'Claude · Trabajo 2', plan: 'Claude Team', app: 'claude', sala: 'despacho', abrir: 'Abrir Claude Desktop con el perfil Trabajo 2' };
const PE = { id: 'personal', nombre: 'Claude · Personal', plan: 'Claude Pro', app: 'claude', sala: 'dormitorio', abrir: 'Abrir Claude Desktop con el perfil Personal' };
const GO = { id: 'google', nombre: 'Google AI Pro', plan: 'Google AI Pro', app: 'antigravity', sala: 'espacio', abrir: 'Abrir Antigravity', gemini: true };
const cuenta = (base, resto) => Object.assign({}, base, resto);
const ESCENARIOS = {
  normal: () => [
    cuenta(T1, { estadoApp: 'abierta', sesiones: [
      { titulo: 'Revisión del artículo', estado: 'trabajando', hace: 12 },
      { titulo: 'Tabla de resultados', estado: 'terminado', hace: 1 },
      { titulo: 'Sección de robustez', estado: 'trabajando', hace: 3 }],
    uso: [{ etiqueta: '5 h', v: 62, reinicio: R.t1h }, { etiqueta: 'Semana', v: 34, reinicio: R.t1s }] }),
    cuenta(T2, { estadoApp: 'abierta', sesiones: [
      { titulo: 'Botón destacado', estado: 'libre', hace: 7 },
      { titulo: 'Página de reservas', estado: 'espera', hace: 2, pide: 'permiso' }],
    uso: [{ etiqueta: '5 h', v: 18, reinicio: R.t2h }, { etiqueta: 'Semana', v: 9, reinicio: R.t2s }] }),
    cuenta(PE, { estadoApp: 'segundo', sesiones: [],
      uso: [{ etiqueta: '5 h', v: null, sinEmpezar: true }, { etiqueta: 'Semana', v: 41, reinicio: R.pss }] }),
    cuenta(GO, { estadoApp: 'abierta', sesiones: [{ titulo: 'Refactor del lector de datos', estado: 'trabajando', hace: 5 }],
      uso: [{ etiqueta: 'Gemini 5 h', v: 2, reinicio: R.g5h }, { etiqueta: 'Gemini semana', v: 9, reinicio: R.gse }], notaUso: 'Claude y GPT: sin usar' })
  ],
  limite: () => [
    cuenta(T1, { estadoApp: 'abierta', limite: { corto: '14:21', exacto: 'hoy a las 14:21' }, sesiones: [
      { titulo: 'Revisión del artículo', estado: 'libre', hace: 4 },
      { titulo: 'Sección de robustez', estado: 'libre', hace: 4 }],
    uso: [{ etiqueta: '5 h', v: 100, reinicio: R.t1h }, { etiqueta: 'Semana', v: 81, reinicio: R.t1s }] }),
    cuenta(T2, { estadoApp: 'abierta', sesiones: [
      { titulo: 'Botón destacado', estado: 'trabajando', hace: 6 },
      { titulo: 'Página de reservas', estado: 'espera', hace: 1, pide: 'pregunta' }],
    uso: [{ etiqueta: '5 h', v: 92, reinicio: R.t2h }, { etiqueta: 'Semana', v: 78, reinicio: R.t2s }] }),
    cuenta(PE, { estadoApp: 'segundo', sesiones: [],
      uso: [{ etiqueta: '5 h', v: 12, reinicio: R.p5h }, { etiqueta: 'Semana', v: 96, reinicio: R.pss }] }),
    cuenta(GO, { estadoApp: 'abierta', sesiones: [{ titulo: 'Refactor del lector de datos', estado: 'trabajando', hace: 9 }],
      uso: [{ etiqueta: 'Gemini 5 h', v: 76, reinicio: R.g5h }, { etiqueta: 'Gemini semana', v: 40, reinicio: R.gse }], notaUso: 'Claude y GPT: sin usar' })
  ],
  cerrado: () => [
    cuenta(T1, { estadoApp: 'cerrada', sesiones: [], uso: [{ etiqueta: '5 h', v: 62, reinicio: R.t1h }, { etiqueta: 'Semana', v: 34, reinicio: R.t1s }] }),
    cuenta(T2, { estadoApp: 'cerrada', sesiones: [], uso: [{ etiqueta: '5 h', v: 18, reinicio: R.t2h }, { etiqueta: 'Semana', v: 9, reinicio: R.t2s }] }),
    cuenta(PE, { estadoApp: 'cerrada', sesiones: [], uso: [{ etiqueta: '5 h', v: null, sinEmpezar: true }, { etiqueta: 'Semana', v: 41, reinicio: R.pss }] }),
    cuenta(GO, { estadoApp: 'cerrada', sesiones: [],
      uso: [{ etiqueta: 'Gemini 5 h', v: 2, reinicio: R.g5h }, { etiqueta: 'Gemini semana', v: 9, reinicio: R.gse }], notaUso: 'Claude y GPT: sin usar' })
  ],
  // Las tres tarjetas con error (vista «errores»).
  errores: () => [
    cuenta(T1, { estadoApp: 'abierta', sesiones: [{ titulo: 'Revisión del artículo', estado: 'trabajando', hace: 12 }],
      uso: [{ etiqueta: '5 h', v: null }, { etiqueta: 'Semana', v: null }],
      error: { tipo: 'uso', texto: 'Uso no disponible · se reintenta en 1 min', motivo: 'No se ha podido leer el uso: el servicio no responde (error 503). Próximo intento a las 12:42; si sigue fallando, cada vez más espaciado (hasta 10 min).' } }),
    cuenta(T2, { estadoApp: 'abierta', sesiones: [{ titulo: 'Botón destacado', estado: 'libre', hace: 7 }],
      uso: [{ etiqueta: '5 h', v: 18, reinicio: R.t2h }, { etiqueta: 'Semana', v: 9, reinicio: R.t2s }],
      error: { tipo: 'viejo', texto: 'Actualizado hace 25 min', motivo: 'Último dato de uso a las 12:16. Próximo intento a las 12:46.' } }),
    cuenta(PE, { estadoApp: 'segundo', sesiones: [], uso: [],
      error: { tipo: 'login', texto: 'Inicia sesión para ver el uso', motivo: 'El widget lee el uso con su propio inicio de sesión de Claude Code, que falta o ha caducado.' } })
  ]
};
const NOMBRES = [['normal', 'Normal'], ['limite', 'Límite'], ['cerrado', 'Todo cerrado']];

module.exports = { nombres: NOMBRES, escenarios: Object.fromEntries(Object.keys(ESCENARIOS).map(k => [k, ESCENARIOS[k]()])) };
