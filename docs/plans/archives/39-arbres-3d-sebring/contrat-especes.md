# Contrat — génération des essences (Blender)

Lu par les prompts 02, 03, 04 et 05. Le prompt 02 crée la bibliothèque, les suivants ajoutent une essence sans renommer.

## Lancement

`./tools/blender/vegetation/build-vegetation.ps1 -Species <id>|tous [-Variants 3] [-NoPreview]`

- Blender : `$env:RACINGGAME_BLENDER`, sinon `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`.
- Commande : `blender -b --factory-startup --python tools/blender/vegetation/build.py -- --species <id> --variants <n> --out src/RacingGame.Client/vegetation [--preview artifacts/vegetation]`. Code non nul si une exception Python survient ou si un budget est dépassé.

## Fichiers

- `tools/blender/vegetation/common.py` : squelette (`Branch`, `_grow`, `_children`, `_pinch`, `_fill_dome`), atlas de feuilles, mousse, tubes, cartes, matériaux, export, aperçu. Tout est repris de `live_oak.py`, sans changement de rendu.
- `tools/blender/vegetation/species/<id>.py` : `PARAMS` et `def skeleton(rnd, p) -> (trunk_h, wood, branches, twigs)`. Un palmier fournit à la place `def build_parts(rnd, p) -> dict[str, Mesh]`.
- `tools/blender/vegetation/build.py` : arguments, boucle sur les variantes (graine = 1000·indice de l'essence + variante), export, aperçu.
- `live_oak.py` est retiré une fois porté, sa logique allant dans `species/live_oak.py` et `common.py`.

## Tubes (remplacent `_curve_mesh`)

- `_tube_mesh(branches, sides)` : un anneau de `sides` sommets par point, orienté par un repère transporté parallèlement le long de la branche.
- UV : `u = k / sides` (couture dupliquée), `v = longueur cumulée / (2π · max(r0, 0,05))`. Le bout est fermé par un éventail.
- Côtés par niveau : tronc 12, charpentières 8, branches 5 (3 sous 0,06 m de rayon).

## Sortie, par variante : `src/RacingGame.Client/vegetation/<id>/<id>_v<n>.glb`

- Nœuds racine `LOD0`, `LOD1`, `LOD2`, chacun un maillage. Pied à l'origine, Y haut (export glTF `+Y up`).
- Surfaces : matériaux nommés `Bark`, `Leaves` et `Moss` (mousse facultative), toutes avec la couleur de sommet `COLOR_0` (= `ao`) et des normales exportées (les normales personnalisées du feuillage sont conservées).
- `extras` du nœud `LOD0` : `heightM`, `crownRadiusM` (rayon horizontal maximal), `trunkRadiusM`.
- Textures partagées par l'essence, dans `vegetation/<id>/` :
  - `bark.png` : albédo 512×1024, raccordable, dessiné avec numpy, sans cuisson ;
  - `bark_n.png` : normale 512×1024 ;
  - `leaves.png` : atlas 1024² ;
  - `moss.png` : 256×512.

## Niveaux de détail (budgets contrôlés à l'export, triangles par variante)

| Niveau | Bois | Feuillage | Budget |
|---|---|---|---|
| LOD0 | tronc 12, charpentières 8, branches 5 (3) côtés | toutes les touffes, 10 cartes par touffe (moins si le budget l'exige) | ≤ 32 000 |
| LOD1 | 6 / 5 / 3 côtés, branches de rayon < 0,04 m supprimées | 3 cartes par touffe, taille × 1,5 | ≤ 5 000 |
| LOD2 | tronc et charpentières à 4 côtés | 1 carte pour 3 touffes, taille × 2,2, 300 cartes au plus | ≤ 1 200 |

Palmiers : LOD0 avec des palmes en 3D (rachis + folioles en bandes courbées), LOD1 avec des palmes en 2 cartes courbées, LOD2 avec 1 carte par palme.

## Essences (`PARAMS`, hauteur × envergure du modèle avant mise à l'échelle)

| id | Modèle de référence | Allure |
|---|---|---|
| `live_oak` | 16 × 30 m | prototype validé (`height=13, spread=12`) |
| `laurel_oak` | 18 × 14 m | tronc droit jusqu'à 4 m, 5 à 6 charpentières à 50-65°, dôme rond, sans branches rampantes, feuilles plus étroites (rapport 0,30) et plus claires |
| `slender_oak` | 14 × 6 m | tronc à 6 m, petites charpentières à 60-75°, couronne ovoïde étroite (`spread=3`) |
| `washingtonia` | 18 × 5 m | tronc fin (r 0,25 m) légèrement courbé, 25 à 30 palmes en éventail, jupe de palmes sèches sous la couronne |
| `sabal` | 9 × 5 m | tronc r 0,22 m avec gaines croisées en relief, 20 à 25 palmes costapalmées arquées |

## Aperçu et planche (`--preview`)

- Scène : sol, ciel, soleil et exposition de `setup_preview()` (soleil `SUN_FROM`, exposition −0,9, `AgX - Medium High Contrast`). EEVEE, sinon Cycles avec 32 échantillons si EEVEE échoue sans interface.
- `artifacts/vegetation/<id>-planche.png`, 1920×1080 :
  - ligne 1 : les 3 variantes, vue de face à hauteur d'homme ;
  - ligne 2 : variante 0 en LOD0, LOD1 et LOD2 à la même échelle, plus une vue rapprochée du tronc à 12 m ;
  - légende : triangles par niveau.
