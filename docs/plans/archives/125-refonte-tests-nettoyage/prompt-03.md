# Prompt 03 — Bibliothèque RacingGame.Harness

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-projets.md](contrat-projets.md).

- **Objectif** : créer `src/RacingGame.Harness` et y déplacer le socle partagé, sans changer aucun comportement :
  - `FlatTrack`, défini dans `src/RacingGame.Physics.Headless/Program.cs`. La copie privée de `WetAiScenarios` reste en place ;
  - les fonctions locales `LoadSpecs`, `LoadConfiguration` et le chargement de circuit de `Program.cs`, regroupés dans une classe statique `HarnessLoader` aux mêmes signatures, plus le dossier de paquets ou de circuits en paramètre là où la fonction locale le capturait ;
  - `HeadlessEnvironment` (`Runner/HeadlessEnvironment.cs`) ;
  - `LapDriver` (`LapDriver.cs`), ainsi que `CalibrationScenarios.Envelope` et `CalibrationScenarios.MeasureEnvelope` et leurs aides privées, dans une classe `CalibrationEnvelope` (règle de scission du contrat) ;
  - `CalibrationTargets` (`CalibrationTargets.cs`), ce qui prépare le prompt 06.
- **Câblage** :
  - `Program.cs` et `SuiteContext` appellent `HarnessLoader` ;
  - les `using` des scénarios sont mis à jour ;
  - `ProjectGraph.props`, `RacingGame.sln`, `determinisme-adaptateurs.txt`, `GardeFous.targets` et `InternalsVisibleTo` suivent le contrat.
- **Ne pas modifier** : aucune assertion ni aucun seuil de scénario ; aucun libellé de contrôle.
- **Validation** :
  - build Release de Headless et de Harness, sans avertissement ;
  - invariant `RG_LIST` du contrat, sans aucun écart admis ;
  - `RG_ONLY="contrat des véhicules|roulement :|thermique pneu : chauffe sur Sebring|parc : trains"` ;
  - `./tools/rg-only-from-diff.ps1 -Check`.
- **Critère de sortie** : commit `refactor(plan 125): bibliothèque RacingGame.Harness`.
