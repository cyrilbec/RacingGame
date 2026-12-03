# Prompt 21 — API C version 2

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-natif.md](contrat-natif.md), [contrat-session.md](contrat-session.md), [contrat-lien.md](contrat-lien.md), [contrat-entrees.md](contrat-entrees.md).

- Objectif et périmètre : section « API C, version 2 » du contrat natif : structure finale de `rg_host_options` (`session_path`, `link_name` en fin ; `focused` → `reserved1` ; `is_key_down` retiré), `RG_API_VERSION` 2, `user_data_dir` NULL → `HostPaths.UserDataDirectory(engine)`, verrou à la création, exports retirés et ajoutés, `QuitRequested` dans l'en-tête, `NativeHost` réduit à des `HostOptions`. Tests d'abord : « natif : requête de session » et « natif : lien » (tableau du contrat), vus rouges, puis implémentation.
  - Le client Unreal n'est pas modifié ici (prompt 22) : il ne compile plus contre l'API 1, c'est attendu.
  - `rg_host.h` est écrit à la main ; `rg_frame_view.h` est généré (`--write-native-header`).
- Fichiers de départ : `src/RacingGame.Host.Native/RgHostOptions.cs`, `NativeHostOptions.cs`, `NativeHost.cs` (~25-48), `Exports.cs` (`Create` ~20, ~89-94), `include/rg_host.h`, `include/rg_keys.h`, `tools/native/publish-host.ps1` (~7-11), `src/RacingGame.Physics.Headless/NativeHostScenarios.cs` (modèle `VerifySessionInfo` ~94), `Program.cs` (« natif »).
- Ne pas modifier les scénarios existants ni leurs valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=natif|options : verrou|lien|architecture` ; fin de prompt : mêmes scénarios, puis `./tools/native/publish-host.ps1` une fois.
- Critère de sortie : « natif : » verts ; DLL publiée avec la liste d'exports du contrat.
