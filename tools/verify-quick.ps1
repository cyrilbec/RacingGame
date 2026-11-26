# Lance tools/verify.ps1 dans un processus enfant (evite le stderr fatal de PowerShell 5.1)
# et n'affiche que les lignes utiles. Journal complet : artifacts/verification/quick.log
# Usage : ./tools/verify-quick.ps1 [-HeadlessOnly] [-ImportAssets] [-GodotPath <chemin>]
param(
    [string]$GodotPath,
    [switch]$HeadlessOnly,
    [switch]$ImportAssets
)

$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root

if (-not $GodotPath) {
    $GodotPath = if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' }
}

$logDir = Join-Path $root 'artifacts\verification'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$log = Join-Path $logDir 'quick.log'

$args = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', 'tools\verify.ps1')
if ($HeadlessOnly) { $args += '-HeadlessOnly' } else { $args += @('-GodotPath', $GodotPath) }
if ($ImportAssets) { $args += '-ImportAssets' }

cmd /c ("powershell " + ($args -join ' ') + " > `"$log`" 2>&1")
$code = $LASTEXITCODE

Select-String -LiteralPath $log -Pattern 'error|FAIL|PASS|Exception|Aucune confirmation' -Encoding UTF8 |
    ForEach-Object { $_.Line }

if ($code -ne 0) {
    Write-Output "Echec (code $code). Journal complet : $log"
    exit $code
}
Write-Output "OK. Journal complet : $log"
