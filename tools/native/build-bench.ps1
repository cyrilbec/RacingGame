# Compile tools/native/bench/rg_bench.cpp dans artifacts/native/bin/rg_bench.exe (MSVC, aucune autre dependance).
# Lancer depuis la racine du depot.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Set-Location $root
$vcvars = ([string](& (Join-Path $PSScriptRoot 'find-msvc.ps1'))).Trim()
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrEmpty($vcvars)) { exit 1 }
$out = Join-Path $root 'artifacts\native\bin'
$env:PATH = (Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer') + ';' + $env:PATH
New-Item -ItemType Directory -Force $out | Out-Null
$src = 'tools\native\bench\rg_bench.cpp'
$obj = Join-Path $root 'artifacts\native\rg_bench.obj'
cmd /c "call `"$vcvars`" && cl /nologo /std:c++20 /EHsc /O2 /W4 /I src\RacingGame.Host.Native\include /I tools\native\bench $src user32.lib /Fo:$obj /Fe:$out\rg_bench.exe"
if ($LASTEXITCODE -ne 0) { [Console]::Error.WriteLine('Compilation du banc echouee.'); exit 1 }
exit 0
