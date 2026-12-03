# Contrat — `vegetation.json` et extraction des cartes

Lu par les prompts 01 et 06. Un prompt peut ajouter un champ, pas en renommer.

## Fichier `src/RacingGame.Client/stages/<id>/vegetation.json`

```json
{
  "schemaVersion": 1,
  "library": "res://vegetation",
  "replacesMaterials": ["TREES_SEBRING_1", "SEBRING_PALMSBRIDGE_1", "PALMTREEBARK_1"],
  "trees": [ { "species": "live_oak", "variant": 0, "x": 0.0, "y": 0.0, "z": 0.0, "yawDeg": 0.0, "heightM": 8.5, "rMaxM": 6.0 } ]
}
```

- `x, y, z` : pied de l'arbre dans le repère du visuel du circuit (repère Godot, Y haut, m). Valeurs arrondies à 0,01.
- `species` ∈ `live_oak`, `laurel_oak`, `slender_oak`, `washingtonia`, `sabal`. `variant` ∈ 0..2.
- `heightM` : hauteur visée. `rMaxM` : rayon de couronne permis (dégagement de piste).
- Ordre : tri par `x`, puis `z`. Sortie déterministe : deux exécutions donnent un fichier identique à l'octet.

## Outil `tools/assetto_corsa/extract_card_trees.py`

`python -I tools/assetto_corsa/extract_card_trees.py --stage src/RacingGame.Client/stages/sebring --config tools/assetto_corsa/vegetation/sebring.json [--report <json>] [--sheet <png>]`

**Lecture** :
- lecture du GLB par `tools/glb_geometry.py` (`GlbGeometry`) si ses accesseurs suffisent, sinon par un lecteur local (chunk JSON puis lecture ciblée du chunk BIN : le fichier pèse 860 Mo et ne se charge pas en entier) ;
- `POSITION`, `TEXCOORD_0` et indices des primitives dont le matériau est listé dans la configuration, avec la matrice monde du nœud.

**Cartes → arbres** :
1. Composantes connexes par sommets partagés (union-find sur les indices) : une composante = une carte.
2. Fusion des cartes dont les centres horizontaux (x, z) sont à moins de 1,0 m (hachage sur une grille de 1 m, voisins 3×3, union-find).
3. Pour chaque arbre :
   - pied = (moyenne des x, min y − 0,2, moyenne des z) ;
   - `heightM` = max y − min y ;
   - rectangle UV = union des bornes UV des cartes, en pixels de l'atlas (u · W, v · H).

**Palmiers du pont** :
- les composantes du matériau `PALMTREEBARK_1`, fusionnées à 1,0 m, donnent chacune un palmier ;
- pied = bas du tronc, `heightM` = hauteur du tronc + 1,5 ;
- les palmes (`SEBRING_PALMSBRIDGE_1`) ne créent pas d'arbre : elles sont seulement masquées.

**Essence** (seuils initiaux dans la configuration, ajustés d'après la planche) :
- carte : `uc` = centre u du rectangle (0..1), `aspect` = largeur/hauteur du rectangle en pixels ;
- `uc ≥ 0,65` → palmier : `aspect < 0,42` → `washingtonia`, sinon `sabal` ;
- `uc < 0,65` → feuillu : `aspect ≥ 1,15` → `live_oak`, `aspect ≥ 0,80` → `laurel_oak`, sinon `slender_oak` ;
- palmier du pont : `heightM ≥ 7` → `washingtonia`, sinon `sabal`.

**Variante et orientation** : `rnd = random.Random(39 * 1_000_003 + i)`, où `i` est l'indice de l'arbre après le tri par (x, z). Puis `variant = rnd.randrange(3)` et `yawDeg = round(rnd.uniform(0, 360), 1)`.

**Dégagement de piste** :
- axe : `route.json`, `frames[].center` (ISO), converti en Godot par (x, y, z)_G = (−y, z, −x) ;
- `d` = distance horizontale (plan x-z Godot) du pied au segment d'axe le plus proche ;
- `rMaxM = max(1,0, d − H − 1,5)`, où `H` = `rubber.halfWidthMeters` de `stage.json` (12 à Sebring) ;
- un feuillu dont `rMaxM < 2,5` devient `slender_oak` ;
- un arbre dont `d < H` est retiré, et compté dans le rapport.

**Contrôle du repère** : médiane de `d` sur les sommets des primitives de matériau `SEBRING_MAINROADTEX_1` (asphalte) < 8 m. Sinon : erreur « repère route/visuel incohérent », sans écrire de fichier.

**Rapport** (`--report`) : nombre d'arbres par essence et par variante, hauteurs p10/50/90, nombre d'arbres retirés et de feuillus devenus `slender_oak`, médiane de contrôle.

**Planche** (`--sheet`) : chaque rectangle UV distinct de l'atlas, recadré, avec son numéro, son nombre d'arbres et l'essence attribuée. Elle sert à vérifier les seuils.

## Configuration `tools/assetto_corsa/vegetation/sebring.json`

`{ "cards": ["TREES_SEBRING_1"], "palmTrunks": "PALMTREEBARK_1", "palmFronds": "SEBRING_PALMSBRIDGE_1", "roadCheck": "SEBRING_MAINROADTEX_1", "thresholds": { "palmU": 0.65, "washingtoniaAspect": 0.42, "liveOakAspect": 1.15, "laurelAspect": 0.80, "bridgeWashingtoniaM": 7.0 } }`
