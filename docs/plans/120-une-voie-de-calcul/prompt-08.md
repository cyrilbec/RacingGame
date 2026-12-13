# Prompt 08 — Carrossage : migration et activation

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-donnees.md](contrat-donnees.md).

- Prérequis : même contrôle de conflit sur `content/vehicles/*/vehicle.json` que le prompt 07.
- Objectif : section « Carrossage » du contrat. C'est le seul changement de comportement du plan : le carrossage agit enfin sur les quatre voitures en mode `physicsModel`.
- Fichiers de départ : les quatre `content/vehicles/<voiture>/vehicle.json` (`physics.tires.frontModel`, `rearModel`, `physicsModel.front`, `rear`), `content/vehicles/vehicle.schema.json`, `src/RacingGame.Physics/Contracts/TireModelSettings.cs` (`CamberThrustPerRad`, `CamberGripOptimumRadians`, `CamberGripLossPerRad2`, `CamberGripFactor`, `IsValid`), le chargement de `TireModelSettings` dans `src/RacingGame.Physics/Configuration/` (grep `camberGripOptimumRadians`), `src/RacingGame.Physics/VehicleSimulator.TangentForces.cs` (`StepTangent`, lecture seule : chemin déjà en place), `src/RacingGame.Physics/Contracts/PhysicsModelRevision.cs` (`PhysicsModelRevision.Current`), `SPECIFICATIONS.md` des quatre voitures.
- Étapes : (1) écrire le scénario « carrossage : poussée active en mode physicsModel » du contrat ; il échoue tant que les clés ne sont pas migrées ; (2) migrer les valeurs du tableau, retirer les trois clés de `tires.*Model` et de `TireModelSettings`, et ajouter leur refus ; (3) `PhysicsModelRevision.Current` 6 → 7 ; (4) `--update-fingerprints`, une seule fois ; (5) `SPECIFICATIONS.md` : une ligne par voiture, avec la source ou « estimation » (AMG : valeurs de la GT3 R).
- Ne modifier aucun autre scénario ni seuil ; un contrôle existant qui échoue après l'activation = `Bloqué (échec : <contrôle>, avant → après)`. Les contrôles de réglage (`RunTuned`) qui rendent `ECART` sont listés, sans réajustement.
- Scénarios d'itération : `RG_ONLY="carrossage|Empreinte du mode nouveau|texture FFB|banc de limite"`.
- Critère de sortie : scénario carrossage réussi sur les quatre voitures ; `solver-m1.json` régénérée (signalée) ; Acquis : `ΔFy` mesuré par voiture et valeurs de `texture FFB` avant → après (R98, MzRatio).
