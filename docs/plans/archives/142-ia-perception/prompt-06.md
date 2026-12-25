# Prompt 06 — Réglage sur la course de 16 IA

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scenarios.md](contrat-scenarios.md) (§ 1 à 3), [contrat-planificateur.md](contrat-planificateur.md) (§ 1 et 4).

- **Objectif.** Faire passer C2 (`PremierVirage`, graines 1 à 4), C4 (`MemeGraineCourse`) puis C1 (`CourseSeizeIa`) en réglant `TacticalSettings` et les deux constantes d'`AiDriver` (`PlanPeriodSeconds`, `ShiftRateMps`), jamais les scénarios ni leurs seuils.
- **Fichiers de départ.** `src/RacingGame.AI/TacticalPlanner.cs` (`TacticalSettings`, `Decide`), `src/RacingGame.AI/AiDriver.cs` (application du décalage et du plafond), `src/RacingGame.Harness/IaCourseScenarios.cs`, `tests/RacingGame.Reference.Tests/Ia/IaCourseTests.cs`.
- **Bornes de réglage.**
  - `StandstillGapMeters` de 2 à 6 ; `HeadwayAtZeroAggression` de 0,35 à 0,8 et `HeadwayAtFullAggression` de 0,2 à 0,5 ;
  - `BrakeShare` de 0,3 à 0,8 ; `SideMarginMeters` de 0,2 à 0,8 ; `SlowRatio` de 0,4 à 0,8 ; `MaxShiftMeters` de 2 à 4 ;
  - `ShiftRateMps` de 1 à 4 ; `PlanPeriodSeconds` de 0,02 à 0,1.
  - Un réglage hors bornes, ou un changement d'algorithme, est `Bloqué (échec : …)` avec les chiffres mesurés.
- **Règles.**
  - Un contact qui persiste se diagnostique d'abord (date de l'épisode, voitures concernées, décalage et plafond du moment) avant de changer une constante. Les tests unitaires U3 restent verts : une constante qui change une valeur du contrat est un réglage refusé.
  - Itérer sur `PremierVirage` ; lancer `CourseSeizeIa` une seule fois à la fin, en arrière-plan (durée notée au prompt 01).
- **Scénarios d'itération.** `./tools/test.ps1 -Palier reference -Only PremierVirage` ; `-Only MemeGraineCourse` ; `-Only CourseSeizeIa` ; `-Palier unit -Only TacticalPlanner` ; `-Palier unit,architecture`.
- **Critère de sortie.** C1, C2, C4 passent. Les Acquis proposés donnent les constantes finales qui diffèrent du contrat, `ContactEpisodes`, `Losses`, `LapMedian` / `T_seul` de C1 et les épisodes de la fenêtre par graine.
