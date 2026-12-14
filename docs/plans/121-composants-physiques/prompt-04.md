# Prompt 04 — Différentiels : `DifferentialModel`

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-differentiel.md](contrat-differentiel.md), [contrat-extraction.md](contrat-extraction.md), [contrat-caracterisation.md](contrat-caracterisation.md).

- Objectif : les différentiels d'essieu et central quittent `VehicleSimulator.WheelDrive.cs`, sans changer un bit ; les constantes sans nom reçoivent un nom ; le manifeste gagne `differentials.<essieu>.kind` (défaut `clutch`).
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.WheelDrive.cs` (`DistributeWheelTorque`, `GetLeftWheelTorque`, `GetCenterDifferentialFrontTorque`, `ComputeCenterLock`, `LimitDifferentialTransfer`), `src/RacingGame.Physics/Components/Drivetrain/RampLimitedSlip.cs`, `src/RacingGame.Physics/Contracts/VehicleComponentSpecs.cs` (`ActiveDiffConfig`), `src/RacingGame.Physics/Configuration/VehicleComponentConfigurations.cs` (`ToSpec`), `content/vehicles/vehicle.schema.json` (`differentials`). Le sous-agent ne cherche rien d'autre.
- API, constantes nommées, `DifferentialKind` et clé `kind` : [contrat-differentiel.md](contrat-differentiel.md) (valeur `Clutch` seule ici). Doc du manifeste : section des différentiels de `src/RacingGame.Physics/README.md`.
- Inertie : ne pas unifier `_wheelInertiaKgM2` avec `TireModelSettings.InertiaKgM2`. `DistributeWheelTorque` reste dans `VehicleSimulator` et appelle le composant ; supprimer les méthodes déplacées.
- Scénarios d'itération : `RG_ONLY="Empreinte du mode nouveau|caractérisation des composants|autobloquant à rampes|zéro allocation|instantané|composant|json : configuration"` ; banc (contrat-extraction) avant et après.
- Critère de sortie : empreintes inchangées ; coût dans le seuil ; `MinimumComponents` relevé de 1 ; `DistributeWheelTorque` ne contient plus de formule de différentiel. Acquis : coûts avant/après, clés `vehicle:*` recalées ou non.
