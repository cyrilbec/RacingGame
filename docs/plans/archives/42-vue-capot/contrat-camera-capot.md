# Contrat — application à la caméra capot

Lu par les prompts 05, 06, 07.

## Client → hôte

- `VehicleView` : `_hoodEye = model.GetNodeOrNull<Node3D>("HoodCamera")` à côté de `_driverEye` (~l.110). `HoodCameraPosition` = position du marqueur en repère voiture (même calcul que `InteriorCameraPosition`, ~l.266), sinon `CalculateHoodCameraPosition()` actuel. Décalage des roues inchangé (`VehicleView.Wheels.cs` ~l.65).
- `HostOptions.HoodMountProvider` : `Func<Vector3?>?`, à côté de `WiperGeometryProvider` (~l.86) ; renvoie `HoodCameraPosition` en ISO (`CoordinateConverter.ToIsoPosition`, comme `RacingGameRoot.ReadAnchors` ~l.342). Renseigné dans `RacingGameRoot.cs` (~l.93).
- `GameHost.Start` (~l.115, après les essuie-glaces) : si `_definition.Visual.HoodCamera?.Mount` et le fournisseur donnent une valeur, `composed.Session.ConfigureHoodMount(mount, position)`.

## Hôte → `CameraRig`

- Avant `_camera.Update` (`GameHost.Tick.cs` ~l.126) : `HoodMountSampler.Sample(newest.Frame.Presentation.HoodMount, attempt)` → `CameraRig.HoodMountPitchRad`, `HoodMountRollRad`, `HoodMountHeaveMeters` (propriétés publiques, défaut 0).
- `CameraRig.HoodPitchDownDegrees` (défaut 6) et `CameraRig.HoodFovDegrees` (défaut 72, non fini → 72, borné [10, 100]) ; l'hôte les renseigne depuis `VehicleHoodCameraConfiguration` à la composition.
- Vue capot (`CameraRig.cs` ~l.192) :
  - rotation `Rotation(UpAxis, _lookYaw) * Rotation(RightAxis, _lookPitch) * Rotation(RightAxis, −pitchDown) * Rotation(RightAxis, −HoodMountPitchRad) * Rotation(BackAxis, −HoodMountRollRad)` ;
  - position `HoodPositionIso + (0, 0, HoodMountHeaveMeters)` ; FOV `HoodFovDegrees`.
- `HoodTilt` reste utilisé tel quel par la caméra arrière (~l.175) : la renommer `RearTilt`.

## FOV capot réglable (prompt 06)

- `FreeCameraOp.HoodFov = 16` (`HostCommands.cs` ~l.26), appliqué comme `InteriorFov` (`GameHost.Commands.cs` ~l.39).
- `VehicleSettings.HoodFovDegrees` : `float?`, null = défaut du manifeste ; bornes [10, 100] comme le FOV intérieur (`VehicleSettings.cs` ~l.31-33, normalisation ~l.87-89).
- Actions « Augmenter / Réduire le champ de vision » : agissent sur le FOV de la vue active (intérieure ou capot) ; `VehicleSettingsSession.AdjustFov` (~l.107) et réinitialisation (~l.119) suivent la vue. `ChaseCamera.HoodFovDegrees` (écriture seule) comme `InteriorFovDegrees` (~l.24).
