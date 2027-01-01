# diorama.json · contrato v3

Fuente única del pixel art y de los tokens de interfaz de Atalaia. Lo
genera `gen.js` a partir de `src/` y lo consume la app de C#/WPF (y la página
`boceto-v2.html`, que lo lleva incrustado). Este documento es para quien
implemente el lector y el compositor en C#: todo lo que hace falta saber está
aquí o en el motor de referencia, `pagina/10-motor.js`.

```
node gen.js              construye, valida y escribe diorama.json, boceto-v2.html y demo.json
node gen.js --check      construye y valida sin escribir; falla si los archivos no están al día
node gen.js --todos      construye, valida y lista los TODO de cada dueño, sin escribir
node gen.js --contraste  construye, valida y lista los pares de color, sin escribir
                         (con --check, además, falla si los archivos no están al día)
```

`gen.js` funciona desde cualquier copia de esta carpeta (rutas relativas a ella),
no usa dependencias de npm (Node 24) y es determinista: misma entrada, mismos
bytes. Si algo falla, sale con código 1 y una lista numerada de errores.

## 1. Reglas de forma (pensadas para System.Text.Json con generación de código)

- Sin `null`, sin campos polimórficos (cada ruta tiene siempre el mismo tipo) y sin arrays mezclados.
- Todos los números son enteros salvo `pixel.table[].scale`, `tokens.fonts.*.size`,
  `tokens.fonts.*.lineHeight`, `tokens.sizes.*` y `tokens.contrast[].min`.
- Solo texto ASCII. Identificadores: `^[A-Za-z0-9]+([.-][A-Za-z0-9]+)*$` (por ejemplo `clawd.espera`, `sala.estudio.cerrada`).
- Hay dos clases de objeto: **diccionarios** (clave libre → `Dictionary<string, T>`) y **registros**
  (campos fijos → `record`). Los campos marcados como opcionales pueden faltar; nunca valen `null`.
- Orden estable: claves de diccionario por orden ordinal (unidad de código) y campos de registro en el
  orden de este documento. Una fila de sprite por línea y un fotograma por línea, para que los diffs se lean.

Diccionarios: `palettes`, `palettes.*`, `sprites`, `poses`, `occupants`, `occupants.*.states`, `rooms`,
`rooms.*.windows[].skies`, `rooms.*.slots[].lights`, `rooms.*.slots[].lights.*.lit`,
`composition.lightBySlotState`, `tray.icons`, `tray.icons.*`, `tray.icons.*.*`, `tray.barColors`, `glyphs`,
`tokens.colors`, `tokens.fonts`, `tokens.sizes`, `tokens.pixels`, `tokens.motion`, `seasons`, `seasons.*.hats`,
`mascots.figures` y, dentro de una figura, `drawn`, `sizes`, `hats`, `off` y `moves`; en `mascots.builder`, `inks`,
`ramps`, `colors`, `colors.*`, `colorOrder`, `slots`, `slots.*.options`, `slots.*.options.*.sleeves` y `presets`.

`when` es el mismo registro en todas partes (`{theme?, sky?, state?}`, §8) y puede ir en cualquier capa
(de ocupante, de durmiente y de ambiente) y en cualquier parche (de la habitación y de las luces); el fondo y
los cielos de las ventanas no llevan `z` ni `when`. Cada lista de un `when` tiene al menos un valor, y un `when` lleva al
menos una lista (§8).

## 2. Raíz

| campo | tipo | qué es |
|---|---|---|
| `version` | int | `3`. Cambia si cambia el esquema o si se renombra o se quita un id que la app pide por nombre (abajo). |
| `pixel` | registro | regla del píxel (§3) |
| `palettes` | dicc. id → paleta | colores por carácter (§4) |
| `sprites` | dicc. id → sprite | imágenes fijas (§5) |
| `poses` | dicc. id → pose | animaciones (§6) |
| `occupants` | dicc. id → ocupante | quién vive en una habitación y cómo se ve en cada estado (§7) |
| `rooms` | dicc. id → habitación | decorado, huecos, luces, cielos, ambiente (§8) |
| `composition` | registro | la regla que junta habitación, estado y ocupantes (§9) |
| `sky` | registro | horario del cielo (§10) |
| `tray` | registro | iconos de la bandeja (§11) |
| `glyphs` | dicc. id → glifo | glifos de interfaz (§12) |
| `seasons` | dicc. época → registro | los gorros de Clawd y Arco en sus habitaciones (§18) |
| `mascots` | registro | las mascotas que pueden hacer la guardia y las piezas del personaje a medida (§17) |
| `tokens` | registro | colores, fuentes, medidas y movimiento del panel (§13) |

**Ids que la app pide por nombre.** La mayoría de los ids se alcanzan desde el propio contrato (las poses desde
`occupants`, `rooms` y `tray.icons`; los sprites desde las poses y `composition.badge`) y se pueden renombrar. Estos
no: la app los escribe en su código o los guarda en sus ajustes.

| qué | ids | si falta |
|---|---|---|
| pose | `mini.parpadeo` (en bucle, con el fotograma 0 abierto y el 1 cerrado): el parpadeo de la miniatura de la cabecera del panel y de «Esperando al navegador…» (la dibuja la mascota elegida, §17) | `gen.js` falla (§14) |
| mascotas | la que elige cada uno se guarda en sus ajustes, con las piezas del personaje a medida | la app usa `mascots.default`, y la primera opción de cada apartado |
| glifos | los de la tabla de §12 | la app lo comprueba al cargar el contrato |
| tokens | los de §13 (`Color.*`, `Fuente.*`, `Medida.*`, `Pixel.*`, `Movimiento.*`) | la app lo comprueba al cargar el contrato |
| habitaciones | la que la app guarda para cada cuenta (§8) | la app usa la primera, en orden ordinal, de las de su ocupante |

Renombrar o quitar uno de ellos rompe la app: se sube `version` y se dice en el resumen del cambio.

## 3. La regla del píxel

`pixel = {base: 2, rounding: "awayFromZero", table: [{scale, p}]}`.

Un píxel de arte mide **P píxeles físicos**, con `P = round(2 × escala)` y los medios hacia arriba
(`Math.Round(2 * escala, MidpointRounding.AwayFromZero)`): 100 % → 2, 125 % → 3, 150 % → 3,
175 % → 4, 200 % → 4, 225 % → 5, 250 % → 5, 300 % → 6. La tabla `pixel.table` lo deja escrito y
`gen.js` comprueba que cuadra.

- Se compone siempre a 1 × (un búfer de 56 × 36 para una habitación) y se amplía P veces con vecino
  más próximo, sin suavizado. Nunca se escala por un factor no entero.
- En DIP, una imagen de `w` píxeles de arte ocupa `w × P / escala`: 112 DIP a 100 % y 150 %, 134,4 a 125 %, 128 a 175 %.
  El diseño del panel tiene que aguantar esa variación.
- Los iconos de la bandeja **no** usan P: cada píxel del icono es un píxel físico (§11).
- Los glifos de interfaz sí usan P (un píxel de glifo = P píxeles físicos).
- **Miniaturas** (las habitaciones que se eligen en Ajustes, §16): media P, `Pm = max(1, round(P / 2))` con los
  medios hacia arriba (`Math.Round(P / 2.0, MidpointRounding.AwayFromZero)`; el redondeo por defecto de C#, al
  par, daría 2 en vez de 3 a 225 %): 1, 2, 2 y 2 a 100, 125, 150 y 175 %. Una habitación mide entonces 56, 89,6,
  74,7 y 64 DIP de ancho: el precio de que cada píxel de arte siga siendo entero.

## 4. Paletas

`palettes[id] = { "<carácter>": ["#RRGGBB"] | ["#claro", "#oscuro"] }`

- Carácter: una letra o cifra (`[A-Za-z0-9]`). El punto `.` es transparente y no va en ninguna paleta.
- Sin alfa: todo es opaco. Un color con dos valores depende del tema de la app (claro, oscuro); con uno, vale para los dos.
- Paletas especiales:
  - `sala.<id>.cerrada`: la de la habitación en penumbra (estado `cerrada`), con los mismos caracteres; conserva
    el matiz de cada color, más oscuro: cada canal × 0,63 en claro y × 0,74 en oscuro (§14: ningún color con
    saturación ≥ 15 % gira más de 10°).
  - Las paletas iluminadas de los ocupantes, con los mismos caracteres que la del ocupante y la luz de su
    pantalla: `clawd.fria` (trabajando), `clawd.ambar` (te espera) y `clawd.tenue` (libre, terminado y límite;
    muy suave a propósito). Arco no tiene: en el espacio no hay pantallas y la luz es un aura en el cielo (§8).
  - `bandeja`: sus pares son `[barra clara, barra oscura]`, no `[tema claro, tema oscuro]` (§11).

## 5. Sprites

`sprites[id] = {palette, anchor: [ax, ay], rows: ["...", ...]}`

- `rows`: filas de igual anchura; cada carácter es un píxel (`.` transparente). Todo carácter tiene color en `palette`.
- `anchor`: punto del sprite (entre `[0, 0]` y `[w, h]`) que cae en la coordenada donde se coloca. Un sprite colocado en
  `(x, y)` pinta su esquina superior izquierda en `(x − ax, y − ay)`.

## 6. Poses (animación)

`poses[id] = {fps, seq, still, once, then?, box: [w, h], origin: [ox, oy], frames}`

- `frames`: lista de fotogramas distintos; cada fotograma es una lista de `{sprite, x, y}` en coordenadas de la caja
  (`x, y` = dónde cae el ancla del sprite). Se pintan en orden de lista. Nada sale de la caja.
- `seq`: índices de `frames` en orden de reproducción (permite repetir fotogramas sin duplicarlos).
- `fps`: pasos de `seq` por segundo (1-60).
- `still`: índice **dentro de `seq`** del paso que se muestra sin movimiento (reducir movimiento, capturas, `?still=1`).
  En una pose de una vez, `still` es su último paso (`seq.length − 1`): el estado final que sustituye a la
  animación sin movimiento, así que ese último paso tiene que representarla.
- `once`: `false` = en bucle. `true` = se reproduce una vez y el ocupante pasa al estado `then`, que es un
  estado de hueco (`trabajando`, `espera`, `libre` o `terminado`; nunca `limite` ni `durmiendo`).
  Las poses de una vez solo pueden ir en los estados de hueco de un ocupante, y como mucho una capa de una vez
  por estado (su duración es la del estado). En el resto (`durmiendo`, `limite`, durmiente, ambiente y
  bandeja) van siempre en bucle: allí nadie aplicaría `then`.
- `box`: tamaño del lienzo de la pose. `origin`: punto de la caja que cae en el punto donde se coloca la pose
  (hueco, durmiente o esquina de la habitación). Una pose colocada en `(X, Y)` pinta su caja con la esquina en `(X − ox, Y − oy)`.

Tiempo: `t` y `desde` son milisegundos del mismo reloj (desde el arranque de la app; en la página,
`performance.now()`). `desde` es el momento en que empezó la pose: para un ocupante de un hueco, el de su sesión
(cuándo entró en ese estado, que es negativo si fue antes del arranque); el durmiente y el ambiente usan `desde = 0`.
`desde` va con la sesión, por su id, y no con su posición en `slots`: si una sesión se va, las demás conservan el
suyo (`rellenar()`, en el motor de la página, empareja por índice porque allí los datos no cambian de orden). Con
`n = seq.length`,
`k = floor(max(0, t − desde) × fps / 1000)`, así que `k ≥ 0` y el módulo nunca es negativo (en C#, `%` con
un negativo daría un índice negativo). En bucle se muestra `frames[seq[k mod n]]`; de una vez,
`frames[seq[min(k, n − 1)]]` y, cuando `t ≥ desde + n × 1000 / fps`, el ocupante pasa a `then` con
`desde` = ese instante (un solo paso: la pose de `then` no se comprueba en la misma composición).

Sin movimiento (el ajuste «Animaciones», §13) no se anima nada: cada pose muestra `frames[seq[still]]`, también las
de la bandeja. Los cambios de estado son los
mismos que con movimiento: una pose de una vez pasa a `then` a su hora. Así, sin movimiento, «terminado»
se ve como su último paso durante lo que dura el salto y después pasa a `libre`.

## 7. Ocupantes

`occupants[id] = {palette, states: {estado: [capa]}}`, capa = `{z: "back"|"front", when?, pose, x, y}` (`when` como en §8).

- `clawd` (habitaciones de Claude) y `arco` (Antigravity, en `espacio`). La habitación decide el ocupante
  (`rooms[id].occupant`), así que una cuenta solo puede elegir las habitaciones cuyo ocupante es el de su app:
  las de `clawd` para Claude y las de `arco` para Antigravity (§8).
- Estados obligatorios: `trabajando`, `espera`, `libre`, `terminado`, `durmiendo`, `limite`.
  (Arco no tiene detección de «te espera» en la v1; su pose existe igual.)
- `x, y`: desplazamiento de la capa respecto al punto del hueco (o del durmiente).
- `palette`: la paleta propia del ocupante; los sprites de sus poses con esa paleta son los que se iluminan (§9, luz).

**Cajas y punto de colocación.** Todas las poses de un ocupante comparten caja y `origin`, así que el punto
donde se coloca (el del hueco o el del durmiente) es el mismo en todos los estados:

| poses | caja | `origin` = el punto del hueco |
|---|---|---|
| Clawd en la mesa (`clawd.*`, salvo la cama) | 30 × 28 | 15, 26: donde caen los pies |
| Clawd en la cama (`clawd.cama`, solo en `sleeper.layers`) | 30 × 26 | 15, 24 |
| Arco (`arco.*`) | 30 × 30 | 15, 20: los pies, flotando en reposo |

Geometría para quien dibuja una habitación, respecto al punto del hueco (X, Y). Manda la comprobación de §14
(cada estado cabe en cada hueco); esto dice cómo encajar la mesa y la luz. Lo que pinta cada pose, en todos sus
fotogramas (columnas y filas, ambos extremos incluidos):

| pose | x | y |
|---|---|---|
| `clawd.trabajando`, `clawd.libre` | −9 … +8 | −12 … −1 |
| `clawd.espera` (con el bocadillo) | −9 … +9 | −26 … −1 |
| `clawd.terminado` (salto y destellos) | −14 … +14 | −21 … −1 |
| `clawd.limite` | −8 … +9 | −18 … −1 |
| `clawd.durmiendo` (en la mesa, con la «z») | −10 … +13 | −21 … −1 |
| `clawd.cama` (respecto al punto de `sleeper`) | −8 … +13 | −21 … −1 |
| `arco.trabajando` (con el cubo que orbita) | −13 … +11 | −16 … +4 |
| `arco.espera` (con el bocadillo) | −8 … +14 | −20 … +4 |
| `arco.libre`, `arco.limite` | −8 … +7 | −16 … +4 y −17 … +4 |
| `arco.terminado` | −13 … +13 | −20 … +4 |
| `arco.durmiendo` (con la «z») | −8 … +14 | −18 … +4 |

Ritmo: `clawd.trabajando` y `arco.trabajando` van a ráfagas, a 8 fps y en 20 pasos (2,5 s): 12 de tecleo (o de vuelta
del cubo) y 8 de pausa con un parpadeo; `still` = 0 (§14).

- **Clawd.** El tablero de la mesa ocupa las filas Y − 1 (sobre ella asoma el contorno de los pies) e Y; Clawd
  no pinta más abajo. Portátil abierto, 10 × 4 en (X − 5, Y − 5); cerrado, 10 × 2 en (X − 5, Y − 3); los dos van
  en parches `front` de la luz del hueco (§8). `litFromY` = Y − 7: los brazos y lo que tapa el portátil. Cabe con
  X entre 14 y 41 e Y entre 26 y 36. El brazo en alto de «te espera» sube por X + 7 … X + 8: lo que va delante
  no lo puede tapar (lo comprueba habitaciones, §14).
- **Arco.** Flota: propulsores en Y … Y + 3 y sombra en Y + 3 … Y + 4; en el límite se sienta más abajo. Cabe
  con X entre 13 y 41 e Y entre 20 y 31. Dos Arcos, a 18 px o más en x (o a distinta altura). Su sombra
  (`arco` S = #B88AB6 / #1B1039) está pensada para la franja de abajo del espacio (y ≥ 27).

## 8. Habitaciones

`rooms[id] = {occupant, size: [56, 36], palette, closedPalette, back, windows, patches, slots, sleeper, ambient, badge}`

| campo | qué es |
|---|---|
| `occupant` | id de `occupants` |
| `palette` / `closedPalette` | paleta normal y apagada (estado `cerrada`) |
| `back` | parche completo de 56 × 36 en (0, 0), sin huecos, con el cielo de día ya pintado |
| `windows[]` | `{x, y, w, h, skies: {dia, atardecer, noche}}`; cada cielo es un parche que cubre el interior de la ventana entero; puede no haber ninguna (el espacio) |
| `patches[]` | parches con `z` (`back` o `front`) y `when` opcional; los de delante de base (mesa, muebles) van primero |
| `slots[]` | huecos: `{x, y, litFromY, lights}`, con (x, y) el punto donde se coloca el ocupante (§7); exactamente `composition.maxVisible` (hoy, dos) |
| `sleeper` | `{x, y, layers}`: dónde duerme el ocupante; las capas, si las hay, **sustituyen** a las de `durmiendo` (abajo) |
| `ambient[]` | capas `{z, when?, pose, x, y}` de ambiente (estrellas de la ventana, vapor de la taza, LED del portátil del durmiente, reloj de arena del límite, estrellas y estrella fugaz del espacio), en coordenadas de la habitación |
| `badge` | `{x, y}`: esquina de arriba a la izquierda del cartel «+N» (§9) |

Parche = `{z?, when?, x, y, rows}` con la paleta de la habitación (normal o cerrada). `when` =
`{theme?: ["light"|"dark"], sky?: [cielos], state?: [estados de habitación]}`: la capa o el parche solo se
pinta si se cumplen todas las listas presentes. Una lista presente tiene al menos un valor (vacía no se cumpliría
nunca) y un `when` lleva al menos una lista: la condición que no filtra se omite, y sin ninguna no hay `when`. Vale
igual en las capas de ocupante, de durmiente y de ambiente,
en los parches de la habitación y en los de las luces.

Durmiente: en `durmiendo` el ocupante no está en los huecos, sino en `sleeper`. Si `sleeper.layers` está
vacío, se pintan las capas de `occupants[ocupante].states.durmiendo` (dormido sobre la mesa); si no, esas
capas **sustituyen** a las de `durmiendo` en esta habitación. Así se duerme en la cama del dormitorio
(`sleeper.layers = [{z: "back", pose: "clawd.cama", x: 0, y: 0}]`) y en la mesa del hueco 0 en las demás. Las
capas van respecto al punto de `sleeper`.

Luces de un hueco: `lights[nivel] = {lit: {ocupante: paleta}, patches: [parches con z y when?]}`. La regla elige
el nivel (§9, paso 3):

| nivel | cuándo | `back` (detrás del ocupante) | `front` (delante) | `lit` (Clawd) |
|---|---|---|---|---|
| `fria` | trabajando | halo frío | portátil abierto con la pantalla fría | `clawd.fria` |
| `ambar` | te espera | halo ámbar | portátil abierto con la pantalla ámbar | `clawd.ambar` |
| `tenue` | libre, terminado y en el límite | — (sin halo) | portátil abierto, logo tenue | `clawd.tenue` |
| `apagada` | hueco vacío, durmiendo y cerrada | — | portátil cerrado | — |

- El halo es un óvalo alrededor del ocupante, de dos niveles y con un anillo exterior tramado (nada de
  rectángulos), que tiñe solo lo que hay detrás: la pared y, en el dormitorio, también el suelo y la colcha.
- Los colores teñidos van ya mezclados en las paletas: la app no mezcla nada. Para quien los redibuje: la luz ámbar
  se mezcla en OKLCH en los dos temas (la luminosidad y el croma van con la fuerza; el tono va hacia el de la luz con
  peso min(1, 4 · fuerza); croma como mucho 0,10), para que no pase por el gris sobre las paredes frías; la fría,
  en OKLCH en oscuro (peso min(1, 6 · fuerza), croma como mucho 0,05) y en sRGB en claro (§14).
- En el espacio no hay pantallas: `fria` y `ambar` son un aura en el cielo alrededor de Arco, `tenue` y
  `apagada` no llevan parches y `lit` va vacío en todos los niveles (`litFromY` = 36: ninguna fila).
- `lit` dice con qué paleta se pinta el ocupante de ese hueco **en las filas `y ≥ litFromY`** (coordenadas de la
  habitación): la parte del cuerpo que ilumina la pantalla. Su clave es el ocupante de la habitación
  (`rooms[id].occupant`; ninguna otra) y su paleta tiene todos los caracteres de la del ocupante
  (`occupants[ocupante].palette`); sin entrada, el ocupante se pinta con su paleta normal.

**Hora y tema.** La hora (el cielo, §10) decide lo que depende de la luz de fuera: el cielo de las ventanas, las
estrellas de la ventana (`when.sky = [noche]`), la luz de la luna en el suelo del dormitorio y las lámparas,
que se encienden con `when = {sky: [atardecer, noche], state: [activa, limite]}` (de día no hacen falta y, si no
hay nadie despierto, están apagadas). El tema decide solo la paleta (los pares de colores). El espacio no
depende del cielo: no tiene ventanas y sus estrellas van solo con el estado. Los parches de delante también
llevan `when` cuando dependen del estado: la taza sale salvo en el límite (allí, el reloj de arena del
ambiente) y la colcha del dormitorio tapa al durmiente solo en `durmiendo`.

Las habitaciones de hoy (manda `diorama.json`):

| id | cuenta (datos ficticios) | ocupante | huecos (x, y; `litFromY`) | durmiente | cartel |
|---|---|---|---|---|---|
| `estudio` | Claude · Trabajo 1 | `clawd` | (15, 27), (41, 27); 20 | (15, 27), en la mesa | (44, 1) |
| `despacho` | Claude · Trabajo 2 | `clawd` | (15, 27), (41, 27); 20 | (15, 27), en la mesa | (44, 1) |
| `dormitorio` | Claude · Personal | `clawd` | (14, 31), (41, 31); 24 | (30, 22), en la cama | (44, 1) |
| `espacio` | Google AI Pro | `arco` | (16, 28), (40, 28); 36 | (28, 27) | (1, 1) |

Asignación de cuenta → habitación: es un ajuste de la app (los datos ficticios usan `estudio` = Trabajo 1,
`despacho` = Trabajo 2, `dormitorio` = Personal, `espacio` = Google AI Pro). Ajustes solo ofrece a cada
cuenta las habitaciones cuyo `occupant` es el de su app (Claude → `clawd`; Antigravity → `arco`); la habitación
no es solo decorado: sus huecos, su luz y su durmiente están hechos para ese ocupante. Varias cuentas pueden
usar la misma habitación. Si la que tiene guardada una cuenta ya no está en el contrato, la app usa la primera,
en orden ordinal, de las de su ocupante (§2).

## 9. La regla de composición

`composition = {roomStates, slotStates, priority, maxVisible, lights, lightBySlotState, lightEmptySlot,
lightClosed, lightAsleep, lightAtLimit, badge}`.

`lights` es la lista de niveles de luz (`fria`, `ambar`, `tenue`, `apagada`): las claves de cada `slots[].lights` (§8).
`badge = {board, plus, digits, plusAt: [x, y], digitAt: [x, y], max}`: los sprites del cartel «+N» (la tabla, el «+» y
las 10 cifras, de la 0 a la 9), dónde van el «+» y la cifra dentro de la tabla, y el mayor N que se escribe (paso 6).
La app compone con esta regla en un búfer a 1× que luego amplía ×P (§3), no con una `Image` por capa.

Entrada: id de habitación y estado `{room, slots: [{state, desde}]}`, con `room` ∈ `cerrada`, `durmiendo`,
`activa`, `limite` y una entrada en `slots` por sesión (`trabajando`, `espera`, `libre`, `terminado`).

1. **Quién se ve.** En `activa` y `limite`, la prioridad elige a los que se ven: las sesiones se ordenan por
   `priority` (`espera` > `trabajando` > `terminado` > `libre`; a igual prioridad, la que entró antes, es decir,
   la de menor índice en `slots`) y las primeras `maxVisible` se ven; el resto cuenta para «+N».
   **Las que se ven se sientan por orden de entrada**, no de prioridad: la de menor índice en el hueco 0 y la
   otra en el 1. Así nadie cambia de mesa al cambiar de estado (solo cuando cambia quién se ve). Sin memoria:
   la regla sigue siendo pura. Cada habitación tiene exactamente `maxVisible` huecos.
   En `limite`, los visibles usan el estado `limite`; sin sesiones, hay un ocupante en `limite` en el hueco 0.
   En `durmiendo` no hay nadie en los huecos: el ocupante duerme en `sleeper` (§8). En `cerrada` no hay nadie.
2. **Una vez.** Si la pose de un ocupante es de una vez y ya acabó, pasa a `then` (§6), con o sin movimiento.
3. **Luz de cada hueco.** `cerrada` → `lightClosed`; `durmiendo` → `lightAsleep`; hueco vacío → `lightEmptySlot`;
   `limite` → `lightAtLimit`; si no, `lightBySlotState[estado del ocupante]`.
4. **Paleta.** `cerrada` usa `closedPalette` para el fondo, los cielos y todos los parches; si no, `palette`.
5. **Orden de pintado** (lo último tapa a lo anterior; `when` se evalúa con tema, cielo y estado de habitación):
   1. `back`
   2. el cielo actual de cada ventana (`windows[].skies[cielo]`)
   3. `patches` con `z = back`, en orden de lista
   4. parches `back` de la luz de cada hueco (halos), hueco 0 primero, con su `when`
   5. `ambient` con `z = back`
   6. cartel «+N», si N > 0: `badge.board` en `(badge.x, badge.y)`, `badge.plus` en `+plusAt` y la cifra
      `digits[min(N, max)]` en `+digitAt` (los sprites del cartel tienen el ancla en 0, 0; se comprueba). Está
      colgado en la pared: los ocupantes pasan por delante. Habitaciones comprueba que ninguna pose de
      `trabajando`, `espera`, `libre` ni `limite`, en ningún fotograma ni hueco, lo tapa; el salto de
      `terminado` puede cruzarlo un instante.
   7. capas `back` de los ocupantes (hueco 0, hueco 1) y del durmiente (`sleeper.layers` o, si está vacío, `durmiendo`)
   8. `patches` con `z = front`, en orden de lista
   9. parches `front` de la luz de cada hueco (portátiles), con su `when`
   10. `ambient` con `z = front`
   11. capas `front` de los ocupantes y del durmiente

`componer()` en `pagina/10-motor.js` es esta regla, pura: devuelve la lista de capas, `ocupantes =
[{hueco, sesion, state, desde}]` (`sesion` = índice en `slots`, −1 para el de `limite` sin sesiones), las
luces, `mas` (N) y `cambio`, el próximo instante en que un ocupante pasa a `then`.

## 10. Cielo

`sky = {names: ["dia", "atardecer", "noche"], dawn: {before, after}, dusk: {before, after}, months: [{sunrise, sunset}] × 12}`.

`months[i]` es la salida y la puesta del sol (`"HH:MM"`) del **día 15** del mes `i` (0 = enero) en Madrid, en
**hora estándar** (CET, sin horario de verano). Para una fecha y hora locales:

1. **Sol del día.** Sea `a` el día 15 más reciente que no es posterior a la fecha (a las 00:00 locales; del 1 al
   14 de un mes, el 15 del mes anterior, y en enero, el 15 de diciembre del año anterior) y `b` el día 15 del mes
   siguiente a `a`. Con `f = (fecha − a) / (b − a)` (tiempo transcurrido, 0 ≤ f < 1), `sale = sunrise(a) +
   (sunrise(b) − sunrise(a)) × f` y lo mismo con `pone` y `sunset`, en minutos desde las 00:00 y sin redondear.
   Así no hay saltos de un mes a otro. (Medir `f` con la hora de pared o con el tiempo real cambia menos de
   0,1 min en las semanas del cambio de hora.)
2. **Minuto local.** `min = hora × 60 + minuto`, menos 60 si en esa fecha rige el horario de verano (en C#,
   `TimeZoneInfo.Local.IsDaylightSavingTime(fecha)`; en la página, el desfase con UTC es menor que el mayor de
   los de enero y julio).
3. **Cielo.** `noche` si `min < sale − dawn.before` o `min ≥ pone + dusk.after`; `atardecer` si
   `min < sale + dawn.after` o `min ≥ pone − dusk.before` (sirve también para el alba); `dia` en el resto. Hoy,
   `dawn = {before: 30, after: 20}` y `dusk = {before: 45, after: 30}`.

Por ejemplo, el 1 de enero: alba a las 08:04, día a las 08:54, atardecer a las 17:17 y noche a las 18:32. El
cielo **no depende del tema**: de día se ve el cielo de día también con el tema oscuro. Mientras se vea
una habitación que siga la hora, se reevalúa al menos una vez por minuto (o al próximo cambio, calculado con esta
regla); si no, se recalcula al volver a verse y cuando cambia la hora del sistema (en la app, `WM_TIMECHANGE`).
La tabla vale para la península (en Barcelona o A Coruña el sol va unos 25 min antes o después, dentro de los
márgenes); en Canarias se desvía hasta una hora: si hiciera falta, la app podría elegir otra tabla por la zona
horaria del sistema.

## 11. Bandeja

`tray = {drawn: [16, 20, 24, 28, 32], bars: ["claro", "oscuro"], barColors, states: ["reposo", "trabajando", "espera", "limite"],
optionalStates: ["terminado"], icons, derived}`

- `icons[tamaño][barra][estado]` = id de pose. Caja N × N, `origin` 0, 0 y cada fotograma mide exactamente N × N.
  Solo con las barras de `bars` y los estados de `states` y `optionalStates`. Cada barra tiene sus propias poses:
  `bandeja.N.claro.<estado>` y `bandeja.N.oscuro.<estado>`. Los sprites que las forman son internos (la app no los
  pide por nombre): `bandeja.N.clawd.<variante>`, `bandeja.N.insignia`, `.pausa`, `.chispa` y `.punto`,
  `bandeja.N.borde.<i>` (el borde de pegatina) y `bandeja.16.oscuro.<estado>.<i>` (fotogramas enteros a 16 px).
- Los cinco tamaños están dibujados a mano (el de 28, también). `derived[] = {size, from, scale, pad}`: el
  icono de `from` ampliado `scale` veces con vecino más próximo y con `pad` píxeles transparentes por cada lado:
  36 = el de 32 con 2 px de margen; 40 = el de 20 ×2; 48 = el de 24 ×2.
- Tamaño: el HICON mide `SM_CXSMICON` a los ppp del monitor de la barra (`GetSystemMetricsForDpi`). Dentro va el
  mayor de los disponibles que quepa, con el margen transparente que sobre: la mitad, redondeada hacia abajo, a la
  izquierda y arriba, y el resto a la derecha y abajo. A las escalas estándar no sobra nada: 16 (100 %), 20 (125 %),
  24 (150 %), 28 (175 %), 32 (200 %), 36 (225 %), 40 (250 %), 48 (300 %). Con escalas personalizadas Windows pide
  otros tamaños (17 a 110 %, 21 a 130 %, 25 a 160 %, 30 a 190 %): un icono de otro tamaño lo reescala y lo emborrona.
  Se rehace con `WM_DPICHANGED`, `WM_DISPLAYCHANGE` y `TaskbarCreated`.
- Las poses de la bandeja van siempre en bucle (`once = false`, sin `then`): el estado del icono lo decide la
  app en cada momento (abajo).

**La barra, no el tema.** Los iconos se eligen por el color de la barra de tareas, no por el tema de la app: la
paleta `bandeja` tiene pares `[barra clara, barra oscura]`. La app lee la barra de `SystemUsesLightTheme`
(HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize; 1 = barra clara), no de `AppsUseLightTheme`,
y vuelve a leerla con `WM_SETTINGCHANGE` cuando el parámetro es «ImmersiveColorSet». `barColors[barra]` =
`"#RRGGBB"` es el color de referencia de cada barra de Windows 11: contra él se comprueba el borde del icono y la
página pinta su barra de muestra (CSS `--bandeja-barra-claro`, `--bandeja-barra-oscuro`).

**Regla de la barra oscura.** El contorno de Clawd (#4A1D10) se pierde sobre la barra oscura (1,16:1). Por eso:
- 16 px, «plano»: sin el contorno oscuro donde da a la barra; Clawd, la insignia y la señal se recortan contra
  la barra con su propio color (el contorno interior que separa la insignia de Clawd se queda);
- de 20 a 32 px, «pegatina»: un borde claro de 1 px (L = #CDB4A4, cálido) alrededor de toda la silueta, debajo de
  las capas; para que quepa, Clawd sube 1 px y las insignias se meten 1 px hacia dentro.

Así ningún píxel del borde de la silueta baja de 3:1 contra su barra (§14).

**Estados.** El mismo Clawd en el mismo sitio; solo cambia lo que importa:

| estado | qué se ve | fps · pasos | fotogramas |
|---|---|---|---|
| `reposo` | ojos cerrados, quieto | 1 · 1 | 1 |
| `trabajando` | una ráfaga en el primer segundo de cada 4,5 s: teclea mientras los puntos «…» pasan de 1 a 2; después, 3 puntos y las manos quietas 3,5 s (el still) | 4 · 18 | 5 |
| `espera` | insignia redonda amarilla con «!» arriba a la derecha (el «!» nunca toca el contorno) y el brazo arriba, con la mano clara hacia ella (también el still); cada 3 s lo baja y lo sube dos veces | 4 · 12 | 2 |
| `limite` | señal de pausa (disco rojo con dos barras blancas, «‖») arriba a la izquierda y ojos cansados; quieto. Es el mismo símbolo de «límite» que el panel. Se distingue de `espera` por el sitio, el dibujo interior, el color y la cara (y en gris, por el sitio y el dibujo) | 1 · 1 | 1 |
| `terminado` (opcional) | ojos ^^ y un destello de cuatro puntas arriba a la derecha (a 16 y 20 px, un rombo con el centro blanco); quieto. La app lo enseña si la opción `general.terminado` está encendida (lo está por defecto) | 1 · 1 | 1 |

**Ritmo.** Como mucho 3 cambios de fotograma por segundo de media (1,1 trabajando y 1,3 esperando) y 4 en el peor
segundo. Entre los estados animados, uno de más prioridad no tiene menos cambios por segundo que otro de menos
(`limite` y `terminado` son quietos: los separa la forma), y todo estado animado está quieto, sin cambio de
fotograma, al menos el 60 % de los pasos de su ciclo. La app llama a `Shell_NotifyIcon(NIM_MODIFY)` solo cuando
cambia el fotograma, como hace el motor de la página con sus lienzos.

**Estado del icono**, el primero que se cumpla:
1. `espera`, si alguna sesión te espera;
2. `limite`, si alguna cuenta está en el límite;
3. `trabajando`, si alguna sesión trabaja (las de una app cerrada no cuentan);
4. `terminado`, si la opción está encendida (`general.terminado`, §16; lo está por defecto) y alguna sesión ha
   terminado desde la última vez que se abrió el panel; al abrirlo se borra;
5. `reposo`.

**La mascota.** El dibujo de Clawd de estos iconos es el patrón: dice dónde van los avisos, los puntos y el destello, y
cuándo cambia cada imagen. La app pinta en su sitio la mascota elegida (§17) con las reglas del taller
(`src/taller.js`, función `icono`); con Clawd de mascota sale exactamente este dibujo.

**Tooltip del icono.** «Atalaia» y, debajo, una línea por estado en el orden de esa lista, con los nombres
cortos de las cuentas («Te espera: Trabajo 2», «Trabajando: Trabajo 2 y Google AI Pro»); con tres cuentas o más en
una línea, «y N más». Como mucho 127 caracteres (`szTip` de `NOTIFYICONDATA` tiene 128 con el nulo): lo que no
cabe se corta. Ejemplo, en el escenario límite: «Atalaia / En el límite: Trabajo 1 / Trabajando: Trabajo 2 y
Google AI Pro».

`terminado` va por debajo de `trabajando` para no ocultar que algo sigue en marcha. Es la misma prioridad que en
las habitaciones (§9); el boceto muestra `espera` porque una cuenta te espera (`Panel.estadoIcono`, §16, hace
los cinco pasos, con la opción de `terminado` en `op.terminado`; «desde la última vez que se abrió el panel» es de la app).

## 12. Glifos

`glyphs[id] = {mono, palette?, box: [w, h], rows}`

- `mono: true`: filas de `#` y `.`; el `#` toma el color del texto (en WPF, el `Foreground` heredado). Sin `palette`.
- `mono: false`: lleva `palette` y se pinta con sus colores (por tema si son pares).
- `box` mide exactamente lo que las filas: `rows.length = box[1]` y cada fila tiene `box[0]` caracteres.
- Se dibujan con P píxeles físicos por píxel (como path de rectángulos o como imagen ampliada).
- Las fichas del panel («Te espera» y «Límite hasta las HH:MM») son glifos de color fijos, no poses:
  `ficha-espera` y `ficha-limite`. Nada del panel se anima con poses salvo la mini de la mascota, en la cabecera (§17, al ritmo de `mini.parpadeo`,
  §2) y las escenas; el parpadeo del marco de «te espera» es de color (§13).

| glifo | caja | tipo | dónde |
|---|---|---|---|
| `engranaje` | 9 × 9 | mono | cabecera: Ajustes |
| `expandir` | 9 × 9 | mono | cabecera: «Expandir», abre la ventana grande (solo en la app) |
| `puntos` | 5 × 1 | mono | «⋯» de cada tarjeta |
| `flecha` | 3 × 5 | mono | «›» tenue de la tarjeta al pasar el ratón; submenús |
| `chevron` | 5 × 3 | mono | Ajustes: tarjetas plegables y orden ▴▾; «^» de los iconos ocultos en la primera ejecución |
| `terminal` | 6 × 3 | mono | rótulo «En Terminal» del submenú «Más» (cada entrada lleva el glifo de su app) |
| `trabajando` | 3 × 5 | mono | sesión de Claude trabajando (en `sesion-trabajando`) |
| `arco` | 5 × 5 | mono | sesión de Antigravity trabajando (en `sesion-antigravity`): su marcador propio |
| `espera` | 2 × 5 | mono | sesión que te espera y píldora «N te espera» |
| `libre` | 5 × 5 | mono | sesión libre |
| `terminado` | 5 × 4 | mono | sesión terminada |
| `atencion` | 7 × 6 | mono | uso ≥ 75 % y avisos: triángulo con base y «!» en hueco (no se lee como «A») |
| `critico` | 7 × 6 | mono | uso ≥ 90 %: placa redonda con «!» (otra forma) |
| `reinicio` | 7 × 6 | mono | «⟲» de los reinicios, en `texto-tenue` (con la punta arriba a la izquierda: no se lee como «C» ni como «+») |
| `claude`, `antigravity` | 5 × 5 | color | apps en los menús y en Ajustes |
| `gemini` | 7 × 7 | color | botón «Abrir Gemini» de Google AI Pro, solo con el icono |
| `ficha-espera` | 9 × 7 | color | ficha «Te espera»: bocadillo «!» |
| `ficha-limite` | 7 × 7 | color | ficha «Límite hasta las HH:MM» y píldora «en el límite»: disco rojo con la pausa «‖» blanca (paleta `glifo.limite`), el mismo símbolo que la bandeja (§11) |

## 13. Tokens del panel

`tokens = {colors, fonts, sizes, pixels, motion, contrast}`

- `colors[id]`: `["#claro", "#oscuro"]` o `["#color"]`, opacos (los translúcidos de la v1 están ya mezclados con el
  fondo del panel). Incluye las barras de uso: madera (normal), ámbar (≥ 75 %) y rojo (≥ 90 %), cada una con
  `-alto`, `-medio`, `-bajo` (las tres franjas de la barra) y `-texto` (la cifra; `uso-madera-texto` es el texto normal).
- `fonts[id] = {family, fallback, size, weight, lineHeight, tabular}`: Segoe UI Variable Text o Display según la
  función; nada por debajo de 12 px; tamaños y alto de línea en DIP; `tabular`, cifras de ancho fijo.
- `sizes[id]`: medidas en DIP a 100 % (texto, huecos, anchos: lo que no es pixel art). **A cada escala se
  redondean a píxeles físicos enteros, cada medida por separado y con los medios hacia arriba, como P**:
  `round(v × escala)` píxeles (`Math.Round(v * escala, MidpointRounding.AwayFromZero)`), es decir
  `round(v × escala) / escala` DIP; un margen de 2 + 2 DIP son 3 + 3 px a 125 %. Así ningún borde cae entre dos
  píxeles. En la página lo hace `Panel.construir` en cada copia. **En WPF no basta `UseLayoutRounding`**: redondea
  los medios al par (a 125 %, 10 DIP dan 12 px y no 13), suma los márgenes antes de redondear (2 + 2 DIP dan 5 px y
  no 6) y no toca los `RenderTransform`. La app pone las medidas ya redondeadas en un diccionario por ventana
  (`Medida.*` y `Pixel.*`, abajo), rehecho con `DpiChanged`; `UseLayoutRounding` queda solo como red.
  Las de las pantallas (`menu-*`, `flotante-*`, `ajuste-hueco`, `campo-*`, `tecla-alto`, `miniatura-hueco`,
  `primera-alto`) son múltiplos de 4 DIP: enteras a 125, 150 y 175 % sin redondear.
- `pixels[id]`: medidas del pixel art de la interfaz en **unidades P** (enteros): `n` = `n × P` píxeles físicos,
  como `n` píxeles de las escenas. Para lo que tiene que verse nítido y alineado con el arte a cualquier escala:
  marco, escalón y repisa de la tarjeta (`tarjeta-*`), marco de la escena (`escena-marco`), alto y esquinas de
  las barras de uso (`barra-alto` = 4, con franjas 1 + 2 + 1; `barra-escalon`), esquinas de fichas, píldoras,
  botones y avisos (`ficha-escalon`), las rayas (`raya`) y el foco (`foco-grosor`) y, en las pantallas, el marco
  de los controles (`control-marco`), el interruptor (`interruptor-ancho`, `-alto` y `-mando`) y los puntos de
  avance de la primera ejecución (`punto` y `punto-actual`). Un id no puede estar a la vez en `sizes` y en `pixels`.
- `motion[id] = {ms, steps, repeat}`: lo que se mueve en la interfaz y no es una pose (abajo, «Movimiento»): duración
  en ms (≥ 1), `steps` = 0 continuo o `n` = en n saltos, y `repeat`, cuántas veces (≥ 1). La página lo usa como
  `--movimiento-<id>` (`<ms>ms ease` o `<ms>ms steps(n,end)`, para `transition` y `animation`) y
  `--movimiento-<id>-veces` (`animation-iteration-count`). En WPF, `Movimiento.<Id>`: su `Duration`; continuo, con
  `KeySpline` 0.25,0.1 0.25,1 (el `ease` de CSS); en n saltos, un `Discrete…KeyFrame` cada `ms / n`; `repeat`, en
  `RepeatBehavior`.
- `contrast[] = {fg, bg, min, kind}`: pares que se comprueban en los dos temas; `kind = "texto"` (AA, 4,5:1) o
  `"glifo"` (3:1: glifos y también los límites de un control y el foco, como pide WCAG para lo que no es texto).
  Cada par (fg, bg) sale una vez: si un color va como texto y como borde sobre el mismo fondo, basta el de texto.
  En las pantallas, `texto-tenue` es además el borde de campos, botones e interruptores (glifo; el texto
  desactivado de un menú, que también lo usa, no necesita contraste); `boton-primario-fondo` es el color de los
  enlaces (texto sobre `panel-fondo` y `tarjeta-fondo`), y `boton-hover` y `boton-pulsado`, los fondos de la fila
  resaltada y de la pulsada de un menú (debajo de `texto`, `texto-suave`, `uso-ambar-texto` y `foco`;
  `boton-pulsado` es también el del engranaje pulsado). La tarjeta que te espera lleva fondos propios
  (`tarjeta-espera-fondo` y `-hover`, y en sus botones `tarjeta-espera-boton-hover` y `-pulsado`; en las demás,
  `tarjeta-boton-pulsado`), y los pares de texto de tarjeta se comprueban también sobre ellos.
  Un par que no está en la lista no está comprobado: antes
  de usarlo, en la página o en WPF, se añade.

**Formas escalonadas.** Marcos, repisa, fichas, píldoras, barras y botones tienen las esquinas recortadas en
escalones de P píxeles físicos. Se construyen con rectángulos alineados a píxeles físicos: en la página, uniones
de rectángulos de fondo (sin `clip-path`, que suaviza el borde cuando el origen cae entre píxeles); en WPF,
rectángulos o un `Path` en múltiplos de P / escala DIP, sobre las medidas ya redondeadas, nunca un recorte con
antialias ni un escalado no entero. La interfaz solo se mueve en píxeles físicos enteros: el alza de la tarjeta al
pasar el ratón (`tarjeta-alza`, 1 DIP redondeado; en WPF, `Medida.TarjetaAlza` en un `TranslateTransform`, que el
layout no redondea: 0,8 DIP a 125 %) y su repisa; el marco de «te espera» parpadea 3 veces solo en color
(`motion`) y se queda ámbar. Las rayas (separadores de menús y listas) miden 1 P (`raya`) y el foco es un anillo
escalonado de `foco-grosor` P. Lo desactivado es un color, `texto-desactivado` (sin par de contraste: WCAG no lo pide
para lo deshabilitado), nunca una opacidad (abajo, «Texto»). Las capas se apilan por el orden del árbol (en WPF, el
de los hijos), sin `z-index`.

**Alto del panel.** Como mucho min(`panel-alto-max`, alto del área de trabajo − 2 × `panel-margen`). Si las tarjetas
no caben, la lista se desplaza y, mientras no se esté al final, abajo sale la pista (`pista-alto`): la raya del
marco y el glifo `chevron` tal cual (ya apunta hacia abajo: es «›» girado); un clic baja.

Nombres derivados (`texto-suave` → Pascal `TextoSuave`):

| token | CSS (boceto) | ResourceDictionary (WPF) |
|---|---|---|
| `colors.texto-suave` | `--texto-suave` | `Color.TextoSuave` (Color) y `Brush.TextoSuave` (SolidColorBrush) |
| `fonts.cifra` | `--fuente-cifra` (abreviada `font`) y `--fuente-cifra-cifras` | `Fuente.Cifra.Familia` (FontFamily «Segoe UI Variable Text, Segoe UI»), `.Tamano` y `.AltoLinea` (Double, en DIP), `.Peso` (FontWeight) y `.Cifras` (FontNumeralAlignment: `Tabular` o `Normal`, para `Typography.NumeralAlignment`) |
| `sizes.panel-ancho` | `--medida-panel-ancho` | `Medida.PanelAncho` (Double, en DIP, ya redondeado a la escala de la ventana) |
| `pixels.tarjeta-marco` | `--pixel-tarjeta-marco` (número); se usa como `calc(var(--pixel-tarjeta-marco) * var(--p))` | `Pixel.TarjetaMarco` (Double, en DIP: `n × P / escala`) |
| `motion.espera-parpadeo` | `--movimiento-espera-parpadeo` y `--movimiento-espera-parpadeo-veces` | `Movimiento.EsperaParpadeo` (Duration, pasos y repeticiones) |

Dos clases de diccionario: uno por tema (`Claro.xaml`, `Oscuro.xaml`, con las mismas claves: colores, pinceles e
imágenes de los glifos de color) y uno por ventana para la escala (`Medida.*` y `Pixel.*`), rehecho con
`DpiChanged`. Las fuentes y el movimiento no dependen de ninguno de los dos. El alto de línea va con
`LineStackingStrategy=BlockLineHeight`, el equivalente exacto de `line-height` (hoy todos los altos de línea pasan
del natural y `MaxHeight` daría lo mismo, pero no si uno bajara de él). El tema del panel sigue a la barra
(`SystemUsesLightTheme`, como los flyouts de Windows); la página sigue `prefers-color-scheme`, que Edge toma del modo
de las apps: si los dos modos de Windows no coinciden, el boceto sin `?theme=` no enseña el tema de la app.

En la página, `--p` es P píxeles físicos en px de CSS (`P / escala`): la fija el arranque en la raíz y el panel en
cada copia con otra escala. `--pixel-*` es un número sin unidad para que `--p` se resuelva donde se usa (una
variable con `var()` dentro se resolvería en la raíz).

**Movimiento.** Lo que se mueve en la interfaz y no es una pose (el parpadeo del marco de «te espera», los cambios de
color al pasar el ratón o al pulsar y el mando del interruptor) sale de `motion`: `espera-parpadeo` (1200 ms, en
1 salto, 3 veces), `boton` (150 ms, continuo) e `interruptor` (120 ms, en 4 saltos). Solo en la app, `panel-entrada`
(200 ms, continuo): al abrirse, el panel sube `sizes.panel-entrada-desplazamiento` DIP desde la barra con
desaceleración cúbica (la de los paneles de Windows), con el fundido a nivel de ventana y nunca con `Opacity`
sobre el texto (ClearType). El boceto no lo anima.
El ajuste «Animaciones» de la app (§16) decide
si hay movimiento: `siempre`, aunque Windows tenga las animaciones apagadas; `windows`, lo que diga
`SystemParametersInfo(SPI_GETCLIENTAREAANIMATION)`, releído en caliente con `WM_SETTINGCHANGE` cuando `wParam` es
`SPI_SETCLIENTAREAANIMATION` (0x1043); `nunca`, nada. Edge da ese mismo ajuste de Windows como
`prefers-reduced-motion`, así que la página sin `?still` se porta como `windows`, y con `?still=1`, como `nunca`.
Sin movimiento: cada pose, en su `still` (§6), también la de la bandeja; el marco de «te espera», ámbar y sin
parpadeo; sin transiciones; los `then` siguen a su hora. Al cambiar el ajuste, se repinta y se reprograma el reloj
(§16).

**Sombras.** El panel y el menú del icono son ventanas: llevan la sombra, el borde y las esquinas de DWM
(`DWMWA_WINDOW_CORNER_PREFERENCE` = `DWMWCP_ROUND`, `DWMWA_BORDER_COLOR` = `panel-borde`), no una sombra pintada.
Las capas dentro del panel (menús y cajas) llevan la sombra en un elemento aparte, detrás, nunca un `Effect` sobre el
texto (abajo). En la página, la sombra de la ventana del panel la pinta el escritorio de muestra: no es de la app.

**Solo página.** El CSS que solo sirve a la página de muestra y nunca llegará a la app (el escritorio de muestra, la
hoja de escalas, las vistas de la página, las sombras que en la app pone DWM) va entre `/* solo página[: qué] */` y
`/* fin solo página */`. Fuera de esos bloques, cada número del CSS sale de un token (§14).

**Texto.** Con ClearType, como lo enseña Edge en el boceto: `TextOptions.TextRenderingMode=Auto` (sigue el ajuste del
sistema) y `TextFormattingMode=Ideal` (el valor por defecto de WPF; con `Display`, los anchos dejan de ser los de Edge
y los nombres se cortan en otro sitio). Nada de `Opacity` ni de `Effect` por encima del texto, que lo pasarían a
escala de grises: el fundido de entrada, si lo hay, es de la ventana (DWM), no del contenido.

## 14. Comprobaciones (`gen.js` falla si alguna falla)

- **Forma**: campos obligatorios y desconocidos, sin `null`, tipos iguales por ruta, arrays homogéneos, enteros,
  ASCII, identificadores válidos, `version` = 2, cada `when` con al menos una lista y ninguna vacía; el JSON escrito
  se vuelve a leer y tiene el mismo contenido.
- **Colores y paletas**: `#RRGGBB` sin alfa, uno o dos valores, caracteres válidos, ninguna paleta vacía,
  toda paleta citada existe; todo carácter de unas filas tiene color en su paleta.
- **Sprites**: filas rectangulares, al menos un píxel opaco, ancla dentro (entre 0, 0 y w, h).
- **Poses**: fps 1-60, `seq` y `still` válidos, `then` solo y siempre en las de una vez y con un estado de hueco,
  `still` = último paso en las de una vez, `origin` dentro de la caja, sprites que existen y nada fuera de la caja
  en ningún fotograma. Las de una vez solo en estados de hueco de un ocupante (ni en `durmiendo`, `limite`,
  durmiente, ambiente ni bandeja, ni sin usar).
- **Ocupantes**: todos los estados, poses que existen, `z` y `when` válidos, como mucho una capa de una vez por estado.
- **Composición**: estados y prioridad exactos, `maxVisible`, una luz para cada estado de hueco y para vacío,
  cerrada, durmiendo y límite; cartel con sus sprites (ancla 0, 0), 10 cifras y `max` entre 1 y 9.
- **Habitaciones**: 56 × 36, fondo completo y sin huecos, paleta cerrada con los mismos caracteres, parches,
  ventanas y huecos dentro, exactamente `maxVisible` huecos, cielos completos para cada nombre, las cuatro luces en
  cada hueco, `lit` con la clave del ocupante y una paleta compatible con la suya, **cada estado que puede ir en un
  hueco (los de hueco y `limite`) colocado en cada hueco cabe en la habitación**, y lo mismo para el durmiente (sus
  capas o, si no hay, `durmiendo`), el ambiente y el cartel.
- **Cielo**: tres nombres, 12 meses, horas `HH:MM` y amanecer antes que atardecer.
- **Bandeja**: todos los tamaños × barras × estados y ninguna barra ni estado de más, cada fotograma exactamente
  N × N, `origin` 0, 0, poses en bucle, un color en `barColors` para cada barra, reglas de los tamaños derivados.
- **Glifos**: monocromos solo con `#`, de color con paleta, caja = filas (exacta).
- **Tokens**: pares de contraste en los dos temas (texto ≥ 4,5:1, glifos y bordes ≥ 3:1), sin repetir un par
  (fg, bg); tipografía ≥ 12 px; `pixels` enteros y sin repetir ids de `sizes`; `motion` con `ms` ≥ 1, `steps` ≥ 0
  y `repeat` ≥ 1.
- **Poses que pide la app** (§2): `mini.parpadeo` existe y va en bucle.
- **Regla P**: la tabla cuadra con `round(2 × escala)`.
- **Página**: una plantilla con sus tres marcas, nombres `NN-nombre.css|js`, cabecera `Dueño:` válida,
  sin red (`fetch`, `XMLHttpRequest`, `import()`, `@import`, URL externas), sin `</script>` ni `</style>`,
  JavaScript sin errores de sintaxis, **ámbito global limpio** (§15); `TODO(dueño)` solo de dueños conocidos.
  **Tokens de la página**: cada `--medida-<id>`, `--pixel-<id>`, `--fuente-<id>` (con `-cifras`), `--movimiento-<id>`
  (con `-veces`) y `--bandeja-barra-<barra>` que nombra un archivo de `pagina/` existe en `tokens.sizes`,
  `tokens.pixels`, `tokens.fonts`, `tokens.motion` o `tray.barColors`, y ninguno lleva valor por defecto en
  `var()`: una medida que falta en el contrato tiene que fallar aquí, no caer en silencio en un número escrito a
  mano. Se buscan en el texto, así que
  un nombre que se construye en JavaScript (`'--medida-' + id`) no se ve; los colores (`--<id>`, sin prefijo) no
  se comprueban porque no se distinguen de las variables locales de cada archivo.
- **src/**: solo los módulos que carga `gen.js` (más `util`, `formato`, `validar` y `demo`); un archivo más es un error.
- **Números del CSS** (`pagina/*.css`): fuera de los bloques «solo página» (§13), ni medidas con unidad (salvo 0), ni
  tiempos, ni colores, ni `steps()` o `cubic-bezier()`, ni números sueltos en `opacity` (salvo 0 y 1), `font-weight`,
  `z-index`, `line-height`, `animation` y `transition`: salen de los tokens. Valen los factores de `calc()` y los
  porcentajes. Una marca sin su pareja también falla.
- **Datos ficticios** (`src/demo.js`, §16): `{nombres, escenarios}` con `normal`; cada cuenta con sus claves y
  ninguna más, una sala de su ocupante (§8), estados conocidos, `limite` y reinicios `{corto, exacto}`, usos enteros de
  0 a 100 (o `null`); `demo.json` al día.
- **De cada módulo** (`comprobar` de su dueño):
  - personajes: Clawd y el mini solo con sus caracteres (o, h, c, s, e: sin brillo ni colorete); el fotograma
    `still` de cada pose de ocupante, y el de `clawd.cama`, enseña al personaje; ritmo tranquilo, de 6 a 8 fps
    (12 solo en `*.terminado`, el salto), y `*.trabajando` a ráfagas, con 6 cambios de imagen por segundo de media
    como mucho; las paletas iluminadas `clawd.fria`, `.ambar` y `.tenue` con los
    caracteres de `clawd`.
  - habitaciones: ventana en cada habitación salvo el espacio; portátil en todos los niveles de luz de un hueco o
    en ninguno (aviso); lo que va delante y puede verse con alguien en los huecos no tapa a ningún ocupante
    despierto (`trabajando`, `espera`, `libre` ni `limite`, en ningún fotograma ni hueco), y ninguno de ellos tapa
    el cartel «+N»; en cada mes, el amanecer más su margen va antes que el atardecer menos el suyo; la luz ámbar se
    lee cálida (dentro del halo o del aura, nivel 1, la pared iluminada tiene tono HSL de 30° a 50° y saturación
    ≥ 35 %, en los dos temas); la fría se lee fría en oscuro (nivel 1 con el matiz OKLCH a ±35° del de la luz y croma
    de 0,02 a 0,06); la paleta `cerrada` conserva el matiz (ningún color con saturación ≥ 15 % gira más de 10°).
  - bandeja: el borde de la silueta (lo opaco que toca lo transparente o el canto) tiene 3:1 o más contra su
    barra en todos los tamaños, barras, estados y fotogramas; el «!» no toca el contorno de la insignia; los
    estados se distinguen en gris (los `still` de cada par difieren en al menos ⌈8 · (N / 16)²⌉ píxeles con una
    diferencia de 0,12 o más en luminancia codificada en sRGB, contando lo transparente como la barra); 3
    cambios por segundo de media como mucho; entre los estados animados, el de más prioridad no se mueve menos;
    todo estado animado, quieto al menos el 60 % de su ciclo; cada estado del icono con su prioridad; ningún
    fotograma vacío.
  - mascotas: todas las poses, las miniaturas y los iconos de cada figura, de cada personaje de serie y de cada pieza del
    creador se pueden montar, con y sin gorro; cada letra tiene color; la miniatura mide 17 filas como mucho; en la
    bandeja el borde tiene 3:1 o más contra su barra y los estados no se confunden; `order` dice todas las opciones;
    cada color tiene tantos tonos como letras su gama; los personajes de serie solo piden piezas y colores que existen.
    Cada sprite de un ocupante lleva su gorro en todas las épocas (§18).
  - panel: los tokens de las barras (tres franjas y texto en madera, ámbar y rojo), `atencion` y `critico` con
    formas distintas, `barra-alto` ≥ 4 con `barra-escalon` ≥ 1 y menor que la mitad, y un aviso si un color de
    texto no tiene par de contraste; cada glifo cabe en su fila con al menos 1 px físico de aire a 100, 125, 150 y
    175 %, y los marcadores de sesión apilados, con al menos P; los tonos medios de madera, ámbar y rojo se
    distinguen con protanopía y deuteranopía (Machado 2009) y en gris: ΔE2000 ≥ 10 (≥ 8 en gris), en los dos temas.
- **Avisos** (no fallan): sprites sin usar, un hueco con portátil solo en algunas luces (habitaciones) y un color de
  texto sin par de contraste (panel).

## 15. Dueños

| archivo | dueño | qué |
|---|---|---|
| `gen.js`, `src/util.js` (congelado), `src/formato.js`, `src/validar.js`, `ESQUEMA.md` | arquitecto | generador, esquema, escritor, comprobaciones, este documento |
| `src/demo.js` | panel | datos ficticios del panel (escenarios y cuentas) para `demo.json` y `#demo` |
| `src/personajes.js` (prefijos `clawd`, `mini`, `arco`, `fx`; sección `occupants`) | personajes | Clawd, Arco, mini Clawd, efectos |
| `src/habitaciones.js` (prefijos `sala`, `cartel`; `rooms`, `composition`, `sky`) | habitaciones | decorados, luces, cielos, ambiente, regla |
| `src/bandeja.js` (prefijo `bandeja`; `tray`) | bandeja | iconos de la bandeja |
| `src/mascotas.js` (prefijos `mascota`, `gorro`; `mascots`, `seasons`), `src/creador.js`, `src/taller.js` | mascotas | las figuras y sus gorros, las piezas del personaje a medida y el código que las monta (§17) |
| `src/interfaz.js` (prefijo `glifo`; `glyphs`, `tokens`) | panel | glifos y tokens |
| `pagina/00-plantilla.html`, `01-arranque.js`, `02-pagina.css` | arquitecto | plantilla, arranque y registro de vistas, estilos de la página |
| `pagina/10-motor.js` | habitaciones | motor de referencia; la API de su cabecera no se rompe (la usan a la vez el panel, la bandeja, las escalas y las pantallas): se puede ampliar, no cambiar ni quitar |
| `pagina/20-panel.*`, `50-errores.js`, `51-escalas.*` | panel | panel, errores, escalas |
| `pagina/30-habitaciones.*` | habitaciones | matriz habitación × estado en los dos temas, cielos y cartel «+N» |
| `pagina/31-personajes.*` | personajes | poses ×2 y ×8 |
| `pagina/32-bandeja.*` | bandeja | tamaños × barra × estado |
| `pagina/33-mascotas.*` | mascotas | todas las mascotas, con y sin gorro, y el creador |
| `pagina/40-pantallas.*` | pantallas | menús, ajustes, primer arranque |

Cada dueño toca solo sus archivos y sus prefijos; `gen.js` rechaza ids fuera de los prefijos, ids repetidos y
secciones dadas por dos módulos.

**Ámbito de la página.** Todos los `<script>` comparten el ámbito global, así que cada archivo de `pagina/` va
dentro de una IIFE (`(() => { … })();`). Los únicos nombres globales son `Pagina` (arquitecto, `01-arranque.js`),
`Taller` (mascotas, `src/taller.js`, que `gen.js` pone delante de los demás), `Motor` (habitaciones, `10-motor.js`), `Panel` (panel, `20-panel.js`) y `Pantallas` (pantallas, `40-pantallas.js`),
declarados con `const` (también vale asignarlos con `window.X =`). `gen.js` lo comprueba con el propio motor de
JavaScript (instancia las declaraciones de cada archivo sin ejecutarlo) y busca en el texto las asignaciones a
`window` y a `globalThis`: una `function`, `var`, `let`, `const` o `class` de nivel superior, o una asignación a
`window`, con otro nombre o de otro dueño es un error. La plantilla pone además, antes de cargar nada,
`window.franjaError` y `window.PARAMETROS` (la franja roja de errores y los parámetros de la URL). En el CSS, las clases
nuevas de cada archivo llevan el prefijo de su vista (`pers-`, `bandeja-`, `pantalla-`, `escalas-`…); las del
panel (de la v1, sin prefijo) son del panel: las demás vistas las usan, pero no las redefinen. Para añadir algo a la página basta con un archivo nuevo en `pagina/`
(`NN-nombre.js` o `.css`, con `Dueño:` en la cabecera): se une en orden de nombre y una vista se registra sola con
`Pagina.registrar({id, titulo, nota?, construir(host, ctx)})`.

## 16. La página (`boceto-v2.html`)

Autocontenida (sin red); el contrato va en `<script type="application/json" id="datos">`. Parámetros:

| parámetro | valores | sin él |
|---|---|---|
| `?vista=` | `panel`, `habitaciones`, `personajes`, `bandeja`, `mascotas`, `menu`, `ajustes`, `primera`, `errores`, `escalas` | todas, con una cabecera de mandos |
| `?theme=` | `light`, `dark` | el del sistema, en vivo |
| `?still=1` | sin movimiento: cada pose en su `still` (§6) | con movimiento, salvo con «reducir movimiento» |
| `?hora=` | `dia`, `atardecer`, `noche` | el cielo de la hora local (§10) |
| `?temporada=` | una de `seasons` (`navidad`) | sin gorros |
| `?escala=` | `1`, `1.25`, `1.5`, `1.75`, `2`… (de 0,5 a 4) | P sale del `devicePixelRatio` real |
| `?escenario=` | `normal`, `limite`, `cerrado`: los datos ficticios del panel (vistas `panel` y `escalas`) | `normal` |

`?escala=` simula esa escala con DPR 1 (todo se amplía con `zoom`); para ver píxeles físicos reales, mejor Edge con
`--force-device-scale-factor=1.25`, `1.5` o `1.75`. Los escenarios: `normal` (Trabajo 1 con tres sesiones, dos a
la vista y «+1»; Trabajo 2 te espera; Personal duerme en segundo plano; Google AI Pro con Antigravity trabajando),
`limite` (Trabajo 1 en el límite, barras ámbar y rojas, una sesión que te pregunta) y `cerrado` (todas las apps
cerradas). Cualquier error de JavaScript saca una franja roja arriba.

API del motor para las vistas: ver la cabecera de `pagina/10-motor.js`. Un solo reloj, programado para el
próximo cambio de imagen de lo que se ve; lo que no está en pantalla (o con la pestaña oculta) no se anima. Sin nada
visible que pueda cambiar no hay temporizador, y con un cielo nuevo se repintan solo las habitaciones visibles.
`Motor.lienzoSala(sala, estado, {escala, cielo, tema})`: con `tema`, el lienzo se queda en ese tema (si no, sigue
al de la página); así una vista enseña los dos temas a la vez.

**El reloj en la app.** Un solo `DispatcherTimer` para el icono y el panel. Su próximo disparo es el mínimo de: el
próximo cambio de fotograma del icono (solo en `trabajando` o `espera`, y con movimiento) y, con el panel visible,
el próximo cambio de las escenas y el próximo cambio de cielo (§10). Con el panel oculto y el icono quieto
(`reposo`, `limite`, `terminado` o sin movimiento) no hay ningún disparo. Al mostrar el panel se recalcula el cielo
y se repinta.

API del panel (cabecera de `pagina/20-panel.js`): las pantallas se montan sobre el panel sin copiar su marcado,
con estos enganches, que el panel conserva aunque cambie por dentro:

| enganche | qué hace |
|---|---|
| `Panel.construir(host, {escala, cuentas, alMenu, alAjustes, alLogin, cuerpo, altoMax})` | monta el panel y devuelve su elemento; sin `cuentas`, las del escenario de la URL; `altoMax`, el alto del área de trabajo menos los márgenes (§13) |
| `alMenu(cuenta, boton, panel, extra)` | clic en «⋯» de una tarjeta (menú de la cuenta); `extra` es el de `panel.abrirMenu` |
| `alAjustes(panel, boton, extra)` | clic en el engranaje de la cabecera (`boton`, para su `aria-expanded`) |
| `alLogin(cuenta, panel)` | clic en «Iniciar sesión» de una tarjeta sin sesión de uso (sin él, un aviso) |
| `cuerpo(host, volver)` | el panel abre con esa vista en lugar de las tarjetas |
| `panel.mostrar(construir)` / `panel.volver()` | cambia las tarjetas por otra vista (`construir(host, volver)`) y vuelve; el foco vuelve a donde estaba |
| `panel.capa(nodo, {foco})` → `quitar()` | pone un nodo encima del panel, dentro de él; Esc quita la última capa y el foco vuelve a donde estaba (con `foco: false`, no lo toca) |
| `panel.avisar(texto)` | aviso breve abajo del panel: lo que haría la app con ese clic |
| `panel.botonMenu(id)` / `panel.abrirMenu(id, extra)` | el «⋯» de la cuenta `id` (o `null`) / como pulsarlo: llama a `alMenu` y devuelve lo que devuelva |
| `panel.abrirAjustes(extra)` | como pulsar el engranaje: llama a `alAjustes` |
| `Panel.escritorio(host, {escala, cuentas, alMenu, alAjustes, alLogin, cuerpo, alMenuBandeja})` | escritorio de muestra; devuelve `.desk` con `.panel`, `.icono`, `pintarIcono({terminado})` (repinta el icono al cambiar la opción) y `altoMax()` |
| `alMenuBandeja(icono, panel, evento)` | clic derecho en el icono de la bandeja |
| `Pantallas.escritorio(host, op)` | (de `40-pantallas.js`) el escritorio con todo enganchado: menú del icono, «⋯», engranaje con Ajustes e inicio de sesión; la vista «panel» lo usa si existe |
| `Panel.cuentas(escenario)`, `Panel.ESCENARIOS`, `Panel.CUENTAS` | datos ficticios (de `src/demo.js`, en `#demo`): una copia de los de un escenario, la lista `[[id, nombre]]` y los de `normal` |
| `Panel.estadoIcono(cuentas, op)`, `Panel.tamanoIcono(escala)` | estado del icono (§11; `terminado` solo con `op.terminado`, la opción de Ajustes, encendida por defecto) y el tamaño de su dibujo a esa escala |

El «⋯» y el engranaje llevan `aria-haspopup="menu"` cuando hay `alMenu` o `alAjustes`. Teclado del panel: ↑/↓
entre filas (cabecera, nombre de cada cuenta, sus sesiones), ←/→ dentro de una fila, Inicio y Fin, Intro o
Espacio; Esc quita la última capa, si no vuelve de la vista abierta y, si tampoco, cierra el panel (en la página,
un aviso). La forma de una cuenta (`{id, nombre, plan, app, sala, abrir, estadoApp, limite?, sesiones, uso,
notaUso?, error?, gemini?}`, con `limite = {corto, exacto}` como un reinicio) está en la cabecera de `20-panel.js`:
es la de los datos ficticios, no del contrato. Los datos están en `src/demo.js`: `gen.js` comprueba su forma (§14),
los escribe en `demo.json` (UTF-8; la app solo lo lee con `--demo`) y los incrusta en la página como
`<script type="application/json" id="demo">`, de donde los lee el panel.

**Pantallas** (`pagina/40-pantallas.js`), montadas con esos enganches:
- Menús (`role=menu`) y cajas flotantes (confirmar «Cerrar del todo», inicio de sesión de uso) van en capas del
  panel (`panel.capa`), **cada submenú en su propia capa**: Esc cierra primero el submenú y después el menú, y el
  foco vuelve a quien lo abrió. El menú del icono de la bandeja es una ventana aparte, encima de la barra. Un
  submenú se abre al lado de su menú, solapado `submenu-solape` DIP (como Windows), y menús y cajas quedan a
  `menu-margen` del borde del área de trabajo. Un elemento `{rotulo, glifo}` es un rótulo: no se elige y el
  teclado lo salta.
- Ajustes y la primera ejecución son vistas del panel (`panel.mostrar` o `cuerpo`), con volver (‹ o Esc).
- Las miniaturas de las habitaciones en Ajustes van con media P (§3):
  `Motor.lienzoSala(sala, estado, {escala: Pm / 2})`, con `Pm = max(1, round(P / 2))`.
- Los ajustes que guarda la app (no son del contrato; detalle en la cabecera de `40-pantallas.js`):
  - por cuenta: nombre, orden, oculta, habitación (solo las de su ocupante, §8), segundo plano (Claude:
    `preferences.menuBarEnabled` del perfil, que solo se escribe con esa instancia cerrada), abrir con Windows
    (abre oculta con `--startup`) y, solo en las de Claude, la sesión de uso propia del widget (Google AI Pro lee el
    uso con la sesión de agy, de solo lectura: el widget no inicia sesión de Google); en «Cuentas» se añade una
    cuenta de Claude (nombre y nota; empieza «Sin iniciar»);
  - generales: animaciones (`siempre`, `windows` = como Windows, `nunca`; §13), el estado `terminado` del icono
    (`terminado`, encendido por defecto; §11), arrancar con Windows
    (HKCU\…\Run), atajo del panel (Win+Mayús+I; si otra app lo tiene, se avisa), ocultar en la bandeja los
    iconos de Claude, Antigravity y Gemini (`IsPromoted` = 0) y actualizaciones con gh (al día, buscando, hay
    una nueva o sin gh).

Para confirmar que no hay errores, captura con Edge sin ventana y `--screenshot` con `--virtual-time-budget`
de 3000 ms o más, con y sin `?still=1`: con `--dump-dom` no se ejecuta `requestAnimationFrame`, así que el reloj
no avanza y los errores del bucle no salen.

## 17. Las mascotas (`mascots`)

Quién hace la guardia: en la torre de la aldea, en la cabecera del panel, en los primeros pasos y en el icono de la
bandeja. Las casas no cambian: en las de Claude vive Clawd y en la de Antigravity, Arco (§7).

| campo | tipo | qué es |
|---|---|---|
| `default` | id | la mascota oficial, la que sale sin elegir nada |
| `order` | id[] | las que se ofrecen, por orden: figuras (`figures`) y personajes de serie (`builder.presets`) |
| `hat` | id de paleta | los colores de los gorros (`1`-`5`), comunes a todas |
| `figures` | dicc. id → figura | las dibujadas a mano |
| `builder` | registro | las piezas del personaje a medida |

Una **figura** lleva filas de caracteres sin contorno (lo pone el taller, con el color `o` de su paleta). Todo lo demás
son **trozos**, `{x, y, rows}` en coordenadas del dibujo base (pueden salirse de él hasta 10 píxeles): una letra pinta,
`.` borra y el espacio deja lo que había.

| campo | qué es |
|---|---|
| `palette` | sus colores; los del gorro se suman |
| `rows` | el dibujo base, de frente y en reposo |
| `behind?`, `over?`, `front?` | lo de detrás (solo donde no hay nada), lo que lleva en la cabeza (cede el sitio al gorro de la época) y lo de delante de la cara |
| `eyes` | `closed`, `tired` y `happy`: la cara de cada estado |
| `arms` | `half` y `up`: el saludo |
| `waist` | la fila que se quita al encogerse (respirar, dormir) |
| `spyglass` | `[x, y]` desde los pies: por dónde sale el catalejo mirando a la derecha |
| `hats` | época → trozos del gorro |
| `off?` | letra → letra: lo que se apaga cuando duerme (la luz del faro) |
| `drawn?` | pose → `{drop, rows}`: una pose con su propio dibujo; el gorro baja `drop` filas |
| `icon?` | retoque solo para la bandeja |
| `mini` | la miniatura (cabecera, bandeja a 16 y 32 px), con los mismos campos; `moves?`, sus gestos en el icono |
| `sizes?` | tamaño del icono → su propio dibujo, como `mini` (lo usa Clawd) |

El **taller** (`src/taller.js`) monta con eso las diez poses del vigía (`base`, `parpadeo`, `respira`, `brazoMedio`,
`brazoArriba`, `feliz`, `mesa0`, `mesa1`, `cansado0`, `cansado1`), la miniatura y los iconos de la bandeja. Es la
referencia: la app lo repite en `src/Atalaia/Mascotas/Taller.cs` y las pruebas comparan los dos píxel a píxel
(`tests/Atalaia.Tests/Mascotas/Oro/generar.js`).

El **personaje a medida** sale de `builder`: un cuerpo (`body`, una figura sin paleta) y una opción de cada apartado de
`slots`, puestas en el orden de `layers`. Cada opción puede cambiar el cuerpo (`body`), añadir algo detrás (`behind`),
encima (`crown`) o delante (`front`), y lo mismo en la miniatura (`mini`, siempre). `shows` (en los sombreros) dice
cuánto pelo se ve: `all`, `sides` o `none`; `sleeves` (en la ropa), de qué color es cada letra de las mangas. Los
colores: `inks`, fijos, y las gamas de `colors`, que dan a las letras de `ramps` los tonos elegidos (`skin`, y los demás
con el nombre del apartado y `Color`: `hairColor`, `topColor`…), en el orden de `colorOrder`. `presets` son personajes ya hechos: los de `order` se
ofrecen como una mascota más, e `inicio` es con el que empieza el creador.

**Una mascota nueva:** se dibuja en `src/mascotas.js`, con su gorro para cada época de `seasons`, y se añade a `ORDEN`.
`node gen.js` dice lo que falte; `node design/mascotas/hoja.js hoja.png poses <id>` saca una hoja para mirarla de cerca.
Su nombre, en los dos idiomas, va en los textos de la app (`Mascota_<id>`).

## 18. Las épocas (`seasons`)

Por cada época con gorros, `hats`: sprite de un ocupante → `{sprite, x, y}`, el gorro que se pinta encima, justo
después de él, con la esquina en `(x, y)` desde su ancla. El gorro queda siempre por encima del corte de la luz de la
pantalla (§8), así que no cambia con ella. Solo se ponen si la app dice que es esa época: las fechas son suyas
(Navidad, del 8 de diciembre al 6 de enero). Los de las mascotas van en sus figuras (`hats`, §17).

**Una época nueva** (Halloween, por ejemplo): un gorro para cada figura, para su miniatura y para el cuerpo del creador,
todos con la misma clave en `hats` (los de Clawd y Arco en las casas salen solos de los suyos), sus fechas en la app
(`Epocas`, en `src/Atalaia/Aldea/Modelo.cs`) y sus adornos en la aldea.
