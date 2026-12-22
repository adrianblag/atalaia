/* Dueño: panel.
 * Vista «escalas»: el mismo panel a 100, 125, 150 y 175 %. Cada copia se amplía con zoom,
 * redondea sus medidas a píxeles físicos enteros y pinta su pixel art con P = redondear(2 × escala):
 * 2, 3, 3 y 4. Con DPR 1, cada copia se ve con sus píxeles físicos reales.
 * Debajo de cada copia, lo medido en DIP: escena (56 × P / escala: 112, 134,4, 112 y 128),
 * columna de datos, alto del panel (máximo panel-alto-max), el alto con una línea de aviso en cada tarjeta, si la
 * cabecera cabe en el peor caso (dos esperas y dos límites) y si algún texto de la interfaz sale cortado. */
'use strict';
(() => {
  // Textos de la interfaz que nunca se pueden cortar (los títulos de sesión sí, con elipsis y tooltip).
  const NO_CORTAR = '.acc, .p-head h3, .pildora span, .chip span, .ind, .linea, .lab, .val b, .rs, .nota-uso, .aviso span, .tm, .bprim';
  const dec = n => (Math.round(n * 10) / 10).toLocaleString('es-ES');
  function medir(p, s, M) {
    const z = s / M.escala, dip = r => r / z;
    const esc = p.querySelector('.dio canvas').getBoundingClientRect(), info = p.querySelector('.info').getBoundingClientRect();
    const lista = p.querySelector('.cards'), alto = dip(p.getBoundingClientRect().height + (lista.scrollHeight - lista.clientHeight) * z);
    const cortados = [...p.querySelectorAll(NO_CORTAR)].filter(e => e.scrollWidth > e.clientWidth + 0.5)
      .map(e => '«' + (e.textContent.trim() || e.className) + '»');
    return { escena: dec(dip(esc.width)) + ' × ' + dec(dip(esc.height)), info: dec(dip(info.width)), alto, desborda: lista.scrollHeight > lista.clientHeight + 0.5, cortados };
  }
  // Casos que no salen en la URL: el peor de la cabecera y una línea de aviso en cada tarjeta.
  function casos(s, M, Pg, host) {
    const z = s / M.escala, S = M.datos.tokens.sizes, caja = Pg.el('div', 'escalas-prueba');
    host.appendChild(caja);
    const L = Panel.cuentas('limite');
    L[3].sesiones.push({ titulo: 'Otra pregunta', estado: 'espera', hace: 1, pide: 'pregunta' });
    L[2].limite = { corto: 'lun 10:00', exacto: 'el lunes 7 de diciembre a las 10:00' };
    const a = Panel.construir(caja, { escala: s, cuentas: L });
    const fuera = (a.querySelector('.p-head .ibtn').getBoundingClientRect().right - a.getBoundingClientRect().right) / z + S['cabecera-relleno-derecha'];
    const A = Panel.cuentas('normal'); A.forEach(c => { c.error = { tipo: 'viejo', texto: 'Actualizado hace 25 min', motivo: '' }; });
    const b = Panel.construir(caja, { escala: s, cuentas: A }), lb = b.querySelector('.cards');
    const avisos = (b.getBoundingClientRect().height + (lb.scrollHeight - lb.clientHeight) * z) / z;
    caja.remove();
    return { fuera, avisos };
  }
  Pagina.registrar({
    id: 'escalas', titulo: 'Panel a cada escala', nota: 'P = 2, 3, 3 y 4 · medidas en DIP de cada copia',
    construir(host, ctx) {
      const { Motor, Pagina: Pg } = ctx;
      const fila = Pg.el('div', 'escalas-fila');
      host.appendChild(fila);
      [1, 1.25, 1.5, 1.75].forEach(s => {
        const col = Pg.el('div', 'escalas-col'), cab = Pg.el('p', 'escalas-cab', '<b>' + Math.round(s * 100) + ' %</b> · P = ' + Motor.P(s));
        col.appendChild(cab);
        fila.appendChild(col);
        const p = Panel.construir(col, { escala: s });
        const max = Motor.datos.tokens.sizes['panel-alto-max'], m = medir(p, s, Motor), x = casos(s, Motor, Pg, col);
        const ok = !m.cortados.length && !m.desborda && m.alto <= max + 0.5 && x.fuera <= 0.5 && x.avisos <= max + 0.5;
        const pie = Pg.el('ul', 'escalas-medidas' + (ok ? '' : ' mal'));
        [['escena', m.escena], ['columna de datos', m.info], ['alto del panel (sin límite)', dec(m.alto) + (m.desborda ? ' · pasa de ' + max + ': la lista se desplaza' : '')],
          ['alto con un aviso por tarjeta', dec(x.avisos) + (x.avisos > max + 0.5 ? ' · pasa de ' + max : '')],
          ['cabecera con 2 esperas y 2 límites', x.fuera <= 0.5 ? 'cabe' : 'se sale ' + dec(x.fuera) + ' DIP'],
          ['texto cortado', m.cortados.length ? m.cortados.join(', ') : 'ninguno']].forEach(([k, v]) => {
          const li = Pg.el('li', null, '<span></span><b></b>');
          li.firstChild.textContent = k; li.lastChild.textContent = v;
          pie.appendChild(li);
        });
        col.insertBefore(pie, p);   // arriba: siempre a la vista, aunque la copia sea alta
      });
    }
  });
})();
