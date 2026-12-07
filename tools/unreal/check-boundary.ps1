# Garde-fou G6 (plan 78) : frontière du module Unreal. Sans -Path : tous les .h et .cpp du module et l'en-tête RacingGameStrict.h.
# Avec -Path : ce seul fichier. Autorisé : en-têtes Unreal et système, fichiers du module (y compris par chemin relatif, Tests/),
# rg_*.h de src/RacingGame.Host.Native/include, et les seuls en-têtes du banc listés dans $benchAutorises (tools/native/bench).
# Refusé : inclusion hors du module (..), chemin absolu, rg_*.h inconnu, littéral de chemin « content/ », .cpp dont la première
# inclusion n'est pas RacingGameStrict.h. Code 0 si conforme ; sinon 1 et une ligne par violation nommant le fichier.
# Garde-fou vocabulaire (plan 80), sans -Path : rg_vocab.py, ses énumérations, HANDLERS de rg_look_import.py et le générateur
# (HeaderGenerator --check-vocab) doivent concorder ; une énumération sans gestionnaire échoue. -DossierUnreal : dossier de ces deux
# fichiers (tools/unreal par défaut).
param([string]$Path, [string]$DossierUnreal)
$ErrorActionPreference = 'Stop'
$depot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $DossierUnreal) { $DossierUnreal = $PSScriptRoot }
$module = Join-Path $depot 'src\clients\RacingGame.Client.Unreal\Source\RacingGame'
$include = Join-Path $depot 'src\RacingGame.Host.Native\include'
$bench = Join-Path $depot 'tools\native\bench'
$strict = 'RacingGameStrict.h'
# En-têtes du banc inclus aujourd'hui par le module (liste fermée : un ajout exige de l'écrire ici).
$benchAutorises = @('rg_win_keys.h')
$erreurs = 0

function Write-Violation([string]$fichier, [int]$ligne, [string]$message) {
    Write-Output ("{0}:{1} : {2}" -f $fichier, $ligne, $message)
    $script:erreurs++
}

function Test-Fichier([string]$fichier) {
    $dossier = Split-Path -Parent $fichier
    $numero = 0
    $premiere = $null
    foreach ($ligne in (Get-Content -LiteralPath $fichier)) {
        $numero++
        if ($ligne -match '^\s*#\s*include\s*[<"]([^>"]+)[>"]') {
            $nom = $Matches[1]
            if ($null -eq $premiere) { $premiere = $nom }
            $feuille = Split-Path -Leaf $nom
            $resolu = [System.IO.Path]::GetFullPath((Join-Path $dossier $nom))
            if ($feuille -match '^rg_[A-Za-z0-9_]+\.h$') {
                if (Test-Path -LiteralPath (Join-Path $include $nom) -PathType Leaf) {
                    # en-tête de l'API C (src/RacingGame.Host.Native/include)
                } elseif ($benchAutorises -contains $feuille -and (Test-Path -LiteralPath (Join-Path $bench $feuille) -PathType Leaf)) {
                    # en-tête du banc, liste fermée
                } else {
                    Write-Violation $fichier $numero "rg_*.h absent de src/RacingGame.Host.Native/include et hors liste du banc : $nom"
                }
            } elseif ($resolu.StartsWith($module + '\', [System.StringComparison]::OrdinalIgnoreCase)) {
                # fichier du module, par chemin relatif (Tests/ inclut ../)
            } elseif ($nom -match '\.\.' -or $nom -match '^[/\\]' -or $nom -match '^[A-Za-z]:') {
                Write-Violation $fichier $numero "inclusion hors frontière : $nom"
            } elseif (Test-Path -LiteralPath $resolu -PathType Leaf) {
                Write-Violation $fichier $numero "inclusion d'un fichier hors du module : $nom"
            }
        }
        if ($ligne -cmatch '"[^"]*content[/\\]') {
            Write-Violation $fichier $numero "lecture de content/ par chemin littéral"
        }
    }
    # Première inclusion : RacingGameStrict.h, qui doit exister depuis le dossier du .cpp ou depuis le module (Tests/ : ../).
    if ($fichier -like '*.cpp' -and ($null -eq $premiere -or (Split-Path -Leaf $premiere) -ne $strict -or -not ((Test-Path -LiteralPath (Join-Path (Split-Path -Parent $fichier) $premiere) -PathType Leaf) -or (Test-Path -LiteralPath (Join-Path $module $premiere) -PathType Leaf)))) {
        Write-Violation $fichier 1 "première inclusion : $strict attendu (trouvé : $premiere)"
    }
}

function Test-Vocabulaire([string]$dossier) {
    $vocab = Join-Path $dossier 'rg_vocab.py'
    $handlers = Join-Path $dossier 'rg_look_import.py'
    foreach ($fichier in @($vocab, $handlers)) {
        if (-not (Test-Path -LiteralPath $fichier -PathType Leaf)) { Write-Violation $fichier 1 "fichier du vocabulaire absent"; return }
    }
    # Énumérations de VOCABULARY : une ligne « "Enum": ("Valeur", ...) » par énumération.
    $enums = @{}
    foreach ($ligne in (Get-Content -LiteralPath $vocab)) {
        if ($ligne -match '^\s*"(\w+)"\s*:\s*\((.*)\)') {
            $enums[$Matches[1]] = @([regex]::Matches($Matches[2], '"(\w+)"') | ForEach-Object { $_.Groups[1].Value })
        }
    }
    # Clés de HANDLERS : « ("Enum", "Valeur"): » dans HANDLERS = { ... }, fermeture en colonne 0.
    $bloc = [regex]::Match((Get-Content -LiteralPath $handlers -Raw), 'HANDLERS\s*=\s*\{(.*?)\n\}', 'Singleline')
    if (-not $bloc.Success) { Write-Violation $handlers 1 "HANDLERS introuvable"; return }
    $cles = @()
    foreach ($m in [regex]::Matches($bloc.Groups[1].Value, '\(\s*"(\w+)"\s*,\s*"(\w+)"\s*\)\s*:')) { $cles += ,@($m.Groups[1].Value, $m.Groups[2].Value) }
    foreach ($enum in $enums.Keys) {
        foreach ($valeur in $enums[$enum]) {
            if (-not ($cles | Where-Object { $_[0] -eq $enum -and $_[1] -eq $valeur })) {
                Write-Violation $handlers 1 "énumération $enum.$valeur sans gestionnaire dans HANDLERS"
            }
        }
    }
    foreach ($cle in $cles) {
        if ($enums.ContainsKey($cle[0]) -and $enums[$cle[0]] -notcontains $cle[1]) { Write-Violation $handlers 1 "gestionnaire $($cle[0]).$($cle[1]) hors VOCABULARY" }
    }
    # rg_vocab.py doit être la sortie du générateur (ses énumérations du contrat).
    & dotnet run --project (Join-Path $depot 'src\RacingGame.HeaderGenerator') -c Release -- --check-vocab $vocab | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Violation $vocab 1 "rg_vocab.py diffère du générateur (dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write)" }
}

if ($Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { Write-Output "fichier introuvable : $Path"; exit 1 }
    Test-Fichier (Resolve-Path -LiteralPath $Path).Path
} else {
    $entete = Join-Path $module $strict
    if (-not (Test-Path -LiteralPath $entete -PathType Leaf)) {
        Write-Violation $entete 1 "en-tête absent"
    } elseif ((Get-Content -LiteralPath $entete -Raw) -notmatch '#pragma\s+warning\s*\(\s*error\s*:\s*4061\s+4062\s*\)') {
        Write-Violation $entete 1 "#pragma warning(error: 4061 4062) absent (C4061/C4062 en erreur)"
    }
    foreach ($f in (Get-ChildItem -LiteralPath $module -Recurse -File -Include *.h, *.cpp)) { Test-Fichier $f.FullName }
    Test-Vocabulaire $DossierUnreal
}

if ($erreurs -gt 0) { Write-Output "frontière Unreal : $erreurs violation(s)"; exit 1 }
exit 0
