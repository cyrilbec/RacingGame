# Génère les matériaux du projet Unreal (Content/ ignoré par git). Code de retour d'Unreal transmis.
# Empreinte (comme rg_stamp.py) : build_materials.py et les rg_*.py qu'il importe, plus le code du module éditeur
# RacingGameEditor (commandlet RgBuildNiagara, NS_RgParticles). Identique et matériaux présents : l'éditeur n'est pas lancé.
# -Force : ignore l'empreinte. Limite : un changement de Content/ sans changement de script ne relance rien (utiliser -Force).
param([switch]$Force)
$ErrorActionPreference = 'Stop'
$depot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$uproject = Join-Path $depot 'src\clients\RacingGame.Client.Unreal\RacingGame.uproject'
$contenu = Join-Path $depot 'src\clients\RacingGame.Client.Unreal\Content'
$fichierEmpreinte = Join-Path $contenu 'Imported\Stamps\materials.sha1'

function Get-EmpreinteMateriaux {
    $version = 1
    $fichiers = [System.Collections.Generic.SortedSet[string]]::new([System.StringComparer]::Ordinal)
    $pile = [System.Collections.Generic.Stack[string]]::new()
    $pile.Push('build_materials')
    while ($pile.Count -gt 0) {
        $nom = $pile.Pop()
        if (-not $fichiers.Add($nom)) { continue }
        foreach ($m in [regex]::Matches([System.IO.File]::ReadAllText((Join-Path $PSScriptRoot ($nom + '.py'))), '(?m)^\s*(?:import|from)\s+(rg_\w+)')) { $pile.Push($m.Groups[1].Value) }
    }
    $chemins = @($fichiers | ForEach-Object { Join-Path $PSScriptRoot ($_ + '.py') })
    $chemins += Join-Path $PSScriptRoot 'make_smoke_flipbook.py'   # source de textures/smoke_flipbook.png
    $source = Join-Path $depot 'src\clients\RacingGame.Client.Unreal\Source\RacingGameEditor'
    $chemins += @(Get-ChildItem -LiteralPath $source -File | Where-Object { $_.Extension -in '.cpp', '.h', '.cs' } | Sort-Object Name | ForEach-Object { $_.FullName })
    $sha = [System.Security.Cryptography.SHA1]::Create()
    $flux = [System.IO.MemoryStream]::new()
    $entete = [System.Text.Encoding]::UTF8.GetBytes("$version`0materials`0")
    $flux.Write($entete, 0, $entete.Length)
    foreach ($chemin in $chemins) {
        $relatif = $chemin.Substring($depot.Length).TrimStart('\', '/').Replace('\', '/')
        $nomBytes = [System.Text.Encoding]::UTF8.GetBytes($relatif + "`0")
        $flux.Write($nomBytes, 0, $nomBytes.Length)
        # Fins de ligne neutralisées : CRLF ou LF selon l'arbre, pour un même fichier.
        $texte = [System.Text.Encoding]::UTF8.GetBytes(([System.IO.File]::ReadAllText($chemin).Replace("`r`n", "`n")))
        $flux.Write($texte, 0, $texte.Length)
    }
    $flux.Position = 0
    return (($sha.ComputeHash($flux) | ForEach-Object { $_.ToString('x2') }) -join '')
}

$empreinte = Get-EmpreinteMateriaux
if (-not $Force) {
    $existants = (Test-Path (Join-Path $contenu 'Generated\Materials\M_RgCloud.uasset')) -and (Test-Path (Join-Path $contenu 'Generated\Niagara\NS_RgParticles.uasset'))
    $precedente = if (Test-Path $fichierEmpreinte) { (Get-Content $fichierEmpreinte -Raw).Trim() } else { $null }
    if ($existants -and $precedente -eq $empreinte) {
        Write-Output 'matériaux à jour'
        exit 0
    }
}

$racine = & (Join-Path $PSScriptRoot 'find-unreal.ps1')
if ($LASTEXITCODE -ne 0) { exit 1 }
$script = (Join-Path $PSScriptRoot 'build_materials.py').Replace([string][char]92, '/')
$editeur = Join-Path $racine 'Engine\Binaries\Win64\UnrealEditor-Cmd.exe'

# Pas de -nullrhi, et -AllowCommandletRendering : la compilation du matériau a besoin des shaders.
$arguments = @($uproject, '-run=pythonscript', "-script=`"$script`"", '-AllowCommandletRendering', '-unattended', '-nosplash', '-stdout', '-FullStdOutLogOutput', '-LogCmds="LogJson off"')
$debut = Get-Date
$sortie = & $editeur @arguments
$code = $LASTEXITCODE
$sortie | Select-String 'RG_MATERIAL|Failed to compile Material|LogMaterial: Error|LogShaderCompilers: Error|Error:|Traceback'

# Plan 81 : NS_RgParticles par le commandlet du module éditeur (build.ps1 compile RacingGameEditor avant), puis rechargement dans un autre processus.
if ($code -eq 0) {
    foreach ($mode in @('', '-verify')) {
        $cmd = @($uproject, '-run=RgBuildNiagara', $mode, '-AllowCommandletRendering', '-unattended', '-nosplash', '-stdout', '-FullStdOutLogOutput', '-LogCmds="LogJson off"') | Where-Object { $_ -ne '' }
        $sortieNiagara = & $editeur @cmd
        $codeNiagara = $LASTEXITCODE
        $sortieNiagara | Select-String 'RG_NIAGARA (construit|vérifié|manquant|compilation :)|Error:|Fatal error'
        if ($codeNiagara -ne 0) { $code = $codeNiagara; Write-Output "RG_NIAGARA échec ($mode) code $codeNiagara"; break }
    }
}
# Empreinte écrite seulement si les trois étapes ont réussi.
if ($code -eq 0) {
    New-Item -ItemType Directory -Force (Split-Path $fichierEmpreinte) | Out-Null
    [System.IO.File]::WriteAllText($fichierEmpreinte, $empreinte, [System.Text.Encoding]::ASCII)
}
Write-Output ("Durée : {0:N0} s ; code {1}" -f ((Get-Date) - $debut).TotalSeconds, $code)
exit $code
