@echo off
rem Compile puis ouvre le simulateur de son des voitures (tools/engine_sound).
setlocal
set "TOOL=%~dp0engine_sound"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo Le SDK .NET 10 est introuvable : https://dotnet.microsoft.com/download
  pause
  exit /b 1
)
echo Preparation du simulateur...
dotnet build "%TOOL%" -c Release -nologo -v q
if errorlevel 1 (
  echo.
  echo La compilation a echoue. Si le simulateur est deja ouvert, fermez-le puis relancez ce script.
  pause
  exit /b 1
)
start "" "%TOOL%\bin\Release\net10.0-windows\engine_sound.exe"
