<#
.SYNOPSIS
Cuit TEXCOORD_1 (station, décalage de route) dans le GLB d'un circuit : repères, cuisson, rangement, réimport Godot.

.DESCRIPTION
Plan 37, prompt 05 (contrat-uv-route.md, sections 3 et 4). Code 0 seulement si toutes les étapes ont réussi.
Le GLB cuit remplace celui du circuit. sync-assets.ps1 copie le magasin <depot>-ressources vers l'arbre : un GLB cuit seulement
dans l'arbre est signalé DIFFERE. Avec -Store, le GLB cuit est donc aussi rangé dans le magasin (fichier remplacé, jamais écrit en
place : les liens physiques des autres arbres gardent leur ancien contenu). Sans -Store, le magasin n'est pas touché.
import-ac-track.ps1 cuit avant son rangement : le magasin reçoit alors le GLB cuit.

.EXAMPLE
./tools/content/bake-road-uv.ps1 -Stage sebring
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Stage,
    [switch]$SkipGodot,
    [switch]$Store
)

$ErrorActionPreference = 'Stop'
$invariant = [Globalization.CultureInfo]::InvariantCulture
$repository = [IO.Path]::GetFullPath((Split-Path -Parent (Split-Path -Parent $PSScriptRoot)))
$stageDir = Join-Path $repository "content/stages/$Stage"
$outDir = Join-Path $repository "artifacts/road-uv/$Stage"
$framesPath = Join-Path $outDir 'road_frames.json'
$materialsPath = Join-Path $stageDir 'road_materials.json'
$etapes = [ordered]@{}

function Stop-Echec([string]$message) { Write-Host "Échec : $message"; exit 1 }

function Invoke-Journal {
    param([string]$Executable, [string[]]$Arguments, [string]$Log)
    $precedent = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Executable @Arguments *> $Log }
    finally { $ErrorActionPreference = $precedent }
    return $LASTEXITCODE
}

if (-not (Test-Path -LiteralPath (Join-Path $stageDir 'stage.json') -PathType Leaf)) { Stop-Echec "stage.json absent : $stageDir" }
$visual = (Get-Content -LiteralPath (Join-Path $stageDir 'stage.json') -Raw -Encoding UTF8 | ConvertFrom-Json).visual
$glb = Join-Path $stageDir $visual
if (-not (Test-Path -LiteralPath $glb -PathType Leaf)) { Stop-Echec "GLB absent : $glb" }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

# 1. Repères de route.
$chrono = [Diagnostics.Stopwatch]::StartNew()
$headlessProject = Join-Path $repository 'src/RacingGame.Physics.Headless'
$log = Join-Path $outDir 'road-frames.log'
if ((Invoke-Journal 'dotnet' @('build', $headlessProject, '-c', 'Release', '-v', 'q', '-nologo') $log) -ne 0) { Stop-Echec "compilation du banc headless (journal : $log)" }
$dll = Join-Path $repository 'src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll'
$arguments = @($dll, '--vehicles', (Join-Path $repository 'content/vehicles'), '--stages', (Join-Path $repository 'content/stages'), '--road-frames', $Stage, $framesPath)
if ((Invoke-Journal 'dotnet' $arguments $log) -ne 0) { Stop-Echec "--road-frames (journal : $log)" }
$etapes['repères'] = $chrono.Elapsed.TotalSeconds

# 2. Cuisson.
$chrono.Restart()
$log = Join-Path $outDir 'bake.log'
$code = Invoke-Journal 'python' @('-I', (Join-Path $repository 'tools/content/road_uv/bake_road_uv.py'), '--glb', $glb, '--frames', $framesPath, '--materials', $materialsPath) $log
$resume = @(Get-Content -LiteralPath $log -Encoding UTF8)
if ($code -ne 0) { $resume | Select-Object -Last 5 | ForEach-Object { Write-Host $_ }; Stop-Echec "cuisson (code $code, journal : $log)" }
$etapes['cuisson'] = $chrono.Elapsed.TotalSeconds

# 3. Rangement dans le magasin : le GLB cuit doit survivre à sync-assets.ps1.
$chrono.Restart()
if ($Store) {
$common = & git -C $repository rev-parse --path-format=absolute --git-common-dir
if ($LASTEXITCODE -ne 0) { Stop-Echec 'dépôt principal introuvable (git rev-parse)' }
$gitDir = & git -C $repository rev-parse --path-format=absolute --git-dir
$isWorktree = [IO.Path]::GetFullPath($gitDir.Trim()) -ne [IO.Path]::GetFullPath($common.Trim())
$main = Split-Path -Parent ([IO.Path]::GetFullPath($common.Trim()))
$magasin = Join-Path (Split-Path -Parent $main) ((Split-Path -Leaf $main) + '-ressources')
if (-not (Test-Path -LiteralPath $magasin -PathType Container)) { Stop-Echec "magasin de ressources absent : $magasin" }
$kept = Join-Path $magasin $glb.Substring($repository.Length + 1)
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $kept) | Out-Null
if (Test-Path -LiteralPath $kept) { Remove-Item -LiteralPath $kept -Force }
Copy-Item -LiteralPath $glb -Destination $kept
(Get-Item -LiteralPath $kept).LastWriteTimeUtc = (Get-Item -LiteralPath $glb).LastWriteTimeUtc
if (-not $isWorktree) {
    Remove-Item -LiteralPath $glb -Force
    try { New-Item -ItemType HardLink -Path $glb -Target $kept | Out-Null } catch { Copy-Item -LiteralPath $kept -Destination $glb }
}
$log = Join-Path $outDir 'sync.log'
if ((Invoke-Journal 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repository 'tools/content/sync-assets.ps1')) $log) -ne 0) {
    Get-Content -LiteralPath $log | Select-Object -Last 5 | ForEach-Object { Write-Host $_ }
    Stop-Echec "tools/content/sync-assets.ps1 signale un écart après cuisson (journal : $log)"
}
$etapes['rangement'] = $chrono.Elapsed.TotalSeconds
} else { Write-Host 'rangement : ignoré (sans -Store) ; sync-assets.ps1 signalerait DIFFERE tant que le magasin n''a pas le GLB cuit.' }

# 4. Réimport Godot ciblé.
if (-not $SkipGodot) {
    $chrono.Restart()
    $godot = if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { Join-Path $repository 'Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe' }
    if (-not (Test-Path -LiteralPath $godot -PathType Leaf)) { Stop-Echec "Godot introuvable : $godot" }
    $log = Join-Path $outDir 'godot.log'
    $code = Invoke-Journal $godot @('--headless', '--path', (Join-Path $repository 'src/clients/RacingGame.Client.Godot'), '--import') $log
    Select-String -LiteralPath $log -Pattern 'ERROR' | Select-Object -First 10 | ForEach-Object { Write-Host $_.Line }
    if ($code -ne 0) { Stop-Echec "import Godot (code $code, journal : $log)" }
    $etapes['godot'] = $chrono.Elapsed.TotalSeconds
}

$resume | ForEach-Object { Write-Host $_ }
$durees = @($etapes.GetEnumerator() | ForEach-Object { "$($_.Key) " + [string]::Format($invariant, '{0:0.0}', $_.Value) + ' s' })
Write-Host "durées : $($durees -join ', ')"
exit 0
