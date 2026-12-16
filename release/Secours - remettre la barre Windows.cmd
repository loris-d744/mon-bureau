@echo off
chcp 65001 >nul
rem Nacre : remet la barre des tâches Windows si Nacre a été arrêté brutalement
set "MB=%LOCALAPPDATA%\Programs\Nacre\secours.ps1"
if not exist "%MB%" set "MB=%~dp0fichiers\secours.ps1"
if not exist "%MB%" (
  echo.
  echo   Fichiers introuvables : extrais d'abord tout le zip, puis relance ce fichier.
  echo.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%MB%"
