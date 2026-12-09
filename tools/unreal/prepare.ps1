# Prépare le client Unreal d'un dépôt ou d'un worktree pour un essai en jeu : hôte natif, build, matériaux,
# puis import de chaque voiture et de chaque spéciale de content/ absente de Content/ ou périmée (empreinte, rg_stamp.py).
# Content/ n'est pas versionné ; un worktree neuf le reçoit du dépôt principal (tools/content/seed-caches.ps1).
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

# Imports périmés : empreinte absente ou différente (rg_stamp.py lit la description dans la DLL publiée de l'hôte).
# $null si l'empreinte est incalculable.
function Get-Perimes {
    $lignes = @(& python -I (Join-Path $PSScriptRoot 'rg_stamp.py') check --stage @stages --vehicle @vehicles)
    if ($LASTEXITCODE -ne 0) { return $null }
    return , $lignes
}

function Get-Absents($perimes) {
    $script:stagesAbsentes = @($stages | Where-Object { $Force -or -not (Test-Stage $_) -or $perimes -contains "stage $_" })
    $script:voituresAbsentes = @($vehicles | Where-Object { $Force -or -not (Test-Vehicle $_) -or $perimes -contains "vehicle $_" })
}

if ($Check) {
    $perimes = Get-Perimes
    Get-Absents $perimes
    Write-Output "Spéciales à importer : $(if ($stagesAbsentes) { $stagesAbsentes -join ', ' } else { 'aucune' })"
    Write-Output "Voitures à importer : $(if ($voituresAbsentes) { $voituresAbsentes -join ', ' } else { 'aucune' })"
    if ($null -eq $perimes) { Write-Output 'Fraîcheur des imports non vérifiée (voir ci-dessus) : lancer prepare.ps1 sans -Check.' }
    # Ressources Poly Haven (plan 86) : absentes du magasin ou d'empreinte différente.
    & (Join-Path $PSScriptRoot 'fetch-polyhaven.ps1') -Check
    $polyhavenAbsent = $LASTEXITCODE -ne 0
    if ($stagesAbsentes -or $voituresAbsentes -or $null -eq $perimes -or $polyhavenAbsent) { exit 1 }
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
Invoke-Step 'tools\unreal\fetch-polyhaven.ps1'

# Après la publication de l'hôte : la description entre dans l'empreinte.
$perimes = Get-Perimes
if ($null -eq $perimes) { Write-Output 'Échec : empreintes des imports incalculables.'; exit 1 }
Get-Absents $perimes

# import-content.ps1 importe toujours une spéciale, avec zéro ou plusieurs voitures : chaque spéciale absente une fois,
# toutes les voitures absentes avec la première passe, sans voiture déjà à jour. Aucune spéciale absente : une spéciale
# est quand même réimportée (stages[0]) pour porter les voitures.
$passes = [Math]::Max($stagesAbsentes.Count, 1)
if ($stagesAbsentes.Count -eq 0 -and $voituresAbsentes.Count -eq 0) { $passes = 0 }
for ($i = 0; $i -lt $passes; $i++) {
    $stage = if ($i -lt $stagesAbsentes.Count) { $stagesAbsentes[$i] } else { $stages[0] }
    $vehicle = if ($i -eq 0) { @($voituresAbsentes) } else { @() }
    Invoke-Step 'tools\unreal\import-content.ps1' @{ Stage = $stage; Vehicle = $vehicle }
}

$Force = $false
$perimes = Get-Perimes
Get-Absents $perimes
$restants = @($stagesAbsentes) + @($voituresAbsentes)
if ($restants -or $null -eq $perimes) { Write-Output "Toujours absents ou périmés après import : $($restants -join ', ')"; exit 1 }
Write-Output "Prêt : $($stages.Count) spéciales et $($vehicles.Count) voitures importées."
exit 0
