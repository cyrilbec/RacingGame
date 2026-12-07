param(
    [Parameter(Mandatory)][string]$Stage,
    [switch]$Mipmaps,
    [switch]$Gpu,
    [switch]$Force,
    [string]$Repository
)

# Regle les .import Godot (hors git) des textures d'une speciale : -Mipmaps active les mipmaps, -Gpu passe en compression
# GPU (BC1/BC3, BC7 pour les cartes de normales). Les textures modifiees sont retirees du cache : lancer ensuite l'import
# Godot (--headless --import). -Force retire aussi du cache les textures deja au bon reglage (chronometrage d'un import).
$ErrorActionPreference = 'Stop'
if (-not $Repository) { $Repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
$directory = Join-Path $repository "content/stages/$Stage"
$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
if (-not (Test-Path -LiteralPath $directory)) { throw "Speciale inconnue : $Stage" }

$changed = 0
$removed = 0
$total = 0
foreach ($file in Get-ChildItem -LiteralPath $directory -Recurse -File -Filter *.import) {
    $text = [IO.File]::ReadAllText($file.FullName)
    if ($text -notmatch 'importer="texture"') { continue }
    $total++
    $new = $text
    if ($Mipmaps) { $new = $new -replace 'mipmaps/generate=false', 'mipmaps/generate=true' }
    if ($Gpu) {
        $new = $new -replace 'compress/mode=\d', 'compress/mode=2' -replace 'detect_3d/compress_to=\d', 'detect_3d/compress_to=0'
        if ($file.Name -match '(_nor(_gl)?(_\dk)?|_nm(_[^.]*)?|normal[^.]*|_n)\.(png|jpg)\.import$') { $new = $new -replace 'compress/high_quality=false', 'compress/high_quality=true' }
    }
    if ($new -ne $text) { [IO.File]::WriteAllText($file.FullName, $new); $changed++ }
    elseif (-not $Force) { continue }
    foreach ($match in [regex]::Matches($text, 'res://\.godot/imported/[^"]+?\.ctex')) {
        $cached = Join-Path $client $match.Value.Substring(6)
        foreach ($path in $cached, ($cached -replace '(\.(s3tc|bptc))?\.ctex$', '.md5')) {
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force; $removed++ }
        }
    }
}
Write-Host "$Stage : $total texture(s), $changed reglage(s) modifie(s), $removed fichier(s) de cache retire(s)."
