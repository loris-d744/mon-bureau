# Compile MonBureau en version finale et l'installe dans %LOCALAPPDATA%\Programs\MonBureau.
# Usage : clic droit > Exécuter avec PowerShell, ou :  powershell -ExecutionPolicy Bypass -File scripts\installer.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dest = Join-Path $env:LOCALAPPDATA 'Programs\MonBureau'

# Ferme une instance en cours (la barre Windows est remise proprement)
$exe = Join-Path $dest 'MonBureau.exe'
if (Test-Path $exe) { & $exe --quitter; Start-Sleep -Seconds 2 }
Get-Process MonBureau -ErrorAction SilentlyContinue | Stop-Process -Force

dotnet publish (Join-Path $root 'src\MonBureau\MonBureau.csproj') -c Release -o $dest
if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }

# Raccourci dans le menu Démarrer
$lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'MonBureau.lnk'
$sh = New-Object -ComObject WScript.Shell
$s = $sh.CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = $dest
$s.Save()

Write-Host "MonBureau est installé dans $dest" -ForegroundColor Green
Start-Process $exe
