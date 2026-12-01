# Prompt 04 — Comportement de boîte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-boite.md](contrat-boite.md).

- **Objectif et périmètre** : créer `GearboxBehavior`, remplacer chaque test de `GearboxKind` par un champ nommé, et ajouter le contrôle d'architecture. Comportement identique au bit.
- **Fichiers de départ** :
  - `src/RacingGame.Physics/Simulation/GearboxModel.cs` : `Update` l.50, `Reset` l.42 ; sites l.58, 87, 92, 145-147, 152, 174 ;
  - `src/RacingGame.Physics/Simulation/PowertrainModel.Drivetrain.cs` l.131 ;
  - `src/RacingGame.Physics/Contracts/GearChangeSpecs.cs` l.3-16 ;
  - `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` : modèle d'un contrôle par recherche de texte dans les sources.
- `VehicleSpecs.cs` l.222 et `PhysicsJsonContext.cs` l.32 (chargement) gardent `GearboxKind`. Ils sont exclus du contrôle, qui ne vise que le pas.
- **Scénarios d'itération** : `RG_ONLY=Empreinte du solveur|boîte|architecture|Gearbox|Shift` ; fin de prompt : headless complet.
- **Critère de sortie** : empreintes inchangées ; contrôle d'architecture vert ; noms des champs de `GearboxBehavior` dans « Acquis ».
