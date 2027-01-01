/* Genera base/generado.js y base/generado.css a partir del diorama (design/diorama):
 *   node design/ventana/base/armar.js
 * generado.js: el contrato (window.DIORAMA), el taller de las mascotas (Taller) y el motor de la página, con las piezas internas que
 * hacen falta para pintar habitaciones dentro de una escena mayor (Motor.piezas). No se edita a mano. */
'use strict';
const fs = require('fs'), path = require('path');
const DIO = path.join(__dirname, '../../diorama');
const datos = JSON.parse(fs.readFileSync(path.join(DIO, 'diorama.json'), 'utf8'));
let motor = fs.readFileSync(path.join(DIO, 'pagina/10-motor.js'), 'utf8').replace(/\r\n/g, '\n');
const taller = fs.readFileSync(path.join(DIO, 'src/taller.js'), 'utf8').replace(/\r\n/g, '\n');
const marca = 'iniciar, P, css, color, cielo, componer,';
if (!motor.includes(marca)) throw new Error('El motor ha cambiado: no encuentro su lista de exportación');
motor = motor.replace(marca, 'piezas: { pintarCapas, pintarPose, estampar, hornear, hornearFilas, siguiente, bufer, rellenar }, ' + marca);
fs.writeFileSync(path.join(__dirname, 'generado.js'), '/* Generado por base/armar.js: no editar. */\nwindow.DIORAMA = ' + JSON.stringify(datos) + ';\n' + taller + 'window.Taller = Taller;\n' + motor + '\nwindow.Motor = Motor;\n');
const C = datos.tokens.colors, F = datos.tokens.fonts;
const vars = i => Object.keys(C).map(k => '--' + k + ':' + (C[k][i] || C[k][0])).join(';');
const fuentes = Object.keys(F).map(k => { const f = F[k]; return '--fuente-' + k + ':' + f.weight + ' ' + f.size + 'px/' + f.lineHeight + 'px "' + f.family + '","' + f.fallback + '",system-ui,sans-serif'; }).join(';');
fs.writeFileSync(path.join(__dirname, 'generado.css'), '/* Generado por base/armar.js: no editar. */\n:root{' + vars(0) + ';' + fuentes + '}\n:root[data-theme=dark]{' + vars(1) + '}\n');
console.log('base/generado.js y base/generado.css, al día');
