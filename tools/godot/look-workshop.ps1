param(
    [string]$Stage,
    [ValidateSet('sec', 'mouille')][string]$State = 'sec',
    [ValidateSet('Bas', 'Moyen', 'Haut', 'Ultra')][string]$Quality = 'Haut',
    [switch]$Check,
    [switch]$NoBuild,
    [string]$ContentRoot,
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)

# Atelier image : regle l'apparence des circuits dans le vrai rendu. Le lanceur rouvre l'atelier tant qu'il demande un autre circuit (suite.json).
# -ContentRoot : regle une copie de content/ au lieu du depot.
# -Check : controle automatique d'un circuit (ou de tous), sans rien enregistrer. Reglages du joueur jamais touches.
$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
$work = Join-Path $repository 'captures/atelier-image'
$next = Join-Path $work 'suite.json'
$log = Join-Path $work 'atelier.log'
$previousAppData = $env:APPDATA
$previousUserData = $env:RACINGGAME_USERDATA
Push-Location $repository
try {
    New-Item -ItemType Directory -Force -Path (Join-Path $work 'reglages') | Out-Null
    if (Test-Path -LiteralPath $next) { Remove-Item -LiteralPath $next }
    if (-not $NoBuild) {
        Write-Host 'Preparation de l''atelier...'
        & dotnet build "$client/RacingGame.Client.Godot.csproj" -c Debug --nologo -v q
        if ($LASTEXITCODE -ne 0) { throw 'Echec de la compilation.' }
        & dotnet build 'src/RacingGame.DevTools/RacingGame.DevTools.csproj' -c Release --nologo -v q
        if ($LASTEXITCODE -ne 0) { throw 'Echec de la compilation.' }
    }
    $godot = (Resolve-Path -LiteralPath $GodotPath).Path
    $console = $godot -replace '(?<!_console)\.exe$', '_console.exe'
    if (Test-Path -LiteralPath $console -PathType Leaf) { $godot = $console }
    $env:APPDATA = Join-Path $work 'reglages'
    $env:RACINGGAME_USERDATA = Join-Path $env:APPDATA 'RacingGame'

    $memory = Join-Path $work 'atelier.json'
    if (-not $Stage -and -not $Check -and (Test-Path -LiteralPath $memory)) { $Stage = (Get-Content -LiteralPath $memory -Raw -Encoding UTF8 | ConvertFrom-Json).stage }
    $queue = @(if ($Stage) { @($Stage) } elseif ($Check) { @(Get-ChildItem -LiteralPath 'content/stages' -Directory | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'materials_look.json') } | ForEach-Object Name) } else { 'sebring' })
    $failed = 0
    while ($queue.Count -gt 0) {
        $current = $queue[0]
        $queue = @($queue | Select-Object -Skip 1)
        $arguments = @('--path', $client, '--max-fps', '60', '--log-file', $log, '--script', (Join-Path $PSScriptRoot 'look_workshop.gd'), '--', '--silent', '--work', $work, '--stage', $current, '--state', $State, '--quality', $Quality)
        if ($ContentRoot) { $arguments += @('--content-root', (Resolve-Path -LiteralPath $ContentRoot).Path) }
        if ($Check) { $arguments += @('--check', (Join-Path $work 'controle')) }
        Write-Host "Chargement de $current..."
        $ErrorActionPreference = 'Continue'
        & $godot @arguments 2>&1 | ForEach-Object { "$_" } | Where-Object { $Check -and $_ -match '^(CONTROLE|EFFET|CLIC|APERCU|CADENCE|ENREGISTREMENT|ECHEC)|ERROR' -or $_ -match 'SCRIPT ERROR' } | Write-Host
        $code = $LASTEXITCODE
        $ErrorActionPreference = 'Stop'
        if ($code -ne 0) { $failed++; Write-Host "L'atelier s'est arrete avec le code $code ; journal : $log" }
        if (-not $Check -and (Test-Path -LiteralPath $next)) {
            $asked = Get-Content -LiteralPath $next -Raw -Encoding UTF8 | ConvertFrom-Json
            Remove-Item -LiteralPath $next
            $State = $asked.state; $Quality = $asked.quality
            $queue = @($asked.stage)
        }
    }
    if ($failed -gt 0) { exit 1 }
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
