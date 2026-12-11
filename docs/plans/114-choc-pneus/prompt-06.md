# Prompt 06 — Manifestes des 4 circuits avec piles de pneus

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-generateur.md](contrat-generateur.md).

- Objectif et périmètre : copier le profil `tire-row` recalibré de `tools/content/trackside/lots/sebring_physics.json` dans les lots `daytona_physics.json`, `long_beach_physics.json`, `road_atlanta_physics.json` ; régénérer les 4 `content/stages/<id>/trackside_physics.json` avec les commandes du contrat. Aucun changement de code.
- Fichiers de départ : les 4 lots `tools/content/trackside/lots/<id>_physics.json`, `tools/content/trackside/build_physics_pilot.py` (options `--families`, `--auto-link`).
- Ne pas modifier les scénarios ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=ChocPneus|TireBarrier|Trackside` (le chargement de chaque manifeste ne doit rendre aucun diagnostic). `ChocPneus` doit rester vert : il vise `sebring-tires-5418` par identifiant.
- Critère de sortie : scénarios verts ; Acquis : par circuit, nombre de barrières écrites et rejets par raison (rapport du générateur).
