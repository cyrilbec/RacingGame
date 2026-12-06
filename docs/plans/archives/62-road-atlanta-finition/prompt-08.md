# Prompt 08 — Buissons et conifères

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : cartes `alfie_bushes` (aplats gris, deux correctifs de matériau sans succès : ne pas en tenter un autre) remplacées par des `scrub` 3D ; conifères rendus en `slash_pine` au lieu de `slender_oak` ; décalques d'ombre des cartes (`tree_shadows`) masqués.
- Fichiers de départ : `tools/content/assetto_corsa/vegetation/road_atlanta.json`, `extract_card_trees.py` (en-tête, `cardSpecies` et `minHeightM` ~264-270), `content/stages/road_atlanta/vegetation.json`.
- Ajouter `alfie_bushes` aux cartes (essence `scrub`, hauteur minimale propre par une clé nouvelle ; sans elle, mêmes octets). Conifères : les reconnaître par matériau ou région d'atlas (2 images au plus à ouvrir) ; non séparables : le dire, ne pas deviner.
- Les 1676 arbres existants gardent position et taille ; seule l'essence des conifères change.
- `tree_shadows` et halos dans le ciel : `hiddenNodes` et `vegetation.alphaFloor` en fragment `materials_look` (garder l'expression `^TREESHADOWS` existante).
- Contrôles : tests Python de l'extraction ; extraction lancée deux fois : mêmes octets ; script comparant les 1676 positions. `verify_vegetation.gd` : prompt 12.
- Critère de sortie : buissons ajoutés, conifères reclassés, `replacesMaterials` dans « Acquis ».
