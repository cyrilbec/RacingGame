# Arbres 3D (Blender)

Génère les maillages des essences d'arbres des circuits : 3 variantes par essence (`<essence>_v0.glb` à `_v2.glb`), 3 niveaux de détail, imposteurs. Les essences sont listées dans [content/vegetation/species.json](../../../../content/vegetation/README.md), registre unique lu aussi par l'extraction des cartes et le client. Les sorties (GLB, textures, atlas d'imposteurs) vont dans `content/vegetation/<essence>/`. Le rendu dans le jeu est décrit dans [Végétation 3D](../../../../src/clients/RacingGame.Client.Godot/Track/README.md#végétation-3d).

## Lanceur

```powershell
./tools/content/blender/vegetation/build-vegetation.ps1 -Species live_oak|laurel_oak|slender_oak|washingtonia|sabal|slash_pine|canary_palm|ficus|jacaranda|eucalyptus|loblolly_pine|tulip_poplar|sweetgum|hickory|plane_tree|lombardy_poplar|italian_cypress|tous [-Variants 3] [-NoPreview] [-NoImpostor]
```

- `-Species` vaut `tous` par défaut (toutes les essences qui ont un module `species/<id>.py`) ; `-Variants` vaut 3 ; `-NoPreview` n'écrit pas les planches ; `-NoImpostor` ne construit pas les imposteurs.
- Blender 5.3 par défaut (`C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`), ou `RACINGGAME_BLENDER`.
- Le lanceur appelle `build.py` sans interface et s'arrête au premier échec (code non nul). Il passe ensuite `mipmaps/generate` à `true` dans les `.png.import` des essences construites (Godot les crée sans mipmaps, et les arbres lointains scintillent) ; une texture encore sans `.import` est signalée : relancer après le premier import Godot.
- Les planches d'aperçu vont dans `artifacts/vegetation/` (non versionnées).

## Essences

| Essence | Module | Type |
|---|---|---|
| `live_oak` | `species/live_oak.py` | chêne de Virginie (HD : `hd_tree.py`, `hd_textures.py`) |
| `laurel_oak` | `species/laurel_oak.py` | chêne laurier (HD : `hd_tree.py`, `hd_textures.py` ; fût droit, `dome`, `sinuate`, `fork_elev`, `limb_zcap`, `textures`) |
| `slender_oak` | `species/slender_oak.py` | chêne élancé (Quercus nigra ; HD : `hd_tree.py`, `hd_textures.py` ; fût droit, `dome`, `sinuate`, `fork_elev`, `limb_zcap`, `textures`) |
| `washingtonia` | `species/washingtonia.py` | palmier HD (`hd_palm.py` : tronc à cicatrices de gaine, palmes costapalmées pliées, jupe sèche ; `make_materials` et `build_variant`) |
| `sabal` | `species/sabal.py` | palmier HD (`hd_palm.py`, données seules : tronc court à bourrelets de gaine, 22 palmes costapalmées rigides, jupe sèche) |
| `slash_pine` | `species/slash_pine.py` | pin des marais (Pinus elliottii ; HD : `hd_tree.py`, socle feuillu sans ajout ; fût droit nu à 17 m, houppier haut et clair, aiguilles longues en cartes étroites) |
| `canary_palm` | `species/canary_palm.py` | palmier des Canaries (Phoenix canariensis ; HD : `hd_palm.py`, données seules : stipe court et massif, couronne dense de 36 à 44 palmes arquées, cicatrices de gaine en losanges) |
| `ficus` | `species/ficus.py` | ficus (Ficus microcarpa ; HD : `hd_tree.py`, socle feuillu : couronne en dôme bas très large, tronc court à contreforts, charpentières horizontales) |
| `jacaranda` | `species/jacaranda.py` | jacaranda (J. mimosifolia, sans fleurs ; HD : `hd_tree.py` : parasol aplati sur fût court fourchu, feuillage bipenné fin et aéré) |
| `eucalyptus` | `species/eucalyptus.py` | eucalyptus (E. globulus ; HD : `hd_tree.py`, socle feuillu sans ajout : fût droit très haut, houppier étroit et clair, feuilles en faux pendantes, écorce en lanières) |
| `loblolly_pine` | `species/loblolly_pine.py` | pin à encens (Pinus taeda ; HD : `hd_tree.py`, socle feuillu sans ajout : fût droit nu sur 65 % de la hauteur, houppier étroit en dôme clair) |
| `tulip_poplar` | `species/tulip_poplar.py` | tulipier de Virginie (Liriodendron tulipifera ; HD : `hd_tree.py` : fût très droit dégagé, couronne ovale haute et étroite, feuilles à quatre lobes) |
| `sweetgum` | `species/sweetgum.py` | liquidambar (Liquidambar styraciflua ; HD : `hd_tree.py`, socle feuillu sans ajout : couronne conique à ovale dense, feuilles étoilées à cinq lobes) |
| `hickory` | `species/hickory.py` | caryer (Carya, type shagbark ; HD : `hd_tree.py` : couronne ovale ouverte sur fût dégagé à 8-9 m, écorce en longues écailles) |
| `plane_tree` | `species/plane_tree.py` | platane commun (Platanus x hispanica ; HD : `hd_tree.py` : port large et ovale sur tronc court et épais, grosses charpentières ascendantes, écorce en plaques camouflage, feuille palmée ; 5 variantes : `-Variants 5`) |
| `lombardy_poplar` | `species/lombardy_poplar.py` | peuplier d'Italie (Populus nigra 'Italica' ; HD : `hd_tree.py` : fuseau étroit et dressé de 26 m, branches courtes plaquées contre l'axe, écorce grise sillonnée, feuille triangulaire à losangique ; 5 variantes : `-Variants 5`) |
| `italian_cypress` | `species/italian_cypress.py` | cyprès d'Italie (Cupressus sempervirens 'Stricta' ; HD : `hd_tree.py`, modèle `slash_pine` : flèche étroite de 20 m, écailles en cartes denses vert très foncé, écorce brune fibreuse ; 5 variantes : `-Variants 5`) |

## Budgets

Triangles par niveau, imposés par `common.py` (`BUDGETS`) : LOD0 32 000, LOD1 5 000, LOD2 1 200. Les plans de dégradation (`LOD0_PLANS`, `LOD1_PLANS`, `LOD2_PLANS`) réduisent la géométrie jusqu'au budget ; un dépassement lève une erreur. Une essence HD fixe les siens (`PARAMS["budgets"]`, chêne de Virginie : 15 000 / 5 000 / 1 200) et ajuste le nombre de cartes de rameaux au reste.

## Procédé HD

`hd_tree.py` construit un feuillu à partir d'une charpente dessinée à la main : une branche par touffe, rameaux en cartes hexagonales pliées au contour ajusté, normales de touffe et de couronne, occlusion et teinte par touffe en couleur de sommet, mèches de mousse vrillées. `hd_textures.py` calcule les textures (aucune image tierce), avec une graine fixe.

L'essence ne fournit que des données (`species/live_oak.py`) : table des charpentières, trouées, variantes (miroir, rotation, échelle, suppression d'une charpentière), budgets. Elle délègue à `hd_tree` par `make_materials` et `build_variant`, que `build.py` et `common.py` appellent quand le module les définit. Toute valeur propre au chêne est une clé facultative de `PARAMS` (`trunk_*`, `trunk_straight` pour un tronc droit, `crown_*`, `dome`, `sinuate`, `fork_elev`, `limb_zcap`, `materials`, `textures`, `lichen`, `moss_band`) dont le défaut est la valeur du chêne ; `moss_tufts` à 0 n'écrit ni `moss.png` ni matériau `Moss`.

Contrôle des arbres sur les circuits (Godot importé, solution compilée) : `./tools/godot/verify-vegetation.ps1` (sebring, daytona, long_beach, road_atlanta ; processus fils isolés, lignes `VEGETATION`, `PASS`, `FAIL`, `ERROR` seulement).

## Ajouter une essence

1. Créer `species/<id>.py` avec `PARAMS` (et `PREVIEW` facultatif). Un feuillu s'appuie sur `common.py` ou sur le [procédé HD](#procédé-hd), un palmier sur `hd_palm.py` (`make_materials` et `build_variant`, comme `washingtonia`).
2. Ajouter l'essence à la fin de `content/vegetation/species.json` (`id`, `kind` : `broadleaf` ou `palm`, `foliage` : `leaves.png` ou `fronds.png`). Son rang fixe la graine : ne pas renommer ni réordonner les entrées existantes. `build.py` refuse un `kind` incohérent avec le module.
3. Lancer le lanceur avec `-Species <id>`, puis contrôler la planche et les budgets.
4. Importer dans Godot, puis relancer le lanceur pour les mipmaps (le contrôle `verify_vegetation.gd` échoue sinon).
5. Référencer l'essence dans `vegetation.json` de la spéciale, dont le format est décrit dans [Arbres 3D](../../../../content/stages/README.md#arbres-3d) ([extract_card_trees.py](../../assetto_corsa/extract_card_trees.py) ou à la main).

## État nu (plan 91)

`build-vegetation.ps1 -Species <id> -State bare` (essences HD feuillues) écrit `<id>_v<k>_bare.glb` et les imposteurs `_bare_imp*.png` : même charpente, même écorce, sans cartes de feuillage ni mousse ; le budget libéré va à des rameaux fins (`bare_twigs` dans `hd_tree.py`) pour rester à ±20 % des triangles feuillus. Pas de planche d'aperçu. Palettes d'automne : `make_palettes.py`.
