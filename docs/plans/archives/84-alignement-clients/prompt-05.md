# Prompt 05 — Unreal : caméra libre

Modèle : Sonnet, thinking medium

- Objectif : Unreal pilote la caméra libre de l'hôte comme Godot. Le client envoie les opérations et capture la souris quand l'hôte le demande ; l'hôte calcule la pose, que `ApplyCamera` applique déjà. Le client ne calcule aucune pose.
- Référence à reproduire : Godot `src/clients/RacingGame.Client.Godot/Gameplay/ChaseCamera.Free.cs` (`FreeCameraDragging` ~18, `ToggleFreeCamera` ~30, `SendFreeInput` ~36, `ResetFreeCamera` ~39) et `ChaseCamera.cs` (`Send` ~42, `SetFreeCamera(new FreeCameraCommand(Op))`). Contrat : `src/RacingGame.Host.Contract/HostCommandData.cs` (`FreeCameraOp` ~9, `FreeCameraCommand` ~36) ; C : `rg_host.h` ~544-546. Hôte (lecture seule) : `src/RacingGame.Host/InputRouter.cs` (`OnKey` ~28, `OnPointer` ~53, `SetFreeInput` ~97).
- Fichiers Unreal : `RacingHostApi.h/.cpp` (lier `rg_host_set_free_camera` et `rg_host_free_camera_dragging`), `RacingHostSubsystem.h/.cpp` (enveloppes), `RacingCarPawn.cpp` (`TickHost` ~1049/1088, souris ~1070-1077, `ApplyCamera` ~986 : afficher l'intérieur selon `view.camera` comme `ShowsInterior` de Godot).
- Aucune touche décidée dans le client : touches et clics passent par `rg_host_notify_key` / `rg_host_notify_pointer`, comme aujourd'hui.
- `rg_host_replay_command` : si la couverture le liste « prompt 05 », reproduire l'usage de Godot (`Gameplay/ReplayController.cs`, `host.Commands.Replay`) dans le HUD de rejeu Unreal, sinon ne rien faire.
- Retirer les entrées « prompt 05 » de `NotRead["Unreal"]` et `Derogation["Unreal"]`.
- Scénarios d'itération : `RG_ONLY=frontière : champs consommés|frontière : couverture du contrat|frontière : caméra`.
- Critère de sortie : les scénarios passent ; `./tools/unreal/build.ps1` réussit (Unreal absent : `AVERT`). Essai en jeu à lister : bascule de la caméra libre, vol, zoom, regard à la souris, sortie.
