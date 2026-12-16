# Construit le zip de la version publique : artifacts\MonBureau-v<version>.zip
# Le programme est « autonome » : il embarque .NET, rien à installer sur le PC de destination.
# Usage :  powershell -ExecutionPolicy Bypass -File scripts\creer-release.ps1
#          -AppSignee <dossier> : reprend un MonBureau.exe déjà signé (construction GitHub) au lieu de recompiler
param([string]$AppSignee)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$proj = Join-Path $root 'src\MonBureau\MonBureau.csproj'
$version = ([xml](Get-Content $proj -Raw)).Project.PropertyGroup.InformationalVersion | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw 'InformationalVersion introuvable dans MonBureau.csproj' }

$name = "MonBureau-v$version"
$out = Join-Path $root "artifacts\$name"
$zip = Join-Path $root "artifacts\$name.zip"
if ($AppSignee) { $AppSignee = (Resolve-Path $AppSignee).Path }
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }
New-Item -ItemType Directory (Join-Path $out 'fichiers') -Force | Out-Null

# 1. Le programme : un seul MonBureau.exe, .NET compris
if ($AppSignee) {
    if (-not (Test-Path (Join-Path $AppSignee 'MonBureau.exe'))) { throw "Pas de MonBureau.exe dans $AppSignee" }
    New-Item -ItemType Directory (Join-Path $out 'fichiers\app') -Force | Out-Null
    Copy-Item (Join-Path $AppSignee '*') (Join-Path $out 'fichiers\app') -Recurse -Force
} else {
    dotnet publish $proj -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false `
        -o (Join-Path $out 'fichiers\app')
    if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }
}

# 2. Les fichiers à double-cliquer, le mode d'emploi et les scripts (fins de ligne Windows, encodage pour chacun)
$utf8Bom = New-Object Text.UTF8Encoding $true
$utf8 = New-Object Text.UTF8Encoding $false
function Put([string]$from, [string]$to, $encoding) {
    $text = [IO.File]::ReadAllText($from) -replace "`r?`n", "`r`n"
    [IO.File]::WriteAllText($to, $text.Replace('__VERSION__', $version), $encoding)
}
$rel = Join-Path $root 'release'
Get-ChildItem $rel -Filter *.cmd | ForEach-Object { Put $_.FullName (Join-Path $out $_.Name) $utf8 }
Put (Join-Path $rel 'LISEZ-MOI.txt') (Join-Path $out 'LISEZ-MOI.txt') $utf8Bom
Get-ChildItem (Join-Path $rel 'fichiers') -Filter *.ps1 | ForEach-Object { Put $_.FullName (Join-Path $out "fichiers\$($_.Name)") $utf8Bom }

# 3. Le zip (un dossier MonBureau-v<version> à l'intérieur)
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
# Entrées écrites une à une avec des « / » : PowerShell 5.1 mettrait des « \ », que seul l'Explorateur comprend
$base = Split-Path $out -Parent
$archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem $out -Recurse -File) {
        $name = $file.FullName.Substring($base.Length + 1).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $name, [IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $archive.Dispose() }
$mb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host "Prêt : $zip ($mb Mo)" -ForegroundColor Green
