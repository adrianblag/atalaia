/* Dueño: mascotas.
 * Vista «mascotas»: la librería de vigías, sacada del contrato (mascots) con el Taller, como lo hace la app.
 *   1. Cada mascota, sin gorro y con el de Navidad: sus diez poses, su miniatura y su icono en las dos barras.
 *   2. El creador: el personaje a medida, con todas sus piezas y colores.
 * Los dibujos van a 3 y 2 píxeles físicos por píxel de arte; los iconos, a tamaño real y al doble.
 */
'use strict';
(() => {
  const NOMBRE = { moucho: 'Moucho, la oficial', marineiro: 'Moucho mariñeiro', lince: 'Lince', vagalume: 'Vagalume', meiga: 'Meiga', trasno: 'Trasno', anima: 'Ánima', ollo: 'Ollo', faro: 'Faro', torre: 'Torre', clawd: 'Clawd', arco: 'Arco', adrian: 'Adrián' };
  const APARTADO = { skin: 'Piel', hair: 'Pelo', hairColor: 'Color del pelo', face: 'Cara', beard: 'Barba', glasses: 'Gafas', hat: 'Sombrero', hatColor: 'Color del sombrero', top: 'Ropa', topColor: 'Color de la ropa', bottom: 'Abajo', bottomColor: 'Color de abajo', extra: 'Accesorio', extraColor: 'Color del accesorio' };
  const ESTADOS = ['reposo', 'trabajando', 'espera', 'limite', 'terminado'], TAMANOS = [16, 20, 24, 28, 32];
  const dpr = window.devicePixelRatio || 1;

  function lienzo(w, h) {
    const cv = document.createElement('canvas'); cv.width = w; cv.height = h; cv.className = 'pixel'; cv.style.width = w / dpr + 'px'; cv.style.height = h / dpr + 'px'; return cv;
  }
  const pinta = (g, filas, color, x, y, k) => filas.forEach((r, j) => { for (let i = 0; i < r.length; i++) { const c = color(r[i]); if (c) { g.fillStyle = c; g.fillRect(x + i * k, y + j * k, k, k); } } });
  // Las poses de una figura, en fila y con los pies en la misma línea; la miniatura, al final
  function tira(Q, epoca, k) {
    const A = 25, H = 29, L = Taller.POSES, cv = lienzo((A * L.length + 20) * k, H * k), g = cv.getContext('2d'), de = c => (c === '.' ? null : Q.colors[c]);
    L.forEach((n, i) => { const s = Taller.pose(Q.figure, n, epoca); pinta(g, s.rows, de, (i * A + 13 - s.anchor[0]) * k, (H - 1 - s.anchor[1]) * k, k); });
    const m = Taller.mini(Q.figure, false, epoca); pinta(g, m.rows, de, (A * L.length + 2) * k, (H - 1 - m.anchor[1]) * k, k); return cv;
  }
  function iconos(D, Q, epoca, barra, k) {
    const ancho = TAMANOS.reduce((n, t) => n + t + 4, 0), cv = lienzo(ancho * ESTADOS.length * k, 36 * k), g = cv.getContext('2d'); g.fillStyle = D.tray.barColors[barra]; g.fillRect(0, 0, cv.width, cv.height); let x = 2;
    ESTADOS.forEach(e => TAMANOS.forEach(n => { Taller.icono(D, Q.figure, Q.colors, n, barra, e, 0, epoca).forEach((r, j) => r.forEach((c, i) => { if (c) { g.fillStyle = c; g.fillRect((x + i) * k, (34 - n + j) * k, k, k); } })); x += n + 4; })); return cv;
  }

  Pagina.registrar({
    id: 'mascotas', titulo: 'Las mascotas',
    nota: 'quién hace la guardia: la librería, sus gorros y el personaje a medida',
    construir(host, ctx) {
      const { Pagina: Pg } = ctx, D = ctx.datos, M = D.mascots, B = M.builder, epocas = [null, ...Object.keys(D.seasons)];
      const fila = (caja, Q) => epocas.forEach(e => caja.append(tira(Q, e, 3), iconos(D, Q, e, 'claro', 1), iconos(D, Q, e, 'oscuro', 1)));
      M.order.forEach(id => { const c = Pg.el('section', 'mascota-hoja', '<h3>' + (NOMBRE[id] || id) + '</h3>'), d = Pg.el('div', 'mascota-tiras'); fila(d, Taller.elegir(D, id)); c.append(d); host.append(c); });

      const eleccion = Object.assign({}, B.presets.inicio), sec = Pg.el('section', 'mascota-hoja', '<h3>Personaje a medida</h3>'), mandos = Pg.el('div', 'mascota-mandos'), ve = Pg.el('div', 'mascota-tiras');
      const pintar = () => { ve.replaceChildren(); fila(ve, Taller.elegir(D, '', eleccion)); };
      Object.keys(APARTADO).forEach(a => {
        const rampa = a === 'skin' ? 'skin' : /Color$/.test(a) ? a.slice(0, -5) : null, l = Pg.el('label', null, '<span>' + APARTADO[a] + '</span>'), s = document.createElement('select');
        (rampa ? Object.keys(B.colors[rampa]) : B.slots[a].order).forEach(v => s.append(new Option(v, v, false, v === eleccion[a]))); s.onchange = () => { eleccion[a] = s.value; pintar(); }; l.append(s); mandos.append(l);
      });
      sec.append(mandos, ve); host.append(sec); pintar();
    }
  });
})();
