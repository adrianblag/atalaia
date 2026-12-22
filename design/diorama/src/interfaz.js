'use strict';
/* Dueño: panel.
 *
 * Interfaz del panel: glifos (monocromos, donde «#» toma el color del texto, o de
 * color con paleta) y tokens: colores en claro y oscuro (opacos: el panel no lleva
 * transparencia), tipografía por función y medidas. La página genera sus variables
 * CSS desde aquí y WPF generará sus diccionarios (ESQUEMA §12-§13).
 *
 * Medidas, en dos clases:
 *   sizes   DIP a 100 %. A cada escala, cada medida se redondea a píxeles físicos enteros
 *           con los medios hacia arriba (round(v × escala) px): en la página lo hace
 *           Panel.construir en cada copia; en WPF, un diccionario de medidas por escala con
 *           MidpointRounding.AwayFromZero. Así ningún borde cae entre píxeles.
 *   pixels  unidades P (n × P píxeles físicos): el pixel art del panel (marcos
 *           escalonados, repisa, fichas, barras), nítido y alineado con las escenas.
 */
const U = require('./util');

const PREFIJOS = ['glifo'];

/* ───────────── glifos monocromos ───────────── */
const MONO = {
  // Cabecera, tarjeta y menús (pantallas usa chevron y terminal en los suyos).
  engranaje: ['....#....', '.#.###.#.', '..#####..', '.##...##.', '###...###', '.##...##.', '..#####..', '.#.###.#.', '....#....'],
  // Cabecera del panel: abre la ventana grande.
  expandir: ['....#####', '.......##', '......#.#', '#....#..#', '#...#...#', '#..#....#', '#.#......', '##.......', '#####....'],
  puntos: ['#.#.#'],
  chevron: ['#...#', '.#.#.', '..#..'],
  flecha: ['#..', '.#.', '..#', '.#.', '#..'],
  terminal: ['#.....', '.#....', '#..###'],
  // Marcadores de sesión (columna de 12 DIP): la forma dice el estado y el color, la app.
  // 3 × 5: a 125 % y 175 % el de 7 filas no cabía en sesion-alto y los marcadores seguidos se juntaban.
  trabajando: ['#..', '##.', '###', '##.', '#..'],
  // Antigravity trabajando: el arco de su logo, no el triángulo de Claude.
  arco: ['.###.', '##.##', '#...#', '#...#', '#...#'],
  espera: ['##', '##', '##', '..', '##'],
  libre: ['#####', '#...#', '#...#', '#...#', '#####'],
  terminado: ['....#', '...#.', '#.#..', '.#...'],
  // Uso: atención (≥ 75 %) es un triángulo con «!» en hueco, con base (no se lee como una «A»);
  // crítico (≥ 90 %) es otra forma, una placa redonda con «!»: el nivel no depende solo del color.
  atencion: ['...#...', '..#.#..', '.##.##.', '.#####.', '###.###', '#######'],
  critico: ['.#####.', '###.###', '###.###', '#######', '###.###', '.#####.'],
  // Reinicio «⟲»: círculo abierto con la punta a la izquierda, hacia abajo (sentido antihorario).
  // 7 × 6: a 5 × 5 la punta no se distingue y se lee como una «C».
  reinicio: ['.####..', '##...#.', '.#....#', '......#', '.#...#.', '..###..']
};
/* ───────────── glifos de color ───────────── */
const AP = { o: '#1C2547', '1': '#2FAE66', '2': '#97C93A', '3': '#F5C431', '4': '#F38A2E', '5': '#E5483B', '6': '#4A8BF5', '7': '#2C5DC2' };
const ESTRELLA = ['...#...', '...#...', '..###..', '#######', '..###..', '...#...', '...#...'];
const ESTRELLA_FILAS = ESTRELLA.map((r, y) => r.split('').map((c, x) => {
  if (c !== '#') return '.';
  const dx = x - 3, dy = y - 3;
  return dx === 0 && dy === 0 ? 'w' : Math.abs(dy) >= Math.abs(dx) ? (dy < 0 ? 'b' : 'y') : (dx > 0 ? 'r' : 'g');
}).join(''));
const COLOR = {
  // Apps (menús y ajustes de pantallas).
  claude: { palette: 'glifo.claude', rows: ['c.c.c', '.ccc.', 'ccccc', '.ccc.', 'c.c.c'] },
  antigravity: { palette: 'glifo.arco', rows: ['.234.', '12.45', '1...5', '6...6', '6...6'] },
  // Botón «Abrir Gemini» de Google AI Pro: solo el icono (7 × 7 → 14 × 14 DIP a 100 %).
  gemini: { palette: 'glifo.gemini', rows: ESTRELLA_FILAS },
  // Fichas de estado (solo «te espera» y «límite»): bocadillo «!» y la pausa «‖» blanca sobre el disco rojo
  // (el mismo símbolo de «en el límite» en la ficha, en la píldora y en el icono de la bandeja).
  'ficha-espera': { palette: 'glifo.ficha', rows: ['.KKKKKKK.', 'KaaaaaaaK', 'KaaaKaaaK', 'KaaaKaaaK', 'KaaaaaaaK', 'KaaaKaaaK', '.KKKKKKK.'] },
  'ficha-limite': { palette: 'glifo.limite', rows: ['..rrr..', '.rwrwr.', 'rrwrwrr', 'rrwrwrr', 'rrwrwrr', '.rwrwr.', '..rrr..'] }
};

/* ───────────── tokens: colores ───────────── */
const FONDO = ['#FAF4EA', '#211B29'];          // v1: rgba(250,244,234,.93) / rgba(33,27,41,.93), ahora opaco
const TARJETA = ['#FFFBF4', '#2A2235'], TARJETA_HOVER = ['#FFF6E6', '#31283E'];
// La tarjeta que te espera lleva un fondo propio, del amarillo de la ficha muy rebajado.
const TARJETA_ESPERA = ['#FFF4D3', '#3A2F1C'], TARJETA_ESPERA_HOVER = ['#FFF8E2', '#42361F'];
// Los colores con alfa de la v1 se componen sobre su fondo real.
const conAlfa = (base, claro, oscuro) => [U.sobre(claro[0], claro[1], base[0]), U.sobre(oscuro[0], oscuro[1], base[1])];
const COLORES = {
  'panel-fondo': FONDO,
  'panel-borde': conAlfa(FONDO, ['#5A3C1E', 0.16], ['#FFECD2', 0.11]),
  'texto': ['#2F2420', '#F4EBDF'],
  'texto-suave': ['#6B5A4F', '#BCAE9F'],
  // Solo para glifos (⋯, ›, libre) y bordes de controles: como texto no llega a 4,5:1 (el texto
  // desactivado de un menú, que lo usa, no lo necesita).
  'texto-tenue': ['#8E7C70', '#998B7E'],
  // Controles deshabilitados (↑/↓ de orden en los extremos): texto-tenue al 40 % sobre la tarjeta, como color y no como
  // opacidad (la Opacity sobre texto apaga ClearType en WPF). Sin par de contraste: lo deshabilitado está exento (WCAG 1.4.3).
  'texto-desactivado': conAlfa(TARJETA, ['#8E7C70', 0.4], ['#998B7E', 0.4]),
  'tarjeta-fondo': TARJETA,
  'tarjeta-hover': TARJETA_HOVER,
  'tarjeta-espera-fondo': TARJETA_ESPERA,
  'tarjeta-espera-hover': TARJETA_ESPERA_HOVER,
  'tarjeta-marco': ['#CDB495', '#120D18'],
  'tarjeta-repisa': ['#B89C7B', '#0B080F'],
  // Fondo de lo pulsable dentro de una tarjeta (sesiones, ⋯, Gemini) al pasar el ratón.
  'tarjeta-boton-hover': conAlfa(TARJETA_HOVER, ['#5A3C1E', 0.09], ['#FFECD2', 0.08]),
  'tarjeta-boton-pulsado': conAlfa(TARJETA_HOVER, ['#5A3C1E', 0.15], ['#FFECD2', 0.11]),
  // Sobre la tarjeta que te espera, el hover y el pulsado salen de su amarillo (con los de arriba se veían grises).
  'tarjeta-espera-boton-hover': conAlfa(TARJETA_ESPERA_HOVER, ['#7A5200', 0.10], ['#F4C04E', 0.05]),
  'tarjeta-espera-boton-pulsado': conAlfa(TARJETA_ESPERA_HOVER, ['#7A5200', 0.16], ['#F4C04E', 0.075]),
  'escena-marco': ['#5A3B27', '#120D18'],
  'espera-marco': ['#E0A419', '#F4C04E'],
  // «Te espera» en el amarillo de la insignia de la bandeja (glifo.ficha), lejos del ámbar de las barras (≥ 75 %).
  // En oscuro, más claro: con #F4C04E se separaba del ámbar del 75 % solo 5,6 (deut) y 6,1 (gris); lo vigila comprobar().
  'ficha-espera-fondo': ['#F4C04E', '#FFD97C'],
  'ficha-espera-texto': ['#2E1C12', '#2E1C12'],
  'ficha-limite-fondo': ['#F6DCD5', '#4A2121'],
  'ficha-limite-texto': ['#8A2A1D', '#FFB9AE'],
  'sesion-trabajando': ['#B94E2A', '#F39A78'],
  'sesion-antigravity': ['#2F5BB7', '#9DBBFF'],
  'sesion-espera': ['#8A5A00', '#FFD36B'],
  'sesion-espera-texto': ['#7A5000', '#FFE08A'],
  'barra-pista': ['#EDE3D4', '#1A1521'],
  'barra-borde': ['#C9B59C', '#0D0A11'],
  // Madera neutra cálida por debajo del 75 %: tostada y poco saturada, para que el ámbar
  // (≥ 75 %) y el rojo (≥ 90 %) sean los únicos avisos y el naranja quede para «trabajando».
  'uso-madera-alto': ['#B49B7D', '#99846C'],
  'uso-madera-medio': ['#95795C', '#7B654E'],
  'uso-madera-bajo': ['#735B40', '#5D4938'],
  // La cifra de una barra de madera va en el color del texto normal.
  'uso-madera-texto': ['#2F2420', '#F4EBDF'],
  'uso-ambar-alto': ['#F2B848', '#FFCB6B'],
  'uso-ambar-medio': ['#D08A12', '#E8A33D'],
  'uso-ambar-bajo': ['#A66A05', '#B37718'],
  'uso-ambar-texto': ['#835500', '#FFCB6B'],
  'uso-rojo-alto': ['#D56252', '#FF988A'],
  'uso-rojo-medio': ['#B33527', '#EB6D60'],
  'uso-rojo-bajo': ['#86261B', '#BB5247'],
  'uso-rojo-texto': ['#A8301F', '#FF9585'],
  'boton-hover': conAlfa(FONDO, ['#5A3C1E', 0.08], ['#FFECD2', 0.08]),
  'boton-pulsado': conAlfa(FONDO, ['#5A3C1E', 0.14], ['#FFECD2', 0.14]),
  // Botón principal de una tarjeta («Iniciar sesión»).
  'boton-primario-fondo': ['#A84A28', '#F0A07E'],
  'boton-primario-hover': ['#8F3D20', '#F7B597'],
  'boton-primario-texto': ['#FFFFFF', '#2A1710'],
  'foco': ['#B4532F', '#FFB08F']
};

/* ───────────── tokens: tipografía ───────────── */
const TEXT = 'Segoe UI Variable Text', DISPLAY = 'Segoe UI Variable Display';
const fuente = (family, size, weight, lineHeight, extra) => Object.assign({ family, fallback: 'Segoe UI', size, weight, lineHeight, tabular: false }, extra || {});
// Altos de línea múltiplos de 4 DIP: enteros en píxeles físicos a 100, 125, 150 y 175 %.
const FUENTES = {
  titulo: fuente(DISPLAY, 15, 600, 20),
  nombre: fuente(DISPLAY, 13, 600, 20),
  ficha: fuente(TEXT, 12, 600, 16),
  texto: fuente(TEXT, 12, 400, 16),
  // Cifras de uso y «×2»: tabulares para que formen columna. Los minutos de las sesiones van con «reinicio».
  cifra: fuente(TEXT, 12, 700, 16, { tabular: true }),
  etiqueta: fuente(TEXT, 12, 400, 16),
  // v1: 11 px; ahora 12, con cifras tabulares (columna de reinicios).
  reinicio: fuente(TEXT, 12, 400, 16, { tabular: true })
};

/* ───────────── tokens: medidas en DIP (se redondean a píxeles físicos a cada escala) ───────────── */
const MEDIDAS = {
  // Ventana: 392 de ancho y como mucho 720 de alto, o el área de trabajo − 2 × panel-margen si es menor.
  // Si las tarjetas no caben, la lista se desplaza y abajo sale una pista (pista-alto) con «›» hacia abajo.
  // Espaciado suelto de menús, Ajustes y primeros pasos (huecos y rellenos que no tienen medida propia).
  'espaciado-1': 2, 'espaciado-2': 4, 'espaciado-3': 6, 'espaciado-4': 8, 'espaciado-6': 12,
  // Ajustes y primeros pasos: alto de la marca «predeterminada», del nombre de una salita y de una fila de la lista.
  'marca-alto': 16, 'salita-nombre-alto': 16, 'lista-fila': 32,
  // Menús: separación mínima con el borde del área de trabajo y lo que un submenú se mete bajo su menú (como en Windows).
  'menu-margen': 8, 'submenu-solape': 2,
  // Barra de tareas dibujada en primeros pasos (imita la de Windows 11).
  'muestra-barra-alto': 40, 'muestra-barra-boton-alto': 32, 'muestra-barra-boton-ancho-min': 24, 'muestra-barra-radio': 4,
  'panel-ancho': 392, 'panel-alto-max': 720, 'panel-margen': 12, 'panel-radio': 8, 'pista-alto': 12,
  // Entrada del panel (solo la app; el boceto no la anima): sube desde la barra esta distancia (motion.panel-entrada).
  'panel-entrada-desplazamiento': 16,
  // Cabecera de una línea: mini-Clawd, título, píldoras (solo si hay algo que atender) y engranaje.
  'cabecera-alto': 36, 'cabecera-relleno-izquierda': 12, 'cabecera-relleno-derecha': 6, 'cabecera-hueco': 8,
  'boton-icono': 28,
  'pildora-alto': 20, 'pildora-relleno': 6, 'pildora-hueco': 4,
  // Lista y tarjeta (el marco y la repisa van en unidades P, abajo).
  'lista-relleno': 8, 'lista-relleno-abajo': 8, 'tarjeta-hueco': 6,
  'tarjeta-relleno-arriba': 4, 'tarjeta-relleno-derecha': 7, 'tarjeta-relleno-abajo': 4, 'tarjeta-relleno-izquierda': 4,
  // La tarjeta sube al pasar el ratón y baja al pulsar: 1 DIP redondeado a píxeles físicos (1, 1, 2 y 2).
  'tarjeta-alza': 1,
  'escena-hueco': 8,
  // Columna de datos (al lado de la escena: 236 DIP a 100 % y 150 %, 212 a 125 %, 219 a 175 %).
  'info-hueco': 2, 'fila-nombre': 20, 'nombre-hueco': 6, 'indicador-hueco': 3,
  'boton-tarjeta-ancho': 24, 'boton-tarjeta-alto': 20,
  'ficha-alto': 20, 'ficha-relleno-izquierda': 5, 'ficha-relleno-derecha': 8, 'ficha-hueco': 5,
  'sesion-alto': 16, 'sesion-marcador': 12, 'sesion-hueco': 4, 'sesion-relleno': 3,
  // Uso: una fila por barra (etiqueta · barra · cifra · reinicio) en todo el ancho de la tarjeta.
  'uso-arriba': 3, 'uso-fila': 16, 'uso-hueco': 6, 'uso-glifo-hueco': 3,
  'uso-valor-ancho': 56, 'uso-reinicio-ancho': 82, 'barra-min': 40,
  'boton-primario-alto': 20, 'boton-primario-relleno': 10,
  // Aviso breve que confirma un clic en el boceto (en la app, se abre la cuenta y el panel se cierra).
  'aviso-relleno': 10, 'aviso-alto': 28,
  // Pantallas (40-pantallas): menús, cajas flotantes, Ajustes y primera ejecución. Múltiplos de 4 DIP,
  // enteros a 125, 150 y 175 % sin redondear (también en el menú del icono, que va fuera del panel).
  'menu-fila': 28, 'menu-relleno': 4, 'menu-relleno-fila': 12, 'menu-hueco': 8, 'menu-icono': 16, 'menu-pista': 24,
  'menu-separador': 4, 'menu-ancho-min': 160,
  'flotante-ancho': 296, 'flotante-relleno': 12, 'flotante-hueco': 8,
  'ajuste-hueco': 12, 'campo-alto': 24, 'campo-ancho': 200, 'tecla-alto': 20, 'miniatura-hueco': 8, 'primera-alto': 344
};
// Medidas del pixel art del panel en unidades P (1 = P píxeles físicos, como un píxel de las escenas).
// Movimiento de la interfaz que no es una pose (ESQUEMA §13, «Movimiento»): {ms, steps, repeat}. steps 0 = continuo
// (ease); n = en n saltos (steps(n,end)); repeat, cuántas veces. Sin movimiento no se usa ninguno.
const MOVIMIENTO = {
  'espera-parpadeo': { ms: 1200, steps: 1, repeat: 3 },   // marco de «te espera»: tres parpadeos secos y se queda ámbar
  boton: { ms: 150, steps: 0, repeat: 1 },                // fondo y texto de botones y filas al pasar el ratón o pulsar
  interruptor: { ms: 120, steps: 4, repeat: 1 },          // el mando del interruptor, en 4 saltos
  'panel-entrada': { ms: 200, steps: 0, repeat: 1 }       // entrada del panel en la app: desplazamiento y fundido de ventana
};

const PIXELES = {
  'tarjeta-marco': 1, 'tarjeta-escalon': 1, 'tarjeta-repisa': 1, 'escena-marco': 1,
  // Barra de uso: 4 de alto (franjas 1 + 2 + 1) con las esquinas recortadas 1.
  'barra-alto': 4, 'barra-escalon': 1,
  // Esquinas de fichas, píldoras, botones y avisos.
  'ficha-escalon': 1,
  // Foco: anillo escalonado de foco-grosor P alrededor de botones y filas (los botones no llevan radio: son escalonados).
  'foco-grosor': 1,
  // Rayas (separadores de menú y de listas) y los puntos de avance de primeros pasos.
  'raya': 1, 'punto': 2, 'punto-actual': 6,
  // Pantallas: marco de campos, botones y grupos de opciones; interruptor de 16 × 8 con un mando de 4.
  'control-marco': 1, 'interruptor-ancho': 16, 'interruptor-alto': 8, 'interruptor-mando': 4
};
// Pares que se comprueban en los dos temas: texto (AA, 4,5:1) y glifos o bordes (3:1).
// Todo texto que va en una tarjeta se comprueba sobre el fondo normal y sobre el de pasar el ratón.
const TARJETAS = ['tarjeta-fondo', 'tarjeta-hover', 'tarjeta-espera-fondo', 'tarjeta-espera-hover'];
const textoEn = (fg, fondos) => fondos.map(bg => [fg, bg]);
// Las pantallas ponen texto sobre el fondo del panel y sobre la fila resaltada (boton-hover) o pulsada
// (boton-pulsado) de un menú; boton-pulsado es también el fondo del engranaje pulsado.
const PARES = [].concat(
  textoEn('texto', ['panel-fondo', 'boton-hover', 'boton-pulsado', 'tarjeta-boton-hover', 'tarjeta-boton-pulsado', 'tarjeta-espera-boton-hover', 'tarjeta-espera-boton-pulsado'].concat(TARJETAS)),
  textoEn('texto-suave', ['panel-fondo', 'boton-hover', 'boton-pulsado', 'tarjeta-boton-hover', 'tarjeta-boton-pulsado', 'tarjeta-espera-boton-hover', 'tarjeta-espera-boton-pulsado'].concat(TARJETAS)),
  [['ficha-espera-texto', 'ficha-espera-fondo'], ['ficha-limite-texto', 'ficha-limite-fondo']],
  textoEn('sesion-trabajando', TARJETAS), textoEn('sesion-antigravity', TARJETAS),
  textoEn('sesion-espera-texto', ['tarjeta-boton-hover', 'tarjeta-boton-pulsado', 'tarjeta-espera-boton-hover', 'tarjeta-espera-boton-pulsado'].concat(TARJETAS)),
  textoEn('uso-madera-texto', TARJETAS), textoEn('uso-ambar-texto', ['panel-fondo', 'boton-hover', 'boton-pulsado'].concat(TARJETAS)),
  // También en la confirmación de «Cerrar del todo» (botón secundario en rojo).
  textoEn('uso-rojo-texto', TARJETAS.concat(['panel-fondo', 'boton-hover', 'boton-pulsado'])),
  [['boton-primario-texto', 'boton-primario-fondo'], ['boton-primario-texto', 'boton-primario-hover']],
  // Enlaces de las pantallas (Saltar, Atrás, Cambiar…) en el color del botón principal; como texto
  // cubre también su uso como borde (3:1) de los controles elegidos.
  textoEn('boton-primario-fondo', ['panel-fondo', 'tarjeta-fondo'])
).map(([fg, bg]) => ({ fg, bg, min: 4.5, kind: 'texto' })).concat([].concat(
  // texto-tenue también es el borde de los controles de las pantallas (campos, botones, interruptores).
  textoEn('texto-tenue', ['panel-fondo'].concat(TARJETAS)), textoEn('sesion-espera', TARJETAS),
  textoEn('foco', ['panel-fondo', 'boton-hover', 'boton-pulsado'].concat(TARJETAS))
).map(([fg, bg]) => ({ fg, bg, min: 3, kind: 'glifo' })));

/* ───────────── construcción ───────────── */
function construir() {
  const palettes = {
    'glifo.ficha': { K: ['#3A2418'], a: ['#F4C04E'] },
    'glifo.limite': { r: ['#D23A26', '#E5533F'], w: ['#FFFFFF'] },
    'glifo.arco': {}, 'glifo.gemini': { b: ['#4285F4'], y: ['#FBBC04'], r: ['#EA4335'], g: ['#34A853'], w: ['#FFFFFF'] },
    'glifo.claude': { c: ['#D77757'] }
  };
  for (const k in AP) palettes['glifo.arco'][k] = U.par(AP[k]);
  const glyphs = {};
  for (const k in MONO) { const [w, h] = U.rectangular(MONO[k], k); glyphs[k] = { mono: true, box: [w, h], rows: MONO[k] }; }
  for (const k in COLOR) { const [w, h] = U.rectangular(COLOR[k].rows, k); glyphs[k] = { mono: false, palette: COLOR[k].palette, box: [w, h], rows: COLOR[k].rows }; }
  const colors = {}; for (const k in COLORES) colors[k] = U.par(COLORES[k]);
  return { palettes, glyphs, tokens: { colors, fonts: FUENTES, sizes: MEDIDAS, pixels: PIXELES, motion: MOVIMIENTO, contrast: PARES } };
}

/* ───────────── comprobaciones propias ───────────── */
// Daltonismo (I-08): simulación de Machado et al. 2009 (severidad 1) sobre RGB lineal, gris por luminancia y ΔE2000 en CIELAB (D65).
const MACHADO = {
  prot: [[0.152286, 1.052583, -0.204868], [0.114503, 0.786281, 0.099216], [-0.003882, -0.048116, 1.051998]],
  deut: [[0.367322, 0.860646, -0.227968], [0.280085, 0.672501, 0.047413], [-0.011820, 0.042940, 0.968881]]
};
function simular(hex, modo) {
  const l = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255).map(c => (c <= 0.04045 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4)));
  if (modo === 'gris') { const Y = 0.2126 * l[0] + 0.7152 * l[1] + 0.0722 * l[2]; return [Y, Y, Y]; }
  return MACHADO[modo].map(r => Math.max(0, Math.min(1, r[0] * l[0] + r[1] * l[1] + r[2] * l[2])));
}
function lab(l) { const X = (0.4124*l[0]+0.3576*l[1]+0.1805*l[2])/0.95047, Y = 0.2126*l[0]+0.7152*l[1]+0.0722*l[2], Z = (0.0193*l[0]+0.1192*l[1]+0.9505*l[2])/1.08883;
  const f = v => v > 0.008856 ? Math.cbrt(v) : 7.787*v + 16/116; return [116*f(Y)-16, 500*(f(X)-f(Y)), 200*(f(Y)-f(Z))]; }
function de00(a, b) { const [L1,a1,b1] = a, [L2,a2,b2] = b; const r = Math.PI/180;
  const C1 = Math.hypot(a1,b1), C2 = Math.hypot(a2,b2), Cm = (C1+C2)/2, G = 0.5*(1-Math.sqrt(Math.pow(Cm,7)/(Math.pow(Cm,7)+Math.pow(25,7))));
  const a1p = (1+G)*a1, a2p = (1+G)*a2, C1p = Math.hypot(a1p,b1), C2p = Math.hypot(a2p,b2);
  const h = (x,y) => { if (x===0&&y===0) return 0; let v = Math.atan2(y,x)/r; return v<0?v+360:v; };
  const h1p = h(a1p,b1), h2p = h(a2p,b2), dL = L2-L1, dC = C2p-C1p;
  let dh = 0; if (C1p*C2p !== 0) { dh = h2p-h1p; if (dh>180) dh-=360; else if (dh<-180) dh+=360; }
  const dH = 2*Math.sqrt(C1p*C2p)*Math.sin(dh*r/2), Lm = (L1+L2)/2, Cmp = (C1p+C2p)/2;
  let hm = h1p+h2p; if (C1p*C2p!==0) { if (Math.abs(h1p-h2p)>180) hm = (h1p+h2p<360)?(h1p+h2p+360)/2:(h1p+h2p-360)/2; else hm = (h1p+h2p)/2; }
  const T = 1-0.17*Math.cos((hm-30)*r)+0.24*Math.cos(2*hm*r)+0.32*Math.cos((3*hm+6)*r)-0.20*Math.cos((4*hm-63)*r);
  const dth = 30*Math.exp(-Math.pow((hm-275)/25,2)), RC = 2*Math.sqrt(Math.pow(Cmp,7)/(Math.pow(Cmp,7)+Math.pow(25,7)));
  const SL = 1+0.015*Math.pow(Lm-50,2)/Math.sqrt(20+Math.pow(Lm-50,2)), SC = 1+0.045*Cmp, SH = 1+0.015*Cmp*T, RT = -Math.sin(2*dth*r)*RC;
  return Math.sqrt(Math.pow(dL/SL,2)+Math.pow(dC/SC,2)+Math.pow(dH/SH,2)+RT*(dC/SC)*(dH/SH)); }

function comprobar(datos) {
  const errores = [], avisos = [], C = datos.tokens.colors;
  // Las barras tienen sus tres franjas y su texto en madera, ámbar y rojo.
  ['madera', 'ambar', 'rojo'].forEach(n => ['alto', 'medio', 'bajo', 'texto'].forEach(t => {
    if (!C['uso-' + n + '-' + t]) errores.push('Falta el token uso-' + n + '-' + t);
  }));
  // Cada color de texto tiene al menos un par comprobado.
  Object.keys(C).filter(k => /-texto$|^texto(-suave)?$/.test(k)).forEach(k => {
    if (!datos.tokens.contrast.some(p => p.fg === k && p.kind === 'texto')) avisos.push('El token ' + k + ' parece de texto y no tiene par de contraste');
  });
  // Atención y crítico se distinguen por la forma, no solo por el color (plan, «Color y luz»).
  const G = datos.glyphs;
  if (G.atencion && G.critico && G.atencion.rows.join() === G.critico.rows.join()) errores.push('Los glifos atencion y critico tienen que tener formas distintas');
  // Las barras se dibujan en unidades P: franjas 1 + 2 + 1 y escalón dentro del alto.
  const px = datos.tokens.pixels;
  if (!(px['barra-alto'] >= 4) || !(px['barra-escalon'] >= 1) || px['barra-escalon'] * 2 >= px['barra-alto']) errores.push('barra-alto (≥ 4) y barra-escalon (≥ 1, menos de la mitad) no cuadran');
  // I-08: los tres niveles de uso (el tono medio de madera, ámbar y rojo), y el amarillo de «te espera» frente al ámbar,
  // se distinguen con protanopía y deuteranopía (ΔE2000 ≥ 10 tras simularlas) y en gris (≥ 8), en los dos temas.
  const tono = (k, t) => { const v = C[k]; return typeof v === 'string' ? v : Array.isArray(v) ? v[t] : v && v[t ? 'dark' : 'light']; };
  const DISTINTOS = [['uso-madera-medio', 'uso-ambar-medio'], ['uso-madera-medio', 'uso-rojo-medio'], ['uso-ambar-medio', 'uso-rojo-medio'],
    ['ficha-espera-fondo', 'uso-ambar-medio']];
  [['prot', 10], ['deut', 10], ['gris', 8]].forEach(([modo, min]) => [0, 1].forEach(t => DISTINTOS.forEach(([a, b]) => {
    const x = tono(a, t), y = tono(b, t);
    if (!x || !y) { errores.push('Faltan los colores ' + a + ' o ' + b); return; }
    const d = de00(lab(simular(x, modo)), lab(simular(y, modo)));
    if (d < min) errores.push(a + ' y ' + b + ' se confunden (' + modo + ', tema ' + (t ? 'oscuro' : 'claro') + '): ΔE2000 ' + d.toFixed(1) + ' < ' + min);
  })));
  // Cada glifo cabe en su fila a 100, 125, 150 y 175 % (P = round(2 × escala)) con al menos 1 px físico de aire;
  // los marcadores de sesión, que van uno encima de otro, con al menos P (si no, se juntan en una tira).
  const S = datos.tokens.sizes;
  [['sesion-alto', ['trabajando', 'arco', 'espera', 'libre', 'terminado'], true], ['fila-nombre', ['trabajando', 'arco', 'terminado'], false],
    ['uso-fila', ['atencion', 'critico', 'reinicio'], false], ['ficha-alto', ['ficha-espera', 'ficha-limite'], false],
    ['pildora-alto', ['espera', 'ficha-limite'], false], ['boton-tarjeta-alto', ['gemini', 'puntos'], false],
    ['boton-icono', ['engranaje', 'expandir'], false], ['menu-icono', ['claude', 'antigravity', 'terminal', 'flecha', 'chevron'], false]
  ].forEach(([fila, ids, apilados]) => [1, 1.25, 1.5, 1.75].forEach(s => {
    const P = Math.round(2 * s), alto = Math.round(S[fila] * s), max = alto - (apilados ? P : 1);
    ids.forEach(id => {
      if (!G[id]) { errores.push('Falta el glifo ' + id); return; }
      const h = G[id].box[1] * P;
      if (h > max) errores.push('El glifo ' + id + ' no cabe en ' + fila + ' a ' + s * 100 + ' %: ' + h + ' px en una fila de ' + alto + ' (como mucho ' + max + ')');
    });
  }));
  return { errores, avisos };
}

module.exports = { dueno: 'panel', prefijos: PREFIJOS, construir, comprobar };
