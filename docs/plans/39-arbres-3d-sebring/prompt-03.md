# Prompt 03 — Chêne laurier et chêne élancé

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-especes.md](contrat-especes.md).

- Objectif : ajouter les essences `laurel_oak` et `slender_oak` (allures dans la table du contrat), en 3 variantes et 3 niveaux de détail chacune, avec leur planche.
- Fichiers de départ :
  - `tools/blender/vegetation/species/live_oak.py` (modèle de `PARAMS` et `skeleton`) ;
  - `tools/blender/vegetation/common.py` (`_grow`, `_children`, `_fill_dome`, `leaf_atlas`).
- Pas de copie de `live_oak` : les silhouettes doivent se distinguer à 100 m.
  - `laurel_oak` : dôme rond plus haut que large, tronc droit visible jusqu'à 4 m ;
  - `slender_oak` : couronne ovoïde étroite, tronc droit.
  - `_fill_dome` prend un rapport hauteur/envergure. Pour `slender_oak`, rayon horizontal du dôme = `spread · 1,1`, avec `spread = 3`.
  - Atlas de feuilles propre à chaque essence : `leaf_atlas` paramétré (rapport des feuilles, palette). Palette `laurel_oak` 15 % plus claire et plus jaune que `live_oak`.
- Lancer `-Species laurel_oak`, puis `-Species slender_oak`. Relire chaque planche.
- Scénarios d'itération : aucun. Fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : 2 × 3 `.glb` dans les budgets, textures et deux planches. **Règle `rendu`** (les deux planches).
- Acquis à proposer : triangles LOD0 ; `heightM` / `crownRadiusM` par variante.
