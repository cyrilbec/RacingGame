# Magasin des ressources lourdes (<depot>-ressources, voisin du depot principal) : resolution, comparaison et rangement,
# communs a sync-assets.ps1, bake-road-uv.ps1 et import-ac-track.ps1.
# Regle unique : un fichier du magasin est toujours remplace (supprime puis recopie), jamais ecrit en place, et on ne range
# un fichier deja range que depuis le depot principal (sinon un essai de branche deviendrait la version de tous les arbres) ;
# un worktree peut ajouter des fichiers nouveaux (circuit ou vehicule importe en parallele).

function Get-AssetContext {
    param([Parameter(Mandatory = $true)][string]$Root)
    $Root = (Resolve-Path -LiteralPath $Root).ProviderPath.TrimEnd('\')
    $gitDir = $null; $commonDir = $null
    if (Get-Command git -ErrorAction SilentlyContinue) {
        $gitDir = & git -C $Root rev-parse --path-format=absolute --git-dir 2>$null
        if ($LASTEXITCODE -eq 0) { $gitDir = [IO.Path]::GetFullPath($gitDir.Trim()) } else { $gitDir = $null }
        $commonDir = & git -C $Root rev-parse --path-format=absolute --git-common-dir 2>$null
        if ($LASTEXITCODE -eq 0) { $commonDir = [IO.Path]::GetFullPath($commonDir.Trim()) } else { $commonDir = $null }
    }
    $main = if ($commonDir) { Split-Path -Parent $commonDir } else { $Root }
    [pscustomobject]@{
        Root       = $Root
        Main       = $main
        Store      = Join-Path (Split-Path -Parent $main) "$(Split-Path -Leaf $main)-ressources"
        IsWorktree = [bool]($gitDir -and $commonDir -and $gitDir -ne $commonDir)
        Hooks      = if ($commonDir) { Join-Path $commonDir 'hooks' } else { $null }
    }
}

# Taille et date suffisent d'ordinaire ; a taille egale et date differente, le contenu tranche (un outil qui a recopie le
# fichier a l'identique ne doit pas etre signale comme un ecart).
function Test-SameAsset {
    param([string]$A, [string]$B)
    $ia = Get-Item -LiteralPath $A; $ib = Get-Item -LiteralPath $B
    if ($ia.Length -ne $ib.Length) { return $false }
    if ($ia.LastWriteTimeUtc -eq $ib.LastWriteTimeUtc) { return $true }
    return (Get-FileHash -LiteralPath $A -Algorithm SHA1).Hash -eq (Get-FileHash -LiteralPath $B -Algorithm SHA1).Hash
}

# Copie simple, date comprise (aucun lien : chaque arbre a ses fichiers, le magasin n'est jamais modifie par un arbre).
# Remplace ce qui occupe deja la place.
function Copy-AssetFile {
    param([string]$Kept, [string]$Place)
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Place) | Out-Null
    if (Test-Path -LiteralPath $Place) { Remove-Item -LiteralPath $Place -Force }
    Copy-Item -LiteralPath $Kept -Destination $Place
    (Get-Item -LiteralPath $Place).LastWriteTimeUtc = (Get-Item -LiteralPath $Kept).LastWriteTimeUtc
}

function Get-KeptPath {
    param([Parameter(Mandatory = $true)]$Context, [Parameter(Mandatory = $true)][string]$Path)
    $Path = [IO.Path]::GetFullPath($Path)
    if (-not $Path.StartsWith($Context.Root + '\', [StringComparison]::OrdinalIgnoreCase)) { throw "hors de l'arbre de travail : $Path" }
    return Join-Path $Context.Store $Path.Substring($Context.Root.Length + 1)
}

# Vrai si ranger ce fichier remplacerait une autre version deja rangee (interdit depuis un worktree).
function Test-AssetReplaces {
    param([Parameter(Mandatory = $true)]$Context, [Parameter(Mandatory = $true)][string]$Path)
    $kept = Get-KeptPath $Context $Path
    return (Test-Path -LiteralPath $kept) -and -not (Test-SameAsset $Path $kept)
}

# Range un fichier de l'arbre dans le magasin (meme chemin relatif) ; l'arbre garde son fichier. Depuis un worktree :
# fichier nouveau seulement (remplacer une version rangee se fait depuis le depot principal apres fusion).
function Save-Asset {
    param([Parameter(Mandatory = $true)]$Context, [Parameter(Mandatory = $true)][string]$Path)
    if (-not (Test-Path -LiteralPath $Context.Store -PathType Container)) { throw "magasin de ressources absent : $($Context.Store)" }
    $kept = Get-KeptPath $Context $Path
    if (Test-Path -LiteralPath $kept) {
        if (Test-SameAsset $Path $kept) { return $kept }
        if ($Context.IsWorktree) {
            throw "remplacement refuse depuis un worktree : $($kept.Substring($Context.Store.Length + 1)) est deja range ; remplacer depuis le depot principal apres fusion (sync-assets.ps1 -Collect)"
        }
    }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $kept) | Out-Null
    # Remplace : les autres arbres gardent leur copie (signalee DIFFERE par sync-assets).
    if (Test-Path -LiteralPath $kept) { Remove-Item -LiteralPath $kept -Force }
    Copy-Item -LiteralPath $Path -Destination $kept
    (Get-Item -LiteralPath $kept).LastWriteTimeUtc = (Get-Item -LiteralPath $Path).LastWriteTimeUtc
    return $kept
}

# Range les ressources lourdes d'une speciale : ses .glb, les textures de sa racine et de materials/. Rend les chemins.
# Worktree : rien n'est range si un seul fichier remplacerait une version deja rangee (magasin commun a tous les arbres).
function Save-StageAssets {
    param([Parameter(Mandatory = $true)]$Context, [Parameter(Mandatory = $true)][string]$StageDirectory)
    $files = @(Get-ChildItem -LiteralPath $StageDirectory -Filter '*.glb' -File)
    if ($files.Count -eq 0) { throw "aucun .glb dans $StageDirectory" }
    # Textures posees a la racine de la speciale (hors git comme celles de materials/).
    $files += @(Get-ChildItem -LiteralPath $StageDirectory -File | Where-Object { $_.Extension -eq '.png' -or $_.Extension -eq '.jpg' })
    $materials = Join-Path $StageDirectory 'materials'
    if (Test-Path -LiteralPath $materials -PathType Container) {
        $files += @(Get-ChildItem -LiteralPath $materials -File | Where-Object { $_.Extension -eq '.png' -or $_.Extension -eq '.jpg' })
    }
    $paths = @($files | ForEach-Object { $_.FullName })
    if ($Context.IsWorktree) {
        $taken = @($paths | Where-Object { Test-AssetReplaces $Context $_ })
        if ($taken.Count -gt 0) { throw "$($taken.Count) fichier(s) deja range(s) dans une autre version (ex. $($taken[0])) : reimporter depuis le depot principal" }
    }
    # Fichier du magasin remplace, jamais ecrit en place.
    foreach ($path in $paths) { Save-Asset $Context $path | Out-Null }
    return $paths
}

Export-ModuleMember -Function Get-AssetContext, Test-SameAsset, Copy-AssetFile, Test-AssetReplaces, Save-Asset, Save-StageAssets
