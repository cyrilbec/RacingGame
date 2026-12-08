# Prompt 04 — Finalisation

Modèle : Haiku, thinking low (mécanique : documentation, validation, archivage).

- Objectif et périmètre : documenter l'option (`src/RacingGame.Launcher/README.md`, section Rendu), lancer la suite headless complète et `./tools/verify-quick.ps1 -HeadlessOnly`, corriger ce qui relève de ce plan, puis archiver le dossier du plan.
- Commande headless : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles`.
- Ne pas ajouter de fonctionnalité. Une régression se corrige dans le prompt qui l'a causée ; si elle vient d'ailleurs, la signaler sans la corriger.
- Godot : validation complète seulement si la console Godot est disponible ; sinon le dire dans le compte rendu.
- Archivage : `git mv docs/plans/93-perf-graphique docs/plans/archives/93-perf-graphique`, liens corrigés, commit `docs(plan 93): archivage`.
- Critère de sortie : suite headless passée, `check_plans.py` sans erreur, dossier archivé.
- Essai en jeu à demander à l'utilisateur : ouvrir le lanceur, page Rendu, activer « Performances graphiques », lancer une session Godot puis Unreal, vérifier l'overlay et son désactivage.
