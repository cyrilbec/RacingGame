# Installe whisper.cpp et un modèle multilingue dans %LOCALAPPDATA%\RacingGame\whisper (hors de Git).
# Versions figées ; empreintes SHA-256 publiées par les sources (API des releases GitHub, pointeurs LFS de Hugging Face).
# Usage : ./tools/retours/installer-whisper.ps1 [-Modele medium]
param(
    [ValidateSet('small', 'medium')]
    [string]$Modele = 'small'
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$version = 'v1.9.2'
$archive = @{
    Url = "https://github.com/ggml-org/whisper.cpp/releases/download/$version/whisper-bin-x64.zip"
    Sha256 = '49dcc16de826f20bd53d44f947a1ae49dfa81f86cad67a64d80820cb192d674a'
}
$revision = '5359861c739e955e79d9a303bcbc70fb988958b1'
$empreintes = @{
    small = '1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b'
    medium = '6c14d5adee5f86394037b4e4e8b59f1673b6cee10e3cf0b11bbdbee79c156208'
}

$racine = Join-Path $env:LOCALAPPDATA 'RacingGame\whisper'
New-Item -ItemType Directory -Force $racine | Out-Null

function Get-Verifie([string]$Url, [string]$Sha256, [string]$Destination) {
    Write-Host "Téléchargement : $Url"
    $client = New-Object Net.WebClient
    try { $client.DownloadFile($Url, $Destination) } finally { $client.Dispose() }
    $obtenue = (Get-FileHash -Algorithm SHA256 -LiteralPath $Destination).Hash.ToLowerInvariant()
    if ($obtenue -ne $Sha256) {
        Remove-Item -LiteralPath $Destination -Force
        throw "Empreinte SHA-256 inattendue pour $Url : $obtenue au lieu de $Sha256. Fichier supprimé."
    }
    $taille = (Get-Item -LiteralPath $Destination).Length
    Write-Host "Empreinte vérifiée ($taille octets) : $obtenue"
}

$bin = Join-Path $racine 'bin'
$marque = Join-Path $bin 'version.txt'
if ((Test-Path (Join-Path $bin 'whisper-cli.exe')) -and (Test-Path $marque) -and ((Get-Content $marque -TotalCount 1) -eq $version)) {
    Write-Host "whisper.cpp $version déjà installé : $bin"
}
else {
    # Dossier neuf et vide : l'archive téléchargée ne se mêle à rien avant vérification.
    $temporaire = Join-Path $racine ('installation-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory $temporaire | Out-Null
    try {
        $zip = Join-Path $temporaire 'whisper.zip'
        Get-Verifie $archive.Url $archive.Sha256 $zip
        $extrait = Join-Path $temporaire 'extrait'
        Expand-Archive -LiteralPath $zip -DestinationPath $extrait
        $cli = Get-ChildItem -LiteralPath $extrait -Recurse -Filter 'whisper-cli.exe' | Select-Object -First 1
        if (-not $cli) { throw "whisper-cli.exe absent de l'archive." }
        Set-Content -LiteralPath (Join-Path $cli.DirectoryName 'version.txt') -Value $version -Encoding ascii
        if (Test-Path $bin) { Remove-Item -LiteralPath $bin -Recurse -Force }
        Move-Item -LiteralPath $cli.DirectoryName -Destination $bin
    }
    finally {
        Remove-Item -LiteralPath $temporaire -Recurse -Force -ErrorAction SilentlyContinue
    }
}

$fichierModele = Join-Path $racine "ggml-$Modele.bin"
if ((Test-Path $fichierModele) -and ((Get-FileHash -Algorithm SHA256 -LiteralPath $fichierModele).Hash.ToLowerInvariant() -eq $empreintes[$Modele])) {
    Write-Host "Modèle $Modele déjà installé, empreinte vérifiée : $fichierModele"
}
else {
    $partiel = "$fichierModele.partiel"
    Get-Verifie "https://huggingface.co/ggerganov/whisper.cpp/resolve/$revision/ggml-$Modele.bin" $empreintes[$Modele] $partiel
    Move-Item -LiteralPath $partiel -Destination $fichierModele -Force
}

Write-Host "Installé dans $racine"
