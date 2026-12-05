# Prompt 11 — Finalisation : suite, preuve, validation complète

Modèle : Haiku, thinking low

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-outils.md](contrat-outils.md).

- Objectif : constater les critères de sortie de `contrat-objectifs.md` ; aucune fonctionnalité nouvelle.
- Étapes, depuis la racine du worktree, commandes longues en arrière-plan avec délai suffisant :
  1. Suite headless complète (commande d'`AGENTS.md`) : relever la ligne `DUREE` (cible ≤ 475 s, objectif ≤ 317 s ; référence 950 s) et les `FAIL`.
  2. `./tools/headless-proof.ps1` complet : zéro écart hors `isa`, résumé des passes.
  3. Banc : même commande avec `--bench`, seul sur la machine.
  4. `./tools/verify-quick.ps1` complet avec `-GodotPath C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe -ImportAssets` (Godot absent : `-HeadlessOnly`, validation partielle à signaler).
  5. `python -I tools/check_docs.py` et `python -I tools/check_plans.py`.
- Échecs : comparer à la liste des échecs préexistants (`json empreintes` daytona, `host : gamehost` verrou `LinkEndpoint.cs`, `architecture` taille des fichiers, `options : écriture`, `options : équivalence magasins`, `habitacle sombre` ×2) ; un échec nouveau → `Bloqué (échec : <libellé>)`, sans correction ici. Un écart de preuve → `Bloqué (écart : <passe>, <libellé>)`.
- Ne pas archiver le plan (décision de l'utilisateur) ; aucun push, aucun merge.
- Compte rendu (15 lignes au plus) : durées avant/après ; contrôles avant/après et déplacés au banc ; résultats de la preuve ; règles modifiées ; ce qui n'est pas prouvé (autre CPU, matériel) et la commande « seconde machine » ; échecs préexistants ; essais en jeu restants (FFB, pédales, boucle temps réel sur Moza R12).
