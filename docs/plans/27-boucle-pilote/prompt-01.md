# Prompt 01 — Mesure du retard des axes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-axes.md](contrat-axes.md).

- **Objectif et périmètre** : écrire le scénario de mesure de la section « Mesure » du contrat, sans changer le code de production. Il fixe le retard de référence du chemin actuel (axe capturé par l'image).
- **Fichiers de départ** :
  - `src/RacingGame.Physics.Headless/RealtimeLoopScenarios.cs` : montage d'une boucle avec solveur factice, modèles `GatedSolver`, `FixedCommands` ;
  - `src/RacingGame.Physics.Headless/Program.cs` : `RunIsolated` ~l.676-680, libellés temps réel ~l.529-539 ;
  - `src/RacingGame.Session/Driving/ConfiguredDriver.cs` : constructeur interne l.42, `Capture` l.72, `GetCommand` l.130 ;
  - `src/RacingGame.Session/Driving/DriverControlRamps.cs` : conversion de l'axe en angle, ~l.51-59.
- Tableaux préalloués : aucune allocation dans le solveur factice.
- Ajouter le scénario au décompte des contrôles isolés de `tools/verify.ps1` (`$expectedIsolated`, ~l.128-135).
- **Scénarios d'itération** : `RG_ONLY=boucle pilote` ; fin de prompt : headless complet (`AGENTS.md`).
- **Critère de sortie** : scénario vert ; « Acquis » donne p50, p99 et maximum mesurés, avec et sans blocage de 100 ms.
