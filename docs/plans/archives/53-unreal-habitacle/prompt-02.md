# Prompt 02 — Rétroviseurs

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-habitacle.md](contrat-habitacle.md) (« Rétroviseurs »).

- Objectif et périmètre : `URacingMirrors`, `M_RgMirror`, modes miroir et caméra, réglages par préréglage. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleMirrors.cs` (référence), `RacingCarPawn.cpp` (`LoadNodes`, `Present`), `RacingHostSubsystem.h` (`GetVehicleVisual`), `RacingRenderQuality.cpp`, `tools/unreal/build_materials.py`.
- Scénarios d'itération : `build.ps1`, `build-materials.ps1`, `capture-track-render.ps1 -Tag p02 -Views car -State sec -Quality Haut`.
- Critère de sortie : contrôle à l'œil sur `retro` et `cockpit` : piste et ciel visibles dans les miroirs, non inversés à tort (panneaux lisibles à l'envers comme dans un vrai miroir) ; `gpu_ms` avec et sans rétroviseurs dans les Acquis.
