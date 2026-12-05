# Contrat — arbres 3D de Long Beach

Lu par les prompts 03 et 04. Script : `tools/content/assetto_corsa/extract_card_trees.py` (`Glb` ~45, `components` ~135, `cards_of` ~156, `merge_cards` ~168, `classify_card` ~188, `extract` ~216, `inventory` ~354, `main` ~430). Repère de sortie : Godot, `y` vertical.

## Décision (amendée au prompt 03, mesures du 2026-12-05)

Méthode : **remplacer seulement les arbres en cartes** du GLB par les essences 3D existantes, comme Daytona (`cardSpecies`) ; **garder tels quels** les arbres déjà en vrais maillages 3D du mod. La liste CSP est abandonnée (information seulement).

Mesures qui fondent la décision :
- Arbres 3D du mod : 663 troncs `PalmTrunk` (324 triangles chacun, 12,3 m) portant 423 couronnes `Tree_Palm_G_001_a.001` (4 792 triangles) et 47 `VEG_Tree_Palm_Top_001_Leaves.001` (14 379) ; 17 pins (`VEG_Tree_Pine_*`, ~2 000 triangles). Ce sont de vrais volumes : rien à remplacer.
- Arbres en cartes (4 à 64 triangles par arbre, quads plans) : 7 matériaux, 682 arbres retenus, 1,7 % au plus à moins de 3 m d'un tronc 3D (pas de doublon).
- Liste CSP (`tree_pos_3D.txt`, désactivée dans le mod) : repère du contrat confirmé (meilleur des 8 permutations d'axes ; décalage optimal (−0,25 ; 0,25) m ; rotation 0° ; échelle 1,00 ; 0,95 et 1,05 font 13 % et 11 %). Pourtant 33 % seulement des 328 positions ont un arbre du GLB à moins de 3 m (inventaire : 96/328 sur les arbres de 4 m et plus), médiane 6,7 m, histogramme étalé (0–1 m : 33 ; 1–3 m : 76 ; 3–10 m : 82 ; 10–50 m : 128 ; > 50 m : 9). C'est un placement indépendant, pas une copie des arbres affichés : règle R1 abandonnée.
- Tentative précédente (21 %, médiane 5 116 triangles, `BLOQUE`) faussée par le regroupement : primitives entières fusionnées (une primitive porte jusqu'à des centaines d'arbres sur 600 m), 28 matériaux `streetsign*` en faux positifs (« s**tree**t »), et cartes en étoile dont chaque triangle a ses sommets (1 296 groupes au lieu de 243 pour `trees_B`).

Ce qu'elle abandonne : la liste CSP (positions et essences) ; le remplacement des palmiers 3D du mod par `washingtonia` (ils restent avec leur maillage et leur matériau, réglés au prompt 05) ; les bananiers en cartes (aucune essence) ; les arbres plus petits que 4 m (buissons, haies, lierre).

## Inventaire (prompt 03, fait)

`--inventory [--csp-list <fichier>] [--report <json>]`, lecture seule. Matériaux d'arbres : regex `(?i)palm|(?<!s)tree|leaf|leaves|frond|trunk|bark|foliage`. Par matériau : composantes connexes soudées (sommets de même position à 1 mm, `components(..., weld=True)`), fusionnées à `MERGE_M` ; `kind` = `petit` si hauteur médiane < 4 m, sinon `carte` si triangles médians par arbre ≤ 64, sinon `3D`. Totaux : `kn5Groups`, `cardGroups`, `groups3D`, `cardMaterials`, `medianTrianglesPerGroup`, et, avec `--csp-list`, `cspTrees`, `cspMatched`, `kn5Matched` (information).

Règle : `R2` si `cardGroups > 0` (cartes à remplacer, arbres 3D gardés), sinon `AUCUN` (pas de `vegetation.json`).

## Matériaux en cartes (table figée)

| Matériau | Arbres | Hauteur médiane | `cardSpecies` |
|---|---|---|---|
| `trees_B` | 243 | 11,8 m | `null` (atlas mixte de feuillus : classement par forme, `thresholds`) |
| `trees_1` | 33 | 7,1 m | `null` (même atlas) |
| `Tree_Palm_G_001_a.002` | 111 | 17,6 m | `washingtonia` (palmiers en éventail de l'atlas mixte) |
| `VEG_X_Tree_Palm_D_001` | 202 | 15,6 m | `washingtonia` |
| `VEG_X_LB_Palm_J_001` | 74 | 7,8 m | `sabal` |
| `VEG_X_Tree_Palm_B_004` | 13 | 10,9 m | `washingtonia` |
| `VEG_X_Tree_Palm_H_001` | 12 | 7,6 m | `washingtonia` |
| `VEG_X_Tree_Banana_A_001` | 37 | 4,6 m | gardé (bananier, aucune essence) |
| `VEG_Tree_Pine_A_Stone_Branch_002` | 47 | 4,7 m | gardé (branches des pins 3D) |

Un matériau `carte` de l'inventaire absent de cette table : `Bloqué`.

## Production (prompt 04)

Trois clés de config nouvelles, sans effet quand elles sont absentes (Sebring, Daytona inchangés) :
- `weldCards` (booléen) : `extract` passe `weld=True` à `cards_of` (cartes en étoile de `trees_B`, `trees_1`, `Tree_Palm_G_001_a.002`).
- valeur `null` dans `cardSpecies` : essence par `classify_card(uc, aspect, thresholds)` sur l'atlas du matériau (`(fixed[material] if fixed else None) or classify_card(...)`).
- `clearanceM` (mètres) : remplace la demi-largeur de `rubber` dans le dégagement (retrait et `rMaxM`). Long Beach : 2,0 m. Avec la demi-largeur de `rubber` (12 m), 109 arbres sur 682 seraient retirés alors que 108 sont derrière un mur (mur à 5,8 m de l'axe en médiane, arbre 2,2 m derrière) : leurs cartes masquées laisseraient des trous. Quand la clé est présente, `extract` l'écrit aussi dans `vegetation.json` (champ `clearanceM`, après `library`), et `tools/godot/verify_vegetation.gd` (~60) prend `data.get("clearanceM", <demi-largeur de rubber>)` comme demi-largeur du couloir ; `VegetationField.cs` ignore le champ.

Config `tools/content/assetto_corsa/vegetation/long_beach.json` :

```json
{
  "cards": ["trees_B", "trees_1", "Tree_Palm_G_001_a.002", "VEG_X_Tree_Palm_D_001",
            "VEG_X_LB_Palm_J_001", "VEG_X_Tree_Palm_B_004", "VEG_X_Tree_Palm_H_001"],
  "cardSpecies": {"trees_B": null, "trees_1": null, "Tree_Palm_G_001_a.002": "washingtonia",
                  "VEG_X_Tree_Palm_D_001": "washingtonia", "VEG_X_LB_Palm_J_001": "sabal",
                  "VEG_X_Tree_Palm_B_004": "washingtonia", "VEG_X_Tree_Palm_H_001": "washingtonia"},
  "weldCards": true,
  "minHeightM": 4.0,
  "clearanceM": 2.0,
  "roadCheck": "Groove",
  "thresholds": {"palmU": 1.0, "liveOakAspect": 1.15, "laurelAspect": 0.85}
}
```

`palmU` 1,0 : aucun palmier par position dans l'atlas mixte (ses feuillus vont jusqu'à `uc` 0,79, au-delà du 0,65 de Sebring). `replacesMaterials` = `cards` (code existant).

Résultat attendu (prototype du prompt 03) : 682 arbres (washingtonia 337, laurel_oak 195, sabal 69, slender_oak 65, live_oak 16), 0 retiré, 16 de `rMaxM` < 2,5 m, contrôle d'asphalte 2,24 m, hauteurs p10/p50/p90 6,75/13,53/17,68 m.

Sortie de Sebring identique (régénérer, comparer octet à octet au blob git). Daytona : `extract` échoue déjà sur `HEAD` (`roadCheck` `ac_ml_1` à 21,7 m de l'axe, GLB réimporté au plan 47), comparaison impossible : à signaler, pas à corriger.
