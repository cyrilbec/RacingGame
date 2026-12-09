# Prompt 04 — Branchement dans l'hôte et les clients

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-postes.md](contrat-postes.md), [contrat-plans.md](contrat-plans.md).

- Objectif : `CameraDirector` utilise `ReplayTrack`, `ReplayPostPlanner`, `ReplayEditor` et `ReplayShotPoses` dès qu'il y a au moins un poste ; sinon, code actuel inchangé. Supprimer `TvPostLocation`, `ActiveTvPost` et `TvSpacingMeters` si plus rien ne les lit.
- Fichiers de départ : `src/RacingGame.Host/Presentation/CameraDirector.cs` (`ConfigureRoad` l.45, `Publish` l.82) ; `src/RacingGame.Host/GameHost.Compose.cs` (appel ~l.98) ; `src/RacingGame.Host/GameHost.cs` (`GroundHeightIsoAt` ~l.486, `Terrain` affecté ~l.103 : appeler `ConfigureRoad` après) ; `src/RacingGame.Host.Contract/FrameView.Camera.cs` (commentaire de `ReplayShot` : 0 à 6).
- Entrée du montage : `view.Replay.SimulationSeconds`, station la plus proche, `view.Dynamics.Motion.SpecificForce.Z` (9,81 si `IsValid == 0`). `Chase` et `Onboard` gardent leur code ; `Helicopter` prend le cap lissé `_chaseYaw`. `Reset` réinitialise l'éditeur.
- Unreal : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingReplayCameras.cpp` l.23, la coupe sur changement de position vaut pour les plans 1 et 4. Godot : rien (`ShowsInterior` n'accepte que 0 et 3).
- Contrat modifié : régénérer l'en-tête (`dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`).
- Ajouter un scénario « replay tv : hôte » : `CameraDirector` configuré sur une droite de 600 m publie les plans 5, 1, 3, 1 aux instants du cas de référence.
- Scénarios d'itération : `RG_ONLY=replay tv|équivalence caméra`.
- Critère de sortie : ces contrôles passent. Essai en jeu : replay avec `--replay-cams` (Godot) et `-rgreplaycams=1` (Unreal) : six plans vus, voiture toujours cadrée.
