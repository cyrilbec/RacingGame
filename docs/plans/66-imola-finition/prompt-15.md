# Prompt 15 — Finalisation, essai en jeu et rangement

Modèle : Haiku, thinking low

- Objectif : documentation, contrôles ciblés, archivage. Pas de nouvelle fonctionnalité.
- Documentation : section Imola de `content/stages/README.md` et tableau du README des outils de végétation (trois essences) et README des outils (`dressing/imola_2024_patches.json`, `dressing/imola_2024_horizon.json`, `lots/imola_2024.json`, clés ajoutées d'après « Acquis ») ; attribution CC-BY conservée.
- Validation : `RG_ONLY=dents :|json|frontière|architecture`, `python -I -m unittest discover -s tools/content/trackside -p "test_*.py"`, `python -I tools/check_docs.py`, `python -I tools/check_plans.py`. Ni suite headless complète ni `verify-quick.ps1` : le dire.
- Archivage (checklist de `docs/plans/README.md`, sans merge) seulement si tous les prompts sont `Fait` ; sinon le dire.
- Compte rendu, à ajouter pour l'utilisateur : essai dans ce worktree (client reconstruit, 992 GT3 R, Imola 2024, un tour complet au sec puis sous la pluie) : vibreurs au volant, murs de pneus, murs et glissières de près, herbe et dégagements à contre-jour, chaussée et voie des stands, tribunes et public, paddock, arbres et horizon, fluidité ; défauts parqués et zones non traitées d'après « Acquis ».
- **Rangement obligatoire après l'essai et la fusion** (les fichiers de `content/` doivent être au magasin avant de supprimer le worktree). Le compte rendu donne cette suite, à lancer dans le dépôt principal (`-Store` et `-Collect` y sont réservés) : `git merge --no-ff feature/imola-finition` ; `./tools/content/build-trackside.ps1 -Stage imola_2024 -Store` ; `./tools/content/sync-assets.ps1 -Collect` ; `./tools/content/sync-assets.ps1 -Check` (code 0 exigé) ; `git status` sans fichier de `content/stages/imola_2024` ni de `content/trackside` non suivi ; `git status` sans fichier non suivi de `content/vegetation` ; puis seulement `git worktree remove ../RacingGame-imola-finition`. Un écart du `-Check` : ne pas supprimer le worktree.
- Correction délicate : `Bloqué (échec : …)`, l'escalade s'en charge.
