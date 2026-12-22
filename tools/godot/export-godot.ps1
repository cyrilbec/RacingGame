# Exporte le client Godot (preset "Windows Desktop") et copie les donnees de content/ a cote de l'executable.
# Usage : ./tools/godot/export-godot.ps1 [-Output artifacts/export/godot] [-GodotPath <console Godot>]
# Resultat : <Output>/RacingGame.exe (paquet integre) et <Output>/content/{vehicles,stages,surfaces,vegetation} (donnees seulement).
param(
    [string]$Output,
    [string]$GodotPath
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Output) { $Output = Join-Path $root 'artifacts\export\godot' }
if (-not [System.IO.Path]::IsPathRooted($Output)) { $Output = Join-Path $root $Output }
if (-not $GodotPath) {
    $GodotPath = if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { Join-Path $root 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' }
}
if (-not [System.IO.Path]::IsPathRooted($GodotPath)) { $GodotPath = Join-Path $root $GodotPath }
if (-not (Test-Path -LiteralPath $GodotPath)) { Write-Error "Console Godot introuvable : $GodotPath"; exit 1 }

$templates = Join-Path $env:APPDATA 'Godot\export_templates\4.7.2.stable.mono'
if (-not (Test-Path -LiteralPath (Join-Path $templates 'windows_release_x86_64.exe'))) {
    Write-Host "Modeles d'export Godot 4.7.2 .NET absents ($templates)."
    Write-Host "Installation : telecharger Godot_v4.7.2-stable_mono_export_templates.tpz, puis dans l'editeur Projet > Exporter > Gerer les modeles, ou :"
    Write-Host "  Expand-Archive Godot_v4.7.2-stable_mono_export_templates.tpz <dossier>; Move-Item <dossier>\templates '$templates'"
    exit 1
}

$project = Join-Path $root 'src\clients\RacingGame.Client.Godot'
$content = Join-Path $root 'content'
New-Item -ItemType Directory -Force -Path $Output | Out-Null
$exe = Join-Path $Output 'RacingGame.exe'

& $GodotPath --headless --path $project --export-release 'Windows Desktop' $exe
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $exe)) { Write-Error "Export Godot en echec (code $LASTEXITCODE)"; exit 1 }

# Donnees : *.json, *.bin, vehicles/*/audio/* (meme arborescence que content/).
$destContent = Join-Path $Output 'content'
if (Test-Path -LiteralPath $destContent) { Remove-Item -LiteralPath $destContent -Recurse -Force }
$sources = Get-ChildItem -LiteralPath $content -Recurse -File | Where-Object {
    $rel = $_.FullName.Substring($content.Length + 1).Replace('\', '/')
    $_.Extension -in '.json', '.bin' -or $rel -like 'vehicles/*/audio/*'
}
foreach ($f in $sources) {
    $rel = $f.FullName.Substring($content.Length + 1)
    $target = Join-Path $destContent $rel
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    Copy-Item -LiteralPath $f.FullName -Destination $target
}

$missing = @()
foreach ($v in Get-ChildItem -LiteralPath (Join-Path $content 'vehicles') -Directory) {
    if (Test-Path -LiteralPath (Join-Path $v.FullName 'vehicle.json')) { $missing += @("vehicles/$($v.Name)/vehicle.json") | Where-Object { -not (Test-Path -LiteralPath (Join-Path $destContent "vehicles\$($v.Name)\vehicle.json")) } }
}
foreach ($s in Get-ChildItem -LiteralPath (Join-Path $content 'stages') -Directory) {
    if (Test-Path -LiteralPath (Join-Path $s.FullName 'stage.json')) { $missing += @("stages/$($s.Name)/stage.json") | Where-Object { -not (Test-Path -LiteralPath (Join-Path $destContent "stages\$($s.Name)\stage.json")) } }
}
if (-not (Test-Path -LiteralPath (Join-Path $destContent 'surfaces\surfaces.json'))) { $missing += 'surfaces/surfaces.json' }
# Pilote a la limite des IA : lignes des circuits (stages/<id>/ai/*.line.json) et enveloppes des vehicules (vehicles/<id>/ai/*.envelope.json), trouvees par
# AiLineSource et LimitEnvelopeSource dans <exe>/content (HostPaths.ResolveContentRoot). Sans elles le jeu recalcule (minutes) ou garde le pilote historique.
foreach ($f in Get-ChildItem -LiteralPath $content -Recurse -File -Filter '*.json' | Where-Object { $_.Directory.Name -eq 'ai' }) {
    $rel = $f.FullName.Substring($content.Length + 1)
    if (-not (Test-Path -LiteralPath (Join-Path $destContent $rel))) { $missing += $rel.Replace('\', '/') }
}
if ($missing.Count -gt 0) { Write-Error ("Fichiers attendus absents de la sortie : " + ($missing -join ', ')); exit 1 }

Write-Host "Export termine : $exe ($($sources.Count) fichiers de donnees dans $destContent)"
exit 0
