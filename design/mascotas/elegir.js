'use strict';
/* node design/mascotas/elegir.js  → elegir-datos.js, lo que enseña elegir.html: cada candidata con sus poses, sus iconos y lo que hay que saber de ella. */
const fs = require('fs'), path = require('path'), D = require('./dibujo.js'), P = require('./poses.js'), I = require('./iconos.js');
const uri = b => 'data:image/png;base64,' + b.toString('base64');
const imagen = (f, pal) => { const S = new D.Hoja(f[0].length, f.length); S.sprite(f, pal, 0, 0); return uri(D.png(S.p, S.w, S.h)); };
const ORDEN = ['marineiro', 'moucho', 'lince', 'torre', 'faro', 'trasno', 'meiga', 'anima', 'ollo', 'vagalume'];
const FAMILIA = { animal: 'Animal vigía', torre: 'Torre o faro vivo', folclore: 'Folclore gallego', inventada: 'Criatura inventada' };
const NOTAS = {
  marineiro: ['El sueste amarillo se ve a la primera, también a 16 píxeles, y lo aparta de otros búhos conocidos, como el de Duolingo.', 'Es la que más piezas tiene: sin el sombrero se queda en el búho de abajo.'],
  moucho: ['Silueta muy clara y dos ojos que lo dicen todo.', 'Duolingo y Hootsuite también usan un búho. El color es otro, pero alguien lo comentará.'],
  lince: ['«Vista de lince» se entiende sin explicar nada.', 'A 16 píxeles puede parecer un gato, y su color queda cerca del de Clawd.'],
  torre: ['Lo más ligado al nombre: es la propia atalaya.', 'Una torre subida a otra torre es un chiste, y en pequeño recuerda a la pieza de ajedrez.'],
  faro: ['Su luz cuenta el estado: se apaga cuando no pasa nada.', 'Google Lighthouse, conocido entre desarrolladores, también es un faro rojo.'],
  trasno: ['El que más carácter tiene.', 'Su gorro ya es rojo: en Navidad cambia menos que los demás.'],
  meiga: ['El sombrero se reconoce a cualquier tamaño y es muy de aquí.', 'Fuera de Galicia se leerá como bruja de Halloween.'],
  anima: ['Levanta el farol cuando alguien te espera, como un sereno.', 'Recuerda al mago negro de Final Fantasy, y es la más oscura en la barra oscura.'],
  ollo: ['La más legible de todas: el párpado basta para contar cada estado.', 'Un solo ojo recuerda a Mike Wazowski, de Monstruos, S. A.'],
  vagalume: ['No se parece a ningún personaje conocido, y su luz se atenúa al dormir.', 'A 16 píxeles las alas y las antenas la llenan mucho.']
};
const datos = ORDEN.map(id => {
  const c = P.C[id], pal = P.paleta(id), N = P.todas(id), V = P.todas(id, true), fotos = T => Object.fromEntries(Object.entries(T).map(([k, s]) => [k, { src: imagen(s.filas, pal), w: s.filas[0].length, h: s.filas.length, ax: s.ancla[0], ay: s.ancla[1] }]));
  const bandeja = {}; for (const b of ['oscuro', 'claro']) bandeja[b] = { reposo: [uri(I.bandeja(id, b, 'reposo', 0).png())], trabajando: [0, 1, 2, 3, 4].map(p => uri(I.bandeja(id, b, 'trabajando', p).png())), espera: [0, 1].map(p => uri(I.bandeja(id, b, 'espera', p).png())), limite: [uri(I.bandeja(id, b, 'limite', 0).png())] };
  return { id, nombre: c.nombre, familia: FAMILIA[c.familia], idea: c.idea, bueno: NOTAS[id][0], ojo: NOTAS[id][1], poses: fotos(N), navidad: fotos(V), mini: imagen(D.contornear(c.mini), pal), bandeja, app: { 32: uri(I.app(id, 32).png()), 16: uri(I.app(id, 16).png()) }, vigia: { pal, alto: N.base.ancla[1], catalejo: P.R[id].catalejo, normal: N, navidad: V } };
});
fs.writeFileSync(path.join(__dirname, 'elegir-datos.js'), '/* Generado por elegir.js: no editar. */\nconst MASCOTAS = ' + JSON.stringify(datos) + ';\n');
console.log(datos.length + ' candidatas');
