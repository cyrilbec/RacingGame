# Contrat — preuves du plan 128

Lu par tous les prompts. Une preuve exécutée doit afficher des `PASS` non nuls et les libellés attendus ; un filtre vide est un échec. Palier : `./tools/test.ps1 -Palier unit,architecture` (graine affichée) ; nouveaux tests xUnit sous `tests/RacingGame.Host.Tests/` (jamais la suite headless gelée).

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | L'hôte décide le préréglage de chaque réglage migré, par qualité et moteur, valeurs de `contrat-reglages.md` | N2 | palier unit, test « réglages décidés par l'hôte : préréglage de chaque réglage migré par qualité et par moteur » | PASS, 0 `Auto` pour un réglage migré qui concerne le moteur ; un choix enregistré prime | échoue (`Effective` rend `Auto`) | non |
| 2 | Export `rg_host_render_setting_effective` | N1, N2 | build `RacingGame.Host.Native` (RG1003, RG1004) et test « rg_host_render_setting_effective : valeur décidée, choix prioritaire, erreurs » | poignée nulle -2, rang 999 -2, sans choix `ResolutionScale` Haut Godot 67, choix 85 rendu 85 | échoue | non |
| 3 | Table, catalogue, aides, clients couverts | N1 | palier unit et architecture : « rendu : catalogue par moteur », « rendu : réglages traités par les deux clients », « natif : en-tête à jour » | PASS ; `GodotBodyReflectionRefresh` propose 0, 1, 2, 4, 6 ; chaque nouvel `render.set.*` a son aide | catalogue : échoue | non |
| 4 | Planning : alternance miroirs et sonde, cas de `contrat-planning.md` | N2 | test « planning de rafraîchissement : alternance des rétroviseurs et de la sonde » | cinq cas de référence exacts, 120 images, aucune coïncidence après l'image 0 pour (2, 2) | échoue | non |
| 5 | Planning sans allocation, remis à zéro | N2 | test « planning de rafraîchissement : zéro allocation et remise à zéro » (collection `Allocations`) | 0 octet sur 10 000 `Publish` ; `Reset` rend `Frame` = 0 | échoue | non |
| 6 | Champs lus par les deux clients, constantes de scène | N1 | « frontière : champs consommés (Godot) » et « (Unreal) », « frontière : champs consommés : écrits par l'hôte », « contrat d'hôte : constantes de scène », « natif : constantes » | PASS, `RenderSchedule.*` écrits (≠ 0) et lus ; `SmallSceneryMeters` égale `SceneRules` | échoue | non |
| 7 | Frontière : aucune formule ni client recopié | N1 | « frontière : formules en double », « client Unreal sans règle », « aucun client ne cite l'autre » | PASS ; `doublons-formules.txt` sans ajout (`git diff --stat`) | passe | non |
| 8 | Godot applique : échelle, mode, plafond, cascades, distance | N5 | `./tools/test.ps1 -Palier godot -Only render_look` (`tests/godot/verify_render_look.gd` étendu) | lignes PASS : Haut = FSR 2 à 0,67, Bas = FSR 1 à 0,5, `Engine.MaxFps` 120 en Haut (0 en Ultra), 2 cascades et 150 m en Haut | échoue (échelle 1,0) | non |
| 9 | Unreal applique : `r.ScreenPercentage`, `t.MaxFPS`, cascades | N5 | `./tools/unreal/prepare.ps1`, `./tools/unreal/build.ps1` (G6), `./tools/unreal/test.ps1` (`RacingGame.Render.Settings`, `-nullrhi`) | build sans erreur ; test PASS : valeurs décidées lues (67, imposé 77, plafond 120, 2 cascades, 150 m) et posées dans les variables console | échoue | non |
| 10 | Gain GPU Godot, plein GPU, Sebring, cockpit, 3440x1440, Haut | N7 | `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30` seul, puis avec `-NoBuild -Set "resolution_scale=100"` (équivalent de l'avant ; les sections 01 et 02 de `mesures.md` sont indicatives) | GPU médian après au plus 0,90 fois l'équivalent de l'avant ; médiane et p99 de l'image consignées | n/a | machine |
| 11 | Gain Unreal, mêmes conditions | N7 | `./tools/unreal/perf-unreal.ps1 -Tag 128-apres-haut -Set "unreal_dynamic_resolution=0"`, puis `-Tag 128-equiv-avant -Set "unreal_dynamic_resolution=0|resolution_scale=100|frame_rate_limit=0"` ; « avant » = cet équivalent, les sections 01 et 02 de `mesures.md` sont indicatives | `ecran_pct` entre 66 et 68 ; `gpu_ms` au plus 0,90 fois l'équivalent de l'avant ; `image_ms` au plus le plus grand de (équivalent de l'avant fois 1,02) et 8,4 | n/a | machine |

Machine au repos, session console (`qwinsta` : `>console`), aucune autre instance Godot ou Unreal ; les lignes 10 et 11 sont lancées seules.

## Essai final (ce qu'aucune preuve ne couvre)

- Netteté et scintillement de FSR 2 à 67 % (Godot) et de TSR à 67 % (Unreal), en roulant : un œil. Indirect contrôlé : échelle et mode relus (lignes 8 et 9).
- Fluidité du plafond de 120 i/s, actif en Haut, sous synchronisation variable (écran réel) : ressenti et matériel. Indirect : `Engine.MaxFps` et `t.MaxFPS` relus (8, 9).
- Lisibilité des rétroviseurs à 75 % et aspect des ombres à 150 m avec 2 cascades (raccord visible ou non) : un œil. Indirect : valeurs relues.
- Libellés et aides des nouvelles options dans le launcher : lecture humaine. Indirect : présence de chaque aide (3).
