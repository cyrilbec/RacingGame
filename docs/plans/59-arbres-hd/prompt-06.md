# Prompt 06 — Finalisation

Modèle : Haiku, thinking low.

- Objectif : documentation, contrôles ciblés, archivage. Pas de nouvelle fonctionnalité.
- Validation, exception à `AGENTS.md` (décision de l'utilisateur) : ni suite headless complète ni `verify-quick`. Le signaler dans le compte rendu.
- Contrôles : `dotnet build RacingGame.sln -c Debug` ; `./tools/godot/verify-vegetation.ps1` ; `python -m unittest discover -s tools/content/assetto_corsa -p "test_extract_card_trees.py"` ; `python -I tools/check_plans.py`. Si du C# a changé sur la branche : `RG_ONLY="architecture|frontière"` (un échec de taille de fichier sur `RacingGame.Physics` préexiste : le signaler, ne pas le corriger).
- Documentation à relire : `tools/content/blender/vegetation/README.md` (essences, budgets, procédé HD, `hd_palm.py`, plus de `palm.py`), `content/vegetation/README.md`, section « Végétation 3D » de `src/clients/RacingGame.Client.Godot/Track/README.md`.
- Correction de code délicate : la confier à un sous-agent `sonnet`.
- Archivage : `git mv docs/plans/59-arbres-hd docs/plans/archives/`, liens corrigés, commit.
- Livraison : dans `C:\Projets\RacingGame`, sur `main` à jour et propre, `git merge --no-ff feature/arbres-hd` puis `git push racinggame-github main`.
- Compte rendu : lister les essais en jeu restants (chaque essence de près et de loin ; fréquence d'images à sebring, 3151 chênes laurier ; palmiers à long_beach).
