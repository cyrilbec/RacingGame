<#
.SYNOPSIS
  Construit la bibliothèque d'objets de bord de piste (Blender sans interface) : GLB, textures, assets.json, SOURCES.md, planche.
.EXAMPLE
  ./tools/content/blender/trackside/build-trackside-library.ps1 -NoPreview
#>
param(
    [switch]$NoPreview
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../../../..")).Path
$blender = if ($env:RACINGGAME_BLENDER) { $env:RACINGGAME_BLENDER } else { "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" }
if (-not (Test-Path $blender)) { Write-Error "Blender introuvable : $blender (variable RACINGGAME_BLENDER)"; exit 2 }
Set-Location $root
$ErrorActionPreference = "Continue"
$code = 0
# build.py d'abord (réécrit assets.json et SOURCES.md), hotel.py, ambiance.py, people.py puis furniture.py ensuite (y ajoutent leurs objets).
foreach ($script in @("build.py", "hotel.py", "ambiance.py", "people.py", "furniture.py", "horizon.py", "wallfoot.py")) {
    $argv = @("-b", "--factory-startup", "--python-exit-code", "1", "--python", "tools/content/blender/trackside/$script", "--", "--out", "content/trackside")
    if (-not $NoPreview) { $argv += @("--preview", "captures") }
    & $blender @argv 2>&1 | ForEach-Object { "$_" } | Select-String -Pattern "^\[trackside\]|Error|Traceback|Exception|^  File" | ForEach-Object { $_.Line }
    if ($LASTEXITCODE -ne 0) { $code = $LASTEXITCODE; break }
}
$ErrorActionPreference = "Stop"
if ($code -ne 0) { Write-Host "Echec de la construction (code $code)"; exit $code }

# Mipmaps des textures : sans eux les objets lointains scintillent, et Godot les crée sans au premier import.
$missing = 0
foreach ($png in Get-ChildItem -LiteralPath (Join-Path $root "content/trackside") -Filter *.png -File -Recurse) {
    $import = "$($png.FullName).import"
    if (-not (Test-Path -LiteralPath $import)) { $missing++; continue }
    $text = [IO.File]::ReadAllText($import)
    if ($text -match 'mipmaps/generate=false') { [IO.File]::WriteAllText($import, ($text -replace 'mipmaps/generate=false', 'mipmaps/generate=true')); Write-Host "mipmaps actives : $($png.Name).import" }
}
if ($missing -gt 0) { Write-Host "$missing texture(s) sans .import : importer dans Godot puis relancer ce lanceur (mipmaps)." }
