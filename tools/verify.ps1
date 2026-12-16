[CmdletBinding()]
param(
    [string]$GodotPath = $env:RACINGGAME_GODOT,
    [switch]$HeadlessOnly,
    [switch]$ImportAssets,
    [switch]$Bench,
    [int]$GodotJobs = 0,
    [ValidateSet('godot', 'unreal', 'all')]
    [string]$Client = 'godot'
)

# Enveloppe de tools/test.ps1 (plan 127). -HeadlessOnly : docs, python, unit, architecture, reference, e2e et banc (si le diff le touche, ou avec -Bench) ;
# sinon tout, avec Godot (defaut), Unreal, ou les deux selon -Client.
$palier = @('docs', 'python', 'unit', 'architecture', 'reference', 'e2e', $(if ($Bench) { 'bench' } else { 'bench-si-diff' }))
if (-not $HeadlessOnly) {
    if ($Client -ne 'unreal') { $palier += 'godot' }
    if ($Client -in 'unreal', 'all') { $palier += 'unreal' }
}
$arguments = @{ Palier = $palier; GodotJobs = $GodotJobs }
if ($GodotPath) { $arguments.GodotPath = $GodotPath }
if ($ImportAssets) { $arguments.ImportAssets = $true }
& (Join-Path $PSScriptRoot 'test.ps1') @arguments
exit $LASTEXITCODE
