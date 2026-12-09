param(
    [string]$Stage = 'sebring',
    [ValidateSet('sec', 'mouille')][string]$State = 'sec',
    [ValidateSet('Bas', 'Moyen', 'Haut', 'Ultra')][string]$Quality = 'Haut',
    [switch]$Baseline,
    [switch]$MirrorReference,
    [string]$Only,
    [ValidateSet('', 'None', 'Few', 'Normal')][string]$Birds = '',
    [switch]$NoBuild,
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)

# Mesure le cout de chaque poste de rendu (tools/godot/perf_ablation.gd) : plein ecran, sans synchro verticale, dossier utilisateur isole.
# Affiche les lignes INFO, PERF et PASS ; rapport dans artifacts/perf-ablation/<stage>-<etat>-<qualite>.txt. Code 1 en cas d'echec.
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
    $extra = @(if ($Baseline) { '--baseline' }) + @(if ($MirrorReference) { '--mirror-reference' }) + @(if ($Only) { '--only', $Only }) + @(if ($Birds) { '--birds', $Birds })
    $arguments = @('--path', $client, '--quit-after', '60000', '--log-file', $log, '--script', (Join-Path $PSScriptRoot 'perf_ablation.gd'),
        '--', '--perf-ablation', $output, '--stage', $Stage, '--state', $State, '--quality', $Quality) + $extra
    # Sorties du processus dans des fichiers : la fin d'un plantage (pile native) n'atteint pas toujours le journal de Godot.
    $process = Start-Process $godot -NoNewWindow -PassThru -Wait -RedirectStandardOutput "$log.out" -RedirectStandardError "$log.err" `
        -ArgumentList ($arguments | ForEach-Object { '"' + $_ + '"' })
    $code = $process.ExitCode
    Write-Host "Code de retour de Godot : $code"
    # Le journal peut etre rempli apres la sortie du processus : attente bornee (60 s) de la confirmation ou d'une erreur.
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while ([DateTime]::UtcNow -lt $deadline -and -not ((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern '^PASS  ', 'SCRIPT ERROR', 'ERROR:' -Quiet))) { Start-Sleep -Milliseconds 200 }
    if (-not (Test-Path -LiteralPath $log)) { throw "Journal Godot absent : $log" }
    Select-String -LiteralPath $log -Encoding UTF8 -Pattern '^(INFO|PERF|PASS)  ' | ForEach-Object { Write-Host $_.Line }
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
