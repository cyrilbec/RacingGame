# Prompt 15 — Hôte natif : requête de session, dossier Unreal, verrou

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-natif.md](contrat-natif.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : section « API C, version 2 » du contrat natif : `session_path` en fin de `rg_host_options`, `RG_API_VERSION` 2, `user_data_dir` NULL → `HostPaths.UserDataDirectory(engine)`, verrou pris à la création, export `rg_host_render_quality`. Tests d'abord : écrire « natif : requête de session » (tableau du contrat), le voir échouer, puis implémenter.
  - Résultat attendu : un client natif lancé avec `session_path` compose la session de la requête dans le dossier `unreal` ; deux hôtes sur le même dossier : le second refusé (`-2`).
  - Comportements touchés : `NativeHost.Create` (dossier par défaut ~25 : n'est plus celui de Godot), `RgHostOptions.ToManaged` (`vehicle_id`, `stage_id` facultatifs avec `session_path`), en-tête `rg_host.h` (écrit à la main ; `rg_frame_view.h` est généré, `--write-native-header`, non concerné). Le client Unreal n'est pas modifié ici (prompt 16) : il ne compile plus contre l'API 1, c'est attendu.
- Fichiers de départ : `src/RacingGame.Host.Native/RgHostOptions.cs`, `NativeHostOptions.cs`, `NativeHost.cs` (~25), `Exports.cs` (`Create` ~20), `include/rg_host.h` (~31-46), `tools/native/publish-host.ps1` (~7-11), `src/RacingGame.Physics.Headless/NativeHostScenarios.cs` (modèle `VerifySessionInfo` ~94), `Program.cs` (« natif » ~324-329).
- Scénarios d'itération : `RG_ONLY=natif|options : verrou|architecture` ; fin de prompt : mêmes scénarios, puis `./tools/native/publish-host.ps1` une fois (14 exports).
- Critère de sortie : « natif : » verts dont « natif : requête de session » ; DLL publiée avec 14 exports.
