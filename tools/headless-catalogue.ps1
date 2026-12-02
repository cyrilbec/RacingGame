# Genere src/RacingGame.Physics.Headless/CATALOGUE.md : libelles des controles headless (suite, puis chaque speciale livree).
# Le banc tourne en mode liste (RG_LIST=1) : aucun controle n'est execute.
# Usage : ./tools/headless-catalogue.ps1 [-Check] [-NoBuild]
#   -Check    : compare la sortie au fichier versionne ; code 1 si different.
#   -NoBuild  : ne recompile pas le banc (tools/verify.ps1 l'a deja compile en Release).
[CmdletBinding()]
param(
    [switch]$Check,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$repository = Split-Path -Parent $PSScriptRoot
$headlessProject = 'src/RacingGame.Physics.Headless'
$dll = "$headlessProject/bin/Release/net10.0/RacingGame.Physics.Headless.dll"
$client = Join-Path $repository 'src/RacingGame.Client'
$vehicles = Join-Path $client 'vehicles'
$output = Join-Path $repository "$headlessProject/CATALOGUE.md"

function Get-Labels {
    param([string[]]$Arguments)

    $lines = & dotnet $dll @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Echec du mode liste (code $LASTEXITCODE) : $($Arguments -join ' ')" }
    @($lines | Where-Object { $_ -like 'LIST  *' } | ForEach-Object { $_.Substring(6) })
}

$previousList = $env:RG_LIST
$previousOnly = $env:RG_ONLY
$previousShard = $env:RG_SHARD
Push-Location $repository
try {
    if (-not $NoBuild) {
        & dotnet build $headlessProject -c Release --nologo -p:UseSharedCompilation=false
        if ($LASTEXITCODE -ne 0) { throw "Echec de la compilation du banc ($LASTEXITCODE)." }
    }
    if (-not (Test-Path -LiteralPath $dll -PathType Leaf)) { throw "Banc absent : $dll. Lancer sans -NoBuild." }

    # Mode liste : RG_ONLY et RG_SHARD vides, pour que la liste couvre toute la suite.
    $env:RG_LIST = '1'
    $env:RG_ONLY = $null
    $env:RG_SHARD = $null

    $text = [Text.StringBuilder]::new()
    [void]$text.Append("# Catalogue des contrôles headless`n`n")
    [void]$text.Append("Fichier généré par ``tools/headless-catalogue.ps1`` ; ne pas modifier à la main.`n`n")
    [void]$text.Append("## Suite`n`n")
    foreach ($label in Get-Labels @('--vehicles', $vehicles)) {
        [void]$text.Append("- $($label.Replace('<', '&lt;').Replace('>', '&gt;'))`n")
    }
    [void]$text.Append("`n")

    $stages = Get-ChildItem -Directory -LiteralPath (Join-Path $client 'stages') |
        Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'stage.json') -PathType Leaf } |
        Sort-Object Name
    foreach ($stage in $stages) {
        [void]$text.Append("## Spéciale $($stage.Name)`n`n")
        foreach ($label in Get-Labels @('--vehicles', $vehicles, '--stage', $stage.Name)) {
            [void]$text.Append("- $($label.Replace('<', '&lt;').Replace('>', '&gt;'))`n")
        }
        [void]$text.Append("`n")
    }
    $content = $text.ToString().TrimEnd("`n") + "`n"

    if ($Check) {
        $current = if (Test-Path -LiteralPath $output -PathType Leaf) { [IO.File]::ReadAllText($output, (New-Object Text.UTF8Encoding $false)) } else { '' }
        if ($current -ne $content) {
            Write-Host 'CATALOGUE.md périmé : lancer ./tools/headless-catalogue.ps1'
            exit 1
        }
        Write-Host "CATALOGUE.md à jour ($($stages.Count) spéciale(s))."
    }
    else {
        [IO.File]::WriteAllText($output, $content, (New-Object Text.UTF8Encoding $false))
        Write-Host "CATALOGUE.md écrit : $output"
    }
}
finally {
    $env:RG_LIST = $previousList
    $env:RG_ONLY = $previousOnly
    $env:RG_SHARD = $previousShard
    Pop-Location
}
