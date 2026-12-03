# Compare l'empreinte du solveur JIT (scenario headless) et AOT (rg_bench --diag). Code 0 si egales.
# -Drive : lance ensuite rg_bench --drive --seconds 30 (essai materiel au volant).
param([switch]$Drive)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Set-Location $root
$bin = Join-Path $root 'artifacts\native\bin'
$content = Join-Path $root 'src\RacingGame.Client'
$expected = Join-Path $root 'artifacts\native\expected-hash.txt'

if (-not (Test-Path (Join-Path $bin 'RacingGame.Host.Native.dll'))) {
    & (Join-Path $PSScriptRoot 'publish-host.ps1'); if ($LASTEXITCODE -ne 0) { exit 1 }
}
& (Join-Path $PSScriptRoot 'build-bench.ps1'); if ($LASTEXITCODE -ne 0) { exit 1 }

$env:RG_ONLY = 'natif : empreinte du solveur'
$env:RG_NATIVE_HASH_OUT = $expected
$null = dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles
if ($LASTEXITCODE -ne 0) { [Console]::Error.WriteLine('Scenario headless en echec.'); exit 1 }
Remove-Item Env:RG_ONLY, Env:RG_NATIVE_HASH_OUT -ErrorAction SilentlyContinue
$jit = (Get-Content -LiteralPath $expected -Raw).Trim()

$line = & (Join-Path $bin 'rg_bench.exe') --diag --content $content
if ($LASTEXITCODE -ne 0) { [Console]::Error.WriteLine('rg_bench --diag en echec.'); exit 1 }
$aot = (($line | Select-String 'solver_hash=(\w+)').Matches[0].Groups[1].Value)
Write-Output "empreinte JIT=$jit AOT=$aot"
if ($jit -ne $aot) { exit 1 }
if ($Drive) { & (Join-Path $bin 'rg_bench.exe') --drive --seconds 30 --content $content; exit $LASTEXITCODE }
exit 0
