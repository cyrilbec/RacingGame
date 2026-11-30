# Prompt 05 — Import kn5 → GLB

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-repere.md](contrat-repere.md), [contrat-modele.md](contrat-modele.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : `tools/assetto_corsa/import_ac_car.py` (outil du contrat de modèle) et la GLB de la Cup dans `src/RacingGame.Client/vehicles/porsche_992_gt3_cup/porsche_992_gt3_cup.glb`.
- Fichiers de départ : `tools/assetto_corsa/kn5.py`, `ac_visual.py` (`export_textured_glb` ~l.291, `_texture` ~l.213, `_encode` ~l.64), `tools/blender/prepare_amg_gt3.py` (`rewrite_glb` ~l.259, référence de nommage), `tools/glb_geometry.py`.
- Table de renommage : `tools/assetto_corsa/maps/porsche_992_gt3_cup.json`, construite d'après les noms de `contrat-inventaire.md` et la table « Nommage attendu ». Les marqueurs (`DriverEye`, `WiperPivot`, `WiperMotor`, `BrakeLight*`) ne sont pas dans la GLB : leurs positions converties (repère GLB) vont dans « Acquis » pour le prompt 06.
- Factoriser plutôt que copier ce qui sert aussi aux circuits ; `import_ac_track.py` garde son comportement.
- Tests : `tools/assetto_corsa/test_import_ac_car.py` (`unittest`) : conversion de repère sur `DRIVEREYES` (x_GLB = −0,323), rugosité = 1 − G, et sur la GLB produite les contrôles géométriques du contrat.
- Taille : GLB ≤ 60 Mo (sinon la règle du contrat). Ne pas lancer Godot : l'import Godot se fait au prompt 06.
- Scénarios d'itération : aucun (`python -I -m unittest tools/assetto_corsa/test_import_ac_car.py`) ; fin de prompt : headless complet.
- Critère de sortie : tests verts ; GLB produite, taille et nombre de matériaux dans « Acquis » ; nœuds non trouvés listés.
