<#
.SYNOPSIS
  Contrôle des arbres 3D (verify_vegetation.gd) sur sebring, daytona, long_beach et road_atlanta.
  Chaque circuit tourne dans un processus fils aux réglages isolés ; l'environnement de l'appelant reste inchangé.
  N'affiche que les lignes VEGETATION (hors détail des masques), PASS, FAIL, ERROR ; code non nul au premier échec.
.EXAMPLE
  ./tools/godot/verify-vegetation.ps1
#>
param(
    [string[]]$Stages = @('sebring', 'daytona', 'long_beach', 'road_atlanta'),
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not [IO.Path]::IsPathRooted($GodotPath)) { $GodotPath = Join-Path $root $GodotPath }
if (-not (Test-Path -LiteralPath $GodotPath -PathType Leaf)) { Write-Host "ERROR Godot introuvable : $GodotPath"; exit 2 }
$console = $GodotPath -replace '(?<!_console)\.exe$', '_console.exe'
if (Test-Path -LiteralPath $console -PathType Leaf) { $GodotPath = $console }
$client = Join-Path $root 'src/clients/RacingGame.Client.Godot'
$script = Join-Path $root 'tools\godot\verify_vegetation.gd'
$run = Join-Path ([IO.Path]::GetTempPath()) 'rg-vegetation\vegetation'
$pattern = '^(VEGETATION|PASS|FAIL|ERROR)'

foreach ($stage in $Stages) {
    $appData = Join-Path $run $stage
    if (Test-Path -LiteralPath $appData) { Remove-Item -LiteralPath $appData -Recurse -Force }
    New-Item -ItemType Directory -Path $appData | Out-Null
    $userData = Join-Path $appData 'RacingGame\godot'
    $log = Join-Path $appData 'godot.log'
    $info = New-Object Diagnostics.ProcessStartInfo
    $info.FileName = $GodotPath
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.EnvironmentVariables['APPDATA'] = $appData
    $info.EnvironmentVariables['RACINGGAME_USERDATA'] = Join-Path $appData 'RacingGame'
    $arguments = @('--headless', '--path', $client, '--max-fps', '60', '--quit-after', '3600', '--log-file', $log,
        '--script', $script, '--', '--vegetation', $userData, '--stage', $stage)
    $info.Arguments = ($arguments | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $process = [Diagnostics.Process]::Start($info)
    $errors = $process.StandardError.ReadToEndAsync()
    $output = $process.StandardOutput.ReadToEnd()
    $process.WaitForExit()
    $lines = @(($output -split "`r?`n") + (($errors.Result) -split "`r?`n")) | Where-Object { $_ -match $pattern -and $_ -notmatch '^VEGETATION masque' }
    $lines | ForEach-Object { Write-Host "[$stage] $_" }
    $failed = $process.ExitCode -ne 0 -or -not ($lines | Where-Object { $_ -match '^PASS' })
    if ($failed) {
        Write-Host "FAIL $stage (code $($process.ExitCode))"
        exit $(if ($process.ExitCode -ne 0) { $process.ExitCode } else { 1 })
    }
}
