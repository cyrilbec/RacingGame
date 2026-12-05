# Prompt 02 — Liaison Unreal de la version 4 et vues de la voiture

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-api-v4.md](contrat-api-v4.md) (« Liaison Unreal »), [contrat-carrosserie.md](contrat-carrosserie.md) (« Vues de capture »).

- Objectif et périmètre : pointeur `VehicleVisual` et `GetVehicleVisual` ; vues `car` dans `ARacingCaptureDirector` ; `tools/unreal/capture_car_views.json` ; paramètre `-Views` ; forçages `discC` et `dirt` lus dans la tâche (appliqués au prompt 06).
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHostApi.h/.cpp`, `RacingHostSubsystem.h/.cpp`, `RacingCapture.h` (`ComputePose` l.27, champs l.56-69), `RacingCapture.cpp` (lecture JSON l.73-96), `tools/unreal/capture-track-render.ps1`.
- Scénarios d'itération : `publish-host.ps1`, `build.ps1`, `test.ps1`, `capture-track-render.ps1 -Tag p02 -Views car -State sec`.
- Critère de sortie : build et tests verts ; cinq vues de voiture capturées, voiture cadrée et entière dans `avant34`, `profil`, `arriere34` (contrôle à l'œil).
