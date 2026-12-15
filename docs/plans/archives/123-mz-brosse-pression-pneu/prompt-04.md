# Prompt 04 — Variante, manifeste et état

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-variante.md](contrat-variante.md), [contrat-pression.md](contrat-pression.md).

- Objectif : rendre la variante `discreteBrush` choisissable par manifeste et donner à la brosse son état sauvé, sans encore basculer de voiture.
- Fichiers de départ :
  - `src/RacingGame.Physics/Configuration/PhysicsModelParser.cs` (`PhysicsModelParser.Parse`, `PhysicsModelParser.Axle`, `RejectKeys`) ;
  - `content/vehicles/vehicle.schema.json` (`physicsModel`, `$defs/physicsModelAxle`) ;
  - `src/RacingGame.Physics/Components/PhysicsModelState.cs` (`Reset`, `Save`, `Load`, `Validate`, `BlockSizeBytes`) ;
  - `src/RacingGame.Physics/VehicleSimulator.Contract.cs` (`CreateTangent`), `VehicleSimulator.State.cs`, `VehicleSimulator.TangentForces.cs` (`StepTangent`), et l'appel de `ReleaseCarcass` dans `VehicleSimulator.TireForces.cs`.
- Travail : appliquer la section « Variante » de contrat-variante. Ajouter à `src/RacingGame.Physics.Headless/DonneesPneuScenarios.cs` trois refus de chargement : valeur de `tireModel` inconnue, clé de pression avec `brushCarcass`, coefficient hors plage.
- Ne pas modifier `BrosseDiscretiseeScenarios.cs`, ni ses libellés et seuils. Un seuil faux se signale `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=Empreinte|pneu|instantané` (avec `RG_LIST=1`, retrouver les libellés de `DonneesPneuScenarios` et de `SnapshotScenarios.NoAllocation`). `Empreinte` doit passer sans `--update-fingerprints`.
- Critère de sortie : empreinte inchangée, nouveaux refus en succès, instantanés à 0 allocation, puis commit.
