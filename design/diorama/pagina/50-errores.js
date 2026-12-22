/* Dueño: panel.
 * Vista «errores»: las tarjetas del panel cuando algo falla, en un panel con las tres.
 *   Uso no disponible: barras vacías y «—», y una línea tenue con el motivo en el tooltip.
 *   Dato viejo (más de 2-3 min): las últimas cifras y «Actualizado hace 25 min» en ámbar, solo en la tarjeta afectada.
 *   Sin sesión de uso: el inicio de sesión de Claude Code del widget falta o ha caducado; botón «Iniciar sesión». */
'use strict';
(() => {
  Pagina.registrar({
    id: 'errores', titulo: 'Tarjetas con errores', nota: 'uso no disponible · dato viejo · sin sesión para leer el uso',
    construir(host, ctx) {
      const caja = ctx.Pagina.el('div', 'escena-panel');
      host.appendChild(caja);
      Panel.construir(caja, { cuentas: Panel.cuentas('errores') });
    }
  });
})();
