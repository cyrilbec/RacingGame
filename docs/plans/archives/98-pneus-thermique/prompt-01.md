# Prompt 01 — Données et signatures

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-thermique.md](contrat-thermique.md), [contrat-depart.md](contrat-depart.md).

- Objectif : poser les types et signatures des deux contrats, sans changer aucun résultat de simulation.
- À faire :
  - `TireThermalSettings` (fichier neuf, bornes du tableau) ; `TireModelSettings.Thermal` et sa validation ; enregistrement dans `src/RacingGame.Physics/Configuration/PhysicsJsonContext.cs` (~19) ; schéma `content/vehicles/vehicle.schema.json` (`$defs/tireModel` ~3887 : propriété `thermal` facultative, objet aux 12 champs obligatoires avec leurs bornes) ; section courte dans `content/vehicles/README.md` (~414, champs du modèle de pneu).
  - `TireThermalModel.HysteresisPowerW` (formule complète du contrat, pure).
  - `TireStartConditions` (avec `Optimal`) ; paramètre `Tires` de `SimulationSetup` (pas encore lu).
  - `TireSpatialState` : paramètre facultatif final `float hysteresisPowerW = 0f` de `Step` (ignoré pour l'instant) ; surcharge `Reset(airC, front, rear, blanketFrontC = 0, blanketRearC = 0)` qui, pour l'instant, appelle l'existante si les couvertures valent 0 ; champ `_gasC` (rempli comme `_carcassC`), ajouté à la fin de `Save`/`Load`, et `GasTemperature(int)`.
  - `VehicleRenderSnapshot` (`src/RacingGame.Physics/Contracts/VehicleRenderSnapshot.cs` ~62-75) : `TireBulkTemperatureC` et `TireGasTemperatureC`, remplis dans `VehicleSimulator.Readout.cs` (~113) par `CarcassTemperature` et `GasTemperature`.
- Ne pas toucher au contenu de `content/vehicles/*/vehicle.json`.
- Scénarios d'itération : `RG_ONLY=empreinte|json|pneu|frontière` ; si l'empreinte du solveur ou `JsonContextScenarios` change, le comportement a changé : corriger, ne jamais recaler. Fin de prompt : headless complet.
- Critère de sortie : compilation, suite headless complète verte, empreintes inchangées.
