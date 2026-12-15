# Prompt 05 — Outils mêlés aux scénarios

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-projets.md](contrat-projets.md), [contrat-outils.md](contrat-outils.md).

- **Objectif** : déplacer les drapeaux des lignes « 05 » du contrat des outils, en scindant chaque classe mêlée selon la règle de placement :
  - `RubberBaselineTool` et `DrainageMapTool` : `Build` dans DevTools, ce que lisent aussi les contrôles dans Harness ;
  - `ReplayScenarios` : `Info`, `RecordAiLap` et `RecordOptimalLap` dans `ReplayScenariosTool` (DevTools, ou Harness si un contrôle les appelle). `RoundTrip`, `SizeBound`, `DeterministicLap` et les autres méthodes de contrôle restent ;
  - `MltpExport` : `Run` dans DevTools, `Track` et `Json` dans Harness s'ils sont lus par `MltpExportScenarios` ;
  - `VehicleContractScenarios.Check` dans `VehicleContractScenariosTool`, avec ses aides partagées (`PackageFolders`, `CenterMirrorMode` si nécessaire) dans Harness ;
  - `ChassisContactScenarios.Measure` dans `ChassisContactScenariosTool`, `LinearVelocity` dans Harness s'il est partagé.
- **Drapeaux et appelants** : même traitement qu'au prompt 04 (message de code 2 dans Headless, `DevToolsOptions`, appelants et docs).
  - `tools/verify.ps1` lance les enregistrements `--ai-lap` avec la dll de DevTools.
  - `validate-ac-track.ps1` et `hitch-lap.ps1` sont mis à jour de même.
- **Ne pas modifier** : aucune assertion, aucun seuil, aucun libellé de contrôle ; aucun format de fichier `.rgreplay`, `rubber.bin` ou `water.bin`.
- **Validation** :
  - build Release de DevTools, Harness et Headless ;
  - invariant `RG_LIST`, sans écart ;
  - lancement de contrôle de chaque drapeau (contrat des outils) ; `--replay-info` donne la même sortie qu'avant le prompt sur le même fichier ;
  - `RG_ONLY="Replay|gomme|drainage|MLTP|contrat des véhicules|châssis"` ;
  - `./tools/rg-only-from-diff.ps1 -Check`.
- **Critère de sortie** : commit `refactor(plan 125): outils mêlés séparés des scénarios`.
