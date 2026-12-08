# Ressources Poly Haven (CC0) du plan 86 : textures et modèles du contrat docs/plans/archives/86-rendu-contenu/contrat-polyhaven.md.
# Défaut : télécharge dans le magasin (<dépôt>-ressources/polyhaven/<id>/) ce qui manque d'après tools/unreal/polyhaven.json et vérifie chaque sha256 (code 1 si écart).
# -Check : signale ce qui manque ou diffère sans rien télécharger (code 1 sinon 0).
# -Select : choisit les ressources par l'API publique (une fois, puis figées), les télécharge et réécrit polyhaven.json et polyhaven-credits.md.
# Requêtes HTTP : agent générique, aucun identifiant ni en-tête personnel.
param([switch]$Select, [switch]$Check)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$depot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
Import-Module (Join-Path $depot 'tools\content\AssetStore.psm1') -Force
$magasin = Join-Path (Get-AssetContext $depot).Store 'polyhaven'
$manifeste = Join-Path $PSScriptRoot 'polyhaven.json'
$credits = Join-Path $PSScriptRoot 'polyhaven-credits.md'
$api = 'https://api.polyhaven.com'
$utf8 = New-Object Text.UTF8Encoding($false)

# Rôle, type d'API, catégorie, étiquettes (une au moins), nombre : tableau du contrat.
$roles = @(
    @{ Role = 'asphalt';    Type = 'texture'; Cat = 'asphalt'; Tags = @('road', 'asphalt'); N = 1 }
    @{ Role = 'kerb_paint'; Type = 'texture'; Cat = 'asphalt'; Tags = @('painted', 'road'); N = 1 }
    @{ Role = 'grass_ground'; Type = 'texture'; Cat = 'terrain'; Tags = @('grass', 'ground'); N = 1 }
    @{ Role = 'dirt';       Type = 'texture'; Cat = 'terrain'; Tags = @('dirt', 'soil'); N = 1 }
    @{ Role = 'gravel';     Type = 'texture'; Cat = 'terrain'; Tags = @('gravel', 'pebbles'); N = 1 }
    @{ Role = 'rocks';      Type = 'model';   Cat = 'nature';  Tags = @('rock', 'stone'); N = 3 }
)
$cartes = @{ Diffuse = 'Diffuse'; Normal = 'nor_dx'; Rough = 'Rough'; Displacement = 'Displacement' }

function Get-Json([string]$url) { Invoke-RestMethod -Uri $url -UseBasicParsing }

function Get-Sha256([string]$chemin) { (Get-FileHash -LiteralPath $chemin -Algorithm SHA256).Hash.ToLowerInvariant() }

function Save-Url([string]$url, [string]$chemin) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $chemin) | Out-Null
    $temp = $chemin + '.part'
    Invoke-WebRequest -Uri $url -OutFile $temp -UseBasicParsing
    Move-Item -LiteralPath $temp -Destination $chemin -Force
}

# Fichiers d'une ressource d'après /files/<id> : { clé relative = { url, md5 } }.
function Get-AssetFiles($entree, $files) {
    $liste = [ordered]@{}
    if ($entree.Type -eq 'texture') {
        foreach ($nom in $cartes.Values) {
            $f = $files.$nom.'2k'.png
            if (-not $f) { throw "$($entree.Id) : carte $nom 2k png absente" }
            $liste["$nom.png"] = @{ url = $f.url; md5 = $f.md5 }
        }
    } else {
        $g = $files.gltf.'1k'.gltf
        if (-not $g) { throw "$($entree.Id) : gltf 1k absent" }
        $liste[[IO.Path]::GetFileName($g.url)] = @{ url = $g.url; md5 = $g.md5 }
        foreach ($p in $g.include.PSObject.Properties) { $liste[$p.Name] = @{ url = $p.Value.url; md5 = $p.Value.md5 } }
    }
    return $liste
}

if ($Select) {
    $assets = @(); $lignes = @(); $pris = @()
    foreach ($role in $roles) {
        $t = if ($role.Type -eq 'texture') { 'textures' } else { 'models' }
        $reponse = Get-Json "$api/assets?t=$t&c=$($role.Cat)"
        $candidats = @($reponse.PSObject.Properties | Where-Object {  # une ressource sert un seul rôle
                $tags = @($_.Value.tags) | ForEach-Object { $_.ToLowerInvariant() }
                ($pris -notcontains $_.Name) -and (@($role.Tags | Where-Object { $tags -contains $_ }).Count -gt 0)
            } | Sort-Object { - [double]$_.Value.download_count } | Select-Object -First $role.N)
        if ($candidats.Count -lt $role.N) { throw "rôle $($role.Role) : $($candidats.Count) candidat(s) pour $($role.N)" }
        foreach ($c in $candidats) {
            $pris += $c.Name
            $entree = @{ Type = $role.Type; Id = $c.Name }
            $fichiers = Get-AssetFiles $entree (Get-Json "$api/files/$($c.Name)")
            $dossier = Join-Path $magasin $c.Name
            $carte = [ordered]@{}
            foreach ($cle in $fichiers.Keys) {
                $chemin = Join-Path $dossier $cle
                if (-not (Test-Path -LiteralPath $chemin)) { Write-Output "télécharge $($c.Name)/$cle"; Save-Url $fichiers[$cle].url $chemin }
                $carte[$cle] = [ordered]@{ url = $fichiers[$cle].url; sha256 = Get-Sha256 $chemin }
            }
            $assets += [ordered]@{ role = $role.Role; id = $c.Name; type = $role.Type; resolution = $(if ($role.Type -eq 'texture') { '2k' } else { '1k' }); files = $carte }
            $info = Get-Json "$api/info/$($c.Name)"
            $auteurs = @($info.authors.PSObject.Properties.Name) -join ', '
            $lignes += "| $($role.Role) | $($c.Name) | $auteurs | CC0 | https://polyhaven.com/a/$($c.Name) |"
        }
    }
    $json = [ordered]@{ version = 1; assets = $assets } | ConvertTo-Json -Depth 8
    [IO.File]::WriteAllText($manifeste, $json + "`n", $utf8)
    $md = @('# Crédits Poly Haven', '', 'Ressources de [Poly Haven](https://polyhaven.com), licence CC0 (domaine public). Générées par `fetch-polyhaven.ps1 -Select` ; ne pas éditer.', '',
        '| Rôle | Identifiant | Auteur | Licence | Page |', '|---|---|---|---|---|') + $lignes
    [IO.File]::WriteAllText($credits, ($md -join "`n") + "`n", $utf8)
    Write-Output "Sélection écrite : $($assets.Count) ressources."
    exit 0
}

if (-not (Test-Path -LiteralPath $manifeste)) { Write-Output "Manifeste absent : $manifeste (lancer -Select)."; exit 1 }
$doc = Get-Content -LiteralPath $manifeste -Raw -Encoding UTF8 | ConvertFrom-Json
$ecarts = 0
foreach ($a in $doc.assets) {
    foreach ($p in $a.files.PSObject.Properties) {
        $chemin = Join-Path (Join-Path $magasin $a.id) $p.Name
        $etat = if (-not (Test-Path -LiteralPath $chemin)) { 'absent' } elseif ((Get-Sha256 $chemin) -ne $p.Value.sha256) { 'différent' } else { 'ok' }
        if ($etat -eq 'ok') { continue }
        if ($Check) { Write-Output "Poly Haven $($a.id)/$($p.Name) : $etat"; $ecarts++; continue }
        if ($etat -eq 'différent') { Remove-Item -LiteralPath $chemin -Force }
        Write-Output "télécharge $($a.id)/$($p.Name)"
        Save-Url $p.Value.url $chemin
        if ((Get-Sha256 $chemin) -ne $p.Value.sha256) { Write-Output "Poly Haven $($a.id)/$($p.Name) : empreinte différente après téléchargement"; $ecarts++ }
    }
}
if ($ecarts) { exit 1 }
Write-Output "Poly Haven : $($doc.assets.Count) ressources, empreintes vérifiées."
exit 0
