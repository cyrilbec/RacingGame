# Contrat — portage Unreal par fonction

Lu par les prompts 03 à 10 ; données ajoutées par le complément v17 : [contrat-complement.md](contrat-complement.md). Chemins Godot sous `src/clients/RacingGame.Client.Godot/`, Unreal sous `src/clients/RacingGame.Client.Unreal/Source/RacingGame/`. Matériaux Unreal générés en texte par `tools/unreal/*.py` (`build-materials.ps1`), jamais commités sous `Content/`.

| Fonction | Godot (lignes ~) | Données | Cible Unreal |
|---|---|---|---|
| Télémétrie FFB et graphe | `Gameplay/FfbTelemetryHud.cs` 11-142, `Gameplay/ForceFeedbackGraph.cs` 39-95 | `view.ffb`, `rg_host_copy_ffb_telemetry` | `RacingHud.cpp` (panneau et courbes Canvas) |
| Vue des suspensions | `Gameplay/SuspensionHubView.cs` 15-207 | `view.dynamics.hub`, `view.wheels` | `RacingHud.cpp` |
| Libellés du rejeu | `Gameplay/ReplayController.cs` (affichage) | `view.hud.replay_*` (plan 68) | `RacingHud.cpp` |
| Écrans `amg`, `generic` | `Vehicle/AmgDashboardScreen.cs` 16-157, `GenericDashboardScreen.cs` 11-134 (tracé seul) | `view.dash_screen` (plan 68) | `RacingDashboardLayouts.cpp` |
| Déformation des pneus | `Vehicle/VehicleTireDeformation.cs` 20-313, `Vehicle/TireDeformation.gdshader` | `view.tyres.shapes` (`rg_tire_shapes4`, `rim_radius_meters`), `rg_host_set_tire_geometry` (v17) | matériau à déplacement de sommets (`tools/unreal/rg_car_materials.py`), paramètres posés par `RacingCarPawn` ; interrupteur d'effet |
| Porte-clés | `Vehicle/VehicleKeychain.cs` 14-145 | `view.keychain` (dont `length_meters`, v17) ; modèle importé au prompt 13 | composant de `RacingCarSoftParts` |
| Herbe écrasée, ornières, bas-côtés | `Track/GrassDamageField.cs`, `Track/SoilRutField.cs`, `Track/VergeField.cs`, `GrassGround.gdshader`, `SoilGround.gdshader`, `Verge.gdshaderinc` | textures du sol (nouveaux `kind`), carte des bas-côtés de la description (plan 69) | `RacingGrass.cpp`, `M_RgGrassBlade`, `M_RgGroundSimple` (`rg_grass.py`, `rg_ground_materials.py`) |
| Bord de piste | `Track/TracksideField.cs` 51-348, `TracksideFlag.cs`, `TracksideSway.cs` | `trackside` de la description (import) | `rg_vegetation_import.py` ou script d'import dédié, acteur instancié |
| Débris et billes | `Track/RoadScatter.cs` 17-450 | canaux de la texture de gomme, `ScatterHash` (description) | `RacingRoadTextures.cpp` + instances |
| Rubans (regards, passages piétons, joints) | `Track/RoadRibbons.cs`, `RoadRibbons.gdshader` | `ribbons` de la description (import) | `RacingRoadSurface.cpp` |
| Abri de pluie | `Gameplay/RainParticles.cs` 112-121 (retiré au prompt 02) | `view.weather_fx.camera_sheltered01` | `RacingRain.cpp` |
| Tête et torse, mouvements de vue, rétroviseurs | `Vehicle/VehicleDriverMotion.cs`, `Vehicle/VehicleMirrors.cs` 77-81 | `view.driver`, `view.view` | `RacingCarSoftParts.cpp`, `RacingCarPawn.cpp`, `RacingMirrors.cpp` |
| Adversaires : surface, dégâts | `Vehicle/OpponentVehicleView.cs` 107-134 | `view.opponent_extras` | `RacingOpponentPawn.cpp`, `RacingCarSurface.cpp`, `RacingCarDamage.cpp` |
