param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[a-z0-9_-]+$')][string]$Stage,
    [switch]$SkipBuild,
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)

# Cuisson de stages/<id>/far_height.bin. Godot est lance avec affichage.
# Ecrit artifacts/far-height/<id>.png, imprime la ligne FARHEIGHT du journal. Code 1 sur erreur, code de retour non nul ou controle de lecture en echec.
$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
$preview = Join-Path $repository "artifacts/far-height/$Stage.png"

Push-Location $repository
$previousAppData = $env:APPDATA
$previousUserData = $env:RACINGGAME_USERDATA
try {
    if (-not $SkipBuild) {
        & dotnet build RacingGame.sln -c Debug --nologo -p:UseSharedCompilation=false -v q
        if ($LASTEXITCODE -ne 0) { throw 'Echec de la compilation.' }
    }
    $godot = (Resolve-Path -LiteralPath $GodotPath).Path
    # L'executable graphique ne rend ni sortie ni code de retour fiable : la console voisine est prise.
    $console = $godot -replace '(?<!_console)\.exe$', '_console.exe'
    if (Test-Path -LiteralPath $console -PathType Leaf) { $godot = $console }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $preview) | Out-Null
    $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) "bake-far-height-$([guid]::NewGuid())")).FullName
    # Reglages isoles : .NET ignore APPDATA, seul RACINGGAME_USERDATA detourne le dossier de reglages.
    $env:RACINGGAME_USERDATA = Join-Path $env:APPDATA 'RacingGame'
    $log = Join-Path $env:APPDATA 'bake.log'
    # Start-Process : le code de retour reste lisible meme quand Godot ecrit sur stderr (avertissements).
    $process = Start-Process -FilePath $godot -NoNewWindow -Wait -PassThru -ArgumentList @('--path', "`"$client`"", '--max-fps', '60', '--quit-after', '7200', '--log-file', "`"$log`"",
        '--script', "`"$(Join-Path $PSScriptRoot 'bake_far_height.gd')`"", '--', '--bake-far-height', $Stage, '--preview', "`"$preview`"")
    $code = $process.ExitCode
    $env:APPDATA = $previousAppData
    $env:RACINGGAME_USERDATA = $previousUserData
    # Le journal peut etre rempli apres la sortie du processus : attente bornee (60 s) de la confirmation ou d'une erreur.
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while ([DateTime]::UtcNow -lt $deadline -and -not ((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern 'BAKE OK', 'SCRIPT ERROR', 'ERROR:' -Quiet))) { Start-Sleep -Milliseconds 200 }
    $errors = if (Test-Path -LiteralPath $log) { @(Select-String -LiteralPath $log -Pattern 'SHADER ERROR', 'ERROR:', 'SCRIPT ERROR') } else { @() }
    if ($errors.Count -gt 0) { $errors | ForEach-Object { Write-Host $_.Line }; throw "Erreurs dans le journal Godot ($Stage)." }
    if ($code -ne 0) { throw "Godot a quitte avec le code $code ($Stage)." }
    if (-not (Test-Path -LiteralPath $log) -or -not (Select-String -LiteralPath $log -Pattern 'BAKE OK' -Quiet)) { throw "Aucune confirmation BAKE OK ($Stage)." }
    $summary = Select-String -LiteralPath $log -Pattern '^FARHEIGHT ' | Select-Object -First 1
    if (-not $summary) { throw "Ligne FARHEIGHT absente du journal ($Stage)." }
    Write-Host $summary.Line
    Select-String -LiteralPath $log -Pattern '^Controle de lecture' | ForEach-Object { Write-Host $_.Line }
    Write-Host $preview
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
