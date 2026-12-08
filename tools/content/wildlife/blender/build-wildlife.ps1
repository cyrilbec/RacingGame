<#
.SYNOPSIS
  Construit les modèles d'oiseaux (Blender sans interface) : GLB, rig.json, SOURCES.md, puis contrôle des GLB.
.EXAMPLE
  ./tools/content/wildlife/blender/build-wildlife.ps1 -Species white_ibis
#>
param(
    [string]$Species = "tous"
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../../../..")).Path
$blender = if ($env:RACINGGAME_BLENDER) { $env:RACINGGAME_BLENDER } else { "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" }
if (-not (Test-Path $blender)) { Write-Error "Blender introuvable : $blender (variable RACINGGAME_BLENDER)"; exit 2 }
$known = (Get-Content -Raw -LiteralPath (Join-Path $root "content/wildlife/species.json") | ConvertFrom-Json).species | ForEach-Object { $_.id }
$list = if ($Species -eq "tous") { $known | Where-Object { Test-Path (Join-Path $PSScriptRoot "species/$_.py") } } else { @($Species) }
if ($Species -ne "tous" -and $known -notcontains $Species) { Write-Error "Espèce inconnue : $Species (content/wildlife/species.json)"; exit 2 }
Set-Location $root
foreach ($id in $list) {
    $argv = @("-b", "--factory-startup", "--python-exit-code", "1", "--python", "tools/content/wildlife/blender/build.py", "--",
        "--species", $id, "--out", "content/wildlife")
    $ErrorActionPreference = "Continue"
    & $blender @argv 2>&1 | ForEach-Object { "$_" } | Select-String -Pattern "^\[wildlife\]|Error|Traceback|Exception|^  File" | ForEach-Object { $_.Line }
    $code = $LASTEXITCODE
    $ErrorActionPreference = "Stop"
    if ($code -ne 0) { Write-Host "Echec de la construction de $id (code $code)"; exit $code }
}
$py = @("-I", "tools/content/wildlife/blender/check_glb.py", "--root", "content/wildlife") + $list
& python @py
exit $LASTEXITCODE
