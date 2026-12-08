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
    [switch]$NoImpostor,
    [ValidateSet("leaf", "bare")][string]$State = "leaf"   # bare : variantes nues d'automne/hiver (plan 91), HD feuillues seulement
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../../../..")).Path
$blender = if ($env:RACINGGAME_BLENDER) { $env:RACINGGAME_BLENDER } else { "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" }
if (-not (Test-Path $blender)) { Write-Error "Blender introuvable : $blender (variable RACINGGAME_BLENDER)"; exit 2 }
$known = (Get-Content -Raw -LiteralPath (Join-Path $root "content/vegetation/species.json") | ConvertFrom-Json).species | ForEach-Object { $_.id }
$list = if ($Species -eq "tous") { $known | Where-Object { Test-Path (Join-Path $PSScriptRoot "species/$_.py") } } else { @($Species) }
if ($Species -ne "tous" -and $known -notcontains $Species) { Write-Error "Essence inconnue : $Species (content/vegetation/species.json)"; exit 2 }
Set-Location $root
foreach ($id in $list) {
    $argv = @("-b", "--factory-startup", "--python-exit-code", "1", "--python", "tools/content/blender/vegetation/build.py", "--",
        "--species", $id, "--variants", $Variants, "--out", "content/vegetation")
    if (-not $NoPreview) { $argv += @("--preview", "artifacts/vegetation") }
    if ($NoImpostor) { $argv += "--no-impostor" }
    if ($State -eq "bare") { $argv += @("--state", "bare") }
    $ErrorActionPreference = "Continue"
    & $blender @argv 2>&1 | ForEach-Object { "$_" } | Select-String -Pattern "^\[vegetation\]|Error|Traceback|Exception|^  File" | ForEach-Object { $_.Line }
    $code = $LASTEXITCODE
    $ErrorActionPreference = "Stop"
    if ($code -ne 0) { Write-Host "Echec de la construction de $id (code $code)"; exit $code }
}

# Mipmaps des textures d'arbres : sans eux les arbres lointains scintillent, et Godot les crée sans au premier import.
# Les .import absents (premier import pas encore fait) : relancer ce lanceur après l'import Godot.
$missing = 0
foreach ($id in $list) {
    foreach ($png in Get-ChildItem -LiteralPath (Join-Path $root "content/vegetation/$id") -Filter *.png -File) {
        $import = "$($png.FullName).import"
        if (-not (Test-Path -LiteralPath $import)) { $missing++; continue }
        $text = [IO.File]::ReadAllText($import)
        if ($text -match 'mipmaps/generate=false') { [IO.File]::WriteAllText($import, ($text -replace 'mipmaps/generate=false', 'mipmaps/generate=true')); Write-Host "mipmaps actives : $($png.Name).import ($id)" }
    }
}
if ($missing -gt 0) { Write-Host "$missing texture(s) sans .import : importer dans Godot puis relancer ce lanceur (mipmaps)." }
