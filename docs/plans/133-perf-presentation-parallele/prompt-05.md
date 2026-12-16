# Prompt 05 — Pipeline de présentation de l'hôte

Modèle : Sonnet, thinking high (invariants : course de données entre fils, zéro allocation, égalité au bit en mode synchrone)

Contrats à lire : [contrat-conception.md](contrat-conception.md) (sections B à E), [contrat-preuves.md](contrat-preuves.md) (critères 5, 6 et 7).

- Objectif : exécuter les modules `Worker` sur un fil d'arrière-plan, avec une image de retard pour leurs seuls blocs, selon la section D. Les tests de `PresentationParalleleTests.cs` et leurs seuils sont intouchables, sauf le retrait des `Skip` : un test faux = `Bloqué (échec : <test>)`.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Tick.cs` (`GameHost.Tick`, boucle des modules), `src/RacingGame.Host/GameHost.Compose.cs` (`GameHost.Compose`, `_features`, `_resettable`), `src/RacingGame.Host/GameHost.cs` (`GameHost.DisposeCore`), `src/RacingGame.Host/Features/HostFeatures.cs` (`HostFeatures.All`), `src/RacingGame.Host/Features/HostFeatureEntry.cs`, `src/RacingGame.Host/Presentation/BackgroundWorker.cs`, `src/RacingGame.Host/Presentation/FrameContext.cs` (`FrameContext`), `src/RacingGame.Host/HostOptions.cs`. Modules Worker : ligne `Modules Worker` du prompt 02 (index, « Acquis »).
- Étapes :
  1. Marquer `Placement: FeaturePlacement.Worker` les entrées de la liste, dans `HostFeatures.All` (rien d'autre dans les entrées).
  2. `PresentationPipeline` et `PipelinedBlocks` (`src/RacingGame.Host/Presentation/`), partiel `GameHost.Pipeline.cs` : état, activation (réglage effectif lu à la composition par `context.EffectiveRender(HostRenderSetting.PresentationThreading)`, règles de la section D), compteurs `PipelineRuns`, `PipelineThreadId`, `PipelineWaitTicks` (écrits par le travailleur et le fil principal, lus avec `Volatile`).
  3. `GameHost.Tick` : un seul point d'aiguillage, mode synchrone strictement le code actuel ; modules `Main` dans l'ordre, puis aiguillage Worker (étapes 1 à 5 de la section D). `FeatureProbe` et `MeasureFeatures` restent sur le chemin synchrone.
  4. Retirer les `Skip` des six tests rouges ; `./tools/test.ps1 -Palier unit -Only PresentationParallele` : 9 PASS (crochet `PipelineWorkerHook` appelé au début de chaque Phase B du travailleur). Puis `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer), `git grep -n "Skip = \"rouge" tests` vide.
  5. Banc de cadence non lancé ici (prompt 07). Dire dans le compte rendu si `Tick` ou la boucle temps réel a été touché au-delà de l'aiguillage.
- Compte rendu : fichiers, tests, noms exacts des classes et membres ajoutés (« Acquis »), modules Worker finalement marqués.
- Critère de sortie : critères 5, 6 et 7 remplis. Commit (chemins explicites).
