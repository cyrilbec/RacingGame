# Prompt 14 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md).

- **Porte de validation** : si la première ligne de `contrat-regles.md` n'est pas `Validé : oui`, rendre `Bloqué (attente de validation des règles par l'utilisateur)` sans rien modifier.
- **Règles** : appliquer les sections 1 à 3 de `contrat-regles.md` à `AGENTS.md`, `docs/regles-agents.md` et `docs/plans/README.md`.
- **Documentation** :
  - créer `tests/README.md` : paliers (`unit`, `architecture`, et ce qui reste dans l'ancienne suite), projets, `Support`, ordre aléatoire et graine `RG_TEST_SEED`, collection `Allocations`, règle « pas de circuit, pas de processus, pas d'horloge », emplacement des scripts Godot ;
  - `src/RacingGame.Physics.Headless/README.md` : retirer ce qui a migré, indiquer ce qui reste (simulation, natif, bout en bout, banc, sondes de build) et le renvoi au plan 3 ;
  - `docs/ARCHITECTURE.md`, section « Règles » : citer les deux projets de tests d'architecture à la place du scénario headless « architecture » ;
  - `grep -rn "RG_ONLY\|scénario headless" docs README.md tools/README.md` : corriger toute citation d'un contrôle migré (voir `inventaire.tsv`, colonne `statut`).
- **Contrôles** (une seule fois chacun) :
  - build Release de `tests/unit.slnf`, `tests/architecture.slnf` et de Headless ;
  - `./tools/test.ps1 -Palier unit,architecture` avec deux graines différentes : tout passe ; relever la ligne `DUREE` de chaque palier, la graine et le nombre de tests ;
  - `RG_LIST=1` de la suite : l'écart à `controles-avant.txt` est exactement l'ensemble des libellés `migre` ou `retire` de l'inventaire ;
  - `RG_ONLY=gel` ; `./tools/rg-only-from-diff.ps1 -Check` ; `python -I tools/check_plans.py` ; `./tools/test.ps1 -Palier docs`.
  - Ne pas lancer la suite complète, `verify.ps1` ni `verify-quick.ps1`.
- **Mesure à reporter** dans les Acquis : durée de chaque palier hors build, les dix tests les plus longs du palier unitaire (journal détaillé de `dotnet test`), nombre de tests `Skip`. Une durée du palier unitaire supérieure à 10 s se signale, sans correction ici.
- **Fin de plan** : tous les prompts `Fait`, `git mv docs/plans/126-refonte-tests-unitaires docs/plans/archives/`, liens corrigés, commit `docs(plan 126): clôture`. L'index de la fiche `cadrage-refonte-tests.md` reçoit, sous « Découpage en trois plans », la mention « Plan 2 terminé (plan 126), archivé dans `docs/plans/archives/126-refonte-tests-unitaires/` ».
- **Critère de sortie** : commit `docs(plan 126): règles de validation, documentation et clôture`.
- **Compte rendu** : ce qui reste à vérifier par l'utilisateur (durée du palier unitaire sur machine au repos, 10 passes à ordre aléatoire au plan 3, tests `Skip` à examiner).
