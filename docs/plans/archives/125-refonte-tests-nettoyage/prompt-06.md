# Prompt 06 — Rapport de calibrage, fin de RunTuned

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-calibrage.md](contrat-calibrage.md), [contrat-projets.md](contrat-projets.md), [contrat-outils.md](contrat-outils.md).

- **Objectif** :
  1. déplacer dans DevTools les drapeaux des lignes « 06 » du contrat des outils, avec la règle de scission. Concernés : `CalibrationScenarios.Report`, `ReportBalance`, `ReportTrailBrake`, ainsi que `HandlingBenchScenarios.Report`, `LimitBenchScenarios.Report`, `ReportWet`, `SoilScenarios.ReportCalibration`, `OffTrackGripScenarios.ReportCalibration` et `DamageScenarios.Report` ;
  2. créer `--calibration-report` selon le contrat de calibrage ;
  3. traiter les 32 corps `RunTuned` (registres `AeroChecks`, `AiOptimalReplayChecks`, `CircuitChecks`, `ControlsCockpitChecks`, `FfbPhysicsChecks`, `FrontierePresentationChecks`, `ImpactAudioChecks`, `RecordingDamageChecks`, `RolloverKerbChecks`, `RubberSurfaceChecks`, `TerrainWildlifeChecks`, `TireStateChecks`), puis supprimer `TunedCheck` et le mode chantier ;
  4. ajouter le contrôle transitoire « calibrage : bandes bloquantes ».
- **Ordre** :
  1. Faire les points 1 et 2 sans toucher aux corps `RunTuned`.
  2. Lancer `--calibration-report --strict` : il doit rendre 0, car les `RunTuned` passent aujourd'hui sans marqueur. Sinon, `Bloqué (échec : bandes hors cible avant modification : …)`.
  3. Seulement ensuite, faire les points 3 et 4.
- **Ne pas modifier** : les tolérances ; une valeur de `targets/*.json` existante ; une assertion d'invariant.
- **Validation** :
  - build Release ;
  - invariant `RG_LIST` : écarts admis = contrôles `RunTuned` retirés faute d'invariant, plus le contrôle transitoire, tous énumérés dans le compte rendu ;
  - `RG_ONLY` sur les libellés gardés et sur `calibrage : bandes bloquantes` ;
  - `--calibration-report` sans `--vehicle`, dont le compte rendu donne le total de bandes et le nombre hors cible ;
  - `python -I tools/check_docs.py` ;
  - `./tools/rg-only-from-diff.ps1 -Check`.
- **Critère de sortie** : commit `test(plan 125): rapport de calibrage, fin du mode chantier`.
