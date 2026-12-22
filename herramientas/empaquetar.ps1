<#
.SYNOPSIS
Compila Atalaia y hace su instalador y sus archivos de actualización con Velopack.

.DESCRIPTION
Deja en artefactos\versiones\<packId> el instalador (<packId>-win-Setup.exe), los paquetes (.nupkg, entero y diferencias
con la versión anterior si está en esa carpeta) y releases.win.json. No instala ni publica nada: para eso, publicar.ps1.

.PARAMETER Version
La versión; por defecto, la de Directory.Build.props.

.PARAMETER Variante
«prueba» hace «Atalaia Prueba», con otra identidad entera (src\Atalaia\Comun\Identidad.cs): se instala y se desinstala
sin tocar la de verdad.

.PARAMETER Salida
La carpeta de los artefactos (compilación y versiones); por defecto, artefactos en la raíz del repositorio.
#>
param(
    [string] $Version,
    [ValidateSet('', 'prueba')] [string] $Variante = '',
    [string] $Salida
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot
if (-not $Salida) { $Salida = Join-Path $raiz 'artefactos' }
if (-not $Version) { $Version = ([xml](Get-Content (Join-Path $raiz 'Directory.Build.props') -Raw)).SelectSingleNode('//Version').InnerText }

if ($Variante -eq 'prueba') { $id = 'Atalaia.Prueba'; $titulo = 'Atalaia Prueba' } else { $id = 'Atalaia.App'; $titulo = 'Atalaia' }
$publicado = Join-Path $Salida "publicado\$id"
$versiones = Join-Path $Salida "versiones\$id"

function Invoke-Paso([string] $que, [scriptblock] $orden) {
    Write-Host "· $que"
    & $orden
    if ($LASTEXITCODE -ne 0) { throw "Ha fallado: $que" }
}

if (Test-Path $publicado) { Remove-Item $publicado -Recurse -Force }
New-Item -ItemType Directory -Force $versiones | Out-Null

Push-Location $raiz
try {
    Invoke-Paso 'Herramientas' { dotnet tool restore --verbosity quiet }
    # Con .NET dentro (autónoma): se instala sin permisos de administrador y sin descargar nada más. Y con el código ya
    # compilado para x64 (ReadyToRun), que arranca antes. ContinuousIntegrationBuild quita las rutas de este equipo de los
    # símbolos: con ellos, un informe de error dice la línea.
    Invoke-Paso "Compilar $titulo $Version" {
        dotnet publish src\Atalaia\Atalaia.csproj -c Release -r win-x64 --self-contained true -o $publicado `
            --artifacts-path (Join-Path $Salida "compilado\$id") -p:PublishReadyToRun=true `
            -p:ContinuousIntegrationBuild=true -p:Version=$Version -p:Variante=$Variante -v quiet -nologo
    }
    # El hook de Antigravity corre desde la carpeta del plugin, lejos de la app: en un solo archivo, recortado (16 MB) y ya
    # compilado (unos 40 ms por evento; sin compilar, 115).
    Invoke-Paso 'Compilar el hook' {
        dotnet publish src\Atalaia.Hook\Atalaia.Hook.csproj -c Release -r win-x64 --self-contained true -o (Join-Path $publicado 'hook') `
            --artifacts-path (Join-Path $Salida "compilado\$id.hook") -p:PublishSingleFile=true -p:PublishTrimmed=true -p:PublishReadyToRun=true `
            -p:DebugType=none -p:Version=$Version -p:Variante=$Variante -v quiet -nologo
    }
    foreach ($f in 'Atalaia.exe', 'hook\Atalaia.Hook.exe') { if (-not (Test-Path (Join-Path $publicado $f))) { throw "Falta $f en lo publicado" } }
    # Las licencias viajan con lo que se reparte: la de Atalaia, los avisos de lo que lleva dentro y los de .NET, de los mismos
    # paquetes con los que se ha compilado.
    $licencias = Join-Path $publicado 'licencias'
    New-Item -ItemType Directory $licencias | Out-Null
    Copy-Item LICENSE, THIRD-PARTY-NOTICES.md, MARCAS.md $licencias
    $paquetes = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME '.nuget\packages' }
    foreach ($marco in (Get-Content (Join-Path $publicado 'Atalaia.runtimeconfig.json') -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks) {
        $paquete = Join-Path $paquetes "$($marco.name.ToLowerInvariant()).runtime.win-x64\$($marco.version)"
        foreach ($f in Get-ChildItem $paquete -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)(\.txt)?$') {
            Copy-Item $f.FullName (Join-Path $licencias "$($marco.name)-$($f.BaseName).txt")
        }
    }
    if (-not (Test-Path (Join-Path $licencias 'Microsoft.NETCore.App-THIRD-PARTY-NOTICES.txt'))) { throw 'Faltan los avisos de terceros de .NET' }
    Invoke-Paso 'Empaquetar' {
        dotnet vpk pack --runtime win-x64 --packId $id --packVersion $Version --packDir $publicado --mainExe Atalaia.exe --packTitle $titulo --packAuthors 'Atalaia' `
            --icon src\Atalaia\Recursos\Atalaia.ico --splashImage herramientas\instalador.png --splashProgressColor '#D77757' `
            --shortcuts StartMenuRoot --noPortable --outputDir $versiones
    }
}
finally { Pop-Location }
Get-ChildItem $versiones | Sort-Object Name | Format-Table Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } -AutoSize | Out-String | Write-Host
