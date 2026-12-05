# Lance tools/verify.ps1 dans un processus enfant (evite le stderr fatal de PowerShell 5.1)
# et n'affiche que les echecs et le nombre de PASS. Journal complet : artifacts/verification/quick.log
# Usage : ./tools/verify-quick.ps1 [-HeadlessOnly] [-ImportAssets] [-GodotPath <chemin>] [-GodotJobs <n>] [-Client godot|unreal|all]
param(
    [string]$GodotPath,
    [switch]$HeadlessOnly,
    [switch]$ImportAssets,
    [int]$GodotJobs = 0,
    [ValidateSet('godot', 'unreal', 'all')]
    [string]$Client = 'godot'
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
if ($GodotJobs -gt 0) { $args += @('-GodotJobs', $GodotJobs) }
$args += @('-Client', $Client)

cmd /c ("powershell " + ($args -join ' ') + " > `"$log`" 2>&1")
$code = $LASTEXITCODE

# Echecs, avertissements (AVERT, dont ceux du banc et leur nombre) et controles exclus (SKIP, RG_SKIP de l'appelant) seulement, puis le nombre de controles reussis : la sortie reste courte pour un agent.
Select-String -LiteralPath $log -Pattern '\berror\b|FAIL|^SKIP  |^AVERT  |\bexception\b|\bERREUR\b|Aucune confirmation|RG_ONLY' -Encoding UTF8 |
    Where-Object { $_.Line -notmatch '^\s*0 Error\(s\)' } | ForEach-Object { $_.Line }
$passed = @(Select-String -LiteralPath $log -Pattern '^PASS ' -Encoding UTF8).Count
Write-Output "$passed controle(s) PASS."
# Fichiers de resultats du lanceur (suite, banc) ; accent remplace par un joker : ce script est en ASCII.
Select-String -LiteralPath $log -Pattern '^R.sultats : ' -Encoding UTF8 | ForEach-Object { $_.Line }

# Durees : toutes les lignes DUREE dans durees.txt, puis les etapes et les 5 lancements Godot les plus longs.
$dureeLines = @(Select-String -LiteralPath $log -Pattern '^DUREE  ' -Encoding UTF8 | ForEach-Object { $_.Line })
[IO.File]::WriteAllLines((Join-Path $logDir 'durees.txt'), [string[]]$dureeLines, (New-Object Text.UTF8Encoding $false))
$dureeLines | Where-Object { $_ -match '^DUREE  \[[\d.]+ s\] [^/]+$' } | ForEach-Object { Write-Output $_ }
Write-Output 'Godot, plus longs :'
$dureeLines | Where-Object { $_ -match '^DUREE  \[[\d.]+ s\] godot/' } |
    Sort-Object { [double]($_ -replace '^DUREE  \[([\d.]+) s\].*$', '$1') } -Descending |
    Select-Object -First 5 | ForEach-Object { Write-Output $_ }

# Mode chantier : ecarts rapportes par RunTuned (total des lots) et liste triee des libelles.
$gapLines = @(Select-String -LiteralPath $log -Pattern '^ECART ' -Encoding UTF8 | ForEach-Object { ($_.Line -replace '^ECART\s+\[[^\]]*\]\s*', '') })
$gapTotal = 0
Select-String -LiteralPath $log -Pattern '^ECARTS : (\d+)' -Encoding UTF8 | ForEach-Object { $gapTotal += [int]$_.Matches[0].Groups[1].Value }
if ($gapTotal -gt 0 -or $gapLines.Count -gt 0 -or (Select-String -LiteralPath $log -Pattern '^ECARTS : ' -Quiet -Encoding UTF8)) {
    Write-Output "ECARTS : $gapTotal"
    ($gapLines | Sort-Object) | Set-Content -LiteralPath (Join-Path $logDir 'ecarts.txt') -Encoding UTF8
}

if ($code -ne 0) {
    Write-Output "Echec (code $code). Journal complet : $log"
    exit $code
}
Write-Output "OK. Journal complet : $log"
