# Prompt 04 — Planificateur tactique : suivi et évitement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-planificateur.md](contrat-planificateur.md) (§ 1 à 3 et 5), [contrat-vue.md](contrat-vue.md) (§ 1 et 2).

- **Objectif.** Implémenter `TacticalPlanner` : l'algorithme du § 2 (`Decide(view, selfId, in self)`), les tables de la ligne du § 3 et la seconde `Decide` qui les lit. Faire passer U3.
- **Fichiers de départ.**
  - `src/RacingGame.AI/TacticalPlanner.cs` (squelette du prompt 02).
  - `src/RacingGame.AI/RacingLine.cs` (`Points`, `Corridor`), `src/RacingGame.AI/DrivableCorridor.cs` (`Point`, `LowerOffset`, `UpperOffset`, `SpacingMeters`, `Count`, `Index`).
  - `src/RacingGame.Session/Race/RaceView.cs` (`Car`, `RankOf`, `IdAtRank`, `GapAhead`).
  - `RoadAlignment.Project` ; `tests/RacingGame.AI.Tests/Ia/TacticalPlannerTests.cs`.
- **Règles.**
  - Les décalages de `DrivableCorridor` sont positifs à droite, ceux de la route à gauche : n'employer que les projections du § 3.
  - Aucune allocation dans `Decide` ni dans les tables après la construction ; pas de LINQ ; `+∞` se note `float.PositiveInfinity`.
  - Les tests U3 et leurs valeurs sont intouchables.
- **Scénarios d'itération.** `./tools/test.ps1 -Palier unit -Only TacticalPlanner`, puis `-Palier unit,architecture`.
- **Critère de sortie.** U3 passe, y compris les tables sur l'ovale. Le compte rendu donne les cas qui ont demandé une précision au contrat, s'il y en a.
