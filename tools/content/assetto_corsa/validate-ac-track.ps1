<#
.SYNOPSIS
Valide un circuit importé sans l'utilisateur : audit des données, chrono, tours d'IA, puis client Godot et captures.

.DESCRIPTION
Portes : V1 audit_stage.py ; V2 chrono et rejeu headless ; V3 tours d'IA des trois voitures (tous terminés, temps à 20 % au plus
du meilleur) ; avec -Godot : V4 import des ressources, V5 rejeu d'un tour dans le client, V6 arbres 3D ; avec -Capture : V7 captures
du tour (fenêtre Godot requise) et planche ; avec -Recipes : V8 non-régression de l'importeur sur tous les circuits livrés.
Une porte non demandée s'affiche « NON LANCE » : le circuit n'est complet qu'avec -Godot -Capture -Recipes.
Une dérogation de la recette ("waivers": {"V3": {"vehicles": [...], "reason": "..."}}) s'affiche « DEROG ».
Rapport : artifacts/ac-validation/<id>/validation.json. Code 1 si une porte échoue.

.EXAMPLE
./tools/content/assetto_corsa/validate-ac-track.ps1 -Stage sebring -Godot -Capture -Recipes

.EXAMPLE
./tools/content/assetto_corsa/validate-ac-track.ps1 -Stage road_atlanta -Stages artifacts/ac-essai/road_atlanta/stages -Phase contact
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[a-z0-9_-]+$')][string]$Stage,
    [string]$Stages = 'content/stages',
    [ValidateSet('contact', 'livraison')][string]$Phase = 'livraison',
    [switch]$Godot,
    [switch]$Capture,
    [switch]$Recipes,
    [int]$Tour = 12,
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)

$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
Push-Location $repository
$env:PYTHONIOENCODING = 'utf-8'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$vehicles = @('2024_porsche_992_gt3_r', 'porsche_992_gt3_cup', 'mercedes_amg_gt3')
$out = Join-Path $repository "artifacts/ac-validation/$Stage"
New-Item -ItemType Directory -Force -Path $out | Out-Null
$stagesRoot = [IO.Path]::GetFullPath([IO.Path]::Combine($repository, $Stages))
$stageDir = Join-Path $stagesRoot $Stage
$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
$dll = Join-Path $repository 'src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll'
$devToolsDll = Join-Path $repository 'src/RacingGame.DevTools/bin/Release/net10.0/RacingGame.DevTools.dll'
$recipePath = Join-Path $PSScriptRoot "recipes/$Stage.json"
$waivers = $null
if (Test-Path -LiteralPath $recipePath) { $waivers = (Get-Content -LiteralPath $recipePath -Raw -Encoding UTF8 | ConvertFrom-Json).waivers }
$results = [System.Collections.Generic.List[object]]::new()

function Add-Porte([string]$Code, [string]$Statut, [string]$Texte) {
    $results.Add([pscustomobject]@{ code = $Code; status = $Statut; text = $Texte })
    Write-Host ('{0,-9} {1} {2}' -f $Statut, $Code, $Texte)
}

# Commande native, sortie dans un journal ; rend le code de retour.
function Invoke-Journal([string]$Executable, [string[]]$Arguments, [string]$Log) {
    $precedent = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Executable @Arguments 2>&1 | ForEach-Object { "$_" } | Set-Content -LiteralPath $Log -Encoding UTF8 }
    finally { $ErrorActionPreference = $precedent }
    return $LASTEXITCODE
}

# Godot avec dossier utilisateur isolé ; attend la ligne attendue (60 s au plus après la sortie) et rend le journal.
function Invoke-GodotIsole([string]$Name, [string[]]$Arguments, [string]$Expected) {
    $previousAppData = $env:APPDATA
    $previousUserData = $env:RACINGGAME_USERDATA
    $run = Join-Path $out "godot/$Name"
    if (Test-Path -LiteralPath $run) { Remove-Item -LiteralPath $run -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $run | Out-Null
    $log = Join-Path $run 'godot.log'
    try {
        $env:APPDATA = $run
        $env:RACINGGAME_USERDATA = Join-Path $run 'RacingGame'
        $userData = (Join-Path $run 'RacingGame/godot').Replace('\', '/')
        $all = @('--headless', '--path', $client, '--log-file', $log) + @($Arguments | ForEach-Object { $_.Replace('{userdata}', $userData) })
        $code = Invoke-Journal $godotExe $all (Join-Path $run 'console.log')
        $deadline = [DateTime]::UtcNow.AddSeconds(60)
        while ($Expected -and [DateTime]::UtcNow -lt $deadline -and -not ((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern $Expected -Quiet))) { Start-Sleep -Milliseconds 200 }
        $lines = @(if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Encoding UTF8 })
        return [pscustomobject]@{ Code = $code; Lines = $lines; Log = $log; Errors = @($lines | Where-Object { $_ -match '^(SCRIPT |SHADER )?ERROR:' }) }
    }
    finally {
        $env:APPDATA = $previousAppData
        $env:RACINGGAME_USERDATA = $previousUserData
    }
}

try {
    if (-not (Test-Path -LiteralPath (Join-Path $stageDir 'stage.json') -PathType Leaf)) { throw "stage.json absent : $stageDir" }

    # V1 : audit.
    $log = Join-Path $out 'audit.log'
    $code = Invoke-Journal 'python' @('-X', 'utf8', '-I', 'tools/content/assetto_corsa/audit_stage.py', $Stage, '--stages', $stagesRoot, '--phase', $Phase, '--json', "artifacts/ac-validation/$Stage/audit.json") $log
    Get-Content -LiteralPath $log -Encoding UTF8 | Where-Object { $_ -match '^(FAIL|AVERT|DEROG|AUDIT)' } | ForEach-Object { Write-Host "  $_" }
    Add-Porte 'V1' $(if ($code -eq 0) { 'PASS' } else { 'FAIL' }) "audit $Phase (journal : $log)"

    $log = Join-Path $out 'build.log'
    if ((Invoke-Journal 'dotnet' @('build', 'src/RacingGame.Physics.Headless', '-c', 'Release', '-v', 'q', '-nologo') $log) -ne 0) { throw "compilation du banc headless (journal : $log)" }
    $log = Join-Path $out 'build-devtools.log'
    if ((Invoke-Journal 'dotnet' @('build', 'src/RacingGame.DevTools', '-c', 'Release', '-v', 'q', '-nologo') $log) -ne 0) { throw "compilation des outils (journal : $log)" }
    $base = @($dll, '--vehicles', (Join-Path $repository 'content/vehicles'), '--stages', $stagesRoot)

    # V2 : chrono et rejeu.
    $log = Join-Path $out 'chrono.log'
    $code = Invoke-Journal 'dotnet' ($base + @('--stage', $Stage)) $log
    $pass = @(Select-String -LiteralPath $log -Pattern '^PASS ' -Encoding UTF8).Count
    Add-Porte 'V2' $(if ($code -eq 0 -and $pass -gt 0) { 'PASS' } else { 'FAIL' }) "chrono et rejeu : $pass contrôle(s) PASS (journal : $log)"

    # V3 : tours d'IA.
    $laps = foreach ($vehicle in $vehicles) {
        $log = Join-Path $out "ia-$vehicle.log"
        $replay = Join-Path $out "ia-$vehicle.rgreplay"
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $code = Invoke-Journal 'dotnet' (@($devToolsDll, '--vehicles', (Join-Path $repository 'content/vehicles'), '--stages', $stagesRoot) + @('--ai-lap', $vehicle, '--stage', $Stage, '--record', $replay)) $log
        $watch.Stop()
        $line = (Select-String -LiteralPath $log -Pattern "Tour de l'IA : .* en ([0-9]+[,.][0-9]+) s" -Encoding UTF8 | Select-Object -First 1)
        $seconds = if ($line) { [double]::Parse($line.Matches[0].Groups[1].Value.Replace(',', '.'), [Globalization.CultureInfo]::InvariantCulture) } else { 0 }
        $stop = ''
        if ($code -ne 0 -and (Test-Path -LiteralPath $replay)) {
            $infoLog = Join-Path $out "ia-$vehicle-info.log"
            $null = Invoke-Journal 'dotnet' @($devToolsDll, '--replay-info', $replay) $infoLog
            $end = Select-String -LiteralPath $infoLog -Pattern 'arriv.e \((-?[0-9]+[,.][0-9]+), (-?[0-9]+[,.][0-9]+)' -Encoding UTF8 | Select-Object -First 1
            if ($end) {
                $point = '{0},{1}' -f $end.Matches[0].Groups[1].Value.Replace(',', '.'), $end.Matches[0].Groups[2].Value.Replace(',', '.')
                $whereLog = Join-Path $out "ia-$vehicle-position.log"
                $null = Invoke-Journal 'python' @('-X', 'utf8', '-I', 'tools/content/assetto_corsa/audit_stage.py', $Stage, '--stages', $stagesRoot, "--locate=$point") $whereLog
                $stop = (Get-Content -LiteralPath $whereLog -Encoding UTF8 | Select-Object -First 1)
            }
        }
        [pscustomobject]@{ Vehicle = $vehicle; Finished = ($code -eq 0); Seconds = $seconds; Stop = $stop; Wall = $watch.Elapsed.TotalSeconds; Replay = $replay }
    }
    $finished = @($laps | Where-Object Finished)
    $best = if ($finished.Count) { ($finished | Measure-Object Seconds -Minimum).Minimum } else { 0 }
    $bad = @($laps | Where-Object { -not $_.Finished -or $_.Seconds -gt 1.2 * $best })
    foreach ($lap in $laps) {
        $text = if ($lap.Finished) { 'terminé en {0:0.0} s' -f $lap.Seconds } else { "NON terminé ; arrêt : $($lap.Stop)" }
        Write-Host ('  {0} : {1} (calcul {2:0} s)' -f $lap.Vehicle, $text, $lap.Wall)
    }
    $waived = @(if ($waivers.V3) { $waivers.V3.vehicles })
    $blocking = @($bad | Where-Object { $waived -notcontains $_.Vehicle })
    $status = if ($blocking.Count -gt 0 -or $finished.Count -eq 0) { 'FAIL' } elseif ($bad.Count -gt 0) { 'DEROG' } else { 'PASS' }
    $detail = if ($status -eq 'DEROG') { " : $($waivers.V3.reason)" } else { '' }
    Add-Porte 'V3' $status "tours d'IA : $($finished.Count)/$($laps.Count) terminés, $($bad.Count) hors critère$detail"

    $replayLap = $laps | Where-Object Finished | Select-Object -First 1
    if ($Godot -or $Capture) {
        if ($stagesRoot -ne (Join-Path $repository 'content\stages')) { throw '-Godot et -Capture ne lisent que content/stages.' }
        $godotExe = (Resolve-Path -LiteralPath $GodotPath).Path
        # L'exécutable graphique ne rend ni sortie ni code : la console voisine est prise.
        $console = $godotExe -replace '(?<!_console)\.exe$', '_console.exe'
        if (Test-Path -LiteralPath $console -PathType Leaf) { $godotExe = $console }
        $log = Join-Path $out 'build-client.log'
        if ((Invoke-Journal 'dotnet' @('build', 'RacingGame.sln', '-c', 'Debug', '--nologo', '-v', 'q') $log) -ne 0) { throw "compilation du client (journal : $log)" }
    }

    if ($Godot) {
        $import = Invoke-GodotIsole 'import' @('--import') ''
        $errors = @($import.Errors | Where-Object { $_ -match [regex]::Escape("stages/$Stage/") })
        $errors | Select-Object -First 5 | ForEach-Object { Write-Host "  $_" }
        Add-Porte 'V4' $(if ($import.Code -eq 0 -and $errors.Count -eq 0) { 'PASS' } else { 'FAIL' }) "import des ressources : code $($import.Code), $($errors.Count) erreur(s) sur le circuit"

        if ($replayLap) {
            $pattern = "Replay playback: $($replayLap.Vehicle) on $Stage"
            $play = Invoke-GodotIsole 'rejeu' @('--max-fps', '60', '--quit-after', '900', '--', '--replay', $replayLap.Replay) $pattern
            $started = @($play.Lines | Where-Object { $_.Contains($pattern) }).Count -gt 0
            $play.Lines | Where-Object { $_ -match '^(MASQUES|OPAQUES|FAMILLES|ROADUV|VEGETATION (?!masque))' } | ForEach-Object { Write-Host "  $_" }
            $play.Errors | Select-Object -First 5 | ForEach-Object { Write-Host "  $_" }
            Add-Porte 'V5' $(if ($started -and $play.Errors.Count -eq 0) { 'PASS' } else { 'FAIL' }) "rejeu dans le client : démarré=$started, $($play.Errors.Count) erreur(s) (journal : $($play.Log))"
        }
        else { Add-Porte 'V5' 'FAIL' 'rejeu dans le client : aucun tour d''IA terminé à rejouer' }

        if (Test-Path -LiteralPath (Join-Path $stageDir 'vegetation.json')) {
            $trees = Invoke-GodotIsole "vegetation/$Stage" @('--max-fps', '60', '--quit-after', '3600', '--script', (Join-Path $repository 'tools/godot/verify_vegetation.gd'), '--', '--vegetation', '{userdata}', '--stage', $Stage) '^(PASS|FAIL) '
            $ok = $trees.Code -eq 0 -and @($trees.Lines | Where-Object { $_ -match '^PASS ' }).Count -gt 0
            $trees.Lines | Where-Object { $_ -match '^(PASS|FAIL|VEGETATION (?!masque))' } | Select-Object -First 3 | ForEach-Object { Write-Host "  $_" }
            Add-Porte 'V6' $(if ($ok) { 'PASS' } else { 'FAIL' }) "arbres 3D (journal : $($trees.Log))"
        }
        else { Add-Porte 'V6' 'PASS' 'arbres 3D : le circuit n''en déclare pas' }
    }
    else { Add-Porte 'V4' 'NON LANCE' 'client Godot (V4 à V6) : -Godot' }

    if ($Capture) {
        $tag = "import-$Stage"
        $log = Join-Path $out 'captures.log'
        $code = Invoke-Journal 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $repository 'tools/godot/capture-track-render.ps1'),
            '-Tag', $tag, '-Stage', $Stage, '-State', 'tous', '-Quality', 'Haut', '-Tour', [string]$Tour, '-GodotPath', $godotExe) $log
        if ($code -eq 0) {
            $sheet = Join-Path $out 'planche.png'
            $code = Invoke-Journal 'python' @('-X', 'utf8', '-I', 'tools/content/assetto_corsa/contact_sheet.py', "captures/rendu-piste/$tag", $sheet) (Join-Path $out 'planche.log')
            Get-Content -LiteralPath "captures/rendu-piste/$tag/gpu.txt" -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "  $_" }
        }
        Add-Porte 'V7' $(if ($code -eq 0) { 'PASS' } else { 'FAIL' }) "captures du tour : planche $out\planche.png à juger (journal : $log)"
    }
    else { Add-Porte 'V7' 'NON LANCE' 'captures (fenêtre Godot) : -Capture' }

    if ($Recipes) {
        $log = Join-Path $out 'recettes.log'
        $code = Invoke-Journal 'python' @('-X', 'utf8', '-I', 'tools/content/assetto_corsa/check_recipes.py') $log
        Get-Content -LiteralPath $log -Encoding UTF8 | ForEach-Object { Write-Host "  $_" }
        Add-Porte 'V8' $(if ($code -eq 0) { 'PASS' } else { 'FAIL' }) 'non-régression de l''importeur sur les circuits livrés'
    }
    else { Add-Porte 'V8' 'NON LANCE' 'non-régression de l''importeur : -Recipes' }
}
catch {
    Add-Porte 'ARRET' 'FAIL' $_.Exception.Message
}
finally {
    Pop-Location
}
$report = [pscustomobject]@{ stage = $Stage; phase = $Phase; gates = $results }
[IO.File]::WriteAllText((Join-Path $out 'validation.json'), ($report | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding $false))
$failed = @($results | Where-Object status -eq 'FAIL').Count
Write-Host "VALIDATION $Stage : $failed porte(s) en échec ; rapport $out\validation.json"
exit $(if ($failed) { 1 } else { 0 })
