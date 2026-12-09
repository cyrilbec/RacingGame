# Prompt 03 — Modèle à trois nœuds

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-thermique.md](contrat-thermique.md), [contrat-depart.md](contrat-depart.md).

- Objectif : implémenter le pas thermique à trois nœuds, l'hystérésis, l'air et les couvertures dans `VehicleSimulator`, sans rien changer pour un véhicule sans bloc `thermal`.
- Fichiers de départ :
  - `src/RacingGame.Physics/TireSpatialState.cs` (`Step` ~100-160, `Reset` ~25-55) : avec `settings.Thermal`, branche à trois nœuds du contrat ; sans, l'ancien code tel quel (ne pas le refactorer : égalité au bit). Couvertures dans `Reset`.
  - `src/RacingGame.Physics/VehicleSimulator.TireForces.cs` : remonter le calcul de `lateralCarcass`/`longitudinalCarcass` (~215-216) avant le pas thermique (~186-195) sans changer leur valeur ; avec bloc, `HysteresisPowerW` passé à `Step` et `casingFlexHeating` retiré de la puissance de glissement ; sans bloc, inchangé.
  - `src/RacingGame.Physics/VehicleSimulator.Tires.cs:22`, `VehicleSimulator.TireMath.cs:32`, `VehicleSimulator.cs` (~30, ~154-155), `VehicleSimulator.Contract.cs` (~25-45) : `_tireAirC` et couvertures lus depuis `SimulationSetup.Tires` (contrat-depart).
  - `VehicleSimulator.Readout.cs` : `TireGasTemperatureC` lit l'air intérieur réel.
- Ne pas modifier `TireThermalModelScenarios.cs`, `TireWarmupScenarios.cs`, `TireThermalScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Aucune allocation dans le pas (le scénario d'allocation existant doit rester vert).
- Scénarios d'itération : `RG_ONLY=thermique pneu : hystérésis|pas à trois nœuds|couvertures|sans bloc|empreinte|allocation|échauffement de la bande`. Fin de prompt : headless complet ; seul échec admis : « chauffe sur Imola » (contenu sans bloc jusqu'au prompt 04).
- Critère de sortie : les quatre scénarios unitaires verts, empreinte du solveur et `JsonContextScenarios` inchangés.
