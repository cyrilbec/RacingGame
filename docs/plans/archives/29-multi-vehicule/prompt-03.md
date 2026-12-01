# Prompt 03 — Instantané du solveur

Modèle : Sonnet, thinking high (égalité au bit, 0 allocation)

Contrats à lire : [contrat-instantane.md](contrat-instantane.md).

- **Objectif et périmètre** : `VehicleSimulator` implémente `ISimulationStateStore`. `Save` et `Load` sont ajoutés à chaque composant à état.
- **Fichiers de départ**, à prendre dans cet ordre :
  1. `src/RacingGame.Physics/VehicleSimulator.cs` (environ 17 champs mutables) et ses partiels `Chassis`, `Contract`, `Steering`, `Tires`, `Kinematics`, `Water`, `Fuel` (`CaptureStartMass` / `RestoreStartMass`) ;
  2. `src/RacingGame.Physics/Simulation/` : `DamageModel`, `PowertrainModel` et `PowertrainModel.Drivetrain` (avec `GearboxModel`, `WheelTorqueDistributor`, `WheelSpeedPredictor`), `AerodynamicsModel`, `DriverAidsModel`, `VehicleSystemsModel`, `TireContaminationModel`, `TireEmissionModel` ;
  3. `src/RacingGame.Physics/TireSpatialState.cs`, `TireFlatSpotState.cs`, `src/RacingGame.Physics/Presentation/WiperSystem.cs` (si l'état influence le pas).
- **Méthode** : `Save` et `Load` sont écrits à côté de `Reset`, dans le même ordre des champs. Chaque exclusion porte un commentaire et figure dans la liste du scénario.
- **Contraintes :**
  - 0 allocation dans `SaveState` et `LoadState`.
  - `Step` n'est pas modifié : empreintes inchangées.
  - Ne pas modifier les scénarios du prompt 02 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`. Ajouter une exclusion au scénario n'est permis que si le code la justifie.
- **Scénarios d'itération** : `RG_ONLY=instantané : aller-retour|instantané : tous les champs|instantané : zéro|Empreinte du solveur` ; fin de prompt : headless complet. Seul « piste et chrono » peut encore échouer.
- **Critère de sortie** : les trois scénarios ciblés sont verts ; `StateSizeBytes` de la 992 GT3 R est inscrit dans « Acquis ».
