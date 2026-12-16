# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md) (critères 1 à 6, 11 et 12).

- Objectif : documentation, contrôles ciblés de l'ensemble, archivage. Aucune fonctionnalité nouvelle.
- Fichiers de départ : `tools/README.md` (entrée `perf-ablation.ps1`), `src/clients/RacingGame.Client.Godot/Track/README.md` (paragraphe sur `GrassBlades`), `src/RacingGame.Host/README.md` (enregistreur de commandes, si présent), `tests/README.md` (tests d'allocation, si présent), `docs/plans/README.md` (lecture seule, procédure d'archivage).
- Étapes :
  1. Documentation, par sections ciblées, état actuel sans historique ni numéro de plan : `tools/README.md` (`-GrassJump`, ligne `HERBE saut`, ligne `FIL   images > 16,7 ms`), README de `Track/` (herbe étalée : budget normal 1 ms, budget de saut 4 ms, réserve préchauffée), README de l'hôte (préremplissage de l'enregistreur dimensionné en secondes, plafond 64 Mo), README des tests (classes `AllocationsPilotageTests`, `AllocationsHoteTests`). Utiliser `grep` pour trouver la section, ne pas lire les fichiers en entier.
  2. Contrôles : `python -I tools/check_docs.py` ; `./tools/test.ps1 -Palier unit,architecture` ; `git grep -n "Skip = \"rouge" tests` (doit être vide) ; `git diff --name-only campagne/perf-affichage...HEAD` et `git diff -U0 campagne/perf-affichage...HEAD -- src/RacingGame.Session/Replay/ReplayRecorder.cs` (ni `GetCommand` ni `BlockLength`/`MaxBlocks` dans les lignes modifiées), et vérifier le critère 5 de `contrat-preuves.md` (si un fichier interdit apparaît : `Bloqué (échec : fichier interdit …)`).
  3. Correction éventuelle d'un test ou d'un lien : si elle touche du code délicat, la confier à un sous-agent Sonnet explicitement demandé ; sinon la faire.
  4. Archivage selon `docs/plans/README.md` : `python -I tools/check_plans.py` sans erreur, puis `git mv docs/plans/129-perf-allocations docs/plans/archives/`, liens corrigés, commit.
- Critère de sortie : tous les prompts `Fait`, `check_plans.py` et `check_docs.py` sans erreur, paliers unitaire et architecture verts, plan archivé. Ne lancer ni `verify.ps1`, ni `verify-quick.ps1`, ni la suite headless complète : le dire dans le compte rendu.
