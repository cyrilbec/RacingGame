# Contrat — modification du GLB d'un circuit

Lu par les prompts 04, 05, 07, 09.

## Configuration de lot : `tools/content/trackside/lots/sebring.json`

```json
{"stage":"sebring","stationStart":980,"stationEnd":1220,"pitchMeters":0.30,"heightMeters":0.008}
```

Repères : GLB (x, y, z), Y haut ; ISO : `X = −z`, `Y = −x`, `Z = y` (à vérifier contre `glbToIso` des repères de route, voir `tools/content/road_uv/README.md`). Station : projection sur l'axe (`road_projection.project`).

## `tools/content/trackside/glb_edit.py`

- Extras `asset.extras.trackside` : `binBase`, nombre d'accesseurs et de vues d'origine, indices d'origine de chaque primitive modifiée, primitives ajoutées par maillage. `restore(gltf, extras)` remet le glTF d'origine ; toute application repart de l'état restauré (deux passes = même fichier).
- Retrait : nouvel accesseur d'indices sans les triangles retirés ; l'original reste dans le fichier. Primitive vidée : retirée du maillage et mémorisée.
- Ajout : primitive dans le maillage d'origine, même matériau, attributs `POSITION`, `NORMAL`, `TEXCOORD_0`, en repère local du nœud.
- Écriture dans un fichier temporaire puis remplacement (jamais en place).
- Tout relevé (`build_kerbs.py`, `place_objects.py`) lit l'état d'origine : `extras.trackside` annulé en mémoire avant lecture. Sinon un second relevé ne trouve plus les triangles retirés.

## Chaîne : `tools/content/build-trackside.ps1 -Stage <id> [-SkipGodot] [-Restore] [-Store]`

1. Si le GLB porte `extras.roadUvBake` : l'annuler (`bake_road_uv.restore`, tronquer à son `binBase`, retirer l'extra).
2. Annuler `extras.trackside`.
3. Sauf `-Restore` : vibreurs, puis retraits des objets.
4. `bake-road-uv.ps1 -Stage <id> -SkipGodot`, puis import Godot sauf `-SkipGodot`.

Sans fichier de lot : code 0, rien n'est modifié. `-Store` : dépôt principal seulement, jamais depuis un worktree.

## Vibreurs ajoutés

Grille régulière en (s, d) de chaque bande de `kerbs.json` : pas `λ/12` selon s, 0,10 m au plus selon d. Altitude : lancer vertical sur les triangles d'origine de la bande + 1 mm + `h(s)·e(s)`, multiplié par `S((W − |d|)/0,03)`. Cellule sans triangle dessous : omise. UV : `u = s/4,48`, `v` de 0,27 à 0,37 sur la largeur (bande unie ; vérifier sur la texture). Triangle d'origine retiré seulement si ses trois sommets et son centre sont couverts par la grille.
