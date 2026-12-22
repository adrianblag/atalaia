# Cómo funciona Atalaia por dentro

Qué mira la app para saber cada cosa, qué no toca y por qué. El mapa del código está en `src/Atalaia/LEEME.md`.

Nada de esto es un contrato público: Claude, Claude Code y Antigravity pueden cambiarlo en cualquier versión. Por eso cada lector
es tolerante y, si falla, lo dice en su tarjeta sin tumbar la app.

## Claude

Cada cuenta es una instancia de Claude Desktop con su propia carpeta de datos (un *perfil*). Electron bloquea una instancia por
carpeta: volver a activarla con la misma trae la ventana que ya estaba abierta.

- **Perfiles.** El de siempre se abre como desde el menú Inicio. Los que añade Atalaia, con
  `--user-data-dir=%LOCALAPPDATA%\ClaudeProfiles\<nombre>`. Claude es una app MSIX y Windows desvía esa ruta a la carpeta de su
  paquete (`%LOCALAPPDATA%\Packages\Claude_…\LocalCache\Local\…`), que es la que lee Atalaia.
- **Abierta, en segundo plano o cerrada.** Lo dice el proceso principal de cada instancia (sin `--type=`) y si tiene alguna ventana a
  la vista.
- **Sesiones.** Cada Claude Code, también el de la pestaña Code, apunta su estado en `~/.claude/sessions/<pid>.json`: trabajando,
  esperando (un permiso o una pregunta) o libre. Atalaia vigila esa carpeta y solo abre los `.json`; los `.key` de al lado son
  secretos y no se abren nunca. Una sesión vale si su proceso sigue vivo y su hora de inicio coincide.
- **Ir a una sesión.** Un enlace `claude://code/…` abierto con el perfil de esa sesión: abierto por el sistema, iría siempre al
  perfil por defecto.
- **Uso.** Se lo pregunta al propio Claude Code, el mismo dato que enseña `/usage`. Para eso cada cuenta tiene un permiso aparte:
  un inicio de sesión oficial de Claude Code en `%LOCALAPPDATA%\Atalaia\claude\<cuenta>`, que solo usa Claude Code. Atalaia no
  lee, no guarda ni renueva tokens. Si al dar el permiso la página enseña un código, lo que se pega en Atalaia pasa a Claude Code
  sin guardarse ni apuntarse; y del permiso ya dado solo se lee el correo, para decir con qué cuenta hay que entrar al
  renovarlo. El uso se consulta cada 10 minutos y al abrir el panel.

## Antigravity y Gemini

- **Abiertas.** Por sus procesos principales.
- **Trabajando.** Un complemento de Antigravity en `~/.gemini/config/plugins/atalaia/`, que se instala y se quita desde Ajustes. Sus
  *hooks* llaman a un ejecutable mínimo, que apunta el estado de cada conversación en `%LOCALAPPDATA%\Atalaia\antigravity` y sale
  en unos 40 ms. Antigravity no avisa cuando espera una aprobación: solo se sabe si trabaja o está libre.
- **Uso.** `agy usage --json`, la herramienta de terminal de Antigravity, con la sesión que ella tenga.

## La bandeja

- El icono de Atalaia queda a la vista y los de Claude, Antigravity y Gemini pueden ir a la flecha de ocultos (`IsPromoted` en
  `HKCU\Control Panel\NotifyIconSettings`). Al desinstalar se deja como estaba.
- **Cerrar del todo** una cuenta manda a sus ventanas el fin de sesión de Windows: se cierra en orden. Si hay sesiones a medias, antes
  se pregunta.
- **Segundo plano** es un ajuste del propio Claude; Atalaia solo lo cambia con esa instancia cerrada.

## Lo que se guarda en el equipo

En `%LOCALAPPDATA%\Atalaia`: los ajustes, el historial de uso (14 días), la bitácora (30 días, con los títulos de las sesiones), el
registro de la app y los permisos para leer el uso. Desinstalar lo borra todo. No se leen las conversaciones.

## Lo que no se usa

- El % de CPU: hay picos aunque no trabaje nadie.
- Las transcripciones de las sesiones.
- Las credenciales de Claude Desktop ni de Antigravity.
- Las sesiones en la nube no dejan rastro en el equipo y no salen.

## El dibujo

Todo el pixel art sale de `design/diorama/` (`node gen.js` genera `diorama.json`, que la app lleva incrustado) y la aldea, de
`design/ventana/`. Un píxel del dibujo mide siempre un número entero de píxeles de la pantalla: 2 al 100 %, 3 al 125 y 150 %, 4 al
175 y 200 %. El movimiento se puede apagar y todo se entiende también parado.

## Versiones

[Velopack](https://velopack.io) hace el instalador y las actualizaciones, desde las *Releases* de GitHub. La app lleva .NET dentro:
no pide permisos de administrador ni descarga nada más. `herramientas/empaquetar.ps1` prepara una versión y `publicar.ps1` la publica;
con `-Variante prueba` sale «Atalaia Prueba», que convive con la de verdad sin tocar sus datos.
