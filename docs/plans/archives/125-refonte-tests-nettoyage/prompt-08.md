# Prompt 08 — Entrée unique tools/test.ps1

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-test-ps1.md](contrat-test-ps1.md), [contrat-outils.md](contrat-outils.md).

- **Objectif** :
  - écrire `tools/test.ps1` selon le contrat, en déplaçant les fonctions de `tools/verify.ps1` sans les réécrire ;
  - `tools/verify.ps1` devient l'enveloppe décrite par le contrat ;
  - branchement des tests Python : les fichiers à brancher sont ceux de `retraits.md` qui portent l'action `brancher`, et `test_import_ac_track.py`. Un test qui dépend d'une ressource absente se saute avec une raison (`pytest.mark.skipif` ou `unittest.skipUnless`) ;
  - pour que `pytest tools` ne collecte que ces fichiers, utiliser un `conftest.py` à la racine de `tools/` (`collect_ignore`) ou une liste explicite dans `test.ps1`. Le choix est noté dans le compte rendu ;
  - `check_plans.py` est ajouté au palier `docs`.
- **Fichiers de départ** : `tools/verify.ps1`, `tools/verify-quick.ps1` (vérifier qu'il lit toujours `DUREE` et `FAIL`), `tools/README.md`, `docs/regles-agents.md` (section « Validation »).
- **Validation**, sans aucune passe soumise à accord :
  - `./tools/test.ps1 -Palier docs` ;
  - `./tools/test.ps1 -Palier python` ;
  - `./tools/test.ps1 -Palier headless -Only "contrat des véhicules"` ;
  - `./tools/test.ps1 -Palier godot -Only free_camera` ;
  - `./tools/test.ps1 -Palier inconnu`, qui doit être refusé ;
  - `./tools/verify.ps1 -?` montre les mêmes paramètres qu'avant.
- **Critère de sortie** :
  - les quatre passes rendent 0, ou un échec préexistant est démontré par la même commande sur `origin/main` dans un worktree, jamais par `git stash` ;
  - commit `build(plan 125): entrée unique tools/test.ps1`.
