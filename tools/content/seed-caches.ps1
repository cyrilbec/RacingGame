# Amorce les caches d'import d'un worktree depuis le depot principal : cache Godot (.godot, .import non suivis de content/)
# et Content/ du projet Unreal. Copies simples, jamais de liens ; un cache deja present n'est jamais touche.
# Godot revalide chaque source (md5) et Unreal compare les empreintes (tools/unreal/rg_stamp.py) : une copie perimee est
# reimportee. Lance par sync-assets.ps1 dans les worktrees de travail (ni HEAD detache, ni redaction de plan).
# Usage : ./tools/content/seed-caches.ps1 [-Target <worktree>] [-Quiet]
param([string]$Target, [switch]$Quiet)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'AssetStore.psm1') -Force
if (-not $Target) { $Target = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
$context = Get-AssetContext $Target
if (-not $context.IsWorktree) {
    if (-not $Quiet) { Write-Output 'seed-caches : depot principal, rien a amorcer.' }
    exit 0
}
$root = $context.Root
$main = $context.Main

function Copy-Tree([string]$Source, [string]$Destination) {
    & robocopy $Source $Destination /E /MT:16 /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy a echoue ($LASTEXITCODE) : $Source" }
}

# Copie dans un dossier temporaire puis renomme : une copie interrompue ne passe jamais pour un cache present.
function Copy-Cache([string]$Source, [string]$Destination) {
    $partial = "$Destination.seed"
    if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Recurse -Force }
    Copy-Tree $Source $partial
    if (Test-Path -LiteralPath $Destination) { Remove-Item -LiteralPath $Destination -Recurse -Force }
    Move-Item -LiteralPath $partial -Destination $Destination
}

$clock = [Diagnostics.Stopwatch]::StartNew()
$done = @()

# Godot : .godot/imported en dernier, c'est lui qui marque l'amorcage comme fait.
$godot = 'src\clients\RacingGame.Client.Godot\.godot'
$from = Join-Path $main $godot
$to = Join-Path $root $godot
if ((Test-Path -LiteralPath "$from\imported") -and -not (Test-Path -LiteralPath "$to\imported")) {
    New-Item -ItemType Directory -Force -Path $to, "$to\editor" | Out-Null
    $files = @('uid_cache.bin', 'global_script_class_cache.cfg', 'scene_groups_cache.cfg') +
        @(Get-ChildItem -LiteralPath "$from\editor" -Filter 'filesystem_cache*' -File -ErrorAction SilentlyContinue | ForEach-Object { "editor\$($_.Name)" })
    foreach ($file in $files) {
        if ((Test-Path -LiteralPath "$from\$file") -and -not (Test-Path -LiteralPath "$to\$file")) { Copy-Item -LiteralPath "$from\$file" -Destination "$to\$file" }
    }
    if (Test-Path -LiteralPath "$from\shader_cache") { Copy-Tree "$from\shader_cache" "$to\shader_cache" }
    # Reglages d'import non suivis par git (textures a la racine d'une speciale) : sans eux Godot les recree par defaut.
    foreach ($relative in (& git -C $main -c core.quotepath=off ls-files --others --ignored --exclude-standard -- 'content/*.import')) {
        $place = Join-Path $root $relative
        # Seulement a cote d'une source presente dans le worktree.
        if ((Test-Path -LiteralPath ($place -replace '\.import$', '')) -and -not (Test-Path -LiteralPath $place)) {
            Copy-Item -LiteralPath (Join-Path $main $relative) -Destination $place
        }
    }
    Copy-Cache "$from\imported" "$to\imported"
    $done += 'Godot'
}

# Unreal : Generated, Imported (empreintes comprises) et Maps. Binaries et Intermediate viennent du build.
$unreal = 'src\clients\RacingGame.Client.Unreal\Content'
$from = Join-Path $main $unreal
$to = Join-Path $root $unreal
if ((Test-Path -LiteralPath "$from\Maps") -and -not (Test-Path -LiteralPath "$to\Maps") -and -not (Test-Path -LiteralPath "$to\Imported")) {
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    # Maps en dernier : c'est lui qui marque l'amorcage comme fait.
    foreach ($name in 'Generated', 'Imported', 'Maps') {
        if (Test-Path -LiteralPath "$from\$name") { Copy-Cache "$from\$name" "$to\$name" }
    }
    $done += 'Unreal'
}

if ($done) { Write-Output ("seed-caches : {0} copie(s) depuis le depot principal en {1:N0} s dans {2}." -f ($done -join ' et '), $clock.Elapsed.TotalSeconds, $root) }
elseif (-not $Quiet) { Write-Output "seed-caches : rien a copier dans $root." }
exit 0
