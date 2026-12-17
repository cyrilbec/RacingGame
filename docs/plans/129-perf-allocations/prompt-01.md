# Prompt 01 — Sondes C# : tests d'allocation et d'équivalence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-conception.md](contrat-conception.md) (section A), [contrat-preuves.md](contrat-preuves.md).

- Objectif : écrire les quatre tests de la section A **sans toucher à `src/`**, relever leur valeur rouge, puis suspendre les deux qui échouent.
- Fichiers de départ : `src/RacingGame.Controls/BindingResolver.cs` (`BindingResolver.Resolve`), `src/RacingGame.Controls/DrivingCommandMapper.cs` (`DrivingCommandMapper.Map`, `DrivingFrameInput`), `src/RacingGame.Controls/SimulatedControlBackend.cs`, `tests/RacingGame.Controls.Tests/ControlsCockpitTests.cs` (modèle d'un test d'allocation), `tests/RacingGame.Controls.Tests/Pilotage/PilotLoopScenarios.cs` (construction de profils et d'appareils simulés), `src/RacingGame.Harness/ControlsScenarios.cs` (profil en H, `HeldGateActions`), `tests/RacingGame.Host.Tests/Faune/OiseauxHoteScenarios.cs` (`HostRun`, `SteppedHost`), `src/RacingGame.Host/HostInput.cs` (`HostSimulatedControls`), `src/RacingGame.Host/GameHost.ClientRelay.cs` (`GameHost.UpdateControls`), `src/RacingGame.Host/GameHost.cs` (`GameHost.SetFocused`).
- Étapes :
  1. `AllocationsPilotageTests.Resolution_identique_a_la_reference` : copier dans le test l'ancien corps de `BindingResolver.Resolve` comme référence (types publics ou `InternalsVisibleTo` existant ; sinon comparer par `ResolvedControls.Get`) et comparer sur les six jeux d'échantillons de la section A. Ce test passe sur la base.
  1 bis. `AllocationsPilotageTests.Resolution_sans_allocation_existante` : 0 octet attendu de `BindingResolver.Resolve(profile, samples)` (API existante) après chauffe ; rouge sur la base.
  2. `AllocationsPilotageTests.Mappeur_sans_allocation` : profils A et B de la section A, chauffe puis 2 000 appels de `Map`, mesure par `GC.GetAllocatedBytesForCurrentThread`.
  3. `AllocationsHoteTests.Image_sans_allocation_en_regime_etabli` : section A. Les circuits et l'horloge sont admis pour ce test (précédent : `OiseauxHoteScenarios`) ; l'hôte est libéré en `finally`.
  4. Rouge : exécuter 1 bis, 2 et 3 sans `Skip` (`./tools/test.ps1 -Palier unit -Only AllocationsPilotageTests` puis `-Only AllocationsHoteTests`) ; écrire `artifacts/perf-allocations/rouge.md` (octets relevés par test, une ligne chacun). Un test qui passe déjà sur la base est un test mal écrit : le corriger.
  5. Marquer le 1 bis `[Fact(Skip = "rouge : corrigé au prompt 03")]`, le 2 `[Fact(Skip = "rouge : corrigé au prompt 04")]` et le 3 `[Fact(Skip = "rouge : corrigé au prompt 05")]`, avec `DisplayName` en français.
- Ne pas modifier d'autre test existant ni leurs seuils.
- Critère de sortie : `./tools/test.ps1 -Palier unit,architecture` vert ; `rouge.md` donne des octets > 0 pour les tests 1 bis, 2 et 3 ; le test 1 vert. Commit des fichiers de tests uniquement (`artifacts/` n'est pas versionné : citer le chemin et les valeurs dans le compte rendu).
