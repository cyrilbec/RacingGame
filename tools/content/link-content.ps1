# Relie le contenu commun (content/vehicles, stages, surfaces, vegetation, trackside, wildlife, fonts) au projet Godot par des jonctions :
# les chemins res://vehicles/... et res://stages/... restent valides, les .import s'ecrivent dans content/.
# Idempotent. Refuse un vrai dossier a la place d'une jonction (a deplacer ou supprimer a la main).
# Usage : ./tools/content/link-content.ps1 [-Root <arbre de travail>]
param([string]$Root)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
$Root = (Resolve-Path -LiteralPath $Root).ProviderPath.TrimEnd('\')
$godotProject = Join-Path $Root 'src\clients\RacingGame.Client.Godot'
$failed = 0

# `look\luts` -> res://Look/luts (un `look` voisin de `Look/`, dossier de code, serait le meme dossier sous Windows).
foreach ($name in 'vehicles', 'stages', 'surfaces', 'vegetation', 'trackside', 'sky', 'wildlife', 'fonts', 'look\luts') {
    $target = Join-Path $Root "content\$name"
    $link = Join-Path $godotProject $(if ($name -eq 'look\luts') { 'Look\luts' } else { $name })
    if (-not (Test-Path -LiteralPath $target)) { Write-Output "content\$name absent : jonction ignoree."; continue }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $link) | Out-Null
    if (Test-Path -LiteralPath $link) {
        $item = Get-Item -LiteralPath $link -Force
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            if ($item.Target -and ([IO.Path]::GetFullPath(($item.Target | Select-Object -First 1)).TrimEnd('\') -ieq $target)) { continue }
            Remove-Item -LiteralPath $link -Force
        }
        else {
            Write-Output "REFUSE : $link est un vrai dossier (le deplacer vers content\$name ou le supprimer, puis relancer)."
            $failed++
            continue
        }
    }
    New-Item -ItemType Junction -Path $link -Target $target | Out-Null
    Write-Output "jonction : $link -> $target"
}
if ($failed -gt 0) { exit 1 }
