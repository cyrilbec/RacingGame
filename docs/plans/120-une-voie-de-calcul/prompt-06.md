# Prompt 06 — Modèle obligatoire, retrait de l'empreinte historique

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-voie-unique.md](contrat-voie-unique.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : un véhicule sans `physicsModel` est refusé au chargement et par le solveur ; l'empreinte et les variantes de l'ancien mode disparaissent. Les branches `_modelState` restent (prompts 04 et 05), elles deviennent du code mort.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.cs` (`SetVehicleSpecs`), appelants de `PhysicsModelParser.Parse` dans `src/RacingGame.Physics/Configuration/` (grep), `src/RacingGame.Physics.Headless/SolverFingerprintScenarios.cs` (`Verify`, `HistoricalManifest`, `VerifyNewModel`), `src/RacingGame.Physics.Headless/Program.cs` (appels de `SolverFingerprintScenarios.Verify` et ligne de banc `RealtimeBench.Peloton` « tous du mode d'origine »), `src/RacingGame.Physics.Headless/Bench/RealtimeBench.cs` (`Peloton`), `src/RacingGame.Physics.Headless/variants/*.historique.json`, `src/RacingGame.Physics.Headless/fingerprints/solver.json`, et les lignes de l'inventaire dont le prompt est 06.
- Code : section « Modèle obligatoire » du contrat, à la lettre (messages compris). Ajouter le contrôle « modèle obligatoire : manifeste sans physicsModel refusé, VehicleSpecs sans modèle refusé par le solveur » : un manifeste livré dont on retire le bloc en mémoire donne l'erreur de validation, et `SetVehicleSpecs` sur un `VehicleSpecs` sans modèle lève l'`ArgumentException` du contrat.
- `VerifyNewModel` et `solver-m1.json` restent ; si `VerifyNewModel` filtrait les voitures « basculées » (`SwitchedToNewModel`), il couvre désormais tous les dossiers de paquets.
- Ne pas modifier `fingerprints/solver-m1.json`.
- Scénarios d'itération : `RG_ONLY="modèle obligatoire|Empreinte du mode nouveau"`, puis suite complète (exception de ce plan) : aucun échec hors des échecs préexistants de l'inventaire ; le nombre de contrôles est celui du prompt 01, moins les suppressions listées, plus un.
- Critère de sortie : `git ls-files | grep historique` vide ; `solver.json` absent ; nombres de contrôles avant et après dans le compte rendu ; colonne « fait » de l'inventaire complète.
