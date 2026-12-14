# Contrat — mesure, vues rasantes et seuils

Lu par les prompts 01, 02, 06, 08.

## Vues rasantes

- Fichier `tools/unreal/capture_relief_views.json`, même format que `tools/godot/capture_track_views.json` (par spéciale : `name`, `station`, `offset`, `height`, `lookAhead`, `pitchDeg`, `gpu`).
- Spéciales : sebring, daytona, long_beach, road_atlanta. Par spéciale quatre vues, `gpu: true` : `relief-vibreur`, `relief-gravier` (ou `relief-terre` si pas de gravier), `relief-herbe`, `relief-mur`. Hauteur 0,3 à 0,6 m, `lookAhead` 4 à 8 m, `pitchDeg` −8 à −15 ; la surface visée occupe au moins le tiers inférieur de l'image.
- `capture-track-render.ps1 -Views relief` charge ce fichier (en plus de `track` et `car`).

## Outil de comparaison

`tools/unreal/compare-captures.ps1 -Avant <dossier> -Apres <dossier> [-Sortie <dossier>] [-PlafondMs 1.0]` :
- pour chaque PNG présent dans les deux dossiers, une planche côte à côte (avant à gauche) et l'écart moyen absolu de luminance (0–255) ;
- `gpu.txt` : écart `gpu_ms` par vue et moyenne des écarts ;
- `resume.txt` : une ligne par vue `<vue> ecart_luma=<x> gpu_avant=<a> gpu_apres=<b>`, puis `moyenne_ecart_gpu_ms=<x>` ;
- code de retour 1 si la moyenne des écarts GPU dépasse `-PlafondMs`.

## Captures

- Qualité `Haut`, état `sec`, résolution par défaut. Préalable dans le worktree : `./tools/unreal/prepare.ps1`.
- Tags : `p122-<étape>-<spéciale>-<vues>` (le dossier d'un tag est recréé à chaque run). Référence : étape `ref` (prompt 01, avant tout changement).
- Forçage : `-Extra "-rgrelief=<0|1> -rgkerbs=<0|1>"` (dès le prompt 04).

## Seuils

- Surcoût : moyenne des écarts GPU relief actif contre coupé, Sebring, vues `track` et `relief` : ≤ 1,0 ms.
- Neutralité : relief coupé contre référence `ref` : |moyenne des écarts| ≤ 0,1 ms et `ecart_luma` ≤ 1 sur chaque vue.
- Effet visible : `ecart_luma` ≥ 2 sur chaque vue `relief-*` concernée, relief actif contre coupé.
- Journal : aucune ligne `LogMaterial Error`, `LogShaderCompilers Error` ni cvar absente (contrôle déjà fait par la capture).
