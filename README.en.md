# Atalaia

[Español](README.md) · **English**

A lookout in your Windows notification area for your Claude and Antigravity accounts: what is working, who is waiting for you and how
much usage you have left, at a glance. "Atalaia" is Galician for *watchtower*, with "AI" inside.

https://github.com/user-attachments/assets/f511cc41-3d0d-497f-b455-9433272f51ef

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/imagenes/panel-en.png">
  <img src="docs/imagenes/panel-en-oscuro.png" width="360" alt="The Atalaia panel">
</picture>

- **Moucho, an owl next to the clock** who sleeps when nothing is going on, types while an agent is working and shows "!" when one is
  waiting for you.
- **A panel** with one card per account: its sessions, the 5-hour and weekly usage, and when they reset. One click takes you to the
  account or the session.
- **A pixel-art village** (double-click) with a house per account, a log of what happened and usage charts.
- **Several Claude accounts at once**, each in its own window, all in the background without filling the tray with icons.
- **Anyone you like can keep watch**: thirteen mascots, each with a Christmas hat for the season, or a character you make yourself.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/imagenes/aldea-en.png">
  <img src="docs/imagenes/aldea-en-oscuro.png" alt="The village">
</picture>

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/imagenes/mascotas-en.png">
  <img src="docs/imagenes/mascotas-en-oscuro.png" width="740" alt="The mascot gallery and the character creator">
</picture>

## Install

1. Download **[Atalaia-Setup.exe](https://github.com/adrianblag/atalaia/releases/latest/download/Atalaia-Setup.exe)** and open it. It does
   not need administrator rights.
2. It is not signed, so Windows may say "Windows protected your PC": choose **More info › Run anyway**.
   With **Smart App Control** turned on (Windows Security › App & browser control), Windows blocks it without that option: until it is
   signed, it cannot be used on that PC.
3. Atalaia appears next to the clock. Click it: the first steps guide you through the rest.

**Or ask Claude**, in the Code tab of its app or in Claude Code:

```text
Install Atalaia from https://github.com/adrianblag/atalaia. Download Atalaia-Setup.exe from
the latest release to my Downloads folder and open it with explorer.exe, not directly: if
the Claude app opens it, Windows may install it in a private copy of AppData that only
Claude can see. If Windows warns that it is not signed, wait for me to decide. Then check
that it is running.
```

**What you need:** 64-bit Windows 11 and at least one of these apps: [Claude](https://claude.com/download) or
[Antigravity](https://antigravity.google/download). To see your Claude usage you need a plan that includes Claude Code, and to have opened its
**Code** tab once. Windows 10 and ARM have not been tested.

New versions show up in the panel and install with one click. To remove it, use Settings › Apps: it leaves the notification area as it was
and deletes its data.

## If something goes wrong

Choose **Something's wrong** in Settings or in the icon's menu (right-click). Your own Claude can look into it and fix it with you; if it
can't, it writes the report. You read it, and send it by email or as an
[issue](https://github.com/adrianblag/atalaia/issues/new/choose). The report leaves out your name, email addresses, paths and session titles.

## Privacy

- **Nothing leaves your PC on its own.** Atalaia only goes online to look for new versions.
- **It never sees your passwords or tokens.** It asks Claude Code and Antigravity's own tool for the usage.
- **It does not read your conversations.** Only their title and status, and those stay on your PC.

Details in [How it works](docs/como-funciona.md) (in Spanish) and [Security](SECURITY.md).

## Good to know

- Claude and Antigravity offer no official way to read all this, so one of their updates may break something. If that happens, the card says
  so and the rest keeps working.
- The permission to read Claude usage has to be renewed about once a month.
- Antigravity does not tell when it is waiting for approval: you only see whether it is working or idle.
- Cloud sessions are not shown: they leave no trace on the PC.

## Development

You need the .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`).

```
dotnet build
dotnet test
dotnet run --project src/Atalaia -- --demo     # with made-up accounts
herramientas\empaquetar.ps1                    # the installer, in artefactos\versiones
```

Code and comments are in Spanish; contributions in English are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

The code is free under the [MIT license](LICENSE). This is a personal, **unofficial** project, not affiliated with Anthropic or Google.
Third-party characters, symbols and trademarks are not covered by the license: see [MARCAS.md](MARCAS.md). Third-party components are listed
in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
