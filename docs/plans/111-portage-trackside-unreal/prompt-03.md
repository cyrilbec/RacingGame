# Prompt 03 — Export natif, en-tête, version d'API

Modèle : Haiku, thinking medium (plomberie guidée par un contrat précis, plusieurs fichiers).

Contrats à lire : [contrat-trackside.md](contrat-trackside.md).

- Objectif : implémenter l'export décrit par le contrat, le faire passer le scénario du prompt 02, et mettre à jour les listes codées en dur.
- Fichiers de départ :
  - `src/RacingGame.Host.Contract/IGameSession.cs:110` : ajouter la propriété avec `[NativeExport("rg_host_trackside_bindings")]`, sur le modèle de `TracksideObjects`.
  - `src/RacingGame.Host.Native/Exports.Trackside.cs:9-17` : ajouter l'export `[UnmanagedCallersOnly(EntryPoint = "rg_host_trackside_bindings", ...)]` qui copie la table depuis `host.Host` (buffer à ajouter dans `src/RacingGame.Host/HostBuffers.cs:29`, rempli dans `GameHost.Compose.cs:343`).
  - `src/RacingGame.Host.Native/include/rg_host.h` : généré, ne pas éditer à la main ; régénérer par le build.
  - Version : `RG_API_VERSION` (`rg_host.h:15`) passe à 25 ; `Exports.cs:15` renvoie la constante.
  - `tools/native/publish-host.ps1:8` : ajouter `rg_host_trackside_bindings` à `$expectedExports` (60) et mettre à jour l'en-tête (ligne 1, « 60 exports », « API 25 »).
  - `src/RacingGame.Physics.Headless/NativeHostScenarios.Api2.cs` : `:299` 59 → 60, `:291` commentaire, `:315` 59 → 60, `:239` et `:602` 24 → 25, et ajouter le nom à la liste `:312`.
- Ne pas modifier les seuils. Ne pas toucher au client Unreal ni Godot (prompts 04 et suivants).
- Validation : `dotnet build src/RacingGame.Host.Native -c Release --no-restore --nologo -p:UseSharedCompilation=false`, puis `RG_ONLY=bordpiste : table de liaison` (doit passer), puis `RG_ONLY=natif` pour les contrôles d'exports.
- Critère de sortie : le scénario du prompt 02 passe, les contrôles natifs passent, la parité RG1003/RG1004 est verte. Commit `feat(plan 111): export rg_host_trackside_bindings`.
