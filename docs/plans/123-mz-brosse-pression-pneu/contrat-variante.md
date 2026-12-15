# Contrat — variante transitoire et retrait

Lu par les prompts 03, 04, 07, 08. Un prompt peut ajouter, pas renommer.

## Variante (prompts 03 et 04)

- `internal enum TireModelKind { BrushCarcass = 0, DiscreteBrush = 1 }` dans `src/RacingGame.Physics/Contracts/PhysicsModelRevision.cs`. Propriété `internal TireModelKind TireModel { get; init; }` de `PhysicsModelSpecs`, `BrushCarcass` par défaut. Elle est interne parce que l'empreinte des contrats ne lit que les membres publics.
- Manifeste : clé `physicsModel.tireModel`, de valeur `"brushCarcass"` ou `"discreteBrush"`, `brushCarcass` si absente ; toute autre valeur est refusée. Elle s'ajoute à la liste de `RejectKeys(block, Root, [...])` dans `PhysicsModelParser.Parse`. Les clés de pression ([contrat-pression.md](contrat-pression.md)) se lisent dans `PhysicsModelParser.Axle`, avec un refus si `tireModel ≠ discreteBrush`. Schéma `content/vehicles/vehicle.schema.json` (`physicsModel`, `$defs/physicsModelAxle`) mis à jour de même.
- État : `PhysicsModelState.BrushDeflectionMeters` (`float[4 · DiscreteBrushModel.MaxElements · 2]`) et `PhysicsModelState.BrushSlidingMask` (`int[4]`). Ils sont ajoutés à `Reset`, `Save` et `Load`, et `BlockSizeBytes` est mis à jour. La marque « PMS1 » devient « PMS2 » : les anciens instantanés sont refusés par `Validate`.
- Solveur : champ `VehicleSimulator._discreteBrush` (`DiscreteBrushModel?`), construit à côté de `_tangent` dans `VehicleSimulator.CreateTangent` (ou son équivalent) quand `TireModel == DiscreteBrush`, avec `ElementCount` ; il est reconstruit avec `_modelState` dans `VehicleSimulator.State.cs`. `StepTangent` appelle `_discreteBrush.Step` pour une voiture `DiscreteBrush`, sinon `_tangent.Step`. Le relâchement hors contact suit le même aiguillage.
- Invariant : sans voiture basculée, `RG_ONLY=Empreinte` passe sans régénération.

## Bascule d'une voiture (prompts 07 et 08)

- Le manifeste `content/vehicles/<id>/vehicle.json` reçoit `physicsModel.tireModel: "discreteBrush"` et les clés de pression (valeurs « estimation » du contrat-pression), sur les deux essieux. On retire `pneumaticTrail` des composés de cette voiture si le chargeur le permet déjà ; sinon on le retire au prompt 08.
- `PhysicsModelRevision.Current` est incrémenté une fois par prompt de bascule, puis `--update-fingerprints` est lancé une fois, en le signalant dans le compte rendu.
- Bandes du rapport « texture FFB » pour chaque voiture basculée : `R98` de 75 à 99 % (borne haute relevée au prompt 07, décision de l'utilisateur : la bande 75-92 % reprenait l'ancien modèle à forme de chasse calée, sans source ; R98 vient de F_y × chasse au sol, non sourcée publiquement), `MzRatio` de 0,35 à 0,55 (bande abaissée au prototype, décision de l'utilisateur), `HF_sous` ≤ 1,2 × la valeur de référence ([contrat-reference.md](contrat-reference.md)). Un écart se signale `Bloqué (échec : …)`, avec les leviers physiques chiffrés ; on ne réintroduit jamais de paramètre de forme.
- Les valeurs attendues des scénarios existants touchés par la bascule (calibrage, FFB, limite) se réajustent à la nouvelle physique, avec l'écart consigné dans le compte rendu. Font exception les scénarios et seuils du prompt 03, ainsi que les bandes ci-dessus.

## Retrait (prompt 08, après la bascule des quatre voitures)

On retire :
- `TireTangentModel` (le fichier, `_tangent`, l'aiguillage), `TireModelKind`, `PhysicsModelSpecs.TireModel` et la clé `tireModel`, qui sera refusée par `RejectKeys` comme toute clé inconnue ;
- les clés de pression, qui deviennent acceptées sans condition ;
- `BrushTireModel.TrailShape`, `PneumaticTrailSpec`, la clé `pneumaticTrail` des composés (ajoutée au refus du chargeur, comme `RemovedAxleKeys`), avec `decayExponent`, `slidingTrailFraction`, `nominalMeters` et `loadExponent` ;
- `pressureGrip` dans `ComputeTireForces`, `TireModelSettings.PressureSensitivity` et la clé `pressureSensitivity` (refusée) ;
- `Aquaplaning.TrailLoss`, s'il n'a plus de lecteur.

Les appelants de `TrailShape` dans `HandlingBench.Limit.cs` et `TireBrushScenarios.cs` sont adaptés, ou leurs contrôles de forme de chasse retirés, avec la raison dans le compte rendu.

Repli de coût : si le banc avec la grille (31 adversaires, 1 000 et 2 000 Hz) produit un `AVERT` de cadence que la référence n'avait pas, les adversaires construisent `DiscreteBrushModel` avec `OpponentElementCount`. Le nombre d'éléments est passé au constructeur de `VehicleSimulator` par le chemin qui crée les adversaires (rechercher `OpponentHz`). Aucun autre écart n'est admis.
