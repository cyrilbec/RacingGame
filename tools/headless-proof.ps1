# Preuve de determinisme : passes completes de la suite headless, une apres l'autre, dans des conditions differentes,
# comparees a la premiere (compare-headless.ps1). Une passe hors 'isa' avec un ecart : code de retour 1.
# Usage : ./tools/headless-proof.ps1 [-Quick] [-Passes repos1,charge] [-OutputDirectory <dossier>]
#                                    [-Jobs <n>] [-Burners <n>] [-BelowNormal]
#   Journaux (<nom>.log) et resultats (<nom>.tsv) : artifacts/headless-proof/<date-heure>/ par defaut.
#   Machine partagee : -Jobs borne RG_JOBS des passes qui ne le fixent pas (affinite2 et jobs1 gardent le leur),
#   -Burners le nombre de bruleurs de la passe 'charge' (defaut : un par processeur logique),
#   -BelowNormal lance compilation, suite et bruleurs en priorite inferieure a la normale.
[CmdletBinding()]
param(
    [string[]]$Passes,
    [switch]$Quick,
    [string]$OutputDirectory,
    [ValidateRange(0, 1024)][int]$Jobs = 0,
    [ValidateRange(-1, 1024)][int]$Burners = -1,
    [switch]$BelowNormal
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

if ($Burners -lt 0) { $Burners = [Environment]::ProcessorCount }

Push-Location $repository
$saved = @{}
foreach ($name in $managed) { $saved[$name] = [Environment]::GetEnvironmentVariable($name) }
# La classe 'inferieure a la normale' se transmet aux processus enfants ; elle est rendue a la fin.
$self = Get-Process -Id $PID
$priority = $self.PriorityClass
try {
    if ($BelowNormal) { $self.PriorityClass = 'BelowNormal' }
    if (-not $OutputDirectory) { $OutputDirectory = "artifacts/headless-proof/$(Get-Date -Format 'yyyyMMdd-HHmmss')" }
    $OutputDirectory = (New-Item -ItemType Directory -Force -Path $OutputDirectory).FullName
    Write-Host "Preuve headless : $($Passes -join ', '). Dossier : $OutputDirectory"
    if ($env:RG_ONLY -or $env:RG_SKIP) { Write-Host "AVERT  suite filtree (RG_ONLY=`"$env:RG_ONLY`", RG_SKIP=`"$env:RG_SKIP`") : preuve partielle." }
    $jobsText = if ($Jobs -gt 0) { "$Jobs" } else { 'defaut' }
    $priorityText = (Get-Process -Id $PID).PriorityClass
    Write-Host "Conditions : processeurs $([Environment]::ProcessorCount), RG_JOBS $jobsText, bruleurs de la passe charge $Burners, priorite $priorityText."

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
        if ($Jobs -gt 0) { $env:RG_JOBS = "$Jobs" }
        if ($settings.ContainsKey($pass)) {
            foreach ($entry in $settings[$pass].GetEnumerator()) { [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value) }
        }
        $env:RG_RESULTS = $results

        $command = "dotnet `"$dll`" --vehicles content/vehicles > `"$log`" 2>&1"
        # Affinite 2 coeurs (masque 3), heritee par les processus de controle.
        if ($pass -eq 'affinite2') { $command = "start `"`" /affinity 3 /b /wait $command" }

        $spawned = @()
        $watch = [Diagnostics.Stopwatch]::StartNew()
        try {
            if ($pass -eq 'charge') {
                # Un bruleur par processeur logique (-Burners : moins) ; il s'arrete aussi seul si ce script disparait.
                $loop = "while (Get-Process -Id $PID -ErrorAction SilentlyContinue) { `$end = [DateTime]::UtcNow.AddSeconds(2); while ([DateTime]::UtcNow -lt `$end) { } }"
                $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($loop))
                for ($i = 0; $i -lt $Burners; $i++) {
                    $burner = Start-Process powershell -WindowStyle Hidden -PassThru -ArgumentList '-NoProfile', '-EncodedCommand', $encoded
                    $spawned += $burner
                    if ($BelowNormal) { $burner.PriorityClass = 'BelowNormal' }
                }
                Write-Host "$pass : $($spawned.Count) bruleur(s) lance(s)"
            }
            $process = Start-Process cmd.exe -NoNewWindow -PassThru -ArgumentList "/d /s /c `"$command`""
            $null = $process.Handle
            $process.WaitForExit()
        }
        finally {
            $watch.Stop()
            foreach ($burner in $spawned) { Stop-Process -Id $burner.Id -Force -Confirm:$false -ErrorAction SilentlyContinue }
            if ($spawned) {
                $left = @($spawned | Where-Object { -not $_.WaitForExit(10000) })
                Write-Host "$pass : bruleurs arretes, $($left.Count) restant(s)"
                if ($left) { $failed = $true }
            }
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
    if ($BelowNormal) { $self.PriorityClass = $priority }
    Pop-Location
}
if ($failed) { exit 1 }
exit 0
