# Prompt 03 — Appliquer le sillage aux efforts

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-sillage.md](contrat-sillage.md).

- Objectif : étendre `AeroWake` avec les trois déficits, les appliquer dans `AerodynamicsModel` (carrosserie, éléments, carte avec partage avant/arrière, sensibilité à la turbulence) et publier `VehicleStepResult.DragAreaM2`.
- Ajouter `elements[].wakeSensitivity`, `aeroMap.wakeSensitivityFront` et `wakeSensitivityRear` au manifeste, à `content/vehicles/vehicle.schema.json` (`aeroMap` ~839) et à `tools/content/validate_vehicle_schema.py`.
- Fichiers de départ : `AeroSpecs.cs` (`AeroWake` ~15, carte ~136–149), `Simulation/AerodynamicsModel.cs` (`Compute` ~175, carrosserie ~200–205, éléments ~238–248, carte ~261–294), `Contracts/IVehicleStepSource.cs` (`VehicleStepResult` ~26), `VehicleSimulator.Contract.cs` (`Step` ~121), abscisses d’essieux `VehicleSpecs.FrontAxleOffsetMeters` et `RearAxleOffsetMeters`.
- Air libre : branche qui saute toute multiplication quand les trois déficits sont nuls. Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=aérodynamique|empreinte|frontière`.
- Critère de sortie : scénarios de facteurs et de partage verts, empreintes et scénarios aéro historiques identiques.
