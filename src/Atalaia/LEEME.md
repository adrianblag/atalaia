# Atalaia: mapa del código

App de bandeja de Windows 11 en C#/WPF (.NET 10). El diseño aprobado está en `design/diorama/`
(ESQUEMA.md es el contrato); la app lo lee tal cual y no se toca desde aquí.

## Mapa de áreas

Cada carpeta es un área y un espacio de nombres (`Atalaia.<Carpeta>`). Las áreas no se llaman entre sí por
dentro: cada una define lo que necesita de otra (una interfaz, un delegado, un evento) y `App.Cableado.cs` lo conecta.

| Carpeta | Qué hay |
|---|---|
| `Program.cs`, `Arranque/` | `Main`, opciones (`--demo`, `--demo=8`, `--inicio`), instancia única y volver a abrirse tras un fallo o al cambiar de idioma (`Reapertura`) |
| `App.xaml(.cs)`, `App.Cableado.cs` | el orden del arranque y de la salida, y las fronteras entre áreas |
| `Tuberia/` | tubería con nombre por usuario y sesión de Windows: formato, servidor y cliente |
| `Comun/` | los nombres con los que vive en el equipo (`Identidad`: carpetas, tubería, `packId`, complemento; con `-p:Variante=prueba` cambian todos a la vez), registro (`Registro`), rutas de datos (`RutasApp`) y los procesos vigilados (`ProcesosDeWindows`: abrir un PID con su hora de inicio y esperar a que termine; el que no se deja abrir, como administrador, se busca en la lista del sistema, `ListaDeProcesos`) |
| `Diorama/` | `diorama.json` y `demo.json`: modelos, lectura, validación, escala P, claves de recurso, ids de la app |
| `Estado/` | estado de la app (cuentas, sesiones, uso), fuentes de estado, regla del icono y qué le falta a cada cuenta o al equipo (`PreparacionDeCuenta`, `EquipoSinCuentas`) |
| `Ajustes/` | los ajustes guardados (`ajustes.json`): modelo, almacén, el atajo y el modo de animaciones |
| `Apariencia/` | la única ventana que oye los ajustes de Windows (tema, contraste alto, animaciones, tamaño del texto, hora) y los recursos WPF de los `tokens`; la letra crece con el tamaño del texto hasta `RecursosDeTokens.LetraMaxima` (lo que cabe) |
| `Mascotas/` | quién hace la guardia: el taller (`Taller`) saca de un dibujo base y sus parches todas las poses, la mini de la cabecera y los iconos, con el gorro de la época, y arma el personaje a medida. Es `design/diorama/src/taller.js` portado: se comparan píxel a píxel |
| `Motor/` | hornear, componer y pintar el pixel art (salas, la mini de la mascota, glifos, iconos de la bandeja, el mirador de «Mascota») con el reloj único |
| `Bandeja/` | el icono de la bandeja: HICON, tooltip, ventana de mensajes (clics, atajo, sesión, energía, escala); los iconos de las otras apps (`IconosDeOtrasApps`: `IsPromoted` en `NotifyIconSettings`, con su respaldo en `bandeja.json`) |
| `Panel/Ventana/` | la ventana del panel: posición, foco, entrada, capas y Esc |
| `Panel/Vistas/` | lo que se ve: cabecera, tarjetas, Ajustes, primeros pasos, «Algo va mal» (`VistaAlgoVaMal`), la galería de mascotas y el creador (`VistaMascotas`), menús (también el del icono) y las cajas flotantes (`CajaFlotante`: permiso para leer el uso, cerrar del todo, cuenta nueva). Lo que le falta a una cuenta sale igual en todas partes: lo dice `PreparacionDeCuenta` (en `Estado/`) y lo hace `PasosDeCuenta`; sin cuentas, si algo no se abre o tras un cierre por un fallo, `AvisosDelPanel`. El teclado de una vista, `Navegacion` |
| `Aldea/` | el arte de la ventana grande, a 1 píxel por píxel de arte: el lienzo, los dibujos (casas, terreno, torre, tablón, épocas), el trazado con sus tres repartos y la escena (`EscenaDeAldea`: lo fijo y lo vivo). Es el boceto `design/ventana/a-aldea.js` portado: 87 escenas se comparan píxel a píxel con las suyas |
| `VentanaGrande/` | la ventana (`VentanaDeLaAldea`: barra propia, sitio, si se ve), la vista (`VistaDeAldea`: casas pulsables, letrero, teclado), el lienzo (`LienzoDeAldea`), el tablón y las fichas, y cómo se abre (`GestoDeApertura`, `App.VentanaGrande.cs`) |
| `Historial/` | el uso de 14 días (`uso.json`) y la bitácora de 30 (`bitacora.jsonl`): qué se apunta (`ReglasDeBitacora`), cuándo caduca y cómo se guarda |
| `Cuentas/` | perfiles descubiertos, qué apps hay instaladas (`AppsInstaladas`) y la fuente real de estado (y la de `--demo` con los ajustes aplicados); `menuBarEnabled` de cada perfil (`ConfigDePerfil`) y los perfiles nuevos (`CreadorDePerfiles`) |
| `Procesos/` | qué apps de cada cuenta están en marcha (sondeo de procesos y ventanas) |
| `Sesiones/` | el registro de sesiones de Claude Code (`~/.claude/sessions`): lector tolerante, vigilante y validación del proceso |
| `Conversaciones/` | las conversaciones de Antigravity: el formato que escribe el hook (compartido con `Atalaia.Hook`), el vigilante de su carpeta y el complemento que lo instala |
| `Cuota/` | el uso de cada cuenta: el Claude Code de la app con una carpeta por cuenta, `agy`, sus lectores y el vigilante con su cadencia; el permiso para leerlo (`CanalDeInicio`: el enlace y el código del navegador, que no se apuntan ni se enseñan) |
| `Instalacion/` | «Arrancar con Windows» (`ArranqueConWindows`), las versiones nuevas (`Actualizador`, `VersionesDeVelopack`) y lo que se deshace al desinstalar (`Desinstalacion`) |
| `Abrir/` | abrir la app de una cuenta (también oculta, con `--startup`) o Gemini, ir a una sesión (enlace `claude://`), traer la terminal de una sesión y cerrar del todo una app de Claude (`CerradorDeApps`: el fin de sesión de Windows a sus ventanas) |
| `Informe/` | «Algo va mal»: los datos del equipo sin nada personal (`Depurador`), la carpeta del informe con la guía para el agente de la persona, la espera de su `informe.md`, los borradores para enviarlo (`Envio`), el correo y el portapapeles (`SalidasDelInforme`), el último fallo (`Fallos`) y el cuadro de cuando la app no puede seguir abierta (`CuadroDeFallo`) |

Ningún tipo ni propiedad se llama como el espacio de nombres de un área (`Estado`, `Motor`, `Bandeja`, `Panel`,
`Ventana`, `Diorama`, `Cuentas`…): dentro del código taparía el espacio de nombres. Por eso el uso va en `Cuota/`
(`Cuenta.Uso` es una propiedad), el tema va en
`Apariencia/` (el enum `Tema` está en `Diorama`), las de Antigravity van en `Conversaciones/` (`AppDeCuenta.Antigravity` es
un valor), la ventana de una habitación es `VentanaDeHabitacion` y la fuente
de estado de la app es `App.FuenteDeEstado`, no `App.Estado`. Tampoco hay dos tipos con el mismo nombre en dos áreas.

## Arranque y salida

`Program.Main`: `VelopackApp.Build()…Run()` (los ganchos de instalar y desinstalar acaban ahí) → la carpeta de trabajo
pasa a ser la del usuario y se empiezan a oír los fallos (`Fallos`) → `Opciones.Leer(args)` → `InstanciaUnica.Reclamar()` → `Registro.Iniciar` → si ya hay otra, le pide el panel y sale →
`CargadorDiorama.CargarContrato()` (y `CargarDemo` con `--demo`) → `new App(...)`, `InitializeComponent()`, `Run()`.
`App.xaml` entra como `Page` (`EnableDefaultApplicationDefinition` = false): sus recursos se cargan igual.

`App.OnStartup` crea las áreas en este orden; cada paso usa lo de los anteriores y nadie lee un valor provisional.
Cada `Iniciar…` está en el `App.<Área>.cs` de su carpeta:

1. `IniciarAjustes` (`Cuentas/App.Cuentas.cs`): `App.AlmacenDeAjustes`. Con `--demo`, en memoria: lo general sale de
   lo guardado, las cuentas empiezan sin ajustes y no se escribe nada.
2. `IniciarApariencia` (`Panel/Ventana/App.Ventana.cs`): `App.AparienciaDelSistema` (`DetectorDeApariencia`) y
   `App.RecursosDelTema` en los recursos de la app.
3. `IniciarMotor` (`Motor/App.Motor.cs`): `App.MotorDelDiorama` con su `RelojUnico`, que ya lee el ajuste
   «Animaciones» y las animaciones de Windows.
4. `IniciarCuentas`: `App.FuenteDeEstado` (la real, `FuenteDeCuentas`, o con `--demo` `CuentasDeDemo` sobre
   `FuenteDemo`) y `App.AbridorDeApps`. Después `IniciarSesiones` (`Sesiones/App.Sesiones.cs`): `App.VigilanteDeSesiones`,
   solo con la fuente real; `IniciarConversaciones` (`Conversaciones/App.Conversaciones.cs`): `App.VigilanteDeConversaciones`
   y `App.Complemento`, también solo con la fuente real (y, si el complemento está instalado, se pone al día en otro
   hilo); e `IniciarUso` (`Cuota/App.Cuota.cs`): `App.VigilanteDeUso`, también solo con la fuente real. Con la fuente
   real, también `App.CerradorDeApps` y, con `--inicio`, la apertura de las cuentas «Abrir con Windows» tras el primer
   sondeo (`FuenteDeCuentas.PrimeraFoto`). Luego `IniciarIconosDeOtrasApps` (`Bandeja/App.Bandeja.cs`):
   `App.IconosDeOtrasApps`, salvo con `--demo` (no toca el registro). Por último `IniciarInstalacion`
   (`Instalacion/App.Instalacion.cs`), también sin `--demo`: `App.Actualizador` y, solo en la app instalada,
   `App.ArranqueDeWindows`.
5. `IniciarPanel`: `App.PanelFlotante` (oculto, con su HWND), `App.VistaPanel` dentro y `App.MenuDelIcono`.
6. `IniciarBandeja` (`Bandeja/App.Bandeja.cs`): `App.IconoBandeja`. Si no se puede crear, la app sale con 1: sin icono
   no hay forma de abrir el panel ni de salir.
7. `Cablear()` (`App.Cableado.cs`): las fronteras de abajo.

**Salida.** Salir del menú, `WM_CLOSE` a la ventana de la bandeja o a la del panel (`taskkill` sin `/F` o un instalador se lo mandan a la primera que se ha enseñado; por eso el panel no tiene la ventana dueña oculta de WPF, y Alt+F4 en él solo lo oculta) y el cierre de
sesión de Windows acaban en `Shutdown` y de ahí en `OnExit` → `Desmontar()`, una sola vez y cada paso aunque falle el
anterior: quitar el icono → cerrar el panel y el menú → parar las sesiones → parar las conversaciones → parar el uso (cancela los inicios de sesión que esperan al navegador) → parar cuentas y procesos → escribir los ajustes pendientes →
soltar el motor y su reloj → soltar la apariencia. Una excepción que tumbe el proceso quita el icono igual
(`IconoDeLaBandeja.QuitarYa`).

**Un fallo que nadie esperaba** se apunta al momento en `ultimo-fallo.txt`, y la app se cierra y se vuelve a abrir: no se
sabe qué ha quedado a medias, y todo lo que enseña sale del disco y de Windows en uno o dos segundos. En el hilo de la
interfaz (`App.AlFallarLaInterfaz`) sale en orden, con 10 s de margen; en otro (`Program.AlCaerse`), Windows acaba con el
proceso. La nueva se lanza ya, con `--tras-fallo=<PID>`, y espera a que la vieja termine; el panel y la aldea lo dicen
(`AvisoDeCierre`) hasta que la persona lo cuenta o lo descarta. Al tercer cierre en dos minutos, si falla antes de saber si
es la primera, sin contrato o sin icono, no se vuelve a abrir: se lanza con `--aviso-de-fallo=<PID>`, que en `Main` solo
enseña un cuadro de Windows (`CuadroDeFallo`) que ofrece enviar el informe, sin nada de la app. Una tarea que falla sin que
nadie la espere solo va al registro. Para probarlo, con la variante de prueba: `--fallo=ahora` (falla una vez y se vuelve a
abrir) y `--fallo=siempre` (hasta que sale el cuadro).

**El idioma** se elige al arrancar. Al cambiarlo en Ajustes (`AccionesDelPanel.CambiarIdioma`), si cambian los textos, la app
se guarda, se lanza con `--tras-idioma=<PID>` (sin el `--idioma=` que tuviera) y sale; la nueva enseña Ajustes en esa fila en
cuanto tiene las cuentas (`PrimeraFoto`).

También sale en orden con el mensaje `salir` de la tubería (el desinstalador) y para aplicar una versión nueva.

Salidas del proceso: 0 bien; 1 si no se han podido pasar los datos anteriores (mensaje en pantalla; siguen enteros), si el contrato no vale (mensaje en pantalla, stderr y registro), si no se pudo crear el
icono o si la segunda instancia no pudo avisar. Argumentos: `--demo` y `--inicio` (arranque con Windows: abre las
cuentas marcadas que estén cerradas, las de Claude ocultas); los desconocidos se ignoran (quedan en
`Opciones.Ignorados` y en el registro).

## Dónde se cablea cada frontera

Todo en `App.Cableado.cs`, en el hilo de la interfaz.

| Frontera | Cómo |
|---|---|
| Ajustes → motor | `OpcionDeAjustes` (`IOpcionDeAnimaciones`): el reloj único sigue `General.Animaciones`. |
| Apariencia → motor | `WindowsDeApariencia` (`IAjustesDeWindows`): animaciones de Windows y cambios de hora; `MotorDelDiorama.Tema` sigue a `Actual.Tema`. |
| Motor → vistas y ventana | `VistaPanel` recibe el motor como `IArteDelPanel`; `ContextoDeVista.Tema` y `ConMovimiento` siguen a la apariencia y a `Reloj.ConMovimiento` (`MovimientoCambiado`); `VentanaDelPanel(hayMovimiento: () => Reloj.ConMovimiento)`. Nadie más junta el ajuste con Windows. |
| Motor → bandeja | `IconoDeLaBandeja(estado, Motor.Iconos, Motor.Reloj, barra)`: los HICON salen de `AnimacionDeIcono` y el ritmo, de un `IconoVivo` en el reloj único. |
| Apariencia → bandeja | `BarraDeApariencia` (`IColorDeBarra`). |
| Ajustes → bandeja | `Terminado` y `PonerAtajos` (el de siempre y el propio de la ventana grande) al arrancar y al cambiar; su `EstadoDelAtajo` va a `EntornoDeAjustes.AtajoOcupado` y `AtajoDeVentanaOcupado`. Mientras Ajustes graba un atajo (`VistaPanel.GrabandoAtajo`), la bandeja suelta los dos. |
| Bandeja → panel y ventana grande | `PanelPedido` pasa por `AlPedirDesdeLaBandeja` (`VentanaGrande/App.VentanaGrande.cs`): el primero abre o cierra el panel (ratón → `AlternarDesdeElIcono()`; teclado o atajo → `Alternar()`) y el segundo en menos de 0,5 s abre la ventana (en el icono, siempre; con el atajo, según `General.QueAbre`). `VentanaPedida` (su atajo propio) la trae al frente o la cierra. `MenuPedido` → `MenuDelIcono.Abrir` con `EntradasDeMenu.DelIcono`; `CierrePedido` → `Salir`. El rectángulo del panel sale de `RectanguloDelIcono()`. |
| Panel → bandeja | `Mostrado` → `icono.PanelAbiertoEn` (la regla de «terminado»); lo mismo al ponerse delante la ventana grande. |
| Ventana grande → vigilantes | `ALaVistaCambiado`: a la vista cuenta como el panel abierto (`PonerRitmo`); al dejarla, `Vistas(ahora)` (`DarPorVistas`). |
| Bandeja → ventana grande | `PausaCambiada` → `VentanaDeLaAldea.Parada`: con la sesión bloqueada o la pantalla apagada, nada se mueve. |
| Ventana grande → ajustes | `SitioCambiado` → `AjustesApp.Ventana`; la casa de cada cuenta → `AjustesDeCuenta.Casa`. |
| Estado → historial | `FuenteDeEstado.Cambio` → `AlmacenDeHistorial.Mirar`, también con la ventana cerrada, y cada 10 min aunque nada cambie. |
| Panel → cuentas | `Mostrado`/`Ocultado` → `FuenteDeCuentas.PanelVisible` (sondeo cada 2 s o cada 10 s). |
| Abrir → panel | `AbridorDeApps.Abierta` → `PanelFlotante.Ocultar()`, salvo lo abierto en segundo plano (no tiene ventana). |
| Vistas → cuentas | `AccionesDelPanel.AbrirEnSegundoPlano` (`AbrirEnSegundoPlanoAsync`, Claude con `--startup`); `CerrarDelTodo` (solo Claude; el panel pide antes confirmación si hay sesiones trabajando o esperándote): `FuenteDeCuentas.ProcesoPrincipal` → `CerradorDeApps.CerrarAsync`; `AnadirCuenta(nombre)`: `CreadorDePerfiles.Crear`, el nombre en los ajustes, `AbrirPerfilNuevoAsync` y `BuscarYa` (`CuentaAnadida` dice si Claude no se ha abierto y cómo abrirlo otra vez); `CambiarSegundoPlano(id, v)`: queda pendiente en los ajustes (`AjustesDeCuenta.SegundoPlano`) y `FuenteDeCuentas` lo escribe en el perfil en cuanto su instancia está cerrada (la app reescribe su config mientras corre). Con `--demo`, sin delegados. |
| Ajustes → bandeja de Windows | `General.OcultarIconos` → `IconosDeOtrasApps.Ocultar` (en otro hilo) al arrancar y al cambiar; encendido, vigila `NotifyIconSettings` para las entradas nuevas. Los primeros pasos usan `WidgetALaVista`/`PonerWidgetALaVista` y `AbrirAjustesDeLaBarra` (`ms-settings:taskbar`). `EntornoDeAjustes.IconosDisponibles` dice si se ofrece. |
| Sesiones → cuentas | `VigilanteDeSesiones.Cambio` → `FuenteDeCuentas.PonerSesiones` (en un hilo del grupo): `EstadoDeCuentas.Repartir` las pone en su cuenta (por la ruta del `claude.exe`; el CLI suelto, por la cuenta de `~/.claude.json`, o en la fila «Terminal»). |
| Panel → sesiones | `Mostrado`/`Ocultado` → `VigilanteDeSesiones.PanelVisible` (respaldo cada 5 s o cada 30 s); al ocultarse, `Vistas(ahora)`: lo terminado pasa a libre. |
| Conversaciones → cuentas | `VigilanteDeConversaciones.Cambio` → `FuenteDeCuentas.PonerConversaciones` (en un hilo del grupo): `EstadoDeCuentas.Repartir` las pone en la cuenta de Google, detrás de las de Claude; las de `agy` corren en una terminal. `Complemento.Cambio` → `FuenteDeCuentas.PonerComplemento`: `Cuenta.Complemento` y `FichaDeCuenta.Complemento` de las de Antigravity. |
| Panel → conversaciones | Como las sesiones (`PanelVisible` y `Vistas`); `Mostrado` también hace `Complemento.Mirar()` en otro hilo, por si se ha quitado a mano. |
| Vistas → complemento | `AccionesDelPanel.CambiarComplemento(instalar)` (la fila «Sesiones» de Ajustes): instala o quita en otro hilo y devuelve el texto del fallo; al quitarlo, `VigilanteDeConversaciones.Olvidar()`. El «Instalar…» de la tarjeta de Google solo abre Ajustes en esa cuenta (`VistaPanel.AbrirAjustes(id)`). |
| Vistas → sesiones | `AccionesDelPanel.AbrirSesion`: con `IdDeApp`, `AbridorDeApps.AbrirSesionAsync` (`continue` o `needs-input`, con el `--user-data-dir` de la instancia); de terminal (también las de `agy`), `TraerTerminalAsync(pid)`; sin ninguno de los dos (las de la app de Antigravity, que no tiene enlace a una conversación), abre la app. La fila «Terminal» (`Cuenta.Terminal`) no tiene sala, uso ni «⋯». |
| Uso → cuentas | `VigilanteDeUso.Cambio` → `FuenteDeCuentas.PonerUso(FotoDeUso)` (en un hilo del grupo): `EstadoDeCuentas.Construir` pone barras, límite, plan, nota, aviso y `SesionDeUso` en su cuenta. |
| Cuentas → uso | `FuenteDeCuentas.CuentasCambiadas` → `VigilanteDeUso.PonerCuentas` (id, app y `accountUuid` del perfil): las nuevas se leen ya. |
| Panel → uso | `Mostrado` → `VigilanteDeUso.PanelAbierto()`: relee lo que tiene más de 60 s, salvo lo que espera tras un fallo. |
| Vistas → uso | `AccionesDelPanel.IniciarSesionDeUso(id)` (la caja del permiso, desde la tarjeta, su «⋯», Ajustes, los primeros pasos y la aldea), `CancelarInicio`, `CopiarEnlaceDelInicio`, `EnviarCodigoDelInicio`, `CorreoDeLaCuenta`, `Releer` y `CerrarSesionDeUso` («Retirar»). Hay un inicio por cuenta: pedirlo otra vez se une al que está en marcha; si la caja o el panel se cierran, sigue, y la tarjeta (`Cuenta.Inicio`) dice que espera o cómo acabó. El enlace va al portapapeles sin historial. |
| Cuentas → Ajustes | `EntornoDeAjustes.Cuentas` = `Fichas` (todas, también las ocultas), al día con `FichasCambiadas`. |
| Vistas → app | `AccionesDelPanel`: abrir cuenta y Gemini (`AbridorDeApps`), `Descargar` y `VolverABuscar`, abrir el panel, Ajustes y Salir. Lo que no se abre vuelve como `FalloDeApertura` a `VistaPanel.Avisar` o, si es la que se ve, a la aldea. Lo que no tiene delegado no se ofrece. |
| Otra instancia → panel | `MostrarPanelPedido` → `PanelFlotante.Mostrar()`; `SalirPedido` (el desinstalador) → `Salir`. |
| Ajustes → arranque con Windows | `General.ArrancarConWindows` → `AplicarArranque` al arrancar y al cambiar. `Mostrado` → `MirarLoDeWindows`: el interruptor de Windows puede cambiar con la app abierta. |
| Versiones → vistas | `Actualizador.Cambio` → `EntornoDeAjustes.Actualizacion` (la fila de la versión); `AccionesDelPanel.VersionNueva` y `Actualizar`: «Actualizar a la X» en los menús, solo si hay una. |

## Sesiones: el registro de Claude Code

- `VigilanteDeSesiones`: `FileSystemWatcher` sobre `*.json` de `~/.claude/sessions`; solo abre `^\d+\.json$` (los
  `.key` son secretos y no se abren nunca). Agrupa avisos 30 ms, relee a 200 ms lo que está a medias (10 veces) y lista
  la carpeta cada 5 s (panel a la vista) o 30 s. Cada aviso relee el archivo: `busy` e `idle` miden lo mismo.
- Un registro vale si su proceso vive y su hora de inicio es `procStart` (o `procStartFt`). El proceso se abre con
  `SYNCHRONIZE` y se espera a que termine (`IProcesosDeSesion`): un huérfano cae al momento. Si no valía, solo se
  vuelve a probar cuando su archivo cambia.
- Estados (`EstadoDeRegistro`): `busy`/`shell` → trabajando; `waiting` → te espera (permiso si `waitingFor` habla de
  «permission», si no pregunta); `idle` → libre; sin `status` conocido, el `tempo` y `SinEstado` (la tarjeta lo avisa).
  De trabajando a libre es «terminado» hasta que se cierra el panel después. Fuera los `daemon*` y los `spare`.
- `LectorDeRegistro` acepta números como texto o número, campos nuevos de cualquier tipo y guarda `version` (al
  registro, una vez por versión). Lo que no conoce lo salta sin convertirlo.

## Conversaciones: Antigravity

- **El hook** (`src/Atalaia.Hook`, consola .NET sin ventana): Antigravity lo lanza con `cmd /c` en `SessionStart`,
  `PreInvocation` y `Stop`, desde la carpeta del plugin. Lee la entrada (solo `conversationId`, `rootConversationId`,
  `fullyIdle`, `terminationReason`, la carpeta y el `transcriptPath`), busca el padre de su `cmd` (el language server
  de la app o el `agy`: PID y hora de inicio, saltando los `cmd.exe` y comprobando que cada padre arrancó antes), y
  escribe `%LOCALAPPDATA%\Atalaia\antigravity\<conversationId>.json` al lado y renombrado. Contesta `{}` y sale con 0
  pase lo que pase. Tarda unos 50 ms (más 10 del `cmd`); NativeAOT no es posible sin el enlazador de MSVC.
- **El formato** (`ArchivoDeConversacion.cs`, enlazado en los dos proyectos): `v`, `id`, `raiz`, `evento`, `estado`
  (`trabajando`/`libre`), `desde`, `hora` (ms), `origen` (`app`/`agy`), `carpeta` (solo el nombre), `pid`, `inicio`
  (FILETIME), `proceso`, `motivo` y `fullyIdle` (estos dos, del último `Stop` y solo para diagnóstico). La regla de
  cada evento (`FormatoDeConversacion.Siguiente`) también es suya:
  `PreInvocation` → trabajando; `Stop` → libre (aunque `fullyIdle` sea `false`, como acaba casi siempre `agy`: el
  subagente que siga tiene su archivo y mantiene trabajando a su grupo); el «desde» se conserva mientras no cambie el
  estado ni el proceso.
- **El vigilante** (`VigilanteDeConversaciones`): como el de sesiones (avisos juntados 30 ms, respaldo cada 5 s o 30 s),
  sin filtro en el `FileSystemWatcher` (cuenta el renombrado del `.tmp`). El proceso de cada archivo se abre y se espera:
  al terminar, sus conversaciones caen y sus archivos se borran. Se agrupan por `raiz` (clave `ag-<raiz>`): el grupo
  trabaja si trabaja alguna. Una libre de la app sin eventos en 1 h deja de enseñarse hasta el siguiente. «Terminado»
  con la misma regla que las sesiones (`ReglasDeEstado.Seguir`). El registro apunta cada cambio con los ms desde que se
  escribió.
- **El complemento** (`ComplementoDeAntigravity`): la carpeta `~/.gemini/config/plugins/atalaia/` con
  `plugin.json`, `hooks.json` (sin `$schema`; `command` = `.\Atalaia.Hook.exe <evento>`, `timeout` 5) y los cuatro
  archivos del hook, que la compilación deja en la carpeta `hook\` junto al exe de la app. Solo se instala y se quita
  desde Ajustes (fila «Sesiones» de la cuenta de Google), con la nota de qué instala; al arrancar, si está, se reescribe
  lo que difiera de esta versión. Quitarlo borra la carpeta y las `plugin_data` vacías. Tras escribirlo se ejecuta el hook
  una vez: si no arranca (antivirus, AppLocker), se quita y se dice; y sin su exe, `hooks.json` se borra.

## La ventana grande: la aldea

- **Se crea al abrirla y se destruye al cerrarla.** Lo fijo (ladera, casas, tablón) se pinta en otro hilo una vez por
  tamaño, hora, tema, época o cambio de estado (`Encargo`); lo vivo, a 10 fotogramas por segundo en el de la interfaz. Va a
  1 × y se amplía, sin suavizar, un número entero de píxeles (`PixelDeAldea`).
- **En losetas, y solo se vuelcan las que cambian** (`LienzoDeAldea`): WPF recompone entero cada dibujo en el que cambie un
  punto, y sin tarjeta gráfica (por Escritorio remoto) eso es casi todo el gasto. Con los bordes sin suavizar, o al
  desplazar el campo se verían las juntas.
- **Cuándo se para:** minimizada, tapada entera por otra (se mira cada segundo si no está delante), en otro escritorio, con
  la sesión bloqueada o la pantalla apagada. Aun así se pinta una vez al abrirse o al cambiar de tamaño, para Alt+Tab.
- **La letra** (carteles, fichas, tablón) no es dibujo: son las primitivas del panel encima de la madera pintada.
- **El doble toque** se mide con la hora en que se pulsó (`GetMessageTime`), no con la de atenderlo: la primera vez, abrir
  el panel puede tardar más de medio segundo.
- **La bitácora guarda datos, no frases** (`Apunte`): el texto lo escribe `Frases`. Nunca lleva nada de una conversación,
  solo el título de la sesión.
- **Compararla con el boceto:** `ALDEA_CAPTURAS=<carpeta>` y `ALDEA_CUALES="1920x1032-4-light-dia-verano-normal-"` con la
  prueba `CapturasTests` guardan la captura y, si hay una `boc-….png` del boceto, la diferencia. Si cambia un dibujo, se
  cambia en los dos sitios y se rehace `design/ventana/oro/oro.json`.

## Cuota: el uso de cada cuenta

- **Claude** (`ClaudeCodeDeLaApp`): el `claude.exe` verificado más nuevo de los perfiles de la app o de una instalación
  suelta (npm, winget, scoop, PATH; `Programas.ClaudeCode`),
  con `CLAUDE_CONFIG_DIR` = `%LOCALAPPDATA%\Atalaia\claude\<id>` y el entorno limpio de `CLAUDE*`, `ANTHROPIC*` y
  `AGY_*`. El widget tiene su propio inicio de sesión por cuenta (`auth login --claudeai`, que abre el navegador) y no
  toca los de la app. Lee con `-p --input-format stream-json` y la petición `get_usage` (`LectorDeClaude`): sin
  turno ni coste. El CLI guarda el uso 60 s y, sin red, devuelve lo guardado en silencio: lo fresco se mira por
  `cachedUsageUtilization.fetchedAtMs` de su `.claude.json` (`ConfigDeClaudeCode`), que también da la cuenta
  (`accountUuid`) para avisar de «otra cuenta». Sin `.credentials.json` no se lanza nada.
- **Google** (`AgyDeLaApp`): `agy usage --json` (`LectorDeAgy`), sin turno, con la sesión del propio `agy`.
- **Cadencia** (`VigilanteDeUso`): cada 10 min, o a los 5 s de un reinicio o del fin del límite si llega antes; al abrir
  el panel, lo que tiene más de 60 s. Tras un fallo, 1, 2, 4, 8 y 10 min; con dato, el dato y «Actualizado hace…», y
  sin él, «Uso no disponible». Las lecturas van de una en una. El registro apunta el primer fallo y cada causa nueva.
- Sin el programa (`SinPrograma`) o con un plan que no da límites (`PlanSinUso`) no es un fallo: se vuelve a mirar cada
  10 min, sin reintentos seguidos.
- **Proxy:** al limpiar el entorno se conservan las variables de certificados y de proxy; si no hay `HTTPS_PROXY` y Windows
  tiene un proxy fijo, se les pasa ese (`ProxyDeWindows`). Un script de proxy (PAC) no se resuelve.
- Los procesos (`EjecutorDeProcesos`) no tienen ventana, tienen un tiempo límite (30 s, 45 s para `agy`, 10 min para el
  inicio de sesión) y al cancelar se mata su árbol, salvo en el inicio de sesión: ahí el navegador puede ser su hijo.

## Instancia única y tubería

- Mutex `Local\Atalaia.<SID>` (solo existencia) y tubería `Atalaia.<SID>.<sesión de Windows>` (`NombreTuberia`).
  La segunda instancia manda `mostrar-panel` y cede el primer plano a la primera (`AllowSetForegroundWindow`).
- **Formato v1** (`FormatoMensaje`): `«AM»`, versión 1, largo del tipo, tipo en ASCII (`[a-z0-9]` con guiones sueltos),
  datos opacos; 64 KiB como mucho. El servidor contesta con un byte (`Aceptado` = 1, `Rechazado` = 0) y cierra cuando
  el cliente cierra. **El cliente espera esa respuesta** (`ClienteTuberia.Enviar` lo hace): si cerrase nada más
  escribir, antes de que el servidor llegue a `ConnectNamedPipe`, el mensaje se perdería.
- `ServidorTuberia`: un mensaje por conexión, 4 instancias, `CurrentUserOnly` y `FirstPipeInstance`. Los mensajes
  válidos llegan por `MensajeRecibido` en un hilo del grupo (quien toque la interfaz, que use el `Dispatcher`); lo
  malformado, lo grande y lo lento (2 s) se ignora y se cuenta. Nunca bloquea la interfaz.
- Un tipo nuevo: su constante en `TiposDeMensaje` y una suscripción a `App.Actual.Tuberia.MensajeRecibido` que filtre
  por `Tipo`. `FormatoMensaje.cs`, `NombreTuberia.cs` y `ClienteTuberia.cs` no dependen del resto de la app. El hook de
  Antigravity no usa la tubería: deja archivos, que valen también con la app cerrada.

## Instalación: carpetas, versiones y desinstalar

**Dos carpetas.** El programa vive en `%LOCALAPPDATA%\Atalaia.App` (el `packId` de Velopack, que borra esa carpeta entera al
desinstalar) y los datos, en `%LOCALAPPDATA%\Atalaia`. No pueden llamarse igual.

**Versiones.** `Actualizador` mira al minuto de arrancar y cada 12 h (a la hora si falla) en la última Release del
repositorio público, sin cuenta: `SimpleWebSource` sobre `releases/latest/download` (la API de GitHub limita a 60
peticiones por hora y por IP sin sesión), con las credenciales de Windows si el proxy las pide. No descarga nada hasta
«Actualizar»; entonces descarga, `WaitExitThenApplyUpdates` deja a `Update.exe` esperando y la app sale en orden. Una
compilación sin instalar no busca (`NoAplica`).

**Arrancar con Windows.** `HKCU\…\Run` con `--inicio`. El interruptor de Windows (`StartupApproved\Run`, primer byte
impar = apagado) manda: Ajustes lo dice y no lo cambia. Si una directiva no lo permite, el ajuste vuelve a apagado y
Ajustes dice por qué (`EntornoDeAjustes.ArranqueBloqueado`).

**Desinstalar** (`Desinstalacion.Hacer`, menos de 30 s y sin interfaz): cerrar la app, devolver los iconos de la bandeja,
quitar el arranque, quitar el complemento y borrar los datos, sesiones de uso incluidas. Lo que
falle queda en `%TEMP%\Atalaia - desinstalar.log`.

## Informe: «Algo va mal»

Nada se envía solo: la app prepara, la persona mira y envía.

1. `PreparadorDeInformes.PrepararAsync(loQueHaPasado)` hace `Descargas\Atalaia\informe AAAA-MM-DD HH.MM` (o
   `%USERPROFILE%\Atalaia\…`; nunca bajo `AppData`, que Windows desvía a las apps empaquetadas, como Claude) con
   `informe-basico.md`, `equipo.json`, `registro.txt`, `ultimo-fallo.txt`, la guía (`CLAUDE.md`) y `problemas-conocidos.md`.
   Los de hace más de 30 días se borran, solo si llevan la marca de Atalaia dentro.
2. «Que lo mire Claude»: `EnlaceDeClaude` (`claude://code/new?q=…&folder=…`) con `AbridorDeApps.AbrirEnlaceDeCodeAsync` en la
   cuenta elegida, y `EsperarAsync` hasta que `informe.md` esté completo. El panel se oculta y la vista sigue: al acabar, sale
   con el informe. Si Claude lo cambia después, se enseña otra vez antes de enviarlo.
3. `EmpaquetarAsync` (el ZIP: solo los archivos de su lista), `ParaEnviar` y `Envio.Preparar(contenido, via)`: el borrador
   para `mailto:`, Gmail, Outlook o GitHub, recortado a lo que cabe en un enlace. `SalidasDelInforme.EnviarAsync` lo junta:
   deja el ZIP en el portapapeles como archivo y abre el enlace, solo si es uno de `Envio` (`EsSuyo`). A GitHub no va el ZIP.

La pantalla es `VistaAlgoVaMal`, y lo que pide, `AccionesDelPanel.Informe` (`Informe/App.Informe.cs`). Se abre con
`AccionesDelPanel.AlgoVaMal(texto)`: Ajustes, el menú del icono y los avisos.

**El depurador.** Todo lo que sale pasa por él, también lo que escribe el agente. Quita lo que el equipo sabe de su dueño
(`DatosPersonales`: usuario, equipo, carpetas, cuentas, títulos de sesiones), escrito de cualquier manera, y lo que tiene
forma de dato (rutas, correos, claves, direcciones). Un texto que no se puede depurar no sale. Un aviso nuevo en el registro
que lleve algo personal no necesita nada si está en la foto (`FotoParaElInforme`) o tiene una de esas formas; si no, hay que
añadirlo.

**Los textos.** Lo que lee la persona va en `Idioma/`; la guía y los problemas conocidos, en `Informe/Guia/*.md` (es y en),
con los nombres de los botones como salen en pantalla. Los nombres de los archivos y las marcas (`<cuenta 1>`) son iguales
en los dos idiomas.

## Diorama: el contrato

- `CargadorDiorama.CargarContrato()` → `Contrato`, ya validado; `CargarDemo(contrato)` → `DatosDemo`. Si algo no
  vale, `ContratoNoValidoException` con `Archivo` y la lista de `Errores` (en el mensaje, hasta 25).
- Los dos JSON van incrustados y enlazados desde `design/diorama/` (una sola fuente; ver `Atalaia.csproj`).
- Se comprueba la forma (`FormaDelContrato`, el port de `formato.js`) y lo de ESQUEMA §14 que protege a la app
  (`ValidadorContrato`): referencias que existen, índices en rango, nada fuera de su lienzo, conjuntos completos, la
  tabla P y los ids que la app pide por nombre. El contraste y el resto de comprobaciones de diseño son de `gen.js`.
- **Nombres.** Las claves del contrato están en inglés y los modelos, en español; cada propiedad lleva su
  `[JsonPropertyName]`, que es la referencia. Las secciones: `palettes` → `Paletas`, `sprites` → `Sprites`,
  `poses` → `Poses` (`seq` → `Secuencia`, `still` → `Quieto`, `once` → `UnaVez`, `then` → `Despues`,
  `box` → `Caja`, `origin` → `Origen`, `frames` → `Fotogramas`), `occupants` → `Ocupantes`, `rooms` → `Habitaciones`,
  `composition` → `Composicion`, `sky` → `HorarioCielo`, `tray` → `Bandeja` (tipo `IconosDeBandeja`),
  `glyphs` → `Glifos`, `tokens` → `Tokens` (`colors` → `Colores`, `fonts` → `Fuentes`, `sizes` → `Medidas`,
  `pixels` → `Pixeles`, `motion` → `Movimientos`, `contrast` → `Contraste`).
- **Enums.** Cada uno con su tabla explícita de nombres JSON (`Diorama/Json/Convertidores.cs`, `Tablas`) y
  `ComoJson()`: `Plano` (`back`/`front`), `Tema` (`light`/`dark`), `Barra` (`claro`/`oscuro`), `Cielo`,
  `EstadoSala`, `EstadoOcupante`, `Luz`, `EstadoIcono`, `TipoContraste` y los de `Estado/`.
- **Colores.** `Rgb` (`Bgra32`, `ComoColor()`), `ColorPar` (un color o el par `[claro, oscuro]`; `De(Tema)`,
  `De(Barra)`) y `Paleta` (`TryGetColor(char)`, `Caracteres`).
- **Escala.** `EscalaPixel.P(escala)` = round(2 × escala), con los medios hacia arriba (100 % → 2, 125 % → 3,
  150 % → 3, 175 % → 4); `MediaP`, `Fisicos(dip, escala)`, `Redondear`, `UnidadesPEnDip`, `ArteEnDip`.
  `MedidasRedondeadas.Calcular(tokens, escala)` da, por ventana, cada medida redondeada a píxeles físicos por separado
  (ESQUEMA §13): `Medida(id)` en DIP y `Pixel(id)` (unidades P en DIP).
- **Claves de recurso** (`NombresDeRecurso`): `Color.X`, `Brush.X`, `Fuente.X.Familia|Tamano|AltoLinea|Peso|Cifras`,
  `Medida.X`, `Pixel.X`, `Movimiento.X`, con X el id en Pascal (`texto-suave` → `TextoSuave`).
- **Ids que la app pide por nombre** (`IdsDeLaApp`): poses, glifos y tokens; se validan al arrancar. Es compartido:
  quien use un id nuevo lo añade ahí (una prueba avisa si el diseño trae un token que nadie ha mirado).

## Estado: lo que se enseña

El estado de la app, inmutable y con la forma de `demo.json` (cabecera de `pagina/20-panel.js`), con los instantes
como `DateTimeOffset`: el panel escribe «1 h 40 min», «lun 10:00» o «hoy a las 14:21» a la hora a la que los enseña.

- `Instantanea(Cuentas)`: `Vacia`, `Buscar(id)`; `Apps` (`AppsDelEquipo`: qué Claude hay instalado y si están
  Antigravity y Gemini; null si aún no se ha mirado y en la demostración).
- `Cuenta`: `Id`, `Nombre`, `Plan`, `App` (`AppDeCuenta`), `Sala` (id de habitación, entre las de
  `App.Ocupante()`), `Abrir`, `EstadoApp`, `Limite` (hasta cuándo; null si no), `Sesiones`, `Uso`, `NotaUso`,
  `Error`, `Gemini`, `Complemento` (Antigravity), `SinEstrenar` (Claude instalado, pero nunca abierto); `EnLimite`, `Tiene(estado)`, `Cuantas(estado)`.
- `Sesion`: `Id` (estable: el motor le asocia su `desde` por id), `Titulo`, `Estado` (`EstadoSesion`), `Desde`
  (desde cuándo está en ese estado), `Pide` (`Peticion`, solo en espera).
- `VentanaDeUso`: `Etiqueta`, `Porcentaje` (0-100 o null), `Reinicio`, `SinEmpezar`.
- `ErrorDeUso(Tipo, Texto, Motivo)`, con `TipoErrorUso`: `NoDisponible` (`uso`), `Desactualizado` (`viejo`),
  `SinSesion` (`login`), `SinPrograma` (`programa`), `PlanSinUso` (`plan`).
- Enums: `AppDeCuenta` (`claude`, `antigravity`), `EstadoApp` (`abierta`, `segundo` → `SegundoPlano`, `cerrada`),
  `EstadoSesion` (`trabajando`, `espera`, `libre`, `terminado`; `ComoOcupante()`), `Peticion` (`permiso`, `pregunta`), `EstadoDelComplemento` (`NoAplica`, `SinInstalar`, `Instalado`).
- **Fuentes.** `IFuenteDeEstado`: `Instantanea` y el evento `Cambio`, que llega siempre en el hilo de la interfaz.
  `FuenteDeEstado` es la base: `Publicar(instantanea)` vale desde cualquier hilo (pasa por el
  `SynchronizationContext` que recibe, el del `Dispatcher`) y `Cerrar()` para parar lo que tenga en marcha.
  `FuenteFija` cambia con `Cambiar(instantanea)` (para pruebas y antes de que haya fuente real). `FuenteDemo` saca el
  estado de un escenario de `demo.json` con los instantes contados desde ahora (`Escenarios`, `Escenario`,
  `CambiarEscenario(id)`; acepta un `TimeProvider`).
- **Icono.** `ReglasDeEstado.EstadoDelIcono(cuentas | instantanea, terminado = true, panelAbiertoEn = null)`: el port
  de `Panel.estadoIcono` (ESQUEMA §11), espera > limite > trabajando > terminado > reposo. `terminado` es la opción
  `general.terminado`, y `panelAbiertoEn` deja fuera lo que terminó antes de la última vez que se abrió el panel.
- Ojo: los records con `ImmutableArray` comparan las listas por referencia. En las pruebas, `.AsEnumerable()`.

## Convenciones

- Dominio y comentarios en español; los comentarios, breves y con el porqué. En inglés solo lo de .NET, Win32 y las
  claves del contrato.
- **JSON**, solo con contextos generados (`JsonSerializerContext`): la reflexión está apagada en la app
  (`JsonSerializerIsReflectionEnabledByDefault`). Quien lea o escriba otro JSON (ajustes, credenciales) hace su
  contexto en su carpeta, con opciones estrictas como `Diorama/Json/ContextoJson.cs`.
- **Win32**, con CsWin32: cada área pone su `NativeMethods.txt` en su carpeta, una función, constante o estructura
  por línea (se admiten comentarios con `//`). El generador los une todos: `using Windows.Win32;` y `PInvoke.X`. Que
  dos áreas pidan lo mismo no es problema. Se genera para x64 (`CsWin32PlatformTarget` en el csproj; el ensamblado
  sigue siendo AnyCPU): así salen también las firmas con estructuras que cambian por arquitectura, como
  `Shell_NotifyIcon`. La app solo corre en 64 bits (x64, y ARM64 con la misma alineación).
- **Registro**: `Registro.Info|Aviso|Error(area, texto[, excepción])` escribe en
  `%LOCALAPPDATA%\Atalaia\registro.log` (se rota al pasar de 1 MiB, también con la app en marcha; un fallo de disco no lo acaba, y `Registro.Volcar()` escribe en el acto lo pendiente, para cuando la app se cae; al salir apunta los disparos del reloj único). Nunca tokens, secretos ni
  contenido de mensajes. Los datos del usuario van en `RutasApp.CarpetaDatos`, fuera de la carpeta de la app
  (Velopack la sustituye entera al actualizar).
- Los `using` implícitos de WPF no traen `System.IO`: hay que ponerlo.
- Sin avisos: `TreatWarningsAsErrors` está puesto, y `dotnet build` y `dotnet test` se quedan limpios.
- Pruebas en `tests/Atalaia.Tests/<Carpeta>/` (con `InternalsVisibleTo`). Mutex y tuberías con nombres propios
  de cada prueba, nunca los de la app. Lo común está en `Comun/HilosDePrueba.cs`: `HiloSta` (un hilo STA con su
  Dispatcher) y `RenderFueraDePantalla.Funciona` (con la sesión bloqueada, `RenderTargetBitmap` no pinta). El motor de
  prueba (`Motor/Ayudas.cs`, `MotorDePrueba`) trae el reloj único con hora y temporizador a mano.

## Cómo se ejecuta y se prueba

```
dotnet build Atalaia.slnx
dotnet test Atalaia.slnx
dotnet run --project src/Atalaia             # la app: icono en la bandeja y las cuentas de este equipo
dotnet run --project src/Atalaia -- --demo   # con los datos de demo.json y los ajustes en memoria
dotnet run --project src/Atalaia -- --demo=8 # lo mismo con otras cuatro cuentas (de 1 a 8), para la ventana grande
```

`Atalaia.Hook` se compila con la app (referencia sin ensamblado) y sus archivos se copian a `hook\` en la salida y
en lo publicado.

**Lanzadas desde la app de Claude** (que es MSIX), las compilaciones ven una copia privada de lo que se cree nuevo en
`%LOCALAPPDATA%`, `%APPDATA%` y `HKCU\Software`: instalar o arrancar con Windows se prueba desde el Explorador o una
terminal normal.

El instalador, en PowerShell (Velopack como herramienta local, `.config/dotnet-tools.json`):

```
herramientas\empaquetar.ps1                    # artefactos\versiones\Atalaia.App: instalador, paquetes y releases.win.json
herramientas\empaquetar.ps1 -Variante prueba   # «Atalaia Prueba», con otra identidad entera, para probar el ciclo
herramientas\publicar.ps1 -Notas "…"           # la Release en GitHub: las copias instaladas la ofrecerán
node herramientas\icono.js                     # vuelve a dibujar Recursos\Atalaia.ico y la imagen del instalador
```

Versión nueva: subir `<Version>` en `Directory.Build.props`, commit y push, `empaquetar.ps1` y `publicar.ps1`. La carpeta
`artefactos` guarda las anteriores: con ellas, la descarga es solo la diferencia. La variante de prueba busca sus versiones
en `%LOCALAPPDATA%\Atalaia Prueba\versiones` y no toca `Run` ni el
complemento de Antigravity de verdad.

Cada ruta de exe deja su propia entrada en la configuración de la bandeja de Windows (el GUID del icono sale de la
ruta): para probar, siempre el mismo exe.

Lo que hace la app queda en `%LOCALAPPDATA%\Atalaia\registro.log`.
