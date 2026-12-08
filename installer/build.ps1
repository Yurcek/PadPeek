# Pubblica PadPeek come eseguibile autonomo e crea gli installer con Inno Setup 6.
# Uso:  .\installer\build.ps1                     (installer x64)
#       .\installer\build.ps1 -Arch x64,x86,arm64 (uno per architettura)
# Opzioni: -Version 1.2.3 sovrascrive la versione del csproj; -Iscc "percorso\ISCC.exe".
param(
    [string]$Iscc,
    [string]$Version,
    [ValidateSet('x64', 'x86', 'arm64')][string[]]$Arch = @('x64')
)
$override = $Version  # PowerShell non distingue maiuscole: $version qui sotto è la stessa variabile

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$proj = Join-Path $root 'src\PadPeek\PadPeek.csproj'
$out = Join-Path $root 'publish\app'

[xml]$xml = Get-Content $proj
$version = @($xml.Project.PropertyGroup.Version) | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { $version = '1.0.0' }
if ($override) { $version = $override.TrimStart('v') }
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Versione non valida: $version (atteso X.Y.Z)" }

if (-not $Iscc) {
    $Iscc = @(
        (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}
if (-not $Iscc) { throw 'Inno Setup 6 non trovato: installalo con  winget install JRSoftware.InnoSetup' }

foreach ($a in $Arch) {
    if (Test-Path $out) { Remove-Item $out -Recurse -Force }
    dotnet publish $proj -c Release -r "win-$a" --self-contained `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:Version=$version -o $out
    if ($LASTEXITCODE) { throw "dotnet publish non riuscito ($a)" }

    & $Iscc "/DAppVersion=$version" "/DAppArch=$a" (Join-Path $PSScriptRoot 'PadPeek.iss')
    if ($LASTEXITCODE) { throw "compilazione dell'installer non riuscita ($a)" }
    Write-Host "Installer: $(Join-Path $root "publish\installer\PadPeek-Setup-$version-$a.exe")"
}
