# Passes repetees de tools/test.ps1 pour rechercher un non-determinisme ou une dependance d'ordre (plan 127).
# Usage : ./tools/test-passes.ps1 -Palier <liste> -Passes <n> [-Charge] [-Only <fragments>]
#   Chaque passe lance test.ps1 avec une graine RG_TEST_SEED tiree au hasard (affichee, pour rejouer la passe).
#   -Charge : la derniere passe tourne sous charge (un processus de calcul par processeur logique, priorite inferieure a la normale).
#   Journaux : artifacts/test-passes/<date-heure>/passe-<n>.log. Tableau final : duree et tests en echec de chaque passe.
#   Code de retour 1 des le premier echec (les passes suivantes ne sont pas lancees).
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string[]]$Palier,
    [Parameter(Mandatory)][ValidateRange(1, 1000)][int]$Passes,
    [switch]$Charge,
    [string[]]$Only = @()
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$repository = Split-Path -Parent $PSScriptRoot
$invariant = [Globalization.CultureInfo]::InvariantCulture
$paliers = @($Palier | ForEach-Object { $_.Split(',') } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$directory = (New-Item -ItemType Directory -Force -Path (Join-Path $repository "artifacts/test-passes/$(Get-Date -Format 'yyyyMMdd-HHmmss')")).FullName
$command = "& './tools/test.ps1' -Palier $($paliers -join ',')"
if ($Only.Count -gt 0) { $command += " -Only $(($Only | ForEach-Object { "'$_'" }) -join ',')" }
Write-Host "Passes : $Passes de [$($paliers -join ', ')]$(if ($Charge) { ', la derniere sous charge' }). Journaux : $directory"

# Un processus de calcul par processeur logique : il s'arrete seul si ce script disparait.
function Start-Burners {
    $loop = "while (Get-Process -Id $PID -ErrorAction SilentlyContinue) { `$end = [DateTime]::UtcNow.AddSeconds(2); while ([DateTime]::UtcNow -lt `$end) { } }"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($loop))
    $burners = @()
    for ($i = 0; $i -lt [Environment]::ProcessorCount; $i++) {
        $burner = Start-Process powershell -WindowStyle Hidden -PassThru -ArgumentList '-NoProfile', '-EncodedCommand', $encoded
        $burner.PriorityClass = 'BelowNormal'
        $burners += $burner
    }
    return $burners
}

$rows = @()
$failed = $false
$savedSeed = $env:RG_TEST_SEED
Push-Location $repository
try {
    for ($pass = 1; $pass -le $Passes; $pass++) {
        $seed = [string](Get-Random -Maximum ([int]::MaxValue))
        $loaded = $Charge -and $pass -eq $Passes
        $log = Join-Path $directory "passe-$pass.log"
        Write-Host "Passe $pass/$Passes : graine $seed$(if ($loaded) { ', sous charge' })"
        $env:RG_TEST_SEED = $seed
        $burners = @()
        $watch = [Diagnostics.Stopwatch]::StartNew()
        try {
            if ($loaded) { $burners = @(Start-Burners); Write-Host "  $($burners.Count) processus de calcul lances" }
            $process = Start-Process powershell -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err" `
                -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command', $command
            $null = $process.Handle
            $process.WaitForExit()
        }
        finally {
            $watch.Stop()
            foreach ($burner in $burners) { Stop-Process -Id $burner.Id -Force -Confirm:$false -ErrorAction SilentlyContinue }
        }
        $code = $process.ExitCode
        $tests = @()
        if (Test-Path -LiteralPath $log) {
            $tests = @(Select-String -LiteralPath $log -Pattern '^failed ' -Encoding UTF8 |
                ForEach-Object { ($_.Line -replace '^failed ', '' -replace ' \(\d+(\.\d+)?\s?m?s[^)]*\)\s*$', '') } | Select-Object -Unique)
        }
        $seconds = [string]::Format($invariant, '{0:0.0}', $watch.Elapsed.TotalSeconds)
        $rows += [pscustomobject]@{ Passe = $pass; Graine = $seed; Charge = $loaded; Secondes = $seconds; Code = $code; Echecs = $tests }
        if ($code -ne 0) {
            $failed = $true
            Write-Host "  echec (code $code) apres $seconds s, journal : $log"
            break
        }
        Write-Host "  reussie en $seconds s"
    }
}
finally {
    $env:RG_TEST_SEED = $savedSeed
    Pop-Location
}

Write-Host 'Resume :'
foreach ($row in $rows) {
    $state = if ($row.Code -eq 0) { 'OK' } else { 'ECHEC' }
    Write-Host ("  passe {0} : graine {1}, {2} s, {3}{4}" -f $row.Passe, $row.Graine, $row.Secondes, $state, $(if ($row.Charge) { ', sous charge' } else { '' }))
    foreach ($test in $row.Echecs) { Write-Host "    FAIL  $test" }
}
if ($failed) { exit 1 }
exit 0
