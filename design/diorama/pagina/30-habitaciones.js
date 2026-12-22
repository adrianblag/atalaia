/* Dueño: habitaciones.
 * Vista «habitaciones»: las cuatro habitaciones en cada estado, a tamaño real (P píxeles por
 * píxel de arte, el del panel) y en los dos temas a la vez: un bloque por tema, sobre el fondo
 * del panel de ese tema y con el marco de la escena. En cada bloque:
 *   - la matriz habitaciones × estados, con el cielo de la hora (o el de ?hora=);
 *     «Terminado» se repite solo cada 4 s;
 *   - los tres cielos (día, atardecer, noche) de cada habitación;
 *   - el cartel «+N» del 1 al 9.
 * Todo lo pinta el motor con la regla del contrato (Motor.lienzoSala con el tema fijo). */
'use strict';
(() => {
  const COLUMNAS = [
    ['Cerrada', { room: 'cerrada', slots: [] }],
    ['Durmiendo', { room: 'durmiendo', slots: [] }],
    ['Trabajando', { room: 'activa', slots: [{ state: 'trabajando', desde: -1000 }] }],
    ['Trabajando ×2', { room: 'activa', slots: [{ state: 'trabajando', desde: -1000 }, { state: 'trabajando', desde: -1370 }] }],
    ['Te espera + libre', { room: 'activa', slots: [{ state: 'libre' }, { state: 'espera' }] }],
    ['Terminado (cada 4 s)', { room: 'activa', slots: [{ state: 'terminado' }] }],
    ['Límite', { room: 'limite', slots: [{ state: 'trabajando' }, { state: 'libre' }] }],
    ['Cuatro sesiones (+2)', { room: 'activa', slots: [{ state: 'trabajando', desde: -1000 }, { state: 'espera' }, { state: 'libre' }, { state: 'trabajando' }] }]
  ];
  const TERMINADO = 5, CADA = 4000;
  const CUENTA = { estudio: 'Claude · Trabajo 1', despacho: 'Claude · Trabajo 2', dormitorio: 'Claude · Personal', espacio: 'Google AI Pro' };
  const CIELO = { dia: 'Día', atardecer: 'Atardecer (y alba)', noche: 'Noche' };
  // Tinta de la página en cada tema (la de 02-pagina.css): el bloque va en el tema que enseña.
  const TEMAS = [
    { id: 'light', nombre: 'Tema claro', tinta: '#2E2420', suave: '#6C5B50', fondo: '#FAF4EA', marco: '#5A3B27' },
    { id: 'dark', nombre: 'Tema oscuro', tinta: '#F1E8DC', suave: '#B6A89B', fondo: '#211B29', marco: '#120D18' }
  ];

  Pagina.registrar({
    id: 'habitaciones', titulo: 'Habitaciones × estados',
    nota: 'a tamaño real y en los dos temas; el cielo de la matriz sigue la hora (o ?hora=)',
    construir(host, ctx) {
      const { Motor, Pagina: Pg } = ctx, D = ctx.datos;
      const salas = Object.keys(CUENTA).filter(id => D.rooms[id]).concat(Object.keys(D.rooms).filter(id => !(id in CUENTA)));
      const token = (k, tema, otro) => { const c = D.tokens && D.tokens.colors && D.tokens.colors[k]; return c ? Motor.color(c, tema) : otro; };
      const cabSala = id => '<th>' + id + '<br><span>' + (CUENTA[id] || '') + ' · ' + D.rooms[id].occupant + '</span></th>';
      const celda = (tr, cv) => { const td = Pg.el('td'); td.appendChild(cv); tr.appendChild(td); return cv; };
      const tabla = (cabeceras) => {
        const t = Pg.el('table', 'muestras'), cab = Pg.el('tr', null, '<th></th>');
        cabeceras.forEach(c => cab.appendChild(Pg.el('th', null, c)));
        t.appendChild(cab);
        return t;
      };
      const terminados = [], raiz = Pg.el('div', 'hab-hoja');

      TEMAS.forEach(T => {
        const bloque = Pg.el('section', 'hab-bloque'), op = { tema: T.id };
        bloque.style.setProperty('--hab-fondo', token('panel-fondo', T.id, T.fondo));
        bloque.style.setProperty('--hab-marco', token('escena-marco', T.id, T.marco));
        // El marco mide un píxel de arte (P píxeles físicos): a 125 % no cae en medio píxel.
        bloque.style.setProperty('--hab-borde', Motor.css(ctx.P) + 'px');
        bloque.style.setProperty('--hab-tinta', T.tinta);
        bloque.style.setProperty('--hab-suave', T.suave);
        bloque.appendChild(Pg.el('h3', null, T.nombre));

        // Matriz: habitaciones × estados, con el cielo de ahora.
        const m = tabla(COLUMNAS.map(c => c[0]));
        salas.forEach(id => {
          const tr = Pg.el('tr', null, cabSala(id));
          COLUMNAS.forEach(([, estado], k) => {
            const cv = celda(tr, Motor.lienzoSala(id, estado, op));
            if (k === TERMINADO) terminados.push(cv);
          });
          m.appendChild(tr);
        });
        const d1 = Pg.el('div', 'desplaza'); d1.appendChild(m); bloque.appendChild(d1);

        // Los tres cielos (trabajando y libre: con luz de pantalla y la lámpara si toca).
        bloque.appendChild(Pg.el('h4', null, 'Cielos por la hora'));
        const c = tabla(D.sky.names.map(n => CIELO[n] || n));
        salas.forEach(id => {
          const tr = Pg.el('tr', null, cabSala(id));
          D.sky.names.forEach(n => celda(tr, Motor.lienzoSala(id, { room: 'activa', slots: [{ state: 'trabajando', desde: -1000 }, { state: 'libre' }] }, { tema: T.id, cielo: n })));
          c.appendChild(tr);
        });
        const d2 = Pg.el('div', 'desplaza'); d2.appendChild(c); bloque.appendChild(d2);

        // Cartel «+N» del 1 al 9 (dos a la vista y N más), rotando de habitación.
        bloque.appendChild(Pg.el('h4', null, 'Cartel «+N»'));
        const n = Pg.el('table', 'muestras'), fila = Pg.el('tr');
        for (let k = 1; k <= 9; k++) {
          const slots = [{ state: 'trabajando', desde: -1000 }].concat(Array.from({ length: k + 1 }, () => ({ state: 'libre' })));
          const td = Pg.el('td', null, '<span class="hab-cifra">+' + k + '</span>');
          td.appendChild(Motor.lienzoSala(salas[(k - 1) % salas.length], { room: 'activa', slots }, op));
          fila.appendChild(td);
        }
        n.appendChild(fila);
        const d3 = Pg.el('div', 'desplaza'); d3.appendChild(n); bloque.appendChild(d3);
        raiz.appendChild(bloque);
      });

      // «Terminado» se lanza otra vez cada 4 s (dura 2,5 s y pasa a «libre»). Se para solo
      // cuando la vista ya no está en la página.
      const otra = () => terminados.forEach(cv => cv.cambiar({ room: 'activa', slots: [{ state: 'terminado', desde: performance.now() }] }));
      const reloj = setInterval(() => { if (!terminados[0].isConnected) clearInterval(reloj); else otra(); }, CADA);
      raiz.appendChild(Pg.el('p', 'pie', 'Cielo de la matriz: «' + Motor.cielo() + '» · P = ' + ctx.P + ' · escala ' + ctx.escala));
      host.appendChild(raiz);
    }
  });
})();
