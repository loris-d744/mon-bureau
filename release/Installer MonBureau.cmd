@echo off
chcp 65001 >nul
rem MonBureau : installation pour l'utilisateur actuel (aucun droit administrateur nécessaire)
if not exist "%~dp0fichiers\installer.ps1" (
  echo.
  echo   Les fichiers de MonBureau sont introuvables.
  echo   Extrais d'abord tout le zip : clic droit sur le zip ^> Extraire tout,
  echo   puis lance ce fichier depuis le dossier extrait.
  echo.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0fichiers\installer.ps1"
