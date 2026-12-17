# Contrat — preuves du plan 132

Lu par les prompts 02 à 09. Une preuve exécutée affiche des `PASS` non nuls et les libellés attendus ; un filtre vide est un échec. Palier : `./tools/test.ps1 -Palier unit,architecture` (graine affichée ; 7 échecs `ImpactAudioTests` préexistants à ignorer). Mesures consignées dans `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` (section « 132 — … », `Add-Content`).

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | Planificateur : cas de référence de `contrat-decor.md` | N2 | `./tools/test.ps1 -Palier unit -Only SceneryPlannerTests` | PASS, au moins 9 tests (un par cas) | n'existe pas | non |
| 2 | Borne : décor ×10 dans la même zone, groupes inchangés | N2 | même commande, tests `Borne*` | 4 groupes avec 100 puis 1 000 nœuds par cellule ; 1 groupe `Instance` avec 80 puis 800 | n'existe pas | non |
| 3 | Description publiée : `sceneryPlan` de Sebring | N2 | `RG_ONLY="décor : plan de regroupement"` (scénario de `NativeHostScenarios.Scene.cs`) | `zoneMeters` 120, aucun nom de nœud dans deux groupes, tous les `Merge` d'au moins 2 nœuds, taille du JSON consignée | échoue | non |
| 4 | Frontière et réglage | N1 | palier unit et architecture | PASS ; `GodotSceneryBatching` (117) présent, aide présente, `doublons-formules.txt` sans ajout (`git diff --stat`) | passe | non |
| 5 | Godot applique : fusion, instances, exclusions, bornes ×10 et distance | N5 | `./tools/test.ps1 -Palier godot -Only scenery_batching` | lignes PASS : groupe fusionné (surfaces = matériaux, triangles conservés, boîte conservée à 1e-3), instances (`InstanceCount`), nœud ignoré inchangé, portée `distance + zone`, ×10 : nœuds après ≤ 2 fois ceux de ×1 et `surfaces_après` ≤ zones × matériaux ; aucun groupe masqué avant `distance` (`VisibilityRangeEnd` ≥ `distance`) | échoue | non |
| 6 | Sebring : le regroupement agit, l'occultation est active | N7 | `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30` | ligne `FUSION` avec `groupes` > 0 et `ms` ≤ 10 000 ; `OCCULTEURS nombre=` ≥ 0,9 × la référence du prompt 02 (occultation active) ; `noeuds_apres` < `noeuds_avant` | n/a | machine |
| 7 | Appels de dessin et objets en cockpit, avant (`-Set "godot_scenery_batching=0"`) et après | N7 | même commande, seule, deux fois | `dessins` après ≤ 0,85 × avant ; si le plan publié regroupe moins de 15 % des nœuds de décor : `noeuds_apres` ≤ 0,85 × `noeuds_avant` et `dessins` strictement inférieur à avant ; `objets` après ≤ avant ; `RENDER_TOTAL_PRIMITIVES_IN_FRAME` (colonne `tri`) après ≤ 1,25 × avant ; gain manqué = `Bloqué (échec : gain)` | n/a | machine |
| 8 | Image médiane | N7 | mêmes mesures | médiane après ≤ le plus grand de (avant × 1,02) et (avant + 0,2 ms) ; p99 consigné | n/a | machine |
| 9 | Équivalence d'image, caméras fixes | N6 | `./tools/godot/capture-track-render.ps1 -Tag 132-avant -Stage sebring -State sec -Set "godot_scenery_batching=0"`, puis `-Tag 132-apres`, puis `./tools/godot/compare-captures.ps1 -Reference 132-avant -Tag 132-apres` | écart moyen de luminance ≤ 1,5/255 et part des pixels à écart > 32/255 ≤ 0,5 % par vue ; même contrôle avec `-Set "godot_scenery_distance=400"` sur les deux prises (tags `132-avant-d400`, `132-apres-d400`, le seul réglage de regroupement qui change) | n/a | machine |
| 10 | Unreal : logique pure, tests Python | N1 | `./tools/test.ps1 -Palier python` (fichier `tools/unreal/test_rg_scenery.py`) | PASS, groupes `Merge` et `Instance`, membre introuvable ignoré | n'existe pas | non |
| 11 | Unreal : compilation, G6, import | N1 | `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`, `./tools/unreal/import-content.ps1 -Stage sebring` | build sans erreur, tests PASS ; ligne `RG_IMPORT decor` avec `acteurs_apres` < `acteurs_avant`. Plantage de démarrage D3D12 (préexistant) : preuve parquée, consignée | n/a | machine |
| 12 | Décor ×10 synthétique : appels de dessin bornés | N7 | `./tools/godot/measure-scenery-scale.ps1` (prompt 06 ; fenêtre, dossier utilisateur isolé, `--quit-after`) | `dessins` ×10 ≤ 1,3 × `dessins` ×1 sur 30 images chacune (`RENDER_TOTAL_DRAW_CALLS_IN_FRAME`) | n/a | machine |

Machine au repos, session console (`qwinsta` : `>console`), une seule instance Godot ou Unreal ; les lignes 6 à 9, 11 et 12 sont lancées seules. Les valeurs de seuil (1,02, 0,2 ms, 10 000 ms, 1,5/255) sont des valeurs de départ ; un seuil faux est `Bloqué (échec : …)`, jamais élargi.

## Essai final (ce qu'aucune preuve ne couvre)

- Apparitions et disparitions des zones de petits objets à distance (`GodotSceneryDistance` positive), perte des LOD par objet, aspect des ombres des objets fusionnés : un œil. Indirect : captures de la ligne 9, portée relue (5).
- Appels de dessin réels sous Unreal (`stat RHI`) et gain de l'instanciation : fenêtre Unreal indisponible. Indirect : comptes d'acteurs de la ligne 11.
- Décor ×10 sur un vrai circuit : aucun circuit d'essai ; la scène synthétique (ligne 12) et les bornes 2 et 5 en tiennent lieu.
- Durée de chargement ressentie : indirect, `ms` de la ligne 6.
