# Problemas conocidos de Atalaia

## «Uso no disponible» o «Uso sin actualizar»

Atalaia pregunta el uso cada diez minutos y, si falla, vuelve a probar sola cada vez más espaciado (diez minutos como mucho). Un fallo suelto se arregla solo. La causa está en `equipo.json` (`cuentas`, `causa`) y en `registro.txt`, en las líneas de `[Uso]`.

- **«Sin conexión», no se llega al servicio o no contesta**: mira si hay internet y, en la tarjeta, «Reintentar». En una empresa, `proxy: true` o un antivirus que revisa las conexiones pueden cortarla: hace falta su informático.
- **429**: demasiadas consultas seguidas. Esperar.

## «Falta Claude Code»

El uso se lee con Claude Code, que la app de Claude descarga sola. Hay que abrir Claude y esperar unos minutos con internet; si no llega, entrar en su pestaña Code. En `equipo.json`, `claudeCode.instalado` pasa a `true`.

## «Falta tu permiso para leer el uso» o «El permiso ha caducado»

Atalaia lee el uso con un permiso propio, aparte de la sesión de Claude, que dura un mes. En la tarjeta de la cuenta (o en Ajustes, en la cuenta, «Leer el uso»), «Dar permiso» o «Renovar»: se abre el navegador para entrar con esa cuenta.

- **No se abre el navegador**: mientras espera, «Copiar el enlace» y pegarlo en el navegador. Si la página da un código, se pega en la misma caja. El enlace y el código son secretos: no se comparten con nadie.
- **«Has entrado con otra cuenta» o «El permiso es de otra cuenta»**: el navegador tenía abierta otra cuenta. Hay que cambiar de cuenta en la página y volver a dar el permiso.
- **«Entra con tu cuenta en Claude»**: en esa ventana de Claude no ha entrado nadie. Primero se entra en Claude.

## «Tu plan no da datos de uso»

El servicio no da límites para el plan de esa cuenta. No es un fallo ni hay nada que arreglar: las sesiones se ven igual.

## No se ve el icono

Windows guarda los iconos nuevos bajo la flecha ^, junto al reloj. Se arrastra desde ahí a la barra, o se enciende en Configuración › Personalización › Barra de tareas › Otros iconos de la bandeja del sistema. Si no está tampoco ahí, Atalaia no está abierta: se abre desde Inicio.

## El atajo de teclado no hace nada

Otra app lo usa ya: Ajustes lo dice y en `registro.txt` sale «ocupado por otra app». En Ajustes, «Atajo» › «Cambiar». Con Escritorio remoto, algunas combinaciones se quedan en el otro equipo.

## Falta una cuenta

- Solo salen las cuentas que se han abierto alguna vez en este equipo y con este usuario de Windows.
- Puede estar oculta: en Ajustes, en la cuenta, «Mostrar en el panel».
- `claude.de` es `InstaladorAntiguo`: es una versión vieja de Claude que Atalaia no admite. Hay que instalar la actual desde claude.com/download.
- Para tener otra cuenta de Claude a la vez: Ajustes › «Añadir cuenta de Claude…».

## Faltan sesiones de Claude

- Salen las que están abiertas ahora: las de la pestaña Code de la app y las de Claude Code en una terminal. Las conversaciones normales de Claude no salen.
- No salen las de WSL ni las de otro equipo.
- Si acaba de abrirse, puede tardar unos segundos.

## Antigravity sale sin sesiones

Hace falta un aviso que le dice a Atalaia cuándo trabaja cada una: en Ajustes, en la cuenta de Antigravity, «Sesiones» › «Instalar». Cada conversación sale en cuanto el agente trabaja en ella. Si ya está instalado y no salen, escribir algo en una y volver a mirar.

- **«Antigravity no tiene sesión»** o **«Falta una herramienta de Antigravity»**: es solo el uso. Se lee con `agy`, la herramienta de terminal de Antigravity: hay que instalarla o iniciar sesión en ella.

## Atalaia no se actualiza

Busca versiones nuevas en GitHub. Si la red lo impide sale «no se ha podido buscar». Se puede instalar encima desde github.com/adrianblag/atalaia/releases: los ajustes se quedan.

## Windows avisa al instalar («Windows protegió su PC»)

El instalador no va firmado. Si se ha bajado de github.com/adrianblag/atalaia: «Más información» › «Ejecutar de todas formas». Si no hay ese botón, lo impide la empresa: hace falta su informático.

## No se mueve nada, o se ve mal

- Windows apaga las animaciones con Escritorio remoto o si se han quitado en Accesibilidad, y Atalaia hace lo mismo. En Ajustes, «Animaciones» › «Siempre».
- Si al conectar por Escritorio remoto o cambiar de pantalla algo se queda a medio pintar, cerrar y abrir Atalaia: clic derecho en el icono › «Salir», y abrirla desde Inicio.

## Atalaia se cierra sola

Si se cierra por un fallo se vuelve a abrir. Si se repite tres veces en dos minutos se queda cerrada: `ultimo-fallo.txt` dice por qué. Si hay una versión nueva, instalarla. Si no, este sí necesita `informe.md`.
