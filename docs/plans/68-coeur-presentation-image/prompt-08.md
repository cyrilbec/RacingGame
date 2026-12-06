# Prompt 08 — CameraDirector : capot, arrière et caméras de rejeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-socle.md](contrat-socle.md), [contrat-vues.md](contrat-vues.md), [contrat-cas.md](contrat-cas.md).

- Objectif : `CameraDirector` (1) calcule les positions capot et arrière à partir de `SetBodyBounds` et des spécifications du véhicule (règles de `VehicleView`), (2) porte la logique des caméras de rejeu d'Unreal (choix du plan selon le temps, poursuite lissée, postes TV le long de la route) quand `HostOptions.ReplayCameras` est vrai, et écrit `view.Camera` (pose, champ, `ReplayShot`). Godot envoie sa boîte de carrosserie et perd `CalculateHoodCameraPosition` et `CalculateRearCameraPosition` ; option Godot `--replay-cams` lue par `RacingGameRoot` et passée à `HostOptions.ReplayCameras`.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleView.cs` (300-334), `RacingGameRoot.cs` (lecture des arguments ~404-428), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingReplayCameras.cpp` (27-146, 176-205) et `.h` (24-30), son test `Tests/` « RacingGame.Replay.Cameras » (cas à reprendre) ; `src/RacingGame.Host/GameHost.Tick.cs` (`FillCamera` ~130), `src/RacingGame.Frontend/Camera/CameraRig.cs` (~21), route : `rg_host_road_frame` côté hôte (grep `RoadFrame` dans `src/RacingGame.Host`).
- Le code Unreal ne change pas ici (plan 70). Ne pas modifier `FrontierePresentationScenarios.cs`.
- Scénarios d'itération : `RG_ONLY=équivalence caméras|équivalence caméra et rejeu|caméra libre|champs consommés|client factice` ; build du client Godot.
- Critère de sortie : scénarios verts, 0 octet par `Tick`. Essai en jeu à lister : vue capot et arrière sous Godot, rejeu avec `--replay-cams`.
