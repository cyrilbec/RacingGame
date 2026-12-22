# Prompt 12 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-couverture.md](contrat-couverture.md).

- **Porte** : si la première ligne de `contrat-regles.md` n'est pas `Validé : oui`, rendre `Bloqué (attente de validation des règles par l'utilisateur)` sans rien modifier.
- **Règles et documentation** : appliquer les sections 1 à 4 de `contrat-regles.md`. Créer ou compléter `tests/README.md` (paliers `unit`, `architecture`, `reference`, `e2e`, `bench`, `godot`, `unreal` ; `tools/references.ps1` ; `tools/test-passes.ps1` ; collections `Allocations`, `Determinisme`, `Processus` ; règle « un test unitaire dépassant 1 s va dans `Reference.Tests` »). `docs/plans/archives/cadrage-refonte-tests.md` : sous « Découpage en trois plans », « Plan 3 terminé (plan 127), archivé dans `docs/plans/archives/127-refonte-tests-references/` ». `python -I tools/check_docs.py` : aucune erreur nouvelle (lister les préexistantes).
- **Élagage** : lister tous les tests `Skip` des projets sous `tests/` (raison, projet) dans les Acquis ; aucun n'est corrigé.
- **Contrôles** (une seule fois chacun, jamais `verify*.ps1` ni `-Palier tout`) : build Release de `RacingGame.sln` ; `./tools/test.ps1 -Palier unit,architecture` ; `-Palier reference` ; `-Palier e2e` (PowerShell : `-Command "& './tools/test.ps1' -Palier unit,architecture"`) ; `python -I tools/check_plans.py` ; `./tools/test.ps1 -Palier docs`. Relever les lignes `DUREE`, les graines et les nombres de tests.
- **Mesures** : seulement si `contrat-couverture.md` porte `Mesures autorisées : oui` : `./tools/test-passes.ps1 -Palier unit,reference -Passes 10 -Charge` ; durées de `unit` et `reference` hors build, selon le contrat. Sinon, les écrire « non vérifiées » dans les Acquis.
- **Fin de plan** : tous les prompts `Fait`, `git mv docs/plans/127-refonte-tests-references docs/plans/archives/`, liens corrigés, commit `docs(plan 127): clôture`.
- **Critère de sortie** : commit `docs(plan 127): règles de validation, documentation et clôture`. Compte rendu : durées et nombres de tests par palier, échecs des 10 passes ou « non vérifiées », liste des `Skip`, exceptions de couverture acceptées, vérifications restantes pour l'utilisateur.
