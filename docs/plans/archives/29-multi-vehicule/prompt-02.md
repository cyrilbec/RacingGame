# Prompt 02 — Scénarios de l'instantané

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-instantane.md](contrat-instantane.md).

- **Objectif et périmètre** : créer `ISimulationStateStore`, `StateWriter` et `StateReader` (sections « Interface » et « Écriture »), et les quatre scénarios du contrat.
  - Les implémentations restent vides : `NotImplementedException` dans `VehicleSimulator`, `TrackWaterState`, `TrackRubberState`, `StageTiming` et `PhysicsSession`.
  - Les scénarios échouent jusqu'aux prompts 03 et 04 ; c'est attendu.
- **Fichiers de départ** :
  - `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` l.94-104 (modèle d'interface facultative) ;
  - `src/RacingGame.Physics.Headless/SolverFingerprintScenarios.cs` : manœuvres, `BitHasher` ~l.264 (hachage à réutiliser) ;
  - `src/RacingGame.Physics/Track/RubberGrid.cs` l.100 (`Clone`).
- **Comparaison profonde** : un utilitaire `DeepStateComparer` dans le headless, par réflexion sur `BindingFlags.Instance | NonPublic | Public`. Il rend la liste des chemins de champs différents.
- **Tests de l'utilitaire** : `StateWriter` et `StateReader` aller-retour pour chaque type, et mode mesure = octets écrits. Libellé `instantané : écriture et lecture`, vert dès ce prompt.
- **Scénarios d'itération** : `RG_ONLY=instantané` ; fin de prompt : headless complet, où seuls les quatre scénarios d'instantané échouent, pour cause de non-implémentation.
- **Critère de sortie** : compilation ; « écriture et lecture » vert.
