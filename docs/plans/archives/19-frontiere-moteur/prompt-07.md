# Prompt 07 — CameraRig sans moteur

Modèle : Sonnet, thinking medium

- Objectif et périmètre : extraire la logique de `ChaseCamera` dans `src/RacingGame.Frontend/Camera/CameraRig.cs` (`public sealed class CameraRig`) : cycle des vues, décalage de poursuite, lissage du regard, visée des rétroviseurs, sélection de FOV. La logique de la caméra libre (`FreeCameraRig`, déjà dans `RacingGame.Controls`) est appelée par `CameraRig`, pas recopiée. Entrées : pose ISO de la caisse et de la tête pilote, `dt`, commandes de vue, réglages (`VehicleUserSettings`). Sortie : `CameraPose` (`readonly record struct CameraPose(Vector3 PositionIso, Quaternion RotationIso, float FovDegrees)`) en ISO. `ChaseCamera` ne garde que la lecture des nœuds, la conversion par `CoordinateConverter` et l'écriture du `Camera3D`.
- Fichiers de départ : `src/RacingGame.Client/Gameplay/ChaseCamera.cs`, `ChaseCamera.Free.cs` ; `RacingGameRoot.ApplyCameraSettings` (~421).
- Transcription fidèle : mêmes formules et même ordre d'opérations, types `Godot.Vector3/Basis/Transform3D` remplacés par `System.Numerics` dans le repère ISO (convertir à l'entrée et à la sortie, pas au milieu). Les `Lerp`/`Slerp` Godot sont remplacés par leurs équivalents `System.Numerics` ; noter chaque cas où le résultat peut différer au-delà de 1e-6.
- Tests d'abord : scénario « frontend : caméra » (`src/RacingGame.Physics.Headless/CameraRigScenarios.cs`). Il vérifie :
  - l'ordre du cycle des vues, retour à la première ;
  - la convergence du lissage : écart < 1 % après 2 s à 60 images/s pour une caisse en ligne droite à 30 m/s ;
  - une caméra de poursuite derrière la caisse (X ISO relatif < 0) et au-dessus (Z > 0) ;
  - le FOV de chaque vue égal au réglage ;
  - 0 octet alloué par `Update` après chauffe.
- Scénarios d'itération : `RG_ONLY=frontend : caméra` ; fin de prompt : headless complet.
- Critère de sortie : scénario vert, `ChaseCamera*.cs` sans calcul de pose (lecture, conversion, écriture). — essai en jeu au prompt 16 : chaque vue identique à `main`.
