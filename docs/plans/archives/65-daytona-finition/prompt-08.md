# Prompt 08 — Arbres, buissons et palmiers

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : cartes d'arbres et de buissons du mod (`veg_dayt_treewall_001` à `003`, `veg_nurb_x_bush_common_b_medium__001`, `veg_nurb_x_tree_*`, `prototype_veg_x_tree_a_001`, palmiers `veg_x_tree_palm_b_004`, `veg_tree_palm_d_card_001`, `veg_x_tree_palm_h_leaves_001`) remplacées par des arbres 3D de Floride (`washingtonia`, `sabal`, `saw_palmetto`, `slash_pine`, `scrub`) ; décalques d'ombre des cartes masqués.
- Fichiers de départ : `tools/content/assetto_corsa/vegetation/daytona.json`, `extract_card_trees.py` (en-tête, `cardSpecies`, `minHeightM`), `content/stages/daytona/vegetation.json` (711 arbres, 6 matériaux remplacés).
- D'abord relever par script les cartes déjà remplacées (`replacesMaterials`) et celles qui restent (nombre, taille). Essence par carte : par matériau ou région d'atlas (2 images au plus à ouvrir) ; non séparables : le dire, ne pas deviner. Buissons : `scrub` avec hauteur minimale propre par une clé nouvelle ; sans elle, mêmes octets.
- Les 711 arbres existants gardent position et taille ; seule l'essence peut changer.
- Halos dans le ciel et ombres de cartes : `hiddenNodes` et `vegetation.alphaFloor` en fragment `materials_look` (garder les expressions existantes).
- Contrôles : tests Python de l'extraction ; extraction lancée deux fois : mêmes octets ; script comparant les 711 positions. `verify_vegetation.gd` : prompt 12.
- Critère de sortie : arbres et buissons ajoutés, essences, `replacesMaterials` dans « Acquis ».
