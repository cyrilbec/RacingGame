<#
.SYNOPSIS
Convertit un mod de circuit Assetto Corsa en package RacingGame : import, contrôles headless, cartes, rangement des ressources.

.DESCRIPTION
Étapes chronométrées, arrêt au premier échec (code 1, message nommant l'étape).
Code 0 seulement si toutes les étapes demandées ont réussi.
Avec -Force, stages/<id> est supprimé avant l'import : ses .glb et textures (copies du magasin) sont remplacés par ceux du nouvel import.
Dans un worktree, le rangement n'ajoute que des fichiers nouveaux au magasin commun : réimporter un circuit déjà rangé se fait depuis le dépôt principal.

.EXAMPLE
./tools/content/assetto_corsa/import-ac-track.ps1 -Track C:\Projets\RacingGame-ressources\ac_tracks\rt_sebring -Layout raceday
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Track,
    [string]$Layout = '',
    [string]$Id,
    [string]$Name,
    [ValidateSet('auto', 'loop', 'point-to-point')][string]$Mode = 'auto',
    [string]$Axis,
    [string]$SurfaceMap,
    [string]$Exclude,
    [string]$VisualKeepPhysical,
    [switch]$FollowSlope,
    [int]$MaxTexture = 0,
    [switch]$SkipMaps,
    [switch]$Force,
    [switch]$ImportGodot
)

$ErrorActionPreference = 'Stop'
$invariant = [Globalization.CultureInfo]::InvariantCulture
$callerDirectory = (Get-Location).ProviderPath

$repository = & git rev-parse --show-toplevel
if ($LASTEXITCODE -ne 0 -or -not $repository) {
    Write-Host 'Échec : le script doit être lancé depuis un dépôt git.'
    exit 1
}
$repository = [IO.Path]::GetFullPath($repository.Trim())
Push-Location $repository

$script:etapes = [ordered]@{}
$script:headlessDll = Join-Path $repository 'src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll'
$script:vehicles = Join-Path $repository 'content/vehicles'
$script:stages = Join-Path $repository 'content/stages'

# Une étape imprime sa durée ; un échec arrête le script avec code 1 en nommant l'étape.
function Invoke-Etape {
    param([string]$Nom, [scriptblock]$Corps)

    $chrono = [Diagnostics.Stopwatch]::StartNew()
    try { & $Corps }
    catch {
        Write-Host "Échec à l'étape « $Nom » : $($_.Exception.Message)"
        exit 1
    }
    $chrono.Stop()
    $secondes = [string]::Format($invariant, '{0:0.0}', $chrono.Elapsed.TotalSeconds)
    $script:etapes[$Nom] = $secondes
    Write-Host "$Nom : $secondes s"
}

# Commande native dont la sortie part dans un journal ; renvoie son code de retour.
function Invoke-Journal {
    param([string]$Executable, [string[]]$Arguments, [string]$Log)

    $precedent = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Executable @Arguments *> $Log }
    finally { $ErrorActionPreference = $precedent }
    return $LASTEXITCODE
}

function Invoke-Headless {
    param([string[]]$Options, [string]$Log)

    $arguments = @($script:headlessDll, '--vehicles', $script:vehicles, '--stages', $script:stages) + $Options
    return Invoke-Journal 'dotnet' $arguments $Log
}

Invoke-Etape 'identifiant' {
    $script:trackFull = [IO.Path]::GetFullPath([IO.Path]::Combine($callerDirectory, $Track))
    if (-not (Test-Path -LiteralPath $trackFull -PathType Container)) { throw "dossier de circuit absent : $trackFull" }
    if ($Id) { $candidate = $Id }
    else {
        $candidate = (Split-Path -Leaf $trackFull).ToLowerInvariant()
        $candidate = [regex]::Replace($candidate, '[^a-z0-9_-]+', '_').Trim('_')
    }
    if ($candidate -cnotmatch '^[a-z0-9_-]+$') { throw "identifiant invalide : « $candidate » (minuscules, chiffres, - et _ seulement)" }
    $script:Id = $candidate
    $script:stageDir = Join-Path $script:stages $candidate
    $script:outDir = Join-Path $repository "artifacts/ac-import/$candidate"
    $script:reportPath = Join-Path $script:outDir 'report.json'
    if ((Test-Path -LiteralPath (Join-Path $script:stageDir 'stage.json') -PathType Leaf) -and -not $Force) {
        throw "stages/$candidate/stage.json existe déjà : relancer avec -Force pour le remplacer"
    }
}

Invoke-Etape 'import' {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    # Avec -Force, stages/<id> disparaît avant l'import : ses fichiers (copies du magasin) sont remplacés par ceux du nouvel import.
    if ($Force -and (Test-Path -LiteralPath $stageDir)) { Remove-Item -LiteralPath $stageDir -Recurse -Force }
    $arguments = @('-I', 'tools/content/assetto_corsa/import_ac_track.py', $trackFull, '--id', $Id,
        '--mode', $Mode, '--max-texture', [string]$MaxTexture, '--report', "artifacts/ac-import/$Id/report.json")
    if ($Layout) { $arguments += @('--layout', $Layout) }
    if ($Name) { $arguments += @('--name', $Name) }
    if ($Axis) { $arguments += @('--axis', [IO.Path]::GetFullPath([IO.Path]::Combine($callerDirectory, $Axis))) }
    if ($SurfaceMap) { $arguments += @('--surface-map', [IO.Path]::GetFullPath([IO.Path]::Combine($callerDirectory, $SurfaceMap))) }
    if ($Exclude) { $arguments += @('--exclude', $Exclude) }
    if ($VisualKeepPhysical) { $arguments += @('--visual-keep-physical', $VisualKeepPhysical) }
    if ($FollowSlope) { $arguments += '--tire-follows-slope' }
    $log = Join-Path $outDir 'import.log'
    if ((Invoke-Journal 'python' $arguments $log) -ne 0) { throw "import_ac_track.py en échec (journal : $log)" }
    Select-String -LiteralPath $log -Pattern '^AVERTISSEMENT' | ForEach-Object { Write-Host $_.Line }
    if (-not (Test-Path -LiteralPath $reportPath -PathType Leaf)) { throw "rapport absent : $reportPath" }
}

Invoke-Etape 'headless' {
    $log = Join-Path $outDir 'build-headless.log'
    if ((Invoke-Journal 'dotnet' @('build', 'src/RacingGame.Physics.Headless', '-c', 'Release', '-v', 'q', '-nologo') $log) -ne 0) {
        throw "compilation du banc headless (journal : $log)"
    }
}

if ($SkipMaps) { Write-Host 'cartes : ignorées (-SkipMaps)' }
else {
    Invoke-Etape 'cartes' {
        foreach ($carte in '--build-drainage-map', '--build-rubber-map') {
            $log = Join-Path $outDir "$($carte.TrimStart('-')).log"
            if ((Invoke-Headless @($carte, '--stage', $Id) $log) -ne 0) {
                throw "$carte en échec (journal : $log). Relancer avec -SkipMaps pour importer sans cartes."
            }
        }
    }
}

Invoke-Etape 'controle' {
    $log = Join-Path $outDir 'controle.log'
    if ((Invoke-Headless @('--stage', $Id) $log) -ne 0) { throw "contrôle headless en échec (journal : $log)" }
}

# TEXCOORD_1 (station, décalage de route) cuit dans le GLB avant son rangement (le magasin reçoit le GLB cuit, que sync-assets.ps1 ne contredit donc pas) ; le réimport Godot suit.
Invoke-Etape 'cuisson' {
    $log = Join-Path $outDir 'cuisson.log'
    $code = Invoke-Journal 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repository 'tools/content/bake-road-uv.ps1'), '-Stage', $Id, '-SkipGodot') $log
    if ($code -ne 0) { throw "tools/content/bake-road-uv.ps1 en échec (journal : $log)" }
    Get-Content -LiteralPath $log -Encoding UTF8 | ForEach-Object { Write-Host $_ }
}

Invoke-Etape 'rangement' {
    Import-Module (Join-Path $repository 'tools/content/AssetStore.psm1') -Force
    $context = Get-AssetContext $repository
    $files = @(Get-ChildItem -LiteralPath $stageDir -Filter '*.glb' -File)
    if ($files.Count -eq 0) { throw "aucun .glb dans stages/$Id" }
    # Textures posées à la racine de la spéciale (hors git comme celles de materials/).
    $files += @(Get-ChildItem -LiteralPath $stageDir -File | Where-Object { $_.Extension -eq '.png' -or $_.Extension -eq '.jpg' })
    $materialsDir = Join-Path $stageDir 'materials'
    if (Test-Path -LiteralPath $materialsDir -PathType Container) {
        $files += @(Get-ChildItem -LiteralPath $materialsDir -File | Where-Object { $_.Extension -eq '.png' -or $_.Extension -eq '.jpg' })
    }
    $paths = @($files | ForEach-Object { $_.FullName })
    # Worktree : rien n'est rangé si un seul fichier remplacerait une version déjà rangée (magasin commun à tous les arbres).
    if ($context.IsWorktree) {
        $taken = @($paths | Where-Object { Test-AssetReplaces $context $_ })
        if ($taken.Count -gt 0) { throw "$($taken.Count) fichier(s) déjà rangé(s) dans une autre version (ex. $($taken[0])) : réimporter depuis le dépôt principal" }
    }
    # Fichier du magasin remplacé, jamais écrit en place (AssetStore.psm1).
    foreach ($path in $paths) { Save-Asset $context $path | Out-Null }

    $log = Join-Path $outDir 'rangement.log'
    $sync = Invoke-Journal 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repository 'tools/content/sync-assets.ps1')) $log
    if ($sync -ne 0) { throw "tools/content/sync-assets.ps1 en échec (journal : $log)" }
    foreach ($path in $paths) {
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "fichier absent après rangement : $path" }
    }
}

if ($ImportGodot) {
    Invoke-Etape 'godot' {
        $godot = if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { Join-Path $repository 'Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe' }
        if (-not (Test-Path -LiteralPath $godot -PathType Leaf)) { throw "Godot introuvable : $godot" }
        $log = Join-Path $outDir 'godot.log'
        $code = Invoke-Journal $godot @('--headless', '--path', (Join-Path $repository 'src/clients/RacingGame.Client.Godot'), '--import') $log
        if (Test-Path -LiteralPath $log) {
            Select-String -LiteralPath $log -Pattern 'ERROR' | Select-Object -First 10 | ForEach-Object { Write-Host $_.Line }
        }
        if ($code -ne 0) { throw "import Godot en échec (code $code, journal : $log)" }
    }
}

# Champ de hauteur des ombres lointaines (Godot avec affichage, après l'import des ressources).
if ($ImportGodot) {
    Invoke-Etape 'Hauteurs' {
        $log = Join-Path $outDir 'hauteurs.log'
        $code = Invoke-Journal 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repository 'tools/godot/bake-far-height.ps1'), '-Stage', $Id) $log
        if ($code -ne 0) { throw "tools/godot/bake-far-height.ps1 en échec (journal : $log)" }
        Select-String -LiteralPath $log -Pattern '^FARHEIGHT ' | Select-Object -First 1 | ForEach-Object { Write-Host $_.Line }
    }
}
else { Write-Host "hauteurs : à cuire après l'import Godot : ./tools/godot/bake-far-height.ps1 -Stage $Id" }

# Résumé, lu dans report.json.
$report = Get-Content -LiteralPath $reportPath -Raw -Encoding UTF8 | ConvertFrom-Json
function Format-Mio([double]$octets) { return [string]::Format($invariant, '{0:0.0}', $octets / 1MB) }
function Format-Metres([double]$metres) { return [string]::Format($invariant, '{0:0.0}', $metres) }

$tailleGlb = 0
$visuel = [IO.Path]::Combine($stageDir, [string]$report.visual)
if (Test-Path -LiteralPath $visuel -PathType Leaf) { $tailleGlb = (Get-Item -LiteralPath $visuel).Length }
$tailleTerrain = 0
$terrain = [IO.Path]::Combine($stageDir, 'terrain.bin')
if (Test-Path -LiteralPath $terrain -PathType Leaf) { $tailleTerrain = (Get-Item -LiteralPath $terrain).Length }
$tailleMateriaux = 0
$materialsDir = Join-Path $stageDir 'materials'
if (Test-Path -LiteralPath $materialsDir -PathType Container) {
    $tailleMateriaux = (Get-ChildItem -LiteralPath $materialsDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
}
$faces = @($report.contactFaces.PSObject.Properties | ForEach-Object { "$($_.Name) $($_.Value)" })
$avertissements = @($report.warnings)
$layoutTexte = if ($report.layout) { $report.layout } else { '(défaut)' }
$durees = @($script:etapes.GetEnumerator() | ForEach-Object { "$($_.Key) $($_.Value) s" })

Write-Host "Résumé : $($report.id)"
Write-Host "layout : $layoutTexte ; mode : $($report.mode)"
Write-Host "longueur de route : $(Format-Metres $report.routeLengthMeters) m"
Write-Host "faces par matériau : $($faces -join ', ')"
Write-Host "boîtes : $($report.obstacles)"
Write-Host "avertissements : $($avertissements.Count)"
$avertissements | Select-Object -First 5 | ForEach-Object { Write-Host "  - $_" }
Write-Host "tailles : GLB $(Format-Mio $tailleGlb) Mio, terrain.bin $(Format-Mio $tailleTerrain) Mio, materials $(Format-Mio $tailleMateriaux) Mio"
Write-Host "durées : $($durees -join ', ')"
Write-Host "rapport : $reportPath"
Write-Host 'Rappel : essai en jeu avant livraison.'
