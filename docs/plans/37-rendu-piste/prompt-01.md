# Prompt 01 — Outil de capture de piste et référence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-capture-piste.md](contrat-capture-piste.md).

- Objectif : créer l'outil qui produit les planches avant/après de tout le plan, puis la référence `00-reference`. Aucun changement de rendu.
- Fichiers de départ :
  - modèles : `tools/capture-car-render.ps1` et `tools/capture_car_render.gd`. Copier leur mise en page sans les modifier ;
  - `tools/verify_imola_stage.gd` : choix du circuit, `--imola` ;
  - `tools/verify_wet_track.gd` et `src/RacingGame.Client/Track/WetTrackVerifier.cs` : eau forcée ;
  - `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs` : sélection du circuit et de la voiture ;
  - `src/RacingGame.Client/RacingGameRoot.cs` : `_host.Info.Stage` (~94) et `_camera` (~254) ;
  - `src/RacingGame.Client/Gameplay/ChaseCamera.Free.cs` : `DebugFreePresent`.
- À produire :
  - `tools/capture-track-render.ps1`, `tools/capture_track_render.gd` et `tools/capture_track_views.json` ;
  - `RacingGameRoot.RoadViewForVerification(...)`.
  - Le script appelle `SetRenderDebugForVerification`, `SetHeatHazeForVerification` et `RenderQualitySettings` seulement s'ils existent (`has_method`, ou présence de la classe), pour servir sans changement aux prompts suivants.
- Réglage des vues : lancer une capture, regarder les PNG (outil Read), puis corriger `capture_track_views.json`.
  - Le décalage positif doit aller à gauche ; chaque vue doit montrer la route.
  - Choisir `vibreur` (un vibreur net au premier plan) et, pour Sebring, `pont`. Si aucun pont n'est trouvé en trois essais, laisser `pont` absent et le signaler.
- Référence : `./tools/capture-track-render.ps1 -Tag 00-reference`, puis `-Tag 00-reference-ultra` (identique tant que la qualité n'existe pas : c'est la base des comparaisons Ultra).
- Scénarios d'itération : aucun (outil Godot). Fin de prompt : validation de `AGENTS.md` (le diff ne touche que le client et les outils).
- Critère de sortie :
  - toutes les vues des deux états sur Imola, et sur Sebring si le circuit est présent ;
  - aucune erreur de shader ou de script ;
  - `gpu.txt` rempli ;
  - une planche de test (`-Tag 00-test -Compare 00-reference`) composée sans erreur, puis supprimée.
- Acquis à proposer :
  - stations retenues pour `vibreur` et `pont` ;
  - `gpu_ms` de référence en Haut ;
  - Sebring présent ou non.
