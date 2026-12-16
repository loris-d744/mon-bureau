@echo off
chcp 65001 >nul
rem Nacre : désinstallation (on peut aussi passer par Paramètres > Applications > Nacre)
set "MB=%LOCALAPPDATA%\Programs\Nacre\desinstaller.ps1"
if not exist "%MB%" set "MB=%~dp0fichiers\desinstaller.ps1"
if not exist "%MB%" (
  echo.
  echo   Nacre n'a pas l'air d'être installé.
  echo.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%MB%"
