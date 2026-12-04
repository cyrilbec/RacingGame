# Arbres 3D (Blender)

Génère les maillages des essences de Sebring : 3 variantes par essence (`<essence>_v0.glb` à `_v2.glb`), 3 niveaux de détail, imposteurs. Les sorties (GLB, textures, atlas d'imposteurs) vont dans `src/clients/RacingGame.Client.Godot/vegetation/<essence>/`. Le rendu dans le jeu est décrit dans [Végétation 3D](../../../../src/clients/RacingGame.Client.Godot/Track/README.md#végétation-3d).

## Lanceur

```powershell
./tools/content/blender/vegetation/build-vegetation.ps1 -Species live_oak|laurel_oak|slender_oak|washingtonia|sabal|tous [-Variants 3] [-NoPreview] [-NoImpostor]
```

- `-Species` vaut `tous` par défaut (toutes les essences qui ont un module `species/<id>.py`) ; `-Variants` vaut 3 ; `-NoPreview` n'écrit pas les planches ; `-NoImpostor` ne construit pas les imposteurs.
- Blender 5.3 par défaut (`C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`), ou `RACINGGAME_BLENDER`.
- Le lanceur appelle `build.py` sans interface et s'arrête au premier échec (code non nul).
- Les planches d'aperçu vont dans `artifacts/vegetation/` (non versionnées).

## Essences

| Essence | Module | Type |
|---|---|---|
| `live_oak` | `species/live_oak.py` | chêne de Virginie |
| `laurel_oak` | `species/laurel_oak.py` | chêne laurier |
| `slender_oak` | `species/slender_oak.py` | chêne élancé |
| `washingtonia` | `species/washingtonia.py` | palmier (`palm.py`) |
| `sabal` | `species/sabal.py` | palmier (`palm.py`) |

## Budgets

Triangles par niveau, imposés par `common.py` (`BUDGETS`) : LOD0 32 000, LOD1 5 000, LOD2 1 200. Les plans de dégradation (`LOD0_PLANS`, `LOD1_PLANS`, `LOD2_PLANS`) réduisent la géométrie jusqu'au budget ; un dépassement lève une erreur.

## Ajouter une essence

1. Créer `species/<id>.py` avec `PARAMS` (et `PREVIEW` facultatif). Un feuillu s'appuie sur `common.py`, un palmier sur `palm.py`.
2. Ajouter l'identifiant dans `SPECIES` de `build.py`, qui fixe aussi la graine : ne pas renommer ni réordonner les entrées existantes.
3. Ajouter l'identifiant dans `$known` de `build-vegetation.ps1`.
4. Lancer le lanceur avec `-Species <id>`, puis contrôler la planche et les budgets.
5. Après le premier import Godot, passer `mipmaps/generate` à `true` dans chaque `.png.import` de l'essence, puis réimporter : Godot les crée sans mipmaps, et les arbres lointains scintillent.
6. Référencer l'essence dans `vegetation.json` de la spéciale, dont le format est décrit dans [Arbres 3D](../../../../content/stages/README.md#arbres-3d) ([extract_card_trees.py](../../assetto_corsa/extract_card_trees.py) ou à la main).
