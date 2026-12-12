# Prompt 03 — Déclarer les blocs du manifeste

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-moteur.md](contrat-moteur.md), [contrat-hybride.md](contrat-hybride.md), [contrat-freins.md](contrat-freins.md).

- Objectif : ajouter au schéma, au chargeur et aux spécifications les blocs `engine.friction`, `engine.turbo.wastegateAbsoluteBar` et `availableBoostCurve`, `engine.pushToPass`, `engine.hybrid` et `brakes.thermal`, tous facultatifs. Ils sont lus et validés, mais pas encore utilisés par le solveur.
- Fichiers de départ : `content/vehicles/vehicle.schema.json` (`engine` ~1750, `turbo` ~1781, `frontBrakeTorqueNm` ~1154), `tools/content/validate_vehicle_schema.py`, `src/RacingGame.Physics/Configuration/VehicleConfigLoader.cs`, `Contracts/VehicleComponentSpecs.cs` (`TurboEngineSpecs` ~125), `Contracts/EngineDynamicsSpecs.cs`, `Contracts/VehicleSpecs.cs` (validation ~210–252).
- Types valeur `record struct`, nullables pour un bloc absent. Refuser au chargement les valeurs hors plage et `friction` sans `displacementLiters`.
- Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=contrat|empreinte|frontière` ; validation du schéma de tous les véhicules.
- Critère de sortie : manifestes chargés, empreintes identiques, refus testés.
