# Contrat — hôte natif et client Unreal

Lu par les prompts 21 et 22. Fichiers : `src/RacingGame.Host.Native/` (`RgHostOptions.cs`, `NativeHostOptions.cs`, `NativeHost.cs` ~25-48, `NativeKeys.cs`, `Exports.cs` `Create` ~20, `SetFocused` ~89-94, `include/rg_host.h`, `include/rg_keys.h`), `tools/native/publish-host.ps1` (liste des exports ~7-11), `src/RacingGame.Unreal/Source/RacingGame/` (`RacingHostSettings.h`, `RacingHostSubsystem.cpp` `CreateHost` ~42-75, `RacingHostApi.h/.cpp`, `RacingKeyboard.cpp/.h`, `Tests/`).

## API C, version 2

- `RG_API_VERSION` passe à 2 (`rg_host.h`, `rg_api_version`). Le contrôle `struct_size == sizeof` reste strict : un client compilé contre la version 1 reçoit `RG_E_ARGUMENT`.
- `rg_host_options`, ordre final : `struct_size`, `content_root`, `user_data_dir`, `vehicle_id`, `stage_id`, `replay_path`, `window_handle`, `engine`, `audio`, `reserved0`, `reserved1`, `log`, `user`, `session_path`, `link_name`. Retirés : `focused` (remplacé par `reserved1`, même taille), `is_key_down`. Miroirs `RgHostOptions` (`byte*`) et `NativeHostOptions` (`string?`).
- `session_path` non NULL : `SessionRequest.Load(session_path).ApplyTo(options)` après la construction des `HostOptions` ; `vehicle_id` et `stage_id` peuvent être NULL et sont ignorés. Fichier illisible ou version refusée → `RG_E_DATA`. `session_path` NULL : `vehicle_id` et `stage_id` requis, comme aujourd'hui.
- `link_name` → `HostOptions.LinkName` (contrat-lien.md) ; NULL → mode autonome.
- `user_data_dir` NULL → `HostPaths.UserDataDirectory(engine)` (n'est plus le dossier de Godot) ; commentaire de l'en-tête mis à jour.
- `audio` non nul → `HostOptions.Audio = HostAudio.Fmod` (composé par `Host`, prompt 12) : `NativeHost` ne crée plus `FmodCoreAudioBackend` et ne référence plus `Audio.Fmod`, `Controls`, `Controls.DirectInput` ; il ne passe plus de `ControlsServiceOptions` (devenu interne) : seulement des `HostOptions`.
- Verrou : `NativeHost.Create` ouvre le catalogue propriétaire (`UserDataLock`) et le libère dans `Dispose` ; déjà tenu → `RG_E_STATE`, message `réglages déjà utilisés par une autre partie : <dossier>`.
- Exports retirés : `rg_host_notify_key`, `rg_host_set_focused` (l'hôte lit clavier et focus, contrat-entrees.md). Exports ajoutés : `int32_t rg_host_render_quality(rg_host* h)` (`HostSettings.RenderQuality`, 0 à 3) et `int32_t rg_host_display_mode(rg_host* h)` (`HostSettings.DisplayMode`, 0 fenêtré, 1 plein écran sans bordure) ; poignée nulle → `RG_E_ARGUMENT`. Liste de `publish-host.ps1` et `rg_host.h` mises à jour.
- `rg_keys.h` reste (codes des liaisons affichées), sans les fonctions retirées. `HostEventKind.QuitRequested` (4) ajouté à l'énumération des événements de l'en-tête.

## Client Unreal

- `URacingHostSettings::UserDataDir` : défaut vide → `user_data_dir` NULL. Non vide → chemin résolu comme aujourd'hui.
- `CreateHost` : `FParse::Value(FCommandLine::Get(), TEXT("-session="), Path)` et `TEXT("-link=")` ; présents → `session_path`, `link_name` (UTF-8, chemin absolu pour la session), `vehicle_id` et `stage_id` NULL. `-session=` absent → dernière partie : `session_path` = `<dossier unreal>/session-request.json` s'il existe, sinon `DefaultGame.ini` comme aujourd'hui.
- Après `rg_host_create` réussi : `rg_host_render_quality` ≥ 0 → `Scalability::SetQualityLevels` (`SetFromSingleQualityLevel`) ; `rg_host_display_mode` → `UGameUserSettings::SetFullscreenMode(EWindowMode::Windowed | WindowedFullscreen)` puis `ApplySettings(false)`. Échec → journal `Warning`.
- Événement `QuitRequested` → `FGenericPlatformMisc::RequestExit(false)`.
- Suppression de `RacingKeyboard.cpp/.h` et de tout appel à `rg_host_notify_key`, `rg_host_set_focused` ; `DefaultInput.ini` : `bAltEnterTogglesFullscreen` et `bF11TogglesFullscreen` à `False` (le mode vient de l'hôte).
- `RacingHostApi` charge les nouveaux exports ; export absent (DLL version 1) → échec de chargement journalisé.

## Scénarios et tests

| Nom | Vert au prompt | Vérifie |
|---|---|---|
| `natif : requête de session` (headless) | 21 | `session_path` → véhicule et spéciale de la requête (Mercedes-AMG GT3, Imola), `vehicle_id` NULL accepté ; version 2 du fichier → `-3` ; `user_data_dir` NULL avec `RACINGGAME_USERDATA` temporaire → sous-dossier `unreal` ; second `rg_host_create` sur le même dossier → `-2`, réussi après `rg_host_destroy` ; `rg_host_render_quality` et `rg_host_display_mode` = valeurs écrites |
| `natif : lien` (headless) | 21 | `link_name` d'un `LauncherLink` créé par le scénario → `hello` reçu avec `engine` = `unreal` |
| `natif : en-tête à jour`, `natif : API C` (existants) | 21 | verts après le changement de structure ; exports retirés absents |
| `RacingGame.Host.SessionPath` (automatisation Unreal) | 22 | `rg_host_create` avec `session_path` d'un fichier écrit par le test → informations de session sur le véhicule demandé |
