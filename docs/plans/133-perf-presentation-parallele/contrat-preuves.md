# Contrat de preuves — perf-presentation-parallele

Cité par les prompts qui écrivent une preuve et par la finalisation. Échelle : `.claude/skills/auto-plan/preuves.md`. Sorties dans `artifacts/perf-presentation/`. « Base » = `campagne/perf-affichage` (et le commit de synchro du prompt 01). Les critères 3 à 10 ne valent que si `Conclusion : go`.

| # | Critère | Niveau | Commande | Attendu | Sur la base | Exclusif |
|---|---|---|---|---|---|---|
| 1 | Campagne intégrée, build vert, symboles des plans 128 et 129 présents | N1 | `git merge-base --is-ancestor campagne/perf-affichage HEAD` ; `dotnet build RacingGame.sln -c Debug` ; grep de la liste du prompt 01 | code 0, 0 erreur, aucun symbole absent | — | non |
| 2 | Gain estimé et décision | N7 | banc `./tools/test.ps1 -Palier bench -Only "hôte : coût par module"` puis `./tools/godot/perf-ablation.ps1 -MainThread -Trace -Seconds 40` et `python tools/godot/speedscope_top.py` | `mesure.md` : tableau par module (B, T, classement), `G_banc`, `G_trace`, `G`, ligne `Conclusion : go` si `G ≥ 1 000 µs`, sinon `abandon` ; ligne `Modules Worker` | — | machine |
| 3 | Tests écrits, rouges pour la bonne raison | N2 | `./tools/test.ps1 -Palier unit -Only PresentationParallele` | `Blocs_worker_en_retard_d_une_image`, `Travaille_hors_du_fil_principal`, `Registre_des_modules_worker` échouent (messages dans `rouge.md`) ; les trois autres passent | échoue | non |
| 4 | Réglage décidé par l'hôte, deux clients couverts, en-têtes cohérents | N1 | `./tools/test.ps1 -Palier unit,architecture` (« rendu : réglages traités par les deux clients », « couverture du contrat ») ; `./tools/unreal/build.ps1` | 0 échec nouveau ; compilation Unreal et G6 verts (ou échec sans lien avec les fichiers du plan, signalé) | — | non |
| 5 | Pipeline : blocs Worker en retard d'une image, reste identique au bit, 0 octet, hors du fil principal, registre exact | N2 | `./tools/test.ps1 -Palier unit -Only PresentationParallele` | 6 tests PASS, aucun `Skip = "rouge` restant (`git grep -n "Skip = \"rouge" tests`) | échoue | non |
| 6 | Périmètre : aucun fichier interdit | N1 | `git diff --name-only <synchro>..HEAD` ; `git diff -U0 <synchro>..HEAD -- src/RacingGame.Host.Native/include/` | aucun chemin sous `src/clients/`, `src/RacingGame.Physics/`, `src/RacingGame.ForceFeedback/`, `src/RacingGame.Controls.DirectInput/`, ni `RealtimePhysicsLoop.cs`, `ForceFeedbackRuntime.cs`, `FastAxisMap.cs` ; en-têtes : seule la ligne `RG_HOST_RENDER_SETTING_PRESENTATION_THREADING` (rang 121) | vide | non |
| 7 | Paliers unitaire et architecture | N1 | `./tools/test.ps1 -Palier unit,architecture` | 0 échec hors les 7 `ImpactAudioTests` préexistants | vert | non |
| 8 | Gain en jeu (A/B, même session, ordre A B A B) | N7 | `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 40 -Set presentation_threading=0` puis `=1` (deux passages chacun, médiane des deux) | médiane `FIL process` avec 1 ≤ avec 0 − max(0,5 ms ; 0,5 × G) ; p99 de `FIL image` avec 1 ≤ avec 0 + 0,3 ms ; `FIL pas physiques par image` identique à 2 % près. Sinon : préréglage ramené à 0 partout (livré désactivé, conclusion « sans gain ») | `=0` | machine |
| 9 | Cadence temps réel | N7 | `./tools/test.ps1 -Palier bench -Only "Fréquences temps réel par défaut|temps réel : pire cas du retard"` | aucun `AVERT` de cadence, confirmé au repos (un second passage si un `AVERT` apparaît) | — | machine |
| 10 | Plans et docs cohérents | N1 | `python -I tools/check_plans.py` ; `python -I tools/check_docs.py` | 0 erreur | — | non |

## Essai final

- **Ressenti au volant** : les blocs Worker (tableau de bord, HUD, météo, selon `mesure.md`) s'affichent avec une image de retard (≈ 8 ms à 120 i/s) ; aucune preuve ne juge un décalage visible. Indicateur contrôlé : critère 5 (identité au bit une image plus tard) et liste des blocs.
- **Unreal** : non essayé (plantage D3D12 au démarrage sur cette machine) ; la présentation en pipeline passe par la même DLL native, seule la compilation est prouvée (critère 4). Le gain Unreal reste à mesurer quand le démarrage fonctionne.
- **Charge réelle** : la machine est souvent chargée par d'autres sessions ; critères 8 et 9 comparés dans la même session, mais un gain faible reste à confirmer en jeu.
