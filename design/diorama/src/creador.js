'use strict';
/* Dueño: mascotas.
 *
 * Las piezas del personaje a medida: un cuerpo sin nada y, encima, lo que se elige en cada apartado (pelo, barba, gafas,
 * ropa, sombrero…). src/taller.js (armar) las junta y devuelve una figura como las de src/mascotas.js, con sus diez
 * poses, su miniatura, sus iconos y su gorro de Navidad sin dibujar nada más.
 *
 * Una pieza puede pintar en cuatro sitios, y lo mismo en pequeño (mini):
 *   cuerpo   sobre el cuerpo, en el orden de APARTADOS
 *   detras   por detrás de todo, donde no haya nada
 *   copa     lo que queda por encima de la frente: lo tapa un sombrero, y lo sustituye el gorro de la época
 *   delante  por encima de los ojos (gafas)
 * Las letras de cada color, en TINTAS: una pieza nunca dice un color, dice una letra, y la elección pone la gama.
 */
const p = (x, y, ...rows) => ({ x, y, rows });

/* ── las letras ── */
const FIJOS = { o: '#2B1C33', e: '#231526', w: '#FFF8EC', W: '#D5CDE0', u: '#8A5A35', U: '#5A3722', l: '#3A3346', v: '#CFEAF7', i: '#2A3350', I: '#5E7FB0', y: '#C98A2E' };
const TINTAS = { skin: ['s', 'S', 'z', 'x', 'r'], hair: ['h', 'H', 'k'], top: ['t', 'T', 'd'], bottom: ['b', 'B', 'c'], hat: ['g', 'G', 'q'], extra: ['a', 'A', 'n'] };   // base, luz, sombra (y en la piel, sombra honda y mejilla)
const PIEL = {
  porcelana: ['#FBE0CC', '#FFF0E2', '#E8B99E', '#B9806A', '#F7AFA0'], clara: ['#F6CBA8', '#FFE0C4', '#DDA27D', '#AC7052', '#F09A85'], melocoton: ['#EFC09A', '#FBD8B8', '#CF8F6C', '#9C6247', '#E68E72'], dorada: ['#DDA571', '#F0C292', '#BA7F4E', '#875531', '#D77F58'],
  canela: ['#C28552', '#D9A26E', '#9A6338', '#6E4223', '#BF6845'], cobriza: ['#A2683F', '#BD8357', '#7B4A2A', '#54301A', '#A5523A'], castana: ['#7F4E31', '#9A6644', '#5E3721', '#3E2214', '#8A4330'], oscura: ['#5F3A28', '#7A5039', '#452818', '#2C180E', '#70362A'],
  verde: ['#8FC46A', '#B4E08A', '#649A48', '#3F6E33', '#D98C7A'], azul: ['#7FB2E8', '#A9D2F7', '#5585C4', '#345A94', '#C98BC4']
};
const PELO = {
  negro: ['#2E2A3A', '#4C4A62', '#1C1826'], castano: ['#543829', '#7A543C', '#2C1D18'], marron: ['#8A5632', '#AF7748', '#5F3820'], rubio: ['#E3B04B', '#F8D883', '#B47F2C'], pelirrojo: ['#CF5F2E', '#EE8A4C', '#96401F'], gris: ['#9498A8', '#BFC3CF', '#6C7082'],
  blanco: ['#E9E6EE', '#FFFFFF', '#BDB8CA'], rosa: ['#EE7FB0', '#FFADCF', '#BC5385'], azul: ['#4779D6', '#78A7F2', '#2D52A0'], verde: ['#4DAA6A', '#80D294', '#2F7A4B'], morado: ['#8A5AC8', '#B489EA', '#613B96']
};
const TELA = {
  negro: ['#2B2E38', '#4A4F5C', '#191B23'], gris: ['#62748C', '#8B9DB3', '#3F4D62'], blanco: ['#F2EFF4', '#FFFFFF', '#C5BFD0'], rojo: ['#D0413F', '#EF6F61', '#962A35'], naranja: ['#EC8433', '#FFAE62', '#B55C1F'], amarillo: ['#F2BE3C', '#FFE07E', '#BC8A24'],
  verde: ['#3F9D5B', '#6CC67E', '#286E44'], turquesa: ['#2FA79B', '#6AD3C2', '#1C7479'], azul: ['#3F78D2', '#6EA4F2', '#28509A'], marino: ['#39435C', '#56658A', '#252C42'], morado: ['#7D55BE', '#A881E2', '#563790'], rosa: ['#E57AA8', '#FBA9C9', '#B2507F'], marron: ['#8F6240', '#B5855C', '#633F28']
};
const COLORES = { skin: PIEL, hair: PELO, top: TELA, bottom: TELA, hat: TELA, extra: TELA };

/* ── el cuerpo, de frente y sin nada puesto ──
 * m M: la manga; f F: el antebrazo (cada prenda dice si son tela o piel). La mano, siempre piel. */
const CUERPO = {
  filas: [
    '..................',
    '.....SSssssss.....',
    '....Ssssssssss....',
    '...Sssssssssssz...',
    '...Sssssssssssz...',
    '...Sssssssssssz...',
    '..ssswesssswessz..',
    '..zsseesssseeszz..',
    '...srssssssssrz...',
    '...zssssxxssszz...',
    '....zzssssszzz....',
    '....mtttxxtttM....',
    '...mmttttttttMM...',
    '...mmTtttttddMM...',
    '...ffTtttttddFF...',
    '...ssBbbbbbbczz...',
    '.....Bbb..bbc.....',
    '.....Bbb..bbc.....',
    '.....uuU..uuU.....'],
  talle: 13, catalejo: [4, -13],
  ojos: {
    cerrados: [p(5, 6, 'ss', 'ee'), p(11, 6, 'ss', 'ee')],
    cansados: [p(5, 6, 'zz', 'ee'), p(11, 6, 'zz', 'ee')],
    felices: [p(4, 6, 'sees', 'esse'), p(10, 6, 'sees', 'esse')] },
  brazos: {
    medio: [p(13, 9, '    ss', '   fsz', 'M mfF ', 'mmMF  ', '..    ', '..    ', '..    ')],
    arriba: [p(13, 3, '   ss ', '   ssz', '   sz ', '   fF ', '   fF ', '   fF ', '   mM ', '  mmM ', 'MmmM  ', 'mMM   ', '..    ', '..    ', '..    ')] },
  gorros: { navidad: [p(2, -4, '....33111.....', '...3111111....', '..311111112.44', '..311111122444', '.3111111122445', '.311111111122.', '44444444444444', '44444444444455')] },
  mini: {
    filas: [
      '....SSssss....',
      '..Ssssssssss..',
      '.Sssssssssssz.',
      '.Sssssssssssz.',
      'ssswesssswessz',
      'zsseesssseeszz',
      '.srssssssssrz.',
      '.zssssxxssszz.',
      '..zzssssszzz..',
      '..mtttxxtttM..',
      '.mmTtttttddMM.',
      '.ffTtttttddFF.'],
    ojos: {
      cerrados: [p(3, 4, 'ss', 'ee'), p(9, 4, 'ss', 'ee')],
      cansados: [p(3, 4, 'zz', 'ee'), p(9, 4, 'zz', 'ee')],
      felices: [p(2, 4, 'sees', 'esse'), p(8, 4, 'sees', 'esse')] },
    gorros: { navidad: [p(1, -3, '...33111....', '..31111124..', '.31111112244', '444444444444', '544444444445')] } }
};

/* ── el pelo ── (copa: por encima de la frente; cuerpo: lo que asoma bajo un sombrero) */
const PELOS = {
  corto: { copa: [p(2, -1, '...HHHhhhhh...', '.HHHhhhhhhhhk.', 'HHhhhhhhhhhhkk', 'Hhhhhhhhhhhhhk', 'Hhhkhhhhhkhhkk')],
    cuerpo: [p(2, 4, 'hhk  kk    khk'), p(2, 5, 'hk          hk'), p(3, 6, 'h          k')],
    mini: { copa: [p(0, -2, '...HHHhhhhh...', '.HHHhhhhhhhhk.', 'HHhhhhhhhhhhkk', 'Hhhkhhhhhkhhkk')], cuerpo: [p(0, 2, 'hhk  kk    khk'), p(0, 3, 'hk          hk'), p(1, 4, 'h          k')] } },
  raya: { copa: [p(2, -1, '...HHHHhhhh...', '.HHHHhhhhhhhk.', 'HHHhhhkhhhhhkk', 'HHhhhkhhhhhhhk', 'Hhhkk hhhhhhkk')],
    cuerpo: [p(2, 4, 'hhk    khhhhkk'), p(2, 5, 'hk          kk'), p(3, 6, 'h          k')],
    mini: { copa: [p(0, -2, '...HHHHhhhh...', '.HHHhkhhhhhhk.', 'HHhhkhhhhhhhkk', 'Hhkk khhhhhhkk')], cuerpo: [p(0, 2, 'hk     khhhhkk'), p(0, 3, 'hk          kk'), p(1, 4, 'h          k')] } },
  despeinado: { copa: [p(1, -3, '....H...h..h....', '..H.HH.Hhh.hh...', '..HHHhHhhhhhhkk.', '.HHHhhhhhhhhhhk.', 'HHHhhhhhhhhhhhkk', '.Hhhhhhkhhhkhhk.', '.hhkhhk hhk khkk')],
    cuerpo: [p(1, 4, ' hk kk   k   khk'), p(2, 5, 'hk          hk', 'h            k')],
    mini: { copa: [p(0, -3, '..H..H..hh.h..', '..HHHhHhhhhhk.', '.HHhhhhhhhhhkk', 'HHhhhhkhhhhhhk', '.hhkhk hhkhkk.')], cuerpo: [p(0, 2, 'hhk k   k  khk'), p(0, 3, 'hk          hk')] } },
  flequillo: { copa: [p(2, -1, '...HHHHhhhh...', '.HHHhhhhhhhhk.', 'HHhhhhhhhhhhkk', 'Hhhhhhhhhhhhhk', 'Hhhhhhhhhhhhkk', 'hhhhhhhhhhhhkk')],
    cuerpo: [p(2, 5, 'hhkhhkhhkhhkkk'), p(2, 6, 'hk          kk', 'hk          kk')],
    mini: { copa: [p(0, -2, '...HHHHhhhh...', '.HHHhhhhhhhhk.', 'HHhhhhhhhhhhkk', 'Hhhhhhhhhhhhkk', 'hhhhhhhhhhhhkk')], cuerpo: [p(0, 3, 'hhkhhkhhkhhkkk'), p(0, 4, 'hk          kk')] } },
  melena: { copa: [p(2, -1, '...HHHHhhhh...', '.HHHhhhkhhhhk.', 'HHhhhhkhhhhhkk', 'HHhhhkkhhhhhkk', 'Hhhhk   khhhkk')],
    cuerpo: [p(2, 4, 'Hhhk     khhkk'), p(1, 5, '.hhk        khk.', 'Hhk          khk', 'Hhk          hhk', 'Hhhk        khhk', 'hhhk        khkk', '.hkk        khk.')],
    mini: { copa: [p(0, -2, '...HHHHhhhh...', '.HHHhhkhhhhhk.', 'HHhhhhkhhhhhkk', 'Hhhhkk khhhhkk')], cuerpo: [p(0, 2, 'Hhhk     khhkk'), p(0, 3, 'hhk        khk', 'hk          kk', 'hk          kk', 'hhk        khk', 'hhk        khk', '.kk        kk.')] } },
  largo: { copa: [p(2, -1, '...HHHHhhhh...', '.HHHhhhkhhhhk.', 'HHhhhhkhhhhhkk', 'HHhhhkkhhhhhkk', 'Hhhhk   khhhkk')],
    cuerpo: [p(2, 4, 'Hhhk     khhkk'), p(1, 5, '.hhk        khk.', 'Hhk          khk', 'Hhk          hhk', 'Hhhk        khhk', 'Hhhk        khkk', 'Hhhk        khkk', 'hhk          khk', 'hhk          khk', 'hk            kk')],
    detras: [p(1, 11, 'hhhhhhhhhhhhhhhk', 'hhhhhhhhhhhhhhhk', 'hhhhhhhhhhhhhhkk', '.hhkhhhhhhhkhhk.')],
    mini: { copa: [p(0, -2, '...HHHHhhhh...', '.HHHhhkhhhhhk.', 'HHhhhhkhhhhhkk', 'Hhhhkk khhhhkk')], cuerpo: [p(0, 2, 'Hhhk     khhkk'), p(0, 3, 'hhk        khk', 'hk          kk', 'hk          kk', 'hhk        khk', 'hhk        khk', 'hhk        khk', 'hhk        khk', 'hk          kk')] } },
  rizado: { copa: [p(1, -3, '....HH.Hhh.hh...', '..HHHhHhhhhhhhk.', '.HHhkhhhkhhhkhk.', 'HHhhhhkhhhkhhhhk', 'Hhkhhhhhhhhhkhhk', 'Hhhhkhhhkhhhhhkk', 'hhkhhkk khhkhhhk')],
    cuerpo: [p(1, 4, ' hhk  k   k khk '), p(1, 5, 'hhk          hhk', 'hhk          khk', '.hk          kk.'), p(3, 6, 'h          k')],
    mini: { copa: [p(0, -3, '...HH.Hhh.hh..', '.HHHhHhhhhhhk.', 'HHhkhhhkhhkhhk', 'Hhhhhkhhhhhhkk', 'hhkhkk khhkhhk')], cuerpo: [p(0, 2, 'hhk  k  k  khk'), p(0, 3, 'hk          hk', 'h            k'), p(1, 4, 'h          k')] } },
  afro: { copa: [p(0, -5, '.....HHHHhhhh.....', '...HHHHhhhhhhhk...', '..HHHhhhhhhhhhhk..', '.HHHhhhhhhhhhhhhk.', '.HHhhhhhhhhhhhhhk.', 'HHhhhhhhhhhhhhhhkk', 'HHhhhhhhhhhhhhhhkk', 'Hhhhhhhhhhhhhhhhkk', 'Hhhhkkhhhhhkkhhhkk')],
    cuerpo: [p(0, 4, 'hhhk           hkk'), p(0, 5, 'hhhk          hhkk', 'hhk            hkk', '.hk            kk.')],
    mini: { copa: [p(0, -4, '...HHHHhhhh...', '.HHHhhhhhhhhk.', 'HHHhhhhhhhhhhk', 'HHhhhhhhhhhhkk', 'Hhhhhhhhhhhhkk', 'Hhhkkhhhhkkhkk')], cuerpo: [p(0, 2, 'hhk        khk'), p(0, 3, 'hk          hk', 'h            k')] } },
  coleta: { copa: [p(2, -1, '...HHHHhhhh...', '.HHHhhhhhhhhk.', 'HHhhhhhhhhhhkk', 'HHhhhhhhhkhhhk', 'Hhhhhhkkk  hkk')],
    cuerpo: [p(2, 4, 'hhkk       khk'), p(2, 5, 'hk          hk'), p(3, 6, 'h          k')],
    detras: [p(16, -1, '.Hh.', 'Hhhk', 'khhk', 'khhk', '.hhk', '.hhk', '.hhk', '.hk.', '.k..')],
    mini: { copa: [p(0, -2, '...HHHHhhhh...', '.HHHhhhhhhhhk.', 'HHhhhhhhhhhhkk', 'Hhhhhhhkkkhhkk')], cuerpo: [p(0, 2, 'hhkk       khk'), p(0, 3, 'hk          hk'), p(1, 4, 'h          k')], detras: [p(13, -1, '.Hh', 'Hhk', 'khk', 'khk', '.hk', '.hk', '.k.')] } },
  mono: { copa: [p(2, -5, '.....Hhhh.....', '....HHhhhk....', '....Hhhhhk....', '.....khhk.....', '...HHHhhhhh...', '.HHHhhhhhhhhk.', 'HHhhhhhhhhhhkk', 'Hhhhhhkkhhhhhk', 'Hhhhkk  kkhhkk')],
    cuerpo: [p(2, 4, 'hhk        khk'), p(2, 5, 'hk          hk'), p(3, 6, 'h          k')],
    mini: { copa: [p(0, -5, '.....Hhhh.....', '....HHhhhk....', '.....khhk.....', '...HHHhhhhh...', '.HHHhhhhhhhhk.', 'HHhhhhhhhhhhkk', 'Hhhhkkkkkhhhkk')], cuerpo: [p(0, 2, 'hhk        khk'), p(0, 3, 'hk          hk'), p(1, 4, 'h          k')] } },
  trenzas: { copa: [p(2, -1, '...HHHkhhhh...', '.HHHhhkhhhhhk.', 'HHhhhhkhhhhhkk', 'Hhhhhkkkhhhhhk', 'Hhhkk   kkhhkk')],
    cuerpo: [p(2, 4, 'hhk        khk'), p(1, 5, '.hk          hk.', 'hhk          hhk', 'Hhk          hkk', 'khk          khk', 'Hhk          hhk', 'khk          kkk', 'aaa          aan'), p(1, 12, 'hk            kk')],
    mini: { copa: [p(0, -2, '...HHHkhhhh...', '.HHHhhkhhhhhk.', 'HHhhhkkkhhhhkk', 'Hhhkk   kkhhkk')], cuerpo: [p(0, 2, 'hhk        khk'), p(0, 3, 'hk          hk', 'hk          hk', 'hk          kk', 'hk          hk', 'kh          kk', 'aa          an', 'hk          kk')] } },
  cresta: { copa: [p(2, -5, '......HH......', '.....HHhh.....', '.....HHhhk....', '....HHhhhk....', '....HHhhhk....', '....HHhhhk....', '    HHhhhk    ', '     Hhhk     ', '      kk      ')],
    cuerpo: [p(3, 4, 'k          k', 'k          k')],
    mini: { copa: [p(0, -5, '......HH......', '.....HHhh.....', '.....HHhhk....', '....HHhhhk....', '....HHhhhk....', '    HHhhhk    ', '     Hhhk     ', '      kk      ')], cuerpo: [p(1, 2, 'k          k', 'k          k')] } },
  rapado: { copa: [p(3, 1, '..HHhhhhhh..', '.Hhhhhhhhhk.', 'Hhhhhhhhhhhk')],
    cuerpo: [p(3, 4, 'hk        kk', 'h          k')],
    mini: { copa: [p(1, 0, '...HHhhhh...', '.Hhhhhhhhhk.')], cuerpo: [p(1, 2, 'hhk      khk', 'h          k')] } },
  calvo: { mini: {} }
};

/* ── la cara ── */
const CARAS = {
  normal: { mini: {} },
  pestanas: { cuerpo: [p(4, 6, 'e'), p(13, 6, 'e')],
    mini: { cuerpo: [p(2, 4, 'e'), p(11, 4, 'e')] } },
  cejas: { cuerpo: [p(5, 4, 'kk    kk')],
    mini: { cuerpo: [p(3, 2, 'kk    kk')] } },
  pecas: { cuerpo: [p(4, 8, 'z z'), p(11, 8, 'z z')],
    mini: { cuerpo: [p(2, 6, 'z z'), p(9, 6, 'z z')] } }
};

/* ── la barba ── */
const BARBAS = {
  ninguna: { mini: {} },
  dias: { cuerpo: [p(3, 7, 'z          z', 'zz        zz', 'zzzzzxxzzzzz', '.zzzzzzzzzz.')],
    mini: { cuerpo: [p(1, 5, 'z          z', 'zz        zz', 'zzzzzxxzzzzz', '.zzzzzzzzzz.')] } },
  bigote: { cuerpo: [p(6, 8, ' hhhk ', 'hh  hk')],
    mini: { cuerpo: [p(4, 6, ' hhhk ', 'hh  hk')] } },
  perilla: { cuerpo: [p(7, 10, 'hhhk', ' hk ')],
    mini: { cuerpo: [p(5, 8, 'hhhk', ' hk ')] } },
  barba: { cuerpo: [p(3, 7, 'h          k', 'hhhhhhhhhhkk', 'Hhhhhrrhhhhk', ' Hhhhhhhhkk ', '  kkkkkkkk  ')],
    mini: { cuerpo: [p(1, 5, 'h          k', 'hhhhhhhhhhkk', 'Hhhhhrrhhhhk', ' Hhhhhhhhkk ')] } },
  larga: { cuerpo: [p(3, 7, 'h          k', 'hhhhhhhhhhkk', 'Hhhhhrrhhhhk', 'Hhhhhhhhhhkk', ' Hhhhhhhhkk ', '  Hhhhhhkk  ', '   hhhhkk   ', '    hhk     ')],
    mini: { cuerpo: [p(1, 5, 'h          k', 'hhhhhhhhhhkk', 'Hhhhhrrhhhhk', 'Hhhhhhhhhhkk', ' Hhhhhhhhkk ', '  hhhhhhkk  ', '   hhhkk    ')] } }
};

/* ── las gafas ── */
const GAFAS = {
  ninguna: { mini: {} },
  redondas: { delante: [p(3, 5, ' yyy    yyy ', 'yv  yyyy  vy', 'yv  y  y  vy', ' yyy    yyy ')],
    mini: { delante: [p(1, 3, ' yyy    yyy ', 'yv  yyyy  vy', 'yv  y  y  vy', ' yyy    yyy ')] } },
  cuadradas: { delante: [p(3, 5, 'lllll  lllll', 'lv  llll  vl', 'lv  l  l  vl', 'lllll  lllll')],
    mini: { delante: [p(1, 3, 'lllll  lllll', 'lv  llll  vl', 'lv  l  l  vl', 'lllll  lllll')] } },
  sol: { delante: [p(3, 5, 'llllllllllll', ' iIIi  iIIi ', ' iIii  iIii ', '  ii    ii  ')],
    mini: { delante: [p(1, 3, 'llllllllllll', ' iIIi  iIIi ', ' iIii  iIii ', '  ii    ii  ')] } }
};

/* ── la ropa de arriba ── (mangas: a qué letra va cada una de m M f F) */
const CORTA = { m: 't', M: 'd', f: 's', F: 'z' }, LARGA = { m: 't', M: 'd', f: 't', F: 'd' }, BLANCA = { m: 'w', M: 'W', f: 'w', F: 'W' }, NADA = { m: 's', M: 'z', f: 's', F: 'z' };
const ROPA = {
  camiseta: { mangas: CORTA, mini: {} },
  rayas: { mangas: CORTA,
    cuerpo: [p(5, 12, 'wwwwwwwW'), p(5, 14, 'wwwwwwWW')],
    mini: { cuerpo: [p(3, 10, 'wwwwwwWW')] } },
  sudadera: { mangas: LARGA,
    cuerpo: [p(5, 11, 'TTd  dTd'), p(7, 12, 'w  w'), p(6, 14, 'dttttd')],
    mini: { cuerpo: [p(3, 9, 'TTd  dTd'), p(5, 10, 'w  w')] } },
  camisa: { mangas: LARGA,
    cuerpo: [p(6, 11, 'ww  wW'), p(7, 12, 'wddW'), p(8, 13, 'd', 'd')],
    mini: { cuerpo: [p(4, 9, 'ww  wW'), p(5, 10, 'wddW'), p(6, 11, 'd')] } },
  chaqueta: { mangas: LARGA,
    cuerpo: [p(6, 11, 'Tw  wT'), p(6, 12, 'TwwwWd', 'dwwwWd', 'dwwwWd')],
    mini: { cuerpo: [p(4, 9, 'Tw  wT'), p(4, 10, 'TwwwWd', 'dwwwWd')] } },
  bata: { mangas: BLANCA,
    cuerpo: [p(5, 11, 'wwt  tww', 'wwWttWww', 'wwWttWwW', 'wwwWWwwW', 'wwwWWwwW', 'ww    wW')],
    mini: { cuerpo: [p(3, 9, 'wwt  tww', 'wwWttWwW', 'wwWttWwW')] } },
  peto: { mangas: CORTA,
    cuerpo: [p(5, 11, ' b    b ', ' b    c ', ' bbbbbc ', 'BbbBbbbc')],
    mini: { cuerpo: [p(3, 9, ' b    b ', ' b    c ', ' bbbbbc ')] } },
  tirantes: { mangas: NADA,
    cuerpo: [p(5, 11, 'stssssds')],
    mini: { cuerpo: [p(3, 9, 'stssssds')] } }
};

/* ── la de abajo ── */
const ABAJO = {
  pantalon: { mini: {} },
  corto: { cuerpo: [p(5, 17, 'Sss  ssz')], mini: {} },
  falda: { cuerpo: [p(5, 15, 'Bbbbbbbc'), p(3, 16, 'Bbbcbbcbbbcc'), p(5, 17, 'Sss..ssz')], mini: {} }
};

/* ── en la cabeza ── (pelo: lo que se ve con ello puesto: todo, los lados o nada) */
const CABEZA = {
  nada: { pelo: 'all', mini: {} },
  gorra: { pelo: 'sides',
    copa: [p(2, -2, '....GGqGgg....', '..GGGgqGgggq..', '.GGgggqGggggq.', '.GGgggqGggggq.', '.Gggggggggggq.', 'GGGGGGGggggggq', 'gggggggggggqqq', ' qqqqqqqqqqqq ')],
    mini: { copa: [p(0, -3, '....GGqGgg....', '..GGGgqGgggq..', '.GGgggqGggggq.', 'GGGGGGGggggggq', 'gggggggggggqqq', ' qqqqqqqqqqqq ')] } },
  lana: { pelo: 'sides',
    copa: [p(2, -4, '.....wwwW.....', '.....wwWW.....', '....GGgggg....', '..GGGgggggqq..', '.GGgggggggggq.', '.Gggggggggggq.', 'GGqGgqggqgqgqq', 'Ggqggqggqgqgqq', 'ggqggqggqgqgqq')],
    mini: { copa: [p(0, -4, '.....wwwW.....', '....GGgggg....', '..GGggggggqq..', '.GGgggggggggq.', 'GGqGgqggqgqgqq', 'ggqggqggqgqgqq')] } },
  sombrero: { pelo: 'sides',
    copa: [p(0, -3, '.....GGg.gggq.....', '....GGggqgggqq....', '....GGgggggggq....', '....Gggggggggq....', '....llllllllll....', '.GGGGggggggggggqq.', 'GGgggggggggggggqqq', '.qqqqqqqqqqqqqqqq.')],
    mini: { copa: [p(0, -4, '...GGg.gggq...', '...Gggqgggq...', '...Gggggggq...', '...llllllll...', 'GGGggggggggqqq', 'qqqqqqqqqqqqqq')] } },
  boina: { pelo: 'sides',
    copa: [p(0, -3, '........gq........', '....GGGGggggg.....', '..GGGggggggggggq..', '.GGgggggggggggggq.', '.Ggggggggggggggqq.', '..qgggggggggggqq..', '   qqqqqqqqqqqq   ')],
    mini: { copa: [p(0, -3, '......gq......', '..GGGgggggg...', 'GGGggggggggggq', 'Ggggggggggggqq', '.qqqqqqqqqqqq.')] } },
  panuelo: { pelo: 'none',
    copa: [p(2, -1, '...GGGggggg...', '.GGGggggggggq.', 'GGggggggggggqq', 'Gggggggggggggq', 'Gggqqqqqqqqggq', 'Ggq        qgq')],
    cuerpo: [p(2, 5, 'Gg          gq', 'Gg          gq', 'Gg          gq', 'Ggg        ggq', 'gggq      qggq', '.ggggqqqqgggq.', '.GGggggggggqq.', '  ggggggggqq  ', '   qqqqqqq    ')],
    mini: { copa: [p(0, -2, '...GGGggggg...', '.GGGggggggggq.', 'GGggggggggggqq', 'Gggqqqqqqqqggq', 'Ggq        qgq')], cuerpo: [p(0, 3, 'Gg          gq', 'Gg          gq', 'Gg          gq', 'Ggg        ggq', 'gggq      qggq', '.ggggqqqqgggq.', '.GGggggggggqq.', '  ggggggggqq  ')] } },
  cascos: { pelo: 'all',
    copa: [p(1, -2, '    GGGgggggq   ', '  GGg      gqq  ', ' GG          qq ', ' G            q ', ' G            q ', ' G            q ')],
    delante: [p(0, 5, ' GG            gq ', 'GGg            ggq', 'GGg            ggq', ' gq            qq ')],
    mini: { copa: [p(0, -3, '   GGGggggq   ', '  G        q  ', ' G          q ', 'G            q')], delante: [p(-1, 3, ' G            q ', 'GG            gq', 'GG            gq', ' g            q ')] } },
  corona: { pelo: 'all',
    copa: [p(4, -4, 'G...Gg...g', 'GG.GGgg.gq', 'GgGggggggq', 'GggwggWggq', 'qqqqqqqqqq')],
    mini: { copa: [p(2, -4, 'G...Gg...g', 'GG.GGgg.gq', 'GggwggWggq', 'qqqqqqqqqq')] } },
  lazo: { pelo: 'all',
    copa: [p(9, -3, 'Gg     gq', 'GggG Gggq', 'GgggqGggq', 'GggqqqGgq', 'gq     qq')],
    mini: { copa: [p(6, -4, 'Gg    gq', 'GggGGggq', 'GggqqGgq', 'gq    qq')] } }
};

/* ── y algo más ── */
const EXTRA = {
  nada: { mini: {} },
  mochila: { cuerpo: [p(5, 11, 'A      a', 'A      n', 'A      n', 'a      n')],
    detras: [p(2, 10, '..AAAAaaaaaa..', 'AAaaaaaaaaaann', 'Aaaaaaaaaaaaan', 'Aaaaaaaaaaaann', 'aaaaaaaaaaaann')],
    mini: { cuerpo: [p(3, 9, 'A      a', 'A      n', 'a      n')], detras: [p(0, 9, 'AAaaaaaaaaaann', 'Aaaaaaaaaaaann', 'aaaaaaaaaaaann')] } },
  bufanda: { cuerpo: [p(4, 10, 'AAaaaaaaaa', 'aAAaaaaann'), p(10, 12, 'Aan', 'Aan', 'n n')],
    mini: { cuerpo: [p(2, 8, 'AAaaaaaaaa', 'aAAaaaaann'), p(8, 10, 'Aan', 'n n')] } },
  pajarita: { cuerpo: [p(6, 11, 'AannAn', 'an  an')],
    mini: { cuerpo: [p(4, 9, 'AannAn', 'an  an')] } },
  capa: { cuerpo: [p(4, 11, 'AAaa  aann')],
    detras: [p(1, 11, '.AAaaaaaaaaaann.', 'AAaaaaaaaaaaaann', 'AAaaaaaaaaaaaann', 'Aaaaaaaaaaaaaann', 'Aaaaaaaaaaaaaann', 'aaaaaaaaaaaaannn', 'aannaaannaaannnn')],
    mini: { cuerpo: [p(2, 9, 'AAaa  aann')], detras: [p(0, 9, '.Aaaaaaaaaaan.', 'Aaaaaaaaaaaann', 'aaaaaaaaaaaann')] } }
};

/* El orden es el de la pantalla del creador; al pintar mandan CAPAS (lo de abajo, antes). */
const APARTADOS = { hair: PELOS, face: CARAS, beard: BARBAS, glasses: GAFAS, hat: CABEZA, top: ROPA, bottom: ABAJO, extra: EXTRA };
const CAPAS = ['bottom', 'top', 'extra', 'face', 'beard', 'hair', 'hat', 'glasses'];
const DE_SERIE = {
  // El avatar de Adrián, el de adrianblanco.es: gorra gris, camiseta negra, mochila, vaquero y botas
  adrian: { skin: 'melocoton', hair: 'corto', hairColor: 'castano', face: 'normal', beard: 'ninguna', glasses: 'ninguna', hat: 'gorra', hatColor: 'gris', top: 'camiseta', topColor: 'negro', bottom: 'pantalon', bottomColor: 'marino', extra: 'mochila', extraColor: 'gris' },
  // Con el que empieza quien abre el creador por primera vez
  inicio: { skin: 'dorada', hair: 'despeinado', hairColor: 'castano', face: 'normal', beard: 'ninguna', glasses: 'ninguna', hat: 'nada', hatColor: 'rojo', top: 'sudadera', topColor: 'turquesa', bottom: 'pantalon', bottomColor: 'marino', extra: 'nada', extraColor: 'rojo' }
};

module.exports = { FIJOS, TINTAS, COLORES, CUERPO, APARTADOS, CAPAS, DE_SERIE };
