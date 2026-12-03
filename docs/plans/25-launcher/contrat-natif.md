# Contrat — hôte natif et client Unreal

Lu par les prompts 15 et 16. Ajouté le 2026-12-03 (décision : le launcher lance aussi Unreal). Fichiers : `src/RacingGame.Host.Native/` (`RgHostOptions.cs`, `NativeHostOptions.cs`, `NativeHost.cs` ~25, `Exports.cs` `Create` ~20, `include/rg_host.h` ~31-46), `tools/native/publish-host.ps1` (liste des exports ~7-11), `src/RacingGame.Unreal/Source/RacingGame/` (`RacingHostSettings.h`, `RacingHostSubsystem.cpp` `CreateHost` ~42-75, `RacingHostApi.h/.cpp`, `Tests/HostLifecycleTest.cpp`).

## API C, version 2

- `RG_API_VERSION` passe à 2 (`rg_host.h`, `rg_api_version`).
- `rg_host_options` : champ ajouté **en fin de structure**, après `user` : `const char* session_path; /* NULL = vehicle_id et stage_id */`. Miroir `RgHostOptions.SessionPath` (`byte*`), `NativeHostOptions.SessionPath` (`string?`). Le contrôle `struct_size == sizeof` reste strict : un client compilé contre la version 1 reçoit `RG_E_ARGUMENT`.
- `session_path` non NULL : `SessionRequest.Load(session_path).ApplyTo(options)` après la construction des `HostOptions` ; `vehicle_id` et `stage_id` peuvent alors être NULL et sont ignorés. Fichier illisible ou version refusée → `RG_E_DATA`. `session_path` NULL : `vehicle_id` et `stage_id` requis, comme aujourd'hui.
- `user_data_dir` NULL → `HostPaths.UserDataDirectory(engine)` (n'est plus le dossier de Godot) ; commentaire de l'en-tête mis à jour.
- Verrou : `NativeHost.Create` prend `UserDataLock.TryAcquire(<dossier>)` et le libère dans `Dispose` ; déjà tenu → `RG_E_STATE`, message `réglages déjà utilisés par une autre partie : <dossier>`.
- Nouvel export `int32_t rg_host_render_quality(rg_host* h)` : `HostSettings.RenderQuality` du dossier de l'hôte (0 à 3, `HostRenderQuality`) ; poignée nulle → `RG_E_ARGUMENT`. Ajouté à la liste de `publish-host.ps1` (14 exports) et à `rg_host.h`.

## Client Unreal

- `URacingHostSettings::UserDataDir` : défaut vide ; vide → `user_data_dir` NULL (dossier `unreal` de l'hôte). Non vide → chemin résolu comme aujourd'hui.
- `CreateHost` : `FParse::Value(FCommandLine::Get(), TEXT("-session="), Path)` ; présent → `session_path` = chemin absolu UTF-8, `vehicle_id` et `stage_id` NULL. Absent → `DefaultGame.ini` comme aujourd'hui.
- Après `rg_host_create` réussi : `rg_host_render_quality` ≥ 0 → `Scalability::FQualityLevels` réglé par `SetFromSingleQualityLevel(niveau)` puis `Scalability::SetQualityLevels`. Échec → journal `Warning`, qualité inchangée.
- `RacingHostApi` charge le nouvel export comme les autres ; export absent (DLL version 1) → échec de chargement journalisé.

## Scénarios et tests

| Nom | Prompt | Vérifie |
|---|---|---|
| `natif : requête de session` (headless) | 15 | `session_path` → véhicule et spéciale de la requête (Mercedes-AMG GT3, Imola), `vehicle_id` NULL accepté ; version 2 du fichier → `-3` ; `user_data_dir` NULL avec `RACINGGAME_USERDATA` temporaire → sous-dossier `unreal` pour `engine` 1 ; second `rg_host_create` sur le même dossier → `-2`, réussi après `rg_host_destroy` ; `rg_host_render_quality` = valeur écrite par `SetRenderQuality` |
| `natif : en-tête à jour`, `natif : API C` (existants) | 15 | restent verts après le changement de structure |
| `RacingGame.Host.SessionPath` (automatisation Unreal) | 16 | `rg_host_create` avec `session_path` d'un fichier écrit par le test → informations de session sur le véhicule demandé |
