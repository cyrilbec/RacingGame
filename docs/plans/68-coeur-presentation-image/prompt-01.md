# Prompt 01 — Socle, vues vides, FrameView 11 et API 14

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-socle.md](contrat-socle.md), [contrat-vues.md](contrat-vues.md).

- Objectif : `IFramePublisher`, `FrameContext`, six publieurs vides (classes `SurfacePublisher`, `HudPublisher`, `DashboardPublisher`, `WeatherFxPublisher`, `EffectsPublisher`, `CameraDirector`, dans `src/RacingGame.Host/Presentation/`, `Publish` qui n'écrit rien), appelés dans l'ordre du contrat ; toutes les sous-vues de `contrat-vues.md` ajoutées en fin de `FrameView` (`DashSlot` avec les valeurs de la liste du contrat, ordre libre) ; `Utf8Text16` ; `HostBuffers.GrassDamage` et `SoilRuts` vides ; `HostCommands.SetBodyBounds` et `HostOptions.ReplayCameras` sans effet, avec leur export et leur champ C ; versions 11 et 14 ; en-tête régénéré ; table `PendingPlan68`.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Tick.cs` (`Tick` ~63, resets ~100-108, ~126-140), `FrameView.cs` (~169, dernier champ ~221), `FrameView.Camera.cs` (`Utf8Text32` ~22), `HostBuffers.cs`, `HostCommands.cs`, `HostOptions.cs`, `src/RacingGame.Host.Native/include/rg_host.h` (~15), `Exports.cs`, `RgCameraAnchors.cs`, `RgHostOptions.cs`, `NativeHostOptions.cs`, `tools/native/publish-host.ps1` (nombre d'exports contrôlé), `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (`VerifyFields` ~276), `NativeHostScenarios.Api2.cs` (~588), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/Tests/RoadApiTest.cpp` (~12).
- Le client Godot ne change pas dans ce prompt.
- Scénarios d'itération : `RG_ONLY=natif :|frontière|architecture`.
- Critère de sortie : tous verts, dont « natif : en-tête à jour », « champs consommés » (grâce à `PendingPlan68`) et « client factice » à 0 octet par `Tick`.
