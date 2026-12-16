# Contrat — preuves du plan 130

Lu par tous les prompts qui écrivent une preuve et par la finalisation. Échelle : `.claude/skills/auto-plan/preuves.md`. Une preuve exécutée affiche des `PASS` non nuls et les libellés attendus ; un filtre vide est un échec. Palier : `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants, à ignorer). Tests Godot : `./tools/test.ps1 -Palier godot -Only verify_mirror_schedule` (headless, une seule instance Godot). Jamais `verify.ps1`, `verify-quick.ps1` ni la suite headless complète.

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | Base fusionnée, symboles du 128 présents, build et palier verts | N1 | prompt 01 (greps, `dotnet build RacingGame.sln -c Debug`, palier unit,architecture) | tous les symboles ; 0 échec hors `ImpactAudioTests` | n/a | non |
| 2 | Coût avant et verdict de la sonde | N7 | `./tools/godot/perf-ablation.ps1 -Probe` puis `-NoBuild -Only "rétroviseurs coupés\|sonde masquée"` | 6 lignes `SONDE`, 1 ligne `VERDICT sonde`, coûts « avant » des deux postes dans `avant.md` | n/a | machine |
| 3 | Rétroviseurs : un redessin par image due, cadences 1, 2, 3 | N5 | `./tools/test.ps1 -Palier godot -Only verify_mirror_schedule` (cas `1 1`, `2 6`, `3 2`) | `PASS`, `redraws` = ceil(frames / c) plus ou moins 1 | échoue (rapport 1,0 à la cadence 2) | non |
| 4 | Rétroviseurs : `GodotMirrorRefresh` = 1 inchangé, test existant intact | N5 | `-Only verify_center_mirror` | `PASS` (modes `mirror` et `--mirror-overrides`) | passe | non |
| 5 | Sonde : relances = planning (p = 0, 1, 2, 6) | N5 | `-Only verify_mirror_schedule` (cas `2 0`, `1 1`, `3 2`, `2 6`) | `refreshes` : 1 ; N ; N/2 ; N/6 (tolérances du contrat) | passe en partie (non rouge : planning du 128) | non |
| 6 | Contenu : calque 13 posé sur les petits maillages de Sebring, masque des caméras de rétroviseur | N5 | `-Only verify_mirror_schedule` (cas `2 6 1` et `1 1 0`) | au moins 1 maillage porteur du calque, tous de 10 m ou moins (tolérance 5 %) ; `cull_mask` sans le bit 13 si contenu 1, avec si 0 | échoue (aucun calque) | non |
| 7 | Ombres des rétroviseurs Godot : verdict de faisabilité | N5, N7 | découverte `ClassDB` (prompt 05) ; si candidat, A/B `mirror_shadows` | verdict consigné ; ligne `RenderRules` retirée si et seulement si gain moyen >= 0,2 ms | n/a | machine (si candidat) |
| 8 | Unreal : compilation et fonctions pures | N5 | `./tools/unreal/prepare.ps1`, `./tools/unreal/build.ps1` (G6), `./tools/unreal/test.ps1` | build sans erreur ; `RacingGame.Render.MirrorPlan` réussi (6 cas `ShouldCapture`, 4 cas `IsSmallDecor`) | n/a (helper nouveau) | non |
| 9 | Zéro allocation de `VehicleMirrors` au fil principal | N7 | série d'allocations de `contrat-mesures.md` | aucune ligne `ALLOC` du site `VehicleMirrors` à 2 Ko/s ou plus (88 + 43 Ko/s avant) | échoue (88 + 43 Ko/s) | machine |
| 10 | Coût des postes après (Haut) | N7 | `perf-ablation.ps1 -NoBuild -Only "rétroviseurs coupés\|sonde masquée"` | gain de « rétroviseurs coupés » <= 1,0 ms ; gain de « sonde masquée » <= 0,5 ms | avant : `avant.md` | machine |
| 11 | Gain d'ensemble, séries A et B de la même session | N7 | `contrat-mesures.md`, séries A et B | image moyenne A <= B - 1,5 ms ; p99 A <= 1,05 x p99 B ; `FIL images > 16,7 ms` de A <= celui de B | n/a | machine |
| 12 | Frontière : aucune formule ni constante recopiée, aucun client cité | N1 | palier architecture : « frontière : formules en double », « client Unreal sans règle », « frontière : aucun client ne cite l'autre », « rendu : réglages traités par les deux clients » | `PASS` ; `tests/RacingGame.Architecture.Tests/Data/doublons-formules.txt` sans ajout | passe | non |
| 13 | Périmètre : rien de réservé au 128, ni physique, ni FFB | N1 | `git diff --name-only campagne/perf-affichage...HEAD` | aucun chemin sous `src/RacingGame.Physics`, `src/RacingGame.ForceFeedback`, `src/RacingGame.Host.Contract/`, `src/RacingGame.Host.Native/include/` ; ni `RenderSettingTable.cs`, `OptionHelp.cs`, `HostRenderData.cs` ; `OptionCatalog.RenderRules.cs` seulement pour la ligne du 7 | vide | non |
| 14 | Plans et docs cohérents | N1 | `python -I tools/check_plans.py` ; `python -I tools/check_docs.py` | 0 erreur | n/a | non |

Rouge avant vert : les cas 3 et 6 sont écrits et vus en échec avant le code (prompts 03 et 05) ; le cas 5 ne l'est pas (le planning du 128 rend déjà le bon nombre de relances), il protège la suite. Le rouge du prompt 08 pour Unreal est sans objet : les fonctions pures n'existent pas avant le prompt, leurs tables sont écrites d'avance dans `contrat-conception.md`.

## Essai final (ce qu'aucune preuve ne couvre)

- **Mesure Unreal** (Unreal plante au démarrage de cette machine, D3D12, préexistant) : si Unreal démarre chez l'utilisateur, `./tools/unreal/prepare.ps1` puis `./tools/unreal/perf-unreal.ps1 -Tag 130-apres` et `-Tag 130-avant -Set "mirror_cadence=1|mirror_content=0|mirror_shadows=1"` : `image_ms` après inférieur à avant. Indirect contrôlé : compilation et fonctions pures (8).
- **Fluidité visible du rétroviseur** : chaque miroir se rafraîchit toutes les six images (20 Hz à 120 i/s, cadence 2 de Haut) ; saccade ou retard du reflet en virage rapide : un œil. Indirect : redessins comptés (3).
- **Masque du contenu** (bâtiments, panneaux de moins de 10 m absents du rétroviseur à Haut) et **ombres coupées** dans les rétroviseurs : un œil. Indirect : calque et masque relus (6), verdict (7). Constat préexistant à signaler : les adversaires partagent le calque 11 avec l'herbe, donc absents du rétroviseur Godot.
- **Reflet de la carrosserie étalé** (pas de bavure en virage, pas de scintillement à la relance) : un œil. Indirect : relances comptées (5), coût mesuré (10).
