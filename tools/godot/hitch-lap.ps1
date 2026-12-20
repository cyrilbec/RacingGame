param(
    [string]$Stage = 'sebring',
    [string]$Vehicle = '2024_porsche_992_gt3_r',
    [ValidateSet('Bas', 'Moyen', 'Haut', 'Ultra')][string]$Quality = 'Haut',
    [string]$Replay,
    [double]$ThresholdMs = 50,
    [double]$FailMs = 250,
    # Allocations managees du fil principal tolerees en course (Ko/s, apres 5 s de roulage ; 0 : aucune, ni collection). Cliquet : 18,8 Ko/s
    # mesures a Sebring le 2026-12-19 ; textes du HUD supprimes (0,5 a 0,9 Ko/s), reste GameHost.UpdateAudio (une cinquantaine de Ko
    # par a-coup, quelques fois par tour, hors client) : 2 Ko/s ; a baisser quand l'audio n'alloue plus.
    [double]$AllocBudgetKbps = 2,
    [double]$WarmupSeconds = 15,
    [string[]]$Off,
    # Reglages de l'hote imposes dans le dossier isole, par nom de HostRenderSetting : "SceneryLevel=1,GrassDensity=75".
    [string]$Settings,
    [switch]$ColdCache,
    # Survol : la camera parcourt la ligne mediane (route.json) au lieu du rejeu ; profil du temps d'image par tranche de tour.
    [switch]$Fly,
    # Trace dotnet-trace du jeu (fil principal, code manage) de -TraceSeconds, -TraceDelay secondes apres le debut du rejeu.
    [switch]$Trace,
    # Rejeu sans synchro ni plafond : le temps d'image est le cout reel, pas un multiple de la periode de l'ecran.
    [switch]$Uncapped,
    [int]$TraceDelay = 15,
    [int]$TraceSeconds = 40,
    [switch]$NoBuild,
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)

# Banc des figements sur un tour (tools/godot/hitch_lap.gd) : l'IA conduit un tour (DevTools --ai-lap ... --record), puis le client
# Godot le rejoue avec affichage et regroupe les images de plus de -ThresholdMs en episodes situes sur le trace. Code 1 si le fil principal alloue en course au-dela de -AllocBudgetKbps, si une image
# depasse -FailMs ou en cas d'erreur. Verdict propre a la machine : un banc, pas un controle de la suite.
# Dossier utilisateur isole ; le cache de shaders reel y est copie (mesure en regime etabli) sauf avec -ColdCache.
# Sorties dans artifacts/hitch-lap/ : replay <stage>-<vehicule>.rgreplay et journal <stage>-<vehicule>-<qualite>.log.
$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
$output = Join-Path $repository 'artifacts/hitch-lap'

Push-Location $repository
$previousAppData = $env:APPDATA
$previousUserData = $env:RACINGGAME_USERDATA
try {
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    if (-not $NoBuild) {
        & dotnet build RacingGame.sln -c Debug --nologo -p:UseSharedCompilation=false -v q | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Echec de la compilation.' }
    }
    if (-not $Replay) {
        # Toujours reenregistre : un replay d'une autre revision du solveur est refuse par le client.
        $Replay = Join-Path $output "$Stage-$Vehicle.rgreplay"
        $record = & dotnet run --project src/RacingGame.DevTools -c Release -- --vehicles content/vehicles --stages content/stages `
            --ai-lap $Vehicle --stage $Stage --record $Replay
        if ($LASTEXITCODE -ne 0) { $record | Select-Object -Last 5 | ForEach-Object { Write-Host $_ }; throw "Echec de l'enregistrement du tour IA." }
        $record | Where-Object { $_ -match "^(Replay|Tour)" } | ForEach-Object { Write-Host "INFO  $_" }
    }
    $Replay = (Resolve-Path -LiteralPath $Replay).Path
    $godot = (Resolve-Path -LiteralPath $GodotPath).Path

    $realGodotData = Join-Path $env:APPDATA 'Godot/app_userdata/RacingGame'
    $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) "hitch-lap-$([guid]::NewGuid())")).FullName
    # Le dossier de l'hote (HostPaths) vient de .NET, qui ignore APPDATA : sans cette variable, la mesure lirait les reglages reels.
    $env:RACINGGAME_USERDATA = Join-Path $env:APPDATA 'RacingGame'
    if ($Settings) {
        $chosen = [ordered]@{}
        foreach ($pair in $Settings.Split(',', [StringSplitOptions]::RemoveEmptyEntries)) {
            $name, $value = $pair.Split('=', 2)
            $chosen[$name.Trim()] = [int]$value
        }
        $level = @{ Bas = 0; Moyen = 1; Haut = 2; Ultra = 3 }[$Quality]
        $hostDir = New-Item -ItemType Directory -Force -Path (Join-Path $env:RACINGGAME_USERDATA 'godot')
        # Plein ecran (1), comme sans fichier : en fenetre (0), l'image est plus petite et le temps d'image ne se compare plus. Effets : defaut de l'hote (flou de mouvement coupe).
        $json = [ordered]@{ version = 1; quality = $level; display = 1; disabledEffects = 1 -shl 6; settings = $chosen; qualityValue = $level; displayValue = 1 } | ConvertTo-Json -Depth 3
        [IO.File]::WriteAllText((Join-Path $hostDir.FullName 'render-settings.json'), $json, (New-Object Text.UTF8Encoding($false)))
        Write-Output "INFO  reglages imposes : $Settings"
    }
    if (-not $ColdCache) {
        $isolated = New-Item -ItemType Directory -Force -Path (Join-Path $env:APPDATA 'Godot/app_userdata/RacingGame')
        foreach ($cache in 'shader_cache', 'vulkan') {
            $source = Join-Path $realGodotData $cache
            if (Test-Path -LiteralPath $source) { Copy-Item -Recurse -Force -LiteralPath $source -Destination $isolated.FullName }
        }
    }

    # Requete de session du rejeu, ecrite comme par le launcher dans le dossier utilisateur isole.
    $written = & dotnet run --project src/RacingGame.DevTools -c Release -- --write-session '-' '-' --content $client --replay $Replay
    if ($LASTEXITCODE -ne 0) { throw "Rejeu refuse : $($written | Select-Object -Last 1)" }
    $session = $written | Select-Object -Last 1

    $log = Join-Path $output "$Stage-$Vehicle-$Quality.log"
    if (Test-Path -LiteralPath $log) { Remove-Item -LiteralPath $log -Force }
    $extra = @(if ($Off) { '--off', ($Off -join ',') }) + @(if ($Uncapped) { '--uncapped' }) + @(if ($Fly) { '--fly', (Resolve-Path -LiteralPath "content/stages/$Stage/route.json").Path })
    $arguments = @('--path', $client, '--log-file', $log, '--script', (Join-Path $PSScriptRoot 'hitch_lap.gd'), '--',
        '--hitch-lap', $Replay, '--session', $session, '--quality', $Quality, '--threshold', "$ThresholdMs", '--fail', "$FailMs", '--warmup', "$WarmupSeconds", '--alloc-budget', "$AllocBudgetKbps") + $extra
    $process = Start-Process $godot -NoNewWindow -PassThru -Wait:(-not $Trace) -RedirectStandardOutput "$log.out" -RedirectStandardError "$log.err" `
        -ArgumentList ($arguments | ForEach-Object { '"' + $_ + '"' })
    if ($Trace) {
        $null = $process.Handle # sans poignee gardee, ExitCode reste vide apres WaitForExit
        # PID annonce par la ligne 'FIL   debut' (le lanceur console de Godot n'est pas le processus du jeu).
        $deadline = [DateTime]::UtcNow.AddMinutes(5)
        $started = $null
        while (-not $process.HasExited -and [DateTime]::UtcNow -lt $deadline -and -not $started) {
            Start-Sleep -Milliseconds 200
            if (Test-Path -LiteralPath $log) { $started = Select-String -LiteralPath $log -Encoding UTF8 -Pattern '^FIL   d.but, pid (\d+)' | Select-Object -First 1 }
        }
        if (-not $started) { throw 'Rejeu jamais demarre : pas de trace.' }
        Start-Sleep -Seconds $TraceDelay
        $traceFile = Join-Path $output "$Stage-$Vehicle-$Quality-fil.nettrace"
        & dotnet-trace collect -p $started.Matches[0].Groups[1].Value --profile dotnet-sampled-thread-time --providers Microsoft-Windows-DotNETRuntime:0x100003801D:5 `
            --duration ('00:00:00:{0:D2}' -f [Math]::Min(59, $TraceSeconds)) -o $traceFile | Out-Null
        Write-Host "INFO  trace : $traceFile"
        $process.WaitForExit()
    }
    $code = $process.ExitCode
    # Le journal peut etre rempli apres la sortie du processus : attente bornee (60 s) du verdict.
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while ([DateTime]::UtcNow -lt $deadline -and -not ((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern '^(PASS|FAIL)  ' -Quiet))) { Start-Sleep -Milliseconds 200 }
    if (-not (Test-Path -LiteralPath $log)) { throw "Journal Godot absent : $log" }
    Select-String -LiteralPath $log -Encoding UTF8 -Pattern '^(INFO|FIGEMENT|PROFIL|PERF|PASS|FAIL)  ' | ForEach-Object { Write-Host $_.Line }
    if (Select-String -LiteralPath $log -Pattern '^FAIL  ' -Quiet) { exit 1 }
    if ($code -ne 0) { throw "Godot a quitte avec le code $code." }
    if (-not (Select-String -LiteralPath $log -Pattern '^PASS  ' -Quiet)) { throw 'Aucun verdict : le jeu a ete ferme avant la fin.' }
}
catch {
    Write-Host $_.Exception.Message
    exit 1
}
finally {
    $env:APPDATA = $previousAppData
    $env:RACINGGAME_USERDATA = $previousUserData
    Pop-Location
}
