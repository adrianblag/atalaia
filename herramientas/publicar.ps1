<#
.SYNOPSIS
Publica en GitHub la versión que ha dejado empaquetar.ps1: las copias instaladas la verán en su próxima búsqueda.

.DESCRIPTION
Crea la Release v<versión> en adrianblag/atalaia con el instalador (Atalaia-Setup.exe), los paquetes de esa versión y
releases.win.json, con la sesión de gh. Antes comprueba que el código está subido, que la versión es la de Directory.Build.props y que no está
ya publicada. Para retirarla: gh release delete v<versión> --cleanup-tag.

.PARAMETER Notas
Qué trae la versión (Markdown).
#>
param([Parameter(Mandatory)] [string] $Notas)
$ErrorActionPreference = 'Stop'
$repositorio = 'adrianblag/atalaia'
$raiz = Split-Path $PSScriptRoot
$version = ([xml](Get-Content (Join-Path $raiz 'Directory.Build.props') -Raw)).SelectSingleNode('//Version').InnerText
$versiones = Join-Path $raiz 'artefactos\versiones\Atalaia.App'
$archivos = @('releases.win.json', 'Atalaia-Setup.exe', "Atalaia.App-$version-full.nupkg") | ForEach-Object { Join-Path $versiones $_ }
# Con el nombre que enlaza la guía: siempre el mismo.
Copy-Item (Join-Path $versiones 'Atalaia.App-win-Setup.exe') (Join-Path $versiones 'Atalaia-Setup.exe') -Force
foreach ($f in $archivos) { if (-not (Test-Path $f)) { throw "Falta $f. Antes: herramientas\empaquetar.ps1" } }
$archivos += Get-ChildItem $versiones -Filter "Atalaia.App-$version-delta.nupkg" | ForEach-Object FullName
$enLaLista = (Get-Content (Join-Path $versiones 'releases.win.json') -Raw | ConvertFrom-Json).Assets | Where-Object Version -eq $version
if (-not $enLaLista) { throw "releases.win.json no lleva la $version" }

if (git -C $raiz status --porcelain) { throw 'Hay cambios sin guardar en git' }
git -C $raiz fetch --quiet origin main
$aqui = git -C $raiz rev-parse HEAD
if ($aqui -ne (git -C $raiz rev-parse origin/main)) { throw 'Lo de aquí no es lo subido a main' }
$etiquetas = gh release list --repo $repositorio --json tagName --jq '.[].tagName'
if ($LASTEXITCODE -ne 0) { throw 'gh no puede ver el repositorio' }
if ($etiquetas -contains "v$version") { throw "La v$version ya está publicada" }

gh release create "v$version" $archivos --repo $repositorio --target $aqui --title "Atalaia $version" --notes $Notas
if ($LASTEXITCODE -ne 0) { throw 'No se ha podido publicar' }
