# Construit la cible RacingGameEditor (Development, Win64). Code de retour de Build.bat transmis.
$ErrorActionPreference = 'Stop'
# Garde-fou G6 (plan 78) : frontière du module avant toute compilation.
& (Join-Path $PSScriptRoot 'check-boundary.ps1')
if ($LASTEXITCODE -ne 0) { exit 1 }
$racine = & (Join-Path $PSScriptRoot 'find-unreal.ps1')
if ($LASTEXITCODE -ne 0) { exit 1 }
# DLL de l'hote non versionnee (worktree neuf) : produite si absente ou perimee.
& (Join-Path $PSScriptRoot '..\reference_client\run.ps1') -SeulementDll
if ($LASTEXITCODE -ne 0) { exit 1 }
$uproject = (Resolve-Path (Join-Path $PSScriptRoot '..\..\src\clients\RacingGame.Client.Unreal\RacingGame.uproject')).Path
& (Join-Path $racine 'Engine\Build\BatchFiles\Build.bat') RacingGameEditor Win64 Development "-Project=$uproject" -WaitMutex
exit $LASTEXITCODE