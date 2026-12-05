# Prompt 09 — Relevé des joints de Sebring

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-dalles.md](contrat-dalles.md), [contrat-rubans.md](contrat-rubans.md), [contrat-lot.md](contrat-lot.md).

- Objectif : `tools/content/trackside/build_slabs.py --stage content/stages/sebring --frames artifacts/road-uv/sebring/road_frames.json` écrit `slabs.json` et les rubans `joint` de `ribbons.json`.
- Béton : matériaux `ac_ml_7`, `ac_ml_11`, `ac_ml_19`, `ac_ml_28` (`content/stages/sebring/materials.json`, textures `materials/`). Lecture du GLB : `tools/content/glb_geometry.py` ; état d'origine comme `build_kerbs.py`.
- D'abord imprimer par matériau : surface, stations couvertes, joints trouvés, espacement médian, saut médian de `terrain.bin`. Le tirage suit la section « Relevé et amplitude ».
- Contrôle d'alignement : image (UV) d'un échantillon de 5 joints superposée à la texture, écart < 3 cm.
- Test : `test_build_slabs.py` (quad synthétique à joint connu). Scénario `dalles : sebring` (paquet chargé, chaque joint répond). Recaler `stage:sebring` si `json` n'échoue que là.
- Moins de 50 joints ou texture sans lignes exploitables : `Bloqué` avec l'inventaire.
- Scénarios d'itération : `RG_ONLY=dalles :|json`.
- Critère de sortie : fichiers commités ; mesures dans « Acquis ».
