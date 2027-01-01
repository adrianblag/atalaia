'use strict';
/* Dueño: mascotas.
 *
 * El taller de las mascotas: de un dibujo base y unos parches (src/mascotas.js) salen todas las poses del vigía, la
 * miniatura de la cabecera y los iconos de la bandeja, con o sin el gorro de la época. Sin dependencias y sin estado:
 * lo usan gen.js (que comprueba todas las mascotas), la aldea del boceto (design/ventana, a través de base/armar.js) y
 * el muestrario (design/mascotas). La app hace lo mismo en src/Atalaia/Mascotas/Taller.cs, y las pruebas comparan los
 * dos píxel a píxel: un cambio aquí se hace también allí.
 *
 * Una figura (ESQUEMA §17) lleva filas de caracteres sin contorno. Un parche es {x, y, rows} en coordenadas del dibujo
 * base (puede salirse de él, hasta MARGEN píxeles): un carácter pinta, «.» borra y el espacio deja lo que había.
 */
const Taller = (() => {
  const MARGEN = 10;
  const POSES = ['base', 'parpadeo', 'respira', 'brazoMedio', 'brazoArriba', 'feliz', 'mesa0', 'mesa1', 'cansado0', 'cansado1'];
  // Cada pose: los ojos, el brazo, cuántas filas encoge y si se le apaga la luz (la del faro y la de la luciérnaga, al dormir).
  const RECETA = {
    base: {}, parpadeo: { ojos: 'closed' }, respira: { encoge: 1 }, brazoMedio: { brazo: 'half' }, brazoArriba: { brazo: 'up' }, feliz: { ojos: 'happy' },
    mesa0: { ojos: 'closed', encoge: 2, apaga: true }, mesa1: { ojos: 'closed', encoge: 1, apaga: true }, cansado0: { ojos: 'tired', encoge: 1 }, cansado1: { ojos: 'tired', encoge: 2 }
  };
  // Las variantes del icono (las de src/bandeja.js): los ojos y lo que sube o baja al moverse.
  const CARAS = { base: null, cerrados: 'closed', cansados: 'tired', felices: 'happy', tecleoI: null, tecleoD: null, saludo: null };

  const VECINOS = [[1, 0], [-1, 0], [0, 1], [0, -1]];
  const vacia = (w, h) => Array.from({ length: h }, () => Array(w).fill('.'));
  const lleno = (g, x, y) => y >= 0 && y < g.length && x >= 0 && x < g[0].length && g[y][x] !== '.';
  // Pone unos parches; con «debajo», solo donde no hay nada.
  function parchear(g, lista, debajo) {
    for (const p of lista || []) p.rows.forEach((r, j) => { for (let i = 0; i < r.length; i++) {
      const c = r[i], X = p.x + i + MARGEN, Y = p.y + j + MARGEN; if (c === ' ' || (debajo && g[Y][X] !== '.')) continue; g[Y][X] = c;
    } });
  }
  function contorno(g, c) { const s = g.map(r => r.slice()); g.forEach((r, y) => r.forEach((k, x) => { if (k === '.' && VECINOS.some(([a, b]) => lleno(g, x + a, y + b))) s[y][x] = c; })); return s; }
  // La caja de lo pintado: [x0, y0, x1, y1], inclusiva.
  function caja(g) { let a = [Infinity, Infinity, -1, -1]; g.forEach((r, y) => r.forEach((c, x) => { if (c !== '.') a = [Math.min(a[0], x), Math.min(a[1], y), Math.max(a[2], x), Math.max(a[3], y)]; })); return a; }
  const recorte = (g, [x0, y0, x1, y1]) => g.slice(y0, y1 + 1).map(r => r.slice(x0, x1 + 1).join(''));

  /* El dibujo con sus parches, sin contorno, en una rejilla con MARGEN por cada lado. D es la figura o su «mini».
   * Orden: el brazo, lo de detrás, lo de encima (el sombrero propio, que cede el sitio al gorro), la cara, lo de delante
   * (gafas) y el gorro. Al encoger se quitan filas por el talle y el cuerpo baja. */
  function montar(D, receta, epoca) {
    const gorro = epoca && D.hats[epoca], g = vacia(D.rows[0].length + 2 * MARGEN, D.rows.length + 2 * MARGEN);
    // Una pose con su propio dibujo (las de Clawd): ya trae la cara y el cuerpo; el gorro baja lo que baja la cabeza
    if (receta.propia) { parchear(g, [{ x: 0, y: 0, rows: receta.propia.rows }]); if (gorro) parchear(g, gorro.map(p => ({ x: p.x, y: p.y + receta.propia.drop, rows: p.rows }))); return g; }
    parchear(g, [{ x: 0, y: 0, rows: D.rows }]); if (receta.brazo) parchear(g, D.arms[receta.brazo]); parchear(g, D.behind, true); if (!gorro) parchear(g, D.over);
    if (receta.ojos) parchear(g, D.eyes[receta.ojos]); if (receta.gesto) parchear(g, D.moves[receta.gesto]);
    parchear(g, D.front); if (gorro) parchear(g, gorro);
    if (receta.recorta) parchear(g, D.icon);
    for (let i = 0; i < (receta.encoge || 0); i++) { g.splice(D.waist + MARGEN, 1); g.unshift(Array(g[0].length).fill('.')); }
    if (receta.apaga && D.off) g.forEach(r => r.forEach((c, x) => { if (D.off[c]) r[x] = D.off[c]; }));
    return g;
  }

  /* Una pose del vigía con su contorno: {rows, anchor}; el ancla, en los pies y en el centro del dibujo base. */
  function pose(F, nombre, epoca) {
    const receta = F.drawn && F.drawn[nombre] ? { propia: F.drawn[nombre] } : RECETA[nombre], g = contorno(montar(F, receta, epoca), 'o'), c = caja(g), pies = F.rows.length + MARGEN + 1;
    return { rows: recorte(g, [c[0], c[1], c[2], Math.min(c[3], pies - 1)]), anchor: [(F.rows[0].length >> 1) + MARGEN - c[0], pies - c[1]] };
  }
  /* La miniatura de la cabecera, con contorno: {rows, anchor}; «cierra», parpadeando. El ancla, abajo a la izquierda. */
  function mini(F, cierra, epoca) {
    const M = F.mini, g = contorno(montar(M, { ojos: cierra ? 'closed' : null }, epoca), 'o'), c = caja(g);
    return { rows: recorte(g, c), anchor: [c[0] - MARGEN + 1, M.rows.length + MARGEN + 1 - c[1]] };
  }

  /* ── el personaje a medida ──
   * De las piezas (mascots.builder) y una elección {skin, hair, hairColor, …} sale una figura como las demás, y sus
   * colores: {figure, colors: {letra: '#RRGGBB'}}. El sombrero decide cuánto pelo se ve; la ropa, si la manga es tela. */
  function armar(B, e) {
    const op = a => B.slots[a].options[e[a]], visto = op('hat').shows, mangas = op('top').sleeves, colors = Object.assign({}, B.inks);
    const juntar = (base, de) => {
      const g = base.rows.map(r => [...r]), D = Object.assign({}, base, { behind: [], over: [], front: [] });
      B.layers.forEach(a => {
        const d = de(op(a)); if (a === 'hair' && visto === 'none') return;
        (d.body || []).forEach(q => q.rows.forEach((r, j) => [...r].forEach((c, i) => { if (c !== ' ') g[q.y + j][q.x + i] = c; })));
        D.behind.push(...d.behind || []); D.front.push(...d.front || []); if (a !== 'hair' || visto === 'all') D.over.push(...d.crown || []);
      });
      D.rows = g.map(r => r.join('')); return D;
    };
    Object.keys(B.ramps).forEach(k => { const gama = B.colors[k][e[k === 'skin' ? k : k + 'Color']]; [...B.ramps[k]].forEach((c, i) => { colors[c] = gama[i]; }); });
    Object.keys(mangas).forEach(c => { colors[c] = colors[mangas[c]]; });
    return { figure: Object.assign(juntar(B.body, o => o), { mini: juntar(B.body.mini, o => o.mini) }), colors };
  }

  /* Quién hace la guardia: {figure, colors}. «quien» es una de mascots.order; «medida», el personaje de «eleccion». */
  function elegir(datos, quien, eleccion) {
    const M = datos.mascots, dia = id => Object.fromEntries(Object.entries(datos.palettes[id]).map(([c, v]) => [c, v[0]])), F = M.figures[quien];
    const R = F ? { figure: F, colors: dia(F.palette) } : armar(M.builder, M.builder.presets[quien] || eleccion);
    return { figure: R.figure, colors: Object.assign({}, dia(M.hat), R.colors) };
  }

  /* ── colores ── */
  const canal = (c, i) => parseInt(c.slice(1 + 2 * i, 3 + 2 * i), 16);
  const lineal = v => { v /= 255; return v <= 0.04045 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); };
  const luz = c => 0.2126 * lineal(canal(c, 0)) + 0.7152 * lineal(canal(c, 1)) + 0.0722 * lineal(canal(c, 2));
  const contraste = (a, b) => { const x = luz(a), y = luz(b); return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05); };
  // Un color llevado hacia el blanco, de 16 en 16 partes, hasta que se vea sobre el fondo (3:1).
  function aclarar(c, fondo) {
    for (let k = 0; k <= 16; k++) { const q = '#' + [0, 1, 2].map(i => { const v = canal(c, i); return (v + Math.floor((255 - v) * k / 16)).toString(16).padStart(2, '0'); }).join('').toUpperCase(); if (contraste(q, fondo) >= 3) return q; }
    return '#FFFFFF';
  }

  /* ── el icono de la bandeja ──
   * La mascota se pone en el sitio del Clawd de src/bandeja.js: los avisos, los puntos, el destello y los tiempos son los
   * suyos. A 16 px va la mini y a 32, la mini ×2; a 20, 24 y 28, el dibujo entero; una figura puede traer el suyo para
   * cualquiera de esos cuatro tamaños (sizes). 36 sale del de 32, y 40 y 48, de los de 20 y 24 ×2.
   * Con algo que decir, se agacha lo justo para que el aviso no le tape los ojos (lo que no cabe se corta por abajo).
   * Barra clara: con contorno. Barra oscura: sin él, y el canto que se perdería contra la barra, aclarado. Clawd, que tiene
   * su propio dibujo y sus gestos en cada tamaño (moves), se queda como es: en la barra oscura, desde 20 px, contorno y una
   * línea clara alrededor. */
  const BASES = { 16: [16, 1, 0], 20: [20, 1, 0], 24: [24, 1, 0], 28: [28, 1, 0], 32: [32, 1, 0], 36: [32, 1, 2], 40: [20, 2, 0], 48: [24, 2, 0] };
  // Lo que se dibuja en cada tamaño: {D, k}; k = 2, la mini y los avisos de 16 px al doble.
  const talla = (F, N) => (F.sizes && F.sizes[N] ? { D: F.sizes[N], k: 1 } : N === 16 ? { D: F.mini, k: 1 } : N === 32 ? { D: F.mini, k: 2 } : { D: F, k: 1 });
  // El dibujo del icono, sin contorno: {rows, ojos}, con la fila de arriba de los ojos dentro de «rows».
  function busto(D, variante, epoca, dormida) {
    const g = montar(D, { ojos: CARAS[variante], gesto: D.moves && D.moves[variante] ? variante : null, apaga: dormida, recorta: true }, epoca), c = caja(g);
    return { rows: recorte(g, c), ojos: Math.min(...D.eyes.closed.map(p => p.y)) + MARGEN - c[1] };
  }
  /* N × N colores ('#RRGGBB' o null), de arriba abajo. Con datos = el contrato, pal = los colores de la figura
   * {carácter: '#RRGGBB'}, N = 16, 20, 24, 28 o 32, barra 'claro' u 'oscuro', i = el fotograma de la pose. */
  function icono(datos, F, pal, N, barra, estado, i, epoca) {
    const { D, k } = talla(F, N); if (k === 1) return pintar(datos, D, pal, N, barra, estado, i, epoca);
    const g = pintar(datos, D, pal, N / k, barra, estado, i, epoca), out = []; for (let y = 0; y < N; y++) out.push(Array.from({ length: N }, (_, x) => g[Math.floor(y / k)][Math.floor(x / k)])); return out;
  }
  function pintar(datos, D, pal, N, barra, estado, i, epoca) {
    const T = datos.tray, PB = datos.palettes.bandeja, propia = !!D.moves, claro = barra === 'claro', pegatina = !claro && propia && N > 16, conBorde = claro || pegatina;
    const capas = datos.poses[T.icons[N][pegatina ? 'oscuro' : 'claro'][estado]].frames[i].filter(c => c.sprite.split('.')[2] !== 'borde').map(c => { const s = datos.sprites[c.sprite]; return { id: c.sprite.split('.')[2], v: c.sprite.split('.')[3], x: c.x - s.anchor[0], y: c.y - s.anchor[1], rows: s.rows }; });
    const ella = capas.find(c => c.id === 'clawd'), avisos = capas.filter(c => c.id !== 'clawd');
    if (!propia) avisos.forEach(c => { if (c.id === 'punto') c.y = 0; });   // los puntos, arriba del todo: ella es más alta que Clawd
    const B = busto(D, ella.v, epoca, estado === 'reposo'), m = conBorde || propia ? 1 : 0, h = B.rows.length + 2 * m, w = B.rows[0].length + 2 * m;
    // Hasta dónde baja lo de arriba: los puntos no la tocan; la insignia y la señal le pueden tapar la frente, pero no los ojos.
    const techo = avisos.reduce((t, c) => Math.max(t, c.id === 'punto' ? c.y + c.rows.length + (claro ? 0 : 1) : c.id === 'chispa' ? 0 : c.y + c.rows.length - B.ojos - m), 0);
    const mueve = propia ? 0 : ella.v === 'tecleoI' ? 1 : ella.v === 'base' && estado === 'espera' ? -1 : 0;   // sin gestos propios, cabecea y da saltitos
    const x0 = Math.floor((N - w) / 2), y0 = (propia && !epoca ? N - h - (pegatina ? 1 : 0) : Math.max(N - h - (pegatina ? 1 : 0), techo)) + mueve, g = vacia(N, N);
    B.rows.forEach((r, j) => { for (let k = 0; k < r.length; k++) { const X = x0 + m + k, Y = y0 + m + j; if (r[k] !== '.' && X >= m && X < N - m && Y >= 0 && Y < N - m) g[Y][X] = r[k]; } });
    const figura = conBorde || propia ? contorno(g, 'o') : g, out = figura.map(r => r.map(c => (c === '.' ? null : pal[c])));
    // Los avisos, encima; en la barra oscura, sin el contorno que da a la barra (o con todo, y una línea clara alrededor)
    const av = vacia(N, N), linea = vacia(N, N);
    avisos.forEach(c => c.rows.forEach((r, j) => { for (let k = 0; k < r.length; k++) if (r[k] !== '.' && c.x + k >= 0 && c.x + k < N && c.y + j < N) { av[c.y + j][c.x + k] = r[k]; if (c.id === 'insignia' || c.id === 'pausa') linea[c.y + j][c.x + k] = '1'; } }));
    const hay = (x, y) => lleno(av, x, y) || lleno(figura, x, y);
    if (!conBorde) {
      for (let cambia = true; cambia;) {
        cambia = false; const q = []; av.forEach((r, y) => r.forEach((c, x) => { if ((c === 'K' || c === 'X' || (c === '.' && figura[y][x] === 'o' && propia)) && VECINOS.some(([a, b]) => !hay(x + a, y + b))) q.push([x, y]); }));
        q.forEach(([x, y]) => { av[y][x] = '.'; figura[y][x] = '.'; out[y][x] = null; cambia = true; });
      }
      figura.forEach((r, y) => r.forEach((c, x) => { if (c !== '.' && av[y][x] === '.' && VECINOS.some(([a, b]) => !hay(x + a, y + b))) out[y][x] = aclarar(out[y][x], T.barColors.oscuro); }));
    }
    if (pegatina) figura.forEach((r, y) => r.forEach((c, x) => { if (!hay(x, y) && VECINOS.some(([a, b]) => lleno(figura, x + a, y + b) || lleno(linea, x + a, y + b))) out[y][x] = PB.L[0]; }));
    av.forEach((r, y) => r.forEach((c, x) => { if (c !== '.') { const p = PB[c]; out[y][x] = claro || p.length < 2 ? p[0] : p[1]; } }));
    return out;
  }

  return { MARGEN, POSES, BASES, montar, pose, mini, armar, elegir, icono, contraste, aclarar };
})();
if (typeof module !== 'undefined') module.exports = Taller;
