# Lance les tests d'automatisation RacingGame.* (sans rendu). Rend 0 seulement si chaque test RacingGame.* est « Success » dans le journal.
$ErrorActionPreference = 'Stop'
$racine = & (Join-Path $PSScriptRoot 'find-unreal.ps1')
if ($LASTEXITCODE -ne 0) { exit 1 }
# DLL de l'hote non versionnee (worktree neuf) : produite si absente ou perimee.
& (Join-Path $PSScriptRoot '..\reference_client\run.ps1') -SeulementDll
if ($LASTEXITCODE -ne 0) { exit 1 }
$uproject = (Resolve-Path (Join-Path $PSScriptRoot '..\..\src\clients\RacingGame.Client.Unreal\RacingGame.uproject')).Path
$journal = Join-Path ([System.IO.Path]::GetTempPath()) 'racinggame-unreal-test.log'
& (Join-Path $racine 'Engine\Binaries\Win64\UnrealEditor-Cmd.exe') $uproject `
    '-ExecCmds=Automation RunTests RacingGame; Quit' -unattended -nullrhi -nosplash -log "-abslog=$journal" | Out-Null
$code = $LASTEXITCODE
if (-not (Test-Path $journal)) { Write-Host 'Journal absent.'; exit 1 }
$lignes = Select-String -Path $journal -Pattern 'Test Completed\. Result=\{(\w+)\} Name=\{[^}]*\} Path=\{(RacingGame\.[^}]*)\}'
$ok = 0; $ko = 0
foreach ($l in $lignes) {
    if ($l.Matches[0].Groups[1].Value -eq 'Success') { $ok++ }
    else { $ko++; Write-Host ("ECHEC : " + $l.Matches[0].Groups[2].Value) }
}
Write-Host "Tests RacingGame : $ok reussis, $ko en echec (journal : $journal)"
if ($ko -gt 0 -or $ok -eq 0) {
    if ($ok -eq 0) { Write-Host 'Aucun test RacingGame.* trouve.' }
    Select-String -Path $journal -Pattern 'Error:|LogRacingHost: Error' | Select-Object -First 20 | ForEach-Object { $_.Line }
    exit 1
}
exit 0
