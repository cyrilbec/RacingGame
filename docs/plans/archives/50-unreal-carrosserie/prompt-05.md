# Prompt 05 — État de surface : saleté, mouillé, poussière, incandescence

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-carrosserie.md](contrat-carrosserie.md) (« État de surface »).

- Objectif et périmètre : écrire d'abord le test `RacingGame.Car.Surface` avec ses valeurs attendues (calculées depuis les formules de Godot), puis `FRacingCarSurfaceState` ; instances dynamiques des matériaux de la voiture dans `ARacingCarPawn` (un disque par roue) ; forçages `discC` et `dirt` de la capture. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleSurfaceState.cs` (l.65-113, l.152-164, référence), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingCarPawn.cpp` (`LoadNodes` l.51-93, `Present` l.~300-365), `RacingCapture.cpp`.
- Scénarios d'itération : `build.ps1`, `test.ps1`, `capture-track-render.ps1 -Tag p05 -Views car -State sec` avec `discC` 900 et `dirt` 0,7.
- Critère de sortie : test vert ; contrôle à l'œil : disques orange vif sur `roue`, carrosserie salie sur `arriere34`.
