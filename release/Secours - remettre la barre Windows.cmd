@echo off
chcp 65001 >nul
rem MonBureau : remet la barre des tâches Windows si MonBureau a été arrêté brutalement
set "MB=%LOCALAPPDATA%\Programs\MonBureau\secours.ps1"
if not exist "%MB%" set "MB=%~dp0fichiers\secours.ps1"
if not exist "%MB%" (
  echo.
  echo   Fichiers introuvables : extrais d'abord tout le zip, puis relance ce fichier.
  echo.
  pause
  exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%MB%"
