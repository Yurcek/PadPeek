# Pubblica PadPeek come eseguibile autonomo e crea l'installer con Inno Setup 6.
# Uso:  .\installer\build.ps1   (oppure -Iscc "percorso\ISCC.exe"; -Version 1.2.3 sovrascrive la versione del csproj)
param([string]$Iscc, [string]$Version)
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

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish $proj -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:Version=$version -o $out
if ($LASTEXITCODE) { throw 'dotnet publish non riuscito' }

if (-not $Iscc) {
    $Iscc = @(
        (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}
if (-not $Iscc) { throw 'Inno Setup 6 non trovato: installalo con  winget install JRSoftware.InnoSetup' }

& $Iscc "/DAppVersion=$version" (Join-Path $PSScriptRoot 'PadPeek.iss')
if ($LASTEXITCODE) { throw 'compilazione dell''installer non riuscita' }
Write-Host "Installer: $(Join-Path $root "publish\installer\PadPeek-Setup-$version.exe")"
