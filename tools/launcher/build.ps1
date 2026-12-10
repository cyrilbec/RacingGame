# Compile le launcher Avalonia depuis n'importe quel dossier.
# Usage : ./tools/launcher/build.ps1 [-Configuration Debug|Release] [arguments de dotnet build]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [Parameter(ValueFromRemainingArguments = $true)][string[]]$BuildArgs
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$project = Join-Path $root 'src\RacingGame.Launcher\RacingGame.Launcher.csproj'

& dotnet build $project --configuration $Configuration @BuildArgs
exit $LASTEXITCODE
