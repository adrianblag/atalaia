/* Dueño: bandeja.
 * Vista «bandeja»: los iconos de la bandeja de Windows 11.
 *   1. La barra de tareas simulada (clara y oscura) a 100, 125, 150 y 175 %: flecha de
 *      iconos ocultos, el icono, wifi y sonido, en píxeles físicos (como los vería Windows).
 *   2. Cada tamaño × barra × estado a tamaño real (un píxel del icono = un píxel físico).
 *   3. Los dibujados ampliados ×8 con rejilla, animados.
 *   4. Los fotogramas de «trabajando» y «te espera» (×4), con su secuencia.
 * Todo se mide en píxeles físicos y se pasa a px de CSS con el devicePixelRatio real, así
 * que una captura con --force-device-scale-factor sigue viendo cada píxel del icono entero.
 */
'use strict';
(() => {
  const NOMBRE = { reposo: 'reposo', trabajando: 'trabajando', espera: 'te espera', limite: 'límite', terminado: 'terminado (opcional)' };
  const ESCALAS = [1, 1.25, 1.5, 1.75];
  const BARRA = { claro: 'Barra clara', oscuro: 'Barra oscura' };

  // Cambios de imagen por segundo de una pose en bucle (cada uno, una llamada a Shell_NotifyIcon).
  function cambios(Po) {
    const n = Po.seq.length;
    let c = 0; for (let k = 0; k < n; k++) if (Po.seq[k] !== Po.seq[(k + n - 1) % n]) c++;
    return c * Po.fps / n;
  }
  const num = (v, d) => v.toFixed(d).replace('.', ',');

  // Glifos de sistema de la barra (al estilo de Segoe Fluent Icons), en una caja de 16 × 16.
  const GLIFOS = {
    flecha: '<path d="M3.5 10.5 8 6l4.5 4.5" fill="none" stroke="currentColor" stroke-width="1.1" stroke-linecap="round" stroke-linejoin="round"/>',
    wifi: '<path d="M1.6 6.6a9 9 0 0 1 12.8 0M3.7 8.8a6 6 0 0 1 8.6 0M5.9 11a3 3 0 0 1 4.2 0" fill="none" stroke="currentColor" stroke-width="1.1" stroke-linecap="round"/><circle cx="8" cy="13.1" r="0.95" fill="currentColor"/>',
    sonido: '<path d="M2.5 6h2.2L8 3.2v9.6L4.7 10H2.5z" fill="none" stroke="currentColor" stroke-width="1.05" stroke-linejoin="round"/><path d="M10.3 6a2.8 2.8 0 0 1 0 4M12 4.4a5.2 5.2 0 0 1 0 7.2" fill="none" stroke="currentColor" stroke-width="1.05" stroke-linecap="round"/>'
  };

  Pagina.registrar({
    id: 'bandeja', titulo: 'Iconos de la bandeja',
    nota: 'barra de tareas a 100-175 %, tamaño real, ×8 con rejilla y fotogramas',
    construir(host, ctx) {
      const { Motor, Pagina: Pg } = ctx, D = ctx.datos, T = D.tray;
      const dpr = window.devicePixelRatio || 1, css = f => f / dpr + 'px';   // píxeles físicos → px de CSS
      const estados = T.states.concat(T.optionalStates);
      const tema = b => (b === 'oscuro' ? 'dark' : 'light');
      const pose = (n, b, e) => D.poses[T.icons[n][b][e]];
      const titulo = (t, p) => { host.appendChild(Pg.el('h3', 'bandeja-titulo', t)); if (p) host.appendChild(Pg.el('p', 'pie bandeja-nota', p)); };

      /* 1. Barra de tareas de Windows 11 simulada (medidas de la barra en DIP × escala). */
      function tira(escala, barra, estado) {
        const n = Math.round(16 * escala), alto = Math.round(48 * escala), ancho = Math.round(124 * escala);
        const t = Pg.el('div', 'bandeja-tira bandeja-tira-' + barra);
        t.style.width = css(ancho); t.style.height = css(alto);
        const poner = (nodo, cx) => {   // centrado en cx DIP, en un píxel físico entero
          const x = Math.round(cx * escala) - (n >> 1), y = (alto - n) >> 1;
          nodo.style.left = css(x); nodo.style.top = css(y); t.appendChild(nodo); return nodo;
        };
        const glifo = g => {
          const s = Pg.el('span', 'bandeja-glifo', '<svg viewBox="0 0 16 16" width="100%" height="100%" aria-hidden="true">' + GLIFOS[g] + '</svg>');
          s.style.width = css(n); s.style.height = css(n); return s;
        };
        poner(glifo('flecha'), 16);
        const hueco = Pg.el('span', 'bandeja-hueco');    // el rectángulo de «pasar el ratón» de Windows 11
        const hx = Math.round(30 * escala), hy = Math.round(4 * escala);
        hueco.style.left = css(hx); hueco.style.top = css(hy);
        hueco.style.width = css(Math.round(58 * escala) - hx); hueco.style.height = css(alto - 2 * hy);
        hueco.style.borderRadius = css(Math.round(4 * escala));
        t.appendChild(hueco);
        poner(Motor.lienzoIcono(n, barra, estado, { escala: dpr }), 44);
        poner(glifo('wifi'), 82);
        poner(glifo('sonido'), 106);
        t.title = NOMBRE[estado] + ' · ' + Math.round(escala * 100) + ' % · icono de ' + n + ' px';
        return t;
      }
      titulo('Barra de tareas de Windows 11 (simulada)', 'Cada barra a su escala real: el icono de ' +
        ESCALAS.map(e => Math.round(16 * e)).join(', ') + ' px junto a la flecha de iconos ocultos, el wifi y el sonido. ' +
        'Al pasar el ratón sale el rectángulo de Windows 11.');
      T.bars.forEach(b => {
        const hoja = Pg.el('div', 'hoja desplaza bandeja-hoja'), tabla = Pg.el('table', 'muestras');
        const cab = Pg.el('tr', null, '<th>' + BARRA[b] + '</th>');
        ESCALAS.forEach(e => cab.appendChild(Pg.el('th', null, Math.round(e * 100) + ' % · ' + Math.round(16 * e) + ' px')));
        tabla.appendChild(cab);
        estados.forEach(e => {
          const tr = Pg.el('tr', null, '<th scope="row">' + NOMBRE[e] + '</th>');
          ESCALAS.forEach(s => { const td = Pg.el('td'); td.appendChild(tira(s, b, e)); tr.appendChild(td); });
          tabla.appendChild(tr);
        });
        hoja.appendChild(tabla); host.appendChild(hoja);
      });

      /* 2. Cada tamaño × barra × estado a tamaño real. */
      const tamanos = T.drawn.concat(T.derived.map(d => d.size)).sort((a, b) => a - b);
      titulo('A tamaño real', 'Un píxel del icono = un píxel físico. 36 = 32 con 2 px de margen; 40 y 48 = 20 y 24 al doble. ' +
        'Bajo cada estado, los cambios de imagen por segundo (llamadas a Shell_NotifyIcon). * terminado es opcional.');
      {
        const hoja = Pg.el('div', 'hoja desplaza bandeja-hoja'), tabla = Pg.el('table', 'muestras bandeja-real');
        const cab = Pg.el('tr', null, '<th></th>');
        const corte = (b, e) => b !== T.bars[0] && e === estados[0] ? 'bandeja-corte' : null;
        T.bars.forEach(b => estados.forEach(e => {
          const Po = pose(16, b, e);
          cab.appendChild(Pg.el('th', corte(b, e), (b === 'claro' ? 'clara' : 'oscura') + '<br>' + NOMBRE[e].replace(' (opcional)', '*') +
            '<br><span class="bandeja-ritmo">' + (Po.seq.length > 1 ? num(cambios(Po), 1) + '/s' : 'quieto') + '</span>'));
        }));
        tabla.appendChild(cab);
        tamanos.forEach(n => {
          const dv = T.derived.find(d => d.size === n);
          const tr = Pg.el('tr', null, '<th scope="row">' + n + ' px' + (dv ? '<br><span class="bandeja-ritmo">de ' + dv.from + (dv.scale > 1 ? ' ×' + dv.scale : ' + ' + dv.pad + ' px') + '</span>' : '') + '</th>');
          T.bars.forEach(b => estados.forEach(e => {
            const td = Pg.el('td', corte(b, e)), caja = Pg.el('div', 'bandeja-celda bandeja-celda-' + b);
            caja.appendChild(Motor.lienzoIcono(n, b, e, { escala: dpr }));
            td.appendChild(caja); tr.appendChild(td);
          }));
          tabla.appendChild(tr);
        });
        hoja.appendChild(tabla); host.appendChild(hoja);
      }

      /* 3. Los dibujados a ×8 con rejilla (animados). */
      titulo('Ampliados ×8 con rejilla', 'Los cinco tamaños dibujados a mano. Barra clara: con contorno. Barra oscura: 16 px «plano» ' +
        '(sin el contorno que da a la barra); 20-32 «pegatina» (borde claro de 1 px).');
      T.bars.forEach(b => {
        const hoja = Pg.el('div', 'hoja desplaza bandeja-hoja'), tabla = Pg.el('table', 'muestras');
        const cab = Pg.el('tr', null, '<th>' + BARRA[b] + '</th>');
        T.drawn.forEach(n => cab.appendChild(Pg.el('th', null, n + ' px · ' + Math.round(n / 16 * 100) + ' %')));
        tabla.appendChild(cab);
        estados.forEach(e => {
          const tr = Pg.el('tr', null, '<th scope="row">' + NOMBRE[e] + '</th>');
          T.drawn.forEach(n => {
            const td = Pg.el('td'), caja = Pg.el('div', 'bandeja-celda bandeja-celda-' + b + ' bandeja-lupa');
            caja.appendChild(Motor.lienzoPose(T.icons[n][b][e], { P: 8, rejilla: true, tema: tema(b), escala: dpr }));
            td.appendChild(caja); tr.appendChild(td);
          });
          tabla.appendChild(tr);
        });
        hoja.appendChild(tabla); host.appendChild(hoja);
      });

      /* 4. Fotogramas de los estados que se mueven (×4), sin animar. */
      function fotograma(Po, i, n, b, k) {
        const cv = document.createElement('canvas'), g = cv.getContext('2d');
        cv.width = cv.height = n * k; cv.className = 'pixel'; cv.style.width = cv.style.height = css(n * k);
        Po.frames[i].forEach(c => {
          const S = D.sprites[c.sprite], pal = D.palettes[S.palette];
          S.rows.forEach((r, y) => { for (let x = 0; x < r.length; x++) {
            if (r[x] === '.') continue;
            g.fillStyle = Motor.color(pal[r[x]], tema(b));
            g.fillRect((c.x - S.anchor[0] + x) * k, (c.y - S.anchor[1] + y) * k, k, k);
          } });
        });
        return cv;
      }
      // Secuencia legible: «0 1 0 1 2×14» (índices de fotograma y repeticiones seguidas).
      const secuencia = Po => { const out = []; Po.seq.forEach(i => { const u = out[out.length - 1]; if (u && u[0] === i) u[1]++; else out.push([i, 1]); });
        return out.map(([i, r]) => i + (r > 1 ? '×' + r : '')).join(' '); };
      titulo('Fotogramas', 'Los fotogramas distintos de los estados que se mueven, a ×4, y su secuencia a ' +
        pose(16, 'claro', 'trabajando').fps + ' pasos por segundo (el número es el fotograma; ×n, los pasos que dura). Lo demás está quieto.');
      T.bars.forEach(b => {
        const hoja = Pg.el('div', 'hoja desplaza bandeja-hoja'), tabla = Pg.el('table', 'muestras');
        tabla.appendChild(Pg.el('tr', null, '<th>' + BARRA[b] + '</th><th>trabajando</th><th>te espera</th>'));
        T.drawn.forEach(n => {
          const tr = Pg.el('tr', null, '<th scope="row">' + n + ' px</th>');
          ['trabajando', 'espera'].forEach(e => {
            const Po = pose(n, b, e), td = Pg.el('td'), fila = Pg.el('div', 'bandeja-fotos');
            Po.frames.forEach((_, i) => {
              const f = Pg.el('figure', 'bandeja-celda bandeja-celda-' + b);
              f.appendChild(fotograma(Po, i, n, b, 4)); f.appendChild(Pg.el('figcaption', null, String(i))); fila.appendChild(f);
            });
            td.appendChild(fila);
            td.appendChild(Pg.el('div', 'bandeja-ritmo', secuencia(Po) + ' · still ' + Po.still + ' · ' + num(cambios(Po), 2) + ' cambios/s'));
            tr.appendChild(td);
          });
          tabla.appendChild(tr);
        });
        hoja.appendChild(tabla); host.appendChild(hoja);
      });
      host.appendChild(Pg.el('p', 'pie', 'Escala de la página ' + Math.round(ctx.escala * 100) + ' % (devicePixelRatio ' + num(dpr, 2) +
        '). El estado del icono lo decide la app: te espera > límite > trabajando > terminado (si está activado) > reposo.'));
    }
  });
})();
