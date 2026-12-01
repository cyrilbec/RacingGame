# Prompt 03 — Catalogue dans le runtime et le profil

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-processeur.md](contrat-processeur.md), [contrat-materiel.md](contrat-materiel.md).

- Objectif et périmètre : sections « Profil » et « Runtime et hôte » du contrat processeur, sauf l'interface F8 (prompt 04). `ProfileFfb.Processor`, paramètre `processors` du runtime et de `ControlsService`, `HostOptions.ForceFeedbackProcessors`, `ControlsService.SetFeedbackProcessor` et `FeedbackProcessors`.
- Fichiers de départ : `src/RacingGame.Controls/ForceFeedbackRuntime.cs` (création du processeur dans `Tick`, bloc « `_processor is null || …` ») ; `src/RacingGame.Controls/ControlProfile.cs` (`ProfileFfb` ~l.21-30) ; `src/RacingGame.Controls/ControlsJsonContext.cs` ~l.26 ; `src/RacingGame.Controls/ProfileStore.cs` (`Read` ~l.83, `MigrateForceFeedback` ~l.61, à ne pas modifier) ; `src/RacingGame.Host/ControlsService.cs` (construction ~l.91, `SetFeedbackSettings` ~l.331-344, `FlushGain` ~l.369) ; `src/RacingGame.Host/HostOptions.cs` (~l.52-89) ; `src/RacingGame.Host/GameHost.Compose.cs` ~l.27-38.
- Le champ `_processor` du runtime devient `IForceFeedbackProcessor?`. Aucune allocation par `Tick` hors recréation.
- Scénario à ajouter, dans `FfbProcessorCatalogScenarios.cs`, enregistré après celui du prompt 01 : « FFB : processeur injecté (runtime simulé, profil, repli) ». Runtime sans matériel, catalogue avec le factice `"enregistreur"`, profil `Mode = Simulated`, `Processor = "enregistreur"` : `Update` du factice appelé au moins une fois en 200 ms ; `Configure` vers `"physique"` : `Stop` du factice appelé une fois ; profil JSON sans clé `processor` relu → `"physique"` ; profil `"inconnu"` relu et conservé, résolu en `Physical`.
- Ne pas modifier les scénarios FFB existants ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=processeur injecté|processeur remplaçable|runtime DirectInput|traitement, rejeu et cycle de vie` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : scénarios verts ; ancien profil relu sans changement de `directDriveRevision`.
