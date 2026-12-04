# Prompt 02 — Bibliothèque Blender et chêne de Virginie

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-especes.md](contrat-especes.md).

- Objectif :
  - transformer le prototype en bibliothèque avec lanceur sans interface ;
  - produire `live_oak` en 3 variantes et 3 niveaux de détail, avec textures et planche.
- Fichiers de départ : `tools/blender/vegetation/live_oak.py`, en entier :
  - squelette : `build_skeleton`, `_fill_dome`, `_children`, `_pinch` ;
  - textures : `leaf_atlas`, `moss_texture` ;
  - matériaux : `card_material` (revers non retourné) ;
  - cartes : `build_foliage`, `build_moss` ;
  - aperçu : `setup_preview`.
- Étapes :
  1. Découper le prototype en `common.py` + `species/live_oak.py` (`PARAMS = {height: 13, spread: 12}`). Le rendu doit rester identique : même graine, mêmes nombres de cartes à ±0.
  2. Remplacer `_curve_mesh` par `_tube_mesh`, UV comprises. Écorce `bark.png` / `bark_n.png` dessinée avec numpy :
     - albédo : sillons verticaux sombres, dans la teinte du prototype (`0,016 → 0,075` en linéaire) ;
     - normale : déduite de la hauteur des sillons ;
     - raccord horizontal et vertical vérifié.
  3. LOD1 et LOD2 selon la table du contrat, puis export glTF (`bpy.ops.export_scene.gltf`, format GLB, couleurs de sommet, normales, `extras`). Contrôle des budgets : dépassement = code non nul.
  4. `build.py`, `build-vegetation.ps1`, planche. Supprimer `live_oak.py`.
- Lancer `./tools/blender/vegetation/build-vegetation.ps1 -Species live_oak`. Relire la planche (outil `Read` sur le PNG) : une silhouette ou une couleur qui s'éloigne du prototype validé se corrige avant le compte rendu.
- Scénarios d'itération : aucun (outil Blender). Fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : `src/RacingGame.Client/vegetation/live_oak/` contient 3 `.glb` dans les budgets et 5 textures, plus `artifacts/vegetation/live_oak-planche.png`. **Règle `rendu`**.
- Acquis à proposer : triangles par niveau (variante 0) ; `heightM` et `crownRadiusM` des 3 variantes ; durée de construction.
