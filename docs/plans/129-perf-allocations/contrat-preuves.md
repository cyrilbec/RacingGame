# Contrat de preuves — perf-allocations

Cité par les prompts qui écrivent une preuve et par la finalisation. Échelle : `.claude/skills/auto-plan/preuves.md`. Sorties dans `artifacts/perf-allocations/`. « Base » = `campagne/perf-affichage`.

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | Résolution des liaisons identique au bit, y compris avec réutilisation entre images | N2 | `./tools/test.ps1 -Palier unit -Only AllocationsPilotageTests.Resolution` | tests PASS ; au moins 2 tests `Resolution_*` exécutés | identique (vert : la référence est l'ancien code) | non |
| 2 | Mappeur de commandes : 0 octet par image, deux profils | N2 | `./tools/test.ps1 -Palier unit -Only AllocationsPilotageTests.Mappeur` | PASS, 0 octet sur 2 000 appels | échoue (valeur dans `rouge.md`) | non |
| 3 | Hôte réel : `UpdateControls` + `Tick`, enregistreur compris, 0 octet sur 30 s virtuelles | N2 | `./tools/test.ps1 -Palier unit -Only AllocationsHoteTests` | PASS, 0 octet sur 1 800 images | échoue (valeur dans `rouge.md`) | non |
| 4 | Enregistrement inchangé (tour rejoué à l'identique, 0 octet par pas, réserve vide) | N2 | `./tools/test.ps1 -Palier unit -Only RecordingScenarios` | PASS, au moins 2 tests (`ZeroAllocationPerStep`, `EmptyReserve`) | identique | non |
| 5 | Aucun changement de physique, FFB, boucle temps réel, contrat, en-têtes, réglages ; pas de simulation inchangé | N1 | `git diff --name-only campagne/perf-affichage...HEAD` ; `git diff -U0 campagne/perf-affichage...HEAD -- src/RacingGame.Session/Replay/ReplayRecorder.cs` | aucun chemin sous `src/RacingGame.Physics`, `src/RacingGame.ForceFeedback`, `src/RacingGame.Host.Contract/`, `src/RacingGame.Host.Native/include/` ; aucun de `RealtimePhysicsLoop.cs`, `ForceFeedbackRuntime.cs`, `FastAxisMap.cs`, `RenderSettingTable.cs`, `OptionHelp.cs`, `HostRenderData.cs` ; le second diff ne contient ni `GetCommand` ni `BlockLength`/`MaxBlocks` dans ses lignes modifiées | identique (vide) | non |
| 6 | Palier unitaire et architecture verts | N1 | `./tools/test.ps1 -Palier unit,architecture` | 0 échec, aucun `Skip` laissé par ce plan (`git grep -n "Skip = \"rouge" tests`) | vert | non |
| 7 | Zéro collecte sur 59 s de roulage Godot (Sebring, cockpit, Haut) | N7 | `./tools/godot/perf-ablation.ps1 -MainThread -Trace -Seconds 62` puis `dotnet run tools/godot/nettrace_spikes.cs -- artifacts/perf-ablation/sebring-sec-Haut-fil.nettrace` | aucune ligne `GC    génération`, `0 pauses GC` sur la ligne `TRACE`, `RAFALE pics … dont 0 avec une pause GC` | au moins une collecte (relevé dans `base.md`) | machine |
| 8 | Plus aucun site d'allocation des fichiers de ce plan au fil principal (voir la règle sous le tableau) | N7 | même trace : lignes `ALLOC` | aucune ligne `ALLOC` d'un site `RacingGame…` à 2 Ko/s ou plus situé dans un fichier de ce plan (liste du prompt 09, étape 2) ; débit échantillonné du fil principal ≤ 20 Ko/s hors sites d'autres fichiers | environ 1 Mo/s, sites dans `base.md` | machine |
| 9 | Saut de caméra : herbe étalée | N7 | `./tools/godot/perf-ablation.ps1 -GrassJump` | ligne `HERBE saut` : pire `_Process` ≤ 6 ms, ≤ 90 images pour compléter | pire `_Process` de l'ordre de 60 ms (`base.md`) | machine |
| 10 | Traces de pneus inchangées | N5 | `./tools/test.ps1 -Palier godot -Only verify_skidmarks` | `PASS  Traces : 75 quads` | identique | fenêtre |
| 11 | Plans et docs cohérents | N1 | `python -I tools/check_plans.py` ; `python -I tools/check_docs.py` | 0 erreur | — | non |
| 12 | Préremplissage de l'enregistreur sans surcoût de tests | N2 | durée du palier unitaire (`DUREE` de `./tools/test.ps1 -Palier unit`) avant (base) et après le prompt 05 | durée après ≤ 1,2 fois la durée avant ; sinon, ou si un test d'hôte compose sans enregistrement du joueur, le préremplissage de 300 s ne s'applique qu'à l'enregistrement du joueur (valeur réduite ailleurs) et la durée est remesurée | — | non |

Règle des critères 7 et 8 : le critère 8 se limite aux fichiers du plan ; le critère 7 (zéro collecte sur 59 s) reste global. Si le 7 échoue à cause de sites hors des fichiers du plan, le prompt 09 rend `Bloqué (échec : sites restants <site, Ko/s>)` et les consigne dans `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` ; le coordinateur lance alors un prompt correctif.

Hors preuve de ce plan (rapportés, non jugés) : le nombre d'images > 16,7 ms (`FIL   images > 16,7 ms`) et l'image médiane, qui dépendent des autres plans de la campagne ; ils sont publiés dans `mesures.md` (prompt 09) pour la mesure globale. Unreal : aucun effet attendu ni mesuré (pas de ramasse-miettes de moteur), les corrections de l'hôte lui profitent par la DLL native.

## Essai final

- **Trous d'herbe après un saut de caméra** (replacement, reprise après une pause, plan de rejeu) : l'herbe se complète en K images (critère 9) mais l'apparition visible reste un jugement à l'œil ; indicateur contrôlé : pire `_Process` et nombre d'images.
- **Texte du tableau de bord et des HUD identique** : la chaîne mise en cache est celle de `Utf8Text32.Text()` (même appel, même résultat) ; l'aspect n'est pas comparé par capture. Indicateur : build, absence de site d'allocation (critère 8).
- **Film d'eau et reflets de carrosserie inchangés** : la texture passée aux matériaux est la même, seule son enveloppe est conservée ; l'aspect (pluie, goutte) se juge en jeu. Indicateur : critère 8.
