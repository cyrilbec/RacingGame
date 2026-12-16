# Prompt 06 — Courses de référence, lot B (circuits) et tests lents du palier unitaire

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reference.md](contrat-reference.md), [contrat-inventaire.md](contrat-inventaire.md), [contrat-portage.md](contrat-portage.md).

- **Objectif** : écrire les courses du lot B de `courses.md`, les enregistrer, porter les sites `porte:Reference` de lot B, puis déplacer vers `Reference.Tests` les dix tests lents du palier unitaire. Les sites `course:` ne sont pas retirés ici.
- Fichiers de départ : `courses.md` (lot B), `inventaire-restes.tsv`, `src/RacingGame.Harness/References/` (types IReferenceCourse et ReferenceRecorder), `src/RacingGame.Harness/ReplayLapRecorder.cs` (`ReplayLapRecorder.RecordLap`, `ReplayLapRecorder.RunSteps`), `src/RacingGame.Harness/AdversairesScenarios.cs` (`AdversairesScenarios`), `src/RacingGame.Session/PhysicsSession.cs` (`PhysicsSession.AdvanceBatch`), `src/RacingGame.Harness/HarnessLoader.cs`. Le sous-agent ne cherche rien d'autre.
- **Courses** : comme au prompt 05 (classes sous `References/Courses/`, `Run(perturb)`, canaux par défaut, enregistrement par `./tools/references.ps1 -Record <id> -Justification "création … (plan 127)"`, deux enregistrements identiques). Une course de circuit charge `Sebring` (ou l'ovale) une seule fois par processus (fixture paresseuse).
- **Tests lents** : les dix tests nommés dans les Acquis du plan 126 (« oiseaux : circuits », « IA : chrono optimal, mêmes options », « frontière : équivalence chargement piste », « IA : chrono optimal sur l'ovale », « barrières pneus : TireBarrierOptionOff », deux « banc de limite », « pause : échap », « pas léger », « texture FFB ») passent de leur projet `*.Tests` d'origine à `tests/RacingGame.Reference.Tests/Lents/` (`git mv`, `DisplayName` et corps inchangés ; classe partagée avec d'autres tests : elle va dans `Harness`).
- **Portage** : sites `porte:Reference` de lot B selon le contrat de portage.
- **Ne pas** : élargir une tolérance ; modifier une assertion des tests déplacés.
- **Contrôles** : `./tools/test.ps1 -Palier reference -Only <id>` par course ; `-Only Lents` puis `-Palier unit -Only <projet d'origine>` pour chaque projet dont un test est parti (tout passe) ; contrôles du contrat de portage.
- **Critère de sortie** : commit `test(plan 127): courses de référence, lot B, et tests lents`. Acquis : ids créés avec durée simulée, sites portés, tests déplacés (nom et projet d'origine), `Skip`.
