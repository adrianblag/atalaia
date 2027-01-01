# Atalaia

**Español** · [English](README.en.md)

Un vigía en la bandeja de Windows para tus cuentas de Claude y Antigravity: qué está trabajando, quién te espera y cuánto uso te
queda, de un vistazo. «Atalaia» es «atalaya» en gallego, la torre desde la que se vigila, con «AI» dentro.

https://github.com/user-attachments/assets/b9626561-d584-442c-bbc9-82f9f58b9763

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/imagenes/panel-es.png">
  <img src="docs/imagenes/panel-es-oscuro.png" width="360" alt="El panel de Atalaia">
</picture>

- **Moucho, un búho junto al reloj** que duerme si no pasa nada, teclea mientras algún agente trabaja y avisa con «!» cuando uno
  te espera.
- **Un panel** con una tarjeta por cuenta: sus sesiones, el uso de 5 horas y semanal, y cuándo se reinicia. Un clic te lleva a la
  cuenta o a la sesión.
- **Una aldea en pixel art** (dos clics) con una casa por cuenta, la bitácora de lo que ha pasado y las gráficas de uso.
- **Varias cuentas de Claude a la vez**, cada una en su ventana, y todas en segundo plano sin llenar la bandeja de iconos.
- **La guardia la hace quien tú quieras**: trece mascotas, todas con su gorro en Navidad, o un personaje hecho a tu medida.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/imagenes/aldea-es.png">
  <img src="docs/imagenes/aldea-es-oscuro.png" alt="La aldea">
</picture>

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/imagenes/mascotas-es.png">
  <img src="docs/imagenes/mascotas-es-oscuro.png" width="740" alt="La galería de mascotas y el creador de personajes">
</picture>

## Instalar

1. Descarga **[Atalaia-Setup.exe](https://github.com/adrianblag/atalaia/releases/latest/download/Atalaia-Setup.exe)** y ábrelo. No
   pide permisos de administrador.
2. No va firmado, así que Windows puede decir «Windows protegió su PC»: pulsa **Más información › Ejecutar de todas formas**.
   Con el **Control inteligente de aplicaciones** activado (Seguridad de Windows › Control de aplicaciones y navegador), Windows la
   bloquea sin esa opción: mientras no vaya firmada, en ese PC no se puede usar.
3. Atalaia aparece junto al reloj. Haz clic en ella: los primeros pasos te llevan de la mano.

**O pídeselo a Claude**, en la pestaña Code de su app o en Claude Code:

```text
Instala Atalaia desde https://github.com/adrianblag/atalaia. Descarga Atalaia-Setup.exe de
la última versión en mi carpeta de Descargas y ábrelo con explorer.exe, no directamente: si
lo abre la app de Claude, Windows puede instalarla en una copia privada de AppData que solo
ve Claude. Si Windows avisa de que no va firmado, espera a que decida yo. Después comprueba
que está en marcha.
```

**Qué necesitas:** Windows 11 de 64 bits y al menos una de estas apps: [Claude](https://claude.com/download) o
[Antigravity](https://antigravity.google/download). Para ver el uso de Claude hace falta un plan con Claude Code y haber abierto
una vez su pestaña **Code**. En Windows 10 y en ARM no se ha probado.

Las versiones nuevas se avisan en el panel y se instalan con un clic. Para quitarla, Configuración › Aplicaciones: deja la bandeja
como estaba y borra sus datos.

## Si algo va mal

Pulsa **Algo va mal** en Ajustes o en el menú del icono (clic derecho). Tu Claude puede mirar qué pasa y arreglarlo contigo; si no
puede, escribe el informe. Tú lo lees, y lo envías por correo o como
[incidencia](https://github.com/adrianblag/atalaia/issues/new/choose). El informe va sin tu nombre, correos, rutas ni títulos de
sesiones.

## Privacidad

- **Nada sale de tu equipo por su cuenta.** Atalaia solo se conecta para buscar versiones nuevas.
- **No ve tus contraseñas ni tus tokens.** El uso se lo pregunta a Claude Code y a la herramienta de Antigravity.
- **No lee tus conversaciones.** Solo su título y su estado, y se quedan en tu equipo.

Los detalles, en [Cómo funciona por dentro](docs/como-funciona.md) y [Seguridad](SECURITY.md).

## Lo que conviene saber

- Claude y Antigravity no ofrecen una forma oficial de leer todo esto: una versión nueva suya puede romper algo. Si pasa, la tarjeta lo
  dice y el resto sigue funcionando.
- El permiso para leer el uso de Claude hay que renovarlo más o menos cada mes.
- Antigravity no avisa cuando espera una aprobación: solo se sabe si trabaja o está libre.
- Las sesiones en la nube no salen: no dejan rastro en el equipo.

## Desarrollo

Hace falta el SDK de .NET 10 (`winget install Microsoft.DotNet.SDK.10`).

```
dotnet build
dotnet test
dotnet run --project src/Atalaia -- --demo     # con cuentas inventadas
herramientas\empaquetar.ps1                    # el instalador, en artefactos\versiones
```

Cómo colaborar, en [CONTRIBUTING.md](CONTRIBUTING.md).

## Licencia

El código es libre, con licencia [MIT](LICENSE). Es un proyecto personal y **no oficial**, sin relación con Anthropic ni con Google.
Los personajes, símbolos y marcas ajenos no entran en la licencia: [MARCAS.md](MARCAS.md). Lo que usa de otros, en
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
