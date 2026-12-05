# Prompt 12 — Finalisation et essai en jeu

Modèle : Haiku, thinking low

- Objectif : documentation, validation ciblée, archivage. Pas de nouvelle fonctionnalité.
- Documentation : `content/stages/README.md` (ligne `kerbs.json` et `trackside.json` dans « Données d'une spéciale ») ; `docs/PHYSICS.md`, paragraphe des vibreurs (~42) : dents moyennées sur l'empreinte, pas et hauteur par bande.
- Validation (exception : ni suite headless complète ni `verify-quick.ps1`, consigne utilisateur ; l'écrire dans le compte rendu) : `RG_ONLY=dents :|pneu|empreinte|frontière|architecture|json`, `verify_trackside.gd`, `verify_vegetation.gd`, `verify_wet_track.gd`, tests Python de `tools/content/trackside/` et `road_uv`, `python -I tools/check_docs.py`, `python -I tools/check_plans.py`, `build-trackside.ps1 -Stage sebring` puis capture `-Tag bord-final -Compare bord-avant`.
- Correction délicate : la confier à un sous-agent `sonnet`.
- Archivage : checklist de `docs/plans/README.md` (sans le merge).
- Compte rendu, à ajouter pour l'utilisateur : essai en jeu dans ce worktree (Porsche 992 GT3 R, Sebring, entre 980 et 1220 m) : mordre le vibreur à dents à 60, 100 et 150 km/h (vibration nette au volant et au son, voiture stable), regarder pneus, glissière et poteaux de près ; réglages `pitchMeters` et `heightMeters` du fichier de lot, rejoués par `build_kerbs.py` puis `build-trackside.ps1`. Après le merge, dans le dépôt principal : `./tools/content/build-trackside.ps1 -Stage sebring -Store`.
