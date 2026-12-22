/* Dueño: personajes.
 * Vista «personajes», para juzgar el arte: cada pose a tamaño real del panel (×P: ×2 a 100 %) y
 * a ×4P con rejilla (×8 a 100 %), sobre fondo claro y oscuro, con su nombre, fps, pasos,
 * fotogramas y el still. La tira enseña los fotogramas distintos en orden de aparición y marca
 * el still (lo que se ve con «Nunca» o con movimiento reducido). Las poses de hueco salen también
 * en su habitación, con su luz de pantalla. Debajo, las paletas iluminadas y los efectos sueltos.
 * Los lienzos animados son del motor; la tira y los efectos los pinta esta vista (fotogramas sueltos). */
'use strict';
(() => {
  const ESTADOS = ['trabajando', 'espera', 'libre', 'terminado', 'limite', 'durmiendo'];
  const NOMBRES = { trabajando: 'Trabajando', espera: 'Te espera', libre: 'Libre', terminado: 'Terminado', limite: 'Límite', durmiendo: 'Durmiendo' };
  const NOTAS = {
    'clawd.trabajando': 'Teclea a ráfagas: 1,5 s con los brazos por turnos y 1 s mirando la pantalla, con un parpadeo. En la mesa, luz fría en los brazos.',
    'clawd.espera': 'Baja el brazo un instante, lo sube recto con un estirón y lo mantiene; parpadea una vez. Bocadillo «!» redondo. Luz ámbar.',
    'clawd.libre': 'Respira (baja un píxel) y parpadea. Luz tenue.',
    'clawd.terminado': 'Una vez: se agacha, salta con los brazos en V y ojos ^^, aterriza aplastado y se queda contento en el suelo (el still); después, libre.',
    'clawd.limite': 'Hundido, con cejas y ojos caídos, gota que resbala y pila vacía que parpadea.',
    'clawd.durmiendo': 'Dormido sobre la mesa, detrás del portátil cerrado: ojos en arco, respira cada 2 s y suelta una «z» cada 4 s.',
    'clawd.cama': 'La pose de la v1 con ojos en arco. Habitaciones la pone en rooms.dormitorio.sleeper.layers (sustituye a «durmiendo»).',
    'arco.trabajando': 'A ráfagas, como Clawd: el cubo de datos le da una vuelta en 1,5 s (por detrás arriba, por delante abajo) y lo sigue con la mirada; luego el cubo descansa 1 s a su lado y Arco parpadea.',
    'arco.espera': 'Da saltitos en el aire con el bocadillo «!». (La app aún no detecta «te espera» en Antigravity.)',
    'arco.libre': 'Flota y parpadea; la sombra crece al bajar y mengua al subir.',
    'arco.terminado': 'Una vez: sube con ojos ^^ y destellos y vuelve a su altura (el still); después, libre.',
    'arco.limite': 'Caído en el suelo, con las patas aplastadas, propulsores que chisporrotean y pila vacía.',
    'arco.durmiendo': 'Flota más bajo y más despacio, con los ojos cerrados, los propulsores flojos y una «z».',
    'mini.parpadeo': 'Cabecera del panel (11 × 7): parpadea uno de cada 16 pasos.'
  };
  const SALA = { clawd: 'estudio', arco: 'espacio' };
  const FONDO = { light: '#FBF6EC', dark: '#1F1A27' };

  Pagina.registrar({
    id: 'personajes', titulo: 'Personajes y poses',
    nota: 'tamaño real (×2 a 100 %) y ×8 con rejilla, en claro y oscuro; el still va marcado',
    construir(host, ctx) {
      const { Motor, Pagina: Pg } = ctx, D = ctx.datos, P = Motor.P();
      const estaticos = [];       // lienzos pintados aquí que siguen el tema de la página

      /* Fotogramas sueltos: la vista pinta una lista de colocaciones {sprite, x, y} (ancla en x, y). */
      function pintar(cv, lista, w, h, k, tema, rejilla) {
        const img = new ImageData(w, h), px = new Uint32Array(img.data.buffer);
        lista.forEach(c => {
          const S = D.sprites[c.sprite], pal = D.palettes[c.pal || S.palette], x0 = c.x - S.anchor[0], y0 = c.y - S.anchor[1];
          S.rows.forEach((r, j) => {
            for (let i = 0; i < r.length; i++) {
              const ch = r[i], X = x0 + i, Y = y0 + j;
              if (ch === '.' || X < 0 || Y < 0 || X >= w || Y >= h) continue;
              const n = parseInt(Motor.color(pal[ch], tema).slice(1), 16);
              px[Y * w + X] = (0xFF000000 | ((n & 0xFF) << 16) | (n & 0xFF00) | (n >>> 16)) >>> 0;
            }
          });
        });
        cv.width = w * k; cv.height = h * k;
        cv.style.width = Motor.css(w * k) + 'px'; cv.style.height = Motor.css(h * k) + 'px';
        const t = document.createElement('canvas'); t.width = w; t.height = h; t.getContext('2d').putImageData(img, 0, 0);
        const g = cv.getContext('2d'); g.imageSmoothingEnabled = false; g.clearRect(0, 0, cv.width, cv.height);
        g.drawImage(t, 0, 0, w * k, h * k);
        if (rejilla) {
          g.fillStyle = 'rgba(128,128,128,0.35)';
          for (let x = 0; x <= w; x++) g.fillRect(Math.min(x * k, cv.width - 1), 0, 1, cv.height);
          for (let y = 0; y <= h; y++) g.fillRect(0, Math.min(y * k, cv.height - 1), cv.width, 1);
        }
      }
      function estatico(pintarlo) {
        const cv = document.createElement('canvas'); cv.className = 'pixel';
        const e = { cv, pintar: () => pintarlo(cv, Motor.tema()) };
        e.pintar(); estaticos.push(e);
        return cv;
      }
      new MutationObserver(() => estaticos.forEach(e => e.pintar())).observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme'] });

      const caja = (clase, tema, hijo, pie) => {
        const c = Pg.el('figure', 'pers-caja ' + clase);
        if (tema) { c.style.background = FONDO[tema]; c.setAttribute('data-tema', tema); }
        c.appendChild(hijo);
        if (pie) c.appendChild(Pg.el('figcaption')).textContent = pie;
        return c;
      };
      const pasos = l => {           // [0, 1, 2, 5] → «0–2, 5»
        const out = []; let a = l[0], b = l[0];
        for (let i = 1; i <= l.length; i++) {
          if (l[i] === b + 1) { b = l[i]; continue; }
          out.push(a === b ? a : a + (b === a + 1 ? ', ' : '–') + b); a = b = l[i];
        }
        return out.join(', ');
      };
      const seg = Po => (Po.seq.length / Po.fps).toFixed(2).replace(/0$/, '').replace('.', ',') + ' s';

      // Habitación y estado en que se enseña una pose (o null si no va en ninguna habitación).
      function enSala(poseId, oc, est) {
        if (oc && est) {
          const sala = D.rooms[SALA[oc]] ? SALA[oc] : Object.keys(D.rooms).find(r => D.rooms[r].occupant === oc);
          if (!sala) return null;
          if (est === 'durmiendo') return D.rooms[sala].sleeper.layers.length ? null : { sala, estado: () => ({ room: 'durmiendo', slots: [] }) };
          if (est === 'limite') return { sala, estado: () => ({ room: 'limite', slots: [{ state: 'trabajando' }] }) };
          return { sala, estado: () => ({ room: 'activa', slots: [{ state: est, desde: performance.now() }] }) };
        }
        const sala = Object.keys(D.rooms).find(r => D.rooms[r].sleeper.layers.some(L => L.pose === poseId));
        return sala ? { sala, estado: () => ({ room: 'durmiendo', slots: [] }) } : null;
      }

      function tarjeta(poseId, nombre, oc, est) {
        const Po = D.poses[poseId], t = Pg.el('article', 'pers-tarjeta');
        const h = t.appendChild(Pg.el('header', 'pers-cab'));
        h.appendChild(Pg.el('h4')).textContent = nombre;
        h.appendChild(Pg.el('code')).textContent = poseId;
        const fr = [], visto = {};
        Po.seq.forEach((fi, k) => { if (!(fi in visto)) { visto[fi] = fr.length; fr.push({ fi, pasos: [] }); } fr[visto[fi]].pasos.push(k); });
        t.appendChild(Pg.el('p', 'pers-meta')).textContent = Po.fps + ' fps · ' + Po.seq.length + ' pasos (' + seg(Po) + ') · ' + Po.frames.length +
          ' fotogramas · ' + (Po.once ? 'una vez → ' + Po.then : 'en bucle') + ' · still: paso ' + Po.still;
        if (NOTAS[poseId]) t.appendChild(Pg.el('p', 'pers-nota')).textContent = NOTAS[poseId];

        const grande = t.appendChild(Pg.el('div', 'pers-fila'));
        const chica = t.appendChild(Pg.el('div', 'pers-fila'));
        const donde = enSala(poseId, oc, est);
        let sala = null;
        function animar() {
          const desde = performance.now();
          grande.innerHTML = ''; chica.querySelectorAll('.pers-anim').forEach(n => n.remove());
          ['light', 'dark'].forEach(tm => grande.appendChild(caja('pers-anim', tm,
            Motor.lienzoPose(poseId, { P: 4 * P, rejilla: true, tema: tm, desde }), '×' + 4 * P + ' · ' + (tm === 'light' ? 'claro' : 'oscuro'))));
          chica.prepend(...['light', 'dark'].map((tm, i) => caja('pers-anim', tm, Motor.lienzoPose(poseId, { tema: tm, desde }), '×' + P + (i ? '' : ' · real'))));
          if (sala) sala.cambiar(donde.estado());
        }
        animar();
        if (donde) {
          sala = Motor.lienzoSala(donde.sala, donde.estado());
          chica.appendChild(caja('pers-sala', null, sala, 'en ' + donde.sala + ' · ×' + P));
        } else if (!est) chica.appendChild(Pg.el('p', 'pers-nota')).textContent = poseId === 'clawd.cama' ? 'Aún no está en ninguna habitación.' : '';
        if (Po.once) {
          const b = Pg.el('button', 'boton-muestra pers-otra', 'Otra vez'); b.type = 'button'; b.onclick = animar;
          chica.appendChild(b);
        }

        const tira = t.appendChild(Pg.el('div', 'pers-tira'));
        fr.forEach(f => {
          const fijo = Po.seq[Po.still] === f.fi;
          const cv = estatico((c, tm) => pintar(c, Po.frames[f.fi], Po.box[0], Po.box[1], P, tm));
          const cel = caja('pers-foto' + (fijo ? ' pers-still' : ''), null, cv, (fijo ? 'still · ' : '') + 'paso ' + pasos(f.pasos));
          cel.title = 'Fotograma ' + f.fi + ': pasos ' + f.pasos.join(', ');
          tira.appendChild(cel);
        });
        return t;
      }

      const hoja = Pg.el('div', 'hoja pers-hoja');
      function grupo(titulo, nota, tarjetas) {
        const g = hoja.appendChild(Pg.el('section', 'pers-grupo'));
        g.appendChild(Pg.el('h3')).textContent = titulo;
        if (nota) g.appendChild(Pg.el('p', 'pers-nota')).textContent = nota;
        const r = g.appendChild(Pg.el('div', 'pers-rejilla'));
        tarjetas.forEach(x => r.appendChild(x));
        return g;
      }
      const deOcupante = oc => ESTADOS.filter(e => D.occupants[oc].states[e]).map(e =>
        D.occupants[oc].states[e].map(L => tarjeta(L.pose, NOMBRES[e], oc, e))).flat();
      if (D.occupants.clawd) {
        grupo('Clawd en la mesa', 'Caja de 30 × 28 con los pies en el punto del hueco (X, Y). Tablero en Y − 1 e Y; portátil abierto de 10 × 4 en (X − 5, Y − 5) ' +
          'y cerrado de 10 × 2 en (X − 5, Y − 3), delante; la luz de pantalla pinta desde Y − 7 (los brazos).', deOcupante('clawd'));
        if (D.poses['clawd.cama']) grupo('Clawd en la cama', null, [tarjeta('clawd.cama', 'Durmiendo en la cama')]);
      }
      if (D.occupants.arco) grupo('Arco (Antigravity)', 'Caja de 30 × 30 con los pies (flotando en reposo) en el punto del hueco; la sombra cae 3 y 4 filas más abajo. ' +
        'Caben dos en el espacio.', deOcupante('arco'));
      grupo('Mini-Clawd', null, Object.keys(D.poses).filter(id => id.startsWith('mini.')).map(id => tarjeta(id, 'Cabecera')));

      // Paletas iluminadas: Clawd entero con cada una (en la habitación solo se pintan las filas desde litFromY).
      const luces = hoja.appendChild(Pg.el('section', 'pers-grupo'));
      luces.appendChild(Pg.el('h3')).textContent = 'Paletas iluminadas';
      luces.appendChild(Pg.el('p', 'pers-nota')).textContent = 'Clawd con cada paleta, entero para comparar los tonos; en la mesa solo cambian las filas que mira la pantalla.';
      const fl = luces.appendChild(Pg.el('div', 'pers-tira'));
      ['light', 'dark'].forEach(tm => ['clawd', 'clawd.fria', 'clawd.ambar', 'clawd.tenue'].filter(id => D.palettes[id]).forEach(id => {
        const cv = document.createElement('canvas'); cv.className = 'pixel';
        pintar(cv, [{ sprite: 'clawd.base', x: 11, y: 14, pal: id }], 22, 14, 2 * P, tm);
        fl.appendChild(caja('pers-foto', tm, cv, (id === 'clawd' ? 'normal' : id.slice(6)) + ' · ' + (tm === 'light' ? 'claro' : 'oscuro')));
      }));

      // Efectos sueltos, a tamaño real y a ×4P con rejilla.
      const fx = hoja.appendChild(Pg.el('section', 'pers-grupo'));
      fx.appendChild(Pg.el('h3')).textContent = 'Efectos';
      fx.appendChild(Pg.el('p', 'pers-nota')).textContent = 'Cada efecto a tamaño real y a ×' + 4 * P + ' con rejilla, en claro y oscuro.';
      const ft = fx.appendChild(Pg.el('div', 'pers-tira'));
      Object.keys(D.sprites).filter(id => id.startsWith('fx.') || /^arco\.(fuego|chispa|sombra)/.test(id)).forEach(id => {
        const S = D.sprites[id], w = S.rows[0].length, h = S.rows.length, cel = Pg.el('figure', 'pers-efecto');
        ['light', 'dark'].forEach(tm => {
          const par = Pg.el('div', 'pers-par'); par.style.background = FONDO[tm];
          [P, 4 * P].forEach(k => {
            const cv = document.createElement('canvas'); cv.className = 'pixel';
            pintar(cv, [{ sprite: id, x: S.anchor[0], y: S.anchor[1] }], w, h, k, tm, k > P);
            par.appendChild(cv);
          });
          cel.appendChild(par);
        });
        cel.appendChild(Pg.el('figcaption')).textContent = id + ' · ' + w + ' × ' + h;
        ft.appendChild(cel);
      });
      host.appendChild(hoja);
    }
  });
})();
