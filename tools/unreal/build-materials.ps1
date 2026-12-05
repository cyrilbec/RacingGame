# Génère les matériaux du projet Unreal (Content/ ignoré par git). Code de retour d'Unreal transmis.
$ErrorActionPreference = 'Stop'
$racine = & (Join-Path $PSScriptRoot 'find-unreal.ps1')
if ($LASTEXITCODE -ne 0) { exit 1 }
$depot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$uproject = Join-Path $depot 'src\clients\RacingGame.Client.Unreal\RacingGame.uproject'
$script = (Join-Path $PSScriptRoot 'build_materials.py').Replace([string][char]92, '/')
$editeur = Join-Path $racine 'Engine\Binaries\Win64\UnrealEditor-Cmd.exe'

# Pas de -nullrhi, et -AllowCommandletRendering : la compilation du matériau a besoin des shaders.
$arguments = @($uproject, '-run=pythonscript', "-script=`"$script`"", '-AllowCommandletRendering', '-unattended', '-nosplash', '-stdout', '-FullStdOutLogOutput', '-LogCmds="LogJson off"')
$debut = Get-Date
$sortie = & $editeur @arguments
$code = $LASTEXITCODE
$sortie | Select-String 'RG_MATERIAL|Failed to compile Material|LogMaterial: Error|LogShaderCompilers: Error|Error:|Traceback'
Write-Output ("Durée : {0:N0} s ; code {1}" -f ((Get-Date) - $debut).TotalSeconds, $code)
exit $code
