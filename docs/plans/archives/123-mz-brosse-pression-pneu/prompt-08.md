# Prompt 08 — Bascule de la Cup et de l'AMG, retrait de l'ancienne voie

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-variante.md](contrat-variante.md), [contrat-brosse.md](contrat-brosse.md), [contrat-pression.md](contrat-pression.md), [contrat-reference.md](contrat-reference.md).

- Objectif :
  1. Basculer `porsche_992_gt3_cup` et `mercedes_amg_gt3` comme au prompt 07 (section « Bascule d'une voiture »), avec un seul incrément de `PhysicsModelRevision.Current` pour l'ensemble du prompt.
  2. Appliquer la section « Retrait » de contrat-variante : une seule voie, `DiscreteBrushModel`.
- Fichiers de départ :
  - les deux manifestes ;
  - `src/RacingGame.Physics/Components/Tires/TireTangentModel.cs` ;
  - `src/RacingGame.Physics/BrushTireModel.cs` (`TrailShape`) ;
  - `src/RacingGame.Physics/Contracts/VehicleComponentSpecs.cs` (`PneumaticTrailSpec`) et `VehicleComponentConfigurations` (lecture de `pneumaticTrail`) ;
  - `src/RacingGame.Physics/Contracts/TireModelSettings.cs` (`PressureSensitivity`) ;
  - `src/RacingGame.Physics/Configuration/PhysicsModelParser.cs` ;
  - `src/RacingGame.Physics/VehicleSimulator.TireForces.cs` (`pressureGrip`) et `VehicleSimulator.TangentForces.cs` ;
  - `src/RacingGame.Physics.Headless/HandlingBench.Limit.cs` et `TireBrushScenarios.cs` ;
  - `content/vehicles/vehicle.schema.json`.
  - `docs/ARCHITECTURE.md`, « Solveur » : la phrase « Une seule voie de calcul » doit citer `DiscreteBrushModel`, et non plus `BrushTireModel`.
- Le chargeur refuse désormais `pneumaticTrail`, `decayExponent`, `slidingTrailFraction`, `nominalMeters`, `loadExponent`, `tireModel` et `pressureSensitivity`, avec un scénario de refus dans `DonneesPneuScenarios.cs`.
- Banc obligatoire : `--bench` à 1 000 et 2 000 Hz, au repos et avec la grille. Si un `AVERT` nouveau apparaît, appliquer le « Repli de coût » (`OpponentElementCount`) et relancer le banc une fois.
- Ne pas modifier `BrosseDiscretiseeScenarios.cs`, ni ses libellés et seuils. Un seuil faux se signale `Bloqué (échec : …)`.
- Validation : `RG_ONLY=texture FFB|alignement Mz|Empreinte|pression :|brosse discrétisée|pneu|architecture`, puis `./tools/rg-only-from-diff.ps1`, et `--update-fingerprints` une seule fois.
- Critère de sortie : bandes tenues pour les quatre voitures, `rg "TrailShape|PneumaticTrailSpec|PressureSensitivity|TireTangentModel|decayExponent" src content` sans résultat hors des refus du chargeur, banc sans `AVERT` nouveau, puis commit.
