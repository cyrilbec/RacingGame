# Prompt 06 — Banc de limite

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-limite.md](contrat-limite.md), [contrat-cibles.md](contrat-cibles.md).

- Objectif et périmètre : ajouter les mesures L1 à L12 du contrat. Outil de mesure seulement : ni manifeste, ni solveur, ni cible ne changent. Le banc mesure le modèle tel qu'il est, même si les valeurs sortent des bandes.
- Fichiers de départ :
  - `src/RacingGame.Physics.Headless/HandlingBench.cs` : pas de 1000 Hz (l.16), `UndersteerConstantRadius` (l.22), `UndersteerConstantSpeed` (l.49), `StepSteer` (l.70) ; `HandlingBenchScenarios.cs` (`Verify`, affichage l.83).
  - `src/RacingGame.Physics.Headless/CalibrationScenarios.cs` : `SteadyCorner` (l.298), `TrailBrake` (l.450) et son conducteur correcteur (`CAL_TRAIL_CLOSED`).
  - `src/RacingGame.Physics/BrushTireModel.cs` (`BrushForce` l.7, `Evaluate` l.27, `TrailShape` l.56), `BrushTireForceModel.cs`, `TireCarcass.cs` ; `src/RacingGame.Physics/VehicleSimulator.Steering.cs` (couple de colonne).
  - `src/RacingGame.Physics.Headless/TireTargetSheetScenarios.cs` : exemple d'évaluation d'un pneu hors voiture.
  - `Program.cs` l.246-250.
- À faire :
  1. `HandlingBench.TireLimit` et `HandlingBench.VehicleLimit` selon le contrat. Le pneu isolé passe par les fonctions du solveur ; si une grandeur nécessaire (Mz, couple de colonne) n'est pas accessible depuis le projet Headless, l'exposer en lecture par le chemin déjà utilisé par les autres bancs (`InternalsVisibleTo` ou champ de diagnostic existant), sans changer un calcul.
  2. Contrôles `banc de limite : <id>` (`RunTuned`) pour les trois voitures ; les deux invariants du contrat (`Run`).
  3. Option de ligne de commande `--limit <id>` : affiche les douze mesures et écrit les courbes Fy(α), Mz(α), Fx(κ), couple(a_y) dans `artifacts/calibrage-reel/<id>_limit.csv`.
  4. `docs/vehicle-calibration.md`, tableau « Outils » : une ligne pour `--limit`.
- Vérifications de signe : Fy s'oppose à la vitesse latérale du point de contact ; Mz ramène la roue vers la direction de la vitesse tant que la chasse pneumatique est positive ; le couple de colonne en virage stabilisé s'oppose au braquage. Les ratios L2, L4, L7, L9 sont sans signe (valeurs absolues).
- Ne pas modifier `targets/*.json`, les manifestes ni les contrôles `Run` existants ; une bande dépassée n'est pas un échec de ce prompt.
- Scénarios d'itération : `RG_ONLY="banc de limite"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : 0 `FAIL` ; douze mesures finies (ni NaN ni infini) pour chaque voiture ; empreinte `solver.json` inchangée sans régénération (preuve qu'aucun calcul n'a bougé).
- Acquis proposés : signatures de `TireLimit` et `VehicleLimit`, option `--limit`, mesures L1-L12 de la GT3 R.
