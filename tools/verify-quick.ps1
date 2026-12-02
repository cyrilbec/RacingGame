# Lance tools/verify.ps1 dans un processus enfant (evite le stderr fatal de PowerShell 5.1)
# et n'affiche que les echecs et le nombre de PASS. Journal complet : artifacts/verification/quick.log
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

# Echecs seulement, puis le nombre de controles reussis : la sortie reste courte pour un agent.
Select-String -LiteralPath $log -Pattern '\berror\b|FAIL|\bexception\b|\bERREUR\b|Aucune confirmation|RG_ONLY' -Encoding UTF8 |
    Where-Object { $_.Line -notmatch '^\s*0 Error\(s\)' } | ForEach-Object { $_.Line }
$passed = @(Select-String -LiteralPath $log -Pattern '^PASS ' -Encoding UTF8).Count
Write-Output "$passed controle(s) PASS."

if ($code -ne 0) {
    Write-Output "Echec (code $code). Journal complet : $log"
    exit $code
}
Write-Output "OK. Journal complet : $log"
