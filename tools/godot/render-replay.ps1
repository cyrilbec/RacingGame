# Rendu hors ligne d'un rejeu dans Godot (Movie Maker, PNG image par image), puis video.mp4 si ffmpeg est present.
# Contrat : docs/plans/84-alignement-clients/contrat-rendu-rejeu.md. Code 1 si echec.
param(
    [Parameter(Mandatory = $true)][string]$Replay,
    # Dossier de sortie ; defaut : captures/rejeu/<nom du rejeu>-godot.
    [string]$Out,
    [ValidatePattern('^\d+x\d+$')][string]$Resolution = '1920x1080',
    [ValidateRange(1, 240)][int]$Fps = 60,
    # Depart et duree en temps du rejeu (s) ; le depart n'est pas encore pris en charge (0 seulement).
    [ValidateRange(0, 100000)][double]$Start = 0,
    [ValidateRange(0.001, 100000)][double]$Duration = 10,
    [string]$GodotPath = $(if ($env:RACINGGAME_GODOT) { $env:RACINGGAME_GODOT } else { 'Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe' })
)

$ErrorActionPreference = 'Stop'
$debut = Get-Date
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$client = Join-Path $repository 'src/clients/RacingGame.Client.Godot'
try {
    if ($Start -ne 0) { throw '-Start n''est pas pris en charge par le client Godot (0 seulement).' }
    if (-not (Test-Path -LiteralPath $Replay -PathType Leaf)) { throw "Rejeu introuvable : $Replay" }
    $rejeu = (Resolve-Path -LiteralPath $Replay).ProviderPath
    if (-not $Out) { $Out = Join-Path $repository "captures/rejeu/$([IO.Path]::GetFileNameWithoutExtension($rejeu))-godot" }
    $Out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
    New-Item -ItemType Directory -Force -Path $Out | Out-Null
    Get-ChildItem -LiteralPath $Out -File | Where-Object { $_.Name -match '^frame.*\.png$' -or $_.Name -eq 'video.mp4' } | Remove-Item -Force

    $godot = $GodotPath
    if (-not [IO.Path]::IsPathRooted($godot)) { $godot = Join-Path $repository $godot }
    if (-not (Test-Path -LiteralPath $godot -PathType Leaf)) { throw "Console Godot introuvable : $godot" }

    $images = [int][Math]::Round($Duration * $Fps, [MidpointRounding]::AwayFromZero)
    if ($images -le 0) { throw 'Aucune image a rendre (duree x fps).' }
    Write-Host "$images images ($Duration s a $Fps images/s), $Resolution."

    $journal = Join-Path $Out 'journal.log'
    $arguments = @('--path', $client, '--write-movie', (Join-Path $Out 'frame.png'), '--fixed-fps', $Fps, '--quit-after', $images, '--resolution', $Resolution,
        '--log-file', $journal, '--', '--replay', $rejeu, '--offline-step', '--replay-cams')
    # Reglages isoles (le client verrouille son dossier de reglages) : .NET ignore APPDATA, seul RACINGGAME_USERDATA le detourne.
    $reglages = Join-Path ([IO.Path]::GetTempPath()) "rg-rejeu-godot-$([guid]::NewGuid())"
    $precedent = $env:RACINGGAME_USERDATA
    $env:RACINGGAME_USERDATA = Join-Path $reglages 'RacingGame'
    $processus = Start-Process $godot -NoNewWindow -PassThru -Wait -ArgumentList ($arguments | ForEach-Object { '"' + $_ + '"' })
    $env:RACINGGAME_USERDATA = $precedent
    Remove-Item -LiteralPath $reglages -Recurse -Force -ErrorAction SilentlyContinue
    if ($processus.ExitCode) { throw "Godot a quitte avec le code $($processus.ExitCode). Journal : $journal" }
    # Le journal peut etre rempli apres la sortie du processus : courte attente avant lecture.
    Start-Sleep -Seconds 2
    $erreurs = @(Select-String -LiteralPath $journal -Pattern 'ERROR:', 'SCRIPT ERROR', 'SHADER ERROR' -ErrorAction SilentlyContinue)
    if ($erreurs.Count -gt 0) { $erreurs | Select-Object -First 10 | ForEach-Object { Write-Host $_.Line }; throw "Erreurs dans le journal Godot : $journal" }

    # Le Movie Maker nomme les images frame<8 chiffres>.png ; renommage en frame_%06d.png depuis 0.
    $fichiers = @(Get-ChildItem -LiteralPath $Out -File | Where-Object { $_.Name -match '^frame\d+\.png$' } | Sort-Object Name)
    $i = 0
    foreach ($f in $fichiers) { Rename-Item -LiteralPath $f.FullName -NewName ('frame_{0:D6}.png' -f $i++) }
    $produites = @(Get-ChildItem -LiteralPath $Out -File | Where-Object { $_.Name -match '^frame_\d{6}\.png$' }).Count
    if ($produites -ne $images) { throw "$produites images au lieu de $images dans $Out" }
    Write-Host "$produites images : $Out"

    $ffmpeg = $env:RACINGGAME_FFMPEG
    if (-not $ffmpeg) {
        $commande = Get-Command ffmpeg -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($commande) { $ffmpeg = $commande.Source }
    }
    if (-not $ffmpeg -or -not (Test-Path -LiteralPath $ffmpeg -PathType Leaf)) {
        Write-Host 'ffmpeg introuvable (RACINGGAME_FFMPEG ou PATH) : PNG seuls, pas de video.mp4.'
    }
    else {
        $video = Join-Path $Out 'video.mp4'
        $motif = $Out.Replace('%', '%%') + '\frame_%06d.png'
        & $ffmpeg -hide_banner -loglevel error -y -framerate $Fps -start_number 0 -i $motif -c:v libx264 -crf 16 -pix_fmt yuv420p $video
        if ($LASTEXITCODE -ne 0) { throw "ffmpeg a echoue (code $LASTEXITCODE) ; les PNG restent dans $Out" }
        Write-Host "Video : $video"
    }
    Write-Host ("Duree : {0:N0} s" -f ((Get-Date) - $debut).TotalSeconds)
    exit 0
}
catch {
    Write-Host $_.Exception.Message
    exit 1
}
