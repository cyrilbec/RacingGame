# Prompt 06 — Scénarios de preuve (écrits d'abord)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-preuve.md](contrat-preuve.md), [contrat-trajectoire.md](contrat-trajectoire.md).

- Objectif : `OptimalTrajectory`, `OptimalTrajectoryFile`, `OptimalLapMethod` (types et lecture seulement), et les scénarios du contrat de preuve dans `src/RacingGame.Physics.Headless/TourOptimalScenarios.cs`, enregistrés près d'`OptimalLapScenarios`. Ils échouent tant que les fichiers `.optimal.json` n'existent pas (prompts 08-10) : attendu, sauf « ancien mode identique » qui doit passer.
- Fichiers de départ : `src/RacingGame.AI/OptimalLapSearch.cs` (`OptimalLapOptions`, `OptimalLapResult` ~68), `src/RacingGame.Physics.Headless/Program.cs` (enregistrement ~569-594). Valeurs de « ancien mode identique » : relevées sur l'état actuel des scénarios `OptimalLapScenarios` (temps au bit près, écrits en dur).
- Scénarios d'itération : `RG_ONLY=tour optimal|chrono optimal`.
- Critère de sortie : compilation, « ancien mode identique » vert, échecs des autres listés dans « Acquis » (fichier absent).
