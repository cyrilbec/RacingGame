<#
.SYNOPSIS
Applique au GLB d'un circuit les détails de bord de piste de son lot (vibreurs), puis recuit TEXCOORD_1 et réimporte dans Godot.

.DESCRIPTION
Chaîne (docs/plans/archives/58-details-bord-piste/contrat-glb.md) : le GLB est d'abord ramené à son état d'origine (roadUvBake et
trackside annulés), les modifications du lot sont appliquées (sauf avec -Restore), puis bake-road-uv.ps1 recuit TEXCOORD_1.
Sans fichier de lot (tools/content/trackside/lots/<id>.json) : code 0, rien n'est modifié.
Deux exécutions donnent le même GLB. -Store est transmis à bake-road-uv.ps1 : dépôt principal seulement, jamais depuis un worktree.

.EXAMPLE
./tools/content/build-trackside.ps1 -Stage sebring
./tools/content/build-trackside.ps1 -Stage sebring -Restore
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Stage,
    [switch]$SkipGodot,
    [switch]$Restore,
    [switch]$Store
)

$ErrorActionPreference = 'Stop'
$invariant = [Globalization.CultureInfo]::InvariantCulture
$repository = [IO.Path]::GetFullPath((Split-Path -Parent (Split-Path -Parent $PSScriptRoot)))
$stageDir = Join-Path $repository "content/stages/$Stage"
$lot = Join-Path $repository "tools/content/trackside/lots/$Stage.json"
$outDir = Join-Path $repository "artifacts/road-uv/$Stage"
$framesPath = Join-Path $outDir 'road_frames.json'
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

if (-not (Test-Path -LiteralPath $lot -PathType Leaf)) { Write-Host "Pas de lot pour $Stage ($lot) : rien à faire."; exit 0 }
if (-not (Test-Path -LiteralPath (Join-Path $stageDir 'stage.json') -PathType Leaf)) { Stop-Echec "stage.json absent : $stageDir" }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$chrono = [Diagnostics.Stopwatch]::StartNew()

# 1. Repères de route (seulement s'ils manquent ; bake-road-uv.ps1 les régénère ensuite).
if (-not (Test-Path -LiteralPath $framesPath -PathType Leaf)) {
    $headlessProject = Join-Path $repository 'src/RacingGame.Physics.Headless'
    $log = Join-Path $outDir 'road-frames.log'
    if ((Invoke-Journal 'dotnet' @('build', $headlessProject, '-c', 'Release', '-v', 'q', '-nologo') $log) -ne 0) { Stop-Echec "compilation du banc headless (journal : $log)" }
    $dll = Join-Path $repository 'src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll'
    $arguments = @($dll, '--vehicles', (Join-Path $repository 'content/vehicles'), '--stages', (Join-Path $repository 'content/stages'), '--road-frames', $Stage, $framesPath)
    if ((Invoke-Journal 'dotnet' $arguments $log) -ne 0) { Stop-Echec "--road-frames (journal : $log)" }
}
$etapes['repères'] = $chrono.Elapsed.TotalSeconds

# 2. Retour à l'état d'origine, puis modifications du lot.
$chrono.Restart()
$log = Join-Path $outDir 'trackside.log'
$arguments = @('-I', (Join-Path $repository 'tools/content/trackside/build_trackside.py'), '--stage', $stageDir, '--lot', $lot, '--frames', $framesPath)
if ($Restore) { $arguments += '--restore' }
$code = Invoke-Journal 'python' $arguments $log
$resume = @(Get-Content -LiteralPath $log -Encoding UTF8)
if ($code -ne 0) { $resume | Select-Object -Last 8 | ForEach-Object { Write-Host $_ }; Stop-Echec "modifications du GLB (code $code, journal : $log)" }
$etapes['modifications'] = $chrono.Elapsed.TotalSeconds

# 3. Cuisson de TEXCOORD_1 sur le GLB modifié, puis import Godot.
$chrono.Restart()
$arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'bake-road-uv.ps1'), '-Stage', $Stage)
if ($SkipGodot) { $arguments += '-SkipGodot' }
if ($Store) { $arguments += '-Store' }
$log = Join-Path $outDir 'build-bake.log'
$code = Invoke-Journal 'powershell' $arguments $log
if ($code -ne 0) { Get-Content -LiteralPath $log -Encoding UTF8 | Select-Object -Last 8 | ForEach-Object { Write-Host $_ }; Stop-Echec "bake-road-uv.ps1 (code $code, journal : $log)" }
$etapes['cuisson + import'] = $chrono.Elapsed.TotalSeconds

$resume | ForEach-Object { Write-Host $_ }
$durees = @($etapes.GetEnumerator() | ForEach-Object { "$($_.Key) " + [string]::Format($invariant, '{0:0.0}', $_.Value) + ' s' })
Write-Host "durées : $($durees -join ', ')"
exit 0
