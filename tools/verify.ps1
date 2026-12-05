[CmdletBinding()]
param(
    [string]$GodotPath = $env:RACINGGAME_GODOT,
    [switch]$HeadlessOnly,
    [switch]$ImportAssets,
    [int]$GodotJobs = 0,
    [ValidateSet('godot', 'unreal', 'all')]
    [string]$Client = 'godot'
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot

function Invoke-Checked {
    param([string]$Executable, [string[]]$Arguments)

    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Echec ($LASTEXITCODE) : $Executable $($Arguments -join ' ')"
    }
}

# Ligne DUREE lue par tools/verify-quick.ps1.
function Write-Duree {
    param([string]$Name, [TimeSpan]$Elapsed)

    $seconds = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0:0.0}', $Elapsed.TotalSeconds)
    Write-Host "DUREE  [$seconds s] $Name"
}

# Une etape imprime sa duree meme si elle echoue.
function Measure-Step {
    param([string]$Name, [scriptblock]$Body)

    $stopwatch = [Diagnostics.Stopwatch]::StartNew()
    try { & $Body }
    finally {
        $stopwatch.Stop()
        Write-Duree $Name $stopwatch.Elapsed
    }
}

# Echecs relevés sans arreter la validation : recapitules a la fin (lignes FAIL), code de retour 1.
$script:stepFailures = [System.Collections.Generic.List[string]]::new()
function Add-Failure {
    param([string]$Name, $ErrorRecord)

    $message = if ($ErrorRecord -is [Management.Automation.ErrorRecord]) { $ErrorRecord.Exception.Message } else { [string]$ErrorRecord }
    $script:stepFailures.Add("$Name : $message")
    Write-Host "Etape en echec ($Name), la validation continue : $message"
}

# Etape dont l'echec n'empeche pas les suivantes : mesuree, echec releve, suite de la validation. Retourne $true si elle a reussi.
function Invoke-Step {
    param([string]$Name, [scriptblock]$Body)

    try { Measure-Step $Name $Body; return $true }
    catch { Add-Failure $Name $_; return $false }
}

function Invoke-GodotTest {
    param([string]$Name, [string]$Script, [string[]]$Modes, [string[]]$ExtraArguments = @(), [switch]$Rendered)

    $env:APPDATA = (New-Item -ItemType Directory -Force -Path (Join-Path $runDirectory $Name)).FullName
    $userData = Join-Path $env:APPDATA 'RacingGame/godot'
    # Le dossier de l'hote (HostPaths) vient de .NET, qui ignore APPDATA : sans cette variable, tous les tests partageraient le dossier reel (verrou, reglages de l'utilisateur).
    $env:RACINGGAME_USERDATA = Join-Path $env:APPDATA 'RacingGame'
    foreach ($mode in $Modes) {
        $log = Join-Path $env:APPDATA ($mode.TrimStart('-') + '.log')
        $displayArguments = @(if (-not $Rendered) { '--headless' })
        $lancement = [Diagnostics.Stopwatch]::StartNew()
        Invoke-Checked $godot ($displayArguments + @(
            '--path', $client, '--max-fps', '60', '--quit-after', '3600',
            '--log-file', $log, '--script', (Join-Path (Join-Path $PSScriptRoot 'godot') $Script), '--', $mode, $userData
        ) + $ExtraArguments)
        # Le journal peut etre cree et rempli apres la sortie du processus Godot : attente bornee (60 s) de la confirmation ou de l'echec.
        $deadline = [DateTime]::UtcNow.AddSeconds(60)
        while ([DateTime]::UtcNow -lt $deadline -and -not ((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern '^(PASS|FAIL)  ' -Quiet))) { Start-Sleep -Milliseconds 200 }
        if (-not (Test-Path -LiteralPath $log)) {
            throw "Journal Godot absent apres 60 s pour $Name ($mode) : $log"
        }
        if (-not (Select-String -LiteralPath $log -Pattern '^PASS  ' -Quiet)) {
            throw "Aucune confirmation de reussite pour $Name ($mode). Journal : $log"
        }
        $lancement.Stop()
        Write-Duree "godot/$Name/$($mode.TrimStart('-'))" $lancement.Elapsed
    }
}

# Les scripts verify_*.gd qui visent un vehicule recoivent `--vehicle <id>` : la Porsche (reference, nom de dossier d'origine) puis chaque autre package.
function Invoke-GodotVehicleTest {
    param([string]$Name, [string]$Script, [string[]]$Modes, [string[]]$ExtraArguments = @())

    foreach ($id in $vehicleIds) {
        $runName = if ($id -eq $referenceVehicle) { $Name } else { "$Name/$id" }
        Invoke-GodotTest $runName $Script $Modes ($ExtraArguments + @('--vehicle', $id))
    }
}

# Tests Godot en parallele : une tache par test, ses modes s'enchainent dans le meme AppData.
function New-GodotJob {
    param([string]$Name, [string]$Script, [string[]]$Modes, [string[]]$ExtraArguments = @(), [switch]$Rendered)

    [pscustomobject]@{
        Name = $Name; Script = $Script; Modes = [System.Collections.Generic.List[string]]$Modes; ExtraArguments = $ExtraArguments
        Rendered = [bool]$Rendered
        AppData = (New-Item -ItemType Directory -Path (Join-Path $runDirectory $Name)).FullName
        Process = $null; Mode = $null; Log = $null; Deadline = $null; Started = $null
    }
}

function Add-GodotVehicleJobs {
    param([System.Collections.Generic.List[object]]$Jobs, [string]$Name, [string]$Script, [string[]]$Modes, [string[]]$ExtraArguments = @())

    foreach ($id in $vehicleIds) {
        $runName = if ($id -eq $referenceVehicle) { $Name } else { "$Name/$id" }
        $Jobs.Add((New-GodotJob $runName $Script $Modes ($ExtraArguments + @('--vehicle', $id))))
    }
}

function Start-GodotJobMode {
    param($Job)

    $mode = $Job.Modes[0]
    $Job.Modes.RemoveAt(0)
    $Job.Mode = $mode
    $userData = Join-Path $Job.AppData 'RacingGame/godot'
    $Job.Log = Join-Path $Job.AppData ($mode.TrimStart('-') + '.log')
    $arguments = @('--headless', '--path', $client, '--max-fps', '60', '--quit-after', '3600',
        '--log-file', $Job.Log, '--script', (Join-Path (Join-Path $PSScriptRoot 'godot') $Job.Script), '--', $mode, $userData) + $Job.ExtraArguments
    $out = Join-Path $Job.AppData ($mode.TrimStart('-'))
    $env:APPDATA = $Job.AppData
    $env:RACINGGAME_USERDATA = Join-Path $Job.AppData 'RacingGame'
    $Job.Process = Start-Process $godot -NoNewWindow -PassThru -RedirectStandardOutput "$out.out" -RedirectStandardError "$out.err" `
        -ArgumentList ($arguments | ForEach-Object { '"' + $_ + '"' })
    $null = $Job.Process.Handle # keeps ExitCode readable once the process has ended
    $Job.Deadline = $null
    $Job.Started = [Diagnostics.Stopwatch]::StartNew()
}

# Execute les taches par paquet de $Limit processus ; collecte les echecs, lance l'exception une fois tout le paquet termine.
function Invoke-GodotPacket {
    param([object[]]$Jobs, [int]$Limit)

    $queue = [System.Collections.Generic.Queue[object]]::new()
    foreach ($job in $Jobs) { $queue.Enqueue($job) }
    $active = [System.Collections.Generic.List[object]]::new()
    $failures = @()
    while ($queue.Count -gt 0 -or $active.Count -gt 0) {
        while ($active.Count -lt $Limit -and $queue.Count -gt 0) {
            $job = $queue.Dequeue()
            Start-GodotJobMode $job
            $active.Add($job)
        }
        foreach ($job in @($active)) {
            if (-not $job.Process.HasExited) { continue }
            if ($null -eq $job.Deadline) { $job.Deadline = [DateTime]::UtcNow.AddSeconds(60) }
            # Le journal peut etre cree et rempli apres la sortie du processus Godot : attente bornee (60 s) de la confirmation ou de l'echec.
            $confirmed = (Test-Path -LiteralPath $job.Log) -and (Select-String -LiteralPath $job.Log -Pattern '^(PASS|FAIL)  ' -Quiet)
            if (-not $confirmed -and [DateTime]::UtcNow -lt $job.Deadline) { continue }
            $success = $job.Process.ExitCode -eq 0 -and (Test-Path -LiteralPath $job.Log) -and (Select-String -LiteralPath $job.Log -Pattern '^PASS  ' -Quiet)
            $job.Started.Stop()
            Write-Duree "godot/$($job.Name)/$($job.Mode.TrimStart('-'))" $job.Started.Elapsed
            if (-not $success) {
                $failures += "$($job.Name) ($($job.Mode))"
                $null = $active.Remove($job)
            } elseif ($job.Modes.Count -gt 0) {
                Start-GodotJobMode $job # meme AppData : write puis read
            } else {
                $null = $active.Remove($job)
            }
        }
        Start-Sleep -Milliseconds 200
    }
    if ($failures) { throw "Echec des tests Godot : $($failures -join ', '). Journaux : $runDirectory" }
}

# -Client : Godot (defaut), Unreal, ou les deux. -HeadlessOnly ne lance ni l'un ni l'autre ; la validation C# reste commune.
$runGodot = (-not $HeadlessOnly) -and ($Client -ne 'unreal')
$runUnreal = (-not $HeadlessOnly) -and ($Client -in 'unreal', 'all')
if ($ImportAssets -and -not $runGodot) {
    throw '-ImportAssets requiert les controles Godot.'
}

if ($runGodot) {
    if (-not $GodotPath) {
        throw 'Indiquer le chemin de Godot .NET avec -GodotPath ou RACINGGAME_GODOT.'
    }
    $godot = (Resolve-Path -LiteralPath $GodotPath).Path
    if (Test-Path -LiteralPath $godot -PathType Container) {
        # A folder: take the Godot .NET console executable it holds.
        $console = Get-ChildItem -LiteralPath $godot -Filter 'Godot_v*_mono_win64_console.exe' | Sort-Object Name | Select-Object -Last 1
        if (-not $console) { throw "Aucune console Godot .NET dans $godot." }
        $godot = $console.FullName
    }
}

$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
# Donnees communes : lues ici directement (les jonctions du projet Godot n'existent qu'apres link-content.ps1).
$contentRoot = Join-Path $repository 'content'
# Mode chantier : tant que le marqueur existe, la validation complete est refusee ; -HeadlessOnly reste permis.
$chantierMarker = Join-Path $repository 'src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker'
if (-not $HeadlessOnly -and (Test-Path -LiteralPath $chantierMarker -PathType Leaf)) {
    throw 'Mode chantier ouvert : validation complete refusee (supprimer fingerprints/chantier-calibrage.marker pour clore le chantier), -HeadlessOnly seulement.'
}

$referenceVehicle = '2024_porsche_992_gt3_r'
$vehicleIds = @(Get-ChildItem -Directory -LiteralPath (Join-Path $contentRoot 'vehicles') |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'vehicle.json') -PathType Leaf } |
    Sort-Object { $_.Name -ne $referenceVehicle }, Name | ForEach-Object { $_.Name })
$headlessProject = 'src/RacingGame.Physics.Headless'
$buildOptions = @('--nologo', '-p:UseSharedCompilation=false')
$previousAppData = $env:APPDATA
$previousUserData = $env:RACINGGAME_USERDATA
# RG_ONLY sert a l'iteration : une validation complete l'ignore, sinon elle serait partielle sans le dire.
$callerOnly = $env:RG_ONLY
if ($callerOnly) { Write-Host "RG_ONLY=`"$callerOnly`" ignore pour la validation complete." }
$env:RG_ONLY = $null
$env:RG_LIST = $null
# Exclus des lots par RG_SKIP (fragments ASCII : ce fichier n'a pas de BOM) ; chacun s'affiche « SKIP ». IA : chrono optimal d'Imola, ~60 s.
$quickSkip = 'apprentissage en boucle'
$callerSkip = $env:RG_SKIP

$totalWatch = [Diagnostics.Stopwatch]::StartNew()
Push-Location $repository
try {
    $null = Invoke-Step 'documentation' {
        Write-Host 'Documentation'
        Invoke-Checked python @('-I', 'tools/check_docs.py')
        Invoke-Checked python @('-I', '-m', 'unittest', 'discover', '-s', 'tools/content/assetto_corsa', '-p', 'test_import_ac_track.py')
    }
    Write-Host 'Compilation et scenarios C#'
    # Run complet : un seul restore de la solution, puis Debug du Client (Godot) et Release du banc en parallele.
    # Debug(Client) + Release(Headless) couvrent ensemble tous les projets de RacingGame.sln.
    $debugProcess = $null
    if (-not $HeadlessOnly) {
        Invoke-Checked dotnet @('restore', 'RacingGame.sln', '--nologo')
    }
    if ($runGodot) {
        $debugLog = Join-Path ([IO.Path]::GetTempPath()) "rg-build-debug-$PID.log"
        $debugArguments = @('build', 'src/clients/RacingGame.Client.Godot', '-c', 'Debug', '--no-restore') + $buildOptions
        $debugWatch = [Diagnostics.Stopwatch]::StartNew()
        $debugProcess = Start-Process dotnet -ArgumentList $debugArguments -NoNewWindow -PassThru -RedirectStandardOutput $debugLog
        $null = $debugProcess.Handle
    }
    # Scenarios run optimised: about 5x faster than Debug with the same results.
    $releaseOptions = if ($HeadlessOnly) { $buildOptions } else { $buildOptions + '--no-restore' }
    $releaseFailure = $null
    try {
        Measure-Step 'build release' { Invoke-Checked dotnet (@('build', $headlessProject, '-c', 'Release') + $releaseOptions) }
    } catch { $releaseFailure = $_ }
    if ($debugProcess) {
        $debugProcess.WaitForExit()
        $debugWatch.Stop()
        Get-Content -LiteralPath $debugLog | Write-Host
        Remove-Item -LiteralPath $debugLog -ErrorAction SilentlyContinue
        Write-Duree 'build debug' $debugWatch.Elapsed
        if ($debugProcess.ExitCode -ne 0) { throw "Echec ($($debugProcess.ExitCode)) : dotnet $($debugArguments -join ' ')" }
    }
    if ($releaseFailure) { throw $releaseFailure }

    $null = Invoke-Step 'carte diff' { Invoke-Checked powershell @('-NoProfile', '-File', (Join-Path $PSScriptRoot 'rg-only-from-diff.ps1'), '-Check') }
    $scenarios = @("$headlessProject/bin/Release/net10.0/RacingGame.Physics.Headless.dll",
        '--vehicles', (Join-Path $contentRoot 'vehicles'))

    $null = Invoke-Step 'headless lots' {
        # Each run is split into shards (RG_SHARD=i/n): separate processes started together, logs printed in order at the end.
        # RG_SKIP : controles trop longs pour la passe rapide ($quickSkip), gardes par la suite headless complete (dotnet run, fin de plan).
        # Controles longs (70 a 90 s chacun) : un processus chacun (RG_ONLY), exclus des lots de la suite, qu'ils allongeaient
        # au hasard de la repartition modulo (lots de 180 s contre 60 s). Fragments ASCII uniques (RG_LIST=1 pour verifier).
        $heavyChecks = @('identiques au bit', 'IA mouill', 'gt3_cup : wet', 'pneus pluie : compos')
        $runs = @(@{ Name = 'suite'; Arguments = $scenarios; Shards = [Math]::Max(1, [Math]::Min([Environment]::ProcessorCount - 2, 8))
            Skip = (@($quickSkip) + $heavyChecks) -join '|' })
        for ($h = 0; $h -lt $heavyChecks.Count; $h++) {
            $runs += @{ Name = "long$($h + 1)"; Arguments = $scenarios; Shards = 1; Only = $heavyChecks[$h]; Skip = $quickSkip }
        }
        # Shipped stages, then the test-only stages kept with the headless project (three checks each).
        @((Join-Path $contentRoot 'stages'), (Join-Path $repository "$headlessProject/fixtures/stages")) |
            Where-Object { Test-Path -LiteralPath $_ -PathType Container } |
            ForEach-Object { Get-ChildItem -Directory -LiteralPath $_ } | ForEach-Object {
            if (Test-Path -LiteralPath (Join-Path $_.FullName 'stage.json') -PathType Leaf) {
                $runs += @{ Name = $_.Name; Arguments = $scenarios + @('--stage', $_.Name); Shards = 3; Skip = $quickSkip }
            }
        }
        $shardDirectory = (New-Item -ItemType Directory -Path "artifacts/verification/headless-$([guid]::NewGuid())" -Force).FullName
        $previousShard = $env:RG_SHARD
        $shards = foreach ($run in $runs) {
            for ($i = 0; $i -lt $run.Shards; $i++) {
                $env:RG_SHARD = "$i/$($run.Shards)"
                $env:RG_SKIP = $run.Skip
                $env:RG_ONLY = $run.Only
                $log = Join-Path $shardDirectory "$($run.Name)-$i"
                $process = Start-Process dotnet -NoNewWindow -PassThru -RedirectStandardOutput "$log.out" -RedirectStandardError "$log.err" `
                    -ArgumentList ($run.Arguments | ForEach-Object { '"' + $_ + '"' })
                $null = $process.Handle # keeps ExitCode readable once the process has ended
                [pscustomobject]@{ Process = $process; Log = $log; Label = "$($run.Name) $($i + 1)/$($run.Shards)" }
            }
        }
        $env:RG_SHARD = $previousShard
        $env:RG_SKIP = $callerSkip
        $env:RG_ONLY = $null
        $failedShards = @()
        foreach ($shard in $shards) {
            $shard.Process.WaitForExit()
            Get-Content -LiteralPath "$($shard.Log).out", "$($shard.Log).err" -Encoding UTF8 | ForEach-Object { Write-Host $_ }
            if ($shard.Process.ExitCode -ne 0) { $failedShards += "$($shard.Label) (code $($shard.Process.ExitCode))" }
        }
        if ($failedShards) { throw "Echec des scenarios : $($failedShards -join ', '). Journaux : $shardDirectory" }
    }

    $null = Invoke-Step 'headless isoles' {
        # Controles de duree (RunIsolated) : sautes par les lots ci-dessus, mesurees ici seules, sans autre processus de validation.
        $expectedIsolated = 9 # eau (Step), plats de pneu, retard des axes (boucle pilote : image, puis canal rapide), deux cadences FFB temps reel et trois mesures d'allocation et de pire cas ; a mettre a jour a chaque RunIsolated ajoute dans Program.cs
        $previousOnly = $env:RG_ONLY
        $env:RG_ONLY = 'hors lot parallel'
        try {
            $isolated = @(& dotnet @scenarios | ForEach-Object { Write-Host $_; $_ })
            if ($LASTEXITCODE -ne 0) { throw "Echec des controles de duree isoles (code $LASTEXITCODE)" }
            $isolatedPassed = @($isolated | Select-String -SimpleMatch 'PASS').Count
            if ($isolatedPassed -lt $expectedIsolated) { throw "Controles de duree isoles executes : $isolatedPassed sur $expectedIsolated attendus (filtre RG_ONLY obsolete ?)" }
        } finally { $env:RG_ONLY = $previousOnly }
    }

    if ($runUnreal) {
        # Unreal absent : validation partielle signalee (AVERT), sans echec.
        $findUnreal = Join-Path (Join-Path $PSScriptRoot 'unreal') 'find-unreal.ps1'
        $LASTEXITCODE = 0
        $unrealRoot = @(& $findUnreal 2>$null | Select-Object -First 1)
        $unrealFound = ($LASTEXITCODE -eq 0) -and [bool]$unrealRoot
        if (-not $unrealFound) {
            Write-Host 'AVERT  Unreal Engine 5.5 introuvable : validation Unreal partielle (publication du Host, build et tests Unreal non lances).'
        }
        else {
            $null = Invoke-Step 'unreal host' { Invoke-Checked powershell @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path (Join-Path $PSScriptRoot 'native') 'publish-host.ps1')) }
            $null = Invoke-Step 'unreal build' { Invoke-Checked powershell @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path (Join-Path $PSScriptRoot 'unreal') 'build.ps1')) }
            $null = Invoke-Step 'unreal test' { Invoke-Checked powershell @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path (Join-Path $PSScriptRoot 'unreal') 'test.ps1')) }
        }
    }

    if (-not $runGodot) {
        Write-Host $(if ($HeadlessOnly) { 'Validation C# terminee. Les controles Godot restent a executer.' } else { 'Controles Godot non demandes (-Client unreal).' })
        return
    }

    $runDirectory = (New-Item -ItemType Directory -Path "artifacts/verification/$([guid]::NewGuid())" -Force).FullName
    $replayDirectory = Join-Path $runDirectory 'replays'
    Write-Host "Tests Godot. Journaux : $runDirectory"
    # Jonctions du contenu commun dans le projet Godot : avant tout lancement Godot.
    Invoke-Checked powershell @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path (Join-Path $PSScriptRoot 'content') 'link-content.ps1'))
    # Ressources hors de git (magasin <depot>-ressources) : un manque est signale sans echec.
    $assetCheck = @(& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path (Join-Path $PSScriptRoot 'content') 'sync-assets.ps1') -Check)
    if ($LASTEXITCODE -ne 0) { Write-Host "AVERT  Ressources hors de git incompletes ($($assetCheck[-1])) : lancer ./tools/content/sync-assets.ps1." }
    $global:LASTEXITCODE = 0
    if ($ImportAssets) {
        Measure-Step 'godot import' {
            $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path $runDirectory 'import')).FullName
            Invoke-Checked $godot @('--headless', '--path', $client, '--log-file', (Join-Path $runDirectory 'import.log'), '--import')
        }
    }
    # Tests Godot : le paquet (sans rendu, hors $sequentialGodot) tourne $godotJobs processus a la fois, avec les trois enregistrements ;
    # les tests rendus et ceux de $sequentialGodot passent ensuite seuls, puis 'enregistrements' attend la fin des --ai-lap.
    $defaultGodotJobs = 4
    $godotJobs = if ($GodotJobs -gt 0) { $GodotJobs } else { $defaultGodotJobs }
    # Tests executes seuls, avec la raison mesuree de chaque ajout (aucun a ce jour).
    $sequentialGodot = @()
    $recordingProcesses = @()
    Measure-Step 'godot tests' {
        # Replays produits par le headless : un tour complet d'Imola (empreintes identiques), un tour d'Imola raccourci dont
        # stage.json diffère (avertissement, 12 s) et un circuit absent du jeu (refus). Aucun n'est conservé hors artifacts/.
        $null = New-Item -ItemType Directory -Path $replayDirectory
        $imolaPackage = Join-Path $contentRoot 'stages/imola_2024'
        foreach ($variant in @(@{ Stage = 'imola_2024'; Directory = 'stages_short'; Finish = 335.0 },
                               @{ Stage = 'imola_other'; Directory = 'stages_other'; Finish = 335.0 })) {
            $package = (New-Item -ItemType Directory -Path (Join-Path $replayDirectory "$($variant.Directory)/$($variant.Stage)")).FullName
            foreach ($file in 'route.json', 'terrain.bin', 'obstacles.json') { Copy-Item (Join-Path $imolaPackage $file) $package }
            $stage = Get-Content -Raw -Encoding UTF8 (Join-Path $imolaPackage 'stage.json') | ConvertFrom-Json
            $stage.timing.checkpointsMeters = @()
            $stage.timing.finishStationMeters = $variant.Finish
            [IO.File]::WriteAllText((Join-Path $package 'stage.json'), ($stage | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding $false))
        }
        $vehicles = Join-Path $contentRoot 'vehicles'
        $recordings = @(
            @{ File = 'imola.rgreplay'; Stage = 'imola_2024'; Stages = (Join-Path $contentRoot 'stages') },
            @{ File = 'imola-court.rgreplay'; Stage = 'imola_2024'; Stages = (Join-Path $replayDirectory 'stages_short') },
            @{ File = 'autre-circuit.rgreplay'; Stage = 'imola_other'; Stages = (Join-Path $replayDirectory 'stages_other') })
        foreach ($recording in $recordings) {
            $recordingArguments = @($scenarios[0], '--vehicles', $vehicles, '--stages', $recording.Stages, '--ai-lap', '2024_porsche_992_gt3_r',
                '--stage', $recording.Stage, '--record', (Join-Path $replayDirectory $recording.File))
            $outputBase = Join-Path $replayDirectory $recording.File
            $process = Start-Process dotnet -NoNewWindow -PassThru -RedirectStandardOutput "$outputBase.out" -RedirectStandardError "$outputBase.err" `
                -ArgumentList ($recordingArguments | ForEach-Object { '"' + $_ + '"' })
            $null = $process.Handle # keeps ExitCode readable once the process has ended
            $script:recordingProcesses += [pscustomobject]@{ Process = $process; File = $recording.File; Output = $outputBase }
        }

        $jobs = [System.Collections.Generic.List[object]]::new()
        Add-GodotVehicleJobs $jobs 'fuel-menu-test' 'verify_fuel_menu.gd' @('--fuel-menu')
        Add-GodotVehicleJobs $jobs 'wiper-test' 'verify_wiper.gd' @('--wiper')
        Add-GodotVehicleJobs $jobs 'tire-deformation-test' 'verify_tire_deformation.gd' @('--tire-deformation')
        Add-GodotVehicleJobs $jobs 'tire-emissions-test' 'verify_tire_emissions.gd' @('--tire-emissions')
        Add-GodotVehicleJobs $jobs 'free-camera-test' 'verify_free_camera.gd' @('--free-camera')
        $jobs.Add((New-GodotJob 'skidmarks-test' 'verify_skidmarks.gd' @('--skidmarks') -Rendered))
        $jobs.Add((New-GodotJob 'stage-materials-test' 'verify_stage_materials.gd' @('--stage-materials')))
        # Un controle par circuit qui declare des arbres 3D (vegetation.json) : un circuit importe est pris sans modifier ce fichier.
        foreach ($stageFolder in Get-ChildItem -Directory -LiteralPath (Join-Path $contentRoot 'stages') | Sort-Object Name) {
            if (-not (Test-Path -LiteralPath (Join-Path $stageFolder.FullName 'vegetation.json') -PathType Leaf)) { continue }
            $jobs.Add((New-GodotJob "vegetation/$($stageFolder.Name)" 'verify_vegetation.gd' @('--vegetation') @('--stage', $stageFolder.Name)))
        }
        # Un controle par circuit qui declare des objets de bord de piste (trackside.json).
        foreach ($stageFolder in Get-ChildItem -Directory -LiteralPath (Join-Path $contentRoot 'stages') | Sort-Object Name) {
            if (-not (Test-Path -LiteralPath (Join-Path $stageFolder.FullName 'trackside.json') -PathType Leaf)) { continue }
            $jobs.Add((New-GodotJob "trackside/$($stageFolder.Name)" 'verify_trackside.gd' @('--trackside') @('--stage', $stageFolder.Name)))
        }
        $jobs.Add((New-GodotJob 'rubber-overlay-test' 'verify_rubber_overlay.gd' @('--rubber-overlay') -Rendered))
        $jobs.Add((New-GodotJob 'wet-track-test' 'verify_wet_track.gd' @('--wet-track') -Rendered))
        $jobs.Add((New-GodotJob 'rain-render-test' 'verify_rain_render.gd' @('--rain-render') -Rendered))
        Add-GodotVehicleJobs $jobs 'dashboard-leds-test' 'verify_dashboard_leds.gd' @('--dashboard-leds')
        Add-GodotVehicleJobs $jobs 'dashboard-display-test' 'verify_dashboard_display.gd' @('--dashboard-display')
        $jobs.Add((New-GodotJob 'imola-stage-test' 'verify_imola_stage.gd' @('--imola', '--porsche')))
        Add-GodotVehicleJobs $jobs 'center-mirror-test' 'verify_center_mirror.gd' @('--center-mirror') @('mirror')

        $packet = @($jobs | Where-Object { -not $_.Rendered -and $sequentialGodot -notcontains $_.Name })
        try { Invoke-GodotPacket $packet $godotJobs } catch { Add-Failure 'godot paquet' $_ }
        # Seuls : d'abord $sequentialGodot, puis les tests rendus (meme arguments qu'Invoke-GodotTest). Un echec n'arrete pas les suivants.
        $alone = @($jobs | Where-Object { $_ -notin $packet -and -not $_.Rendered }) + @($jobs | Where-Object { $_.Rendered })
        foreach ($job in $alone) {
            try { Invoke-GodotTest $job.Name $job.Script @($job.Modes) $job.ExtraArguments -Rendered:$job.Rendered }
            catch { Add-Failure "godot $($job.Name)" $_ }
        }
    }

    # Le rejeu lit les trois enregistrements : sans eux, ses tests n'ont pas de sens.
    $recorded = Invoke-Step 'enregistrements' {
        $failedRecordings = @()
        foreach ($recording in $script:recordingProcesses) {
            $recording.Process.WaitForExit()
            if ($recording.Process.ExitCode -ne 0) { $failedRecordings += $recording.File }
        }
        if ($failedRecordings) { throw "Echec des enregistrements : $($failedRecordings -join ', '). Journaux : $replayDirectory" }
    }

    if ($recorded) {
        $null = Invoke-Step 'godot replay' {
            Invoke-GodotTest 'stage-replay-test' 'verify_stage_replay.gd' @('--stage-replay') @(
                (Join-Path $replayDirectory 'imola.rgreplay'), (Join-Path $replayDirectory 'imola-court.rgreplay'),
                (Join-Path $replayDirectory 'autre-circuit.rgreplay'))
        }
        $null = Invoke-Step 'godot replay-cli' {
            # Lancement en ligne de commande (jeu normal, sans script) : godot --path <client> -- --replay <fichier>.
            $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path $runDirectory 'replay-cli')).FullName
            $env:RACINGGAME_USERDATA = Join-Path $env:APPDATA 'RacingGame'
            $cliLog = Join-Path $env:APPDATA 'replay-cli.log'
            $pattern = 'Replay playback: 2024_porsche_992_gt3_r on imola_2024'
            Invoke-Checked $godot @('--headless', '--path', $client, '--max-fps', '60', '--quit-after', '240', '--log-file', $cliLog,
                '--', '--replay', (Join-Path $replayDirectory 'imola-court.rgreplay'))
            # Le journal peut etre cree apres la sortie du processus Godot : attente bornee (60 s), comme Invoke-GodotTest.
            $deadline = [DateTime]::UtcNow.AddSeconds(60)
            while ([DateTime]::UtcNow -lt $deadline -and -not ((Test-Path -LiteralPath $cliLog) -and (Select-String -LiteralPath $cliLog -Pattern $pattern -Quiet))) {
                Start-Sleep -Milliseconds 200
            }
            if (-not ((Test-Path -LiteralPath $cliLog) -and (Select-String -LiteralPath $cliLog -Pattern $pattern -Quiet))) {
                throw "Le lancement --replay n'a pas demarre le rejeu. Journal : $cliLog"
            }
        }
    } else {
        Add-Failure 'godot replay' 'non lance : enregistrements en echec'
    }
    Write-Host 'Validation automatisee terminee.'
}
catch {
    # Etape bloquante (compilation, import, mode chantier...) : la validation s'arrete, l'echec rejoint le recapitulatif.
    Add-Failure 'arret' $_
}
finally {
    $env:APPDATA = $previousAppData
    $env:RACINGGAME_USERDATA = $previousUserData
    $env:RG_ONLY = $callerOnly
    $env:RG_SKIP = $callerSkip
    # Godot de cette passe encore ouverts (fermeture bloquée apres PASS, vu sur rubber-overlay-test) : ils gardent la sortie de
    # l'appelant ouverte. Signales puis arretes ; a corriger a la source si la ligne AVERT revient.
    if ($runDirectory) {
        $leftovers = @(Get-CimInstance Win32_Process -Filter "Name LIKE 'Godot%'" -ErrorAction SilentlyContinue |
            Where-Object { $_.CommandLine -and $_.CommandLine.Contains($runDirectory) })
        foreach ($leftover in $leftovers) {
            Write-Host "AVERT  Godot reste ouvert apres son test, arrete : $($leftover.CommandLine)"
            Stop-Process -Id $leftover.ProcessId -Force -ErrorAction SilentlyContinue
        }
    }
    Pop-Location
    $totalWatch.Stop()
    Write-Duree 'total' $totalWatch.Elapsed
    # Recapitulatif : tous les echecs de la passe, une ligne FAIL chacun (affichee par verify-quick.ps1). Ici et non apres le bloc :
    # le return de -HeadlessOnly sort du script sans executer ce qui suit le finally.
    if ($script:stepFailures.Count -gt 0) {
        Write-Host "Echecs de la validation : $($script:stepFailures.Count)"
        foreach ($failure in $script:stepFailures) { Write-Host "FAIL  $failure" }
        exit 1
    }
}
