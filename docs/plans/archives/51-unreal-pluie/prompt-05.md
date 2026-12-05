# Prompt 05 — Balais d'essuie-glace

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-effets.md](contrat-effets.md) (« Balais »).

- Objectif et périmètre : rotation et levée des lames depuis `rg_wipers_view` et `rg_vehicle_visual_info.wipers` (API version 4, plan 50). — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleWiper.cs` (`ApplyView`, référence), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingCarPawn.cpp` (`LoadNodes`, `Present`), `RacingHostSubsystem.h` (`GetVehicleVisual`).
- Scénarios d'itération : `build.ps1`, `test.ps1`, `capture-track-render.ps1 -Tag p05 -Views car -State pluie` à deux instants (ajouter `viewFrames` différents, ou deux passages).
- Critère de sortie : contrôle à l'œil sur `avant34` : lames à deux angles différents entre les deux captures.
