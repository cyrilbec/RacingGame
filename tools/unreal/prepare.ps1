# Prépare le client Unreal d'un dépôt ou d'un worktree pour un essai en jeu : hôte natif, build, matériaux,
# puis import de chaque voiture et de chaque spéciale de content/ absente de Content/ (non versionné, propre à chaque worktree).
# -Check : liste ce qui manque sans rien construire (code 1 s'il manque quelque chose). -Force : réimporte tout.
param([switch]$Check, [switch]$Force)
$ErrorActionPreference = 'Stop'
$depot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$projet = Join-Path $depot 'src\clients\RacingGame.Client.Unreal'

function Get-Ids([string]$dossier, [string]$definition) {
    Get-ChildItem -LiteralPath (Join-Path $depot "content\$dossier") -Directory |
        Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName $definition) } |
        ForEach-Object { $_.Name }
}

# Nom de carte : premier mot de l'identifiant, initiale en capitale (règle de import_content.py et RacingGameMode.cpp).
function Test-Stage([string]$id) {
    $mot = $id.Split('_')[0]
    Test-Path -LiteralPath (Join-Path $projet ('Content\Maps\' + $mot.Substring(0, 1).ToUpper() + $mot.Substring(1).ToLower() + '.umap'))
}

function Test-Vehicle([string]$id) {
    $nodes = Join-Path $projet "Content\Imported\Vehicles\$id\nodes.json"
    # "format" : NODES_FORMAT de import_content.py ; un import plus ancien (sans maillages de degats) est a refaire.
    (Test-Path -LiteralPath $nodes) -and [bool](Select-String -LiteralPath $nodes -Pattern '"format": 2,' -Quiet)
}

$stages = @(Get-Ids 'stages' 'stage.json')
$vehicles = @(Get-Ids 'vehicles' 'vehicle.json')
if (-not $stages -or -not $vehicles) { Write-Output 'content/ : aucune spéciale ou aucune voiture trouvée.'; exit 1 }
$stagesAbsentes = @($stages | Where-Object { $Force -or -not (Test-Stage $_) })
$voituresAbsentes = @($vehicles | Where-Object { $Force -or -not (Test-Vehicle $_) })

if ($Check) {
    Write-Output "Spéciales à importer : $(if ($stagesAbsentes) { $stagesAbsentes -join ', ' } else { 'aucune' })"
    Write-Output "Voitures à importer : $(if ($voituresAbsentes) { $voituresAbsentes -join ', ' } else { 'aucune' })"
    if ($stagesAbsentes -or $voituresAbsentes) { exit 1 }
    exit 0
}

function Invoke-Step([string]$script, [hashtable]$parametres = @{}) {
    Write-Output "== $script $($parametres.Values -join ' ')"
    $global:LASTEXITCODE = 0
    & (Join-Path $depot $script) @parametres
    if ($LASTEXITCODE -ne 0) { Write-Output "Échec : $script (code $LASTEXITCODE)"; exit 1 }
}

Invoke-Step 'tools\native\publish-host.ps1'
Invoke-Step 'tools\unreal\build.ps1'
Invoke-Step 'tools\unreal\build-materials.ps1'

# import-content.ps1 prend une spéciale et une voiture : on les apparie, en répétant la première une fois une liste épuisée.
$passes = [Math]::Max($stagesAbsentes.Count, $voituresAbsentes.Count)
for ($i = 0; $i -lt $passes; $i++) {
    $stage = if ($i -lt $stagesAbsentes.Count) { $stagesAbsentes[$i] } else { $stages[0] }
    $vehicle = if ($i -lt $voituresAbsentes.Count) { $voituresAbsentes[$i] } else { $vehicles[0] }
    Invoke-Step 'tools\unreal\import-content.ps1' @{ Stage = $stage; Vehicle = $vehicle }
}

$restants = @($stages | Where-Object { -not (Test-Stage $_) }) + @($vehicles | Where-Object { -not (Test-Vehicle $_) })
if ($restants) { Write-Output "Toujours absents après import : $($restants -join ', ')"; exit 1 }
Write-Output "Prêt : $($stages.Count) spéciales et $($vehicles.Count) voitures importées."
exit 0
