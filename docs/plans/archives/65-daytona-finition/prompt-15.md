# Prompt 15 — Finalisation, essai en jeu et rangement

Modèle : Haiku, thinking low

- Objectif : documentation, contrôles ciblés, archivage. Pas de nouvelle fonctionnalité.
- Documentation : section Daytona de `content/stages/README.md` et README des outils (`dressing/daytona_patches.json`, `dressing/daytona_horizon.json`, clés ajoutées d'après « Acquis »).
- Validation : `RG_ONLY=dents :|json|frontière|architecture`, `python -I -m unittest discover -s tools/content/trackside -p "test_*.py"`, `python -I tools/check_docs.py`, `python -I tools/check_plans.py`. Ni suite headless complète ni `verify-quick.ps1` : le dire.
- Archivage (checklist de `docs/plans/README.md`, sans merge) seulement si tous les prompts sont `Fait` ; sinon le dire.
- Compte rendu, à ajouter pour l'utilisateur : essai dans ce worktree (client reconstruit, 992 GT3 R, Daytona `sportscar`, un tour complet au sec puis sous la pluie) : vibreurs au volant (banking compris), murs de pneus, murs et glissières de près, herbe et accotements à contre-jour, chaussée et voie des stands, tunnel et passerelles, tribunes et public, infield et camping, palmiers et pins, horizon, fluidité ; défauts parqués et zones non traitées d'après « Acquis ».
- **Rangement obligatoire après l'essai et la fusion** (demande de l'utilisateur : les fichiers de `content/` doivent être au magasin avant de supprimer le worktree). Le compte rendu donne cette suite, à lancer dans le dépôt principal (`-Store` et `-Collect` y sont réservés) : `git merge --no-ff feature/daytona-finition` ; `./tools/content/build-trackside.ps1 -Stage daytona -Store` ; `./tools/content/sync-assets.ps1 -Collect` ; `./tools/content/sync-assets.ps1 -Check` (code 0 exigé) ; `git status` sans fichier de `content/stages/daytona` ni de `content/trackside` non suivi ; puis seulement `git worktree remove ../RacingGame-daytona-finition`. Un écart du `-Check` : ne pas supprimer le worktree.
- Correction délicate : `Bloqué (échec : …)`, l'escalade s'en charge.
