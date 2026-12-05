# Prompt 04 — Dégâts à l'exécution

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-hud-adversaires-degats.md](contrat-hud-adversaires-degats.md) (« Dégâts », exécution).

- Objectif et périmètre : `URacingCarDamage`, pièces détachées cachées, forçages `damage` et `detach`. — essai en jeu
- Fichiers de départ : `RacingCarPawn.cpp`, `RacingHostSubsystem.h` (`GetVehicleVisual`), `rg_frame_view.h` (`rg_damage_view` l.~168-179), `RacingCapture.cpp`, `src/clients/RacingGame.Client.Godot/Vehicle/VehicleDamageVisualizer.cs` (référence).
- Scénarios d'itération : `build.ps1`, `test.ps1`, `capture-track-render.ps1 -Tag p04 -Views car -State sec` avec `damage` 1 et `detach` 1.
- Critère de sortie : contrôle à l'œil sur `avant34` et `arriere34` : carrosserie enfoncée, lame et aileron absents.
