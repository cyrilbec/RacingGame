@echo off
rem Compile puis ouvre l'atelier des IA (tools/ai_learning).
setlocal
set "TOOL=%~dp0ai_learning"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo Le SDK .NET 10 est introuvable : https://dotnet.microsoft.com/download
  pause
  exit /b 1
)
echo Preparation de l'atelier...
dotnet build "%TOOL%" -c Release -nologo -v q
if errorlevel 1 (
  echo.
  echo La compilation a echoue. Si l'atelier est deja ouvert, fermez-le puis relancez ce script : le calcul en cours continue.
  pause
  exit /b 1
)
start "" "%TOOL%\bin\Release\net10.0-windows\ai_learning.exe"
