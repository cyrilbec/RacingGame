# Lance tools/test.ps1 et n'affiche que l'essentiel : totaux, echecs (nom et debut du message), erreurs de build, AVERT, durees.
# Le journal complet va dans artifacts/tests/. -Log resume un journal existant sans rien lancer.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-resume.ps1 -Palier unit,architecture
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-resume.ps1 -Palier reference -Only IaRythme,PremierVirage
[CmdletBinding()]
param(
    [string[]]$Palier = @(),
    [string[]]$Only = @(),
    [string]$Log = '',
    [int]$MaxEchecs = 15,
    [int]$LignesParEchec = 3
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$repository = Split-Path -Parent $PSScriptRoot
$code = $null

if (-not $Log) {
    if (-not $Palier) { throw 'Donner -Palier (ou -Log).' }
    # -File passe "a,b" en une seule chaine : on redecoupe.
    $paliers = @($Palier -split ',' | Where-Object { $_ })
    $filtres = @($Only -split ',' | Where-Object { $_ })
    $directory = Join-Path $repository 'artifacts/tests'
    New-Item -ItemType Directory -Force $directory | Out-Null
    $Log = Join-Path $directory ('{0:yyyyMMdd-HHmmss}-{1}.log' -f (Get-Date), ($paliers -join '+'))
    $command = "& '$PSScriptRoot/test.ps1' -Palier $($paliers -join ',')"
    if ($filtres) { $command += " -Only $($filtres -join ',')" }
    $command += '; exit $LASTEXITCODE'
    # Sans cela, -Wait attend aussi les noeuds MSBuild gardes en vie apres la fin des tests.
    $env:MSBUILDDISABLENODEREUSE = '1'
    $process = Start-Process powershell.exe -NoNewWindow -Wait -PassThru -WorkingDirectory $repository `
        -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command', "`"$command`"" `
        -RedirectStandardOutput $Log -RedirectStandardError "$Log.err"
    $code = $process.ExitCode
    if ((Get-Item "$Log.err").Length -eq 0) { Remove-Item "$Log.err" }
}

$lines = @(Get-Content -Path $Log -Encoding UTF8)
$failures = 0
for ($i = 0; $i -lt $lines.Count; $i++) {
    $line = $lines[$i]
    if ($line -match '^failed ') {
        $failures++
        if ($failures -gt $MaxEchecs) { continue }
        Write-Output $line
        $shown = 0
        for ($j = $i + 1; $j -lt $lines.Count -and $shown -lt $LignesParEchec; $j++) {
            if ($lines[$j] -notmatch '^\s' -or $lines[$j] -match '^\s+(total|failed|succeeded):') { break }
            if ($lines[$j] -match '^\s+(from |at )') { continue }
            Write-Output $lines[$j]
            $shown++
        }
    }
}
if ($failures -gt $MaxEchecs) { Write-Output "... $($failures - $MaxEchecs) autres echecs dans le journal" }

$lines | Where-Object { $_ -match ': error ' } | ForEach-Object { ($_ -replace '\s*\[[^\]]*\]\s*$', '').Trim() } | Select-Object -Unique -First 10
$lines | Where-Object { $_ -match '\bAVERT\b' } | Select-Object -Unique -First 10

# Un bloc de totaux par solution lancee.
$totals = @()
foreach ($line in $lines) {
    if ($line -match '^\s+(total|failed|succeeded|skipped): (\d+)') {
        if ($Matches[1] -eq 'total') { $totals += , @{ total = $Matches[2] } }
        elseif ($totals) { $totals[-1][$Matches[1]] = $Matches[2] }
    }
}
foreach ($t in $totals) { Write-Output ("total {0}, echecs {1}, reussis {2}, ignores {3}" -f $t.total, $t.failed, $t.succeeded, $t.skipped) }
$lines | Where-Object { $_ -match '^FAIL |^DUREE .*\btotal$' } | ForEach-Object { if ($_.Length -gt 160) { $_.Substring(0, 160) } else { $_ } }

Write-Output "journal : $Log"
if ($null -ne $code) { Write-Output "code : $code"; exit $code }
