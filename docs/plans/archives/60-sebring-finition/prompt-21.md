# Prompt 21 — Palmier nain et buissons

Modèle : Sonnet, thinking medium

- Objectif : essences `saw_palmetto` (Serenoa repens) et `scrub` (buisson dense) au procédé de `content/vegetation/README.md`, « Méthode d'ajout d'une essence » ; ajouter en fin de `species.json` (le rang fixe la graine).
- Socle : `tools/content/blender/vegetation/hd_palm.py` pour le palmier nain, `hd_tree.py` pour le buisson. Corriger au passage la mention contradictoire de `palm.py` / `hd_palm.py` dans le README.
- Photos : `C:\Projets\RacingGame-ressources\references\sebring\`. Planches Blender, trois itérations au plus par essence.
- Budgets : `common.py` (`BUDGETS`) ; buisson au tiers d'un arbre.
- Contrôles : `build-vegetation.ps1 -Species <id>`, import Godot puis relance (mipmaps), `tools/godot/verify-vegetation.ps1`.
- Critère de sortie : planches regardées ; dimensions et triangles par niveau dans « Acquis ». Aucun placement ici.
