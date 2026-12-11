<#
.SYNOPSIS
  Pose ou retire le bloc physicsModel de la variante GT3 R (plan 108) dans le manifeste de la voiture, pour l'essai en jeu.
.DESCRIPTION
  -On insère le bloc de src/RacingGame.Physics.Headless/variants/<véhicule>.physicsmodel.json avant la clé "physics" du manifeste ;
  -Off le retire (retour au mode historique à la composition suivante). Texte brut : le reste du manifeste n'est pas reformaté.
  Pour comparer sans modifier le manifeste, le headless lit la même variante par RG_PHYSICS_MODEL=<fichier>.
  Ne jamais commiter le manifeste avec le bloc posé : H1 (empreintes historiques) échoue.
#>
param(
    [switch]$On,
    [switch]$Off,
    [string]$Vehicle = '2024_porsche_992_gt3_r',
    [string]$Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
)
if ($On -eq $Off) { throw 'Indiquer -On ou -Off.' }
$manifest = Join-Path $Root "content\vehicles\$Vehicle\vehicle.json"
$variant = Join-Path $Root "src\RacingGame.Physics.Headless\variants\$Vehicle.physicsmodel.json"
$text = [IO.File]::ReadAllText($manifest)
$present = $text -match '(?m)^  "physicsModel":'
if ($Off) {
    if (-not $present) { Write-Host 'Aucun bloc physicsModel : mode historique.'; return }
    $text = [regex]::Replace($text, '(?ms)^  "physicsModel": \{.*?^  \},\r?\n', '')
} else {
    if ($present) { Write-Host 'Bloc déjà posé.'; return }
    if (-not (Test-Path $variant)) { throw "Variante absente : $variant" }
    $block = (([IO.File]::ReadAllText($variant).Trim() -split '\r?\n') | ForEach-Object { '  ' + $_ }) -join "`n"
    $block = $block -replace '^  \{', '  "physicsModel": {'
    $text = [regex]::Replace($text, '(?m)^  "physics": \{', { param($m) $block + ",`n" + $m.Value }, 'None', [timespan]::FromSeconds(5))
    if ($text -notmatch '(?m)^  "physicsModel":') { throw 'Clé "physics" introuvable.' }
}
[IO.File]::WriteAllText($manifest, $text, (New-Object Text.UTF8Encoding($false)))
Write-Host ($(if ($On) { 'Bloc posé' } else { 'Bloc retiré' }) + " : $manifest")
