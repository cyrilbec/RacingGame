# Prompt 05 — Courses de référence, lot A (solveur seul, piste plate)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reference.md](contrat-reference.md), [contrat-inventaire.md](contrat-inventaire.md), [contrat-portage.md](contrat-portage.md).

- **Objectif** : écrire les courses du lot A de `courses.md`, les enregistrer avec le code actuel, et porter les sites `porte:Reference` de lot A. Les sites `course:` ne sont pas retirés ici (porte de couverture, prompt 10).
- Fichiers de départ : `courses.md` (lignes de lot A), `inventaire-restes.tsv`, `src/RacingGame.Harness/References/` (types du prompt 02 : IReferenceCourse, ReferenceRecorder, ReferenceCatalog), `src/RacingGame.Harness/SolverFingerprintScenarios.cs` (`SolverFingerprintScenarios.Maneuvers`, `SolverFingerprintScenarios.Create`), `src/RacingGame.Harness/FlatTrack.cs` (`FlatTrack`), `src/RacingGame.Harness/HarnessLoader.cs` (`HarnessLoader`), `src/RacingGame.Harness/ScriptedDriver.cs` (`ScriptedDriver`), tools/references.ps1 (prompt 03). Le sous-agent ne cherche rien d'autre.
- **Courses** : une classe par course (au plus trois par fichier, `src/RacingGame.Harness/References/Courses/`, RG0008), `Id` du catalogue, `Run(perturb)` appliquant `perturb` aux `VehicleSpecs` avant de construire le solveur ; canaux par défaut du contrat, plus des `Extra` seulement si le domaine l'exige (températures de pneu, glissement), tolérances raisonnées dans la classe. Enregistrement : `./tools/references.ps1 -Record <id> -Justification "création de la course <id> (plan 127)"`, une course à la fois, puis deux enregistrements successifs doivent donner des fichiers identiques.
- **Portage** : sites `porte:Reference` de lot A selon le contrat de portage (`Ports/`), collection `Allocations` pour les mesures d'allocation.
- **Ne pas** : changer une valeur de `courses.md` sans la noter dans l'Acquis ; élargir une tolérance pour passer ; recopier une formule hors de `Harness`.
- **Contrôles** : `./tools/test.ps1 -Palier reference -Only <id>` pour chaque course (jamais le palier entier) ; contrôles du contrat de portage pour les sites portés.
- **Critère de sortie** : commit `test(plan 127): courses de référence, lot A`. Acquis : ids des courses créées, durée simulée de chacune, sites portés, `Skip`.
