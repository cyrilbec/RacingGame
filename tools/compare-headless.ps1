# Compare des fichiers de resultats de la suite headless (RG_RESULTS) : verdicts et empreintes, secondes ignorees.
# Usage : ./tools/compare-headless.ps1 -Reference <tsv> -Candidate <tsv>[,<tsv>]   ou   -Directory <dossier> (reference : premier *.tsv)
# Code de retour : 0 sans ecart, 1 sinon.
[CmdletBinding()]
param(
    [string]$Reference,
    [string[]]$Candidate,
    [string]$Directory
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false

function Read-Results {
    param([string]$Path)

    $full = (Resolve-Path -LiteralPath $Path).ProviderPath
    $header = @{}
    $checks = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([StringComparer]::Ordinal)
    foreach ($line in [IO.File]::ReadAllLines($full, [Text.Encoding]::UTF8)) {
        if ($line.StartsWith('#')) {
            foreach ($part in $line.Split(';')) {
                if ($part.Trim() -match '^(processeurs|culture|ordre) (.+)$') { $header[$Matches[1]] = $Matches[2] }
            }
            continue
        }
        if (-not $line) { continue }
        $fields = $line.Split([char[]]"`t", 4)
        if ($fields.Count -ne 4) { throw "Ligne invalide dans $full : $line" }
        $checks[$fields[3]] = [pscustomobject]@{ Verdict = $fields[0]; Fingerprint = $fields[1] }
    }
    if ($checks.Count -eq 0) { throw "Aucun resultat dans $full" }
    [pscustomobject]@{ Header = $header; Checks = $checks }
}

if ($Directory) {
    $files = [string[]]@(Get-ChildItem -LiteralPath $Directory -Filter '*.tsv' | ForEach-Object { $_.FullName })
    if ($files.Count -lt 2) { throw "Moins de deux fichiers .tsv dans $Directory" }
    [Array]::Sort($files, [StringComparer]::OrdinalIgnoreCase)
    $Reference = $files[0]
    $Candidate = $files[1..($files.Count - 1)]
}
if (-not $Reference -or -not $Candidate) { throw 'Indiquer -Reference et -Candidate, ou -Directory.' }

$base = Read-Results $Reference
$shownHeaders = @{}
$total = 0
foreach ($path in $Candidate) {
    $other = Read-Results $path
    foreach ($key in 'processeurs', 'culture', 'ordre') {
        if ($base.Header[$key] -cne $other.Header[$key]) {
            $text = "ENTETE $key : $($base.Header[$key]) -> $($other.Header[$key])"
            if (-not $shownHeaders.ContainsKey($text)) { $shownHeaders[$text] = $true; Write-Output $text }
        }
    }
    $labels = New-Object 'System.Collections.Generic.SortedSet[string]' ([StringComparer]::Ordinal)
    foreach ($label in $base.Checks.Keys) { [void]$labels.Add($label) }
    foreach ($label in $other.Checks.Keys) { [void]$labels.Add($label) }
    $count = 0
    foreach ($label in $labels) {
        if (-not $other.Checks.ContainsKey($label)) { Write-Output "ABSENT  $label" }
        elseif (-not $base.Checks.ContainsKey($label)) { Write-Output "NOUVEAU  $label" }
        else {
            $a = $base.Checks[$label]
            $b = $other.Checks[$label]
            if ($a.Verdict -cne $b.Verdict) { Write-Output "VERDICT $($a.Verdict) -> $($b.Verdict)  $label" }
            elseif ($a.Fingerprint -cne $b.Fingerprint) { Write-Output "EMPREINTE $($a.Fingerprint) -> $($b.Fingerprint)  $label" }
            else { continue }
        }
        $count++
    }
    Write-Output "ECARTS $count ($path)"
    $total += $count
}
if ($total -gt 0) { exit 1 }
exit 0
