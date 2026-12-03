# Localise la racine du moteur Unreal Engine 5 (version minimale 5.5).
# Sortie : dossier racine sur une ligne. Absent : code 1.
$ErrorActionPreference = 'Stop'

$message = 'Installer Unreal Engine 5 (Epic Games Launcher) ou définir RACINGGAME_UNREAL.'

function Test-Moteur($racine) {
    return (Test-Path -LiteralPath (Join-Path $racine 'Engine\Binaries\Win64\UnrealEditor-Cmd.exe')) -and
           (Test-Path -LiteralPath (Join-Path $racine 'Engine\Build\BatchFiles\Build.bat'))
}

function Get-Version($racine) {
    $fichier = Join-Path $racine 'Engine\Build\Build.version'
    if (-not (Test-Path -LiteralPath $fichier)) { return [version]'0.0' }
    $json = Get-Content -LiteralPath $fichier -Raw | ConvertFrom-Json
    return [version]::new([int]$json.MajorVersion, [int]$json.MinorVersion)
}

$candidats = @()
if (-not [string]::IsNullOrWhiteSpace($env:RACINGGAME_UNREAL)) {
    $candidats += $env:RACINGGAME_UNREAL
} else {
    foreach ($base in @((Join-Path $env:ProgramFiles 'Epic Games'), (Join-Path $env:USERPROFILE 'Epic Games'))) {
        if (Test-Path -LiteralPath $base) {
            $candidats += Get-ChildItem -LiteralPath $base -Directory -Filter 'UE_5.*' |
                Sort-Object { [version]($_.Name -replace '^UE_', '') } -Descending |
                ForEach-Object { $_.FullName }
        }
    }
}

foreach ($racine in $candidats) {
    if ((Test-Moteur $racine) -and ((Get-Version $racine) -ge [version]'5.5')) {
        Write-Output $racine
        exit 0
    }
}
[Console]::Error.WriteLine($message)
exit 1