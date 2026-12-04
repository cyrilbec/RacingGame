# Arbres 3D (Blender)

Génère les maillages des essences de Sebring : 3 variantes par essence, 3 niveaux de détail, imposteurs. Les sorties vont dans `src/clients/RacingGame.Client.Godot/vegetation/<essence>/`. Contrat : [contrat-especes.md](../../../../docs/plans/archives/39-arbres-3d-sebring/contrat-especes.md).

## Lanceur

```powershell
./tools/content/blender/vegetation/build-vegetation.ps1 -Species live_oak|laurel_oak|slender_oak|washingtonia|sabal|tous [-Variants 3] [-NoPreview] [-NoImpostor]
```

- Blender 5.3 par défaut, ou `RACINGGAME_BLENDER`.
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
6. Référencer l'essence dans `vegetation.json` de la spéciale ([extract_card_trees.py](../../assetto_corsa/extract_card_trees.py) ou à la main).
