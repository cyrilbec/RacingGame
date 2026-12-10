# Lance le launcher Avalonia depuis n'importe quel dossier.
# Usage : ./tools/launcher/run.ps1 [arguments du launcher]
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$LauncherArgs)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$project = Join-Path $root 'src\RacingGame.Launcher\RacingGame.Launcher.csproj'

& dotnet run --project $project --configuration Debug @LauncherArgs
exit $LASTEXITCODE
