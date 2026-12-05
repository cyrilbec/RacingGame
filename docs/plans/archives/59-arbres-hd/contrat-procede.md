# Contrat — procédé HD

Lu par les prompts 01 à 05. Modèle : `tools/content/blender/vegetation/hd_tree.py`, `hd_textures.py`, `species/live_oak.py`.

## Règles

- Le module d'essence ne contient que des données (charpente dessinée à la main d'après les photos, trouées, variantes, budgets, textures) et délègue à `hd_tree` ou `hd_palm`.
- Feuillu : une branche par touffe (rien ne flotte) ; rameaux en cartes hexagonales pliées au contour ajusté (4 triangles en LOD0, quads en LOD1 et LOD2) ; bois simplifié par Douglas-Peucker.
- Cartes : normales mêlant touffe et couronne, identiques des deux côtés ; sens des triangles tourné vers un observateur au sol (sinon le GLB rend gris) ; occlusion et teinte en couleur de sommet `ao`.
- Textures calculées (numpy, graine fixe, deux exécutions identiques). Les photos servent à observer : jamais copiées, découpées ni versionnées.
- Matériaux nommés `Bark`, `Leaves`, `Moss` (mousse facultative). Extras du LOD0 : `heightM`, `crownRadiusM`, `trunkRadiusM`.
- 3 variantes nettement différentes (miroir, rotation, échelle, suppression d'une charpentière ou de palmes).
- `content/vegetation/species.json` : garder `id`, rang, `kind` et `foliage` ; ajouter la carte de normales (`foliageNormal`), `"fixedCardNormals": true`, `"alphaMipScale": 0.04`.
- Pas de changement de `vegetation.json` ni du shader des autres essences.

## Budgets (triangles, LOD0 / LOD1 / LOD2) et dimensions

Valeurs actuelles des variantes ; viser hauteur et rayon de couronne à ±15 %, sauf si les photos l'imposent (à signaler).

| Essence | Budget | `heightM` | `crownRadiusM` | `trunkRadiusM` |
|---|---|---|---|---|
| `live_oak` (fait) | 15 000 / 5 000 / 1 200 | 14,6 | 13,5 | 1,07 |
| `laurel_oak` | 15 000 / 4 500 / 950 | 18,2 | 8,3 | 0,38 |
| `slender_oak` | 9 000 / 2 500 / 500 | 14,4 | 5,0 | 0,27 |
| `washingtonia` | 10 000 / 1 100 / 300 | 17,0 | 3,4 | 0,25 |
| `sabal` | 9 000 / 700 / 200 | 8,7 | 3,8 | 0,21 |

## Textures (plafonds)

Feuillage ou palmes et sa carte de normales : 2048 × 2048. Écorce et sa normale : 1024 × 2048. Mousse : 1024 × 1024. Feuillage : `leaves.png`, `leaves_n.png` ; palmes : `fronds.png`, `fronds_n.png`.

## Leçons de rendu

- Alpha regonflé par les mipmaps : sans `alphaMipScale` bas, les cartes rasantes deviennent des triangles pleins sombres.
- Mousse : rétro-éclairage faible, sinon crème. Feuillage : rugosité 0,85 dans le jeu.
- Ajustement de l'hexagone sans solution : déplacer la base du rameau ou élargir les marges.
- Une lumière ambiante saturée bleuit les ombres de la planche.
