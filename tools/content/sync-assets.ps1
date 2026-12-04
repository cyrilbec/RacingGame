# Ressources lourdes (modeles .glb, banques FMOD .bank, ciel .hdr, DLL FMOD) et Godot (Godot_exe/) : hors de git,
# rangees dans <depot>-ressources, dossier voisin du depot principal et hors de tout arbre de travail, sous le meme
# chemin relatif que dans le depot. Seuls src/, content/, fmod/ et Godot_exe/ y sont repris : le reste (_archive, sources
# Blender) n'est jamais relie ni copie.
# Depot principal : liens physiques (aucune copie sur le meme volume ; copie simple sinon).
# Worktree : vraies copies (un export fait dans le worktree n'y ecrase rien) ; -Collect y est refuse.
# Usage : ./tools/content/sync-assets.ps1            met chaque fichier range a sa place dans le depot
#         ./tools/content/sync-assets.ps1 -Collect   range d'abord les fichiers lourds nouveaux ou modifies du depot
#                                            (export Blender, banque reconstruite), puis relie
#         ./tools/content/sync-assets.ps1 -Target <worktree>   remplit un autre arbre de travail
# Lance depuis le depot principal, le script installe un hook git post-checkout qui le rejoue a la creation de
# chaque worktree (git worktree add).
param([switch]$Collect, [string]$Target)

$ErrorActionPreference = 'Stop'
$root = if ($Target) { (Resolve-Path -LiteralPath $Target).ProviderPath.TrimEnd('\') } else { Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
$extensions = '.glb', '.bank', '.hdr'
$extraFiles = 'fmod\fmod.dll', 'fmod\fmodstudio.dll'
# Textures d'un circuit importé : règle par chemin (content\stages\<piste>\materials\*), pas par extension.
$stageTextures = '^content\\stages\\[^\\]+\\materials\\[^\\]+\.(png|jpg)$'

# Anciens chemins du rangement : src\RacingGame.Client\{vehicles,stages,surfaces} -> content\ (le dossier range les garde).
function ConvertTo-CurrentPath([string]$relative) {
    return $relative -replace '^src\\RacingGame\.Client\\(vehicles|stages|surfaces)\\', 'content\$1\'
}

function Test-SameContent($a, $b) {
    $ia = Get-Item -LiteralPath $a; $ib = Get-Item -LiteralPath $b
    return $ia.Length -eq $ib.Length -and $ia.LastWriteTimeUtc -eq $ib.LastWriteTimeUtc
}

function Add-Link($target, $link) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $link) | Out-Null
    if (Test-Path -LiteralPath $link) { Remove-Item -LiteralPath $link -Force }
    try { New-Item -ItemType HardLink -Path $link -Target $target | Out-Null }
    catch { Copy-Item -LiteralPath $target -Destination $link }
}

function Get-GitPath([string[]]$arguments) {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { return $null }
    $path = & git -C $root rev-parse --path-format=absolute @arguments
    if ($LASTEXITCODE -ne 0) { return $null }
    return [IO.Path]::GetFullPath($path)
}

function Install-WorktreeHook {
    $hooks = Get-GitPath '--git-path', 'hooks'
    if (-not $hooks) { return }
    $hook = Join-Path $hooks 'post-checkout'
    $text = if (Test-Path -LiteralPath $hook) { [IO.File]::ReadAllText($hook) } else { "#!/bin/sh`n" }
    if ($text.Contains('# >>> sync-assets')) { return }
    # HEAD precedent nul : premier checkout d'un worktree. Un echec ne fait pas echouer git worktree add.
    $block = @'
# >>> sync-assets
if [ "$1" = "0000000000000000000000000000000000000000" ]; then
    main=$(dirname "$(git rev-parse --path-format=absolute --git-common-dir)")
    if [ -f "$main/tools/content/sync-assets.ps1" ]; then
        powershell -NoProfile -ExecutionPolicy Bypass -File "$main/tools/content/sync-assets.ps1" -Target "$(git rev-parse --show-toplevel)" ||
            echo "sync-assets : ressources non copiees dans le worktree." >&2
    fi
fi
# <<< sync-assets
'@ -replace "`r", ''
    # Insere apres la premiere ligne : les hooks deja presents gardent leur code de sortie.
    $first, $rest = $text -split "`n", 2
    New-Item -ItemType Directory -Force -Path $hooks | Out-Null
    [IO.File]::WriteAllText($hook, "$first`n$block`n$rest", (New-Object Text.UTF8Encoding $false))
    Write-Output "hook installe : $hook"
}

$gitDir = Get-GitPath '--git-dir'
$commonDir = Get-GitPath '--git-common-dir'
$isWorktree = $gitDir -and $commonDir -and $gitDir -ne $commonDir
$main = if ($commonDir) { Split-Path -Parent $commonDir } else { $root }
$store = Join-Path (Split-Path -Parent $main) "$(Split-Path -Leaf $main)-ressources"

if ($isWorktree -and $Collect) {
    Write-Output "-Collect refuse dans un worktree : le lancer depuis le depot principal."
    exit 1
}
if (-not $isWorktree -and -not $Target) { Install-WorktreeHook }

$collected = 0; $linked = 0; $conflicts = 0

if ($Collect) {
    $candidates = @(Get-ChildItem -LiteralPath (Join-Path $root 'src'), (Join-Path $root 'content') -Recurse -File |
        Where-Object {
            ($extensions -contains $_.Extension.ToLower() -or $_.FullName.Substring($root.Length + 1) -match $stageTextures) -and
            $_.FullName -notmatch '\\(bin|obj|\.godot)\\'
        } |
        ForEach-Object { $_.FullName })
    $candidates += $extraFiles | ForEach-Object { Join-Path $root $_ } | Where-Object { Test-Path -LiteralPath $_ }
    foreach ($source in $candidates) {
        $kept = Join-Path $store $source.Substring($root.Length + 1)
        if ((Test-Path -LiteralPath $kept) -and (Test-SameContent $source $kept)) { continue }
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $kept) | Out-Null
        Copy-Item -LiteralPath $source -Destination $kept -Force
        Add-Link $kept $source
        Write-Output "range : $($source.Substring($root.Length + 1))"
        $collected++
    }
}

if (-not (Test-Path -LiteralPath $store)) {
    Write-Output "Dossier $store absent : le restaurer depuis la sauvegarde, puis relancer."
    exit 1
}

foreach ($kept in Get-ChildItem -LiteralPath $store -Recurse -File) {
    $relative = ConvertTo-CurrentPath $kept.FullName.Substring($store.Length + 1)
    if (($relative -split '[\\/]')[0] -notin 'src', 'content', 'fmod', 'Godot_exe') { continue }
    $place = Join-Path $root $relative
    if (-not (Test-Path -LiteralPath $place)) {
        if ($isWorktree) {
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $place) | Out-Null
            Copy-Item -LiteralPath $kept.FullName -Destination $place
        }
        else { Add-Link $kept.FullName $place }
        $linked++
    }
    elseif (-not (Test-SameContent $kept.FullName $place)) {
        $advice = if ($isWorktree) { 'supprimer le fichier pour reprendre la version rangee' } else { 'lancer -Collect pour garder la version du depot' }
        Write-Output "DIFFERE : $($place.Substring($root.Length + 1)) ($advice)"
        $conflicts++
    }
}

$verb = if ($isWorktree) { 'copie(s)' } else { 'relie(s)' }
Write-Output "$collected range(s), $linked $verb, $conflicts ecart(s)."
& (Join-Path $PSScriptRoot 'link-content.ps1') -Root $root
if ($LASTEXITCODE -ne 0) { $conflicts++ }
if ($conflicts -gt 0) { exit 1 }
