# Prompt 12 — Caméra et rejeu : état publié

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : remplir `Camera` (complet) et `Replay` ; le client ne lit plus `CameraRig`, `Replay`, `Presented`.
  - Tests d'abord : « frontière : équivalence caméra et rejeu » : pour chaque vue (poursuite, capot, intérieure, libre), `Camera` égale les valeurs lues aujourd'hui sur `CameraRig` (`ViewIndex`, `View`, `FovDegrees`, `InteriorFovDegrees`, `Seat`, `FreeActive`, `IsLookingBack`, `LookYawRadians`, `SideMirrorsIso` convertis, `HeadOffsetIso`, `HeadPitchDownRadians`, `HeadRollLeftRadians`) ; `Replay` égale le statut lu par `ReplayController` (~115).
  - L'hôte garde `CameraRig` et le publie dans `CameraView` à chaque `Tick`. Les commandes de caméra (`ToggleView`, `ResetPresentation`, entrée caméra libre, pose de l'observateur, ancrages) sont ajoutées au prompt 13 ; ici le client garde un raccord minimal listé au cliquet pour ses appels d'écriture, sans lecture.
  - Migrer `ChaseCamera.cs` (~15-91 : lit `view.Camera`) et `ChaseCamera.Free.cs` (lectures), `VehicleMirrors.cs` (~305, lit les rétroviseurs publiés), `ReplayController.cs` (~115-127, lectures), `RacingGameRoot.cs` (~186, 255-276 : `Presented`, `AttemptChanged` devient la comparaison de `AttemptId`).
- Fichiers de départ : `src/RacingGame.Client/Gameplay/ChaseCamera.cs`, `ChaseCamera.Free.cs`, `src/RacingGame.Client/Vehicle/VehicleMirrors.cs`, `src/RacingGame.Client/Gameplay/ReplayController.cs`, `src/RacingGame.Frontend/Camera/CameraRig.cs` (~21), `src/RacingGame.Host/GameHost.Tick.cs`.
- Cliquet : retirer les lignes des fichiers migrés quand ils n'ont plus que des écritures par `HostCommands` (prompt 13 les termine).
- Scénarios d'itération : `RG_ONLY=frontière|host|caméra` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, empreinte inchangée ; plus aucune lecture de `Presented` dans le client (grep), essai en jeu conforme.
- Essai en jeu intermédiaire : après le headless vert, terminer par `Bloqué (information manquante)` avec la question à l'utilisateur : « essai en jeu, voiture et circuit par défaut, comparé à `main` : HUD pneus et tableau de bord, chaque vue caméra et rétroviseurs, pluie (ciel, essuie-glaces, piste mouillée), gomme et traces, dégâts, rejeu depuis le menu — conforme ? ». Sur la réponse « conforme », marquer `Fait` ; sinon, corriger dans ce prompt.

