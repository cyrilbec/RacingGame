# Verifie et valide la fin d'un plan depuis son worktree, sans archiver ni merger.
# Usage : ./tools/plan-finish.ps1 -Plan <NN-nom-du-chantier>
param([Parameter(Mandatory = $true)][ValidatePattern('^\d{2,3}-[a-z0-9]+(?:-[a-z0-9]+)*$')][string]$Plan)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$planDir = Join-Path $root "docs\plans\$Plan"
$index = Join-Path $planDir 'index.md'
if (-not (Test-Path -LiteralPath $index -PathType Leaf)) { throw "Index du plan introuvable : $index" }

$branch = (& git -C $root branch --show-current).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Impossible de lire la branche courante.' }
if ($branch -notlike 'feature/*') { throw "Lancez la finalisation depuis le worktree de la branche feature/<chantier> (branche courante : $branch)." }

$promptLines = @(Get-Content -LiteralPath $index -Encoding UTF8 | Where-Object { $_ -match '^- \[Prompt \d{2,3} .*\]\(prompt-\d{2,3}\.md\) — (À faire|Fait)( — .+)?\s*$' })
if ($promptLines.Count -eq 0) { throw "Aucun prompt au format attendu dans $index." }
$todo = @($promptLines | Where-Object { $_ -match '— À faire(?: —|\s*$)' })
if ($todo.Count -gt 0) {
    Write-Output 'Finalisation refusée : prompts encore à faire :'
    $todo | ForEach-Object { Write-Output $_ }
    exit 1
}

Push-Location $root
try {
    $planCheck = @(& python -I tools/check_plans.py 2>&1)
    if ($LASTEXITCODE -ne 0) {
        $planCheck | ForEach-Object { Write-Output $_ }
        throw 'Le contrôle de structure des plans a échoué.'
    }

    $targeted = @(& powershell -NoProfile -ExecutionPolicy Bypass -File tools/rg-only-from-diff.ps1 -Base main)
    if ($LASTEXITCODE -ne 0) { throw 'Impossible de calculer les scénarios ciblés depuis le diff.' }
    $savedSkip = $env:RG_SKIP
    $env:RG_SKIP = $null
    try {
        $verification = @(& powershell -NoProfile -ExecutionPolicy Bypass -File tools/verify-quick.ps1 2>&1)
        if ($LASTEXITCODE -ne 0) {
            $verification | ForEach-Object { Write-Output $_ }
            throw 'La validation complète a échoué ; consulter artifacts/verification/quick.log.'
        }
    }
    finally { $env:RG_SKIP = $savedSkip }
}
finally { Pop-Location }

$scenarioSummary = $targeted -join ''
Write-Output "Plan validé : $($promptLines.Count) prompts ; scénarios du diff : $scenarioSummary ; validation complète réussie."
Write-Output 'À faire : archiver et commiter le plan, essayer en jeu, fusionner/pousser, puis libérer le slot.'
