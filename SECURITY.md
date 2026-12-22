# Seguridad · Security

**Español.** Si encuentras un fallo de seguridad (por ejemplo, algo que deje a la vista credenciales, sesiones o datos personales),
no abras una incidencia pública: escribe a **contacto@adrianblanco.es** o usa «Report a vulnerability» en la pestaña *Security*.
Cuenta cómo se reproduce y qué versión usas. Es un proyecto personal: respondo en cuanto puedo, normalmente en unos días. Solo se
corrige la última versión.

**English.** If you find a security problem (for example, something that exposes credentials, sessions or personal data), please do not
open a public issue: write to **contacto@adrianblanco.es** or use "Report a vulnerability" in the *Security* tab. Say how to
reproduce it and which version you use. This is a personal project: I reply as soon as I can, usually within a few days. Only the
latest version gets fixes.

## Qué toca la app · What the app touches

- No lee ni guarda tus contraseñas ni tus tokens. Para saber el uso, pregunta al propio Claude Code (con un permiso aparte, en
  `%LOCALAPPDATA%\Atalaia\claude`) y a la herramienta de Antigravity.
- No envía nada por su cuenta. Solo sale a la red para buscar versiones nuevas en GitHub; el uso lo piden Claude Code y Antigravity.
- El informe de «Algo va mal» quita los datos personales, lo ves entero y lo envías tú.

- It never reads or stores your passwords or tokens. To know your usage it asks Claude Code itself (with a separate permission, in
  `%LOCALAPPDATA%\Atalaia\claude`) and Antigravity's own tool.
- It never sends anything on its own. It only goes online to look for new versions on GitHub; Claude Code and Antigravity fetch the usage.
- The "Something's wrong" report strips personal data, you see all of it, and you are the one who sends it.
