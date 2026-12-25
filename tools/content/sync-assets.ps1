# Ressources lourdes (modeles .glb, ciel .hdr, textures de circuit, DLL FMOD) et Godot (Godot_exe/) :
# hors de git, rangees dans <depot>-ressources, dossier voisin du depot principal et hors de tout arbre de travail, sous le
# meme chemin relatif que dans le depot. Seuls src/, content/, fmod/ et Godot_exe/ y sont repris : le reste (sources AC,
# Blender) n'est jamais copie. Resolution et rangement : AssetStore.psm1.
# Depot principal et worktrees : copies simples, jamais de liens (une ecriture dans un arbre ne touche ni le magasin ni
# les autres arbres) ; -Collect est refuse dans un worktree.
# Dans un worktree de travail (ni HEAD detache, ni redaction de plan), amorce aussi les caches d'import (seed-caches.ps1).
# Usage : ./tools/content/sync-assets.ps1                 met chaque fichier range a sa place dans l'arbre courant
#         ./tools/content/sync-assets.ps1 -Collect        range d'abord les fichiers lourds nouveaux ou modifies du depot
#                                                 principal (export Blender), puis copie
#         ./tools/content/sync-assets.ps1 -Target <arbre> remplit un autre arbre de travail
#         ./tools/content/sync-assets.ps1 -AllWorktrees   remplit tous les arbres (git worktree list)
#         ./tools/content/sync-assets.ps1 -Check          signale sans rien modifier (ABSENT, DIFFERE, jonction), code 1 si ecart
#         -Quiet : n'affiche rien quand tout est deja en place (hooks).
# Le script installe (ou met a jour) les hooks git post-checkout (changement de branche, creation de worktree),
# post-merge et post-rewrite (rebase), qui le rejouent sur l'arbre concerne.
param([switch]$Collect, [string]$Target, [switch]$AllWorktrees, [switch]$Check, [switch]$Quiet)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'AssetStore.psm1') -Force
$root = if ($Target) { $Target } else { Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
$context = Get-AssetContext $root
$root = $context.Root
$store = $context.Store
$extensions = '.glb', '.hdr'
$extraFiles = @('fmod\fmod.dll')
# Gardes dans le magasin mais plus utilises par le jeu (banques FMOD : tous les sons sont calcules) : jamais copies.
$unused = '.bank'
# Textures d'un circuit importe : regle par chemin (content\stages\<piste>\ et son materials\), pas par extension.
$stageTextures = '^content\\stages\\[^\\]+\\(materials\\)?[^\\]+\.(png|jpg)$'
$junctions = 'vehicles', 'stages', 'surfaces', 'vegetation', 'trackside'

function Install-SyncHooks {
    if (-not $context.Hooks) { return }
    # post-checkout : $3 = 1 pour un changement de branche, creation de worktree comprise (pas pour un checkout de fichiers).
    $conditions = [ordered]@{ 'post-checkout' = '[ "$3" = "1" ]'; 'post-merge' = 'true'; 'post-rewrite' = '[ "$1" = "rebase" ]' }
    foreach ($name in $conditions.Keys) {
        $block = @"
# >>> sync-assets
if $($conditions[$name]); then
    main=`$(dirname "`$(git rev-parse --path-format=absolute --git-common-dir)")
    if [ -f "`$main/tools/content/sync-assets.ps1" ]; then
        powershell -NoProfile -ExecutionPolicy Bypass -File "`$main/tools/content/sync-assets.ps1" -Target "`$(git rev-parse --show-toplevel)" -Quiet ||
            echo "sync-assets : ressources a verifier (./tools/content/sync-assets.ps1 -Check)." >&2
    fi
fi
# <<< sync-assets
"@ -replace "`r", ''
        $hook = Join-Path $context.Hooks $name
        $old = if (Test-Path -LiteralPath $hook) { [IO.File]::ReadAllText($hook) } else { "#!/bin/sh`n" }
        $text = [regex]::Replace($old, '(?s)# >>> sync-assets.*?# <<< sync-assets\n?', '')
        # Insere apres la premiere ligne : les hooks deja presents gardent leur code de sortie.
        $first, $rest = $text -split "`n", 2
        $new = "$first`n$block`n$rest"
        if ($new -ceq $old) { continue }
        New-Item -ItemType Directory -Force -Path $context.Hooks | Out-Null
        [IO.File]::WriteAllText($hook, $new, (New-Object Text.UTF8Encoding $false))
        Write-Output "hook installe : $hook"
    }
}

if ($AllWorktrees) {
    if ($Collect -or $Target) { Write-Output '-AllWorktrees ne se combine ni avec -Collect ni avec -Target.'; exit 1 }
    $failed = 0
    $trees = @(& git -C $context.Main worktree list --porcelain | Where-Object { $_ -like 'worktree *' } | ForEach-Object { $_.Substring(9) })
    foreach ($tree in $trees) {
        Write-Output "== $tree"
        $options = @{ Target = $tree }
        if ($Check) { $options.Check = $true }
        if ($Quiet) { $options.Quiet = $true }
        $global:LASTEXITCODE = 0
        & $PSCommandPath @options
        if ($LASTEXITCODE -ne 0) { $failed++ }
    }
    if ($failed -gt 0) { exit 1 }
    exit 0
}

if ($context.IsWorktree -and $Collect) {
    Write-Output '-Collect refuse dans un worktree : le lancer depuis le depot principal.'
    exit 1
}
if ($Check -and $Collect) { Write-Output '-Check ne se combine pas avec -Collect.'; exit 1 }
if (-not $Check) { Install-SyncHooks }

$collected = 0; $copied = 0; $realigned = 0; $conflicts = 0
$messages = New-Object System.Collections.Generic.List[string]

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
        if ((Test-Path -LiteralPath $kept) -and (Test-SameAsset $source $kept)) { continue }
        Save-Asset $context $source | Out-Null
        $messages.Add("range : $($source.Substring($root.Length + 1))")
        $collected++
    }
}

if (-not (Test-Path -LiteralPath $store)) {
    Write-Output "Dossier $store absent : le restaurer depuis la sauvegarde, puis relancer."
    exit 1
}

# Parcours en .NET (FileInfo) plutot qu'en cmdlets : le script tourne a chaque changement de branche (hooks).
$keptFiles = foreach ($top in 'src', 'content', 'fmod', 'Godot_exe') {
    $dir = Join-Path $store $top
    if ([IO.Directory]::Exists($dir)) { ([IO.DirectoryInfo]$dir).EnumerateFiles('*', [IO.SearchOption]::AllDirectories) }
}
foreach ($kept in $keptFiles) {
    if ($unused -contains $kept.Extension.ToLower()) { continue }
    $relative = $kept.FullName.Substring($store.Length + 1)
    $place = Join-Path $root $relative
    $info = New-Object IO.FileInfo $place
    if ($info.Exists -and $info.Length -eq $kept.Length -and $info.LastWriteTimeUtc -eq $kept.LastWriteTimeUtc) { continue }
    if (-not $info.Exists) {
        if ($Check) { $messages.Add("ABSENT : $relative"); $conflicts++; continue }
        Copy-AssetFile $kept.FullName $place
        $copied++
    }
    elseif (-not (Test-SameAsset $kept.FullName $place)) {
        $advice = if ($context.IsWorktree) { 'supprimer le fichier pour reprendre la version rangee' } else { 'supprimer le fichier pour reprendre la version rangee, ou -Collect pour garder celle du depot' }
        $messages.Add("DIFFERE : $relative ($advice)")
        $conflicts++
    }
    elseif (-not $Check) {
        # Meme contenu, date differente (fichier recopie par un outil) : date alignee sur le magasin.
        $info.LastWriteTimeUtc = $kept.LastWriteTimeUtc
        $realigned++
    }
}

if ($Check) {
    $godotProject = Join-Path $root 'src\clients\RacingGame.Client.Godot'
    foreach ($name in $junctions) {
        if (-not (Test-Path -LiteralPath (Join-Path $root "content\$name"))) { continue }
        $link = Get-Item -LiteralPath (Join-Path $godotProject $name) -Force -ErrorAction SilentlyContinue
        if (-not $link -or -not ($link.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            $messages.Add("JONCTION : src\clients\RacingGame.Client.Godot\$name absente ou vrai dossier"); $conflicts++
        }
    }
    $messages | Select-Object -First 20 | ForEach-Object { Write-Output $_ }
    if ($messages.Count -gt 20) { Write-Output "... $($messages.Count - 20) autre(s)" }
    Write-Output "$conflicts ecart(s) dans $root."
    if ($conflicts -gt 0) { exit 1 }
    exit 0
}

$messages | ForEach-Object { Write-Output $_ }
if (-not $Quiet -or $collected + $copied + $realigned + $conflicts -gt 0) {
    Write-Output "$collected range(s), $copied copie(s), $realigned realigne(s), $conflicts ecart(s) dans $root."
}
$global:LASTEXITCODE = 0
$junctionOutput = & (Join-Path $PSScriptRoot 'link-content.ps1') -Root $root
$junctionCode = $LASTEXITCODE
$junctionOutput | ForEach-Object { Write-Output $_ }
if ($junctionCode -ne 0) { $conflicts++ }
# Caches d'import (Godot, Unreal) d'un worktree neuf. Aucun client ne tourne en HEAD detache (fusion) ni dans un worktree
# de redaction de plan (branche plan/* ou dossier *-plan-*, skill write-plan).
$branch = if ($context.IsWorktree) { & git -C $root symbolic-ref --short -q HEAD }
if ($branch -and $branch -notlike 'plan/*' -and (Split-Path -Leaf $root) -notlike '*-plan-*') {
    try { & (Join-Path $PSScriptRoot 'seed-caches.ps1') -Target $root -Quiet }
    catch { Write-Output "seed-caches : $($_.Exception.Message) (relancer ./tools/content/seed-caches.ps1)" }
}
if ($conflicts -gt 0) { exit 1 }
exit 0
