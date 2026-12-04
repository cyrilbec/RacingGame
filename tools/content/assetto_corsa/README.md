# Import de circuits Assetto Corsa

Tout ce qui sert à convertir un mod AC (circuit fermé, circuit à layouts, spéciale de rallye point à point) en package `content/stages/<id>/`. Python 3, NumPy et Pillow ; lancer depuis la racine du dépôt.

Procédure complète (commande unique, cas particuliers, rangement) : [guide d’import](../../../docs/import-circuit-assetto-corsa.md).

| Fichier | Rôle |
|---|---|
| [import_ac_track.py](import_ac_track.py) | Script à lancer. Lit les `.kn5`, `data/`, `ai/`, `ui/` d’un mod et écrit `stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, le GLB visuel et `attribution.json`. |
| [kn5.py](kn5.py) | Lecteur KN5 : nœuds, matrices, maillages, matériaux, textures embarquées. Réutilisable seul. |
| [ac_visual.py](ac_visual.py) | Export du décor KN5 en GLB texturé (repère Godot), appelé par l’importeur. |
| [probe_stage_visual.gd](../../godot/probe_stage_visual.gd) | Contrôle un GLB après import Godot : maillages, textures, emprise, répétition des textures. |

```powershell
python tools/content/assetto_corsa/import_ac_track.py <dossier_du_mod> --list-layouts
python tools/content/assetto_corsa/import_ac_track.py <dossier_du_mod> --layout trackday --id sebring
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --stages content/stages --stage sebring
Godot_console --headless --path src/clients/RacingGame.Client.Godot --import
Godot_console --headless --path src/clients/RacingGame.Client.Godot --script ../../tools/godot/probe_stage_visual.gd -- res://stages/sebring/sebring.glb
```

Types de pistes :

- **Circuit fermé** (défaut si l’axe AI se referme) : un tour, départ et arrivée sur `AC_TIME_0`, passages sur les `AC_TIME_n`.
- **Spéciale point à point** (axe AI ouvert, ou `--mode point-to-point`) : départ sur `AC_TIME_0`, arrivée sur le dernier `AC_TIME_n`.
- **Sans `fast_lane.ai`** : fournir l’axe avec `--axis axe.csv`.
- **Surfaces** : `GRAVEL`, `DIRT`, `MUD`, `SNOW`, `ICE`, `ROCK` sont reconnues ; `SNOW` et `ICE` deviennent `DIRT` avec un avertissement. `--surface-map` corrige une correspondance.

Options, correspondances AC → jeu, limites et vérification : section [Importer un circuit Assetto Corsa](../../../content/stages/README.md#importer-un-circuit-assetto-corsa).

Le mod source doit rester hors de `src/clients/RacingGame.Client.Godot/` (ou contenir un `.gdignore`) : Godot importerait ses textures. Les droits de redistribution du mod restent à vérifier.

L’import écrit aussi materials.json et `materials/` (shaders des sols multicouches, `ac_visual.py`) ; le jeu les applique avec `AcMultilayer.gdshader`. Vérification : `tools/godot/verify_stage_materials.gd`.
