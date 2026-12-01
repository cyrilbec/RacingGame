# Prompt 05 — Révision du solveur

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-revision.md](contrat-revision.md).

- **Objectif et périmètre** : `SolverRevision`, clé `solverRevision` de `fingerprints/solver.json`, refus d'écriture sans incrément, refus de rejeu sur révision différente.
- **Fichiers de départ** :
  - `src/RacingGame.Physics.Headless/SolverFingerprintScenarios.cs` : `Verify` ~l.86, comparaison l.116-131, `ReferencePath` ~l.201, `Write` ~l.214, `Sorted` ~l.233 ;
  - `src/RacingGame.Physics.Headless/fingerprints/solver.json` : ajouter la clé, ne toucher à aucune empreinte ;
  - `src/RacingGame.Session/Replay/ReplayHeader.cs` l.44-45 ; `ReplayCompatibility.cs` l.46-47 ;
  - `src/RacingGame.Physics.Headless/ReplayScenarios.cs` (méthode `Compatibility`) et `FrontiereRejeuScenarios.cs` ~l.131.
- Seules les attentes « version différente » des deux scénarios de rejeu changent (avertissement → refus) ; libellés à ajuster si le compte d'avertissements y figure.
- **Scénarios d'itération** : `RG_ONLY=Empreinte du solveur|révision du solveur|Replay : compatibilité|frontière : équivalence rejeu` ; fin de prompt : headless complet.
- **Critère de sortie** : scénarios verts ; aucun `sha256` modifié dans `solver.json`.
