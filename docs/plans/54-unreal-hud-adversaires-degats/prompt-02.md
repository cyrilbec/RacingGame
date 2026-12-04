# Prompt 02 — Adversaires

Modèle : Sonnet, thinking low.

Contrats à lire : [contrat-hud-adversaires-degats.md](contrat-hud-adversaires-degats.md) (« Adversaires »).

- Objectif et périmètre : import de plusieurs véhicules, `ARacingOpponentPawn`, création par le mode de jeu, forçage de capture `opponents`. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/OpponentVehicleView.cs` (chemin réel par recherche du nom de fichier), `RacingGameRoot.cs` (l.113-116, l.417-425) (références), `tools/unreal/import-content.ps1`, `import_content.py`, `RacingGameMode.cpp`, `RacingCarPawn.cpp` (modèle), `src/RacingGame.Host/SessionRequest.cs`, `tools/unreal/capture-track-render.ps1`.
- Scénarios d'itération : `import-content.ps1`, `build.ps1`, `test.ps1`, `capture-track-render.ps1 -Tag p02 -State sec` avec trois adversaires.
- Critère de sortie : contrôle à l'œil sur `depart` : adversaires visibles sur la grille, roues en place.
