<#
.SYNOPSIS
Convertit un mod de circuit Assetto Corsa en package RacingGame : import, contrôles headless, cartes, rangement des ressources.

.DESCRIPTION
Étapes chronométrées, arrêt au premier échec (code 1, message nommant l'étape).
Code 0 seulement si toutes les étapes demandées ont réussi.
Avec -Force, stages/<id> est supprimé avant l'import : ses .glb et textures (copies du magasin) sont remplacés par ceux du nouvel import.
materials_look.json, vegetation.json et les .import sont conservés.
Avec -Recipe, les paramètres absents de la ligne de commande viennent de la recette (recipes/<id>.json).
Avec -NoStore, rien n'est rangé dans le magasin : un circuit en cours de mise au point se réimporte autant qu'il faut, puis se range
une fois par tools/content/store-stage.ps1.
Avec -Contact, essai rapide sans textures dans artifacts/ac-essai/<id>/stages/<id> (remplacé à chaque fois), import seul : à contrôler
par validate-ac-track.ps1 -Stages artifacts/ac-essai/<id>/stages -Phase contact. content/stages n'est pas touché.
Dans un worktree, le rangement n'ajoute que des fichiers nouveaux au magasin commun : réimporter un circuit déjà rangé se fait depuis le dépôt principal.

.EXAMPLE
./tools/content/assetto_corsa/import-ac-track.ps1 -Track C:\Projets\RacingGame-ressources\ac_tracks\rt_sebring -Layout raceday

.EXAMPLE
./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe daytona -Force -NoStore -ImportGodot

.EXAMPLE
./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe daytona -Contact
#>
[CmdletBinding()]
param(
    [string]$Track,
    [string]$Recipe,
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
    [switch]$NoStore,
    [switch]$Contact,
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
Import-Module (Join-Path $repository 'tools/content/AssetStore.psm1') -Force

# Recette : identifiant (recipes/<id>.json) ou chemin. Un paramètre donné sur la ligne de commande l'emporte.
$vegetation = ''
$trackside = ''
if ($Recipe) {
    $toolDir = Join-Path $repository 'tools/content/assetto_corsa'
    $recipePath = if ($Recipe -match '^[a-z0-9_-]+$') { Join-Path $toolDir "recipes/$Recipe.json" } else { [IO.Path]::GetFullPath([IO.Path]::Combine($callerDirectory, $Recipe)) }
    if (-not (Test-Path -LiteralPath $recipePath -PathType Leaf)) { Write-Host "Échec : recette absente : $recipePath"; exit 1 }
    $data = Get-Content -LiteralPath $recipePath -Raw -Encoding UTF8 | ConvertFrom-Json
    if (-not $PSBoundParameters.ContainsKey('Track')) {
        $Track = if ([IO.Path]::IsPathRooted($data.track)) { $data.track } else { Join-Path (Get-AssetContext $repository).Store "ac_tracks/$($data.track)" }
    }
    foreach ($pair in @{ Layout = 'layout'; Id = 'id'; Name = 'name'; Mode = 'mode'; Exclude = 'exclude'; VisualKeepPhysical = 'visualKeepPhysical'; MaxTexture = 'maxTexture' }.GetEnumerator()) {
        if (-not $PSBoundParameters.ContainsKey($pair.Key) -and $data.($pair.Value)) { Set-Variable -Name $pair.Key -Value $data.($pair.Value) }
    }
    if (-not $PSBoundParameters.ContainsKey('SurfaceMap') -and $data.surfaceMap) { $SurfaceMap = Join-Path $toolDir $data.surfaceMap }
    if (-not $PSBoundParameters.ContainsKey('FollowSlope')) { $FollowSlope = [bool]$data.followSlope }
    if ($data.vegetation) { $vegetation = Join-Path $toolDir $data.vegetation }
    if ($data.trackside) { $trackside = Join-Path $toolDir $data.trackside }
}
if (-not $Track) { Write-Host 'Échec : -Track ou -Recipe est obligatoire.'; exit 1 }

$script:etapes = [ordered]@{}
$script:headlessDll = Join-Path $repository 'src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll'
$script:devToolsDll = Join-Path $repository 'src/RacingGame.DevTools/bin/Release/net10.0/RacingGame.DevTools.dll'
$script:vehicles = Join-Path $repository 'content/vehicles'
$script:stages = Join-Path $repository 'content/stages'

# PowerShell n'attend pas l'exécutable graphique de Godot (étape « réussie » sans rien faire) : la console voisine est prise.
function Resolve-ConsoleGodot([string]$Path) {
    $console = $Path -replace '(?<!_console)\.exe$', '_console.exe'
    if (Test-Path -LiteralPath $console -PathType Leaf) { return $console }
    return $Path
}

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

function Invoke-DevTools {
    param([string[]]$Options, [string]$Log)

    $arguments = @($script:devToolsDll, '--vehicles', $script:vehicles, '--stages', $script:stages) + $Options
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
    if ($Contact) {
        $script:outDir = Join-Path $repository "artifacts/ac-essai/$candidate"
        $script:stageDir = Join-Path $script:outDir "stages/$candidate"
    }
    $script:reportPath = Join-Path $script:outDir 'report.json'
    if (-not $Contact -and (Test-Path -LiteralPath (Join-Path $script:stageDir 'stage.json') -PathType Leaf) -and -not $Force) {
        throw "stages/$candidate/stage.json existe déjà : relancer avec -Force pour le remplacer"
    }
}

Invoke-Etape 'import' {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
    # Avec -Force, stages/<id> disparaît avant l'import : ses fichiers (copies du magasin) sont remplacés par ceux du nouvel import.
    # Les fichiers écrits à la main ou suivis par git que l'import ne refait pas sont mis de côté puis remis.
    $script:kept = Join-Path $outDir 'conserves'
    if ($Force -and -not $Contact -and (Test-Path -LiteralPath $stageDir)) {
        $keep = @(Get-ChildItem -LiteralPath $stageDir -Recurse -File | Where-Object { $_.Name -eq 'materials_look.json' -or $_.Name -eq 'vegetation.json' -or $_.Name -eq 'kerbs.json' -or $_.Name -eq 'trackside.json' -or $_.Extension -eq '.import' })
        if (Test-Path -LiteralPath $kept) { Remove-Item -LiteralPath $kept -Recurse -Force }
        foreach ($file in $keep) {
            $target = Join-Path $kept $file.FullName.Substring($stageDir.Length + 1)
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $target
        }
        Remove-Item -LiteralPath $stageDir -Recurse -Force
    }
    $arguments = @('-I', 'tools/content/assetto_corsa/import_ac_track.py', $trackFull, '--id', $Id,
        '--mode', $Mode, '--max-texture', [string]$MaxTexture, '--report', $reportPath)
    if ($Contact) {
        if (Test-Path -LiteralPath $stageDir) { Remove-Item -LiteralPath $stageDir -Recurse -Force }
        $arguments += @('--output', $stageDir, '--no-textures')
    }
    if ($Layout) { $arguments += @('--layout', $Layout) }
    if ($Name) { $arguments += @('--name', $Name) }
    if ($Axis) { $arguments += @('--axis', [IO.Path]::GetFullPath([IO.Path]::Combine($callerDirectory, $Axis))) }
    if ($SurfaceMap) { $arguments += @('--surface-map', [IO.Path]::GetFullPath([IO.Path]::Combine($callerDirectory, $SurfaceMap))) }
    if ($Exclude) { $arguments += @('--exclude', $Exclude) }
    if ($VisualKeepPhysical) { $arguments += @('--visual-keep-physical', $VisualKeepPhysical) }
    if ($FollowSlope) { $arguments += '--tire-follows-slope' }
    $log = Join-Path $outDir 'import.log'
    if ((Invoke-Journal 'python' $arguments $log) -ne 0) { throw "import_ac_track.py en échec (journal : $log)" }
    if ($Force -and -not $Contact -and (Test-Path -LiteralPath $kept)) { Copy-Item -Path (Join-Path $kept '*') -Destination $stageDir -Recurse -Force }
    Select-String -LiteralPath $log -Pattern '^AVERTISSEMENT' | ForEach-Object { Write-Host $_.Line }
    if (-not (Test-Path -LiteralPath $reportPath -PathType Leaf)) { throw "rapport absent : $reportPath" }
}

if ($Contact) {
    Write-Host "essai de contact : ./tools/content/assetto_corsa/validate-ac-track.ps1 -Stage $Id -Stages artifacts/ac-essai/$Id/stages -Phase contact"
    exit 0
}

Invoke-Etape 'headless' {
    $log = Join-Path $outDir 'build-headless.log'
    if ((Invoke-Journal 'dotnet' @('build', 'src/RacingGame.Physics.Headless', '-c', 'Release', '-v', 'q', '-nologo') $log) -ne 0) {
        throw "compilation du banc headless (journal : $log)"
    }
    $log = Join-Path $outDir 'build-devtools.log'
    if ((Invoke-Journal 'dotnet' @('build', 'src/RacingGame.DevTools', '-c', 'Release', '-v', 'q', '-nologo') $log) -ne 0) {
        throw "compilation des outils (journal : $log)"
    }
}

if ($SkipMaps) { Write-Host 'cartes : ignorées (-SkipMaps)' }
else {
    Invoke-Etape 'cartes' {
        foreach ($carte in '--build-drainage-map', '--build-rubber-map') {
            $log = Join-Path $outDir "$($carte.TrimStart('-')).log"
            if ((Invoke-DevTools @($carte, '--stage', $Id) $log) -ne 0) {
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
# Bord de piste : vibreurs (build_kerbs.py, relevé sur le GLB d'origine) puis objets du lot (build-trackside.ps1, sans cuisson Godot : la cuisson suit).
# Les repères de route sont refaits à chaque import (le tracé peut avoir changé), le headless est déjà compilé à l'étape précédente.
if ($trackside) {
    Invoke-Etape 'bord' {
        $frames = Join-Path $repository "artifacts/road-uv/$Id/road_frames.json"
        $log = Join-Path $outDir 'bord-frames.log'
        if ((Invoke-Journal 'dotnet' @($devToolsDll, '--vehicles', $vehicles, '--stages', $stages, '--road-frames', $Id, $frames) $log) -ne 0) { throw "--road-frames en échec (journal : $log)" }
        $log = Join-Path $outDir 'bord-kerbs.log'
        if ((Invoke-Journal 'python' @('-I', 'tools/content/trackside/build_kerbs.py', '--stage', "content/stages/$Id", '--lot', $trackside, '--frames', $frames) $log) -ne 0) { throw "build_kerbs.py en échec (journal : $log)" }
        $log = Join-Path $outDir 'bord-trackside.log'
        if ((Invoke-Journal 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repository 'tools/content/build-trackside.ps1'), '-Stage', $Id, '-SkipGodot') $log) -ne 0) { throw "build-trackside.ps1 en échec (journal : $log)" }
    }
}

# Champ acoustique (acoustics.json/.bin) : après le GLB et le bord de piste (trackside.json, dressing.json), sans cuisson Godot.
Invoke-Etape 'acoustique' {
    $log = Join-Path $outDir 'acoustique.log'
    $code = Invoke-Journal 'python' @('-I', 'tools/content/acoustics/bake_acoustics.py', "content/stages/$Id") $log
    if ($code -ne 0) { throw "bake_acoustics.py en échec (journal : $log)" }
    Get-Content -LiteralPath $log -Encoding UTF8 | ForEach-Object { Write-Host $_ }
}

Invoke-Etape 'cuisson' {
    $log = Join-Path $outDir 'cuisson.log'
    $code = Invoke-Journal 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repository 'tools/content/bake-road-uv.ps1'), '-Stage', $Id, '-SkipGodot') $log
    if ($code -ne 0) { throw "tools/content/bake-road-uv.ps1 en échec (journal : $log)" }
    Get-Content -LiteralPath $log -Encoding UTF8 | ForEach-Object { Write-Host $_ }
}

# Arbres 3D déclarés par la recette : vegetation.json est refait sur le GLB de cet import.
if ($vegetation) {
    Invoke-Etape 'arbres' {
        $log = Join-Path $outDir 'arbres.log'
        if ((Invoke-Journal 'python' @('-I', 'tools/content/assetto_corsa/extract_card_trees.py', '--stage', "content/stages/$Id", '--config', $vegetation) $log) -ne 0) {
            throw "extract_card_trees.py en échec (journal : $log)"
        }
    }
}

if ($NoStore) { Write-Host "rangement : ignoré (-NoStore) ; à faire une fois au point : ./tools/content/store-stage.ps1 -Stage $Id" }
else {
    Invoke-Etape 'rangement' {
        $context = Get-AssetContext $repository
        $paths = @(Save-StageAssets $context $stageDir)
        $log = Join-Path $outDir 'rangement.log'
        $sync = Invoke-Journal 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repository 'tools/content/sync-assets.ps1')) $log
        if ($sync -ne 0) { throw "tools/content/sync-assets.ps1 en échec (journal : $log)" }
        foreach ($path in $paths) {
            if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "fichier absent après rangement : $path" }
        }
    }
}

if ($ImportGodot) {
    Invoke-Etape 'godot' {
        $godot = if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { Join-Path $repository 'Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe' }
        if (-not (Test-Path -LiteralPath $godot -PathType Leaf)) { throw "Godot introuvable : $godot" }
        $godot = Resolve-ConsoleGodot $godot
        $log = Join-Path $outDir 'godot.log'
        $code = Invoke-Journal $godot @('--headless', '--path', (Join-Path $repository 'src/clients/RacingGame.Client.Godot'), '--import') $log
        if (Test-Path -LiteralPath $log) {
            Select-String -LiteralPath $log -Pattern 'ERROR' | Select-Object -First 10 | ForEach-Object { Write-Host $_.Line }
        }
        if ($code -ne 0) { throw "import Godot en échec (code $code, journal : $log)" }
        # Le premier import crée les .import des textures (sans compression GPU) : réglage, puis second import.
        & (Join-Path $repository 'tools/content/set-stage-texture-import.ps1') -Stage $Id -Gpu -Mipmaps
        $code = Invoke-Journal $godot @('--headless', '--path', (Join-Path $repository 'src/clients/RacingGame.Client.Godot'), '--import') (Join-Path $outDir 'godot-textures.log')
        if ($code -ne 0) { throw "réimport des textures en échec (code $code, journal : $outDir\godot-textures.log)" }
    }
}

# Champ de hauteur des ombres lointaines (Godot avec affichage, après l'import des ressources).
if ($ImportGodot) {
    Invoke-Etape 'Hauteurs' {
        $godot = Resolve-ConsoleGodot $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { Join-Path $repository 'Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe' })
        $log = Join-Path $outDir 'hauteurs.log'
        $code = Invoke-Journal 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repository 'tools/godot/bake-far-height.ps1'), '-Stage', $Id, '-GodotPath', $godot) $log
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
