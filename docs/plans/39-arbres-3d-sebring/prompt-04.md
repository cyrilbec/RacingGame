# Prompt 04 — Palmiers Washingtonia et Sabal

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-especes.md](contrat-especes.md).

- Objectif : ajouter `washingtonia` et `sabal` (allures dans la table du contrat), en 3 variantes et 3 niveaux de détail chacune, avec leur planche.
- Fichiers de départ :
  - `tools/blender/vegetation/common.py` (`_tube_mesh`, `_cards_mesh`, `card_material`, export, aperçu) ;
  - `tools/blender/vegetation/species/live_oak.py` (forme d'un module d'essence).
- Géométrie (`build_parts`) :
  - **tronc** : `_tube_mesh` le long d'une courbe légèrement arquée, rayon renflé au pied (× 1,4 sur 0,6 m) ;
    - `sabal` : gaines en relief, petites lames croisées en losange, texture d'écorce propre ;
    - `washingtonia` : écorce annelée fine ;
  - **palme LOD0** : rachis (tube à 4 côtés, effilé) arqué vers le bas selon une parabole. Folioles en bandes de 2 triangles de large, découpées dans `fronds.png`, une texture d'éventail dessinée avec numpy. Pli central en V de 15° ;
  - **couronne** : phyllotaxie de 137,5°. Les palmes jeunes sont dressées, les vieilles tombantes. `washingtonia` porte en plus une jupe de 15 palmes sèches brunes plaquées sous la couronne ;
  - **ombrage** : ombrage interne (`ao`) et normales sphériques de la couronne, comme le feuillage des chênes. Revers non retourné.
- LOD1 / LOD2 : palmes en cartes courbées, selon le contrat.
- Lancer `-Species washingtonia`, puis `-Species sabal`. Relire chaque planche.
- Scénarios d'itération : aucun. Fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : 2 × 3 `.glb` dans les budgets, textures et deux planches. **Règle `rendu`**.
- Acquis à proposer : triangles LOD0 ; `heightM` / `crownRadiusM` par variante.
