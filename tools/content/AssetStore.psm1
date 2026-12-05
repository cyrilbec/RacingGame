# Magasin des ressources lourdes (<depot>-ressources, voisin du depot principal) : resolution, comparaison et rangement,
# communs a sync-assets.ps1, bake-road-uv.ps1 et import-ac-track.ps1.
# Regle unique : un fichier du magasin est toujours remplace (supprime puis recopie), jamais ecrit en place, et on ne range
# depuis un worktree qu'avec -Force (sinon un essai de branche deviendrait la version de tous les arbres).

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

# Lien physique (aucune copie sur le meme volume), copie simple sinon. Remplace ce qui occupe deja la place.
function New-AssetLink {
    param([string]$Kept, [string]$Place)
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Place) | Out-Null
    if (Test-Path -LiteralPath $Place) { Remove-Item -LiteralPath $Place -Force }
    try { New-Item -ItemType HardLink -Path $Place -Target $Kept | Out-Null }
    catch { Copy-Item -LiteralPath $Kept -Destination $Place }
}

# Range un fichier de l'arbre dans le magasin (meme chemin relatif). Depot principal : le fichier est ensuite relie au
# magasin. Worktree : refuse sans -Force ; avec -Force, le worktree garde sa copie.
function Save-Asset {
    param([Parameter(Mandatory = $true)]$Context, [Parameter(Mandatory = $true)][string]$Path, [switch]$Force)
    if ($Context.IsWorktree -and -not $Force) {
        throw "rangement refuse depuis un worktree ($($Context.Root)) : ranger depuis le depot principal apres fusion, ou -Force"
    }
    if (-not (Test-Path -LiteralPath $Context.Store -PathType Container)) { throw "magasin de ressources absent : $($Context.Store)" }
    $Path = [IO.Path]::GetFullPath($Path)
    if (-not $Path.StartsWith($Context.Root + '\', [StringComparison]::OrdinalIgnoreCase)) { throw "hors de l'arbre de travail : $Path" }
    $kept = Join-Path $Context.Store $Path.Substring($Context.Root.Length + 1)
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $kept) | Out-Null
    # Remplace : les liens physiques des autres arbres gardent l'ancien contenu (signale DIFFERE par sync-assets).
    if (Test-Path -LiteralPath $kept) { Remove-Item -LiteralPath $kept -Force }
    Copy-Item -LiteralPath $Path -Destination $kept
    (Get-Item -LiteralPath $kept).LastWriteTimeUtc = (Get-Item -LiteralPath $Path).LastWriteTimeUtc
    if (-not $Context.IsWorktree) { New-AssetLink $kept $Path }
    return $kept
}

Export-ModuleMember -Function Get-AssetContext, Test-SameAsset, New-AssetLink, Save-Asset
