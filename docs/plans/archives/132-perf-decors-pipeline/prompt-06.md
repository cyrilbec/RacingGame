# Prompt 06 — Godot : occulteurs, vérification headless et outils de capture

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-decor.md](contrat-decor.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : exclure les maillages fusionnés des occulteurs, prouver l'application par un script `--headless`, et outiller l'équivalence d'image (`--set` pour les captures, comparaison de pixels).
- Fichiers de départ :
  - `src/clients/RacingGame.Client.Godot/Track/StageOccluders.cs` (`Candidates` : sauter les nœuds portant la méta `rg_merged`).
  - Nouveau `tests/godot/verify_scenery_batching.gd` (modèle : `tests/godot/verify_trackside_geometry.gd`, `Verify.start` si nécessaire ; scène synthétique sans GLB, plan écrit à la main en `StageSceneryInfo`) : groupe `Merge` de petits maillages à 3 matériaux (surfaces fusionnées = 3, total de triangles et boîte englobante conservés à 1e-3, nœuds d'origine libérés) ; groupe `Instance` (`InstanceCount` exact, transformations égales) ; nœud à `MaterialOverride` ignoré et inchangé ; nœud du plan absent de la scène : ignoré sans erreur ; `distance` = 200 : `VisibilityRangeEnd` = 200 + `ZoneMeters` ; `distance` = 0 : 0 ; borne : même scène avec 10 fois plus de nœuds dans les mêmes zones, nombre de nœuds après ≤ 2 fois celui de la scène simple et `surfaces_après` (surfaces des maillages fusionnés) ≤ zones × matériaux ; avec `distance` > 0, chaque groupe a `VisibilityRangeBegin` 0 et `VisibilityRangeEnd` ≥ `distance`.
  - Nouveaux `tools/godot/measure_scenery_scale.gd` et `tools/godot/measure-scenery-scale.ps1` (modèle : `perf-ablation.ps1`, fenêtre, `--quit-after` borné) : scène synthétique ×1 puis ×10 (mêmes zones, mêmes matériaux), regroupement appliqué, 30 images chacune ; ligne `ECHELLE x1 dessins=… tri=…` et `ECHELLE x10 dessins=… tri=…` (moyennes de `RENDER_TOTAL_DRAW_CALLS_IN_FRAME` et `RENDER_TOTAL_PRIMITIVES_IN_FRAME`). Lancé au prompt 08.
  - `tools/godot/capture_track_render.gd` et `tools/godot/capture-track-render.ps1` : option `--set nom=valeur|…` (copie du bloc `--set` de `tools/godot/perf_ablation.gd`, seulement ce bloc) et paramètre `-Set` du script PowerShell.
  - Nouveau `tools/godot/compare-captures.ps1` (`-Reference <tag> -Tag <tag>`, dossiers `captures/rendu-piste/<tag>`) : pour chaque image de même nom, écart moyen de luminance (sur 255) et part des pixels à écart > 32/255 (`System.Drawing`, `LockBits`) ; une ligne par vue ; code de retour 1 si un seuil est dépassé (`-MaxMean` 1.5, `-MaxShare` 0.005). Entrée dans `tools/README.md`.
- Contrôles (sans fenêtre : `measure-scenery-scale.ps1` n'est pas lancé ici) : `./tools/test.ps1 -Palier godot -Only scenery_batching` (preuve 5 ; `--headless`, dossier utilisateur isolé comme `tools/test.ps1`), `./tools/test.ps1 -Palier unit,architecture`.
- Critère de sortie : preuve 5 au vert (lignes PASS non nulles), outils présents. Un seuil ou un cas faux = `Bloqué (échec : …)`.
