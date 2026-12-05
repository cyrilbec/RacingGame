<#
.SYNOPSIS
Range dans le magasin les ressources lourdes d'un circuit importé avec -NoStore (GLB et textures), une fois le circuit au point.

.DESCRIPTION
Depuis un worktree, seuls des fichiers nouveaux sont acceptés : le magasin est commun à tous les arbres.

.EXAMPLE
./tools/content/store-stage.ps1 -Stage road_atlanta
#>
param([Parameter(Mandatory = $true)][ValidatePattern('^[a-z0-9_-]+$')][string]$Stage)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'AssetStore.psm1') -Force
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
try {
    $context = Get-AssetContext $repository
    $paths = @(Save-StageAssets $context (Join-Path $context.Root "content/stages/$Stage"))
    $octets = ($paths | ForEach-Object { (Get-Item -LiteralPath $_).Length } | Measure-Object -Sum).Sum
    Write-Output "$Stage : $($paths.Count) fichier(s) rangé(s), $([Math]::Round($octets / 1MB)) Mio dans $($context.Store)"
}
catch {
    Write-Output "Échec : $($_.Exception.Message)"
    exit 1
}
