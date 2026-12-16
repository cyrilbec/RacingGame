# Import de circuits Assetto Corsa

Tout ce qui sert à convertir un mod AC (circuit fermé, circuit à layouts, spéciale de rallye point à point) en package `content/stages/<id>/`. Python 3, NumPy et Pillow ; lancer depuis la racine du dépôt.

Procédure complète (commande unique, cas particuliers, rangement) : [guide d’import](../../../docs/import-circuit-assetto-corsa.md).

| Fichier | Rôle |
|---|---|
| [import-ac-track.ps1](import-ac-track.ps1) | Commande unique : import, chargement de la spéciale, cartes, cuisson, rangement, import Godot. Paramètres et étapes : [guide d’import](../../../docs/import-circuit-assetto-corsa.md#2-commande-unique). |
| [import_ac_track.py](import_ac_track.py) | Script d’import seul. Lit les `.kn5`, `data/`, `ai/`, `ui/` d’un mod et écrit `stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, le GLB visuel, `materials.json` et `attribution.json` ; `--report <fichier>` écrit en plus un rapport JSON. |
| [inventory_ac_track.py](inventory_ac_track.py) | Inventaire d’un mod avant import : layouts classés, fichiers à écarter, clés de surface à trancher, recette proposée. |
| [recipes/](recipes/) | Options de chaque circuit importé (`import-ac-track.ps1 -Recipe <id>`). |
| [audit_stage.py](audit_stage.py) | Contrôle en lecture seule d’un package : route, contact, marches, obstacles, dévers, décor sous le contact, fichiers de livraison ; `--locate=<x>,<y>` situe un point. |
| [register_stage.py](register_stage.py) | Inscrit un circuit importé dans les listes du dépôt (porte C14), sans modifier les entrées existantes. |
| [validate-ac-track.ps1](validate-ac-track.ps1) | Portes de validation V1 à V8 : audit, chrono et rejeu, tours d’IA, client Godot, captures, non-régression. |
| [check_recipes.py](check_recipes.py) | Réimporte les recettes et compare aux packages livrés. |
| [contact_sheet.py](contact_sheet.py) | Planche de vignettes d’un dossier de captures : `<dossier> <planche.png> [--columns 4]`. |
| [retours.md](retours.md), [ameliorations.md](ameliorations.md) | Défauts rencontrés et chantiers d’amélioration de l’import, tenus par le skill `/import-circuit`. |
| [test_audit_stage.py](test_audit_stage.py) | Tests de l’audit, de l’inventaire et de l’inscription sur le mini-mod. |
| [kn5.py](kn5.py) | Lecteur KN5 : nœuds, matrices, maillages, matériaux, textures embarquées. Réutilisable seul. |
| [ac_visual.py](ac_visual.py) | Export du décor KN5 en GLB texturé (repère Godot), appelé par l’importeur. |
| [extract_card_trees.py](extract_card_trees.py) | Extrait les arbres en cartes d’un circuit vers `vegetation.json` : `--stage <dossier du circuit> --config <config.json> [--report <json>] [--sheet <png>]`. La configuration de Sebring est [vegetation/sebring.json](vegetation/sebring.json). Celle de Daytona, [vegetation/daytona.json](vegetation/daytona.json), fixe l’essence par matériau (`cardSpecies`, un atlas par essence) et écarte les groupes de moins de `minHeightM` ; `palmTrunks`, `palmFronds` et `thresholds` y sont facultatifs. Format du fichier produit : [Arbres 3D](../../../content/stages/README.md#arbres-3d). |
| [ac_track_fixture.py](ac_track_fixture.py) | Mini-mod synthétique construit par `test_import_ac_track.py` (tests de l’importeur ; commande dans le [guide d’import](../../../docs/import-circuit-assetto-corsa.md#7-tests-et-mini-mod)). |
| [probe_stage_visual.gd](../../godot/probe_stage_visual.gd) | Contrôle un GLB après import Godot : maillages, textures, emprise, répétition des textures. |

```powershell
python tools/content/assetto_corsa/import_ac_track.py <dossier_du_mod> --list-layouts
python tools/content/assetto_corsa/import_ac_track.py <dossier_du_mod> --layout trackday --id sebring
dotnet run --project src/RacingGame.DevTools -c Release -- --stages content/stages --road-frames sebring artifacts/sebring-frames.json
Godot_console --headless --path src/clients/RacingGame.Client.Godot --import
Godot_console --headless --path src/clients/RacingGame.Client.Godot --script <chemin absolu de tools/godot/probe_stage_visual.gd> -- res://stages/sebring/sebring.glb
```

Options, types de pistes (circuit fermé ou spéciale point à point), correspondances AC → jeu, limites et vérification : section [Importer un circuit Assetto Corsa](../../../content/stages/README.md#importer-un-circuit-assetto-corsa). Cas particuliers (sans `fast_lane.ai`, clé de surface inconnue…) : [guide d’import](../../../docs/import-circuit-assetto-corsa.md#4-cas-particuliers).

Le mod source reste hors de `src/clients/RacingGame.Client.Godot/` (ou contient un `.gdignore`) : Godot importerait ses textures. Les droits de redistribution du mod restent à vérifier.

Les shaders des sols multicouches (`materials.json` et `materials/`) sont décrits dans [Shaders Assetto Corsa](../../../content/stages/README.md#shaders-assetto-corsa-sols-multicouches) ; leur vérification est `tests/godot/verify_stage_materials.gd`.
