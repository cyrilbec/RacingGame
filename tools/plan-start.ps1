# Prepare un worktree de plan et ouvre son launcher.
# Usage : ./tools/plan-start.ps1 -Name <chantier> [-From <ref distante>] [-NoLaunch]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[a-z0-9]+(?:-[a-z0-9]+)*$')][string]$Name,
    [string]$From,
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$branch = "feature/$Name"
$remoteBranch = "origin/$branch"
$defaultBase = 'origin/main'
$fetch = @(& git -C $root fetch origin 2>&1)
if ($LASTEXITCODE -ne 0) { $fetch | ForEach-Object { Write-Output $_ }; throw 'Fetch de origin échoué ; aucun slot n’a été modifié.' }
& git -C $root show-ref --verify --quiet "refs/remotes/$remoteBranch"
$remoteBranchExists = $LASTEXITCODE -eq 0
$startPoint = if ($From) { $From } elseif ($remoteBranchExists) { $remoteBranch } else { $defaultBase }
$slotScript = Join-Path $PSScriptRoot 'worktree-slot.ps1'
$slotOutput = @(& powershell -NoProfile -ExecutionPolicy Bypass -File $slotScript -Branch $branch -From $startPoint)
if ($LASTEXITCODE -ne 0) { throw "Impossible de prendre un slot pour $branch." }
$slotLine = $slotOutput | Where-Object { $_ -like 'SLOT *' } | Select-Object -Last 1
if (-not $slotLine) { throw 'Le script de slot n’a pas indiqué le chemin du worktree.' }
$slot = $slotLine.Substring(5).Trim()
if (-not (Test-Path -LiteralPath (Join-Path $slot '.git'))) { throw "Worktree introuvable : $slot" }

# Si la branche existe aussi sur origin, avance la branche locale uniquement par fast-forward.
& git -C $slot show-ref --verify --quiet "refs/remotes/$remoteBranch"
if ($LASTEXITCODE -eq 0) {
    $changes = @(& git -C $slot status --porcelain --untracked-files=no)
    if ($LASTEXITCODE -ne 0) { throw "Impossible de vérifier l’état de $slot." }
    if ($changes.Count -gt 0) { throw "La branche distante existe, mais $slot contient des modifications suivies ; commit ou stash avant la mise à jour." }
    & git -C $slot merge --ff-only $remoteBranch
    if ($LASTEXITCODE -ne 0) { throw "Impossible d’avancer la branche locale sans conflit sur $remoteBranch ; aucune fusion automatique effectuée." }
}

$seed = Join-Path $PSScriptRoot 'content\seed-caches.ps1'
$seedOutput = @(& powershell -NoProfile -ExecutionPolicy Bypass -File $seed -Target $slot 2>&1)
if ($LASTEXITCODE -ne 0) {
    $seedOutput | ForEach-Object { Write-Output $_ }
    throw "Amorçage des caches échoué dans $slot."
}
$sync = Join-Path $PSScriptRoot 'content\sync-assets.ps1'
$syncOutput = @(& powershell -NoProfile -ExecutionPolicy Bypass -File $sync -Target $slot -Check 2>&1)
if ($LASTEXITCODE -ne 0) {
    $syncOutput | ForEach-Object { Write-Output $_ }
    throw "Ressources absentes ou périmées dans $slot."
}

if ($NoLaunch) { Write-Output "Plan prêt : $slot [$branch]"; exit 0 }
$launcher = Join-Path $slot 'tools\launcher\run.ps1'
if (-not (Test-Path -LiteralPath $launcher)) { throw "Script launcher absent : $launcher" }
$launcherArg = '"' + $launcher.Replace('"', '\"') + '"'
$process = Start-Process -FilePath 'powershell.exe' -WorkingDirectory $slot -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $launcherArg) -PassThru
Write-Output "Plan prêt : $slot [$branch] ; launcher PID $($process.Id)."
