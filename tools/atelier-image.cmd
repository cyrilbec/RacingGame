@echo off
rem Ouvre l'atelier image : reglage de l'apparence des circuits dans le vrai rendu (tools/godot/look-workshop.ps1).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0godot\look-workshop.ps1" %*
if errorlevel 1 pause
