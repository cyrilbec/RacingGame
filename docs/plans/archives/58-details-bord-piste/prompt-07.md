# Prompt 07 — Placement des objets et retrait des originaux

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-objets.md](contrat-objets.md), [contrat-glb.md](contrat-glb.md).

- Objectif : `tools/content/trackside/place_objects.py` écrit `content/stages/sebring/trackside.json` pour le lot et retire du GLB les triangles remplacés (appelé par `build-trackside.ps1`).
- D'abord un inventaire imprimé (composantes connexes du lot, dimensions, nombre) pour les textures `SEBRING_TYRESTACKS_1`, `SEBRING_TYREBARRIERFRONTS_1`, `SEBRING_ARMCO_BARRIERS_1`, `SEBRING_FENCEPOSTS_1`.
- Hypothèse à vérifier : pneus = composantes de diamètre 0,5 à 0,8 m (pneu ou pile : un `tyre` par tranche de 0,22 m de hauteur) ; glissière = composantes allongées, remplacées par `armco_rail` tous les 2 m le long de leur axe et à leur hauteur, `armco_post` aux jonctions ; poteaux = composantes d'emprise < 0,4 m et hauteur > 1 m (`fence_post`). Panneaux de grillage conservés. Famille qui ne s'y prête pas : adapter si la règle reste simple, sinon la laisser d'origine et le dire ; deux familles écartées : `Bloqué`.
- Rien hors du lot ni sans remplaçant n'est retiré. `obstacles.json` et `terrain.bin` inchangés.
- Test : `test_place_objects.py` sur maillages synthétiques (pile de 4, glissière courbe, poteau).
- Contrôles : écart d'emprise original / instances par famille (p95 < 0,15 m) ; `build-trackside.ps1 -Stage sebring` deux fois, résultat identique.
- Critère de sortie : `trackside.json` commité ; instances par objet, triangles retirés du GLB dans « Acquis ».
