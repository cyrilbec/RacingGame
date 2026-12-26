@echo off
rem Compile puis ouvre l'atelier voiture : regler direction, pneus et freins en roulant (tools/car_workshop).
setlocal
set "TOOL=%~dp0car_workshop"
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
  echo La compilation a echoue. Si l'atelier est deja ouvert, fermez-le puis relancez ce script.
  pause
  exit /b 1
)
start "" "%TOOL%\bin\Release\net10.0-windows\car_workshop.exe"
