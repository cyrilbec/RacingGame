# Prompt 02 — Scénarios « options » et surface vide

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : tests d'abord. Déclarer dans `RacingGame.Host` tous les types publics des deux contrats (dont `HostRenderQuality`, `HostPaths.UserDataRoot`, `UserDataDirectory(HostEngine)`), corps `throw new NotImplementedException()` (constantes et énumérations complètes) ; écrire `src/RacingGame.Physics.Headless/OptionsScenarios.cs` (classe statique, `Verify`, enregistrée dans `Program.cs` comme `ArchitectureScenarios`).
  - Préfixe « options : ». `catalogue` : ids uniques dans l'ordre du contrat, groupes, cohérence `Kind`/bornes/`Choices`, défauts égaux aux constantes sources citées. `écriture` (dossier temporaire) : `Set` puis réouverture = même valeur ; hors bornes → `Clamped` ; choix inconnu, id inconnu, option cachée → `Rejected` ; `weather.intensity` visible ssi préréglage constant, `weather.seed` ssi aléatoire ; `IsReadOnly` quand un autre détient le verrou. `équivalence magasins` : après `Set`, la valeur relue par le magasin source égale la valeur écrite. Plus les cinq scénarios du tableau de `contrat-session.md`.
  - Références de `requête de session` : relevé jetable (non commité) sur le chemin actuel du menu (`StartStage` → `HostOptions`) pour la voiture et la spéciale par défaut, puis valeurs figées en constantes.
  - Dossiers temporaires sous `Path.GetTempPath()` (`RACINGGAME_USERDATA` pointé dessus), supprimés en fin de scénario ; aucun accès à `%APPDATA%`.
  - `tools/rg-only-map.txt` : avant `src/RacingGame.Host/**`, lignes `src/RacingGame.Host/Options/**` et `src/RacingGame.Host/Session/**` → `options :|frontière|architecture`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Program.cs` (enregistrements « architecture » ~299, « natif » ~324), `ArchitectureScenarios.cs` (modèle), `src/RacingGame.Host/HostContent.cs` (`HostEngine` ~7, `DirectoryHostContent` ~55), `src/RacingGame.Host/HostOptions.cs` (~53, `Opponents` ~67).
- Scénarios d'itération : `RG_ONLY=options|frontière|architecture` (échecs « options : » par `NotImplementedException` attendus, les autres verts).
- Critère de sortie : build vert, « options : » rouges pour la seule raison `NotImplementedException`, empreinte inchangée.
