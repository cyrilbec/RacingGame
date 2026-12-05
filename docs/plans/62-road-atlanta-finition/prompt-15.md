# Prompt 15 — Finalisation et essai en jeu

Modèle : Haiku, thinking low

- Objectif : documentation, contrôles ciblés, archivage. Pas de nouvelle fonctionnalité.
- Documentation : section Road Atlanta de `content/stages/README.md` et README des outils (liste `kerbs.material`, clé `rural`, `dressing/road_atlanta_patches.json`, clés ajoutées d'après « Acquis »).
- Validation : `RG_ONLY=dents :|json|frontière|architecture`, `python -I -m unittest discover -s tools/content/trackside -p "test_*.py"`, `python -I tools/check_docs.py`, `python -I tools/check_plans.py`. Ni suite headless complète ni `verify-quick.ps1` : le dire.
- Archivage (checklist de `docs/plans/README.md`, sans merge) seulement si tous les prompts sont `Fait` ; sinon le dire.
- Compte rendu, à ajouter pour l'utilisateur : essai dans ce worktree (client reconstruit, 992 GT3 R, Road Atlanta, un tour complet au sec puis sous la pluie) : vibreurs au volant, murs de pneus, murs et grillages de près, herbe et gravier à contre-jour, chaussée et stands, ponts et virage 10, public sur les buttes, buissons, forêt à l'horizon, fluidité ; défauts parqués et zones non traitées d'après « Acquis ».
- Après le merge, dans le dépôt principal : `./tools/content/build-trackside.ps1 -Stage road_atlanta -Store` puis `./tools/content/sync-assets.ps1 -Collect`.
- Correction délicate : `Bloqué (échec : …)`, l'escalade s'en charge.
