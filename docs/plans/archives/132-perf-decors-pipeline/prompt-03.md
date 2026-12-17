# Prompt 03 — Planificateur de regroupement du cœur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-decor.md](contrat-decor.md).

- Objectif : écrire d'abord les tests du planificateur (cas de référence et bornes de `contrat-decor.md`, section « Planificateur »), constater qu'ils échouent, puis l'implémenter. Fonction pure, sans entrée-sortie ni allocation cachée liée à l'horloge, déterministe.
- Fichiers : nouveau `src/RacingGame.Frontend/Scene/SceneryPlanner.cs` (types publics du contrat : `SceneryNode`, `SceneryGroupKind`, `SceneryGroup`, `SceneryPlan`, `SceneryPlanner.Plan`) ; nouveau `tests/RacingGame.Frontend.Tests/SceneryPlannerTests.cs` (classe `SceneryPlannerTests`, un `[Fact]` par cas, deux tests dont le nom commence par `Borne`). Modèle de style : `src/RacingGame.Frontend/Scene/Underpass.cs`, `tests/RacingGame.Frontend.Tests/TracksideTests.cs`.
- Étapes : 1. tests, avec un stub qui lève `NotImplementedException` ; `./tools/test.ps1 -Palier unit -Only SceneryPlannerTests` doit échouer sur ces tests. 2. Implémentation. 3. Mêmes tests au vert, puis `./tools/test.ps1 -Palier unit,architecture`.
- Ne pas modifier les valeurs attendues du contrat ; un cas faux = `Bloqué (échec : <cas>)`.
- Aucun changement ailleurs (la lecture du GLB et la publication sont au prompt 04).
- Critère de sortie : preuves 1 et 2 de `contrat-preuves.md` (9 tests au moins).
