# Prompt 27 — Finalisation et essai en jeu

Modèle : Haiku, thinking low

- Objectif : documentation, contrôles ciblés, archivage. Pas de nouvelle fonctionnalité.
- Documentation : `content/stages/README.md` (`slabs.json`, `ribbons.json`, `dressing.json`, clés d'aspect) ; `docs/PHYSICS.md` (joints) ; `tools/content/trackside/README.md` (chaîne, lots, générateurs, ajout d'un circuit : le plan 61 s'en sert) ; `Track/README.md` du client.
- Validation (exception à `AGENTS.md`, à écrire dans le compte rendu) : `RG_ONLY=dents :|dalles :|json|frontière|architecture`, `python -I tools/check_docs.py`, `python -I tools/check_plans.py`.
- Archivage : checklist de `docs/plans/README.md`, sans merge.
- Compte rendu, à ajouter pour l'utilisateur : essai dans ce worktree (992 GT3 R, Sebring) : vibreurs à 60, 100 et 150 km/h, ligne droite béton et dernier virage (joints au volant), pneus de près et transition à 60 m, paddock, public, pluie. Après le merge, dans le dépôt principal : `./tools/content/build-trackside.ps1 -Stage sebring -Store` puis `./tools/content/sync-assets.ps1 -Collect`.
- Correction délicate : `Bloqué (échec : …)`, l'escalade s'en charge.
