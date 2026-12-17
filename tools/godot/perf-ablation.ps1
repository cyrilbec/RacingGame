param(
    [string]$Stage = 'sebring',
    [ValidateSet('sec', 'mouille')][string]$State = 'sec',
    [ValidateSet('Bas', 'Moyen', 'Haut', 'Ultra')][string]$Quality = 'Haut',
    [switch]$Baseline,
    [switch]$MirrorReference,
    [switch]$ShadowCasters,
    [switch]$MainThread,
    [switch]$Probe,
    [int]$Seconds = 20,
    [switch]$Trace,
    [switch]$GrassJump,
    [ValidateSet('', 'safe', 'separate')][string]$RenderThread = '',
    [string]$Set,
    [string]$Only,
    [ValidateSet('', 'None', 'Few', 'Normal')][string]$Birds = '',
    [switch]$NoBuild,
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)

# Mesure le cout de chaque poste de rendu (tools/godot/perf_ablation.gd) : plein ecran, sans synchro verticale, dossier utilisateur isole.
# Affiche les lignes INFO, PERF et PASS ; rapport dans artifacts/perf-ablation/ (suffixe -miroirs-reference avec -MirrorReference).
$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
$output = Join-Path $repository 'artifacts/perf-ablation'

Push-Location $repository
$previousAppData = $env:APPDATA
$previousUserData = $env:RACINGGAME_USERDATA
try {
    if (-not $NoBuild) {
        & dotnet build RacingGame.sln -c Debug --nologo -p:UseSharedCompilation=false -v q
        if ($LASTEXITCODE -ne 0) { throw 'Echec de la compilation.' }
    }
    $godot = (Resolve-Path -LiteralPath $GodotPath).Path
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) "perf-ablation-$([guid]::NewGuid())")).FullName
    # Le dossier de l'hote (HostPaths) vient de .NET, qui ignore APPDATA : sans cette variable, la mesure lirait les reglages reels.
    $env:RACINGGAME_USERDATA = Join-Path $env:APPDATA 'RacingGame'
    $log = Join-Path $output "$Stage-$State-$Quality.log"
    if (Test-Path -LiteralPath $log) { Remove-Item -LiteralPath $log -Force }
    $extra = @(if ($Baseline) { '--baseline' }) + @(if ($MirrorReference) { '--mirror-reference' }) + @(if ($ShadowCasters) { '--shadow-casters' }) + @(if ($MainThread -or $Trace) { '--main-thread', '--seconds', "$Seconds" }) + @(if ($Probe) { '--probe-modes' }) + @(if ($GrassJump) { '--grass-jump' }) + @(if ($Set) { '--set', $Set }) + @(if ($Only) { '--only', $Only }) + @(if ($Birds) { '--birds', $Birds })
    $arguments = @('--path', $client) + @(if ($RenderThread) { '--render-thread', $RenderThread }) + @('--quit-after', '60000', '--log-file', $log, '--script', (Join-Path $PSScriptRoot 'perf_ablation.gd'),
        '--', '--perf-ablation', $output, '--stage', $Stage, '--state', $State, '--quality', $Quality) + $extra
    # Sorties du processus dans des fichiers : la fin d'un plantage (pile native) n'atteint pas toujours le journal de Godot.
    $process = Start-Process $godot -NoNewWindow -PassThru -Wait:(-not $Trace) -RedirectStandardOutput "$log.out" -RedirectStandardError "$log.err" `
        -ArgumentList ($arguments | ForEach-Object { '"' + $_ + '"' })
    if ($Trace) {
        $null = $process.Handle # sans poignee gardee, ExitCode reste vide apres WaitForExit
        # Echantillonnage .NET du jeu pendant la fenetre du fil principal : PID annonce par la ligne 'FIL   debut' (le lanceur
        # console de Godot n'est pas le processus du jeu). Trace et export Speedscope dans artifacts/perf-ablation/.
        $deadline = [DateTime]::UtcNow.AddMinutes(5)
        $started = $null
        while (-not $process.HasExited -and [DateTime]::UtcNow -lt $deadline -and -not $started) {
            Start-Sleep -Milliseconds 200
            if (Test-Path -LiteralPath $log) { $started = Select-String -LiteralPath $log -Encoding UTF8 -Pattern '^FIL   d.but, pid (\d+)' | Select-Object -First 1 }
        }
        if (-not $started) { throw 'Fenetre du fil principal jamais ouverte : pas de trace.' }
        $traceFile = Join-Path $output "$Stage-$State-$Quality-fil.nettrace"
        & dotnet-trace collect -p $started.Matches[0].Groups[1].Value --profile dotnet-sampled-thread-time --providers Microsoft-Windows-DotNETRuntime:0x100003801D:5 --format Speedscope `
            --duration ('00:00:00:{0:D2}' -f [Math]::Min(59, $Seconds - 2)) -o $traceFile | Out-Null
        Write-Host "Trace : $traceFile"
        $process.WaitForExit()
    }
    $code = $process.ExitCode
    Write-Host "Code de retour de Godot : $code"
    # Le journal peut etre rempli apres la sortie du processus : attente bornee (60 s) de la confirmation ou d'une erreur.
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while ([DateTime]::UtcNow -lt $deadline -and -not ((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern '^PASS  ', 'SCRIPT ERROR', 'ERROR:' -Quiet))) { Start-Sleep -Milliseconds 200 }
    if (-not (Test-Path -LiteralPath $log)) { throw "Journal Godot absent : $log" }
    Select-String -LiteralPath $log -Encoding UTF8 -Pattern '^(INFO|PERF|PASS)  ', '^(OMBRE|NOEUD|COUPE|MATIERE|FIL|HERBE|SONDE|VERDICT) ' | ForEach-Object { Write-Host $_.Line }
    $errors = @(Select-String -LiteralPath $log -Pattern 'SHADER ERROR', 'ERROR:', 'SCRIPT ERROR')
    if ($errors.Count -gt 0) { $errors | Select-Object -First 10 | ForEach-Object { Write-Host $_.Line }; throw 'Erreurs dans le journal Godot.' }
    if ($code -ne 0) { throw "Godot a quitte avec le code $code." }
    if (-not (Select-String -LiteralPath $log -Pattern '^PASS  ' -Quiet)) { throw 'Aucune confirmation PASS : le jeu a ete ferme avant la fin.' }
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
