# Planche de rendu Unreal : une capture par vue et par etat, statistiques de luminance.
# Contrat : docs/plans/archives/46-unreal-lumiere/contrat-capture.md. Code 1 si echec. Ne lance jamais Godot.
param(
    [Parameter(Mandatory = $true)][string]$Tag,
    [ValidateSet('sebring', 'long_beach', 'daytona', 'road_atlanta')][string]$Stage = 'sebring',
    [ValidateSet('track', 'car')][string]$Views = 'track',
    [ValidateSet('sec', 'couvert', 'pluie', 'gomme', 'humide', 'mouille', 'route', 'tous')][string]$State = 'sec',
    [ValidateSet(0, 1)][int]$RoadDebug = 0,
    [ValidateSet('Bas', 'Moyen', 'Haut', 'Ultra')][string]$Quality = 'Haut',
    [string]$Resolution = '1920x1080',
    [string]$Vehicle = 'porsche_992_gt3_cup',
    # Livree du joueur (identifiant de visual.liveries) ; vide = celle du vehicule.
    [string]$Livery = '',
    # Forcage des adversaires : nombre, transmis a la requete de session (modeles de -OpponentVehicles en boucle).
    [ValidateRange(0, 31)][int]$Opponents = 0,
    # Overlay « Performances graphiques » forcé pour cette capture seule : 0 masqué, 1 affiché, -1 = réglage de l'hôte.
    [ValidateSet(-1, 0, 1)][int]$PerfOverlay = -1,
    [string[]]$OpponentVehicles = @('mercedes_amg_gt3', '2024_porsche_992_gt3_r', 'porsche_992_gt3_cup'),
    [string]$Exec,
    # Forcages de carrosserie (contrat-carrosserie) : temperature des disques (degres C) et salete 0-1.
    [Nullable[double]]$DiscC = $null,
    [Nullable[double]]$Dirt = $null,
    # Forcage des gerbes : debit d'arc et de jet de chaque roue (kg/s), a une vitesse fictive de 30 m/s (plan 51).
    [Nullable[double]]$Spray = $null,
    # Forcage de la fumee des pneus : debit de chaque roue arriere (kg/s), a l'arret (-rgtiresmoke du client).
    [Nullable[double]]$TireSmoke = $null,
    # Forcage des balais : part du balayage, 0 = angle de repos, 1 = fin de course (plan 51, prompt 05).
    [Nullable[double]]$Wiper = $null,
    # Forcages des degats (plan 54, prompt 04) : poids 0-1 de toutes les zones dmg_<zone>, et detachement (1 = lame et aileron absents).
    [Nullable[double]]$Damage = $null,
    [Nullable[double]]$Detach = $null,
    # Mise en marche reelle des balais (1 intermittent, 2 lent, 3 rapide) : profil de commandes temporaire liant la touche H a
    # « changer de mode », dans un dossier utilisateur temporaire (RACINGGAME_USERDATA) ; le dossier du joueur n'est pas touche.
    [ValidateRange(0, 3)][int]$WiperMode = 0,
    # Images entre la pose d'une vue et sa capture (le faire varier montre les balais a un autre instant).
    [ValidateRange(61, 2000)][int]$ViewFrames = 90,
    [string]$ListCVars = '',
    # Arguments ajoutes a la ligne de commande du client (ex. -rgparticletest=1).
    [string]$Extra = '',
    # Rejeu joue pendant la capture (vehicule et circuit du rejeu a donner aussi) : montre la voiture en mouvement.
    [string]$Replay,
    [string]$Compare
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$debut = Get-Date
$userDataAvant = $env:RACINGGAME_USERDATA
$userDataEssai = $null
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$client = Join-Path $repository 'src/clients/RacingGame.Client.Unreal'
$uproject = Join-Path $client 'RacingGame.uproject'
$root = Join-Path $repository 'captures/rendu-unreal'
$folder = Join-Path $root $Tag
# Vues « track » (tools/godot, contrat-capture) ou « car » (tools/unreal, contrat-carrosserie).
$viewsFile = if ($Views -eq 'car') { Join-Path (Join-Path $repository 'tools/unreal') 'capture_car_views.json' } else { Join-Path (Join-Path $repository 'tools/godot') 'capture_track_views.json' }
$viewsByStage = Get-Content -LiteralPath $viewsFile -Raw | ConvertFrom-Json
$inv = [Globalization.CultureInfo]::InvariantCulture

$resX, $resY = @($Resolution -split 'x' | ForEach-Object { [int]$_ })
$qualityLevel = @{ Bas = 0; Moyen = 1; Haut = 2; Ultra = 3 }[$Quality]
$states = switch ($State) {
    'tous' { @('sec', 'couvert', 'pluie') }
    'route' { @('gomme', 'humide', 'mouille') }
    default { @($State) }
}

# Conditions de session et forcages par etat (contrat-capture-route.md, tableau des etats).
$etats = @{
    sec     = @{ preset = 0; intensity = 0;  forcage = 'heat';       valeur = 1.0; initialWater = 4; rubberLevel = 0 }
    couvert = @{ preset = 0; intensity = 0;  forcage = 'cloudCover'; valeur = 0.9; initialWater = 4; rubberLevel = 0 }
    pluie   = @{ preset = 1; intensity = 30; forcage = 'rain';       valeur = 0.6; initialWater = 4; rubberLevel = 0 }
    gomme   = @{ preset = 0; intensity = 0;  forcage = 'rain';       valeur = 0.0; initialWater = 0; rubberLevel = 1 }
    humide  = @{ preset = 0; intensity = 0;  forcage = 'rain';       valeur = 0.0; initialWater = 1; rubberLevel = 1 }
    mouille = @{ preset = 1; intensity = 60; forcage = 'rain';       valeur = 1.0; initialWater = 3; rubberLevel = 1 }
}

function Get-Statistiques([string]$chemin) {
    $image = [Drawing.Bitmap]::FromFile($chemin)
    try {
        $petite = New-Object Drawing.Bitmap 192, 108
        $g = [Drawing.Graphics]::FromImage($petite)
        $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBilinear
        $g.DrawImage($image, 0, 0, 192, 108)
        $g.Dispose()
        $somme = 0.0; $noir = 0; $brule = 0; $n = 0
        for ($x = 0; $x -lt 192; $x++) {
            for ($y = 0; $y -lt 108; $y++) {
                $c = $petite.GetPixel($x, $y)
                $l = (0.2126 * $c.R + 0.7152 * $c.G + 0.0722 * $c.B) / 255
                $somme += $l; $n++
                if ($l -lt 0.02) { $noir++ }
                if ($l -gt 0.98) { $brule++ }
            }
        }
        $petite.Dispose()
        return [pscustomobject]@{ luma = $somme / $n; noir = $noir / $n; brule = $brule / $n }
    }
    finally { $image.Dispose() }
}

function Save-Comparaison([string]$dossierGodot, [string]$stageId, [string]$etatId, $vues) {
    # Image Godot a gauche (l'etat pluie lit mouille), Unreal a droite ; case grise si absente.
    $etatGodot = if ($etatId -eq 'pluie') { 'mouille' } else { 'sec' }
    $width = 800; $height = 450; $gap = 4; $header = 28
    $sheet = [Drawing.Bitmap]::new(2 * $width + 3 * $gap, $header + $vues.Count * ($height + $gap) + $gap)
    $g = [Drawing.Graphics]::FromImage($sheet)
    $g.Clear([Drawing.Color]::Black)
    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $font = [Drawing.Font]::new('Arial', 16, [Drawing.GraphicsUnit]::Pixel)
    $g.DrawString("$stageId-$etatId : Godot | Unreal", $font, [Drawing.Brushes]::White, 4, 4)
    for ($row = 0; $row -lt $vues.Count; $row++) {
        $nom = "$stageId-$etatId-$($vues[$row].name)"
        foreach ($column in 0, 1) {
            $x = $gap + $column * ($width + $gap); $y = $header + $gap + $row * ($height + $gap)
            $file = if ($column -eq 0) { Join-Path $dossierGodot "$stageId-$etatGodot-$($vues[$row].name).png" } else { Join-Path $folder "$nom.png" }
            if (Test-Path -LiteralPath $file) {
                $image = [Drawing.Image]::FromFile($file)
                $g.DrawImage($image, $x, $y, $width, $height)
                $image.Dispose()
            } else {
                $g.FillRectangle([Drawing.Brushes]::Gray, $x, $y, $width, $height)
            }
            $g.FillRectangle([Drawing.Brushes]::Black, $x, $y, $width, 24)
            $g.DrawString("$nom - $(if ($column -eq 0) { 'Godot' } else { 'Unreal' })", $font, [Drawing.Brushes]::White, $x + 4, $y + 3)
        }
    }
    $g.Dispose()
    $chemin = Join-Path $folder "comparaison-$stageId-$etatId.png"
    $sheet.Save($chemin, [Drawing.Imaging.ImageFormat]::Png)
    $sheet.Dispose()
    return $chemin
}

try {
    $racine = & (Join-Path $PSScriptRoot 'find-unreal.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Moteur Unreal introuvable (find-unreal.ps1).' }
    $editeur = Join-Path $racine 'Engine\Binaries\Win64\UnrealEditor.exe'
    if (-not (Test-Path -LiteralPath $editeur)) { throw "Editeur absent : $editeur" }
    $vues = @($viewsByStage.$Stage)
    if ($vues.Count -eq 0) { throw "Aucune vue '$Views' pour l'etape $Stage." }

    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
    New-Item -ItemType Directory -Path $folder | Out-Null
    $outDir = $folder.Replace('\', '/')
    $temp = [IO.Path]::GetTempPath()

    if ($WiperMode -gt 0) {
        $userDataEssai = Join-Path $temp "rg-userdata-$([guid]::NewGuid())"
        $controles = Join-Path $userDataEssai 'unreal\controls'
        New-Item -ItemType Directory -Force $controles | Out-Null
        $idProfil = [guid]::NewGuid().ToString()
        $clavier = [ordered]@{ backend = 'keyboard'; instanceId = 'physical'; productId = ''; name = 'Clavier' }
        $liaison = [ordered]@{ action = [ordered]@{ kind = 'WiperModeCycle'; gear = 0 }; primary = [ordered]@{ device = $clavier; code = 72; behavior = 'Momentary' } }
        $profil = [ordered]@{ version = 1; id = $idProfil; name = 'Capture'; transmission = 'Automatic'; clutch = 'Assisted'; bindings = @($liaison) }
        [ordered]@{ version = 1; activeProfileId = $idProfil; profiles = @($profil) } | ConvertTo-Json -Depth 8 |
            Set-Content -LiteralPath (Join-Path $controles 'controls-profiles.json') -Encoding ascii
        $env:RACINGGAME_USERDATA = $userDataEssai
    }

    $listeAdversaires = @(for ($i = 0; $i -lt $Opponents; $i++) { $OpponentVehicles[$i % $OpponentVehicles.Count] })

    foreach ($etatId in $states) {
        $cond = $etats[$etatId]
        $prefix = "$Stage-$etatId"
        $journal = Join-Path $folder "journal-$Stage-$etatId.log"

        # Requete de session (fichier temporaire).
        $session = Join-Path $temp "rg-session-$([guid]::NewGuid()).json"
        $requete = [ordered]@{
            version = 1; vehicleId = $Vehicle; stageId = $Stage; rubberLevel = $cond.rubberLevel; opponents = $listeAdversaires
            conditions = [ordered]@{ preset = $cond.preset; intensity = $cond.intensity; seed = 0; timeScale = 1; initialWater = $cond.initialWater; tireCompound = $null }
        }
        if ($Livery) { $requete.liveryId = $Livery }
        if ($Replay) { $requete.replayPath = (Resolve-Path -LiteralPath $Replay).ProviderPath }
        $requete | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $session -Encoding ascii

        # Tache de capture (fichier temporaire).
        $tache = Join-Path $temp "rg-tache-$([guid]::NewGuid()).json"
        $task = [ordered]@{
            outDir = "$outDir"; prefix = $prefix; quality = $qualityLevel; width = $resX; height = $resY; fovVerticalDeg = 72
            settleFrames = 120; viewFrames = $ViewFrames; gpuFrames = 60
            cloudCover = $null; rain = $null; heat = $null; discC = $DiscC; dirt = $Dirt; spray = $Spray; tireSmoke = $TireSmoke; wiper = $Wiper
            wiperPresses = $WiperMode; wiperKey = 72
            exec = @(if ($Exec) { $Exec })   # @() autour du if : un seul ordre reste un tableau JSON
            listCVars = $ListCVars
            views = $vues
            opponents = $Opponents
            perfOverlay = $(if ($PerfOverlay -ge 0) { $PerfOverlay } else { $null })
            damage = $Damage; detach = $Detach
        }
        $task[$cond.forcage] = $cond.valeur
        $task | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $tache -Encoding ascii

        $arguments = "`"$uproject`" -game -windowed -ResX=$resX -ResY=$resY -session=`"$session`" -rgcapture=`"$tache`" -rgroaddebug=$RoadDebug -unattended -nosplash -nosound -log -abslog=`"$journal`""
        if ($null -ne $TireSmoke) { $arguments += " -rgtiresmoke=$($TireSmoke.ToString($inv))" }
        if ($Extra) { $arguments += " $Extra" }
        $processus = Start-Process -FilePath $editeur -ArgumentList $arguments -PassThru
        if (-not $processus.WaitForExit(30 * 60 * 1000)) {
            $processus.Kill()
            throw "Unreal depasse 30 min ($prefix) : processus tue."
        }
        $code = $processus.ExitCode
        Remove-Item -LiteralPath $session, $tache -ErrorAction SilentlyContinue

        $lignes = if (Test-Path -LiteralPath $journal) { @(Get-Content -LiteralPath $journal) } else { @() }
        $interdites = @($lignes | Where-Object { $_ -match 'RG_RENDER cvar absente|LogMaterial: Error|LogShaderCompilers: Error' })
        $interdites | ForEach-Object { Write-Host $_ }
        if ($interdites.Count -gt 0) { throw "Lignes interdites dans le journal ($prefix)." }
        if ($code -ne 0) { throw "Unreal a quitte avec le code $code ($prefix)." }
        if (-not ($lignes | Where-Object { $_ -match 'RG_CAPTURE fin' })) { throw "Ligne RG_CAPTURE fin absente ($prefix)." }

        # Statistiques par vue.
        $stats = @()
        foreach ($view in $vues) {
            $png = Join-Path $folder "$prefix-$($view.name).png"
            if (-not (Test-Path -LiteralPath $png)) { throw "PNG manquant : $png" }
            $s = Get-Statistiques $png
            $stats += "$prefix-$($view.name) luma=$($s.luma.ToString('0.000', $inv)) noir=$($s.noir.ToString('0.000', $inv)) brule=$($s.brule.ToString('0.000', $inv))"
        }
        $stats | Add-Content -LiteralPath (Join-Path $folder 'stats.txt') -Encoding ascii

        if ($Compare) {
            $sheet = Save-Comparaison $Compare $Stage $etatId $vues
            Write-Host $sheet
        }
    }

    Get-ChildItem -LiteralPath $folder -Filter '*.png' | ForEach-Object { Write-Host $_.FullName }
    Get-Content -LiteralPath (Join-Path $folder 'gpu.txt')
    Get-Content -LiteralPath (Join-Path $folder 'stats.txt')
    Write-Host ("Duree : {0:N0} s" -f ((Get-Date) - $debut).TotalSeconds)
}
catch {
    Write-Host $_.Exception.Message
    exit 1
}
finally {
    $env:RACINGGAME_USERDATA = $userDataAvant
    if ($userDataEssai) { Remove-Item -LiteralPath $userDataEssai -Recurse -Force -ErrorAction SilentlyContinue }
}
