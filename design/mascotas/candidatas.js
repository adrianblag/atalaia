'use strict';
/* Candidatas a mascota oficial, dibujadas a mano. Sin contorno: lo pone dibujo.js.
 *   filas    el vigía de la torre, de frente (18-20 de ancho)
 *   mini     el icono de 16 px: 14 de ancho como mucho, con los ojos por debajo de la fila 4 (encima va la insignia)
 * media(…) dibuja la mitad izquierda y la refleja, cambiando la luz por sombra. */
const media = (filas, cambio) => filas.map(r => r + [...r].reverse().map(c => cambio[c] || c).join(''));
const C = {};

C.moucho = { nombre: 'Moucho', familia: 'animal', idea: 'Un búho pequeño, «moucho» en gallego: ve de noche y no se le escapa nada.',
  pal: { o: '#1A1D3A', l: '#8FA6D6', b: '#5A70A8', d: '#3D4F82', f: '#FBEBCB', g: '#DDBF92', y: '#FFB931', Y: '#FFDD78', e: '#17142B', w: '#FFFFFF', k: '#F08A2C', K: '#C4621C' },
  filas: ['.b..............d.', '.bb............bd.', '.lbbbllllllbbbbbd.', '.lbbbbblbbbbbbbbd.', '.bbffffbbbbffffbd.', '.bffYyffbbffYyffd.', '.bfYweyffffYweyfd.', '.bfyeeyfkkfyeeyfd.', '.bffyyffkkffyyffd.', '.bbffffbKKbffffbd.', 'lbbbbbbffffbbbbbbd', 'lbdbbgfgffgfgbdbbd', 'lbdbbfgffffgfbdbbd', 'lbdbbffgffgffbdbbd', '.bdbbfffggfffbdbd.', '..bbbbffffffbbbd..', '....kkk....kkk....'],
  mini: ['b............d', 'bb..llllll..bd', 'lbbbbbbbbbbbbd', 'bfYyyfbbfYyyfd', 'bfyeyfkkfyeyfd', 'bfyyyfkkfyyyfd', 'bbfffbKKbfffbd', 'bbbbbffffbbbbd', 'bdbbgffffgbbdd', 'bdbbfgffgfbbdd', '.bbbbffffbbbd.', '...kk....kk...'] };

C.lince = { nombre: 'Lince', familia: 'animal', idea: 'Vista de lince: orejas con pinceles, patillas y mirada fija.',
  pal: { o: '#3A1F1A', a: '#E2A650', l: '#F9CF86', d: '#B87734', c: '#FFF1D6', C: '#E9CFA6', s: '#94592B', e: '#241318', y: '#8FD14A', Y: '#DDF59A', k: '#D96A5A', p: '#F0B0A0' },
  filas: media(['.e.......', '.ee......', '.eaa.....', '.lapa.lla', '.lappalas', '..laasaas', '..laaaaaa', '..lccccaa', '..ceeecaa', '.ccyeycaa', 'cccyeyccc', '.ccccccck', 'c.cccccce', '..csccecc', '....laccc', '...lsaccc', '...laaccc', '...cccacc'], { l: 'd' }),
  mini: media(['e......', 'ea.....', 'lpa.lla', 'lppalas', '.laasaa', '.lcccaa', '.ceeeca', 'ccyeycc', 'cccccck', '.ccccce', '..lcecc', '..ccacc'], { l: 'd' }) };

C.torre = { nombre: 'Torriña', familia: 'torre', idea: 'Una atalaya que ha cobrado vida: almenas, ventanas encendidas por ojos y su puerta.',
  pal: { o: '#23263E', L: '#DCE1EF', c: '#A9B1CC', S: '#767E9F', j: '#8B93B2', y: '#FFD467', Y: '#FFF0B5', e: '#1B1730', w: '#FFFFFF', m: '#7DB356', M: '#4F8240', d: '#9A5A34', D: '#6B3A22', k: '#F2BE48', p: '#E9A0A0' },
  filas: ['.LLLL..LLLL..LLLL.', '.LccS..LccS..LccS.', '.LccSLLLccSLLLccS.', '.LccccccccccccccS.', '..SSSSSSSSSSSSSS..', '..LccccccccccccS..', '..LcYyyccccYyycS..', '..LcyweccccywecS..', '..LcyeeccccyeecS..', '..LpccccccccccpS..',
    '..LcjjcccccccjjS..', '..LccccdddDccccS..', '..LMccddddDDcjjS..', '..mMmcdddkDDcccS..', '.mMmMcddddDDccccS.', '.LmcccddddDDccccS.', '...SSS......SSS...'],
  mini: ['LLLL.LLLL.LLLL', 'LccS.LccS.LccS', 'LccSLLccSLLccS', 'LccccccccccccS', '.SSSSSSSSSSSS.', '.LcYyccccYycS.', '.LcyeccccyecS.', '.LcyeccccyecS.', '.LcccccccccS..'.replace('ccS..', 'cccS.'), '.LccccddDccccS'.replace('ccccS', 'cccS.'), '.LcjccddDcccS.', '.LcccddddDccS.'] };

C.faro = { nombre: 'Fariño', familia: 'torre', idea: 'Un faro pequeño, por la Torre de Hércules: su cara es la linterna, y se enciende para avisar.',
  pal: { o: '#2A1B33', r: '#E04B3C', R: '#FF8570', d: '#A62C34', n: '#3B4470', N: '#7383B8', y: '#FFDB6E', Y: '#FFF6CF', q: '#F5B63C', e: '#2A1B33', w: '#FFF8EA', s: '#CFC2D2', p: '#F2936A' },
  filas: ['........Rr........', '.......RRrr.......', '.....RRRrrrrd.....', '...RRRrrrrrrrdd...', '...NNNNNNNNNnnn...', '...NYYYyyyyyyqn...', '...NYeeyyyyeeqn...', '...NYeeyyyyeeqn...', '...Nypyyeeyypqn...', '..NNNNNNNNNNNnnn..', '....nnnnnnnnnn....', '....wwwwwwwwws....', '....wwwwwwwwss....', '....Rrrrrrrrrd....', '...RRrrrrrrrrdd...', '...wwwwwwwwwwss...', '...wwwwwwwwwwss...', '...nnn......nnn...'],
  mini: ['......Rr......', '....RRrrrd....', '..RRRrrrrrdd..', '.NNNNNNNNnnnn.', '.NYYYyyyyyyqn.', '.NYYeyyyyeyqn.', '.NYyeyyyyeyqn.', '.Nypyyeeyypqn.', 'NNNNNNNNNNnnnn', '..wwwwwwwwws..', '..RRrrrrrrdd..', '..wwwwwwwwss..'] };

C.trasno = { nombre: 'Trasno', familia: 'folclore', idea: 'El duende travieso de las casas gallegas, por fin con un trabajo serio.',
  pal: { o: '#1B2A24', g: '#8CC063', G: '#BFE58A', d: '#5E9142', h: '#C8492F', H: '#EE7A50', x: '#8E2B25', b: '#F2BE48', B: '#C98A2A', w: '#FFFFFF', y: '#FFE27A', e: '#1A1A2A', p: '#E58F7A', t: '#8A5C3C', T: '#B98658', u: '#5E3C26' },
  filas: ['.............HHx....', '...........HHhhxx...', '.........HHhhx..x...', '........Hhhhx.......', '......HHhhhhhx......', '.....HHhhhhhhhx.....', '....bbbbbbbbbbbB....', 'GG..GGggggggggdd..dd', 'GpgGGggggggggggddgpd', '.Gpgwwwggggggwwwgpd.', '..ggweeggggggeewgd..', '....weeggggggeew....', '....gpgggddgggpd....', '.....eggggggggee....'.slice(0, 20), '......eewweeed......', '.....GTTttttuud.....', '....gg.bbbbbb.dd....', '......tt....uu......'],
  mini: ['........HHx...', '......HHhx.x..', '....HHhhhx....', '...bbbbbbbB...', 'G..GggggggG..d'.replace('ggG', 'ggd'), 'GgGgggggggggdd', '.pgwwggggwwdp.', '...weggggewd..'.replace('...w', '..gw').slice(0, 14), '..ggggddgggd..', '...geewweed...', '...TTttttuu...', '....tt..uu....'] };

C.meiga = { nombre: 'Meiga', familia: 'folclore', idea: 'Haberlas, haylas. Una meiga buena que sabe lo que pasa en cada casa.',
  pal: { o: '#1D1433', v: '#6A4BB8', V: '#A88BF2', x: '#4A3389', b: '#F2BE48', B: '#C98A2A', h: '#EE7A3C', H: '#FFA766', j: '#C2562A', s: '#FFE0C4', S: '#EDB491', e: '#241533', w: '#FFFFFF', p: '#F59A8A' },
  filas: ['...........Vvx....', '.........VVvxx....', '.......VVvvx......', '......VVvvvx......', '.....VVvvvvvx.....', '....VVvvvvvvvx....', '....bbbbbbbbbB....', 'VVVVvvvvvvvvvvvxxx', '..HhSSSSSSSSSShj..', '..HhsssssssssShj..', '..Hhseesssseeshj..', '..HhseesssseesHj..'.replace('sHj', 'shj'), '..HhpssssssssphH..'.replace('phH', 'phj'), '..HhhsssssssshhJ..'.replace('J', 'j'), '...hVVvvbbvvxxj...', '...VVvvvvvvvvxx...', '..VVvvvvvvvvvvxx..', '....xxx....xxx....'],
  mini: ['........Vvx...', '......VVvx....', '.....VVvvx....', '....bbbbbbB...', 'VVVvvvvvvvvxxx', '..hSSSSSSSSh..', '..hsessssesh..'.replace('hse', 'hse'), '..hsessssesh..', '..hpsssssspj..', '..hhsssssshj..', '...VVvbbvxx...', '..VVvvvvvvxx..'] };

C.anima = { nombre: 'Ánima', familia: 'folclore', idea: 'Se cansó de vagar con la Santa Compaña y ahora hace la ronda con su farol.',
  pal: { o: '#11132B', a: '#5C78D6', A: '#9DB4F7', d: '#3E54A6', n: '#141733', y: '#FFD467', Y: '#FFF6CF', b: '#B87A22', B: '#F2BE48', q: '#FFB03A' },
  filas: ['..........Aa......', '........AAaad.....', '......AAaaaaad....', '.....AAaaaaaaad...', '....AAaannnnaaad..', '....Aaannnnnnaad..', '...AAannnnnnnnad..', '...AannYynnYynad..', '...Aannyynnyynad..', '...Aannyynnyynad..', '.BAAaannnnnnnaad..', 'BBB.AAaannnaaaad..', 'bYb.Aaaaaaaaaaad..', 'byb.Aaaaaaaaaaadd.', 'bqb.Aadaaaaadaaad.', 'bbb.Aadaaaaadaaadd', '...Aad.aaad.aad.dd'],
  mini: ['.........Aa...', '.......AAad...', '.....AAaaaad..', '....AAannnaad.', '....Aannnnnad.', '....AnYnnYnad.', '....Anynnynad.', 'BBB.Aannnnnad.', 'bYb.AAaannaad.', 'byb.Aaaaaaaad.', 'bqb.Aadaaadaad', 'bbb.Aad.aad.ad'] };

C.ollo = { nombre: 'Ollo', familia: 'inventada', idea: '«Ollo» es ojo en gallego. Todo él es mirar; el párpado cuenta cómo va todo.',
  pal: { o: '#0F2A3A', t: '#2FA79B', T: '#76E0C8', d: '#1C7479', w: '#FFFFFF', W: '#CFE6F2', i: '#F29A2E', I: '#FFCB57', e: '#1A1230', y: '#FFD467', Y: '#FFF6CF', q: '#F5B63C' },
  filas: ['.........dddd.....', '........d...Yy....', '........d...yq....', '.....TTTTtttt.....', '...TTTttttttttd...', '..TTttwwwwwwttdd..', '..Tttwwwwwwwwttd..', '.TTtwwwIIiiwwwtdd.', '.TttwwIIeeiiwwttd.', '.TttwwIweeeiwwttd.', '.Tttwwieeeeiwwttd.', '.TttWwiieeiiwWttd.', '..tttWWiiiiWWttd..', '..ttttWWWWWWttdd..', '...tttttttttddd...', '.....ttttdddd.....', '....dd......dd....'],
  mini: ['......dddYy...', '......d..yq...', '...TTTttttt...', '..TTtttttttd..', '.TTtwwwwwwttd.', '.TtwwIIiiwwtd.', '.TtwIweeeiwtd.', '.TtwIeeeeiwtd.', '.TtWwieeiwWtd.', '..ttWWWWWWtd..', '...ttttttdd...', '....dd..dd....'] };

C.vagalume = { nombre: 'Vagalume', familia: 'inventada', idea: '«Vagalume» es luciérnaga. Su luz dice el estado: fuerte si alguien te espera, tenue si duerme.',
  pal: { o: '#22123A', a: '#7B45B0', A: '#B07FE0', d: '#532C82', y: '#FFE06B', Y: '#FFF9D6', q: '#F7B52E', Q: '#D98A1C', e: '#180F2C', w: '#FFFFFF', v: '#E4F6FF', V: '#A9D4F0', p: '#F59AB0' },
  filas: ['..yq..........yq..', '...d..........d...', '...dd.AAAAaa.dd...', '....dAAAaaaadd....', '...AAAaaaaaaaad...', '..AAaaaaaaaaaadd..', '..Aawwwaaaawwwad..', '..Aaweeaaaaweead..', '..Aaweeaaaaweead..', '..Aawwwaaaawwwad..', '..Aapaaeaaeaapdd..', '...aaaaaeeaaadd...', '.....aaaaaadd.....', '.....YYyyyyyq.....', '.....Yyyyyyyq.....', '.....yyyyyyqq.....', '......yyyqqQ......'],
  mini: ['.yq........yq.', '..d........d..', '..d.AAAaaa.d..', 'v..AAaaaaad..v', 'vV.Aaaaaaad.Vv', 'vVvAwwaawwdvVv', '.vVAweaawedVv.', '..vAaaaaaadv..', '...aaaeeadd...', '....YYyyyq....', '....Yyyyyq....', '.....yyqq.....'],
  detras: [[-3, 4, 'vv'], [-3, 5, 'vVvv'], [-3, 6, 'vvVVv'], [-2, 7, 'vvVVv'], [-1, 8, 'vvVV'], [0, 9, 'vvV'], [1, 10, 'vV'], [19, 4, 'vv'], [17, 5, 'vvVv'], [16, 6, 'vVVvv'], [15, 7, 'vVVvv'], [15, 8, 'VVvv'], [15, 9, 'Vvv'], [15, 10, 'Vv']] };

// El mismo búho con sueste, el gorro de agua de los marineros
C.marineiro = Object.assign({}, C.moucho, { nombre: 'Moucho mariñeiro', idea: 'El búho con sueste, el gorro de agua de los marineros gallegos. El sombrero lo distingue de otros búhos.',
  pal: Object.assign({}, C.moucho.pal, { a: '#FFC531', A: '#FFE88F', q: '#D98E1F', Q: '#A8641A' }),
  encima: [[0, 0, '..................'], [0, 1, '..................'], [6, -3, 'AAAaaa'], [4, -2, 'AAAaaaaaaq'], [3, -1, 'AAaaaaaaaaqq'], [3, 0, 'Aaaaaaaaaaaq'], [3, 1, 'qqqqqqqqqqqq'], [0, 2, 'AAAAaaaaaaaaaaaaqq'], [-1, 3, 'AAaaaaaaaaaaaaaaaaqq'], [-1, 4, 'QQ'], [17, 4, 'QQ']],
  mini: ['....AAaaaa....', '...AAaaaaaq...', '...qqqqqqqq...', 'AAAaaaaaaaaaqq', 'bfYyyfbbfYyyfd', 'bfyeyfkkfyeyfd', 'bfyyyfkkfyyyfd', 'bbfffbKKbfffbd', 'bbbbbffffbbbbd', 'bdbbgffffgbbdd', '.bbbbffffbbbd.', '...kk....kk...'] });
module.exports = C;
