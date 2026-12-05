# Contrat — import de Daytona

Lu par les prompts 01 et 02.

## Options nouvelles de l'importeur

| Python (`import_ac_track.py`) | PowerShell (`import-ac-track.ps1`) | Effet |
|---|---|---|
| `--exclude REGEX` (défaut vide) | `-Exclude` (chaîne) | écarte les `.kn5` dont le **nom de fichier** correspond (`re.search`, insensible à la casse), avant contact et visuel ; une ligne d'information `<nom> : écarté (--exclude)` par fichier |
| `--tire-follows-slope` | `-FollowSlope` | écrit `"tirePatchFollowsSlope": true` dans `stage.json` ; sans l'option, la clé est absente |

## Correspondance des surfaces

Fichier versionné `tools/content/assetto_corsa/surface-maps/daytona.json`, contenu exact :

```json
{ "OUT": ["Asphalt", 7] }
```

## Commande d'import (depuis la racine du worktree)

```powershell
$env:RACINGGAME_GODOT = 'C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe'
./tools/content/assetto_corsa/import-ac-track.ps1 -Track C:\Projets\RacingGame-ressources\ac_tracks\rt_daytona -Layout sportscar -Id daytona -Name "Daytona International Speedway" -Exclude "^(heli_|blimp|plane|audiosources)" -SurfaceMap tools/content/assetto_corsa/surface-maps/daytona.json -ImportGodot
```

Longue (import Godot d'un worktree neuf) : la lancer en arrière-plan.

## Résultat attendu

- `mode` = `loop`, longueur de route entre 5 600 et 5 850 m.
- `content/stages/daytona/` : `stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, `attribution.json`, `rubber.bin`, `water.bin`, `road_materials.json`, `far_height.bin`, `materials.json` s'il y a des sols multicouches ; GLB et textures rangés au magasin et reliés.
- `unknownSurfaceKeys` et `droppedMeshKeys` du rapport `artifacts/ac-import/daytona/report.json` : vides, sinon `Bloqué` avec leur liste.
