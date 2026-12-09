# Prompt 02 — Scénarios d'abord

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-thermique.md](contrat-thermique.md), [contrat-depart.md](contrat-depart.md).

- Objectif : écrire les scénarios qui jugeront les prompts 03 et 04. Ils échouent tant que le modèle manque (attendu : le compte rendu liste lesquels).
- Fichier neuf `src/RacingGame.Physics.Headless/TireThermalModelScenarios.cs`, inscrit dans `Program.cs` près de « échauffement de la bande » (~738), noms commençant par « thermique pneu : » :
  - « hystérésis » : cas de référence de `HysteresisPowerW` (2787,5 W).
  - « pas à trois nœuds » : un `TireSpatialState` neuf, réglages du cas de référence, cellules, masse et air intérieur posés (ajouter à `TireSpatialState` un `internal void SetTemperatures(int wheel, float surfaceC, float bulkC, float gasC)` si rien ne le permet), un `Step` ; valeurs attendues du contrat (±1e-4).
  - « couvertures » : `Reset` avec couverture 80 °C → surface, masse, air à 80, pression 1,893928 ; couverture 0 et air 20 → 1,4.
  - « sans bloc identique » : réglages sans bloc `thermal`, deux instances identiques, 1000 `Step` avec glissement non nul, l'une avec `hysteresisPowerW` 0, l'autre 5000 : cellules, masse et pression égales au bit (l'ancien chemin ignore l'hystérésis).
- `TireThermalScenarios.BrakingHeat` (~30-45) : remplacer le seuil de bande (< 15 °C) par : élévation de surface < 50 °C et de masse (`TireBulkTemperatureC`) < 5 °C, avant et arrière (la surface fine monte vite ; la puissance des disques ne doit pas entrer dans le pneu). Commentaire d'une ligne avec la raison.
- `src/RacingGame.AI/LapSimulation.cs` : `LapRunOptions.TireStart` et `LapRunOptions.LoopCompleted` (contrat-depart), `TireStart` passé au `SimulationSetup` (~93).
- Fichier neuf `TireWarmupScenarios.cs`, scénario « thermique pneu : chauffe sur Imola » : `Imola()` et `ReferenceVehicle` de `Program.cs` ; conduite comme `RubberBaselineTool.VerifyImolaMap` (`RacingLine.Constant`, `AiDriverScenarios.CapabilityOf`) avec un rythme de 0,92 (0,85 si le tour est invalide, à signaler) ; départ à froid, 3 tours d'échauffement + 1 chronométré, `MaxSimulatedSeconds = 900`. Exige : fin tour 1, moyenne de surface d'au moins un pneu < 65 °C ; fin tour 3, les quatre ≥ 65 ; fin tour 4, les quatre dans [65, 100] et pression à ±0,15 bar de `nominalPressureBar`. Affiche, par tour, surface, masse, air intérieur et pression des quatre pneus.
- Scénarios d'itération : `RG_ONLY=thermique pneu|échauffement de la bande|empreinte`. Pas de suite complète (échecs attendus).
- Critère de sortie : compilation ; « hystérésis » et « sans bloc identique » verts ; empreinte du solveur inchangée ; autres scénarios neufs en échec, attendus.
