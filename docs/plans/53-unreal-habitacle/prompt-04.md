# Prompt 04 — Harnais et filet

Modèle : Sonnet, thinking low.

Contrats à lire : [contrat-habitacle.md](contrat-habitacle.md) (« Harnais et filet »).

- Objectif et périmètre : portage de `VehicleHarness.cs` et `VehicleWindowNet.cs` sur les nœuds de l'API version 4. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleHarness.cs`, `VehicleWindowNet.cs`, `VehicleView.cs` (l.80, l.172-173) (références), `RacingCarPawn.cpp`.
- Scénarios d'itération : `build.ps1`, `test.ps1` (test des fonctions pures portées, valeurs calculées depuis les formules de Godot et écrites d'abord).
- Critère de sortie : tests verts ; essai en jeu listé (freinage fort : harnais et filet bougent).
