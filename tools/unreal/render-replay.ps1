# Rendu hors ligne d'un rejeu dans Unreal (PNG image par image), puis video.mp4 si ffmpeg est present.
# Contrat : docs/plans/archives/55-unreal-rejeux-hors-ligne/contrat-rejeu.md, "Script". Code 1 si echec.
param(
    [Parameter(Mandatory = $true)][string]$Replay,
    # Dossier de sortie ; defaut : captures/rejeu/<nom du rejeu>-<mode>.
    [string]$Out,
    [ValidateSet('cinema', 'pathtracer')][string]$Mode = 'cinema',
    [ValidatePattern('^\d+x\d+$')][string]$Resolution = '3840x2160',
    [ValidateRange(1, 240)][int]$Fps = 60,
    # Depart et duree en temps du rejeu (s).
    [ValidateRange(0, 100000)][double]$Start = 0,
    [ValidateRange(0.001, 100000)][double]$Duration = 10,
    [ValidateRange(1, 65536)][int]$Samples = 256,
    # Doivent designer le vehicule et le circuit du rejeu : le client choisit la carte d'apres la requete de session.
    [string]$Vehicle = 'porsche_992_gt3_cup',
    [string]$Stage = 'imola_2024'
)

$ErrorActionPreference = 'Stop'
$debut = Get-Date
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$uproject = Join-Path $repository 'src/clients/RacingGame.Client.Unreal/RacingGame.uproject'
$inv = [Globalization.CultureInfo]::InvariantCulture
$session = $null
$tache = $null
$processus = $null

try {
    if (-not (Test-Path -LiteralPath $Replay -PathType Leaf)) { throw "Rejeu introuvable : $Replay" }
    $rejeu = (Resolve-Path -LiteralPath $Replay).ProviderPath
    if (-not $Out) { $Out = Join-Path $repository "captures/rejeu/$([IO.Path]::GetFileNameWithoutExtension($rejeu))-$Mode" }
    # Chemin absolu relatif au dossier courant de PowerShell (le client a un autre dossier courant).
    $Out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
    New-Item -ItemType Directory -Force -Path $Out | Out-Null
    # Seules les sorties d'un rendu precedent sont retirees.
    Get-ChildItem -LiteralPath $Out -File | Where-Object { $_.Name -match '^frame_\d{6}\.png$' -or $_.Name -eq 'video.mp4' } |
        Remove-Item -Force

    $racine = & (Join-Path $PSScriptRoot 'find-unreal.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Moteur Unreal introuvable (find-unreal.ps1).' }
    $editeur = Join-Path $racine 'Engine\Binaries\Win64\UnrealEditor.exe'
    if (-not (Test-Path -LiteralPath $editeur)) { throw "Editeur absent : $editeur" }

    $resX, $resY = @($Resolution -split 'x' | ForEach-Object { [int]$_ })
    $images = [int][Math]::Round($Duration * $Fps, [MidpointRounding]::AwayFromZero)
    if ($images -le 0) { throw 'Aucune image a rendre (duree x fps).' }

    # Estimation indicative (RTX 5060 Ti) ; le reste reel est affiche apres chaque image.
    $megapixels = $resX * $resY / 1e6
    $parImage = if ($Mode -eq 'cinema') { 0.3 + 0.1 * $megapixels } else { 1.0 + $Samples * 0.006 * $megapixels }
    Write-Host ("{0} images ({1} s a {2} images/s), {3}, mode {4}. Estimation indicative : {5:N0} min, plus le chargement." -f `
        $images, $Duration.ToString($inv), $Fps, $Resolution, $Mode, [Math]::Ceiling($images * $parImage / 60))

    $utf8 = New-Object Text.UTF8Encoding $false
    $temp = [IO.Path]::GetTempPath()
    $session = Join-Path $temp "rg-session-$([guid]::NewGuid()).json"
    $requete = [ordered]@{
        version = 1; vehicleId = $Vehicle; stageId = $Stage; replayPath = $rejeu; rubberLevel = 0; opponents = @()
        conditions = [ordered]@{ preset = 0; intensity = 0; seed = 0; timeScale = 1; initialWater = 4; tireCompound = $null }
    }
    [IO.File]::WriteAllText($session, ($requete | ConvertTo-Json -Depth 6), $utf8)

    $tache = Join-Path $temp "rg-rejeu-$([guid]::NewGuid()).json"
    $task = [ordered]@{
        outDir = $Out.Replace('\', '/'); fps = $Fps; width = $resX; height = $resY; mode = $Mode; samples = $Samples
        start = $Start; duration = $Duration
    }
    [IO.File]::WriteAllText($tache, ($task | ConvertTo-Json -Depth 6), $utf8)

    $journal = Join-Path $Out 'journal.log'
    Remove-Item -LiteralPath $journal -ErrorAction SilentlyContinue
    # -ForceRes : une fenetre plus grande que l'ecran n'est pas reduite.
    $arguments = "`"$uproject`" -game -windowed -ForceRes -ResX=$resX -ResY=$resY -session=`"$session`" -rgreplayrender=`"$tache`" -unattended -nosplash -nosound -log -abslog=`"$journal`""
    $processus = Start-Process -FilePath $editeur -ArgumentList $arguments -PassThru
    $null = $processus.Handle   # sans cela, ExitCode peut rester vide

    # Attente sans duree maximale : abandon seulement apres 30 min sans nouvelle ligne au journal.
    $taille = -1
    $activite = Get-Date
    $derniere = ''
    while (-not $processus.WaitForExit(15000)) {
        if (-not (Test-Path -LiteralPath $journal)) { $nouvelle = -1 } else { $nouvelle = (Get-Item -LiteralPath $journal).Length }
        if ($nouvelle -ne $taille) {
            $taille = $nouvelle
            $activite = Get-Date
            if ($nouvelle -ge 0) {
                $ligne = Get-Content -LiteralPath $journal -Tail 200 | Where-Object { $_ -match 'RG_REPLAYRENDER image=' } | Select-Object -Last 1
                if ($ligne -and $ligne -ne $derniere) {
                    $derniere = $ligne
                    Write-Host ($ligne -replace '^.*RG_REPLAYRENDER ', '')
                }
            }
        }
        elseif (((Get-Date) - $activite).TotalMinutes -gt 30) { throw "Unreal muet depuis 30 min : processus tue. Journal : $journal" }
    }
    $code = $processus.ExitCode

    $lignes = if (Test-Path -LiteralPath $journal) { @(Get-Content -LiteralPath $journal) } else { @() }
    $erreurs = @($lignes | Where-Object { $_ -match 'RG_RENDER cvar absente|LogMaterial: Error|LogShaderCompilers: Error|RG_REPLAYRENDER (echec|rendu impossible|tache|plan|path tracer|vue path)|rg_session_resolve a echoue' })
    $erreurs | Select-Object -First 20 | ForEach-Object { Write-Host $_ }
    if ($code -ne 0) { throw "Unreal a quitte avec le code $code. Journal : $journal" }
    if ($erreurs.Count -gt 0) { throw "Lignes interdites dans le journal : $journal" }
    if (-not ($lignes | Where-Object { $_ -match 'RG_REPLAYRENDER fin .*echecs=0' })) { throw "Ligne de fin RG_REPLAYRENDER absente : $journal" }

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
        # Le motif %06d est interprete par ffmpeg ; un % dans le dossier doit etre double.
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
finally {
    # Interruption (Ctrl+C, erreur) : le client ne reste pas ouvert.
    if ($processus -and -not $processus.HasExited) { $processus.Kill() }
    foreach ($fichier in @($session, $tache)) {
        if ($fichier) { Remove-Item -LiteralPath $fichier -ErrorAction SilentlyContinue }
    }
}
