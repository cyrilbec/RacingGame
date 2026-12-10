# Repere les worktrees inutilises ; -Purge supprime tout worktree secondaire, meme sale ou non fusionne.
# Usage : ./tools/worktree-cleanup.ps1 [-Remove] [-All] [-Purge]
# -Purge exige une confirmation globale et supprime aussi les fichiers staged, non staged et non suivis.
param([switch]$Remove, [switch]$All, [switch]$Purge)

$ErrorActionPreference = 'Stop'
$common = & git -C $PSScriptRoot rev-parse --path-format=absolute --git-common-dir
if ($LASTEXITCODE -ne 0) { throw 'Pas dans un depot git.' }
$main = (Resolve-Path -LiteralPath (Split-Path -Parent $common)).ProviderPath
$current = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
$currentTop = (& git -C $current rev-parse --show-toplevel 2>$null)
if ($LASTEXITCODE -ne 0) { throw 'Impossible de determiner le worktree courant.' }
$currentTop = (Resolve-Path -LiteralPath $currentTop).ProviderPath.TrimEnd('\')

$merged = @(& git -C $main branch --merged main --format='%(refname:short)')
if ($LASTEXITCODE -ne 0) { throw 'Impossible de lire les branches fusionnees dans main.' }
$trees = @(& git -C $main worktree list --porcelain)
if ($LASTEXITCODE -ne 0) { throw 'Impossible de lire la liste des worktrees.' }

$entries = [Collections.Generic.List[object]]::new()
$entry = $null
foreach ($line in $trees) {
    if ($line -like 'worktree *') {
        if ($entry -and $entry.Path) { $entries.Add($entry) }
        $entry = [pscustomobject]@{ Path = $line.Substring(9).Replace('/', '\'); Branch = $null }
    } elseif ($entry -and $line -like 'branch refs/heads/*') {
        $entry.Branch = $line.Substring(18)
    } elseif (-not $line -and $entry) {
        if ($entry.Path) { $entries.Add($entry) }
        $entry = $null
    }
}
if ($entry -and $entry.Path) { $entries.Add($entry) }

$candidates = foreach ($tree in $entries) {
    if (-not $tree -or -not $tree.Path) { continue }
    $path = $tree.Path.TrimEnd('\')
    if ([string]::Equals($path, $currentTop, [StringComparison]::OrdinalIgnoreCase) -or
        [string]::Equals($path, $main.TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)) { continue }
    if (-not (Test-Path -LiteralPath $path)) { continue }
    if ($Purge) {
        [pscustomobject]@{ Path = $path; Branch = $(if ($tree.Branch) { $tree.Branch } else { '(detached HEAD)' }) }
        continue
    }
    if (-not $tree.Branch -or $tree.Branch -notin $merged) { continue }
    $changes = @(& git -C $path -c "safe.directory=$path" status --porcelain --untracked-files=all)
    if ($LASTEXITCODE -ne 0) { Write-Warning "Statut illisible, conserve : $path"; continue }
    if ($changes.Count -gt 0) { Write-Output "Conserve (travail present) : $path [$($tree.Branch)]"; continue }
    [pscustomobject]@{ Path = $path; Branch = $tree.Branch }
}
$candidates = @($candidates | Where-Object { $_.Path -and $_.Branch })

if ($All) { $Remove = $true }
if (-not $candidates) { Write-Output 'Aucun worktree candidat.'; exit 0 }
if ($Purge) {
    $candidates | ForEach-Object { Write-Output "A PURGER : $($_.Path) [$($_.Branch)]" }
    Write-Warning 'La purge efface les worktrees secondaires et tous leurs fichiers, y compris les changements staged/non staged et les fichiers non suivis.'
    $answer = Read-Host "Confirmer la suppression definitive des $($candidates.Count) dossiers ? Taper PURGER"
    if ($answer -cne 'PURGER') { Write-Output 'Purge annulee.'; exit 0 }
    foreach ($candidate in $candidates) {
        & (Join-Path $PSScriptRoot 'worktree-remove.ps1') -Path $candidate.Path -Force
        if ($LASTEXITCODE -ne 0) { Write-Warning "Suppression echouee : $($candidate.Path)" }
    }
    exit 0
}
if ($All) {
    $candidates | ForEach-Object { Write-Output "Candidat : $($_.Path) [$($_.Branch)]" }
    $answer = Read-Host "Supprimer les $($candidates.Count) worktrees candidats et leurs caches ? (o/N)"
    if ($answer -notin @('o', 'O', 'oui', 'Oui', 'OUI')) { Write-Output 'Suppression globale annulee.'; exit 0 }
    foreach ($candidate in $candidates) {
        & (Join-Path $PSScriptRoot 'worktree-remove.ps1') -Path $candidate.Path
        if ($LASTEXITCODE -ne 0) { Write-Warning "Suppression echouee : $($candidate.Path)" }
    }
    exit 0
}
foreach ($candidate in $candidates) {
    Write-Output "Candidat : $($candidate.Path) [$($candidate.Branch)]"
    if (-not $Remove) { continue }
    $answer = Read-Host 'Supprimer ce worktree et ses caches ? (o/N)'
    if ($answer -notin @('o', 'O', 'oui', 'Oui', 'OUI')) { continue }
    & (Join-Path $PSScriptRoot 'worktree-remove.ps1') -Path $candidate.Path
    if ($LASTEXITCODE -ne 0) { Write-Warning "Suppression echouee : $($candidate.Path)" }
}
