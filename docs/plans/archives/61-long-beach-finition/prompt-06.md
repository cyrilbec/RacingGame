# Prompt 06 — Murs béton

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : blocs avec joints, arêtes écaillées, coulures, traces de pneus et de peinture à hauteur de roue ; fin du blanc brûlé (albédo et `look.exposure`).
- Surexposition : causes lues dans l'inventaire (part de pixels blancs, émission, `COLOR_0`) et le matériau.
- Pas de blocs instanciés : matériau, shader et décalques seuls (les murs ne bougent pas).
- Les affiches des murs gardent leur texture, nettes (anisotropie).
- Fichiers de départ : `content/stages/long_beach/materials_look.json` (famille `beton`), `Track/TrackSurface.gdshader`, `SurfaceDetail.gdshaderinc`. Réglages pilotés par clé : les autres circuits ne changent pas.
- Contrôles : `python -I -m json.tool` sur chaque JSON modifié ; python -I -m unittest discover -s tools/content/trackside -p "test_*.py" ; `verify_stage_materials.gd` (Godot, un seul processus à la fois).
- Critère de sortie : matériaux traités et réglages dans « Acquis ».
