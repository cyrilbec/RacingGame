# Prompt 09 — Voiture, caméra et vitesse dans Unreal

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-unreal.md](contrat-unreal.md), [contrat-session-info.md](contrat-session-info.md).

- Objectif : `ARacingCarPawn` (voiture construite depuis `nodes.json`, pose de caisse et des roues, caméra, touches, focus) et `ARacingHud` (vitesse et tick). Test `RacingGame.Host.Alignment`.
- Fichiers de départ :
  - `src/RacingGame.Unreal/Source/RacingGame/` (prompt 08 : sous-système, mode de jeu) ;
  - `src/RacingGame.Host.Native/include/rg_frame_view.h` ; Acquis du prompt 04 : champs de pose de caisse, roues, caméra, vitesse ;
  - `src/RacingGame.Client/RacingGameRoot.Presentation.cs` et `src/RacingGame.Client/Vehicle/VehicleView.cs` : lecture seule, pour voir quels champs de `FrameView` Godot applique à la caisse, aux roues et à la caméra, et dans quel repère (local ou monde) ;
  - `Content/Imported/Vehicles/porsche_992_gt3_cup/nodes.json`, `Content/Imported/import-report.json` (prompt 07).
- Roues : les nœuds viennent de `rg_session_info.vehicle.wheels` (prompt 03). Appliquer exactement ce que fait `VehicleView` (mêmes champs, même composition de transformations), en repère Unreal. Aucune conversion d'axes écrite à la main : les valeurs publiées avec `engine = 1` sont déjà dans ce repère. Un écart de repère se corrige par la transformation racine de l'import (`import-report.json`).
- Caméra : la caméra publiée par l'hôte (`FrameView.Camera`), position, orientation et champ de vision, appliquée à un `UCameraComponent` détaché de la voiture.
- Scénarios d'itération : aucun ; boucle : `build.ps1`, puis `test.ps1` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie :
  - `RacingGame.Host.Lifecycle` et `RacingGame.Host.Alignment` en « Success » ;
  - écart maximal d'alignement des quatre roues noté.
- Essai en jeu (à demander à l'utilisateur dans le compte rendu) :
  - lancement par `UnrealEditor.exe <uproject> -game` ;
  - conduite au Moza : la voiture est posée sur la piste et avance dans la bonne direction ;
  - le poste de pilotage est du bon côté (pas de miroir) et les roues tournent et braquent dans le bon sens ;
  - caméra poursuite, vitesse affichée, retour de force et son.
- Acquis à proposer : champs de `FrameView` appliqués ; écart d'alignement ; images par seconde en `-game` (`stat fps`).
