# Prompt 04 — Unreal : démarrage par requête de session

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : section « Client Unreal » du contrat, sauf souris, événements, HUD de pause et clavier (prompt 05). Préalable : `./tools/unreal/find-unreal.ps1` trouve Unreal ; sinon `Bloqué (information manquante : Unreal introuvable)`.
  - `RacingHostApi` : quatre exports nouveaux résolus ; `rg_api_version` différent de `RG_API_VERSION` → échec de chargement journalisé (existant, à vérifier).
  - `URacingHostSettings` et `DefaultGame.ini` : `VehicleId`, `StageId`, `UserDataDir` vides par défaut ; `CreateHost` (~41-88) : `-session=`, `-link=`, identifiants et dossier NULL quand ils sont vides, `owns_user_data`.
  - `ARacingGameMode::StartPlay` (~62-73) : `rg_session_resolve` d'abord (méthode `ResolveSession` du sous-système, mêmes options que `CreateHost`), puis carte du contrat ; `OpenLevel` si elle diffère ; contenu absent : aucun hôte, message à l'écran par `ARacingHud`.
  - Affichage après `StartHost` : mode et qualité du contrat ; `DefaultInput.ini` (~64-65).
  - Verrou refusé : message de `rg_last_error` à l'écran.
  - Test `RacingGame.Host.SessionPath` (modèle : `HostLifecycleTest.cpp`) ; `RacingGame.Host.Lifecycle` et `Alignment` passent leurs identifiants par les réglages (essais : dossier temporaire, `owns_user_data` 0).
  - Résultat attendu : `UnrealEditor.exe RacingGame.uproject -game` démarre la dernière partie du dossier Unreal ; avec `-session=`, celle du fichier ; les commandes viennent de Godot au premier lancement.
  - Comportements touchés : démarrage du client Unreal, dossier de ses réglages (`Saved/RacingHost` n'est plus lu), tests d'automatisation.
- Fichiers de départ : `src/RacingGame.Unreal/Source/RacingGame/RacingHostApi.h` et `.cpp` (~57-85), `RacingHostSubsystem.cpp` (~41-104), `RacingHostSettings.h` (~22-32), `RacingGameMode.cpp` (~62-73), `RacingHud.cpp`, `Tests/HostLifecycleTest.cpp`, `Config/DefaultGame.ini`, `DefaultEngine.ini` (~2-3), `DefaultInput.ini` (~64-65), `tools/unreal/import_content.py` (`build_map` ~91-93).
- Scénarios d'itération : `./tools/native/publish-host.ps1` puis `./tools/unreal/build.ps1` ; fin de prompt : `./tools/unreal/test.ps1`.
- Critère de sortie : build et tests Unreal verts (trois tests) ; commande de lancement manuel dans le compte rendu.
