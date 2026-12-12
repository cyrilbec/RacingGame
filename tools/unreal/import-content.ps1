# Importe la piste et la voiture dans le projet Unreal (Content/ ignoré par git).
# Paramètres : -Stage (sebring), -Vehicle (porsche_992_gt3_cup ; plusieurs : liste ou « a,b »). Code de retour d'Unreal transmis.
param([string]$Stage = 'sebring', [string[]]$Vehicle = @('porsche_992_gt3_cup'))
$ErrorActionPreference = 'Stop'
$racine = & (Join-Path $PSScriptRoot 'find-unreal.ps1')
if ($LASTEXITCODE -ne 0) { exit 1 }
$depot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$uproject = Join-Path $depot 'src\clients\RacingGame.Client.Unreal\RacingGame.uproject'
$script = (Join-Path $PSScriptRoot 'import_content.py').Replace([string][char]92, '/')
$journal = Join-Path $depot 'src\clients\RacingGame.Client.Unreal\Saved\Logs\RacingGame.log'
$editeur = Join-Path $racine 'Engine\Binaries\Win64\UnrealEditor-Cmd.exe'

$voitures = @($Vehicle | ForEach-Object { $_ -split ',' } | Where-Object { $_ } | Select-Object -Unique)
$arguments = @($uproject, '-run=pythonscript', "-script=`"$script --stage $Stage$(if ($voitures) { ' --vehicle ' + ($voitures -join ' ') })`"", '-unattended', '-nosplash', '-AllowCommandletRendering','-LogCmds="LogJson off"')
# Réimport propre : les anciens assets (types de maillage, textures importées une seule fois) ne doivent pas subsister.
# L'empreinte est retirée avant et écrite après un import réussi (rg_stamp.py, lue par prepare.ps1).
$empreinte = Join-Path $PSScriptRoot 'rg_stamp.py'
$cibles = @('--stage', $Stage, '--vehicle') + $voitures
& python -I $empreinte clear @cibles
$anciens = @("Stages\$Stage") + @($voitures | ForEach-Object { "Vehicles\$_"; "VehicleProps\$_" })
foreach ($relatif in $anciens) {
    $ancien = Join-Path $depot "src\clients\RacingGame.Client.Unreal\Content\Imported\$relatif"
    if (Test-Path -LiteralPath $ancien) { Remove-Item -LiteralPath $ancien -Recurse -Force }
}
$debut = Get-Date
& $editeur @arguments | Select-String 'Error|Warning: .*RacingGame|LogPython|RG_IMPORT'
$code = $LASTEXITCODE
if ($code -eq 0) {
    & python -I $empreinte write @cibles
    if ($LASTEXITCODE -ne 0) { Write-Output 'Empreinte non écrite : cet import sera refait par prepare.ps1.' }
}
Write-Output ("Durée : {0:N0} s ; code {1}" -f ((Get-Date) - $debut).TotalSeconds, $code)
exit $code