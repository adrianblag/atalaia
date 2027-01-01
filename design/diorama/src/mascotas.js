'use strict';
/* Dueño: mascotas.
 *
 * Las mascotas que pueden hacer la guardia: la oficial (Moucho), las demás de la librería, Clawd y Arco, y las piezas
 * del personaje a medida. Aquí está solo el arte; cómo se monta cada pose lo sabe src/taller.js.
 *
 * Cada figura de F, en coordenadas de su dibujo base y sin contorno (lo pone el taller):
 *   pal      sus colores (o = contorno). Los del gorro de la época son de todas: GORRO
 *   filas    de frente, 18-20 de ancho; la luz entra por la izquierda
 *   detras · encima   parches por detrás, y su propio sombrero, que cede el sitio al gorro de la época
 *   talle    la fila del cuerpo que se quita al encoger (respira, se cansa, duerme)
 *   catalejo dónde nace el catalejo respecto a los pies
 *   ojos     {cerrados, cansados, felices} · brazos {medio, arriba}: para saludar y avisar
 *   gorros   {navidad}: uno por época. Al llegar otra fiesta se añade aquí su gorro en cada figura, y nada más
 *   apaga    caracteres que cambian al dormir (la luz del faro, la de la luciérnaga)
 *   icono    lo que se le recorta en la bandeja si mide más de 18 de ancho
 *   mini     el dibujo de 14 × 12 para la cabecera del panel y la bandeja a 16 px, con sus ojos y sus gorros
 *   tallas   dibujos propios para otros tamaños de la bandeja (20, 24, 28 o 32)
 */
const U = require('./util'), Taller = require('./taller'), C = require('./creador');

const p = (x, y, ...filas) => ({ x, y, rows: filas });
// Los colores del gorro: rojo, su sombra, su luz, lana y su sombra.
const GORRO = { 1: '#D8344A', 2: '#A3203A', 3: '#F4737C', 4: '#FFF8EC', 5: '#D5CDE0' };
const GORRITO = ['..3311....', '.31111244.', '3111111244', '4444444444', '5444444445'];   // el de casi todas las miniaturas
const F = {};

/* ───────────── las de la casa ───────────── */
F.moucho = {
  pal: { o: '#1A1D3A', l: '#8FA6D6', b: '#5A70A8', d: '#3D4F82', f: '#FBEBCB', g: '#DDBF92', y: '#FFB931', Y: '#FFDD78', e: '#17142B', w: '#FFFFFF', k: '#F08A2C', K: '#C4621C' },
  filas: [
    '.b..............d.',
    '.bb............bd.',
    '.lbbbllllllbbbbbd.',
    '.lbbbbblbbbbbbbbd.',
    '.bbffffbbbbffffbd.',
    '.bffYyffbbffYyffd.',
    '.bfYweyffffYweyfd.',
    '.bfyeeyfkkfyeeyfd.',
    '.bffyyffkkffyyffd.',
    '.bbffffbKKbffffbd.',
    'lbbbbbbffffbbbbbbd',
    'lbdbbgfgffgfgbdbbd',
    'lbdbbfgffffgfbdbbd',
    'lbdbbffgffgffbdbbd',
    '.bdbbfffggfffbdbd.',
    '..bbbbffffffbbbd..',
    '....kkk....kkk....'],
  talle: 12, catalejo: [4, -15],
  ojos: {
    cerrados: [p(3, 5, 'bbbb', 'bbbb', 'ebbe', 'feef'), p(11, 5, 'bbbb', 'bbbb', 'ebbe', 'feef')],
    cansados: [p(3, 5, 'bbbb', 'eeee', 'yeey'), p(11, 5, 'bbbb', 'eeee', 'yeey')],
    felices: [p(3, 5, 'ffff', 'feef', 'effe', 'ffff'), p(11, 5, 'ffff', 'feef', 'effe', 'ffff')] },
  brazos: {
    medio: [p(16, 10, 'bbbd', 'bbd ', 'd.  ', 'd.  ', '..  '), p(18, 6, '  lbd', ' lbbd', 'lbbd ', 'bbd  ')],
    arriba: [p(16, 10, 'bbbd', 'bbd ', 'd.  ', 'd.  ', '..  '), p(18, 2, ' lb ', 'lbbd', 'lbbd', 'lbbd', 'lbbd', 'lbbd', 'bbd ', 'bbd ')] },
  gorros: { navidad: [p(3, -5, '    33111    ', '   3111111   ', '  31111112   ', '  31111122 4 ', ' 31111112 444', ' 311111112 45', '4444444444445', '5444444444455')] },
  mini: { filas: [
      'b............d',
      'bb..llllll..bd',
      'lbbbbbbbbbbbbd',
      'bfYyyfbbfYyyfd',
      'bfyeyfkkfyeyfd',
      'bfyyyfkkfyyyfd',
      'bbfffbKKbfffbd',
      'bbbbbffffbbbbd',
      'bdbbgffffgbbdd',
      'bdbbfgffgfbbdd',
      '.bbbbffffbbbd.',
      '...kk....kk...'],
    cerrados: [p(2, 3, 'bbb', 'bbb', 'eee'), p(9, 3, 'bbb', 'bbb', 'eee')], cansados: [p(2, 3, 'bbb', 'eee', 'yey'), p(9, 3, 'bbb', 'eee', 'yey')], 
    felices: [p(2, 3, 'fff', 'fef', 'efe'), p(9, 3, 'fff', 'fef', 'efe')],
    gorros: { navidad: [p(2, -3, ...GORRITO)] } } };

// El mismo búho con sueste, el gorro de agua de los marineros; en Navidad, el sueste es rojo y lleva su borla.
F.marineiro = Object.assign({}, F.moucho, {
  pal: Object.assign({}, F.moucho.pal, { a: '#FFC531', A: '#FFE88F', q: '#D98E1F', Q: '#A8641A' }), borde: '#FFE08A',
  encima: [p(0, 0, '..................', '..................'), p(-1, 2, ' AAAAaaaaaaaaaaaaqq ', 'AAaaaaaaaaaaaaaaaaqq', 'QQ                QQ'),
    p(3, -3, '   AAAaaa   ', ' AAAaaaaaaq ', 'AAaaaaaaaaqq', 'Aaaaaaaaaaaq', 'qqqqqqqqqqqq')],
  gorros: { navidad: [p(0, 0, '..................', '..................'), p(-1, 2, ' 444444444444444445 ', '44444444444444444455', '55                55'),
    p(3, -3, '   333111   ', ' 3331111112 ', '331111111122', '311111111112', '222222222222'), p(7, -5, ' 44 ', '4445')] },
  icono: [p(-1, 3, '.'), p(-1, 4, '.'), p(18, 3, '.'), p(18, 4, '.')],
  mini: { filas: [
      '....AAaaaa....',
      '...AAaaaaaq...',
      '...qqqqqqqq...',
      'AAAaaaaaaaaaqq',
      'bfYyyfbbfYyyfd',
      'bfyeyfkkfyeyfd',
      'bfyyyfkkfyyyfd',
      'bbfffbKKbfffbd',
      'bbbbbffffbbbbd',
      'bdbbgffffgbbdd',
      '.bbbbffffbbbd.',
      '...kk....kk...'],
    cerrados: [p(2, 4, 'bbb', 'bbb', 'eee'), p(9, 4, 'bbb', 'bbb', 'eee')], cansados: [p(2, 4, 'bbb', 'eee', 'yey'), p(9, 4, 'bbb', 'eee', 'yey')],
    felices: [p(2, 4, 'fff', 'fef', 'efe'), p(9, 4, 'fff', 'fef', 'efe')],
    gorros: { navidad: [p(0, 0, '    331111    ', '   33111112   ', '   22222222   ', '44444444444455'), p(6, -2, '44', '45')] } } });

F.lince = {
  pal: { o: '#3A1F1A', a: '#E2A650', l: '#F9CF86', d: '#B87734', c: '#FFF1D6', C: '#E9CFA6', s: '#94592B', e: '#241318', y: '#8FD14A', Y: '#DDF59A', k: '#D96A5A', p: '#F0B0A0' },
  filas: [
    '.e..............e.',
    '.ee............ee.',
    '.eaa..........aae.',
    '.lapa.llaadd.apad.',
    '.lappalassadappad.',
    '..laasaassaasaad..',
    '..laaaaaaaaaaaad..',
    '..lccccaaaaccccd..',
    '..ceeecaaaaceeec..',
    '.ccyeycaaaacyeycc.',
    'cccyeyccccccyeyccc',
    '.ccccccckkccccccc.',
    'c.cccccceecccccc.c',
    '..csccecccceccsc..',
    '....laccccccad....',
    '...lsaccccccasd...',
    '...laaccccccaad...',
    '...cccaccccaccc...'],
  talle: 15, catalejo: [4, -13],
  ojos: {
    cerrados: [p(4, 8, 'ccc', 'ccc', 'eee'), p(11, 8, 'ccc', 'ccc', 'eee')],
    cansados: [p(4, 8, 'ccc', 'eee', 'yey'), p(11, 8, 'ccc', 'eee', 'yey')],
    felices: [p(4, 8, 'ccc', 'cec', 'ece'), p(11, 8, 'ccc', 'cec', 'ece')] },
  brazos: {
    medio: [p(14, 10, '     cc', '    aac', '   aad ', '  aad  ', 'aaad   ')],
    arriba: [p(14, 6, '    cc ', '    ccc', '    aad', '    aad', '    aad', '    aad', '   aad ', '  aad  ', 'aaad   ')] },
  gorros: { navidad: [p(4, -3, '   331    ', '  31112   ', ' 3111122  ', ' 311112 44', '4444444444', ' 54444445 ')] },
  mini: { filas: [
      'e............e',
      'ea..........ae',
      'lpa.llaadd.apd',
      'lppalassadappd',
      '.laasaaaasaad.',
      '.lcccaaaacccd.',
      '.ceeecaaceeec.',
      'ccyeyccccyeycc',
      'cccccckkcccccc',
      '.ccccceeccccc.',
      '..lceccccecd..',
      '..ccaccccacc..'],
    cerrados: [p(2, 6, 'ccc', 'eee'), p(9, 6, 'ccc', 'eee')], cansados: [p(2, 6, 'ccc', 'eee', ' y '), p(9, 6, 'ccc', 'eee', ' y ')], 
    felices: [p(2, 6, 'cec', 'ece'), p(9, 6, 'cec', 'ece')],
    gorros: { navidad: [p(2, -2, ...GORRITO)] } } };

F.vagalume = {
  pal: { o: '#22123A', a: '#7B45B0', A: '#B07FE0', d: '#532C82', y: '#FFE06B', Y: '#FFF9D6', q: '#F7B52E', Q: '#D98A1C', e: '#180F2C', w: '#FFFFFF', v: '#E4F6FF', V: '#A9D4F0', p: '#F59AB0' },
  filas: [
    '..yq..........yq..',
    '...d..........d...',
    '...dd.AAAAaa.dd...',
    '....dAAAaaaadd....',
    '...AAAaaaaaaaad...',
    '..AAaaaaaaaaaadd..',
    '..Aawwwaaaawwwad..',
    '..Aaweeaaaaweead..',
    '..Aaweeaaaaweead..',
    '..Aawwwaaaawwwad..',
    '..Aapaaeaaeaapdd..',
    '...aaaaaeeaaadd...',
    '.....aaaaaadd.....',
    '.....YYyyyyyq.....',
    '.....Yyyyyyyq.....',
    '.....yyyyyyqq.....',
    '......yyyqqQ......'],
  detras: [p(-3, 4, 'vv    ', 'vVvv  ', 'vvVVv ', ' vvVVv', '  vvVV', '   vvV', '    vV'), p(15, 4, '    vv', '  vvVv', ' vVVvv', 'vVVvv ', 'VVvv  ', 'Vvv   ', 'Vv    ')],
  talle: 11, catalejo: [4, -13],
  ojos: {
    cerrados: [p(4, 6, 'aaa', 'aaa', 'eee', 'aaa'), p(11, 6, 'aaa', 'aaa', 'eee', 'aaa')],
    cansados: [p(4, 6, 'ddd', 'eee', 'wee'), p(11, 6, 'ddd', 'eee', 'wee')],
    felices: [p(4, 6, 'aaa', 'aea', 'eae', 'aaa'), p(11, 6, 'aaa', 'aea', 'eae', 'aaa')] },
  brazos: {
    medio: [p(15, 8, '    Aa', '   Aad', '  ad  ', 'aad   ')],
    arriba: [p(15, 5, '   Aa ', '   Aad', '   Aad', '   ad ', '   ad ', '  ad  ', 'aad   ')] },
  gorros: { navidad: [p(2, 0, '..', '..', '...'), p(14, 0, '..', '..'), p(13, 2, '..'), p(3, -4, '    33111    ', '   3111111   ', '  31111112   ', '  31111122 4 ', ' 31111112 444', ' 311111112 45', '4444444444445', '5444444444455')] },
  apaga: { y: 'Q', Y: 'q', q: 'Q' },
  mini: { filas: [
      '.yq........yq.',
      '..d........d..',
      '..d.AAAaaa.d..',
      'v..AAaaaaad..v',
      'vV.Aaaaaaad.Vv',
      'vVvAwwaawwdvVv',
      '.vVAweaawedVv.',
      '..vAaaaaaadv..',
      '...aaaeeadd...',
      '....YYyyyq....',
      '....Yyyyyq....',
      '.....yyqq.....'],
    cerrados: [p(4, 5, 'aa', 'ee'), p(8, 5, 'aa', 'ee')], cansados: [p(4, 5, 'dd'), p(8, 5, 'dd')], 
    felices: [p(3, 5, ' ee ', 'eaae'), p(7, 5, ' ee ', 'eaae')],
    gorros: { navidad: [p(1, 0, '..', '..', '..'), p(11, 0, '..', '..', '..'), p(2, -2, ...GORRITO)] }, apaga: { y: 'Q', Y: 'q', q: 'Q' } } };

F.meiga = {
  pal: { o: '#1D1433', v: '#6A4BB8', V: '#A88BF2', x: '#4A3389', b: '#F2BE48', B: '#C98A2A', h: '#EE7A3C', H: '#FFA766', j: '#C2562A', s: '#FFE0C4', S: '#EDB491', e: '#241533', w: '#FFFFFF', p: '#F59A8A' },
  filas: [
    '...........Vvx....',
    '.........VVvxx....',
    '.......VVvvx......',
    '......VVvvvx......',
    '.....VVvvvvvx.....',
    '....VVvvvvvvvx....',
    '....bbbbbbbbbB....',
    'VVVVvvvvvvvvvvvxxx',
    '..HhSSSSSSSSSShj..',
    '..HhsssssssssShj..',
    '..Hhseesssseeshj..',
    '..Hhseesssseeshj..',
    '..Hhpssssssssphj..',
    '..Hhhsssssssshhj..',
    '...hVVvvbbvvxxj...',
    '...VVvvvvvvvvxx...',
    '..VVvvvvvvvvvvxx..',
    '....xxx....xxx....'],
  talle: 15, catalejo: [4, -13],
  ojos: {
    cerrados: [p(4, 10, ' ss', 'eee'), p(11, 10, 'ss ', 'eee')],
    cansados: [p(4, 10, ' SS', 'eee'), p(11, 10, 'SS ', 'eee')],
    felices: [p(4, 10, ' ee', 'ess'), p(11, 10, 'ee ', 'sse')] },
  brazos: {
    medio: [p(15, 11, '    ss', '  VvvS', ' Vvx  ', 'vvx   ')],
    arriba: [p(15, 8, '   ss', '   sS', '  Vvx', '  Vvx', '  Vx ', '  vx ', ' vx  ', 'vx   ')] },
  gorros: { navidad: [p(0, -1, '             44   ', '           34445  ', '         3112455  ', '       331112     ', '      331112      ', '     33111112     ', '    3311111112    ', ' 4444444444444444 ', '444444444444444455')] },
  mini: { filas: [
      '........Vvx...',
      '......VVvx....',
      '.....VVvvx....',
      '....bbbbbbB...',
      'VVVvvvvvvvvxxx',
      '..hSSSSSSSSh..',
      '..hsessssesh..',
      '..hsessssesh..',
      '..hpsssssspj..',
      '..hhsssssshj..',
      '...VVvbbvxx...',
      '..VVvvvvvvxx..'],
    cerrados: [p(3, 6, ' s ', 'eee'), p(8, 6, ' s ', 'eee')], cansados: [p(4, 6, 's ', 'ee'), p(8, 6, ' s', 'ee')], 
    felices: [p(3, 6, ' e ', 'ese'), p(8, 6, ' e ', 'ese')],
    gorros: { navidad: [p(9, -1, '44', '44', '  '), p(5, 1, '  33', ' 311', '33112'), p(0, 4, '44444444444444')] } } };

F.trasno = {
  pal: { o: '#1B2A24', g: '#8CC063', G: '#BFE58A', d: '#5E9142', h: '#C8492F', H: '#EE7A50', x: '#8E2B25', b: '#F2BE48', B: '#C98A2A', w: '#FFFFFF', y: '#FFE27A', e: '#1A1A2A', p: '#E58F7A', t: '#8A5C3C', T: '#B98658', u: '#5E3C26' },
  filas: [
    '.............HHx....',
    '...........HHhhxx...',
    '.........HHhhx..x...',
    '........Hhhhx.......',
    '......HHhhhhhx......',
    '.....HHhhhhhhhx.....',
    '....bbbbbbbbbbbB....',
    'GG..GGggggggggdd..dd',
    'GpgGGggggggggggddgpd',
    '.Gpgwwwggggggwwwgpd.',
    '..ggweeggggggeewgd..',
    '....weeggggggeew....',
    '....gpgggddgggpd....',
    '.....eggggggggee....',
    '......eewweeed......',
    '.....GTTttttuud.....',
    '....gg.bbbbbb.dd....',
    '......tt....uu......'],
  talle: 15, catalejo: [5, -13],
  ojos: {
    cerrados: [p(4, 9, 'ggg', 'ggg', 'eee'), p(13, 9, 'ggg', 'ggg', 'eee')],
    cansados: [p(4, 9, 'ggg', 'eee', 'wee'), p(13, 9, 'ggg', 'eee', 'eew')],
    felices: [p(4, 9, 'geg', 'ege', 'ggg'), p(13, 9, 'geg', 'ege', 'ggg')] },
  brazos: {
    medio: [p(15, 12, '    Ggd', '   ggg ', '  gd   ', 'ggd    ')],
    arriba: [p(15, 10, '     Gg', '    Ggd', '    gg ', '   gd  ', '  gd   ', 'ggd    ')] },
  gorros: { navidad: [p(4, 5, '444444444444', '444444444445', '555555555555'), p(12, -1, ' 44 ', '4444', '4445', ' 455'), p(16, 1, '..', '..')] },
  mini: { filas: [
      '........HHx...',
      '......HHhx.x..',
      '....HHhhhx....',
      '...bbbbbbbB...',
      'G..Gggggggd..d',
      'GgGgggggggggdd',
      '.pgwwggggwwdp.',
      '..gweggggewd..',
      '..ggggddgggd..',
      '...geewweed...',
      '...TTttttuu...',
      '....tt..uu....'],
    cerrados: [p(2, 6, ' gg ', 'geeg'), p(8, 6, ' gg ', 'geeg')], cansados: [p(3, 6, 'gg'), p(9, 6, 'gg')], 
    felices: [p(2, 6, ' ee ', 'egge'), p(8, 6, ' ee ', 'egge')],
    gorros: { navidad: [p(11, 0, '44', '44'), p(3, 3, '444444444')] } } };

F.anima = {
  pal: { o: '#11132B', a: '#5C78D6', A: '#9DB4F7', d: '#3E54A6', n: '#141733', y: '#FFD467', Y: '#FFF6CF', b: '#B87A22', B: '#F2BE48', q: '#FFB03A' },
  filas: [
    '..........Aa......',
    '........AAaad.....',
    '......AAaaaaad....',
    '.....AAaaaaaaad...',
    '....AAaannnnaaad..',
    '....Aaannnnnnaad..',
    '...AAannnnnnnnad..',
    '...AannYynnYynad..',
    '...Aannyynnyynad..',
    '...Aannyynnyynad..',
    '.BAAaannnnnnnaad..',
    'BBB.AAaannnaaaad..',
    'bYb.Aaaaaaaaaaad..',
    'byb.Aaaaaaaaaaadd.',
    'bqb.Aadaaaaadaaad.',
    'bbb.Aadaaaaadaaadd',
    '...Aad.aaad.aad.dd'],
  talle: 12, catalejo: [4, -13],
  ojos: {
    cerrados: [p(6, 7, ' nn', ' nn', 'yyy'), p(11, 7, 'nn ', 'nn ', 'yyy')],
    cansados: [p(6, 7, ' nn', 'nyy', ' qq'), p(11, 7, 'nn ', 'yyn', 'qq ')],
    felices: [p(6, 7, ' yn', 'yny', ' nn'), p(11, 7, 'ny ', 'yny', 'nn ')] },
  brazos: {
    medio: [p(15, 6, '   BBB ', '  BYYyb', '  BYyyb', '  Byqqb', ' Aabbb ', 'aaad   ', 'ad     ')],
    arriba: [p(15, 2, '  BBB ', ' BYYyb', ' BYyyb', ' BYyyb', ' Byqqb', '  bbb ', '   A  ', '  Aad ', ' Aad  ', 'aad   ', 'ad    ')] },
  gorros: { navidad: [p(4, -2, '      44    ', '     4445   ', '     4455   ', '    3311    ', '  3311112   ', ' 331111112  ', '444444444445', '555555555555')] },
  mini: { filas: [
      '.........Aa...',
      '.......AAad...',
      '.....AAaaaad..',
      '....AAannnaad.',
      '....Aannnnnad.',
      '....AnYnnYnad.',
      '....Anynnynad.',
      'BBB.Aannnnnad.',
      'bYb.AAaannaad.',
      'byb.Aaaaaaaad.',
      'bqb.Aadaaadaad',
      'bbb.Aad.aad.ad'],
    cerrados: [p(5, 5, ' n', 'yy'), p(9, 5, 'n ', 'yy')], cansados: [p(6, 5, 'n'), p(9, 5, 'n')], 
    felices: [p(5, 5, ' y ', 'yny'), p(8, 5, ' y ', 'yny')],
    gorros: { navidad: [p(3, -1, '     44   ', '     44   ', '  33112   ', ' 31111122 ', '4444444444')] } } };

F.ollo = {
  pal: { o: '#0F2A3A', t: '#2FA79B', T: '#76E0C8', d: '#1C7479', w: '#FFFFFF', W: '#CFE6F2', i: '#F29A2E', I: '#FFCB57', e: '#1A1230', y: '#FFD467', Y: '#FFF6CF', q: '#F5B63C' },
  filas: [
    '.........dddd.....',
    '........d...Yy....',
    '........d...yq....',
    '.....TTTTtttt.....',
    '...TTTttttttttd...',
    '..TTttwwwwwwttdd..',
    '..Tttwwwwwwwwttd..',
    '.TTtwwwIIiiwwwtdd.',
    '.TttwwIIeeiiwwttd.',
    '.TttwwIweeeiwwttd.',
    '.Tttwwieeeeiwwttd.',
    '.TttWwiieeiiwWttd.',
    '..tttWWiiiiWWttd..',
    '..ttttWWWWWWttdd..',
    '...tttttttttddd...',
    '.....ttttdddd.....',
    '....dd......dd....'],
  talle: 14, catalejo: [3, -13],
  ojos: {
    cerrados: [p(4, 5, '  tttttt  ', ' tttttttt ', 'tttttttttt', 'tttttttttt', 'tttttttttt', 'etttttttte', 'teetttteet', ' tteeeett ', '  tttttt  ')],
    cansados: [p(4, 5, '  tttttt  ', ' tttttttt ', 'dddddddddd', 'eeeeeeeeee')],
    felices: [p(4, 9, 'wwIweeeiww', 'wttttttttw', 'tttttttttt', ' tttttttt ', '  tttttt  ')] },
  brazos: {
    medio: [p(17, 7, '   Tt ', '  Tttd', ' tttd ', 'td    ')],
    arriba: [p(17, 3, '  Tt ', ' Tttd', ' Tttd', '  td ', '  td ', ' ttd ', ' td  ', 'td   ')] },
  gorros: { navidad: [p(3, 0, '     ....... ', '     ....... ', '     ....... ', '4444444444445', ' 55555555555 '), p(4, -3, '   33111    ', '  3111111   ', ' 31111112   ', ' 31111122 4 ', '31111112 444', '311111112 45')] },
  mini: { filas: [
      '......dddYy...',
      '......d..yq...',
      '...TTTttttt...',
      '..TTtttttttd..',
      '.TTtwwwwwwttd.',
      '.TtwwIIiiwwtd.',
      '.TtwIweeeiwtd.',
      '.TtwIeeeeiwtd.',
      '.TtWwieeiwWtd.',
      '..ttWWWWWWtd..',
      '...ttttttdd...',
      '....dd..dd....'],
    cerrados: [p(3, 4, ' tttttt ', 'tttttttt', 'tttttttt', 'etttttte', 'teeeeeet', ' tttttt ')], cansados: [p(3, 4, ' tttttt ', 'dddddddd', 'eeeeeeee')], 
    felices: [p(3, 7, 'wIweeeiw', 'wttttttw', ' tttttt ')],
    gorros: { navidad: [p(6, 0, '.....', '.....'), p(2, -2, ...GORRITO)] } } };

F.faro = {
  pal: { o: '#2A1B33', r: '#E04B3C', R: '#FF8570', d: '#A62C34', n: '#3B4470', N: '#7383B8', y: '#FFDB6E', Y: '#FFF6CF', q: '#F5B63C', e: '#2A1B33', w: '#FFF8EA', s: '#CFC2D2', p: '#F2936A' },
  filas: [
    '........Rr........',
    '.......RRrr.......',
    '.....RRRrrrrd.....',
    '...RRRrrrrrrrdd...',
    '...NNNNNNNNNnnn...',
    '...NYYYyyyyyyqn...',
    '...NYeeyyyyeeqn...',
    '...NYeeyyyyeeqn...',
    '...Nypyyeeyypqn...',
    '..NNNNNNNNNNNnnn..',
    '....nnnnnnnnnn....',
    '....wwwwwwwwws....',
    '....wwwwwwwwss....',
    '....Rrrrrrrrrd....',
    '...RRrrrrrrrrdd...',
    '...wwwwwwwwwwss...',
    '...wwwwwwwwwwss...',
    '...nnn......nnn...'],
  talle: 12, catalejo: [4, -15],
  ojos: {
    cerrados: [p(5, 6, 'yy', 'ee'), p(11, 6, 'yy', 'ee')],
    cansados: [p(5, 6, 'pp', 'ee'), p(11, 6, 'pp', 'ee')],
    felices: [p(4, 6, ' ee ', 'eyye'), p(10, 6, ' ee ', 'eyye')] },
  brazos: {
    medio: [p(15, 6, '    ww ', '   wwws', '  Nwws ', 'NNn    ')],
    arriba: [p(15, 2, '   ww ', '  wwws', '  wwws', '   ws ', '   Nn ', '   Nn ', '  Nn  ', 'NNn   ')] },
  gorros: { navidad: [p(3, -3, '    33111      ', '  331111112    ', ' 33111111122   ', ' 3111111112 44 ', '331111111122445', '31111111111124 ', '4444444444455  ', '5555555555555  ')] },
  apaga: { y: 'N', Y: 'N', q: 'n', p: 'N' },
  mini: { filas: [
      '......Rr......',
      '....RRrrrd....',
      '..RRRrrrrrdd..',
      '.NNNNNNNNnnnn.',
      '.NYYYyyyyyyqn.',
      '.NYYeyyyyeyqn.',
      '.NYyeyyyyeyqn.',
      '.Nypyyeeyypqn.',
      'NNNNNNNNNNnnnn',
      '..wwwwwwwwws..',
      '..RRrrrrrrdd..',
      '..wwwwwwwwss..'],
    cerrados: [p(3, 5, ' y ', 'eee'), p(8, 5, ' y ', 'eee')], cansados: [p(4, 5, 'y ', 'ee'), p(8, 5, ' y', 'ee')], 
    felices: [p(3, 5, ' e ', 'eye'), p(8, 5, ' e ', 'eye')],
    gorros: { navidad: [p(1, -2, '   3311     ', '  31111244  ', ' 3111111244 ', '444444444444', '555555555555')] }, apaga: { y: 'N', Y: 'N', q: 'n', p: 'N' } } };

F.torre = {
  pal: { o: '#23263E', L: '#DCE1EF', c: '#A9B1CC', S: '#767E9F', j: '#8B93B2', y: '#FFD467', Y: '#FFF0B5', e: '#1B1730', w: '#FFFFFF', m: '#7DB356', M: '#4F8240', d: '#9A5A34', D: '#6B3A22', k: '#F2BE48', p: '#E9A0A0' },
  filas: [
    '.LLLL..LLLL..LLLL.',
    '.LccS..LccS..LccS.',
    '.LccSLLLccSLLLccS.',
    '.LccccccccccccccS.',
    '..SSSSSSSSSSSSSS..',
    '..LccccccccccccS..',
    '..LcYyyccccYyycS..',
    '..LcyweccccywecS..',
    '..LcyeeccccyeecS..',
    '..LpccccccccccpS..',
    '..LcjjcccccccjjS..',
    '..LccccdddDccccS..',
    '..LMccddddDDcjjS..',
    '..mMmcdddkDDcccS..',
    '.mMmMcddddDDccccS.',
    '.LmcccddddDDccccS.',
    '...SSS......SSS...'],
  talle: 10, catalejo: [4, -13],
  ojos: {
    cerrados: [p(4, 6, 'SSS', 'SSS', 'eee'), p(11, 6, 'SSS', 'SSS', 'eee')],
    cansados: [p(4, 6, 'SSS', 'eee', 'yee'), p(11, 6, 'SSS', 'eee', 'yee')],
    felices: [p(4, 6, 'ccc', 'cec', 'ece'), p(11, 6, 'ccc', 'cec', 'ece')] },
  brazos: {
    medio: [p(16, 6, '   LLS', '   LcS', '  LcS ', 'LccS  ', 'cS    ')],
    arriba: [p(16, 1, '   LL ', '  LccS', '  LccS', '   cS ', '   cS ', '   cS ', '  LcS ', ' LcS  ', 'LcS   ', 'cS    ')] },
  gorros: { navidad: [p(0, -5, '      33111       ', '    33111111      ', '   3311111112     ', '  331111111122    ', '  3111111111 22   ', ' 31111111112  444 ', ' 44444444444444445', '444444444444444455', ' 5555555555555555 ')] },
  mini: { filas: [
      'LLLL.LLLL.LLLL',
      'LccS.LccS.LccS',
      'LccSLLccSLLccS',
      'LccccccccccccS',
      '.SSSSSSSSSSSS.',
      '.LcYyccccYycS.',
      '.LcyeccccyecS.',
      '.LcyeccccyecS.',
      '.LccccccccccS.',
      '.LccccddDcccS.',
      '.LcjccddDcccS.',
      '.LcccddddDccS.'],
    cerrados: [p(3, 5, 'SS', 'SS', 'ee'), p(9, 5, 'SS', 'SS', 'ee')], cansados: [p(3, 5, 'SS', 'ee'), p(9, 5, 'SS', 'ee')], 
    felices: [p(3, 5, 'cc', 'ee', 'cc'), p(9, 5, 'cc', 'ee', 'cc')],
    gorros: { navidad: [p(0, -3, '    33111     ', '  3311111112  ', ' 331111111122 ', '44444444444444', '55555555555555')] } } };

/* ───────────── las de las plataformas ───────────── */
// Clawd y Arco, con los mismos píxeles que en las habitaciones y en la bandeja (personajes.js y bandeja.js).
const { CLAWD, ARCO } = require('./personajes').figuras, ARTE = require('./bandeja').arte;
const pelar = filas => filas.slice(1, -1).map(r => r.slice(1, -1).replace(/o/g, '.'));   // sin el contorno, que lo pone el taller
// El parche que lleva de un dibujo a otro del mismo tamaño: espacio donde son iguales, «.» donde se borra.
function paso(de, a) {
  const c = [Infinity, Infinity, -1, -1]; a.forEach((r, y) => [...r].forEach((k, x) => { if (k !== de[y][x]) { c[0] = Math.min(c[0], x); c[1] = Math.min(c[1], y); c[2] = Math.max(c[2], x); c[3] = Math.max(c[3], y); } }));
  return c[2] < 0 ? [] : [p(c[0], c[1], ...a.slice(c[1], c[3] + 1).map((r, j) => [...r].map((k, x) => (k === de[c[1] + j][x] ? ' ' : k)).join('').slice(c[0], c[2] + 1)))];
}
const clawd = id => pelar(CLAWD[id]), base = clawd('base');
// Su bandeja, talla a talla: los mismos dibujos y gestos de siempre (teclea y saluda).
const GORRO_CLAWD = { 16: p(2, -3, ...GORRITO), 20: p(3, -4, '...33111....', '..311111244.', '.31111112444', '311111111244', '444444444444', '544444444445'),
  24: p(4, -4, '...333111.....', '..31111112244.', '.3111111122444', '31111111112244', '44444444444444', '54444444444445'),
  28: p(4, -5, '....3331111.......', '...311111112......', '..31111111122.44..', '.31111111111224444', '311111111111122445', '444444444444444444', '554444444444444455'),
  32: p(5, -6, '.....3331111........', '...33111111112......', '..3311111111122.44..', '.331111111111122444.', '.311111111111112 445 ', '31111111111111122 55', '44444444444444444444', '55444444444444444455') };
GORRO_CLAWD[32] = p(5, -6, '.....3331111........', '...33111111112......', '..3311111111122.44..', '.3311111111111224444', '.3111111111111122445', '31111111111111122.55', '44444444444444444444', '55444444444444444455');
function tallaDeClawd(N) {
  const A = ARTE[N], hornea = v => pelar(U.hornear(v === 'base' ? A.clawd : A.clawd.map((r, y) => A.retoques[v].filter(c => c[1] === y).reduce((s, [x, , t]) => s.slice(0, x) + t + s.slice(x + t.length), r)), A.sombra)), b = hornea('base'), de = v => paso(b, hornea(v));
  return { filas: b, cerrados: de('cerrados'), cansados: de('cansados'), felices: de('felices'), gestos: { tecleoI: de('tecleoI'), tecleoD: de('tecleoD'), saludo: de('saludo') }, gorros: { navidad: [GORRO_CLAWD[N]] } };
}
// Las poses de Clawd que tienen su propio dibujo: cuánto baja en ellas la cabeza (y con ella el gorro).
const propia = (id, baja) => ({ baja, filas: clawd(id) });
F.clawd = {
  pal: { o: '#4A1D10', h: '#F4A584', c: '#D77757', s: '#A64F35', e: '#2A110A' },
  filas: base, talle: 9, catalejo: [5, -12],
  ojos: { cerrados: paso(base, clawd('parpadeo')), cansados: [p(6, 4, 'ccccccccc'), p(6, 5, 'ee     ee')], felices: paso(base, clawd('feliz')) },
  brazos: { medio: paso(base, clawd('brazoMedio')), arriba: paso(base, clawd('brazoArriba')) },
  propias: { respira: propia('respira', 1), mesa0: propia('mesa0', 3), mesa1: propia('mesa1', 2), cansado0: propia('cansado0', 1), cansado1: propia('cansado1', 2) },
  gorros: { navidad: [p(4, -3, '   33111    ', '  3111111   ', ' 31111112 44', ' 31111122444', '444444444445', '544444444455')] },
  mini: tallaDeClawd(16), tallas: { 20: tallaDeClawd(20), 24: tallaDeClawd(24), 28: tallaDeClawd(28), 32: tallaDeClawd(32) }
};

// Arco pinta sus bandas con cifras en las habitaciones; aquí, con letras: las cifras son las del gorro.
const LETRAS = { 1: 'g', 2: 'G', 3: 'y', 4: 'n', 5: 'r', 6: 'b', 7: 'B' };
const arco = id => pelar(ARCO[id]).map(r => r.replace(/[1-7]/g, c => LETRAS[c])), arcoBase = arco('base');
F.arco = {
  pal: { o: '#1C2547', e: '#1C2547', w: '#FFFFFF', L: '#E4FFB8', k: '#FF8FA0', g: '#2FAE66', G: '#97C93A', y: '#F5C431', n: '#F38A2E', r: '#E5483B', b: '#4A8BF5', B: '#2C5DC2' },
  filas: arcoBase, talle: 10, catalejo: [4, -11],
  ojos: { cerrados: paso(arcoBase, arco('parpadeo')), cansados: paso(arcoBase, arco('cansado').slice(0, 10).concat(arcoBase.slice(10))), felices: paso(arcoBase, arco('feliz')) },
  brazos: {
    medio: [p(14, 3, '   bb ', '  bbbB', ' bbbB ', 'bbB   ', 'B     ')],
    arriba: [p(14, -2, '   bb ', '  bbbB', '  bbbB', '  bbB ', '  bB  ', ' bbB  ', 'bbB   ', 'B     ')] },
  gorros: { navidad: [p(3, -4, '...33111..', '..3111112.', '.311111244', '3111111244', '4444444444', '5444444455')] },
  mini: { filas: [
      '.....yyyy.....',
      '...LLyyyynn...',
      '..gGGyyyynnr..',
      '.ggGGyyyynnrr.',
      '.ggGweyywenrr.',
      '.ggGeeyyeenrr.',
      '.ggkGyeeynkrr.',
      '.ggGGyyyynnrr.',
      '.ggGGyyyynnrr.',
      '.bbbb....bbbb.',
      '.bbbB....bbbB.',
      '.BBBB....BBBB.'],
    cerrados: [p(4, 4, 'Gy'), p(8, 4, 'yn'), p(4, 5, 'ee'), p(8, 5, 'ee')], cansados: [p(4, 4, 'Gy'), p(8, 4, 'yn')],
    felices: [p(3, 4, 'GeeG', 'eyye'), p(7, 4, 'yeen', 'eyye')],
    gorros: { navidad: [p(2, -3, ...GORRITO)] } }
};

/* ───────────── al contrato ───────────── */
const ORDEN = ['moucho', 'marineiro', 'lince', 'vagalume', 'meiga', 'trasno', 'anima', 'ollo', 'faro', 'torre', 'clawd', 'arco'];   // y detrás, los de serie del creador (adrian)
const ojos = o => ({ closed: o.cerrados, tired: o.cansados, happy: o.felices });
const quita = o => { Object.keys(o).forEach(k => { if (o[k] === undefined) delete o[k]; }); return o; };
// Un dibujo pequeño (la mini o una talla de la bandeja)
const chico = m => quita({ rows: m.filas, over: m.encima, front: m.delante, eyes: ojos(m), hats: m.gorros, off: m.apaga, moves: m.gestos });
function figura(id) {
  const f = F[id], propias = f.propias && Object.fromEntries(Object.entries(f.propias).map(([k, v]) => [k, { drop: v.baja, rows: v.filas }])), tallas = f.tallas && Object.fromEntries(Object.entries(f.tallas).map(([k, v]) => [k, chico(v)]));
  return quita({ palette: 'mascota.' + id, rows: f.filas, behind: f.detras, over: f.encima, front: f.delante, waist: f.talle, spyglass: f.catalejo, eyes: ojos(f.ojos), arms: { half: f.brazos.medio, up: f.brazos.arriba },
    drawn: propias, hats: f.gorros, off: f.apaga, icon: f.icono, mini: chico(f.mini), sizes: tallas });
}
/* Los gorros de Clawd y Arco en sus habitaciones: por cada dibujo suyo, lo que cambia al ponerle el gorro (encima de su
 * contorno, sin borrar nada), con la esquina respecto a los pies. Los dibujos iguales se comparten. */
function gorrosDeCasa(epoca) {
  const sprites = {}, hats = {}, vistos = {}, M = 8;
  const poner = (quien, id, filas, ancla, dx, dy) => {
    const w = filas[0].length + 2 * M, g = Array.from({ length: filas.length + 2 * M }, () => Array(w).fill('.')), pinta = (r, x, y, todo) => [...r].forEach((c, i) => { if (c !== '.' && c !== ' ' && c !== 'o') g[y][x + i] = todo || c; });
    filas.forEach((r, j) => pinta(r, M, M + j, '#'));   // «#»: el cuerpo, que no cambia
    F[quien].gorros[epoca].forEach(q => q.rows.forEach((r, j) => pinta(r, M + q.x + dx, M + q.y + dy + j)));
    const lleno = (x, y) => g[y] && g[y][x] && g[y][x] !== '.', antes = (x, y) => (filas[y - M] && filas[y - M][x - M]) || '.', quiero = new Set(Object.keys(GORRO));
    const s = g.map((r, y) => r.map((c, x) => { const n = c === '.' && (lleno(x + 1, y) || lleno(x - 1, y) || lleno(x, y + 1) || lleno(x, y - 1)) ? 'o' : c; return quiero.has(n) || (n === 'o' && antes(x, y) === '.' && [[1, 0], [-1, 0], [0, 1], [0, -1]].some(([a, b]) => quiero.has((g[y + b] || [])[x + a]))) ? n : '.'; }));
    let c = [1e9, 1e9, -1, -1]; s.forEach((r, y) => r.forEach((k, x) => { if (k !== '.') c = [Math.min(c[0], x), Math.min(c[1], y), Math.max(c[2], x), Math.max(c[3], y)]; }));
    const rows = s.slice(c[1], c[3] + 1).map(r => r.slice(c[0], c[2] + 1).join('')), clave = quien + rows.join('/');
    if (!vistos[clave]) { vistos[clave] = 'gorro.' + epoca + '.' + quien + Object.keys(sprites).filter(k => k.startsWith('gorro.' + epoca + '.' + quien)).length; sprites[vistos[clave]] = { palette: 'gorro.' + quien, anchor: [0, 0], rows }; }
    hats[id] = { sprite: vistos[clave], x: c[0] - M - ancla[0], y: c[1] - M - ancla[1] };
  };
  // Clawd: la cabeza es la primera fila con luz de lado a lado; en su dibujo base empieza en (5, 3)
  const S = require('./personajes').construir().sprites;
  Object.keys(S).filter(k => /^clawd\./.test(k)).forEach(k => {
    const y = S[k].rows.findIndex(r => /h{10}/.test(r)), m = /h{10,}/.exec(S[k].rows[y]); poner('clawd', k, S[k].rows, S[k].anchor, m.index + ((m[0].length - 12) >> 1) - 4, y - 2);
  });
  Object.keys(ARCO).forEach(k => poner('arco', 'arco.' + k, S['arco.' + k].rows, S['arco.' + k].anchor, 1, 1));
  return { sprites, hats };
}
function construir() {
  const palettes = { 'mascota.gorro': paleta(GORRO) }, figures = {}, sprites = {}, seasons = {};
  ORDEN.forEach(id => { figures[id] = figura(id); palettes['mascota.' + id] = paleta(F[id].pal); });
  ['clawd', 'arco'].forEach(id => { palettes['gorro.' + id] = paleta(Object.assign({ o: F[id].pal.o }, GORRO)); });
  Object.keys(F.moucho.gorros).forEach(e => { const g = gorrosDeCasa(e); Object.assign(sprites, g.sprites); seasons[e] = { hats: g.hats }; });
  return { palettes, sprites, seasons, mascots: { default: ORDEN[0], order: [...ORDEN, 'adrian'], hat: 'mascota.gorro', figures, builder: creador() } };
}
// Las piezas del personaje a medida, con las claves del contrato
function creador() {
  const pieza = o => quita({ body: o.cuerpo, behind: o.detras, crown: o.copa, front: o.delante, shows: o.pelo, sleeves: o.mangas, mini: o.mini && pieza(o.mini) });
  const B = C.CUERPO, slots = {};
  Object.entries(C.APARTADOS).forEach(([k, v]) => { slots[k] = { order: Object.keys(v), options: Object.fromEntries(Object.entries(v).map(([id, o]) => [id, pieza(o)])) }; });
  return { inks: C.FIJOS, ramps: Object.fromEntries(Object.entries(C.TINTAS).map(([k, v]) => [k, v.join('')])), colors: C.COLORES, colorOrder: Object.fromEntries(Object.entries(C.COLORES).map(([k, v]) => [k, Object.keys(v)])), layers: C.CAPAS, slots,
    body: { rows: B.filas, waist: B.talle, spyglass: B.catalejo, eyes: ojos(B.ojos), arms: { half: B.brazos.medio, up: B.brazos.arriba }, hats: B.gorros, mini: chico(Object.assign({}, B.mini, B.mini.ojos)) }, presets: C.DE_SERIE };
}
function paleta(pal) { const o = {}; Object.keys(pal).forEach(k => { o[k] = U.par(pal[k]); }); return o; }

/* ───────────── comprobaciones ───────────── */
// Todas las poses, las miniaturas y los iconos de cada mascota y de cada pieza del creador, con y sin gorro: que cada
// letra tenga color, que nada se salga, que en la bandeja se vea el borde (3:1) y que los estados no se confundan.
function comprobar(datos) {
  const errores = [], M = datos.mascots, B = M.builder, epocas = [null, ...Object.keys(datos.seasons)], quienes = [];
  M.order.forEach(id => quienes.push([id, () => Taller.elegir(datos, id)]));
  const base = B.presets.inicio; Object.keys(B.slots).forEach(a => B.slots[a].order.forEach(id => quienes.push(['creador: ' + a + ' ' + id, () => Taller.elegir(datos, '', Object.assign({}, base, { [a]: id })), a !== 'hair' && a !== 'hat'])));
  [['la mascota de serie', M.default]].concat(M.order.map(id => ['mascots.order', id])).forEach(([q, id]) => { if (!M.figures[id] && !B.presets[id]) errores.push(q + ': no existe ' + id); });
  Object.keys(B.presets).forEach(id => { const e = B.presets[id]; Object.keys(B.slots).forEach(a => { if (!B.slots[a].options[e[a]]) errores.push('El personaje ' + id + ' pide una pieza que no existe: ' + a + ' ' + e[a]); }); Object.keys(B.ramps).forEach(k => { const v = e[k === 'skin' ? k : k + 'Color']; if (!B.colors[k][v]) errores.push('El personaje ' + id + ' pide un color que no existe: ' + k + ' ' + v); }); });
  Object.keys(B.slots).forEach(a => { const o = Object.keys(B.slots[a].options).sort().join(), q = B.slots[a].order.slice().sort().join(); if (o !== q) errores.push('builder.slots.' + a + ': order no dice todas las opciones'); });
  Object.keys(B.ramps).forEach(k => Object.keys(B.colors[k]).forEach(c => { if (B.colors[k][c].length !== B.ramps[k].length) errores.push('El color ' + c + ' de ' + k + ' no tiene ' + B.ramps[k].length + ' tonos'); }));
  Object.keys(datos.seasons).forEach(e => Object.keys(M.figures).map(id => [id, M.figures[id]]).concat([['el creador', B.body]]).forEach(([id, F]) => [F, F.mini].concat(Object.values(F.sizes || {})).forEach(D => { if (!D.hats[e]) errores.push('A ' + id + ' le falta un gorro de ' + e + ' (figura, miniatura o tamaño)'); })));
  if (errores.length) return { errores, avisos: [] };
  const gris = c => (c ? Taller.contraste(c, '#000000') : 0);
  quienes.forEach(([id, f, soloPoses]) => epocas.forEach(ep => {
    const donde = id + (ep ? ' (' + ep + ')' : ''); let Q; try { Q = f(); } catch (e) { errores.push(donde + ': no se puede montar: ' + e.message); return; }
    const C = Q.colors, sin = new Set(), mira = (q, s) => { s.rows.forEach(r => { for (const c of r) if (c !== '.' && !C[c]) sin.add(c); }); if (s.rows[0].length > 32 || s.rows.length > 32) errores.push(donde + ', ' + q + ': mide ' + s.rows[0].length + ' × ' + s.rows.length); };
    try {
      Taller.POSES.forEach(n => mira(n, Taller.pose(Q.figure, n, ep))); [false, true].forEach(c => { const s = Taller.mini(Q.figure, c, ep); mira('la mini', s); if (s.rows.length > 17) errores.push(donde + ': la mini mide ' + s.rows.length + ' filas y en la cabecera caben 17'); });
      if (sin.size) { errores.push(donde + ': letras sin color: ' + [...sin].join('')); return; }
      if (soloPoses) return;
      datos.tray.drawn.forEach(N => datos.tray.bars.forEach(barra => {
        const fotos = ['reposo', 'trabajando', 'espera', 'limite', 'terminado'].map(e => { const P = datos.poses[datos.tray.icons[N][barra][e]]; return P.frames.map((_, i) => Taller.icono(datos, Q.figure, C, N, barra, e, i, ep)); });
        fotos.forEach((F, k) => F.forEach(g => g.forEach((r, y) => r.forEach((c, x) => {
          if (!c || ![[1, 0], [-1, 0], [0, 1], [0, -1]].some(([a, b]) => g[y + b] === undefined ? false : g[y + b][x + a] === null)) return;
          if (k < 4 && Taller.contraste(c, datos.tray.barColors[barra]) < 3) sin.add(c + ' en ' + N + ' ' + barra);
        }))));
        for (let a = 0; a < 5; a++) for (let b = a + 1; b < 5; b++) { let d = 0; const A = fotos[a][0], Z = fotos[b][0]; A.forEach((r, y) => r.forEach((c, x) => { if (Math.abs(gris(c) - gris(Z[y][x])) > 2) d++; })); if (d < N / 2) errores.push(donde + ': en la bandeja (' + N + ' ' + barra + ') se confunden los estados ' + a + ' y ' + b + ' (' + d + ' píxeles)'); }
      }));
      if (sin.size) errores.push(donde + ': bordes que no se ven en la bandeja: ' + [...sin].slice(0, 4).join(', '));
    } catch (e) { errores.push(donde + ': ' + e.message); }
  }));
  return { errores, avisos: [] };
}

module.exports = { dueno: 'mascotas', prefijos: ['mascota', 'gorro'], construir, comprobar };
