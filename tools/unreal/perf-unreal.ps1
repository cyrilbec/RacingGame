# Mesure de performance d'Unreal (lignes RG_PERF du journal) : vue cockpit forcee par -rgcockpit=1, qualite et reglages imposes.
# Exige un affichage et une session console (qwinsta : >console). Code 1 sans fenetre mesuree. N'arrete que le jeu qu'il lance.
param(
    [string]$Stage = 'sebring',
    [string]$Vehicle = 'porsche_992_gt3_cup',
    [ValidateSet('Bas', 'Moyen', 'Haut', 'Ultra')][string]$Quality = 'Haut',
    [string]$Resolution = '3440x1440',
    [ValidateRange(5, 600)][int]$Seconds = 40,
    # Reglages imposes « nom=valeur|nom=valeur » (memes noms que perf-ablation.ps1 -Set, ex. resolution_scale=100).
    [string]$Set = '',
    # UObject crees en course (apres la chauffe : 2 fenetres de 5 s) au-dela duquel la mesure echoue (code 1). Le defaut est impératif (zero).
    [ValidateRange(0, 1000000)][int]$AllocBudgetObjets = 0,
    # Autorise une session Bureau a distance : le decompte des UObject n'en depend pas, mais les temps d'image n'ont aucune valeur (RDP a 32 Hz).
    [switch]$BureauADistance,
    # Ne lance pas prepare.ps1 (build, imports) : le contenu et les binaires existants sont pris tels quels.
    [switch]$SansPreparation,
    [Parameter(Mandatory = $true)][string]$Tag
)

$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture
$userDataAvant = $env:RACINGGAME_USERDATA
$userDataEssai = $null
$processus = $null
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$uproject = Join-Path $repository 'src/clients/RacingGame.Client.Unreal/RacingGame.uproject'
$dossier = Join-Path $repository 'artifacts/perf-unreal'
$journal = Join-Path $dossier "$Tag.log"
$resultat = Join-Path $dossier "$Tag.txt"

function Get-Mediane([double[]]$valeurs) {
    $t = @($valeurs | Sort-Object)
    if ($t.Count -eq 0) { return 0.0 }
    $m = [int][math]::Floor($t.Count / 2)
    if ($t.Count % 2 -eq 1) { return $t[$m] } else { return ($t[$m - 1] + $t[$m]) / 2 }
}

try {
    $session = (& qwinsta 2>$null | Out-String)
    if ($session -notmatch '(?m)^\s*>console' -and -not $BureauADistance) {
        Write-Host 'Session non console (qwinsta ne montre pas >console) : mesure refusee.'
        exit 1
    }
    if (-not $SansPreparation) {
        & (Join-Path $PSScriptRoot 'prepare.ps1')
        if ($LASTEXITCODE -ne 0) { throw 'prepare.ps1 a echoue.' }
    }
    $racine = & (Join-Path $PSScriptRoot 'find-unreal.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Moteur Unreal introuvable (find-unreal.ps1).' }
    $editeur = Join-Path $racine 'Engine\Binaries\Win64\UnrealEditor.exe'

    $resX, $resY = @($Resolution -split 'x' | ForEach-Object { [int]$_ })
    $niveau = @{ Bas = 0; Moyen = 1; Haut = 2; Ultra = 3 }[$Quality]

    # Reglages imposes : nom_snake -> NomPascal (cle de render-settings.json).
    $reglages = [ordered]@{}
    foreach ($paire in @($Set -split '\|' | Where-Object { $_ })) {
        $nom, $valeur = $paire -split '=', 2
        $cle = (($nom.Trim() -split '_' | ForEach-Object { $_.Substring(0, 1).ToUpperInvariant() + $_.Substring(1) }) -join '')
        $reglages[$cle] = [int]$valeur
    }

    $userDataEssai = Join-Path ([IO.Path]::GetTempPath()) "rg-userdata-$([guid]::NewGuid())"
    $dossierMoteur = Join-Path $userDataEssai 'unreal'
    New-Item -ItemType Directory -Force $dossierMoteur | Out-Null
    $fichier = [ordered]@{ version = 1; quality = $niveau }
    if ($reglages.Count -gt 0) { $fichier.settings = $reglages }
    $fichier | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $dossierMoteur 'render-settings.json') -Encoding ascii
    $env:RACINGGAME_USERDATA = $userDataEssai

    $requete = Join-Path ([IO.Path]::GetTempPath()) "rg-session-$([guid]::NewGuid()).json"
    [ordered]@{
        version = 1; vehicleId = $Vehicle; stageId = $Stage; rubberLevel = 0; opponents = @()
        conditions = [ordered]@{ preset = 0; intensity = 0; seed = 0; timeScale = 1; initialWater = 4; tireCompound = $null }
    } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $requete -Encoding ascii

    New-Item -ItemType Directory -Force $dossier | Out-Null
    if (Test-Path -LiteralPath $journal) { Remove-Item -LiteralPath $journal -Force }
    $arguments = "`"$uproject`" -game -windowed -ResX=$resX -ResY=$resY -session=`"$requete`" -rgcockpit=1 -unattended -nosplash -nosound -log -abslog=`"$journal`""
    $processus = Start-Process -FilePath $editeur -ArgumentList $arguments -PassThru

    $ignorees = 2
    $voulues = $ignorees + [int][math]::Ceiling($Seconds / 5.0)
    $limite = (Get-Date).AddMinutes(15)
    $lignes = @()
    while ((Get-Date) -lt $limite -and -not $processus.HasExited) {
        Start-Sleep -Seconds 5
        if (Test-Path -LiteralPath $journal) {
            $lignes = @(Get-Content -LiteralPath $journal -ErrorAction SilentlyContinue | Where-Object { $_ -match 'RG_PERF images=' })
            if ($lignes.Count -ge $voulues) { break }
        }
    }
    if (-not $processus.HasExited) { $processus.Kill(); $processus.WaitForExit(10000) | Out-Null }
    Remove-Item -LiteralPath $requete -ErrorAction SilentlyContinue

    $mesurees = @($lignes | Select-Object -Skip $ignorees)
    if ($mesurees.Count -eq 0) { Write-Host 'Aucune fenetre mesuree.'; exit 1 }
    function Get-Champ([string]$nom) { Get-Mediane @($mesurees | ForEach-Object { if ($_ -match "$nom=([-0-9.]+)") { [double]::Parse($Matches[1], $inv) } }) }
    $champs = [ordered]@{ image_ms = 'image_ms'; p99_ms = 'p99_ms'; gpu_ms = 'gpu_ms'; ecran_pct = 'ecran_pct'; cpu_jeu_ms = 'cpu_jeu_ms'; cpu_rendu_ms = 'cpu_rendu_ms'; cpu_rhi_ms = 'cpu_rhi_ms' }
    $sortie = 'PERF-UNREAL ' + (($champs.Keys | ForEach-Object { "$_=" + (Get-Champ $champs[$_]).ToString('0.###', $inv) }) -join ' ') + ' vue=cockpit'
    # Objets Unreal crees depuis la fin de la chauffe (RG_PERF crees_en_course, cumulatif) : la derniere fenetre mesuree porte le total.
    $dernier = $mesurees[-1]
    $crees = if ($dernier -match 'crees_en_course=(-?\d+)') { [int64]$Matches[1] } else { -1 }
    $vivants = if ($dernier -match 'uobjets=(\d+)') { [int64]$Matches[1] } else { -1 }
    $alloc = "ALLOC  $($mesurees.Count * 5) s de course  UObject crees $crees (budget $AllocBudgetObjets)  vivants $vivants"
    Set-Content -LiteralPath $resultat -Value @($sortie, $alloc, "fenetres=$($mesurees.Count) tag=$Tag qualite=$Quality resolution=$Resolution reglages=$Set") -Encoding ascii
    Write-Host $sortie
    Write-Host $alloc
    if ($crees -lt 0) { Write-Host 'FAIL  decompte des UObject absent du journal (RG_PERF crees_en_course).'; exit 1 }
    if ($crees -gt $AllocBudgetObjets) { Write-Host "FAIL  $crees UObject crees en course (budget $AllocBudgetObjets) : voir RacingGame.log, NewObject/SpawnActor en conduite."; exit 1 }
}
catch {
    Write-Host $_.Exception.Message
    exit 1
}
finally {
    if ($processus -and -not $processus.HasExited) { $processus.Kill() }
    $env:RACINGGAME_USERDATA = $userDataAvant
    if ($userDataEssai) { Remove-Item -LiteralPath $userDataEssai -Recurse -Force -ErrorAction SilentlyContinue }
}
