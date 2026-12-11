# Prompt 05 — Générateur : liaison automatique des piles de pneus

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-generateur.md](contrat-generateur.md).

- Objectif et périmètre : option `--auto-link tireBarrier`, rejets comptés par raison, `validate_profile()` qui accepte `unloadEnergyFraction`, rapport de sortie, deux tests. Ne régénère aucun manifeste de `content/` (prompts 03 et 06).
- Fichiers de départ : `tools/content/trackside/build_physics_pilot.py` (`tire()` ~105-133, `materialize()` ~135, `validate_profile()` ~152, `apply_corrections()` ~177-255, `main()` ~263, option `--families` du plan 113), `tools/content/trackside/pilot_inventory.py` (`detect()` et `family()` ~34-42), `tools/content/trackside/test_physics_pilot.py`.
- Contrôle à faire, sans écrire de fichier : exécuter le générateur avec `--auto-link tireBarrier` sur les 4 circuits vers une sortie temporaire (`--output` dans le dossier scratch, hors dépôt) pour relever le rapport.
- Tests : `python -I -m pytest tools/content/trackside/test_physics_pilot.py` (ou la commande que le fichier de tests utilise déjà).
- Critère de sortie : tests verts ; Acquis : par circuit, segments liés automatiquement et rejets par raison ; nom exact de l'option.
