# Contrat — import de Long Beach

Lu par les prompts 01 et 02.

## Identité

- Identifiant `long_beach`, nom affiché « Long Beach », tracé du mod `long_beach_imsa`.
- Mod (lecture seule) : `C:\Projets\RacingGame-ressources\ac_tracks\long_beach_2024`.

## Correspondance des surfaces

Fichier versionné `tools/content/assetto_corsa/surface-maps/long_beach.json`, contenu exact :

```json
{ "CARPET": ["Asphalt", 2], "PITS": ["Asphalt", 1], "OFFTRACK": ["Asphalt", 5] }
```

(CARPET reprend l'entrée de `LINES`, PITS celle de `PITLANE`, OFFTRACK, sol hors piste absent de `surfaces.ini`, celle de `CUT` : table `SURFACES` de `import_ac_track.py`.)

Les maillages du mod aux clés WALLBARR, WALLMP, WALLSVSVSV et WALLTYREWALL sont des murs : l'importeur traite comme un mur toute clé non déclarée qui commence par WALL.

## Fichier de modèle absent

`model_files` (`import_ac_track.py` ~112) ignore sans message un `FILE=` absent du disque. Nouveau comportement : une ligne d'information `<nom> : absent du mod, ignoré` par fichier, même canal que les lignes `écarté (--exclude)`, sans changer le code de retour. Test dans `test_import_ac_track.py` (mini-mod de `ac_track_fixture.py` avec une entrée vers un fichier inexistant).

## Commande d'import (depuis la racine du worktree)

```powershell
$env:RACINGGAME_GODOT = 'C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe'
./tools/content/assetto_corsa/import-ac-track.ps1 -Track C:\Projets\RacingGame-ressources\ac_tracks\long_beach_2024 -Layout long_beach_imsa -Id long_beach -Name "Long Beach" -Exclude "^(audio|official_(talking|walking|sitting))" -SurfaceMap tools/content/assetto_corsa/surface-maps/long_beach.json -ImportGodot
```

Longue (≈ 1,6 Gio de `.kn5`) : la lancer en arrière-plan. Avertissements attendus : `bridge_lights.kn5` et `brake-markers.kn5` absents.

## Résultat attendu

- `mode` = `loop`, longueur de route entre 3 100 et 3 250 m.
- `content/stages/long_beach/` : `stage.json`, `route.json`, `terrain.bin`, `obstacles.json` (non vide), `attribution.json`, `rubber.bin`, `water.bin`, `road_materials.json`, `far_height.bin`, `materials.json` s'il y a des sols multicouches ; GLB et textures rangés au magasin et reliés, jamais suivis par git.
- `unknownSurfaceKeys` et `droppedMeshKeys` de `artifacts/ac-import/long_beach/report.json` : vides, sinon `Bloqué` avec leur liste.

## Contrôle de `physics_road_surface.kn5`

Ce modèle est décalé de `POSITION=295,20,325` (AC, Y haut : 20 m vers le haut). Mesurer l'écart vertical médian entre ses triangles (après décalage, repère ISO) et la hauteur de la route (`route.json`) au point de route le plus proche en plan.
- Écart médian ≤ 0,5 m : garder.
- Sinon : ajouter `|physics_road_surface` à la regex `-Exclude`, réimporter avec `-Force`, et noter les deux mesures dans « Acquis ».
