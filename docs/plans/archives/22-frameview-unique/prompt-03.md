# Prompt 03 — FrameView v2 : disposition

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : déclarer la disposition v2 et migrer ce qui est déjà rempli ; les nouveaux blocs restent à zéro jusqu'aux prompts 06 à 12.
  - Déclarer `Version = 2`, les blocs et leurs types dans des fichiers `FrameView.<Bloc>.cs` (500 lignes au plus par fichier), `Utf8Text32`, `DashboardSignalId`, `HostSurfaceKind`.
  - Retirer les champs morts listés par le contrat. Déplacer les champs remplis : `SpeedKph`, `EngineRpm`, `Gear` → `Dynamics` ; `SteeringWheelRadians`, `Throttle01`, `Brake01`, `Clutch01` → `Inputs` ; `StageSeconds`, `LapDeltaSeconds`, `StageState` → `Stage` ; `Camera`, `CameraFovDegrees` → `Camera.Pose`, `Camera.FovDegrees` ; `SkidPointCount`, `RubberRevision`, `WaterRevision` → `Ground`.
  - Mettre à jour `FrameViewBuilder` et les lecteurs du client (`RacingGameRoot.cs`, `RacingGameRoot.Presentation.cs`, `ChaseCamera.cs`, `RubberOverlay.cs`, `VehicleView.cs`) : renommage mécanique, aucun changement de comportement.
- Tests d'abord : mettre à jour `src/RacingGame.Physics.Headless/FrameViewScenarios.cs` (scénario « host : frameview ») pour la v2 : tailles relevées et écrites dans le scénario, absence de référence managée, cas de référence Unreal du plan 19 (`Body.Position == (1000, -200, 50)`), ordre des roues, `Version == 2`, 0 octet par `Fill`. Seule la disposition change ; les valeurs de référence existantes ne bougent pas.
- Fichiers de départ : `src/RacingGame.Host/FrameView.cs`, `FrameViewBuilder.cs`, `GameHost.Tick.cs` (appel de `Fill` ~87), `GameHostScenarios.cs`.
- Cliquet : aucune ligne de `frontiere-acces.txt` ne change.
- Scénarios d'itération : `RG_ONLY=host : frameview|host : gamehost|frontière` ; fin de prompt : headless complet.
- Critère de sortie : build client et headless passés, scénarios verts, empreinte du solveur inchangée, `Tick` à 0 octet.
