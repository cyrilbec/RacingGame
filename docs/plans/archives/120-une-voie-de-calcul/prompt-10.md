# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : documentation, contrôles d'ensemble, archivage. Aucune nouvelle fonctionnalité ; une correction de code délicate se confie à un sous-agent `sonnet`.
- Documentation (titres par grep, puis section utile) :
  - `docs/replay.md` : `SolverRevision` figée à 11 depuis le retrait de l'ancien mode ; la révision qui suit le calcul est `PhysicsModelRevision` (7) et `fingerprints/solver-m1.json` ; un rejeu `legacy` est refusé ;
  - `src/RacingGame.Physics.Headless/README.md` : retrait de `solver.json` et des variantes historiques ;
  - `docs/ARCHITECTURE.md` et `src/RacingGame.Physics/` (README s'il existe) : plus de `ITireForceModel`, une seule voie de calcul ;
  - `docs/plans/etudes/audit-physique-modulaire.md` : étapes 1 et 2 de la feuille de route faites, sauf l'inertie de roue (deux valeurs, reportée au plan des composants) ;
  - `docs/plans/etudes/cadrage-refactorisation-composants-physiques.md` : premier plan fait (numéro 120) ; questions ouvertes tranchées (`SolverRevision` non incrémentée, analyseurs dans le plan des composants).
- Contrôles : `python -I tools/check_docs.py`, `python -I tools/check_plans.py`, puis la suite headless complète (exception de ce plan) : échecs limités aux préexistants de l'inventaire ; nombre de contrôles reporté.
- Archivage selon `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Essai en jeu, à demander à l'utilisateur avant fusion :
  - Porsche 992 GT3 R à Imola, puis IndyCar : conduite et volant inchangés hors carrossage ;
  - aucune dérive en ligne droite ;
  - en appui, différence attendue : légère, due au carrossage.
- Critère de sortie : docs à jour, contrôles passés, plan archivé.
