# Retire Nacre du PC et remet le bureau Windows normal.
# Les réglages (%APPDATA%\Nacre, avec ta clé Steam) sont gardés pour une prochaine installation,
# sauf si tu ajoutes -ToutSupprimer.
param([switch]$ToutSupprimer)

$dest = Join-Path $env:LOCALAPPDATA 'Programs\Nacre'
$exe = Join-Path $dest 'Nacre.exe'

# 1. Fermer Nacre proprement (il remet la barre des tâches Windows)
if (Test-Path $exe) {
    & $exe --quitter
    Start-Sleep -Seconds 3
}
Get-Process Nacre -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 1

# 2. Par sécurité, remettre la barre des tâches Windows
if (Test-Path $exe) { & $exe --restaurer-barre; Start-Sleep -Seconds 2 }

# 3. Ne plus démarrer avec Windows
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'Nacre' -ErrorAction SilentlyContinue

# 4. Raccourci du menu Démarrer et programme
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'Nacre.lnk') -ErrorAction SilentlyContinue
Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue

# 5. Cache des images (se reconstruit tout seul)
Remove-Item (Join-Path $env:LOCALAPPDATA 'Nacre') -Recurse -Force -ErrorAction SilentlyContinue
if ($ToutSupprimer) { Remove-Item (Join-Path $env:APPDATA 'Nacre') -Recurse -Force -ErrorAction SilentlyContinue }

Add-Type -Namespace MB -Name U -MemberDefinition '[DllImport("user32.dll")] public static extern System.IntPtr FindWindow(string c, string n); [DllImport("user32.dll")] public static extern bool IsWindowVisible(System.IntPtr h);'
$visible = [MB.U]::IsWindowVisible([MB.U]::FindWindow('Shell_TrayWnd', $null))
Write-Host "Nacre est retiré. Programme encore présent : $(Test-Path $dest). Barre des tâches Windows visible : $visible"
if (-not $visible) { Write-Host 'La barre ne revient pas : redémarrage de l''explorateur...'; Stop-Process -Name explorer -Force }
