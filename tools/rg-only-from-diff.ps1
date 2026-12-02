# Fragments RG_ONLY d'apres le diff (contrat-diff.md, plan 33).
# Sortie : `aucun`, `complet`, ou des fragments joints par `|`.
# Usage : ./tools/rg-only-from-diff.ps1 [-Base main] [-Check]
#   -Check : verifie que chaque fragment de la carte existe dans un libelle du banc (Release deja construit) ; code 1 sinon.
[CmdletBinding()]
param(
    [string]$Base = 'main',
    [switch]$Check
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$repository = Split-Path -Parent $PSScriptRoot
$mapFile = Join-Path $PSScriptRoot 'rg-only-map.txt'

$rules = @()
foreach ($line in [IO.File]::ReadAllLines($mapFile, [Text.Encoding]::UTF8)) {
    if ([string]::IsNullOrWhiteSpace($line) -or $line.TrimStart().StartsWith('#')) { continue }
    $parts = $line.Split("`t")
    if ($parts.Count -lt 2) { throw "Regle invalide : $line" }
    $pattern = $parts[0].Trim()
    $regex = '^' + ([regex]::Escape($pattern).Replace('\*\*', "`0").Replace('\*', '[^/]*').Replace("`0", '.*')) + '$'
    $rules += [pscustomobject]@{
        Pattern   = $pattern
        Regex     = [regex]::new($regex, 'IgnoreCase')
        Fragments = @($parts[1].Split('|') | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    }
}

Push-Location $repository
try {
    if ($Check) {
        $dll = 'src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll'
        if (-not (Test-Path -LiteralPath $dll -PathType Leaf)) { throw "Banc absent : $dll" }
        $saved = @($env:RG_LIST, $env:RG_ONLY, $env:RG_SHARD)
        try {
            # RunTuned ignore RG_LIST et ne publie aucun libelle : un fragment de repartition sans correspondance l'ecarte (sinon le mode liste l'execute).
            $env:RG_LIST = '1'; $env:RG_ONLY = $null; $env:RG_SHARD = '999999/1000000'
            $lines = & dotnet $dll --vehicles 'src/RacingGame.Client/vehicles'
            if ($LASTEXITCODE -ne 0) { throw "Echec du mode liste ($LASTEXITCODE)" }
        }
        finally { $env:RG_LIST = $saved[0]; $env:RG_ONLY = $saved[1]; $env:RG_SHARD = $saved[2] }
        $labels = @($lines | Where-Object { $_ -like 'LIST  *' } | ForEach-Object { $_.Substring(6) })
        $dead = 0
        foreach ($rule in $rules) {
            foreach ($fragment in $rule.Fragments) {
                if ($fragment -eq '*') { continue }
                $found = $labels | Where-Object { $_.IndexOf($fragment, [StringComparison]::OrdinalIgnoreCase) -ge 0 } | Select-Object -First 1
                if (-not $found) { Write-Host "FRAGMENT MORT  $fragment ($($rule.Pattern))"; $dead++ }
            }
        }
        if ($dead -gt 0) { exit 1 }
        Write-Host "Carte diff : $($rules.Count) regles, tous les fragments existent."
        exit 0
    }

    $files = @()
    $files += @(git diff --name-only "$Base...HEAD" 2>$null)
    $files += @(git diff --name-only HEAD)
    $files += @(git ls-files --others --exclude-standard)
    $files = @($files | Where-Object { $_ -and ($_.StartsWith('src/') -or $_.StartsWith('tools/')) } | Sort-Object -Unique)
    if ($files.Count -eq 0) { Write-Output 'aucun'; exit 0 }

    $set = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($file in $files) {
        $rule = $rules | Where-Object { $_.Regex.IsMatch($file) } | Select-Object -First 1
        if (-not $rule -or $rule.Fragments -contains '*') { Write-Output 'complet'; exit 0 }
        foreach ($fragment in $rule.Fragments) { [void]$set.Add($fragment) }
    }
    $sorted = [string[]]$set
    [Array]::Sort($sorted, [StringComparer]::OrdinalIgnoreCase)
    Write-Output ($sorted -join '|')
}
finally { Pop-Location }
