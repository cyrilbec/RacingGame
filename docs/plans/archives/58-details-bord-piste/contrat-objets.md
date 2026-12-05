# Contrat — bibliothèque et placement des objets de bord de piste

Lu par les prompts 06, 07, 08.

## Bibliothèque `content/trackside/`

`assets.json` : `{"schemaVersion":1,"assets":[{"id":"tyre","file":"tyre/tyre.glb"}, …]}`. Chaque GLB a trois nœuds `LOD0`, `LOD1`, `LOD2`. Repère GLB, Y haut, mètres. Textures CC0 de 2048 px au plus, à côté du GLB ; `SOURCES.md` : fichier, URL, licence, date. Aucune image du mod dans la bibliothèque.

| id | Forme et origine | Triangles max LOD0 / 1 / 2 |
|---|---|---|
| `tyre` | pneu couché, Ø 0,65, hauteur 0,22 ; origine au centre de la face basse | 800 / 200 / 40 |
| `armco_rail` | lisse à deux ondes, longueur 2 m sur X (−1 à +1), face piste vers +Z, hauteur 0,31 ; origine au centre | 600 / 120 / 12 |
| `armco_post` | poteau métallique, hauteur 1,0 ; origine au sol | 200 / 60 / 12 |
| `fence_post` | poteau de grillage avec attaches, hauteur 1,0 (mis à l'échelle en Y) ; origine au sol | 300 / 80 / 12 |

## `content/stages/<id>/trackside.json` (suivi par git)

`{"schemaVersion":1,"instances":[{"asset":"tyre","x":0,"y":0,"z":0,"yawDeg":0,"scale":[1,1,1],"tint":[1,1,1]}]}`

Repère Godot (Y haut), comme `vegetation.json`. `tint` : couleur linéaire qui multiplie l'albédo (couleur moyenne de l'objet d'origine pour les pneus et les lisses).

## Rendu Godot

Un `MultiMeshInstance3D` par (objet, cellule de 25 m, niveau), niveau choisi par `visibility_range` : LOD0 de 0 à 30 m, LOD1 de 30 à 90 m, LOD2 au-delà. LOD2 sans ombre.
