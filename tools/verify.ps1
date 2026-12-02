[CmdletBinding()]
param(
    [string]$GodotPath = $env:RACINGGAME_GODOT,
    [switch]$HeadlessOnly,
    [switch]$ImportAssets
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

# Ligne DUREE lue par tools/verify-quick.ps1 (contrat-durees.md, plan 33).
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

function Invoke-GodotTest {
    param([string]$Name, [string]$Script, [string[]]$Modes, [string[]]$ExtraArguments = @(), [switch]$Rendered)

    $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path $runDirectory $Name)).FullName
    $userData = Join-Path $env:APPDATA 'Godot/app_userdata/RacingGame'
    foreach ($mode in $Modes) {
        $log = Join-Path $env:APPDATA ($mode.TrimStart('-') + '.log')
        $displayArguments = @(if (-not $Rendered) { '--headless' })
        $lancement = [Diagnostics.Stopwatch]::StartNew()
        Invoke-Checked $godot ($displayArguments + @(
            '--path', $client, '--max-fps', '60', '--quit-after', '3600',
            '--log-file', $log, '--script', (Join-Path $PSScriptRoot $Script), '--', $mode, $userData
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

if ($HeadlessOnly -and $ImportAssets) {
    throw '-ImportAssets requiert les controles Godot.'
}

if (-not $HeadlessOnly) {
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

$client = Join-Path $repository 'src/RacingGame.Client'
# Mode chantier (plan 31) : tant que le marqueur existe, la validation complete est refusee ; -HeadlessOnly reste permis.
$chantierMarker = Join-Path $repository 'src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker'
if (-not $HeadlessOnly -and (Test-Path -LiteralPath $chantierMarker -PathType Leaf)) {
    throw 'Mode chantier ouvert : validation complete refusee (supprimer fingerprints/chantier-calibrage.marker au prompt 19), -HeadlessOnly seulement.'
}

$referenceVehicle = '2024_porsche_992_gt3_r'
$vehicleIds = @(Get-ChildItem -Directory -LiteralPath (Join-Path $client 'vehicles') |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'vehicle.json') -PathType Leaf } |
    Sort-Object { $_.Name -ne $referenceVehicle }, Name | ForEach-Object { $_.Name })
$headlessProject = 'src/RacingGame.Physics.Headless'
$buildTarget = if ($HeadlessOnly) { $headlessProject } else { 'RacingGame.sln' }
$buildOptions = @('--nologo', '-p:UseSharedCompilation=false')
$previousAppData = $env:APPDATA
# RG_ONLY sert a l'iteration : une validation complete l'ignore, sinon elle serait partielle sans le dire.
$callerOnly = $env:RG_ONLY
if ($callerOnly) { Write-Host "RG_ONLY=`"$callerOnly`" ignore pour la validation complete." }
$env:RG_ONLY = $null
$env:RG_LIST = $null

$totalWatch = [Diagnostics.Stopwatch]::StartNew()
Push-Location $repository
try {
    Measure-Step 'documentation' {
        Write-Host 'Documentation'
        Invoke-Checked python @('-I', 'tools/check_docs.py')
        Invoke-Checked python @('-I', '-m', 'unittest', 'discover', '-s', 'tools/assetto_corsa', '-p', 'test_import_ac_track.py')
    }
    Write-Host 'Compilation et scenarios C#'
    # The full run still compiles the whole solution (client included) in Debug.
    if (-not $HeadlessOnly) {
        Measure-Step 'build debug' { Invoke-Checked dotnet (@('build', $buildTarget, '-c', 'Debug') + $buildOptions) }
    }
    # Scenarios run optimised: about 5x faster than Debug with the same results.
    Measure-Step 'build release' { Invoke-Checked dotnet (@('build', $headlessProject, '-c', 'Release') + $buildOptions) }

    # Catalogue des controles (CATALOGUE.md) : doit suivre le banc compile, avant les scenarios.
    Measure-Step 'catalogue' { Invoke-Checked powershell @('-NoProfile', '-File', (Join-Path $PSScriptRoot 'headless-catalogue.ps1'), '-Check', '-NoBuild') }
    $scenarios = @("$headlessProject/bin/Release/net10.0/RacingGame.Physics.Headless.dll",
        '--vehicles', (Join-Path $client 'vehicles'))

    Measure-Step 'headless lots' {
        # Each run is split into shards (RG_SHARD=i/n): separate processes started together, logs printed in order at the end.
        $runs = @(@{ Name = 'suite'; Arguments = $scenarios; Shards = [Math]::Max(1, [Math]::Min([Environment]::ProcessorCount - 2, 8)) })
        # Shipped stages, then the test-only stages kept with the headless project (three checks each).
        @((Join-Path $client 'stages'), (Join-Path $repository "$headlessProject/fixtures/stages")) |
            Where-Object { Test-Path -LiteralPath $_ -PathType Container } |
            ForEach-Object { Get-ChildItem -Directory -LiteralPath $_ } | ForEach-Object {
            if (Test-Path -LiteralPath (Join-Path $_.FullName 'stage.json') -PathType Leaf) {
                $runs += @{ Name = $_.Name; Arguments = $scenarios + @('--stage', $_.Name); Shards = 3 }
            }
        }
        $shardDirectory = (New-Item -ItemType Directory -Path "artifacts/verification/headless-$([guid]::NewGuid())" -Force).FullName
        $previousShard = $env:RG_SHARD
        $shards = foreach ($run in $runs) {
            for ($i = 0; $i -lt $run.Shards; $i++) {
                $env:RG_SHARD = "$i/$($run.Shards)"
                $log = Join-Path $shardDirectory "$($run.Name)-$i"
                $process = Start-Process dotnet -NoNewWindow -PassThru -RedirectStandardOutput "$log.out" -RedirectStandardError "$log.err" `
                    -ArgumentList ($run.Arguments | ForEach-Object { '"' + $_ + '"' })
                $null = $process.Handle # keeps ExitCode readable once the process has ended
                [pscustomobject]@{ Process = $process; Log = $log; Label = "$($run.Name) $($i + 1)/$($run.Shards)" }
            }
        }
        $env:RG_SHARD = $previousShard
        $failedShards = @()
        foreach ($shard in $shards) {
            $shard.Process.WaitForExit()
            Get-Content -LiteralPath "$($shard.Log).out", "$($shard.Log).err" -Encoding UTF8 | ForEach-Object { Write-Host $_ }
            if ($shard.Process.ExitCode -ne 0) { $failedShards += $shard.Label }
        }
        if ($failedShards) { throw "Echec des scenarios : $($failedShards -join ', '). Journaux : $shardDirectory" }
    }

    Measure-Step 'headless isoles' {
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

    if ($HeadlessOnly) {
        Write-Host 'Validation C# terminee. Les controles Godot restent a executer.'
        return
    }

    $runDirectory = (New-Item -ItemType Directory -Path "artifacts/verification/$([guid]::NewGuid())" -Force).FullName
    $replayDirectory = Join-Path $runDirectory 'replays'
    Write-Host "Tests Godot. Journaux : $runDirectory"
    if ($ImportAssets) {
        Measure-Step 'godot import' {
            $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path $runDirectory 'import')).FullName
            Invoke-Checked $godot @('--headless', '--path', $client, '--log-file', (Join-Path $runDirectory 'import.log'), '--import')
        }
    }
    Measure-Step 'godot tests' {
        Invoke-GodotTest 'controls-ui-test' 'verify_controls_ui.gd' @('write', 'read')
        Invoke-GodotTest 'controls-simulator-test' 'verify_controls_simulator.gd' @('--controls-simulator')
        Invoke-GodotTest 'ffb-ui-test' 'verify_ffb_ui.gd' @('write', 'read')
        Invoke-GodotTest 'tires-ui-test' 'verify_tires_ui.gd' @('--tires-ui')
        Invoke-GodotVehicleTest 'fuel-menu-test' 'verify_fuel_menu.gd' @('--fuel-menu')
        Invoke-GodotVehicleTest 'wiper-test' 'verify_wiper.gd' @('--wiper')
        Invoke-GodotVehicleTest 'tire-deformation-test' 'verify_tire_deformation.gd' @('--tire-deformation')
        Invoke-GodotVehicleTest 'tire-emissions-test' 'verify_tire_emissions.gd' @('--tire-emissions')
        Invoke-GodotVehicleTest 'free-camera-test' 'verify_free_camera.gd' @('--free-camera')
        Invoke-GodotTest 'skidmarks-test' 'verify_skidmarks.gd' @('--skidmarks') -Rendered
        Invoke-GodotTest 'stage-materials-test' 'verify_stage_materials.gd' @('--stage-materials')
        Invoke-GodotTest 'rubber-overlay-test' 'verify_rubber_overlay.gd' @('--rubber-overlay') -Rendered
        Invoke-GodotTest 'wet-track-test' 'verify_wet_track.gd' @('--wet-track') -Rendered
        Invoke-GodotTest 'rain-render-test' 'verify_rain_render.gd' @('--rain-render') -Rendered
        Invoke-GodotVehicleTest 'dashboard-leds-test' 'verify_dashboard_leds.gd' @('--dashboard-leds')
        Invoke-GodotVehicleTest 'dashboard-display-test' 'verify_dashboard_display.gd' @('--dashboard-display')
        Invoke-GodotTest 'imola-stage-test' 'verify_imola_stage.gd' @('--imola', '--porsche')
        Invoke-GodotVehicleTest 'center-mirror-test' 'verify_center_mirror.gd' @('--center-mirror') @('mirror')
    }

    Measure-Step 'enregistrements' {
        # Replays produits par le headless : un tour complet d'Imola (empreintes identiques), un tour d'Imola raccourci dont
        # stage.json diffère (avertissement, 12 s) et un circuit absent du jeu (refus). Aucun n'est conservé hors artifacts/.
        $null = New-Item -ItemType Directory -Path $replayDirectory
        $imolaPackage = Join-Path $client 'stages/imola_2024'
        foreach ($variant in @(@{ Stage = 'imola_2024'; Directory = 'stages_short'; Finish = 335.0 },
                               @{ Stage = 'imola_other'; Directory = 'stages_other'; Finish = 335.0 })) {
            $package = (New-Item -ItemType Directory -Path (Join-Path $replayDirectory "$($variant.Directory)/$($variant.Stage)")).FullName
            foreach ($file in 'route.json', 'terrain.bin', 'obstacles.json') { Copy-Item (Join-Path $imolaPackage $file) $package }
            $stage = Get-Content -Raw -Encoding UTF8 (Join-Path $imolaPackage 'stage.json') | ConvertFrom-Json
            $stage.timing.checkpointsMeters = @()
            $stage.timing.finishStationMeters = $variant.Finish
            [IO.File]::WriteAllText((Join-Path $package 'stage.json'), ($stage | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding $false))
        }
        $vehicles = Join-Path $client 'vehicles'
        $recordings = @(
            @{ File = 'imola.rgreplay'; Stage = 'imola_2024'; Stages = (Join-Path $client 'stages') },
            @{ File = 'imola-court.rgreplay'; Stage = 'imola_2024'; Stages = (Join-Path $replayDirectory 'stages_short') },
            @{ File = 'autre-circuit.rgreplay'; Stage = 'imola_other'; Stages = (Join-Path $replayDirectory 'stages_other') })
        foreach ($recording in $recordings) {
            Invoke-Checked dotnet @($scenarios[0], '--vehicles', $vehicles, '--stages', $recording.Stages, '--ai-lap', '2024_porsche_992_gt3_r',
                '--stage', $recording.Stage, '--record', (Join-Path $replayDirectory $recording.File))
        }
    }

    Measure-Step 'godot replay' {
        Invoke-GodotTest 'stage-replay-test' 'verify_stage_replay.gd' @('--stage-replay') @(
            (Join-Path $replayDirectory 'imola.rgreplay'), (Join-Path $replayDirectory 'imola-court.rgreplay'),
            (Join-Path $replayDirectory 'autre-circuit.rgreplay'))

        # Lancement en ligne de commande (jeu normal, sans script) : godot --path <client> -- --replay <fichier>.
        $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path $runDirectory 'replay-cli')).FullName
        $cliLog = Join-Path $env:APPDATA 'replay-cli.log'
        Invoke-Checked $godot @('--headless', '--path', $client, '--max-fps', '60', '--quit-after', '240', '--log-file', $cliLog,
            '--', '--replay', (Join-Path $replayDirectory 'imola-court.rgreplay'))
        if (-not (Select-String -LiteralPath $cliLog -Pattern 'Replay playback: 2024_porsche_992_gt3_r on imola_2024' -Quiet)) {
            throw "Le lancement --replay n'a pas demarre le rejeu. Journal : $cliLog"
        }
    }
    Write-Host 'Validation automatisee terminee.'
}
finally {
    $env:APPDATA = $previousAppData
    $env:RG_ONLY = $callerOnly
    Pop-Location
    $totalWatch.Stop()
    Write-Duree 'total' $totalWatch.Elapsed
}
