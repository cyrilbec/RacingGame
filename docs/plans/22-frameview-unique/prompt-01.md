# Prompt 01 — Contrat v2 : relever et figer

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frameview.md](contrat-frameview.md), [contrat-chargement.md](contrat-chargement.md), [contrat-entrees.md](contrat-entrees.md).

- Objectif et périmètre : documentation seulement, aucun code. Compléter les sections « à relever » des trois contrats d'après le code, pour que les prompts suivants n'aient rien à déduire.
  1. `contrat-frameview.md` : écrire en C# la disposition exacte de `BodyMotionView`, `SuspensionHubView`, `WipersView` (tailles de tableaux), `CameraView.SideMirrors`, `WeatherView.Look` (sortie de `WeatherLookModel.Compute`), `DashboardSignalId` (les 29 noms et valeurs de `DashboardSignal`), `HostSurfaceKind` (valeurs de `SurfaceType` lues par le client), la taille de chaque bloc et de `FrameView`.
  2. `contrat-chargement.md` : lister chaque champ de `SessionInfo` avec son origine (membre de `VehicleSpecs`, `StageSetup`, `VehiclePackageDefinition` ou manifeste) et le fichier client qui le lit.
  3. `contrat-entrees.md` : lister chaque membre de `ControlsService`, `ControlsHost` (côté relais), `ReplayDirector` et `GameHost` appelé par le client, et le prompt (13 à 17) qui le prend en charge.
- Complétude : par grep dans `src/RacingGame.Client`, chaque champ de `VehicleState`, `VehiclePresentation`, `StageStatus`, `DashboardSignals`, `WeatherInputs` lu par le client figure dans un bloc du contrat ou dans la liste des exceptions motivées. Un champ présent dans un bloc mais lu nulle part est retiré.
- Si `docs/plans/21-pluie-simulee` est dans `main` : relire les champs de pare-brise et de pluie ajoutés à `VehiclePresentation` et au client.
- Fichiers de départ : `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` (`VehicleState` ~18, `VehiclePresentation` ~23, `VehicleFrame` ~55) ; `src/RacingGame.Physics/Dashboard/DashboardSignals.cs` ; `src/RacingGame.Session/StageTiming.cs` (`StageStatus` ~8) ; `src/RacingGame.Frontend/Weather/WeatherLookModel.cs`, `src/RacingGame.Frontend/Camera/CameraRig.cs` ; `src/RacingGame.Client/Assembly/VehicleAssembler.cs`, `Vehicle/VehicleView*.cs`, `RacingGameRoot*.cs`, `Controls/ControlsHost.cs`, `ControlsScreen*.cs`, `ForceFeedbackPanel.cs`, `Track/RubberOverlay.cs`.
- Scénarios d'itération : aucun (pas de code).
- Critère de sortie : plus aucun « à relever » dans les trois contrats ; tailles des blocs écrites ; `python -I tools/check_plans.py` sans erreur.
