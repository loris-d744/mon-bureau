# Compile Nacre en version finale et l'installe dans %LOCALAPPDATA%\Programs\Nacre.
# Usage : clic droit > Exécuter avec PowerShell, ou :  powershell -ExecutionPolicy Bypass -File scripts\installer.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Nacre'

# Ferme une instance en cours (la barre Windows est remise proprement)
$exe = Join-Path $dest 'Nacre.exe'
if (Test-Path $exe) { & $exe --quitter; Start-Sleep -Seconds 2 }
Get-Process Nacre -ErrorAction SilentlyContinue | Stop-Process -Force

dotnet publish (Join-Path $root 'src\Nacre\Nacre.csproj') -c Release -o $dest
if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }

# Raccourci dans le menu Démarrer
$lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'Nacre.lnk'
$sh = New-Object -ComObject WScript.Shell
$s = $sh.CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = $dest
$s.Save()

Write-Host "Nacre est installé dans $dest" -ForegroundColor Green
Start-Process $exe
