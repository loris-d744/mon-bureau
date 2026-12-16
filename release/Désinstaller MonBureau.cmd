@echo off
chcp 65001 >nul
rem MonBureau : désinstallation (on peut aussi passer par Paramètres > Applications > MonBureau)
set "MB=%LOCALAPPDATA%\Programs\MonBureau\desinstaller.ps1"
if not exist "%MB%" set "MB=%~dp0fichiers\desinstaller.ps1"
if not exist "%MB%" (
  echo.
  echo   MonBureau n'a pas l'air d'être installé.
  echo.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%MB%"
