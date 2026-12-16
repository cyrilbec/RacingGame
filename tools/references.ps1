[CmdletBinding()]
param(
    # Identifiant de la course de reference, ou all.
    [Parameter(Mandatory)][string]$Record,
    # Raison de la reecriture (15 caracteres au moins) : ajoutee au journal.
    [Parameter(Mandatory)][string]$Justification
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$repository = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repository 'src/RacingGame.DevTools/RacingGame.DevTools.csproj'

& dotnet build $project -c Release --nologo -p:UseSharedCompilation=false -v quiet
if ($LASTEXITCODE -ne 0) { throw "Echec ($LASTEXITCODE) : build de RacingGame.DevTools" }
$dll = Get-ChildItem -Recurse -LiteralPath (Join-Path $repository 'src/RacingGame.DevTools/bin/Release') -Filter 'RacingGame.DevTools.dll' |
    Sort-Object LastWriteTime | Select-Object -Last 1
if (-not $dll) { throw 'RacingGame.DevTools.dll introuvable apres le build.' }
Push-Location $repository
try {
    & dotnet $dll.FullName --reference-record $Record --justification $Justification
    if ($LASTEXITCODE -ne 0) { throw "Echec ($LASTEXITCODE) : --reference-record" }
}
finally { Pop-Location }
