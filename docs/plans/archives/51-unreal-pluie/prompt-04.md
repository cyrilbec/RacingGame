# Prompt 04 — Émissions des pneus

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-effets.md](contrat-effets.md) (« Émissions des pneus »), [contrat-particules.md](contrat-particules.md).

- Objectif et périmètre : `ARacingTireEmissions` (fumée, vapeur, poussière, débris), matériaux générés, constantes de `VehicleTireEmissions.cs`. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleTireEmissions.cs` (l.20, l.140-142, référence), `rg_frame_view.h` (`rg_tire_emission_view` l.~115-123), `RacingParticlePool.h`.
- Scénarios d'itération : `build.ps1`, `build-materials.ps1`, `test.ps1`.
- Critère de sortie : build vert ; essai en jeu listé (blocage de roue au freinage : fumée ; herbe : poussière).
