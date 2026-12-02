# Contrat — captures de rendu

## Commande

`./tools/capture-car-render.ps1 -Tag <tag> [-Compare <tag>] [-Vehicle <id>] [-State propre|sale|pluie|degats]`

- Défauts : `-Vehicle 2024_porsche_992_gt3_r`, `-State propre`.
- Étapes :
  1. compile le client comme `tools/verify.ps1` (lire ses lignes 1-70 : compilation, `Invoke-GodotTest`, `APPDATA` isolé) ;
  2. lance la console Godot **avec affichage** (pas `--headless`) : `--path src/RacingGame.Client --script <racine>/tools/capture_car_render.gd -- --capture <dossier> --vehicle <id> --state <état>` ;
  3. échoue (code 1) si le code de retour est non nul, ou si le journal contient `SHADER ERROR`, `ERROR:` ou `SCRIPT ERROR` (ces lignes sont affichées) ;
  4. avec `-Compare`, compose une planche avant/après (voir plus bas) ;
  5. affiche les chemins produits et le contenu de `gpu.txt`.
- Sorties : `captures/rendu-voiture/<tag>/<vue>.png` (1920×1080) et `gpu.txt`. `captures/` est ajouté à `.gitignore`.

## `tools/capture_car_render.gd` (extends SceneTree)

- Démarrage :
  - suivre `tools/verify_rain_render.gd` (sélecteur `%Vehicles`, `Verify.index_in`, `%StartButton`) ;
  - attendre 90 images ;
  - masquer tous les `CanvasLayer` et `Control` de la scène de jeu (HUD) ;
  - `--state pluie` : `SetRainForVerification(0.6)` sur la scène de jeu ;
  - états `sale` et `degats` : appel de `SetSurfaceStateForVerification(string)` sur `Vehicle`, seulement si la méthode existe (`has_method`). Le prompt 05 l'ajoute ; avant lui, l'état est ignoré avec un avertissement.
- Vues (fichiers PNG), caméra libre de `ChaseCamera` (`ToggleFreeCamera`, `DebugFreePresent(Transform3D)` : lire `src/RacingGame.Client/Gameplay/ChaseCamera.Free.cs`, lignes ~16-180). Positions dans le repère du modèle (X droite, Y haut, Z arrière), à partir de l'AABB `B` de tous les `MeshInstance3D` de la voiture, regard vers le centre de `B` :
  - `34avant` : (−0,9·L, 0,45·H, −0,95·L), L = longueur de `B` ;
  - `profil` : (−1,3·L, 0,35·H, 0) ;
  - `34arriere` : (0,9·L, 0,5·H, 0,95·L) ;
  - `roue` : à 1,6 m de la roue avant gauche, hauteur de son centre, regard vers elle ;
  - `poursuite` et `cockpit` : `ToggleView` jusqu'à `ViewIndex` 0 (poursuite) puis 2 (intérieur), caméra libre désactivée.
- Chaque capture :
  - attendre 3 images et `RenderingServer.frame_post_draw`, puis `get_image().save_png` ;
  - `gpu.txt` : temps GPU moyen (ms) sur 60 images en vue `poursuite`, mesuré comme `gpu_ms` de `verify_rain_render.gd` ;
  - `print("CAPTURE OK <dossier>")` puis `quit(0)`.

## Planche (`-Compare <avant>`)

Une seule image, `captures/rendu-voiture/<tag>-comparaison.png`, composée avec `System.Drawing` dans le `.ps1` :
- une ligne par vue, deux colonnes : `<avant>` à gauche, `<tag>` à droite ;
- chaque vignette est redimensionnée en 800×450, séparée par 4 px ;
- une légende en haut de chaque vignette (`vue — tag`, police 16 px, blanc sur bandeau noir) ;
- une vue absente d'un côté donne une vignette grise.
