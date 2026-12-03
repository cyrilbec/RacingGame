# Contrat — captures de piste

Lu par les prompts 01 et 13. Modèle : `tools/capture-car-render.ps1` et `tools/capture_car_render.gd` (plan 36), à copier sans les modifier.

## Commande

`./tools/capture-track-render.ps1 -Tag <tag> [-Compare <tag>] [-Stage imola_2024|sebring|tous] [-State sec|mouille|tous] [-Quality Bas|Moyen|Haut|Ultra] [-Debug <mode>]`

- Défauts : `-Stage tous`, `-State tous`, `-Quality Haut`, sans `-Debug`. Sebring est capturé seulement si `src/RacingGame.Client/stages/sebring/stage.json` existe ; sinon un avertissement s'affiche et la capture continue.
- Étapes : compilation et lancement Godot **avec affichage**, comme `capture-car-render.ps1`, avec le script `tools/capture_track_render.gd -- --capture <dossier> --stage <id> --state <état> --quality <q> [--debug <mode>]`, une fois par circuit et par état. Échec (code 1) dans trois cas : code de retour non nul, `SHADER ERROR`, `ERROR:` ou `SCRIPT ERROR` dans le journal.
- Sorties : `captures/rendu-piste/<tag>/<stage>-<état>-<vue>.png` (1920×1080) et `captures/rendu-piste/<tag>/gpu.txt` (une ligne `<stage> <état> <qualité> gpu_ms=<x>`).
- `--quality` est ignoré, avec un avertissement, tant que `RenderQualitySettings` n'existe pas (prompt 02). `--debug` est transmis au jeu par `RacingGameRoot.SetRenderDebugForVerification(string)` si la méthode existe (prompt 06).

## Vues

Fichier `tools/capture_track_views.json` : `{ "<stage>": [ { "name", "station", "offset", "height", "lookAhead", "pitchDeg" } ] }`.
- `station` : abscisse (m), fraction de `RoadLengthMeters` si elle est < 1 ;
- `offset` : décalage (m), positif à gauche ;
- `height` : hauteur (m) au-dessus du centre de la route ;
- `lookAhead` : distance du point visé (m) ;
- `pitchDeg` : inclinaison ajoutée (négative vers le bas).

Vues par défaut pour chaque circuit, à ajuster par le prompt 01 d'après les captures, avec les mêmes noms :

| name | station | offset | height | lookAhead | pitchDeg | Ce qu'elle juge |
|---|---|---|---|---|---|---|
| depart | StartStation | 0 | 1,1 | 40 | 0 | vue pilote, mesure GPU |
| rasant | 0,2 | 2 | 0,35 | 12 | 0 | grain, crénelage spéculaire |
| vibreur | (choisi) | (choisi) | 0,6 | 8 | 0 | vibreur au premier plan |
| aerien | 0,6 | 0 | 25 | 60 | -35 | répétition, variations larges |
| ligne | 0,8 | 0 | 1,1 | 150 | 0 | lointain, brume, scintillement |
| ciel | 0,3 | 0 | 1,5 | 50 | 20 | ciel, nuages |
| vitesse (prompt 13) | StartStation | 0 | 1,1 | 40 | 0 | flou de mouvement : caméra avancée de `speed` (55 m/s) × Δt à chaque image, capture à la 30ᵉ image (`frames`), dernière du fichier |

Sebring : ajouter `pont` (sous un pont, abscisse choisie sur les captures ; à défaut, laisser l'utilisateur la donner à la planche 01).

## Placement

- Ajouter `RacingGameRoot.RoadViewForVerification(float station, float offset, float height, float lookAhead, float pitchDeg) → Transform3D`.
- Position : `RoadFrameAt(s).Center + gauche·offset + haut·height`, où `gauche = haut × Forward` (repère moteur Y haut ; à vérifier sur une capture : le décalage positif doit aller à gauche du sens de la route).
- Cible : `RoadFrameAt(s + lookAhead).Center + haut·height`, puis rotation de `pitchDeg`.
- Caméra libre de `ChaseCamera` (`DebugFreePresent`), comme `capture_car_render.gd`. HUD masqué ; voiture du joueur laissée à la grille.

## Déroulement et état

- Avant chaque vue : attendre 3 images, puis `frame_post_draw`, puis `save_png`. GPU : moyenne sur 60 images en vue `depart`, comme `capture_car_render.gd`.
- `mouille` : forcer l'eau comme `WetTrackVerifier` (`src/RacingGame.Client/Track/WetTrackVerifier.cs`) et la pluie comme `SetRainForVerification(0.6)`, puis attendre que la révision d'eau ait été envoyée (≥ 0,5 s).
- `sec` : état de gomme chargé (`rubber.bin`), sans pluie.
- Pour la scène, la sélection du circuit et l'appel de la session, s'inspirer de `tools/verify_imola_stage.gd` (option `--imola`) et de `tools/verify_wet_track.gd`.

## Planche (`-Compare <avant>`)

- Fichier `captures/rendu-piste/<tag>-comparaison.png`, mise en page de `capture-car-render.ps1` : une ligne par `<stage>-<état>-<vue>`, `<avant>` à gauche et `<tag>` à droite, vignettes de 800×450, légende `nom — tag`, gris si absente.
- Une seconde ligne de texte en tête de planche reprend `gpu_ms` des deux `gpu.txt`.
- Un prompt peut ajouter une vue (par exemple `vitesse`, prompt 13), mais n'en renomme aucune.
