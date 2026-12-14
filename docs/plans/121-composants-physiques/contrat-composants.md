# Contrat — arborescence et analyseurs

Lu par les prompts 02 et 03. Un prompt peut ajouter, pas renommer.

## Arborescence

Racine `src/RacingGame.Physics/Components/`, un dossier par domaine ; espace de noms `RacingGame.Physics.Components.<Domaine>` (dossier = espace). Les fichiers d'un type partiel restent ensemble. `git mv` pour garder l'historique.

| Domaine | Fichiers déplacés depuis `Simulation/` |
|---|---|
| `Drivetrain` | `PowertrainModel.cs`, `PowertrainModel.Drivetrain.cs`, `GearboxModel.cs`, `GearboxBehavior.cs`, `EngineFriction.cs`, `HybridMotor.cs`, `TurboWastegate.cs`, `PushToPassState.cs`, `RampLimitedSlip.cs` |
| `Brakes` | `BrakeThermal.cs` |
| `Tires` | `TangentDynamics.cs`, `TireAccumulator.cs`, `TireThermalLayers.cs`, `TireContaminationModel.cs`, `TireEmissionModel.cs` |
| `Chassis` | `VerticalDynamics.cs`, `MountComplianceDynamics.cs` |
| `Steering` | `SteeringDynamics.cs` |
| `Aero` | `AerodynamicsModel.cs`, `AeroWakeField.cs` |
| `Aids` | `DriverAidsModel.cs` |
| `Systems` | `VehicleSystemsModel.cs`, `DamageModel.cs`, `Aquaplaning.cs` |
| racine `Components` | `PhysicsModelState.cs` (espace `RacingGame.Physics.Components`) |

Types publics (`AeroWakeField`, `Aquaplaning`) : même règle, nouvel espace de noms et `using` corrigés partout dans `src/` ; si un client, l'hôte ou le contrat de frontière en dépend, `Bloqué (type public : <nom>)`. `Simulation/` n'existe plus à la fin du prompt 03. Dépendance inter-domaines entre types non `*Model` (par exemple `MountComplianceDynamics` lit `CarcassState` de `Tires`) : admise, signalée en acquis.

## Analyseurs (`src/RacingGame.Analyzers/`)

- `PhysicsDirectionAnalyzer` : `IsComponentNamespace(ns)` vrai pour `RacingGame.Physics.Components` et ses sous-espaces. `IsSolver` l'inclut (RG2003). RG2004 : un type interne dont l'espace est la racine **ou** un `Components.*` est « interne du solveur » (la présentation ne l'atteint pas). `IsComponent` : type de premier niveau non public, nom en `Model`, espace de noms racine ou `Components.*`. RG2005 nouveau cas : un composant d'un domaine ne référence pas un composant `*Model` d'un autre domaine (domaine = premier segment après `Components.`) ; un type de l'espace `Components` lui-même n'a pas de domaine.
- `MinimumComponents` = nombre réel de composants comptés à la fin du prompt, relevé de 1 à chaque prompt d'extraction qui ajoute un `*Model` non public ; le cas « moins de N composants » de `GardeFousScenarios.Physique` suit la même valeur.
- `SourceTextAnalyzer` (RG2007) : « pas de calcul » = chemin relatif sous `Components/` ou `VehicleSimulator` ; seul `Components/Drivetrain/GearboxBehavior.cs` cite `GearboxKind.`. Au prompt 02 le préfixe `Simulation/` reste accepté en plus ; il est retiré au 03. RG2008 : rien à changer (ne lit pas `RacingGame.Physics`).
- Preuves : `GardeFousScenarios.Physique.cs` et `GardeFousScenarios.Analyseur.cs` ; chaque cas écrit des fichiers fautifs dans un arbre temporaire. Cas à ajouter : composant `Components/Tires/RgLitSimulateurModel.cs` qui référence `VehicleSimulator` ; composant `Components/Tires/RgPneuModel.cs` qui référence `RgFreinModel` de `Components/Brakes/` (RG2005) ; `Components/Drivetrain/RgBoite.cs` qui cite `GearboxKind.` (RG2007) ; présentation qui atteint un type interne d'un `Components.*` (RG2004) ; solveur d'un `Components.*` qui appelle la présentation (RG2003). Les cas existants restent.
