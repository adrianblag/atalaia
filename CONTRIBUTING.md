# Contribuir · Contributing

*English below.*

Gracias por echar una mano. Lo que más ayuda es contar qué falla en tu equipo: en la app, **Ajustes › Algo va mal** prepara el
informe sin tus datos personales.

## Código

- Hace falta Windows 11 y el SDK de .NET 10 (`winget install Microsoft.DotNet.SDK.10`).
- `dotnet build` y `dotnet test`. Los avisos son errores.
- `dotnet run --project src/Atalaia -- --demo` abre la app con cuentas inventadas, sin tocar las tuyas.
- El mapa del código está en [`src/Atalaia/LEEME.md`](src/Atalaia/LEEME.md): una carpeta por área, y las áreas solo se conectan en
  `App.Cableado.cs`.
- El código, los comentarios y los commits van en español. Los textos que ve la gente, en `Idioma/Textos.resx` (español) y
  `Textos.en.resx` (inglés): una prueba comprueba que no falta ninguno.
- El dibujo sale de `design/diorama/` con `node gen.js`; Node y Edge solo hacen falta para eso.

Para un cambio grande, abre antes una incidencia y lo hablamos. Un *pull request* pequeño, con su prueba, se revisa antes.

## Privacidad

Nunca pongas en una incidencia, una prueba o una captura correos, rutas con tu usuario, tokens ni archivos de credenciales.

---

## English

Thanks for helping. The most useful thing is telling us what fails on your PC: in the app, **Settings › Something's wrong** prepares the
report without your personal data.

- You need Windows 11 and the .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`).
- `dotnet build` and `dotnet test`. Warnings are errors.
- `dotnet run --project src/Atalaia -- --demo` opens the app with made-up accounts and leaves yours alone.
- The code map is in [`src/Atalaia/LEEME.md`](src/Atalaia/LEEME.md) (in Spanish): one folder per area, wired together only in
  `App.Cableado.cs`.
- Code, comments and commit messages are in Spanish. If that is a barrier, write yours in English and we will sort it out. Text that
  people see lives in `Idioma/Textos.resx` (Spanish) and `Textos.en.resx` (English); a test checks that none is missing.
- The artwork is built from `design/diorama/` with `node gen.js`; Node and Edge are only needed for that.

For a large change, open an issue first. Small pull requests with a test get reviewed sooner.

Never include email addresses, paths with your user name, tokens or credential files in an issue, test or screenshot.
