# Prompt 01 — Scénarios « options : » et surfaces vides

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : tests d'abord. Déclarer dans `RacingGame.Host` les types publics des deux contrats (`IOptionCatalog`, `OptionCatalog`, types d'options, `HostRenderQuality`, `HostDisplayMode`, `HostPaths`, `UserDataMigration`, `SessionRequest`, `UserDataLock`, `HostUserData`, `EngineLaunch`, `EngineSession`, `GameHost.Options`, `HostOptions.OwnsUserData`), corps `throw new NotImplementedException()`, énumérations et constantes complètes. `HostControls` : classe déclarée vide ici (surface au prompt 02). Écrire `src/RacingGame.Physics.Headless/OptionsScenarios.cs` (classe statique, `Verify`, enregistrée dans `Program.cs` comme `ArchitectureScenarios`) d'après les tableaux « Scénarios » des deux contrats.
  - Références de `requête de session` : relevé jetable (non commité) du chemin actuel du menu (`StartStage` → `HostOptions`) pour la voiture et la spéciale par défaut, valeurs figées en constantes.
  - Dossiers temporaires sous `Path.GetTempPath()` (`RACINGGAME_USERDATA` pointé dessus), supprimés en fin de scénario ; aucun accès à `%APPDATA%`.
  - `réglage au volant` : écrit ici, vert au prompt 12.
  - `tools/rg-only-map.txt` : avant `src/RacingGame.Host/**`, lignes `src/RacingGame.Host/Options/**` et `src/RacingGame.Host/Session/**` → `options :|frontière|architecture`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Program.cs` (« architecture » ~299, « natif » ~326), `ArchitectureScenarios.cs` (modèle), `GameHostScenarios.cs` (modèle d'hôte headless), `src/RacingGame.Host/HostContent.cs` (~7, ~55), `HostOptions.cs` (~53-102), `HostSettings.cs`.
- Scénarios d'itération : `RG_ONLY=options|frontière|architecture` (« options : » rouges par `NotImplementedException`, les autres verts).
- Critère de sortie : build vert, « options : » rouges pour cette seule raison, empreinte inchangée.
