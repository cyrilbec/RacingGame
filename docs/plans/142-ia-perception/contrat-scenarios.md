# Contrat — scénarios de la perception et de l'évitement

Lu par les prompts 01, 02, 04, 05, 06, 07 et 08. Le prompt 01 écrit les scénarios de course et fixe les seuils du § 3 ; le prompt 02 écrit les tests unitaires (valeurs de `contrat-vue.md`, § 5, et de `contrat-planificateur.md`, § 5) ; le prompt 07 écrit C3 ; le prompt 08 écrit B1 à B3. **Les seuils sont intouchables une fois fixés** : un seuil inatteignable donne `Bloqué (échec : …)`, avec les chiffres mesurés.

## 1. Conditions et mesures communes

- **Course.**
  - Sebring, `porsche_992_gt3_cup`, sec, 1 000 Hz, `AiRoster` au niveau 80 et à la graine `seed` (1 par défaut), lignes du contenu par `AiLineSource`.
  - Les IA et le « joueur » sont placés par `GridSpawns.Behind` ; le joueur est en pole, sur la ligne de départ (`stage.GetSpawn`), et les 16 IA derrière, en 8 rangées.
  - Directeur de course (`RaceLaps` = tours demandés), feux et retenue des IA comme dans le jeu (`LocalRaceComposer.Attach`).
  - Le joueur est une voiture pilotée par un `AiDriver` de la ligne de Sebring, avec style (emplacement 16, niveau 80), **sans** `Tactics`. Il reste au frein jusqu'à l'extinction des feux (phase de course du directeur, lue par `PhysicsSession.CurrentRace`). Il joue un humain : les IA doivent l'éviter sans qu'il les évite.
- **Épisode de contact.** On lit `PhysicsSession.CarContactCount` après chaque lot. Un nouvel épisode commence quand le compteur augmente plus de 0,5 s de temps simulé après la dernière augmentation. `ContactEpisodes` est le nombre d'épisodes de la course ; la date de chacun est gardée.
- **Perte de contrôle.** Une voiture (IA ou joueur) est perdue quand `|OffLineMeters − LateralShiftMeters| > 4` ou `IsRecovering` est vrai. Pour le joueur et pour une IA sans `Tactics`, `LateralShiftMeters` vaut 0. `Losses` compte les voitures perdues au moins une fois. (`LateralShiftMeters` n'existe qu'au prompt 05 : avant lui, la mesure utilise `OffLineMeters` seul.)
- **Voiture immobilisée.** Vitesse sous 2 m/s pendant plus de 3 s consécutives, à partir de 10 s après l'extinction des feux. `Stopped` compte ces voitures.
- **Fenêtre du premier virage.** De l'extinction des feux à `W` secondes après. `W` = temps que met la dernière voiture de la grille à dépasser le premier virage (premier nœud de la ligne où la vitesse cible de la voiture de tête passe sous 60 % de la vitesse maximale du tour), plus 3 s. Le prompt 01 le mesure et l'écrit au § 3.
- **Rythme.** `LapMedian` = médiane des tours 2 à 5 de toutes les voitures de la grille d'IA (le tour 1 part de l'arrêt). `T_seul` = médiane des meilleurs tours de 4 relais seuls (`IaCourseScenarios.SoloLapSeconds` : pilotes d'`AiRoster` de la grille, sans perception, emplacements 0 à 3, niveau 80, 1 tour d'échauffement, 2 tours lancés).
- **Emplacement.** Harnais : `src/RacingGame.Harness/IaCourseScenarios.cs` (briques et mesures). Tests : `tests/RacingGame.Reference.Tests/Ia/IaCourseTests.cs` (palier `reference`), bancs dans `tests/RacingGame.Bench/Ports/RealtimeAdversaireTests.cs`.
- **Coût.** Une course de 5 tours est longue : le prompt 01 note sa durée réelle. Les prompts d'itération n'exécutent que `PremierVirage` (un seul tour) ; `CourseSeizeIa` ne tourne qu'à la revue et à la finalisation, en arrière-plan.

## 2. Scénarios (palier `reference`, sauf mention)

| Id | Nom du test | Déroulé | Seuil |
|---|---|---|---|
| C1 | `CourseSeizeIa` | 16 IA et le joueur, 5 tours, graine 1, avec perception. | Toutes les voitures finissent les 5 tours ; `ContactEpisodes` ≤ `C_max` ; `Losses` ≤ `L_max` ; `LapMedian` ≤ `P_max` × `T_seul`. |
| C2 | `PremierVirage` | Même grille, fenêtre `W` seulement, graines 1 à 4. | Pour chaque graine : épisodes dans la fenêtre ≤ `V_max` ; `Stopped` = 0 ; `Losses` = 0. |
| C3 | `HumainCentMs` | `NetworkRig` (Sebring, 1 000 Hz, 8 IA de `AiRoster`, 1 humain piloté par un `AiDriver` de pace 0,7 de la ligne, voitures réparties sur le tour), 90 s de course, sans puis avec 100 ms de latence (`new NetworkConditions(100, 0, 0, 60, 1)`). | Contacts de l'humain avec une IA : 0 sans latence ; à 100 ms, au plus ceux de la mesure sans latence plus 1. Référence sans perception mesurée avant, au prompt 07. |
| C4 | `MemeGraineCourse` | 8 IA et le joueur, 1 tour, graine 2, deux fois. | Empreinte SHA-256 des poses à chaque pas identique ; épisodes identiques. |
| C5 | `SansVueIdentique` | Un monde d'IA sans `Tactics` (`AiRoster` avec `avoidance: false`). | `AiWorld.ViewBuilder` est nul, `CarWorld.WantsRaceView` est faux, et l'empreinte SHA-256 des poses d'une course de 8 IA et du joueur sur l'ovale (`SyntheticStage.Oval()`, 1 tour, graine 1) est la constante mesurée par le prompt 01 sur le code du plan 141, avant tout changement : mêmes bits. |
| U1 | `RaceViewTests` (palier `unit`, `tests/RacingGame.Session.Tests/Race/RaceViewTests.cs`) | Anneau de `contrat-vue.md`, § 5. | Valeurs exactes. |
| U2 | `RaceViewBuilderTests` (palier `unit`, `tests/RacingGame.Race.Tests/RaceViewBuilderTests.cs`) | `Predict`, `SigmaOf`, `AddAi`, `AddHuman`, étendue (`contrat-vue.md`, § 5). | Valeurs à la tolérance indiquée. |
| U3 | `TacticalPlannerTests` (palier `unit`, `tests/RacingGame.AI.Tests/Ia/TacticalPlannerTests.cs`) | Cas A à O de `contrat-planificateur.md`, § 5, et tables de la ligne (décalage et limites sur l'ovale : `LeftLimit` > `RightLimit` à chaque nœud, `LineLateral` entre les deux). | Valeurs à 0,01 près. |
| B1 | `RealtimeAdversaireTests`, disposition « vue » (banc) | 31 IA de `AiRoster` avec perception, comme « course » de `AdversairesScenarios.CircuitLoad`, à 1 000 et 2 000 Hz. | 0 octet sur 2 000 lots ; aucun `AVERT` de cadence. |
| B2 | `RaceViewBench` (banc) | 32 voitures posées, 100 000 `Begin`/`AddAi`/`End`. | 0 octet. |
| B3 | `RealtimeBench` existant | Inchangé. | Aucun `AVERT` de cadence à 1 000 et 2 000 Hz. |

## 3. Seuils fixés par la mesure (prompt 01)

Le prompt 01 mesure la référence avec les IA du plan 141 (sans `Tactics`), y compris l'empreinte de poses de C5 (`IaCourseScenarios.PoseFingerprint`) : `R5` = maximum de `ContactEpisodes` sur les graines 1 et 2 (5 tours), `Rv` = maximum des épisodes dans la fenêtre sur les graines 1 à 4, `Rl` = maximum de `Losses` sur les graines 1 et 2, `T_seul`. Il écrit les valeurs ci-dessous (en remplaçant les formules) et les chiffres mesurés dans `docs/mesures/ia-perception-reference.md` ; il les commite avec le code.

| Seuil | Formule | Valeur fixée |
|---|---|---|
| `W` | voir § 1 | 26,4 à 28,1 s |
| `C_max` | max(1, min(4, ⌈`R5` / 3⌉)) | 1 (mesuré : 0) |
| `V_max` | min(2, ⌈`Rv` / 3⌉) | 0 (mesuré : 0 sur 4 graines) |
| `L_max` | 0 si `Rl` ≤ 2, sinon 1 | 0 (mesuré : 0) |
| `P_max` | 1,05 | 1,05 |
| `T_seul` | mesuré | 124,78 s |

- Si `R5` = 0 et `Rv` = 0 : ne pas bloquer ; `C_max` = 1, `V_max` = 0, et le dire dans les Acquis (la référence ne montre aucune amélioration à chiffrer, les scénarios servent alors de garde).
- Si la course de 5 tours dépasse 25 min réelles : `C1` passe sur 3 tours (`C_max` recalculé sur 3 tours) et le dire dans les Acquis.
