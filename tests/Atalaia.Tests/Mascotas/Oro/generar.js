// Referencias de oro de las mascotas: la huella de todo lo que monta el taller del diorama (design/diorama/src/taller.js)
// con cada mascota, cada personaje de serie y cada pieza y color del creador, sin gorro y con el de cada época.
// Mascotas/TallerTests.cs comprueba que la app monta lo mismo, píxel a píxel.
//
//   node tests/Atalaia.Tests/Mascotas/Oro/generar.js
//
// Se regeneran si cambia una mascota o el taller. Sin dependencias ni navegador.
'use strict';
const fs = require('fs'), path = require('path'), crypto = require('crypto');
const DIO = path.join(__dirname, '../../../../design/diorama'), T = require(path.join(DIO, 'src/taller.js'));
const D = JSON.parse(fs.readFileSync(path.join(DIO, 'diorama.json'), 'utf8')), M = D.mascots, B = M.builder;
const ESTADOS = ['reposo', 'trabajando', 'espera', 'limite', 'terminado'], huella = s => crypto.createHash('sha256').update(s, 'latin1').digest('hex').slice(0, 16);

// Un dibujo en texto: su ancla, su tamaño y sus colores por filas, separados por comas (vacío = transparente)
const dibujo = (Q, s) => s.anchor.join(',') + ';' + s.rows[0].length + 'x' + s.rows.length + ';' + s.rows.map(r => [...r].map(c => (c === '.' ? '' : Q.colors[c])).join(',')).join('/');
const poses = (Q, ep) => huella(T.POSES.map(n => dibujo(Q, T.pose(Q.figure, n, ep))).join('\n'));
const minis = (Q, ep) => huella([false, true].map(c => dibujo(Q, T.mini(Q.figure, c, ep))).join('\n'));
function iconos(Q, ep, N, barra) {
  return huella(ESTADOS.map(e => D.poses[D.tray.icons[N][barra][e]].frames.map((_, i) => T.icono(D, Q.figure, Q.colors, N, barra, e, i, ep).map(r => r.map(c => c || '').join(',')).join('/')).join('\n')).join('\n\n'));
}

const casos = [];
for (const quien of M.order) for (const epoca of [null, ...Object.keys(D.seasons)]) {
  const Q = T.elegir(D, quien), iconosDe = {};
  for (const N of D.tray.drawn) for (const barra of D.tray.bars) iconosDe[N + '.' + barra] = iconos(Q, epoca, N, barra);
  casos.push({ quien, epoca, poses: poses(Q, epoca), mini: minis(Q, epoca), iconos: iconosDe });
}
// Cada pieza y cada color, sobre el personaje de partida
const base = B.presets.inicio, cambios = [];
for (const a of Object.keys(B.slots)) for (const v of B.slots[a].order) cambios.push({ [a]: v });
for (const k of Object.keys(B.ramps)) for (const c of Object.keys(B.colors[k])) cambios.push({ [k === 'skin' ? k : k + 'Color']: c });
for (const cambio of cambios) for (const epoca of [null, ...Object.keys(D.seasons)]) {
  const Q = T.elegir(D, 'medida', Object.assign({}, base, cambio));
  casos.push({ quien: 'medida', cambio, epoca, poses: poses(Q, epoca), mini: minis(Q, epoca), iconos: { '16.claro': iconos(Q, epoca, 16, 'claro'), '24.oscuro': iconos(Q, epoca, 24, 'oscuro') } });
}
fs.writeFileSync(path.join(__dirname, 'oro.json'), '[\n' + casos.map(c => ' ' + JSON.stringify(c)).join(',\n') + '\n]\n');
console.log('oro.json: ' + casos.length + ' casos');
