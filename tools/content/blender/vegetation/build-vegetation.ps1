<#
.SYNOPSIS
  Construit les arbres 3D (Blender sans interface) : GLB, textures et planche d'aperçu.
.EXAMPLE
  ./tools/content/blender/vegetation/build-vegetation.ps1 -Species live_oak
#>
param(
    [string]$Species = "tous",
    [int]$Variants = 3,
    [switch]$NoPreview,
    [switch]$NoImpostor
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../../../..")).Path
$blender = if ($env:RACINGGAME_BLENDER) { $env:RACINGGAME_BLENDER } else { "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" }
if (-not (Test-Path $blender)) { Write-Error "Blender introuvable : $blender (variable RACINGGAME_BLENDER)"; exit 2 }
$known = "live_oak", "laurel_oak", "slender_oak", "washingtonia", "sabal"
$list = if ($Species -eq "tous") { $known | Where-Object { Test-Path (Join-Path $PSScriptRoot "species/$_.py") } } else { @($Species) }
Set-Location $root
foreach ($id in $list) {
    $argv = @("-b", "--factory-startup", "--python-exit-code", "1", "--python", "tools/content/blender/vegetation/build.py", "--",
        "--species", $id, "--variants", $Variants, "--out", "src/clients/RacingGame.Client.Godot/vegetation")
    if (-not $NoPreview) { $argv += @("--preview", "artifacts/vegetation") }
    if ($NoImpostor) { $argv += "--no-impostor" }
    $ErrorActionPreference = "Continue"
    & $blender @argv 2>&1 | ForEach-Object { "$_" } | Select-String -Pattern "^\[vegetation\]|Error|Traceback|Exception|^  File" | ForEach-Object { $_.Line }
    $code = $LASTEXITCODE
    $ErrorActionPreference = "Stop"
    if ($code -ne 0) { Write-Host "Echec de la construction de $id (code $code)"; exit $code }
}
