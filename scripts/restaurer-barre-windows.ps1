# Secours : si MonBureau a planté et que la barre des tâches Windows n'est pas revenue.
$exe = Join-Path $env:LOCALAPPDATA 'Programs\MonBureau\MonBureau.exe'
if (Test-Path $exe) {
    & $exe --quitter
    Start-Sleep -Seconds 2
    & $exe --restaurer-barre
}
else {
    # Sans MonBureau installé : redémarrer l'explorateur suffit à faire réapparaître la barre.
    Stop-Process -Name explorer -Force
}
