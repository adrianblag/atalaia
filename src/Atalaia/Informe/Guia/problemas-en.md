# Known problems in Atalaia

## "Usage unavailable" or "Usage not updated"

Atalaia asks for usage every ten minutes and, if that fails, tries again by itself, less and less often (every ten minutes at most). A one-off failure fixes itself. The cause is in `equipo.json` (`cuentas`, `causa`) and in the `[Uso]` lines of `registro.txt`.

- **"You're offline", or the service can't be reached or doesn't respond**: check the internet connection, then press "Try again" on the card. At a company, `proxy: true` or an antivirus that inspects connections may be blocking it: their IT team has to help.
- **429**: too many requests in a row. Wait.

## "Claude Code is missing"

Usage is read with Claude Code, which the Claude app downloads by itself. Open Claude and wait a few minutes while online; if it doesn't arrive, open its Code tab. In `equipo.json`, `claudeCode.instalado` changes to `true`.

## "Needs your permission to read usage" or "Permission expired"

Atalaia reads usage with its own permission, separate from Claude's sign-in, which lasts a month. On the account's card (or in Settings, under the account, "Read usage"), "Allow" or "Renew": the browser opens to sign in with that account.

- **The browser doesn't open**: while it waits, "Copy the link" and paste it in the browser. If the page gives a code, paste it in the same box. The link and the code are secret: don't share them with anyone.
- **"You signed in with another account" or "The permission is for another account"**: the browser was signed in to a different account. Switch accounts on that page and give the permission again.
- **"Sign in to Claude"**: nobody is signed in in that Claude window. Sign in to Claude first.

## "Your plan doesn't report usage"

The service gives no limits for that account's plan. It isn't a failure and there's nothing to fix: sessions still show up as usual.

## The icon is missing

Windows puts new icons under the ^ arrow, next to the clock. Drag it from there to the taskbar, or turn it on in Settings > Personalization > Taskbar > Other system tray icons. If it isn't there either, Atalaia isn't running: open it from Start.

## The keyboard shortcut does nothing

Another app is already using it: Settings says so, and `registro.txt` says "ocupado por otra app". In Settings, "Shortcut" > "Change". Over Remote Desktop, some key combinations stay on the other computer.

## An account is missing

- Only accounts that have been opened at least once on this computer, with this Windows user, show up.
- It may be hidden: in Settings, under the account, "Show in the panel".
- `claude.de` is `InstaladorAntiguo`: it's an old version of Claude that Atalaia doesn't support. Install the current one from claude.com/download.
- To have another Claude account at the same time: Settings > "Add Claude account…".

## Claude sessions are missing

- Only sessions that are open now show up: those in the app's Code tab and those of Claude Code in a terminal. Regular Claude chats don't.
- Sessions in WSL or on another computer don't show up.
- One that was just opened can take a few seconds.

## Antigravity shows no sessions

It needs an add-on that tells Atalaia: in Settings, under the Antigravity account, "Sessions" > "Install". Each conversation shows up as soon as the agent works on it. If it's already installed and they don't show up, type something in one and look again.

- **"Antigravity isn't signed in"** or **"An Antigravity tool is missing"**: this only affects usage. It's read with `agy`, Antigravity's command-line tool: install it or sign in to it.

## Atalaia doesn't update

It looks for new versions on GitHub. If the network blocks that, it says "couldn't check". You can install over it from github.com/adrianblag/atalaia/releases: the settings are kept.

## Windows shows a warning when installing ("Windows protected your PC")

The installer isn't signed. If it was downloaded from github.com/adrianblag/atalaia: "More info" > "Run anyway". If that button isn't there, the company is blocking it: their IT team has to help.

## Nothing moves, or it looks wrong

- Windows turns animations off over Remote Desktop or if they were turned off in Accessibility, and Atalaia follows. In Settings, "Animations" > "Always".
- If something is left half drawn after connecting over Remote Desktop or changing displays, close and reopen Atalaia: right-click the icon > "Exit", and open it from Start.

## Atalaia closes by itself

If it closes because of a failure, it opens again. If that happens three times in two minutes, it stays closed: `ultimo-fallo.txt` says why. If there is a newer version, install it. If not, this one does need `informe.md`.
