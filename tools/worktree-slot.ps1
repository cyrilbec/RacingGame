# Emplacements de travail permanents <depot>-slot1, -slot2... : on change de branche au lieu de creer puis supprimer un
# worktree, donc les caches (.godot, Content/ et Intermediate Unreal, bin/, obj/) restent et tout devient incremental.
# Un emplacement est libre en HEAD detache et sans modification suivie ; un nouveau n'est cree que si aucun ne l'est.
# Usage : ./tools/worktree-slot.ps1 -Branch <branche> [-From <base>]   prend un emplacement ; derniere ligne : SLOT <chemin>
#         ./tools/worktree-slot.ps1 -Release <chemin>                  libere un emplacement (travail commite)
#   -From : base d'une branche nouvelle (defaut main) ; ignore si la branche existe.
param([string]$Branch, [string]$From = 'main', [string]$Release)

# git ecrit sa progression sur stderr : les echecs se lisent au code de retour.
$ErrorActionPreference = 'Continue'
$common = & git -C $PSScriptRoot rev-parse --path-format=absolute --git-common-dir
if ($LASTEXITCODE -ne 0) { Write-Output 'worktree-slot : pas un depot git.'; exit 1 }
$main = (Resolve-Path -LiteralPath (Split-Path -Parent $common)).ProviderPath
$pattern = '^' + [regex]::Escape((Split-Path -Leaf $main)) + '-slot(\d+)$'

function Get-Worktrees {
    $path = $null
    $head = $null
    foreach ($line in @(& git -C $main worktree list --porcelain) + '') {
        if ($line -like 'worktree *') { $path = $line.Substring(9).Replace('/', '\'); $head = $null }
        elseif ($line -like 'branch refs/heads/*') { $head = $line.Substring(18) }
        elseif (-not $line -and $path) {
            [pscustomobject]@{ Path = $path; Branch = $head }
            $path = $null
        }
    }
}

function Get-Changes([string]$tree) { @(& git -C $tree status --porcelain --untracked-files=no) }

if ($Release) {
    if ($Branch) { Write-Output '-Release ne se combine pas avec -Branch.'; exit 1 }
    $full = (Resolve-Path -LiteralPath $Release -ErrorAction Stop).ProviderPath.TrimEnd('\')
    if ((Split-Path -Leaf $full) -notmatch $pattern) { Write-Output "Pas un emplacement : $full (worktree ordinaire : tools/worktree-remove.ps1)."; exit 1 }
    $changes = Get-Changes $full
    # Fichiers non suivis : seuls les produits d'import Godot (.import, .uid, texture extraite avec son .import) sont toleres.
    $changes += @(& git -C $full -c core.quotepath=off ls-files --others --exclude-standard |
        Where-Object { $_ -notlike '*.import' -and $_ -notlike '*.uid' -and -not (Test-Path -LiteralPath (Join-Path $full "$_.import")) } |
        ForEach-Object { "?? $_" })
    if ($changes) {
        Write-Output "Travail non commite, emplacement conserve : $full"
        $changes | Select-Object -First 20
        exit 1
    }
    & git -C $full switch --quiet --detach
    if ($LASTEXITCODE -ne 0) { exit 1 }
    Write-Output "Libre : $full"
    exit 0
}

if (-not $Branch) { Write-Output 'Indiquer -Branch <branche> ou -Release <chemin>.'; exit 1 }

# Un seul preneur a la fois : deux sessions ne doivent pas recevoir le meme emplacement.
$mutex = New-Object Threading.Mutex($false, 'Local\rg-worktree-slot')
try { $null = $mutex.WaitOne() } catch [Threading.AbandonedMutexException] { }
try {
    $trees = @(Get-Worktrees)
    $open = $trees | Where-Object { $_.Branch -eq $Branch } | Select-Object -First 1
    if ($open) {
        Write-Output "Branche deja ouverte, reprise."
        Write-Output "SLOT $($open.Path)"
        exit 0
    }
    & git -C $main show-ref --verify --quiet "refs/heads/$Branch"
    $exists = $LASTEXITCODE -eq 0
    $slots = @($trees | Where-Object { (Split-Path -Leaf $_.Path) -match $pattern } | Sort-Object Path)
    $free = $slots | Where-Object { -not $_.Branch -and -not (Get-Changes $_.Path) } | Select-Object -First 1
    if ($free) {
        $path = $free.Path
        if ($exists) { & git -C $path switch $Branch | Out-Host } else { & git -C $path switch -c $Branch $From | Out-Host }
        if ($LASTEXITCODE -ne 0) { Write-Output "Echec du changement de branche dans $path."; exit 1 }
        # La DLL native est jugee perimee sur les dates des sources : un fichier supprime par le changement de branche ne se voit pas.
        Remove-Item -LiteralPath (Join-Path $path 'artifacts\native\bin\RacingGame.Host.Native.dll') -ErrorAction SilentlyContinue
        # Les ressources hors de git ne sont jamais ecrasees : un ecart laisse par la branche precedente est a regarder.
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $main 'tools\content\sync-assets.ps1') -Target $path -Check | Out-Host
    }
    else {
        $number = 1
        while (Test-Path -LiteralPath "$main-slot$number") { $number++ }
        $path = "$main-slot$number"
        # Le hook post-checkout copie les ressources et amorce les caches.
        if ($exists) { & git -C $main worktree add $path $Branch | Out-Host } else { & git -C $main worktree add $path -b $Branch $From | Out-Host }
        if ($LASTEXITCODE -ne 0) { Write-Output "Echec de la creation de $path."; exit 1 }
    }
    Write-Output "SLOT $path"
    exit 0
}
finally { $mutex.ReleaseMutex() }
