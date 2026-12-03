# Prompt 03 — Scénarios « options : » et surfaces vides

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : tests d'abord. Déclarer dans `RacingGame.Host` les types publics des deux contrats (dont `HostRenderQuality`, `HostDisplayMode`, `HostPaths`, `UserDataMigration`, `SessionRequest`, `UserDataLock`, `EngineLaunch`, `OptionCatalog` avec `TryTakeOwnership`, `ReleaseOwnership`, `ApplyImmediate`), corps `throw new NotImplementedException()`, énumérations et constantes complètes ; écrire `src/RacingGame.Physics.Headless/OptionsScenarios.cs` (classe statique, `Verify`, enregistrée dans `Program.cs` comme `ArchitectureScenarios`).
  - Préfixe « options : ». `catalogue` : ids uniques dans l'ordre du contrat, groupes (dont `ffb`), cohérence `Kind`/bornes/`Choices`, défauts égaux aux constantes citées. `écriture` (dossier temporaire) : `Set` puis réouverture = même valeur ; hors bornes → `Clamped` ; choix ou id inconnu, option cachée → `Rejected` ; visibilité de `weather.intensity` et `weather.seed` ; `ReadOnly` quand un autre détient le verrou. `équivalence magasins` : valeur relue par le magasin source = valeur écrite. Plus les scénarios du tableau de `contrat-session.md`, dont `verrou passé`.
  - Références de `requête de session` : relevé jetable (non commité) du chemin actuel du menu (`StartStage` → `HostOptions`) pour la voiture et la spéciale par défaut, valeurs figées en constantes.
  - Dossiers temporaires sous `Path.GetTempPath()` (`RACINGGAME_USERDATA` pointé dessus), supprimés en fin de scénario ; aucun accès à `%APPDATA%`.
  - `tools/rg-only-map.txt` : avant `src/RacingGame.Host/**`, lignes `src/RacingGame.Host/Options/**` et `src/RacingGame.Host/Session/**` → `options :|frontière|architecture`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Program.cs` (« architecture » ~299), `ArchitectureScenarios.cs` (modèle), `src/RacingGame.Host/HostContent.cs` (`HostEngine` ~7, `DirectoryHostContent` ~55), `HostOptions.cs`.
- Scénarios d'itération : `RG_ONLY=options|frontière|architecture` (« options : » rouges par `NotImplementedException`, les autres verts).
- Critère de sortie : build vert, « options : » rouges pour cette seule raison, empreinte inchangée.
