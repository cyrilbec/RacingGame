# Prompt 03 — Tests du pipeline (rouges) et squelette

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-conception.md](contrat-conception.md) (sections C et D), [contrat-preuves.md](contrat-preuves.md) (critère 3).

- Objectif : écrire les neuf tests de la section C et le squelette d'API qui les fait compiler, sans changer le comportement du jeu ; les tests rouges le sont pour la bonne raison.
- Fichiers de départ : `tests/RacingGame.Host.Tests/AllocationsHoteTests.cs` (hôte réel, `SteppedHost`, contrôles simulés, mesure d'octets), `tests/RacingGame.Host.Tests/Faune/OiseauxHoteScenarios.cs` (`HostRun`), `src/RacingGame.Host/HostOptions.cs` (`HostOptions.MeasureFeatures`), `src/RacingGame.Host/Features/HostFeatureEntry.cs` (`HostFeatureEntry`), `src/RacingGame.Host/Features/HostFeatures.cs` (`HostFeatures.All`), `src/RacingGame.Host/GameHost.Tick.cs` (`GameHost.FeatureTicks`). Liste des blocs Worker : ligne `Modules Worker` du compte rendu du prompt 02 (index, « Acquis ») et `artifacts/perf-presentation/mesure.md` ; blocs = `Writes` de ces entrées.
- Étapes :
  1. Squelette (section C) : `FeaturePlacement`, paramètre `Placement`, `HostOptions.PresentationPipeline`, `GameHost.PipelineRuns`, `PipelineThreadId`, `PipelineWaitTicks` (valeurs 0), `PipelineWorkerHook` (non appelé). Aucun autre changement de production.
  2. `tests/RacingGame.Host.Tests/PresentationParalleleTests.cs` : les neuf tests du tableau, noms et contenus de la section C ; la liste des blocs Worker en constante, un `switch` qui rend les octets de chaque bloc de la vue (`MemoryMarshal.AsBytes` sur le champ), vues conservées en tableaux d'octets.
  3. `./tools/test.ps1 -Palier unit -Only PresentationParallele` : relever, dans `artifacts/perf-presentation/rouge.md`, le message de chacun des six tests rouges (`Blocs_worker_en_retard_d_une_image` : blocs égaux à l'image N au lieu de N-1 ; `Travaille_hors_du_fil_principal`, `Stress_travailleur_retarde`, `Echec_du_travailleur_repli_synchrone`, `Dispose_pendant_le_travail_et_changement_d_essai` : `PipelineRuns` 0 ou crochet jamais appelé ; `Registre_des_modules_worker` : aucun module Worker) ; les trois autres passent. Un échec pour une autre raison (exception, garde « séquence sans variation ») : corriger le test.
  4. Marquer les six rouges `Skip = "rouge : corrigé au prompt 05"` ; `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer).
- Compte rendu : fichiers ; messages rouges ; durée du test ; lignes « Acquis » (noms des tests, constante des blocs).
- Critère de sortie : critère 3 rempli ; palier vert hors préexistant. Commit des fichiers de code et de tests (chemins explicites).
