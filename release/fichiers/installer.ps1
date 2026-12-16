# Installe Nacre pour l'utilisateur actuel (pas besoin d'être administrateur).
# Lancé par « Installer Nacre.cmd ». -SansPause : ne pas attendre une touche à la fin (tests).
param([switch]$SansPause)
$ErrorActionPreference = 'Stop'

$version = '__VERSION__'
$src = Join-Path $PSScriptRoot 'app'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Nacre'
$exe = Join-Path $dest 'Nacre.exe'

function Fin([int]$code) {
    if (-not $SansPause) { Write-Host ''; Read-Host 'Appuie sur Entrée pour fermer cette fenêtre' | Out-Null }
    exit $code
}

try {
    Write-Host ''
    Write-Host "  Installation de Nacre $version" -ForegroundColor Cyan
    Write-Host '  ---------------------------------'
    Write-Host ''

    if (-not (Test-Path (Join-Path $src 'Nacre.exe'))) {
        throw "Les fichiers de Nacre sont introuvables. Extrais d'abord tout le zip (clic droit > Extraire tout), puis relance « Installer Nacre »."
    }
    if ([Environment]::OSVersion.Version.Build -lt 19041) {
        throw 'Nacre demande Windows 11 (ou Windows 10 à jour, version 2004 ou plus récente).'
    }

    # 1. Fermer une version déjà installée (elle remet la barre des tâches Windows en partant)
    if (Test-Path $exe) {
        Write-Host '  Fermeture de la version déjà installée...'
        & $exe --quitter
        Start-Sleep -Seconds 3
    }
    Get-Process Nacre -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500

    # 1 bis. Nacre s'appelait MonBureau : on ferme et on retire l'ancienne version (les réglages sont repris par Nacre)
    $old = Join-Path $env:LOCALAPPDATA 'Programs\MonBureau'
    $oldExe = Join-Path $old 'MonBureau.exe'
    if (Test-Path $oldExe) {
        Write-Host "  Remplacement de MonBureau (l'ancien nom de Nacre)..."
        & $oldExe --quitter
        Start-Sleep -Seconds 3
    }
    Get-Process MonBureau -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'MonBureau' -ErrorAction SilentlyContinue
    Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'MonBureau.lnk') -ErrorAction SilentlyContinue
    Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MonBureau' -Recurse -ErrorAction SilentlyContinue
    if (Test-Path $old) { Remove-Item $old -Recurse -Force -ErrorAction SilentlyContinue }
    $oldCache = Join-Path $env:LOCALAPPDATA 'MonBureau'
    if (Test-Path $oldCache) { Remove-Item $oldCache -Recurse -Force -ErrorAction SilentlyContinue }

    # 2. Copier le programme
    Write-Host "  Copie du programme dans $dest..."
    if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
    New-Item -ItemType Directory $dest -Force | Out-Null
    Copy-Item (Join-Path $src '*') $dest -Recurse -Force
    Copy-Item (Join-Path $PSScriptRoot 'desinstaller.ps1'), (Join-Path $PSScriptRoot 'secours.ps1') $dest -Force
    # Fichiers venus d'un zip téléchargé : Windows les marque « venant d'Internet » ; on enlève cette marque
    Get-ChildItem $dest -Recurse -File | Unblock-File

    # 3. Raccourci dans le menu Démarrer
    $lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'Nacre.lnk'
    $shell = New-Object -ComObject WScript.Shell
    $s = $shell.CreateShortcut($lnk)
    $s.TargetPath = $exe
    $s.WorkingDirectory = $dest
    $s.Description = 'Nacre - un bureau Windows épuré et moderne'
    $s.Save()

    # 4. Nacre dans Paramètres > Applications (pour le désinstaller comme n'importe quelle appli)
    $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Nacre'
    New-Item $key -Force | Out-Null
    $size = [int]((Get-ChildItem $dest -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
    $uninstall = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$dest\desinstaller.ps1`""
    $values = @{
        DisplayName = 'Nacre'; DisplayVersion = $version; Publisher = 'Nacre'; DisplayIcon = "$exe,0"
        InstallLocation = $dest; UninstallString = $uninstall; QuietUninstallString = "$uninstall -Silencieux"
        InstallDate = (Get-Date -Format 'yyyyMMdd')
    }
    foreach ($k in $values.Keys) { Set-ItemProperty $key -Name $k -Value $values[$k] }
    foreach ($k in 'NoModify', 'NoRepair') { New-ItemProperty $key -Name $k -Value 1 -PropertyType DWord -Force | Out-Null }
    New-ItemProperty $key -Name EstimatedSize -Value $size -PropertyType DWord -Force | Out-Null

    # 5. Lancer Nacre (à sa première ouverture, il se règle pour démarrer avec Windows)
    Write-Host '  Lancement de Nacre...'
    Start-Process $exe -WorkingDirectory $dest

    Write-Host ''
    Write-Host '  Nacre est installé !' -ForegroundColor Green
    Write-Host '  Démarrage avec Windows : activé à la première installation, réglable dans les paramètres de Nacre.'
    Write-Host "  Pour le retirer : Paramètres Windows > Applications > Applications installées > Nacre > Désinstaller."
    Fin 0
}
catch {
    Write-Host ''
    Write-Host "  L'installation n'a pas pu se terminer :" -ForegroundColor Red
    Write-Host "  $($_.Exception.Message)" -ForegroundColor Red
    Fin 1
}
