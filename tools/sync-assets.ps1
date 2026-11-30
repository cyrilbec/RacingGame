# Ressources lourdes (modeles .glb, banques FMOD .bank, ciel .hdr, DLL FMOD) : hors de git, rangees dans
# ressources/ sous le meme chemin relatif que dans le depot, et reliees a leur place par des liens physiques
# (aucune copie sur le meme volume ; copie simple sinon). ressources/_archive n'est jamais relie.
# Usage : ./tools/sync-assets.ps1            relie chaque fichier de ressources/ a sa place dans le depot
#         ./tools/sync-assets.ps1 -Collect   range d'abord dans ressources/ les fichiers lourds nouveaux ou
#                                            modifies du depot (export Blender, banque reconstruite), puis relie
param([switch]$Collect)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$store = Join-Path $root 'ressources'
$extensions = '.glb', '.bank', '.hdr'
$extraFiles = 'fmod\fmod.dll', 'fmod\fmodstudio.dll'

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

$collected = 0; $linked = 0; $conflicts = 0

if ($Collect) {
    $candidates = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Recurse -File |
        Where-Object { $extensions -contains $_.Extension.ToLower() -and $_.FullName -notmatch '\\(bin|obj|\.godot)\\' } |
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
    Write-Output "Dossier ressources/ absent : le restaurer depuis la sauvegarde, puis relancer."
    exit 1
}

$archive = (Join-Path $store '_archive') + '\'
foreach ($kept in Get-ChildItem -LiteralPath $store -Recurse -File) {
    if ($kept.FullName.StartsWith($archive)) { continue }
    $place = Join-Path $root $kept.FullName.Substring($store.Length + 1)
    if (-not (Test-Path -LiteralPath $place)) { Add-Link $kept.FullName $place; $linked++ }
    elseif (-not (Test-SameContent $kept.FullName $place)) {
        Write-Output "DIFFERE : $($place.Substring($root.Length + 1)) (lancer -Collect pour garder la version du depot)"
        $conflicts++
    }
}

Write-Output "$collected range(s), $linked relie(s), $conflicts ecart(s)."
if ($conflicts -gt 0) { exit 1 }
