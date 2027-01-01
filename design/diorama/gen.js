#!/usr/bin/env node
'use strict';
/* Dueño: arquitecto.
 *
 * Generador del diorama: la fuente única del pixel art de Atalaia.
 *
 *   node gen.js           construye, valida y escribe diorama.json, boceto-v2.html y demo.json
 *   node gen.js --check   construye y valida sin escribir; falla también si los
 *                         archivos generados no están al día
 *   node gen.js --todos | --contraste   construye, valida y lista (los TODO de cada
 *                         dueño o los pares de color) sin escribir; con --check, además
 *                         comprueba que los archivos están al día
 *
 * Funciona desde cualquier copia de esta carpeta (todas las rutas son relativas
 * a ella) y es determinista: misma entrada, mismos bytes.
 *
 * Pasos: 1) cada módulo con dueño construye sus datos (src/personajes.js,
 * habitaciones.js, bandeja.js, mascotas.js e interfaz.js); 2) se ensamblan (src/formato.js);
 * 3) se comprueban (src/validar.js y la función comprobar de cada módulo);
 * 4) se escribe el JSON (y demo.json, los datos ficticios de src/demo.js) y 5) se monta
 * la página con los archivos de pagina/ en orden de nombre (cada uno, con su cabecera,
 * sin red, con el ámbito global limpio, nombrando solo tokens que existen y, en el CSS,
 * sin números escritos a mano fuera de «solo página»). Si algo falla, sale con código 1
 * y la lista de errores.
 *
 * src/ solo admite los módulos de la lista (y las ayudas): un archivo
 * más daría datos y comprobaciones que nadie carga, así que es un error.
 */
const fs = require('fs');
const path = require('path');
const vm = require('vm');
const zlib = require('zlib');

const DIR = __dirname;
const SALIDA_JSON = path.join(DIR, 'diorama.json');
const SALIDA_HTML = path.join(DIR, 'boceto-v2.html');
const SALIDA_DEMO = path.join(DIR, 'demo.json');   // datos ficticios del panel (C-10): no son del contrato
const PAGINA = path.join(DIR, 'pagina');
const SRC = path.join(DIR, 'src');
const COMPARTIDOS = ['taller.js'];   // de src/, también van en la página, antes que sus archivos
const MODULOS = ['personajes', 'habitaciones', 'bandeja', 'mascotas', 'interfaz'];   // en este orden
const AYUDAS = ['util', 'formato', 'validar', 'demo', 'taller', 'creador'];   // y estos, que no dan secciones
const DUENOS = ['arquitecto', 'personajes', 'habitaciones', 'bandeja', 'mascotas', 'panel', 'pantallas'];
const DUENOS_TODO = DUENOS.slice(1);
const MARCAS = { estilos: '<!--@estilos-->', datos: '<!--@datos-->', guiones: '<!--@guiones-->' };
// Nombres globales de la página y su dueño: el resto va dentro de la IIFE de cada archivo. Se declaran con const de
// nivel superior; también se aceptan asignados con «window.X =» (ESQUEMA §15).
const GLOBALES = { Pagina: 'arquitecto', Taller: 'mascotas', Motor: 'habitaciones', Panel: 'panel', Pantallas: 'pantallas' };

const soloComprobar = process.argv.includes('--check');
const listar = process.argv.includes('--todos') || process.argv.includes('--contraste');   // listan sin escribir
const errores = [], avisos = [];

function fallar() {
  console.error('\ngen.js: ' + errores.length + ' error' + (errores.length === 1 ? '' : 'es') + ':');
  errores.forEach((e, i) => console.error('  ' + String(i + 1).padStart(3) + '. ' + e));
  if (avisos.length) { console.error('\nAvisos:'); avisos.forEach(a => console.error('   - ' + a)); }
  process.exit(1);
}
function leer(f) { return fs.readFileSync(f, 'utf8').replace(/\r\n/g, '\n'); }

/* ───────────── 1. módulos ───────────── */
let U, F, V;
try { U = require('./src/util'); F = require('./src/formato'); V = require('./src/validar'); } catch (e) { errores.push('No se pueden cargar las utilidades: ' + e.message); fallar(); }
const partes = [], mods = {};
fs.readdirSync(SRC).sort().forEach(n => {
  if (n.endsWith('.js') && AYUDAS.concat(MODULOS).indexOf(n.slice(0, -3)) < 0) errores.push('src/' + n + ': gen.js no carga este módulo (los de src/ son ' + MODULOS.join(', ') + ', más ' + AYUDAS.join(', ') + '); si es nuevo, que el arquitecto lo añada a MODULOS');
});
MODULOS.forEach(nombre => {
  let m;
  try { m = require('./src/' + nombre); } catch (e) { errores.push('src/' + nombre + '.js no carga: ' + e.message); return; }
  if (!m || typeof m.construir !== 'function' || typeof m.comprobar !== 'function' || !Array.isArray(m.prefijos) || DUENOS.indexOf(m.dueno) < 0) {
    errores.push('src/' + nombre + '.js tiene que exportar {dueno, prefijos, construir, comprobar}'); return;
  }
  mods[nombre] = m;
  try { partes.push({ dueno: m.dueno, prefijos: m.prefijos, salida: m.construir() }); } catch (e) { errores.push('src/' + nombre + '.js (' + m.dueno + ') falla al construir: ' + e.message); }
});
if (errores.length) fallar();

/* ───────────── 2. ensamblado ───────────── */
const ens = F.ensamblar(partes);
ens.errores.forEach(e => errores.push(e));
if (errores.length) fallar();
const datos = ens.datos;

/* ───────────── 3. comprobaciones ───────────── */
const v = V.validar(datos);
v.errores.forEach(e => errores.push(e));
v.avisos.forEach(a => avisos.push(a));
if (!v.errores.length) {
  MODULOS.forEach(nombre => {
    const m = mods[nombre];
    try {
      const r = m.comprobar(U.clonar(datos)) || {};
      (r.errores || []).forEach(e => errores.push('[' + m.dueno + '] ' + e));
      (r.avisos || []).forEach(a => avisos.push('[' + m.dueno + '] ' + a));
    } catch (e) { errores.push('[' + m.dueno + '] su comprobación falla: ' + e.message); }
  });
}

/* ───────────── 4. JSON ───────────── */
const json = F.escribir(datos);

/* C-10: los datos ficticios del panel (src/demo.js) no son del contrato (la app no los lee). Se comprueba su forma,
 * se escriben en demo.json y van en la página como #demo, de donde los lee 20-panel.js. */
let demoJson = '';
try { demoJson = demoOk(require('./src/demo'), datos); } catch (e) { errores.push('src/demo.js no carga: ' + e.message); }
function demoOk(d, D) {
  const mal = t => errores.push('src/demo.js: ' + t), texto = x => typeof x === 'string' && x.length > 0;
  const OCUPANTE = { claude: 'clawd', antigravity: 'arco' };
  const claves = (o, oblig, opc, q) => {
    if (!o || typeof o !== 'object' || Array.isArray(o)) { mal(q + ': se espera un registro'); return false; }
    oblig.forEach(k => { if (!(k in o)) mal(q + ': falta ' + k); });
    Object.keys(o).forEach(k => { if (oblig.indexOf(k) < 0 && opc.indexOf(k) < 0) mal(q + ': clave desconocida ' + k); });
    return true;
  };
  const lista = (x, q) => Array.isArray(x) ? x : (mal(q + ': se espera una lista'), []);
  const reloj = (x, q) => { if (claves(x, ['corto', 'exacto'], [], q) && !(texto(x.corto) && texto(x.exacto))) mal(q + ': corto y exacto, con texto'); };
  if (!claves(d, ['nombres', 'escenarios'], [], 'la raíz')) return '';
  if (!claves(d.escenarios, ['normal'], Object.keys(d.escenarios), 'escenarios')) return '';
  lista(d.nombres, 'nombres').forEach(n => { if (!Array.isArray(n) || n.length !== 2 || !d.escenarios[n[0]] || !texto(n[1])) mal('nombre de escenario no válido: ' + JSON.stringify(n)); });
  for (const e in d.escenarios) {
    if (!/^[a-z0-9]+(-[a-z0-9]+)*$/.test(e)) mal('id de escenario no válido: ' + e);
    const ids = new Set();
    lista(d.escenarios[e], e).forEach((c, i) => {
      const q = e + '[' + i + ']';
      if (!claves(c, ['id', 'nombre', 'plan', 'app', 'sala', 'abrir', 'estadoApp', 'sesiones', 'uso'], ['limite', 'notaUso', 'error', 'gemini'], q)) return;
      if (ids.has(c.id)) mal(q + ': id repetido ' + c.id);
      ids.add(c.id);
      ['id', 'nombre', 'plan', 'abrir'].forEach(k => { if (!texto(c[k])) mal(q + ': ' + k + ' sin texto'); });
      if (!OCUPANTE[c.app]) mal(q + ': app no válida: ' + c.app + ' (claude o antigravity)');
      else if (!D.rooms[c.sala] || D.rooms[c.sala].occupant !== OCUPANTE[c.app]) mal(q + ': la sala ' + c.sala + ' no es de ' + OCUPANTE[c.app] + ' (ESQUEMA §8)');
      if (['abierta', 'segundo', 'cerrada'].indexOf(c.estadoApp) < 0) mal(q + ': estadoApp no válido: ' + c.estadoApp);
      if ('limite' in c) reloj(c.limite, q + '.limite');
      if ('notaUso' in c && !texto(c.notaUso)) mal(q + ': notaUso sin texto');
      if ('gemini' in c && c.gemini !== true) mal(q + ': gemini, si está, vale true');
      if ('error' in c && claves(c.error, ['tipo', 'texto', 'motivo'], [], q + '.error')) {
        if (['uso', 'viejo', 'login'].indexOf(c.error.tipo) < 0) mal(q + '.error: tipo no válido: ' + c.error.tipo);
        if (!texto(c.error.texto) || !texto(c.error.motivo)) mal(q + '.error: texto y motivo, con texto');
      }
      lista(c.sesiones, q + '.sesiones').forEach((s, j) => {
        const qs = q + '.sesiones[' + j + ']';
        if (!claves(s, ['titulo', 'estado', 'hace'], ['pide'], qs)) return;
        if (!texto(s.titulo)) mal(qs + ': titulo sin texto');
        if (['trabajando', 'espera', 'libre', 'terminado'].indexOf(s.estado) < 0) mal(qs + ': estado no válido: ' + s.estado);
        if (!(Number.isInteger(s.hace) && s.hace >= 0)) mal(qs + ': hace (minutos) no válido: ' + s.hace);
        if ('pide' in s && (s.estado !== 'espera' || ['permiso', 'pregunta'].indexOf(s.pide) < 0)) mal(qs + ': pide (permiso o pregunta) va solo con espera');
      });
      lista(c.uso, q + '.uso').forEach((u, j) => {
        const qu = q + '.uso[' + j + ']';
        if (!claves(u, ['etiqueta', 'v'], ['reinicio', 'sinEmpezar'], qu)) return;
        if (!texto(u.etiqueta)) mal(qu + ': etiqueta sin texto');
        if (!(u.v === null || (Number.isInteger(u.v) && u.v >= 0 && u.v <= 100))) mal(qu + ': v es un entero de 0 a 100 o null');
        if ('reinicio' in u) reloj(u.reinicio, qu + '.reinicio');
        if ('sinEmpezar' in u && (u.sinEmpezar !== true || u.v !== null || 'reinicio' in u)) mal(qu + ': sinEmpezar (true) va con v = null y sin reinicio');
      });
    });
  }
  return JSON.stringify(d, null, 2) + '\n';
}
// Mismo contenido que los datos, sin contar el orden de las claves (el escritor lo fija).
const canon = x => Array.isArray(x) ? '[' + x.map(canon).join(',') + ']' : x && typeof x === 'object' ? '{' + Object.keys(x).sort(U.cmp).map(k => JSON.stringify(k) + ':' + canon(x[k])).join(',') + '}' : JSON.stringify(x);
try { if (canon(JSON.parse(json)) !== canon(datos)) errores.push('El escritor del JSON cambia los datos'); } catch (e) { errores.push('El JSON escrito no es válido: ' + e.message); }

/* ───────────── 5. página ───────────── */
function cabeceraOk(nombre, texto) {
  const m = /Dueño:\s*([a-z]+)/.exec(texto.slice(0, 600));
  if (!m) errores.push(nombre + ': falta «Dueño: …» en la cabecera');
  else if (DUENOS.indexOf(m[1]) < 0) errores.push(nombre + ': dueño desconocido «' + m[1] + '» (' + DUENOS.join(', ') + ')');
  return m ? m[1] : null;
}
function sinRed(nombre, texto) {
  const malos = [[/\bfetch\s*\(/, 'fetch('], [/XMLHttpRequest/, 'XMLHttpRequest'], [/\bimport\s*\(/, 'import('], [/@import\b/, '@import'],
    [/https?:\/\/(?!www\.w3\.org\/)/, 'una URL externa']];
  malos.forEach(([re, que]) => { if (re.test(texto)) errores.push(nombre + ': la página es autocontenida y no puede usar ' + que); });
}
/* Tokens que nombra la página: cada --medida-<id>, --pixel-<id>, --fuente-<id>(-cifras),
 * --movimiento-<id>(-veces) y --bandeja-barra-<barra> existe en el contrato, y ninguno lleva valor por defecto en var(): si una medida
 * falta en tokens, la página tiene que fallar aquí y no caer en silencio en un número escrito a mano.
 * (Los nombres que se construyen en JavaScript, como '--medida-' + k, no se ven: no hacen falta.) */
function tokensPagina(nombre, texto, D) {
  const TK = D.tokens, existe = {
    medida: id => id in TK.sizes,
    pixel: id => id in TK.pixels,
    fuente: id => id in TK.fonts || (/-cifras$/.test(id) && id.replace(/-cifras$/, '') in TK.fonts),
    movimiento: id => id in (TK.motion || {}) || (/-veces$/.test(id) && id.replace(/-veces$/, '') in (TK.motion || {})),
    'bandeja-barra': id => id in D.tray.barColors
  }, donde = { medida: 'tokens.sizes', pixel: 'tokens.pixels', fuente: 'tokens.fonts', movimiento: 'tokens.motion', 'bandeja-barra': 'tray.barColors' };
  const vistos = new Set();
  const re = /--(medida|pixel|fuente|movimiento|bandeja-barra)-([a-z0-9]+(?:-[a-z0-9]+)*)/g;
  let m;
  while ((m = re.exec(texto))) {
    const clave = m[1] + ':' + m[2];
    if (vistos.has(clave)) continue;
    vistos.add(clave);
    if (!existe[m[1]](m[2])) errores.push(nombre + ': usa --' + m[1] + '-' + m[2] + ', que no está en ' + donde[m[1]] + ' (añádelo al contrato o usa uno que exista)');
  }
  const conDefecto = /var\(\s*--(medida|pixel|fuente|movimiento|bandeja-barra)-([a-z0-9-]+)\s*,/g;
  while ((m = conDefecto.exec(texto))) errores.push(nombre + ': var(--' + m[1] + '-' + m[2] + ', …) lleva un valor por defecto; los tokens van sin él (el contrato manda)');
}
function cssTokens(tk, bandeja) {
  const lineas = { light: [], dark: [] };
  Object.keys(tk.colors).sort(U.cmp).forEach(k => {
    lineas.light.push('--' + k + ':' + U.deTema(tk.colors[k], 'light'));
    lineas.dark.push('--' + k + ':' + U.deTema(tk.colors[k], 'dark'));
  });
  Object.keys(tk.fonts).sort(U.cmp).forEach(k => {
    const f = tk.fonts[k];
    lineas.light.push('--fuente-' + k + ':' + f.weight + ' ' + f.size + 'px/' + f.lineHeight + 'px "' + f.family + '","' + f.fallback + '",system-ui,sans-serif');
    lineas.light.push('--fuente-' + k + '-cifras:' + (f.tabular ? 'tabular-nums' : 'normal'));
  });
  Object.keys(tk.sizes).sort(U.cmp).forEach(k => { lineas.light.push('--medida-' + k + ':' + tk.sizes[k] + 'px'); });
  // Unidades P: número sin unidad; se usa como calc(var(--pixel-id) * var(--p)), con --p = P píxeles
  // físicos en px de CSS (lo fija la página en la raíz y el panel en cada copia con otra escala).
  lineas.light.push('--p:2px');
  Object.keys(tk.pixels).sort(U.cmp).forEach(k => { lineas.light.push('--pixel-' + k + ':' + tk.pixels[k]); });
  // Movimiento: duración y curva en una variable, que vale en transition y en animation; las repeticiones,
  // aparte (animation-iteration-count). steps = 0 es continuo (ease); n, en n saltos.
  Object.keys(tk.motion || {}).sort(U.cmp).forEach(k => {
    const m = tk.motion[k];
    lineas.light.push('--movimiento-' + k + ':' + m.ms + 'ms ' + (m.steps ? 'steps(' + m.steps + ',end)' : 'ease'));
    lineas.light.push('--movimiento-' + k + '-veces:' + m.repeat);
  });
  Object.keys(bandeja.barColors).sort(U.cmp).forEach(b => { lineas.light.push('--bandeja-barra-' + b + ':' + bandeja.barColors[b]); });
  return '/* Tokens generados desde diorama.json (tokens y tray.barColors): no editar aquí. */\n' +
    ':root{\n  ' + lineas.light.join(';\n  ') + '\n}\n:root[data-theme="dark"]{\n  ' + lineas.dark.join(';\n  ') + '\n}\n';
}
/* Ámbito global: todos los <script> clásicos de la página comparten el global, así que dos
 * declaraciones de nivel superior con el mismo nombre se pisan sin avisar. Se comprueba con el
 * propio motor de JavaScript: en un mismo contexto y en orden, se instancian las declaraciones
 * de cada archivo sin ejecutar nada («throw» delante de la primera sentencia). Las var y function
 * de nivel superior aparecen como propiedades del global; las let, const y class se quedan en
 * zona muerta, y «typeof» las delata. Solo valen los nombres de GLOBALES, con const y de su dueño. */
const RESERVADAS = new Set(('break case catch class const continue debugger default delete do else enum export extends false finally for function if ' +
  'import in instanceof new null return super switch this throw true try typeof var void while with yield let static implements interface ' +
  'package private protected public await').split(' '));
function ambitoGlobal(guiones) {
  const ctx = vm.createContext({}), declarados = {}, CENTINELA = '__gen_no_ejecutar__';
  // (las propiedades se miran desde dentro: la caja de vm no refleja las var sin valor)
  const globales = () => vm.runInContext('Object.getOwnPropertyNames(globalThis)', ctx);
  guiones.forEach(g => {
    const rel = 'pagina/' + g.nombre, antes = new Set(globales());
    // «throw» justo después del prólogo ('use strict'), para no cambiar el modo del archivo.
    const m = /^(?:\s|\/\*[\s\S]*?\*\/|\/\/[^\n]*\n)*(?:(['"])use strict\1;?)?/.exec(g.texto);
    try { vm.runInContext(g.texto.slice(0, m[0].length) + 'throw "' + CENTINELA + '";' + g.texto.slice(m[0].length), ctx, { filename: rel }); } catch (e) {
      if (e !== CENTINELA) { errores.push(rel + ': ' + ((e && e.message) || e) + ' (¿un nombre global que ya existe?)'); return; }
    }
    const nuevos = globales().filter(k => !antes.has(k));
    const candidatos = [...new Set(g.texto.match(/[\p{ID_Start}$_][\p{ID_Continue}$\u200C\u200D]*/gu) || [])]
      .filter(n => !RESERVADAS.has(n) && !antes.has(n) && !(n in declarados));
    let lexicos = [];
    try {
      lexicos = vm.runInContext('[' + candidatos.map(n => '(() => { try { typeof ' + n + '; return ""; } catch (e) { return "' + n + '"; } })()').join(',') + ']', ctx).filter(Boolean);
    } catch (e) { errores.push(rel + ': no se puede comprobar su ámbito global: ' + e.message); }
    nuevos.concat(lexicos).forEach(n => {
      declarados[n] = rel;
      if (!(n in GLOBALES)) errores.push(rel + ': declara «' + n + '» en el ámbito global; ponlo dentro de la IIFE del archivo (los únicos globales son ' + Object.keys(GLOBALES).join(', ') + ')');
      else if (GLOBALES[n] !== g.dueno) errores.push(rel + ': «' + n + '» es un nombre global de ' + GLOBALES[n] + ', no de ' + g.dueno);
      else if (nuevos.indexOf(n) >= 0) errores.push(rel + ': «' + n + '» se declara con const (no con var ni function)');
    });
    // Las asignaciones a window o globalThis no se ven sin ejecutar el archivo: se buscan en el texto, sin comentarios.
    const sinComentarios = g.texto.replace(/\/\*[\s\S]*?\*\//g, ' ').replace(/(^|[^:'"\\])\/\/[^\n]*/g, '$1');
    const ASIGNA = /(?<![\w$.])(?:window|globalThis)\s*(?:\.\s*([A-Za-z_$][\w$]*)|\[\s*(['"])([^'"]+)\2\s*\])\s*=(?![=>])/g;
    let a;
    while ((a = ASIGNA.exec(sinComentarios))) {
      const n = a[1] || a[3];
      if (!(n in GLOBALES)) errores.push(rel + ': asigna «window.' + n + '», un nombre global nuevo; ponlo dentro de la IIFE del archivo (los únicos globales son ' + Object.keys(GLOBALES).join(', ') + ')');
      else if (GLOBALES[n] !== g.dueno) errores.push(rel + ': «' + n + '» es un nombre global de ' + GLOBALES[n] + ', no de ' + g.dueno);
    }
  });
}
/* C-09: fuera de los bloques «solo página» (lo que nunca llegará a la app), cada número del CSS sale de un token:
 * ni medidas con unidad (salvo 0), ni tiempos, ni colores (#…, rgb(), hsl(), nombres), ni steps() ni cubic-bezier(),
 * ni números sueltos en opacity (salvo 0 y 1), font-weight, z-index, line-height, animation y transition.
 * Valen los factores de calc() y los porcentajes. La marca (ESQUEMA §13): un comentario «solo página[: qué]» y otro «fin solo página». */
function numerosCss(texto) {
  const malos = [], blanco = m => m.replace(/[^\n]/g, ' ');
  let t = texto.replace(/\/\*\s*solo página\b[^*]*\*\/[\s\S]*?\/\*\s*fin solo página\s*\*\//g, blanco);
  const marcas = [], SUELTA = /\/\*\s*(fin )?solo página\b[^*]*\*\//g;   // las que quedan no tienen pareja
  let s;
  while ((s = SUELTA.exec(t))) marcas.push([t.slice(0, s.index).split('\n').length, s[1] ? 'fin solo página' : 'solo página']);
  t = t.replace(/\/\*[\s\S]*?\*\//g, blanco);
  const linea = i => t.slice(0, i).split('\n').length;
  function revisar(decl, base) {
    const m = /^\s*([a-z-]+)\s*:\s*([\s\S]+)$/.exec(decl);
    if (!m) return;
    const prop = m[1], val = m[2].replace(/var\(--[a-z0-9-]+\)/g, 'V'), mal = q => malos.push([linea(base + decl.indexOf(m[2])), prop + ': ' + q]);
    let r;
    const UNIDAD = /(^|[^a-z0-9.#-])(-?(?:\d*\.)?\d+)(px|pt|em|rem|vh|vw|vmin|vmax|ch|ex|cm|mm|in|ms|s)\b/g;
    while ((r = UNIDAD.exec(val))) if (parseFloat(r[2]) !== 0) mal(r[2] + r[3]);
    const HEX = /#[0-9a-fA-F]{3,8}\b/g;
    while ((r = HEX.exec(val))) mal(r[0]);
    const FUNC = /\b(rgba?|hsla?|hwb|lab|lch|oklab|oklch|steps|cubic-bezier)\(/g;
    while ((r = FUNC.exec(val))) mal(r[1] + '(…)');
    if (/^(opacity|font-weight|z-index|line-height|animation-iteration-count)$/.test(prop) || /^(animation|transition)/.test(prop)) {
      const sinFunc = val.replace(/[a-z-]+\([^()]*\)/g, 'F'), SUELTO = /(^|[\s,])(-?(?:\d*\.)?\d+)(?![\w.%(])/g;
      while ((r = SUELTO.exec(sinFunc))) if (parseFloat(r[2]) !== 0 && !(prop === 'opacity' && parseFloat(r[2]) === 1)) mal(r[2]);
    }
    const NOMBRE = /\b(white|black|red|green|blue|yellow|orange|gray|grey|silver|maroon|navy|purple|teal|olive|lime|aqua|fuchsia)\b/g;
    if (!/^(font-family|transition-property|animation-name|will-change)$/.test(prop) && !prop.startsWith('--')) while ((r = NOMBRE.exec(val))) mal(r[1]);
  }
  let prof = 0, inicio = 0;
  for (let i = 0; i < t.length; i++) {
    const c = t[i];
    if (c === '{') { prof++; inicio = i + 1; }
    else if (c === '}' || c === ';') { if (prof > 0) revisar(t.slice(inicio, i), inicio); if (c === '}') prof--; inicio = i + 1; }
  }
  malos.marcas = marcas;
  return malos;
}
function numerosPagina(nombre, texto) {
  const malos = numerosCss(texto);
  malos.marcas.forEach(([l, m]) => errores.push(nombre + ':' + l + ': marca «' + m + '» sin su pareja (' +
    (m === 'solo página' ? 'falta un «fin solo página» después' : 'falta un «solo página» antes') + ')'));
  if (malos.length) errores.push(nombre + ': ' + malos.length + (malos.length === 1 ? ' número escrito' : ' números escritos') +
    ' a mano fuera de «solo página» (' + malos.slice(0, 4).map(([l, q]) => l + ': ' + q).join('; ') + (malos.length > 4 ? '; …' : '') + '): van en un token o dentro de la marca');
}
let html = null;
const archivosPagina = [];
(function montarPagina() {
  let nombres;
  try { nombres = fs.readdirSync(PAGINA).sort(U.cmp); } catch (e) { errores.push('No encuentro la carpeta pagina/'); return; }
  const plantillas = nombres.filter(n => n.endsWith('.html'));
  if (plantillas.length !== 1) { errores.push('pagina/ necesita exactamente una plantilla .html (hay ' + plantillas.length + ')'); return; }
  let plantilla = leer(path.join(PAGINA, plantillas[0]));
  archivosPagina.push({ nombre: plantillas[0], dueno: cabeceraOk('pagina/' + plantillas[0], plantilla) });
  for (const k in MARCAS) {
    const n = plantilla.split(MARCAS[k]).length - 1;
    if (n !== 1) errores.push('La plantilla tiene que llevar ' + MARCAS[k] + ' una vez (lleva ' + n + ')');
  }
  sinRed('pagina/' + plantillas[0], plantilla);
  const estilos = ['<style data-origen="diorama.json (tokens, tray.barColors)">\n' + cssTokens(datos.tokens, datos.tray) + '</style>'], guiones = [];
  COMPARTIDOS.concat(nombres).forEach(n => {
    if (n === plantillas[0]) return;
    const f = path.join(COMPARTIDOS.indexOf(n) >= 0 ? SRC : PAGINA, n);
    if (fs.statSync(f).isDirectory()) { errores.push('pagina/' + n + ': no se admiten carpetas'); return; }
    const ext = path.extname(n);
    if (ext !== '.css' && ext !== '.js') { errores.push('pagina/' + n + ': solo se admiten .css y .js (y la plantilla .html)'); return; }
    if (COMPARTIDOS.indexOf(n) < 0 && !/^\d\d-[a-z0-9-]+\.(css|js)$/.test(n)) errores.push('pagina/' + n + ': el nombre tiene que ser NN-nombre.css o NN-nombre.js');
    const texto = leer(f);
    archivosPagina.push({ nombre: n, dueno: cabeceraOk('pagina/' + n, texto), texto: ext === '.js' ? texto : null });
    sinRed('pagina/' + n, texto);
    tokensPagina('pagina/' + n, texto, datos);
    if (ext === '.css') numerosPagina('pagina/' + n, texto);
    if (/<\/(script|style)/i.test(texto)) errores.push('pagina/' + n + ': no puede contener </script> ni </style>');
    if (ext === '.js') {
      try { new vm.Script(texto, { filename: 'pagina/' + n }); } catch (e) { errores.push('pagina/' + n + ': error de sintaxis: ' + e.message); }
      guiones.push('<script data-origen="' + n + '">\n' + texto.replace(/\s+$/, '') + '\n</script>');
    } else estilos.push('<style data-origen="' + n + '">\n' + texto.replace(/\s+$/, '') + '\n</style>');
  });
  ambitoGlobal(archivosPagina.filter(a => a.texto != null));
  const datosHtml = '<script type="application/json" id="datos">\n' + json.replace(/</g, '\\u003c') + '</script>';
  const demoHtml = '<script type="application/json" id="demo">\n' + demoJson.replace(/</g, '\\u003c') + '</script>';
  html = plantilla.replace(MARCAS.estilos, () => estilos.join('\n')).replace(MARCAS.datos, () => datosHtml + '\n' + demoHtml).replace(MARCAS.guiones, () => guiones.join('\n'));
})();
AYUDAS.concat(MODULOS).forEach(n => cabeceraOk('src/' + n + '.js', leer(path.join(SRC, n + '.js'))));
cabeceraOk('gen.js', leer(__filename));

/* ───────────── TODO por dueño ───────────── */
const todos = {}; DUENOS_TODO.forEach(d => { todos[d] = []; });
function buscarTodos(rel, texto) {
  texto.split('\n').forEach((l, i) => {
    const re = /TODO\(([a-z]+)\)/g; let m;
    while ((m = re.exec(l))) {
      if (!todos[m[1]]) errores.push(rel + ':' + (i + 1) + ': TODO de un dueño desconocido «' + m[1] + '»');
      else todos[m[1]].push(rel + ':' + (i + 1));
    }
  });
}
fs.readdirSync(SRC).sort(U.cmp).filter(n => n.endsWith('.js')).forEach(n => buscarTodos('src/' + n, leer(path.join(SRC, n))));
fs.readdirSync(PAGINA).sort(U.cmp).forEach(n => buscarTodos('pagina/' + n, leer(path.join(PAGINA, n))));

if (errores.length) fallar();

/* ───────────── escritura o comprobación ───────────── */
const gz = b => zlib.gzipSync(Buffer.from(b, 'utf8'), { level: 9 }).length;
const kb = n => (n / 1024).toFixed(1).replace('.', ',') + ' KB';
if (soloComprobar) {
  const viejo = f => { try { return leer(f); } catch (e) { return null; } };
  if (viejo(SALIDA_JSON) !== json) errores.push('diorama.json no está al día: ejecuta «node gen.js»');
  if (viejo(SALIDA_HTML) !== html) errores.push('boceto-v2.html no está al día: ejecuta «node gen.js»');
  if (viejo(SALIDA_DEMO) !== demoJson) errores.push('demo.json no está al día: ejecuta «node gen.js»');
  if (errores.length) fallar();
} else if (!listar) {
  fs.writeFileSync(SALIDA_JSON, json);
  fs.writeFileSync(SALIDA_HTML, html);
  fs.writeFileSync(SALIDA_DEMO, demoJson);
}

/* ───────────── resumen ───────────── */
const n = o => Object.keys(o).length;
console.log('Diorama v' + datos.version + ' · ' + (soloComprobar ? 'comprobado (sin escribir)' : listar ? 'listado (sin escribir)' : 'generado'));
console.log('  datos: ' + n(datos.palettes) + ' paletas, ' + n(datos.sprites) + ' sprites, ' + n(datos.poses) + ' poses, ' + n(datos.rooms) + ' habitaciones, ' +
  n(datos.mascots.figures) + ' mascotas, ' + n(datos.glyphs) + ' glifos, ' + n(datos.tokens.colors) + ' colores de interfaz');
console.log('  diorama.json: ' + Buffer.byteLength(json) + ' bytes (' + kb(Buffer.byteLength(json)) + '), gzip ' + gz(json) + ' bytes (' + kb(gz(json)) + '), ' + json.split('\n').length + ' líneas');
console.log('  boceto-v2.html: ' + Buffer.byteLength(html) + ' bytes (' + kb(Buffer.byteLength(html)) + '), ' + archivosPagina.length + ' archivos de pagina/');
console.log('  contraste: ' + v.info.contraste.length + ' comprobaciones (' + datos.tokens.contrast.length + ' pares × 2 temas), mínimo ' +
  Math.min(...v.info.contraste.map(c => c.ratio / c.min)).toFixed(2) + ' veces el umbral');
console.log('  TODO: ' + DUENOS_TODO.map(d => d + ' ' + todos[d].length).join(', '));
if (process.argv.includes('--todos')) DUENOS_TODO.forEach(d => todos[d].forEach(t => console.log('    TODO(' + d + ') ' + t)));
if (process.argv.includes('--contraste')) v.info.contraste.forEach(c => console.log('    ' + c.tema.padEnd(5) + ' ' + (c.fg + ' / ' + c.bg).padEnd(52) + c.ratio.toFixed(2) + ':1 (mín. ' + c.min + ')'));
if (avisos.length) { console.log('  avisos (' + avisos.length + '):'); avisos.forEach(a => console.log('   - ' + a)); }
