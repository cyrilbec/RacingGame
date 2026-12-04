# Contrat — arbres 3D de Long Beach

Lu par les prompts 03 et 04. Script : `tools/content/assetto_corsa/extract_card_trees.py` (`Glb` ~34, `cards_of` ~124, `merge_cards` ~146, `distance_to_axis` ~181, `extract` ~194, `main` ~326). Repère de sortie : Godot, `y` vertical.

## Liste CSP

Fichier `C:\Projets\RacingGame-ressources\ac_tracks\long_beach_2024\extension\csp_trees\tree_pos_3D.txt` (328 arbres). Ligne utile, regex (Python) :

`^\s*tree:\s*([A-Za-z0-9_]+)\.bin\s*;\s*([-\d.]+)\s*,\s*([-\d.]+)\s*,\s*([-\d.]+)\s*;.*?size=\s*([\d.]+)`

Autres lignes ignorées. Conversion AC → Godot : `(x, y, z) → (z, y, −x)`.
Cas : `tree:palmtrees.bin;	622.09,2.42,-82.58;	size= 1.00;` → Godot `(−82.58, 2.42, −622.09)`, taille 1,00.

| Nom CSP | `species` | Hauteur de base H |
|---|---|---|
| `palmtrees` | `washingtonia` | 15 m |
| `sycamoretrees` | `live_oak` | 15 m |
| `elmtrees` | `laurel_oak` | 15 m |
| `beechtrees` | `laurel_oak` | 15 m |

## Inventaire (prompt 03)

Option `--inventory` (sans écriture de `vegetation.json`) et option `--csp-list <fichier>` :
- Matériaux d'arbres : matériaux du GLB dont le nom correspond à `(?i)palm|tree|leaf|leaves|frond|trunk|bark|foliage`.
- Groupes : primitives de ces matériaux regroupées par `merge_cards` (rayon `MERGE_M`). Par groupe : centre (x, z), pied `y` min, hauteur, triangles.
- Sortie JSON (`--report`) : par matériau, nombre de groupes, triangles médians par groupe, hauteur médiane ; au total, `kn5Groups`, `cspTrees`, `cspMatched` (positions CSP ayant un groupe à moins de 3 m en plan), `kn5Matched` (groupes ayant une position CSP à moins de 3 m), `medianTrianglesPerGroup`, et `rule` (ci-dessous).

## Règle de choix (appliquée telle quelle au prompt 04)

- `R1` (liste CSP) si `cspMatched ≥ 0,70 × cspTrees` **et** `kn5Matched ≥ 0,70 × kn5Groups`.
- Sinon `R2` (cartes, comme Sebring) si `medianTrianglesPerGroup ≤ 16`.
- Sinon `BLOQUE`.

## Production (prompt 04)

R1 : option `--csp-list` en mode production. Un arbre par position CSP :
- groupe `.kn5` apparié (le plus proche à moins de 3 m) : `x`, `z` du groupe, `y` = pied du groupe − `FOOT_DROP_M`, `heightM` = hauteur du groupe ;
- sinon : position CSP convertie, `heightM` = H × `size` ;
- puis la suite inchangée de `extract` : filtre à la demi-largeur de `rubber`, `rMaxM`, chêne étroit, tri, `variant` et `yawDeg` à graine fixe, rapport, planche ;
- `replacesMaterials` = tous les matériaux d'arbres de l'inventaire.

R2 : config `tools/content/assetto_corsa/vegetation/long_beach.json` sur le modèle de `vegetation/sebring.json`, `roadCheck` = un matériau d'asphalte du GLB ; aucune option nouvelle.

Dans les deux cas : sortie de Sebring identique (régénérer, comparer octet à octet).
