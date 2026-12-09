# Supprime un worktree git sans laisser de reliquat.
# git worktree remove ne retire pas les jonctions posees par tools/content/link-content.ps1 :
# elles restent, avec leurs dossiers parents. Ce script defait d'abord chaque jonction
# (rmdir sans /s : seul le lien part, la cible content\ n'est jamais touchee), puis retire le worktree,
# puis supprime le dossier residuel s'il ne contient plus rien.
# Usage : ./tools/worktree-remove.ps1 -Path <dossier du worktree> [-Force]
#   -Force : passe --force a git (worktree sale : modifications non commitees perdues).
param(
    [Parameter(Mandatory = $true)][string]$Path,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$full = (Resolve-Path -LiteralPath $Path).ProviderPath.TrimEnd('\')
$godot = Join-Path $full 'src\clients\RacingGame.Client.Godot'

# 1. Defaire les jonctions, y compris imbriquees (ex. Look\luts), sans toucher a leur cible.
#    Le contenu est liste d'abord : Get-ChildItem -Recurse ne suit pas les jonctions pour l'enumeration.
if (Test-Path -LiteralPath $godot) {
    Get-ChildItem -LiteralPath $godot -Force -Recurse | Where-Object {
        $_.Attributes -band [IO.FileAttributes]::ReparsePoint
    } | Sort-Object { $_.FullName.Length } -Descending | ForEach-Object {
        cmd /c "rmdir `"$($_.FullName)`""
        if ($LASTEXITCODE -ne 0) { throw "rmdir a echoue sur $($_.FullName)" }
    }
}

# 2. Retirer le worktree via git.
$args2 = @('worktree', 'remove')
if ($Force) { $args2 += '--force' }
$args2 += $full
& git -C $PSScriptRoot/.. @args2
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# 3. Supprimer le reliquat vide (dossiers seulement, aucun fichier attendu).
if (Test-Path -LiteralPath $full) {
    $files = Get-ChildItem -LiteralPath $full -Recurse -Force -File
    if ($files.Count -gt 0) {
        Write-Output "Reliquat non vide, conserve : $full ($($files.Count) fichiers)."
        exit 1
    }
    cmd /c "rmdir /s /q `"$full`""
}
Write-Output "Worktree supprime : $full"
