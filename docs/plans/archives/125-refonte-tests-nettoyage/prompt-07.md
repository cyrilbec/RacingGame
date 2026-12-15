# Prompt 07 — Scripts Godot dans tests/godot

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-test-ps1.md](contrat-test-ps1.md).

- **Objectif** :
  - `git mv` de chaque `tools/godot/verify_*.gd` vers `tests/godot/`, **sauf `verify_vehicle.gd`**, qui reste dans `tools/godot/` : sept outils de `tools/godot` le préchargent ;
  - dans les scripts déplacés, `preload("verify_vehicle.gd")` devient `preload("../../tools/godot/verify_vehicle.gd")`, et un `extends "verify_…gd"` reste relatif à `tests/godot/` ;
  - `verify_trackside_geometry.gd` et `verify_water_film.gd` suivent l'action de `docs/plans/125-refonte-tests-nettoyage/retraits.md` ;
  - créer `tests/godot/README.md` : une ligne par script (ce qu'il vérifie, ses arguments). Cette ligne est reprise de `tools/README.md`, section « Scénarios Godot », qui ne garde qu'un renvoi.
- **Références** : `rg -l "tools/godot/verify_|tools\\\\godot\\\\verify_" -g "!docs/plans/archives/**"`, puis chaque fichier trouvé est corrigé. Cela concerne `tools/verify.ps1` (dossier de base des scripts), `tools/godot/verify-vegetation.ps1`, `tools/content/assetto_corsa/validate-ac-track.ps1`, `tools/rg-only-map.txt`, les docs, les commentaires du client Godot, et `.claude/skills/auto-plan/preuves.md`. Aucun `verify_vehicle.gd` n'est renommé.
- **Validation** :
  - lancer un seul script par la commande actuelle de `verify.ps1` : `verify_free_camera.gd`, ou à défaut le premier script sans rendu de la liste ;
  - `godot --check-only` (ou un chargement à vide) sur chaque script déplacé, si le binaire le permet ; sinon le dire ;
  - `python -I tools/check_docs.py` sans nouvelle erreur ;
  - aucune autre passe Godot.
- **Critère de sortie** : commit `test(plan 125): scripts Godot dans tests/godot`.
