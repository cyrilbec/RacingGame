# Produit la DLL native si absente ou perimee, puis lance le client de reference (Python, python -I).
# Usage : ./tools/reference_client/run.ps1 [-SeulementDll] [arguments du client] ; sans argument : parties sec, pluie, rejeu.
# Echec explicite (code <> 0) si MSVC ou fmod/ manque, ou si la DLL n'est pas produite.
param([switch]$SeulementDll, [Parameter(ValueFromRemainingArguments = $true)]$ClientArgs)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Set-Location $root
$dll = Join-Path $root 'artifacts\native\bin\RacingGame.Host.Native.dll'

$perimee = -not (Test-Path -LiteralPath $dll)
if (-not $perimee) {
    $ref = (Get-Item -LiteralPath $dll).LastWriteTimeUtc
    $recent = Get-ChildItem -Path (Join-Path $root 'src') -Recurse -File -Include '*.cs', '*.h' |
        Where-Object { $_.FullName -notmatch '\\(RacingGame\.Physics\.Headless|clients|obj|bin)\\' -and $_.LastWriteTimeUtc -gt $ref } |
        Select-Object -First 1
    $perimee = $null -ne $recent
}
if ($perimee) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    & (Join-Path $root 'tools\native\publish-host.ps1')
    if ($LASTEXITCODE -ne 0) { [Console]::Error.WriteLine('Production de la DLL native echouee (MSVC ou fmod/ absent ?).'); exit 1 }
    Write-Output ("DLL produite en {0:N0} s" -f $sw.Elapsed.TotalSeconds)
}
if (-not (Test-Path -LiteralPath $dll)) { [Console]::Error.WriteLine("DLL absente : $dll"); exit 1 }

if ($SeulementDll) { exit 0 }
$client = Join-Path $PSScriptRoot 'rg_reference_client.py'
& python -I $client --dll $dll @ClientArgs
exit $LASTEXITCODE
