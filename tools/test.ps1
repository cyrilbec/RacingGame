[CmdletBinding()]
param(
    # bench-si-diff : usage interne de tools/verify.ps1 (banc seulement si le diff touche ce qu'il mesure).
    [Parameter(Mandatory)]
    [ValidateSet('unit', 'architecture', 'docs', 'python', 'headless', 'bench', 'godot', 'unreal', 'tout', 'bench-si-diff')]
    [string[]]$Palier,
    # Fragments de libelle (headless, bench : RG_ONLY), de nom de script (godot) ou de nom complet de test (unit, architecture : --filter FullyQualifiedName~).
    [string[]]$Only = @(),
    [string]$GodotPath = $env:RACINGGAME_GODOT,
    [int]$GodotJobs = 0,
    [switch]$ImportAssets
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
# Avant le premier Write-Host (l'encodage de la sortie est fige ensuite) : journal en UTF-8, comme la suite headless.
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false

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
        # Godot ecrit ses avertissements sur stderr : sans 'Continue', PowerShell 5.1 les prend pour des erreurs fatales (le code de sortie et le journal PASS decident).
        $ErrorActionPreference = 'Continue'
        Invoke-Checked $godot ($displayArguments + @(
            '--path', $clientProject, '--max-fps', '60', '--quit-after', '3600',
            '--log-file', $log, '--script', (Join-Path (Join-Path (Join-Path $PSScriptRoot '..') 'tests/godot') $Script), '--', $mode, $userData
        ) + $ExtraArguments)
        $ErrorActionPreference = 'Stop'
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

# Suite headless et banc par la dll : sortie affichee telle quelle (UTF-8, lue par verify-quick.ps1). Un seuil du banc non tenu
# sort en lignes AVERT (dont leur nombre) avec le code 0 ; un code non nul est toujours un echec.
function Invoke-Headless {
    param([string[]]$Arguments)

    & dotnet @Arguments | Write-Host
    if ($LASTEXITCODE -ne 0) { throw "Echec ($LASTEXITCODE) : dotnet $($Arguments -join ' ')" }
}

# Le banc mesure le temps reel : lance sur demande (palier bench) ou si le diff avec main, les modifications non commitees ou les
# fichiers non suivis touchent ce qu'il mesure (sur main, le diff avec main est vide : seul le travail non commite compte).
function Test-BenchDiff {
    $files = @(git diff --name-only 'main...HEAD') + @(git diff --name-only HEAD) + @(git ls-files --others --exclude-standard)
    $global:LASTEXITCODE = 0
    $pattern = '^src/RacingGame\.(Physics|Session|ForceFeedback|Host)/|^src/RacingGame\.Controls[^/]*/|RealtimePhysicsLoop|Benchmark[^/]*\.cs$|^src/RacingGame\.Physics\.Headless/Bench/'
    return [bool]@($files | Where-Object { $_ -match $pattern })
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

# Un test Godot est retenu si aucun fragment -Only n'est donne, ou si le nom de son script contient l'un d'eux.
function Test-GodotSelected {
    param([string]$Script)

    if (-not $Only) { return $true }
    return [bool]@($Only | Where-Object { $Script -like "*$_*" })
}

# Les scripts de tests/godot qui visent un vehicule recoivent `--vehicle <id>` : la Porsche (reference, nom de dossier d'origine) puis chaque autre package.
function Add-GodotVehicleJobs {
    param([System.Collections.Generic.List[object]]$Jobs, [string]$Name, [string]$Script, [string[]]$Modes, [string[]]$ExtraArguments = @())

    if (-not (Test-GodotSelected $Script)) { return }
    foreach ($id in $vehicleIds) {
        $runName = if ($id -eq $referenceVehicle) { $Name } else { "$Name/$id" }
        $Jobs.Add((New-GodotJob $runName $Script $Modes ($ExtraArguments + @('--vehicle', $id))))
    }
}

function Add-GodotJob {
    param([System.Collections.Generic.List[object]]$Jobs, [string]$Name, [string]$Script, [string[]]$Modes, [string[]]$ExtraArguments = @(), [switch]$Rendered)

    if (-not (Test-GodotSelected $Script)) { return }
    $Jobs.Add((New-GodotJob $Name $Script $Modes $ExtraArguments -Rendered:$Rendered))
}

function Start-GodotJobMode {
    param($Job)

    $mode = $Job.Modes[0]
    $Job.Modes.RemoveAt(0)
    $Job.Mode = $mode
    $userData = Join-Path $Job.AppData 'RacingGame/godot'
    $Job.Log = Join-Path $Job.AppData ($mode.TrimStart('-') + '.log')
    $arguments = @('--headless', '--path', $clientProject, '--max-fps', '60', '--quit-after', '3600',
        '--log-file', $Job.Log, '--script', (Join-Path (Join-Path (Join-Path $PSScriptRoot '..') 'tests/godot') $Job.Script), '--', $mode, $userData) + $Job.ExtraArguments
    $out = Join-Path $Job.AppData ($mode.TrimStart('-'))
    $env:APPDATA = $Job.AppData
    $env:RACINGGAME_USERDATA = Join-Path $Job.AppData 'RacingGame'
    $Job.Process = Start-Process $godot -NoNewWindow -PassThru -RedirectStandardOutput "$out.out" -RedirectStandardError "$out.err" `
        -ArgumentList ($arguments | ForEach-Object { '"' + $_ + '"' })
    $null = $Job.Process.Handle # keeps ExitCode readable once the process has ended
    $Job.Deadline = $null
    $Job.Started = [Diagnostics.Stopwatch]::StartNew()
}

# Les plus longs d'abord, d'apres la passe precedente (durees.txt, ecrit par verify-quick.ps1) ; inconnus en tete.
# Ordre de lancement seulement : aucun verdict n'en depend.
function Get-LongestFirst {
    param([object[]]$Jobs)

    $hints = @{}
    $file = Join-Path $repository 'artifacts/verification/durees.txt'
    if (Test-Path -LiteralPath $file) {
        foreach ($line in Get-Content -LiteralPath $file -Encoding UTF8) {
            if ($line -match '^DUREE  \[([\d.]+) s\] godot/(.+)/[^/]+$') {
                $hints[$Matches[2]] += [double]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture)
            }
        }
    }
    $index = 0
    $Jobs | ForEach-Object {
        [pscustomobject]@{ Job = $_; Seconds = $(if ($hints.ContainsKey($_.Name)) { $hints[$_.Name] } else { [double]::MaxValue }); Index = $index++ }
    } | Sort-Object @{ Expression = 'Seconds'; Descending = $true }, Index | ForEach-Object { $_.Job }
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

# Paliers demandes (tout se developpe ; le banc de tout et de bench-si-diff depend du diff).
$requested = @($Palier | ForEach-Object { $_ } | Select-Object -Unique)
$runUnit = ($requested -contains 'tout') -or ($requested -contains 'unit')
$runArchitecture = ($requested -contains 'tout') -or ($requested -contains 'architecture')
$runDocs = ($requested -contains 'tout') -or ($requested -contains 'docs')
$runPython = ($requested -contains 'tout') -or ($requested -contains 'python')
$runHeadless = ($requested -contains 'tout') -or ($requested -contains 'headless')
$runGodot = ($requested -contains 'tout') -or ($requested -contains 'godot')
$runUnreal = ($requested -contains 'tout') -or ($requested -contains 'unreal')
$benchSiDiff = ($requested -contains 'tout') -or ($requested -contains 'bench-si-diff')
$runBench = ($requested -contains 'bench')
if ($ImportAssets -and -not $runGodot) {
    throw '-ImportAssets requiert le palier godot.'
}
$filtered = [bool]$Only
if ($Only -and -not ($runHeadless -or $runBench -or $runGodot -or $runUnit -or $runArchitecture)) {
    throw '-Only ne s''applique qu''aux paliers unit, architecture, headless, bench et godot.'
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
    # L'executable graphique (sans _console) rend la main aussitot sous PowerShell : les tests semblent finis (journal PASS) alors que Godot reste ouvert.
    $consoleSibling = [IO.Path]::ChangeExtension($godot, $null).TrimEnd('.') + '_console.exe'
    if ($godot -notlike '*_console.exe' -and (Test-Path -LiteralPath $consoleSibling -PathType Leaf)) { $godot = $consoleSibling }
}

$clientProject = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
# Donnees communes : lues ici directement (les jonctions du projet Godot n'existent qu'apres link-content.ps1).
$contentRoot = Join-Path $repository 'content'

$referenceVehicle = '2024_porsche_992_gt3_r'
$vehicleIds = @(Get-ChildItem -Directory -LiteralPath (Join-Path $contentRoot 'vehicles') |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'vehicle.json') -PathType Leaf } |
    Sort-Object { $_.Name -ne $referenceVehicle }, Name | ForEach-Object { $_.Name })
$headlessProject = 'src/RacingGame.Physics.Headless'
$devToolsProject = 'src/RacingGame.DevTools'
$buildOptions = @('--nologo', '-p:UseSharedCompilation=false')
$previousAppData = $env:APPDATA
$previousUserData = $env:RACINGGAME_USERDATA
# RG_ONLY de l'appelant : ignore sans -Only (une passe complete resterait partielle sans le dire) ; avec -Only, il vient de -Only.
$callerOnly = $env:RG_ONLY
if ($callerOnly -and -not $filtered) { Write-Host "RG_ONLY=`"$callerOnly`" ignore (utiliser -Only)." }
$env:RG_ONLY = if ($filtered -and ($runHeadless -or $runBench)) { $Only -join '|' } else { $null }
$env:RG_LIST = $null
$totalWatch = [Diagnostics.Stopwatch]::StartNew()
Push-Location $repository
try {
    # Tests xUnit (plan 126) : en tete, en processus et en parallele ; ordre aleatoire rejouable par RG_TEST_SEED (affichee).
    if ($runUnit -or $runArchitecture) {
        if (-not $env:RG_TEST_SEED) { $env:RG_TEST_SEED = [string](Get-Random -Maximum ([int]::MaxValue)) }
        Write-Host "Graine : $env:RG_TEST_SEED"
        $filterArguments = @(if ($filtered) { '--filter'; ($Only | ForEach-Object { "FullyQualifiedName~$_" }) -join '|'; '--ignore-exit-code'; '8' })
        if ($runUnit) {
            $null = Invoke-Step 'unit' { Invoke-Checked dotnet (@('test', 'tests/unit.slnf', '-c', 'Release') + $buildOptions + $filterArguments) | Write-Host }
        }
        if ($runArchitecture) {
            $null = Invoke-Step 'architecture' { Invoke-Checked dotnet (@('test', 'tests/architecture.slnf', '-c', 'Release') + $buildOptions + $filterArguments) | Write-Host }
        }
    }
    if ($runDocs) {
        $null = Invoke-Step 'docs' {
            Write-Host 'Documentation'
            Invoke-Checked python @('-I', 'tools/check_docs.py')
            Invoke-Checked python @('-I', 'tools/check_plans.py')
        }
    }
    if ($runPython) {
        # Tests Python : ceux que tools/conftest.py laisse collecter ; les sauts affichent leur raison (-rs).
        $null = Invoke-Step 'python' {
            Write-Host 'Tests Python'
            Invoke-Checked python @('-I', '-m', 'pytest', 'tools', '-q', '-rs', '-p', 'no:cacheprovider')
        }
    }

    $needDevTools = $runGodot -and ((-not $filtered) -or (Test-GodotSelected 'verify_stage_replay.gd'))
    $needBuild = $runHeadless -or $runBench -or $benchSiDiff
    if ($needBuild -or $runGodot) {
        Write-Host 'Compilation'
        # Un seul restore de la solution, puis Debug du Client (Godot) et Release du banc en parallele.
        $debugProcess = $null
        if ($runGodot) {
            Invoke-Checked dotnet @('restore', 'RacingGame.sln', '--nologo')
            $debugLog = Join-Path ([IO.Path]::GetTempPath()) "rg-build-debug-$PID.log"
            $debugArguments = @('build', 'src/clients/RacingGame.Client.Godot', '-c', 'Debug', '--no-restore') + $buildOptions
            $debugWatch = [Diagnostics.Stopwatch]::StartNew()
            $debugProcess = Start-Process dotnet -ArgumentList $debugArguments -NoNewWindow -PassThru -RedirectStandardOutput $debugLog
            $null = $debugProcess.Handle
        }
        # Scenarios run optimised: about 5x faster than Debug with the same results.
        $releaseOptions = if ($runGodot) { $buildOptions + '--no-restore' } else { $buildOptions }
        $releaseFailure = $null
        try {
            if ($needBuild -or $needDevTools) {
                Measure-Step 'build release' {
                    if ($needBuild) { Invoke-Checked dotnet (@('build', $headlessProject, '-c', 'Release') + $releaseOptions) }
                    # Outils (plan 125) : --ai-lap des enregistrements Godot.
                    if ($needDevTools) { Invoke-Checked dotnet (@('build', $devToolsProject, '-c', 'Release') + $releaseOptions) }
                }
            }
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
    }

    $scenarios = @("$headlessProject/bin/Release/net10.0/RacingGame.Physics.Headless.dll",
        '--vehicles', (Join-Path $contentRoot 'vehicles'))
    if ($runHeadless) {
        if (-not $filtered) { $null = Invoke-Step 'carte diff' { Invoke-Checked powershell @('-NoProfile', '-File', (Join-Path $PSScriptRoot 'rg-only-from-diff.ps1'), '-Check') } }
        # Une commande : le lanceur parallelise (un processus par controle) et couvre tous les circuits. RG_SKIP de l'appelant transmis.
        $null = Invoke-Step 'headless suite' { Invoke-Headless $scenarios }
    }
    # Banc apres la suite, rien d'autre en parallele.
    if ($runBench -or ($benchSiDiff -and (Test-BenchDiff))) {
        $null = Invoke-Step 'headless banc' { Invoke-Headless ($scenarios + '--bench') }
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

    if ($runGodot) {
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
                Invoke-Checked $godot @('--headless', '--path', $clientProject, '--log-file', (Join-Path $runDirectory 'import.log'), '--import')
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
            if ($needDevTools) {
                # Replays produits par le headless : un tour complet de Sebring (empreintes identiques), un tour de Sebring raccourci dont
                # stage.json diffère (avertissement, 12 s) et un circuit absent du jeu (refus). Aucun n'est conservé hors artifacts/.
                $null = New-Item -ItemType Directory -Path $replayDirectory
                $sebringPackage = Join-Path $contentRoot 'stages/sebring'
                foreach ($variant in @(@{ Stage = 'sebring'; Directory = 'stages_short'; Finish = 335.0 },
                                       @{ Stage = 'sebring_other'; Directory = 'stages_other'; Finish = 335.0 })) {
                    $package = (New-Item -ItemType Directory -Path (Join-Path $replayDirectory "$($variant.Directory)/$($variant.Stage)")).FullName
                    foreach ($file in 'route.json', 'terrain.bin', 'obstacles.json') { Copy-Item (Join-Path $sebringPackage $file) $package }
                    $stage = Get-Content -Raw -Encoding UTF8 (Join-Path $sebringPackage 'stage.json') | ConvertFrom-Json
                    $stage.timing.checkpointsMeters = @()
                    $stage.timing.finishStationMeters = $variant.Finish
                    [IO.File]::WriteAllText((Join-Path $package 'stage.json'), ($stage | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding $false))
                }
                $vehicles = Join-Path $contentRoot 'vehicles'
                $recordings = @(
                    @{ File = 'sebring.rgreplay'; Stage = 'sebring'; Stages = (Join-Path $contentRoot 'stages') },
                    @{ File = 'sebring-court.rgreplay'; Stage = 'sebring'; Stages = (Join-Path $replayDirectory 'stages_short') },
                    @{ File = 'autre-circuit.rgreplay'; Stage = 'sebring_other'; Stages = (Join-Path $replayDirectory 'stages_other') })
                foreach ($recording in $recordings) {
                    $recordingArguments = @("$devToolsProject/bin/Release/net10.0/RacingGame.DevTools.dll", '--vehicles', $vehicles, '--stages', $recording.Stages, '--ai-lap', '2024_porsche_992_gt3_r',
                        '--stage', $recording.Stage, '--record', (Join-Path $replayDirectory $recording.File))
                    $outputBase = Join-Path $replayDirectory $recording.File
                    $process = Start-Process dotnet -NoNewWindow -PassThru -RedirectStandardOutput "$outputBase.out" -RedirectStandardError "$outputBase.err" `
                        -ArgumentList ($recordingArguments | ForEach-Object { '"' + $_ + '"' })
                    $null = $process.Handle # keeps ExitCode readable once the process has ended
                    $script:recordingProcesses += [pscustomobject]@{ Process = $process; File = $recording.File; Output = $outputBase }
                }
            }

            $jobs = [System.Collections.Generic.List[object]]::new()
            Add-GodotVehicleJobs $jobs 'fuel-menu-test' 'verify_fuel_menu.gd' @('--fuel-menu')
            Add-GodotVehicleJobs $jobs 'wiper-test' 'verify_wiper.gd' @('--wiper')
            Add-GodotVehicleJobs $jobs 'tire-deformation-test' 'verify_tire_deformation.gd' @('--tire-deformation')
            Add-GodotVehicleJobs $jobs 'tire-emissions-test' 'verify_tire_emissions.gd' @('--tire-emissions')
            Add-GodotVehicleJobs $jobs 'free-camera-test' 'verify_free_camera.gd' @('--free-camera')
            Add-GodotJob $jobs 'skidmarks-test' 'verify_skidmarks.gd' @('--skidmarks') -Rendered
            # Un processus par circuit : un seul pour tous etait le test le plus long de la passe.
            foreach ($stageFolder in Get-ChildItem -Directory -LiteralPath (Join-Path $contentRoot 'stages') | Sort-Object Name) {
                if (-not (Test-Path -LiteralPath (Join-Path $stageFolder.FullName 'stage.json') -PathType Leaf)) { continue }
                Add-GodotJob $jobs "stage-materials-test/$($stageFolder.Name)" 'verify_stage_materials.gd' @('--stage-materials') @('--stage', $stageFolder.Name)
            }
            Add-GodotJob $jobs 'wildlife-test' 'verify_wildlife.gd' @('--wildlife')
            # Un controle par circuit qui declare des arbres 3D (vegetation.json) : un circuit importe est pris sans modifier ce fichier.
            foreach ($stageFolder in Get-ChildItem -Directory -LiteralPath (Join-Path $contentRoot 'stages') | Sort-Object Name) {
                if (-not (Test-Path -LiteralPath (Join-Path $stageFolder.FullName 'vegetation.json') -PathType Leaf)) { continue }
                Add-GodotJob $jobs "vegetation/$($stageFolder.Name)" 'verify_vegetation.gd' @('--vegetation') @('--stage', $stageFolder.Name)
            }
            # Un controle par circuit qui declare des objets de bord de piste (trackside.json).
            foreach ($stageFolder in Get-ChildItem -Directory -LiteralPath (Join-Path $contentRoot 'stages') | Sort-Object Name) {
                if (-not (Test-Path -LiteralPath (Join-Path $stageFolder.FullName 'trackside.json') -PathType Leaf)) { continue }
                Add-GodotJob $jobs "trackside/$($stageFolder.Name)" 'verify_trackside.gd' @('--trackside') @('--stage', $stageFolder.Name)
            }
            # Un controle par circuit qui declare des rubans de chaussee (ribbons.json).
            foreach ($stageFolder in Get-ChildItem -Directory -LiteralPath (Join-Path $contentRoot 'stages') | Sort-Object Name) {
                if (-not (Test-Path -LiteralPath (Join-Path $stageFolder.FullName 'ribbons.json') -PathType Leaf)) { continue }
                Add-GodotJob $jobs "ribbons/$($stageFolder.Name)" 'verify_ribbons.gd' @('--ribbons') @('--stage', $stageFolder.Name)
            }
            Add-GodotJob $jobs 'rubber-overlay-test' 'verify_rubber_overlay.gd' @('--rubber-overlay') -Rendered
            Add-GodotJob $jobs 'wet-track-test' 'verify_wet_track.gd' @('--wet-track') -Rendered
            Add-GodotJob $jobs 'rain-render-test' 'verify_rain_render.gd' @('--rain-render') -Rendered
            Add-GodotVehicleJobs $jobs 'dashboard-leds-test' 'verify_dashboard_leds.gd' @('--dashboard-leds')
            Add-GodotVehicleJobs $jobs 'dashboard-display-test' 'verify_dashboard_display.gd' @('--dashboard-display')
            Add-GodotJob $jobs 'render-look-test' 'verify_render_look.gd' @('--render-look')
            Add-GodotJob $jobs 'sebring-stage-test' 'verify_sebring_stage.gd' @('--sebring', '--porsche')
            Add-GodotVehicleJobs $jobs 'center-mirror-test' 'verify_center_mirror.gd' @('--center-mirror') @('mirror')
            Add-GodotJob $jobs 'center-mirror-overrides-test' 'verify_center_mirror.gd' @('--center-mirror') @('mirror', '--mirror-overrides')
            Add-GodotJob $jobs 'mirror-schedule-0' 'verify_mirror_schedule.gd' @('--mirror-schedule') @('2', '0')
            Add-GodotJob $jobs 'mirror-schedule-1' 'verify_mirror_schedule.gd' @('--mirror-schedule') @('1', '1')
            Add-GodotJob $jobs 'mirror-schedule-2' 'verify_mirror_schedule.gd' @('--mirror-schedule') @('2', '6')
            Add-GodotJob $jobs 'mirror-schedule-3' 'verify_mirror_schedule.gd' @('--mirror-schedule') @('3', '2')
            Add-GodotJob $jobs 'mirror-schedule-4' 'verify_mirror_schedule.gd' @('--mirror-schedule') @('2', '6', '1', '1')
            Add-GodotJob $jobs 'mirror-schedule-5' 'verify_mirror_schedule.gd' @('--mirror-schedule') @('1', '1', '0')
            # Reflet de carrosserie rendu pour de bon (fenetre exigee) : la zone de carrosserie change quand la voiture roule, aux sondes 1, 2 et 6.
            Add-GodotJob $jobs 'probe-refresh-1' 'verify_probe_refresh.gd' @('--probe-refresh') @('1') -Rendered
            Add-GodotJob $jobs 'probe-refresh-2' 'verify_probe_refresh.gd' @('--probe-refresh') @('2') -Rendered
            Add-GodotJob $jobs 'probe-refresh-6' 'verify_probe_refresh.gd' @('--probe-refresh') @('6') -Rendered

            if ($filtered -and $jobs.Count -eq 0 -and -not $needDevTools) {
                throw "-Only $($Only -join ', ') : aucun test Godot ne correspond."
            }
            $packet = @($jobs | Where-Object { -not $_.Rendered -and $sequentialGodot -notcontains $_.Name })
            try { Invoke-GodotPacket (Get-LongestFirst $packet) $godotJobs } catch { Add-Failure 'godot paquet' $_ }
            # Seuls : d'abord $sequentialGodot, puis les tests rendus (meme arguments qu'Invoke-GodotTest). Un echec n'arrete pas les suivants.
            $alone = @($jobs | Where-Object { $_ -notin $packet -and -not $_.Rendered }) + @($jobs | Where-Object { $_.Rendered })
            foreach ($job in $alone) {
                try { Invoke-GodotTest $job.Name $job.Script @($job.Modes) $job.ExtraArguments -Rendered:$job.Rendered }
                catch { Add-Failure "godot $($job.Name)" $_ }
            }
        }

        if ($needDevTools) {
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
                        (Join-Path $replayDirectory 'sebring.rgreplay'), (Join-Path $replayDirectory 'sebring-court.rgreplay'),
                        (Join-Path $replayDirectory 'autre-circuit.rgreplay'))
                }
                $null = Invoke-Step 'godot replay-cli' {
                    # Lancement en ligne de commande (jeu normal, sans script) : godot --path <client> -- --replay <fichier>.
                    $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path $runDirectory 'replay-cli')).FullName
                    $env:RACINGGAME_USERDATA = Join-Path $env:APPDATA 'RacingGame'
                    $cliLog = Join-Path $env:APPDATA 'replay-cli.log'
                    $pattern = 'Replay playback: 2024_porsche_992_gt3_r on sebring'
                    Invoke-Checked $godot @('--headless', '--path', $clientProject, '--max-fps', '60', '--quit-after', '240', '--log-file', $cliLog,
                        '--', '--replay', (Join-Path $replayDirectory 'sebring-court.rgreplay'))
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
        }
    }
    Write-Host 'Validation terminee.'
}
catch {
    # Etape bloquante (compilation, import, mode chantier...) : la validation s'arrete, l'echec rejoint le recapitulatif.
    Add-Failure 'arret' $_
}
finally {
    $env:APPDATA = $previousAppData
    $env:RACINGGAME_USERDATA = $previousUserData
    $env:RG_ONLY = $callerOnly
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
    # Recapitulatif : tous les echecs de la passe, une ligne FAIL chacun (affichee par verify-quick.ps1).
    if ($script:stepFailures.Count -gt 0) {
        Write-Host "Echecs de la validation : $($script:stepFailures.Count)"
        foreach ($failure in $script:stepFailures) { Write-Host "FAIL  $failure" }
        exit 1
    }
}
