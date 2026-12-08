# Prompt 01 — Outil de calcul de la ligne mur/sol

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-geometrie.md](contrat-geometrie.md).

- Objectif et périmètre : écrire `build_wall_foot.py` (calcul des bandes et écriture de `wallfoot.json`, sans `instances`) et ses tests. Ne générer aucun circuit.
- Fichiers de départ : `tools/content/glb_geometry.py` (`GlbGeometry`, `SurfaceIndex`) ; `tools/content/trackside/build_marks.py` (`main`, `write_ribbons` ~436-475) ; `place_objects.py` (`write_instances` ~419) ; `test_build_marks.py` (forme des tests). Format de sortie : `{"schemaVersion":1,"ribbons":[{"kind","rows","widthMeters","opacity","tone"}]}`, repère Godot (x, y, z) = (-iso.y, iso.z, -iso.x).
- Tests d'abord : tous les cas de référence du contrat.
- Scénarios d'itération : aucun `RG_ONLY` ; `python -I tools/content/trackside/test_build_wall_foot.py`.
- Critère de sortie : tests verts ; section ajoutée à `tools/content/trackside/README.md`.
