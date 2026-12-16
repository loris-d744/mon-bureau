# Secours : remet la barre des tâches Windows si MonBureau a été arrêté brutalement (plantage, Gestionnaire des tâches).
param([switch]$SansPause)
Set-Location $env:TEMP
$exe = Join-Path $env:LOCALAPPDATA 'Programs\MonBureau\MonBureau.exe'

Write-Host ''
Write-Host '  Remise en place de la barre des tâches Windows...' -ForegroundColor Cyan
if (Test-Path $exe) {
    & $exe --quitter
    Start-Sleep -Seconds 2
    Get-Process MonBureau -ErrorAction SilentlyContinue | Stop-Process -Force
    & $exe --restaurer-barre
    Start-Sleep -Seconds 2
}

Add-Type -Namespace MB -Name U -MemberDefinition '[DllImport("user32.dll")] public static extern System.IntPtr FindWindow(string c, string n); [DllImport("user32.dll")] public static extern bool IsWindowVisible(System.IntPtr h);'
if (-not [MB.U]::IsWindowVisible([MB.U]::FindWindow('Shell_TrayWnd', $null))) {
    # Redémarrer l'Explorateur Windows suffit à faire réapparaître la barre
    Stop-Process -Name explorer -Force
}
Write-Host '  C''est fait. Pour relancer MonBureau : menu Démarrer > MonBureau.' -ForegroundColor Green
if (-not $SansPause) { Write-Host ''; Read-Host 'Appuie sur Entrée pour fermer cette fenêtre' | Out-Null }
