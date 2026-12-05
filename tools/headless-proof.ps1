# Preuve de determinisme : passes completes de la suite headless, une apres l'autre, dans des conditions differentes,
# comparees a la premiere (compare-headless.ps1). Une passe hors 'isa' avec un ecart : code de retour 1.
# Usage : ./tools/headless-proof.ps1 [-Quick] [-Passes repos1,charge] [-OutputDirectory <dossier>]
#   Journaux (<nom>.log) et resultats (<nom>.tsv) : artifacts/headless-proof/<date-heure>/ par defaut.
[CmdletBinding()]
param(
    [string[]]$Passes,
    [switch]$Quick,
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
$repository = Split-Path -Parent $PSScriptRoot
$invariant = [Globalization.CultureInfo]::InvariantCulture

$all = 'repos1', 'repos2', 'repos3', 'repos4', 'repos5', 'charge', 'affinite2', 'jobs1', 'fr', 'tr', 'inverse', 'melange', 'isa'
if ($Passes) { $Passes = @($Passes | ForEach-Object { $_.Split(',') } | ForEach-Object { $_.Trim() } | Where-Object { $_ }) }
elseif ($Quick) { $Passes = 'repos1', 'repos2', 'charge', 'melange' }
else { $Passes = $all }
$unknown = @($Passes | Where-Object { $all -notcontains $_ })
if ($unknown) { throw "Passe(s) inconnue(s) : $($unknown -join ', '). Passes : $($all -join ', ')" }

$settings = @{
    jobs1     = @{ RG_JOBS = '1' }
    affinite2 = @{ RG_JOBS = '2' }
    fr        = @{ RG_CULTURE = 'fr-FR' }
    tr        = @{ RG_CULTURE = 'tr-TR' }
    inverse   = @{ RG_ORDER = 'reverse' }
    melange   = @{ RG_ORDER = 'shuffle' }
    isa       = @{ DOTNET_EnableAVX512F = '0'; DOTNET_EnableAVX2 = '0'; DOTNET_EnableFMA = '0' }
}
# Reglages propres a une passe : ceux de l'appelant sont ecartes, puis restaures. RG_ONLY et RG_SKIP restent transmis (essais).
$managed = 'RG_JOBS', 'RG_ORDER', 'RG_CULTURE', 'RG_RESULTS', 'RG_LIST', 'DOTNET_EnableAVX512F', 'DOTNET_EnableAVX2', 'DOTNET_EnableFMA'

Push-Location $repository
$saved = @{}
foreach ($name in $managed) { $saved[$name] = [Environment]::GetEnvironmentVariable($name) }
try {
    if (-not $OutputDirectory) { $OutputDirectory = "artifacts/headless-proof/$(Get-Date -Format 'yyyyMMdd-HHmmss')" }
    $OutputDirectory = (New-Item -ItemType Directory -Force -Path $OutputDirectory).FullName
    Write-Host "Preuve headless : $($Passes -join ', '). Dossier : $OutputDirectory"
    if ($env:RG_ONLY -or $env:RG_SKIP) { Write-Host "AVERT  suite filtree (RG_ONLY=`"$env:RG_ONLY`", RG_SKIP=`"$env:RG_SKIP`") : preuve partielle." }

    $project = 'src/RacingGame.Physics.Headless'
    $build = @(& dotnet build $project -c Release --nologo '-p:UseSharedCompilation=false')
    if ($LASTEXITCODE -ne 0) { $build | Write-Host; throw "Echec de la compilation ($LASTEXITCODE)" }
    $dll = "$project/bin/Release/net10.0/RacingGame.Physics.Headless.dll"

    $reference = Join-Path $OutputDirectory 'repos1.tsv'
    if ($Passes -notcontains 'repos1' -and -not (Test-Path -LiteralPath $reference)) { $reference = Join-Path $OutputDirectory "$($Passes[0]).tsv" }
    # La reference passe en premier.
    $first = [IO.Path]::GetFileNameWithoutExtension($reference)
    $Passes = @($Passes | Where-Object { $_ -eq $first }) + @($Passes | Where-Object { $_ -ne $first })

    $summary = @()
    $failed = $false
    foreach ($pass in $Passes) {
        $results = Join-Path $OutputDirectory "$pass.tsv"
        $log = Join-Path $OutputDirectory "$pass.log"
        if (Test-Path -LiteralPath $results) { Remove-Item -LiteralPath $results -Confirm:$false }
        foreach ($name in $managed) { [Environment]::SetEnvironmentVariable($name, $null) }
        if ($settings.ContainsKey($pass)) {
            foreach ($entry in $settings[$pass].GetEnumerator()) { [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value) }
        }
        $env:RG_RESULTS = $results

        $command = "dotnet `"$dll`" --vehicles content/vehicles > `"$log`" 2>&1"
        # Affinite 2 coeurs (masque 3), heritee par les processus de controle.
        if ($pass -eq 'affinite2') { $command = "start `"`" /affinity 3 /b /wait $command" }

        $burners = @()
        $watch = [Diagnostics.Stopwatch]::StartNew()
        try {
            if ($pass -eq 'charge') {
                # Un bruleur par processeur logique ; il s'arrete aussi seul si ce script disparait.
                $loop = "while (Get-Process -Id $PID -ErrorAction SilentlyContinue) { `$end = [DateTime]::UtcNow.AddSeconds(2); while ([DateTime]::UtcNow -lt `$end) { } }"
                $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($loop))
                for ($i = 0; $i -lt [Environment]::ProcessorCount; $i++) {
                    $burners += Start-Process powershell -WindowStyle Hidden -PassThru -ArgumentList '-NoProfile', '-EncodedCommand', $encoded
                }
            }
            $process = Start-Process cmd.exe -NoNewWindow -PassThru -ArgumentList "/d /s /c `"$command`""
            $null = $process.Handle
            $process.WaitForExit()
        }
        finally {
            $watch.Stop()
            foreach ($burner in $burners) { Stop-Process -Id $burner.Id -Force -Confirm:$false -ErrorAction SilentlyContinue }
        }
        $seconds = [string]::Format($invariant, '{0:0.0}', $watch.Elapsed.TotalSeconds)
        $order = Select-String -LiteralPath $log -Pattern 'RG_ORDER=shuffle:\d+' -Encoding UTF8 | Select-Object -First 1
        if ($order) { Write-Host "$pass : $($order.Matches[0].Value)" }

        if (-not (Test-Path -LiteralPath $results) -or -not (Test-Path -LiteralPath $reference)) {
            $line = "$pass : aucun resultat comparable (code $($process.ExitCode), $seconds s), journal : $log"
            $failed = $true
        }
        else {
            $count = @([IO.File]::ReadAllLines($results) | Where-Object { $_ -and -not $_.StartsWith('#') }).Count
            $comparison = @(& (Join-Path $PSScriptRoot 'compare-headless.ps1') -Reference $reference -Candidate $results)
            $differences = $LASTEXITCODE
            $comparison | Where-Object { $_ -notlike 'ECARTS *' } | ForEach-Object { Write-Host $_ }
            $gaps = ($comparison | Where-Object { $_ -match '^ECARTS (\d+) ' } | ForEach-Object { [int]($_.Split(' ')[1]) } | Measure-Object -Sum).Sum
            $line = "$pass : $count controles, $seconds s, $gaps ecart(s)"
            if ($differences -ne 0 -and $pass -ne 'isa') { $failed = $true }
        }
        Write-Host $line
        $summary += $line
    }
    Write-Host 'Resume :'
    $summary | ForEach-Object { Write-Host $_ }
}
finally {
    foreach ($name in $managed) { [Environment]::SetEnvironmentVariable($name, $saved[$name]) }
    Pop-Location
}
if ($failed) { exit 1 }
exit 0
