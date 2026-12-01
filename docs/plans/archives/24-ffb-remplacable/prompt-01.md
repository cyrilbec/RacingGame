# Prompt 01 — Interface et catalogue de processeurs

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-processeur.md](contrat-processeur.md).

- Objectif et périmètre : créer `IForceFeedbackProcessor`, `ForceFeedbackProcessorFactory`, `ForceFeedbackProcessorDescriptor`, `ForceFeedbackProcessorCatalog` ; `ForceFeedbackProcessor` implémente l'interface. Sections « `RacingGame.ForceFeedback` » et « `ForceFeedbackProcessorCatalog` » du contrat seulement : ni profil, ni runtime, ni hôte.
- Fichiers de départ : `src/RacingGame.ForceFeedback/ForceFeedbackProcessor.cs` (classe ~l.8, constructeur ~l.38, `GlobalGainPercent` ~l.49, `Update` ~l.57, `Stop` ~l.183) ; `src/RacingGame.ForceFeedback/ForceFeedbackTelemetry.cs` (struct ~l.3) ; `src/RacingGame.Physics.Headless/Program.cs` ~l.535 (enregistrement des scénarios FFB) ; modèle de trace : `src/RacingGame.Physics.Headless/FfbProcessingScenarios.cs` (instanciations ~l.17).
- Scénario à ajouter : `src/RacingGame.Physics.Headless/FfbProcessorCatalogScenarios.cs`, enregistré juste après la ligne ~535 sous le nom « FFB : processeur remplaçable (catalogue, repli, équivalence au bit) ». Il vérifie les trois cas de référence du contrat, et qu'un processeur factice enregistré (`Id` `"enregistreur"`, compte ses appels `Update`/`Stop`) est rendu par `Resolve("enregistreur")` et appelé par l'interface. Factice dans le même fichier, `internal sealed`.
- Ne pas modifier les scénarios FFB existants ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=processeur remplaçable|traitement, rejeu et cycle de vie|garde de pureté` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : scénario nouveau vert ; scénarios FFB existants inchangés et verts ; aucune autre classe modifiée.
