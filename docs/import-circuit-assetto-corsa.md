# Importer un circuit Assetto Corsa

Ce guide décrit la conversion d'un mod de circuit Assetto Corsa (AC) en package `content/stages/<id>/`, prêt pour le jeu. Les correspondances, options Python et limites de l'importeur sont dans [Importer un circuit Assetto Corsa](../content/stages/README.md#importer-un-circuit-assetto-corsa).

Pour un import mené entièrement par un agent, jusqu'à un seul essai en jeu avant fusion : skill `/import-circuit` (section [Import autonome et validation](#8-import-autonome-et-validation)).

## 1. Prérequis

- Python 3 avec NumPy et Pillow (`python -m pip install numpy pillow`).
- .NET (SDK compatible avec `src/RacingGame.DevTools`), utilisé par les étapes de contrôle et de cartes.
- Godot 4.7.2 .NET, seulement pour `-ImportGodot`. Le chemin par défaut est `Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe` ; `RACINGGAME_GODOT` indique un autre emplacement ; s'il désigne l'exécutable graphique, les scripts d'import, de capture et de cuisson prennent la console voisine.
- Le mod est rangé **hors** de `src/clients/RacingGame.Client.Godot/`. Godot importerait sinon ses textures et ses `.kn5`. Un `.gdignore` dans le dossier du mod est une autre solution.

## 2. Commande unique

Depuis n'importe quel dossier du dépôt :

```powershell
./tools/content/assetto_corsa/import-ac-track.ps1 -Track C:\Projets\RacingGame-ressources\ac_tracks\rt_sebring -Layout raceday -Id sebring -Name "Sebring International Raceway"
```

Pour ce cas réel (mod Sebring, layout `raceday`, sans réduction de texture), le package obtenu a une route de 5 843 m, avec un avertissement, et la commande dure environ 64 s.

| Paramètre | Rôle |
|---|---|
| `-Track` | Dossier du mod, contenant les `.kn5`, `data/`, `ai/`, `ui/`. Obligatoire sans `-Recipe`. |
| `-Recipe` | Identifiant (`recipes/<id>.json`) ou chemin d'une recette : les paramètres absents de la ligne de commande en viennent (voir [Recettes](#recettes)). |
| `-Contact` | Essai rapide sans textures dans `artifacts/ac-essai/<id>/stages/<id>`, import seul ; `content/stages` n'est pas touché. |
| `-Layout` | Sous-dossier du layout (`raceday`, `trackday`…). Vide pour un circuit à layout unique. |
| `-Id` | Identifiant du package, en minuscules. Défaut : nom du dossier. |
| `-Name` | Nom affiché. Défaut : nom du mod (ui_track.json). |
| `-Mode` | `auto` (défaut), `loop` ou `point-to-point`. |
| `-Axis` | CSV `x,y,z` de l'axe de route, pour un mod sans `fast_lane.ai`. |
| `-Exclude` | Regex sur le nom de fichier des `.kn5` à écarter (contact et visuel), insensible à la casse. Ex. `^(heli_|blimp|plane)`. |
| `-VisualKeepPhysical` | Regex sur le nom des maillages physiques à garder dans le GLB visuel (visibles, matériau autre que `NULL`), insensible à la casse. Défaut : tous écartés. Voir « Visuel et maillages physiques ». |
| `-FollowSlope` | Écrit `"tirePatchFollowsSlope": true` dans `stage.json`. Absent sinon. |
| `-SurfaceMap` | JSON de correspondance des surfaces AC (voir section 4). |
| `-MaxTexture` | Côté maximal des textures, en pixels. Défaut 0 : taille d'origine. |
| `-SkipMaps` | N'exporte pas les cartes de drainage et de gomme. |
| `-Force` | Remplace un package `stages/<id>/` existant, en gardant `materials_look.json`, `vegetation.json` et les `.import`. Sans lui, la commande s'arrête. |
| `-NoStore` | Ne range rien dans le magasin : circuit en cours de mise au point, rangé ensuite par `tools/content/store-stage.ps1`. |
| `-ImportGodot` | Lance l'import Godot des ressources en fin de commande. |

### Étapes

Chaque étape est chronométrée. La commande s'arrête au premier échec, avec un message qui nomme l'étape et un code de retour 1.

1. **Identifiant** : vérifie qu'un package de même `id` n'existe pas déjà, sauf avec `-Force`.
2. **Import** : `import_ac_track.py` écrit `stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, le GLB visuel, `materials.json` (sols multicouches), `attribution.json` et, si la surface d'asphalte dominante de `data/surfaces.ini` déclare `SIN_HEIGHT` positif, `road_profile.json` (relief fin : `SIN_HEIGHT` lu comme amplitude de crête, `SIN_LENGTH` donne la bande de longueur d'onde, estimation ; voir [Relief fin de chaussée](../content/stages/README.md#relief-fin-de-chaussée-road_profilejson)), puis le rapport JSON dans `artifacts/ac-import/<id>/`. Le journal complet est dans `import.log` ; seuls les avertissements s'affichent.
3. **Outils** : compile `src/RacingGame.DevTools`.
4. **Cartes** (sauf `-SkipMaps`) : construit la carte de drainage, puis la carte de gomme.
5. **Contrôle** : charge le package avec le chargeur du jeu. Le code de retour 0 est exigé.
6. **Cuisson** : `tools/content/bake-road-uv.ps1 -Stage <id> -SkipGodot` cuit les coordonnées de route dans le GLB et écrit `road_materials.json`, avant le rangement (voir ci-dessous).
7. **Arbres** (recette avec `vegetation`) : `extract_card_trees.py` refait `vegetation.json` sur le GLB de cet import. Puis **rangement** (sauf `-NoStore`) : voir section 5.
8. **Acoustique** : `bake_acoustics.py` écrit `acoustics.json` et `acoustics.bin` (champ acoustique précalculé) dans `content/stages/<id>/`, après le GLB et le bord de piste. Le journal est dans `acoustique.log` ; un échec d'alignement entre le GLB et les données de route arrête l'import.
9. **Godot** (avec `-ImportGodot`) : lance l'import Godot et affiche les erreurs.
10. **Hauteurs** (avec `-ImportGodot`) : lance `tools/godot/bake-far-height.ps1`, qui écrit `far_height.bin` (champ de hauteur des ombres lointaines, Godot avec affichage) et le contrôle visuel `artifacts/far-height/<id>.png`. Sans `-ImportGodot`, la commande imprime la ligne à lancer après l'import. Fichier suivi par git, comme `rubber.bin`.
11. **Résumé** : lu dans le rapport JSON. Il donne la longueur de route, les faces par matériau, le nombre de boîtes, les avertissements, les tailles et la durée de chaque étape.

### Cuissons et fichier écrit à la main

- **Coordonnées de route** (`TEXCOORD_1`) : `./tools/content/bake-road-uv.ps1 -Stage <id> [-SkipGodot] [-Store]`, lancée par l'import (étape 6). Elle exporte les repères de route, ajoute les coordonnées de route au GLB, écrit `road_materials.json` et, sans `-SkipGodot`, réimporte les ressources dans Godot ; code de retour non nul en cas d'échec. Détails : [road_uv](../tools/content/road_uv/README.md).
- **Hauteurs des ombres lointaines** : `./tools/godot/bake-far-height.ps1 -Stage <id> [-SkipBuild] [-GodotPath <console Godot>]`, Godot avec affichage requis. Elle écrit `far_height.bin` et `artifacts/far-height/<id>.png` ; la ligne `FARHEIGHT` du journal en donne le résumé. `-Stage` accepte tout circuit de `content/stages/`.
- **`stages/<id>/materials_look.json`** : écrit à la main et versionné. Ses clés (`opaque`, `road`, `fullDetail`, `walls`, `hiddenNodes`, `flagNodes`, `grass`, `soil`, `roadLook`, `multilayer`, `slabs`, `lights`…) deviennent des rôles (listes de noms) et des valeurs de la description de scène, lus par Godot et Unreal ; seul l'hôte lit le fichier (sauf `vegetation.haut`, propre à Godot). Il classe les matériaux opaques en familles (béton, métal, pneus) par regex, première famille gagnante ; un nom douteux reste hors famille. Le classement se lit dans la ligne `FAMILLES <id> beton=n metal=n pneus=n`. Clé facultative `opaque` (regex) : matériaux que l'import met à alpha 0,5 parce que leur shader AC est `ksPerPixelReflection`, alors qu'AC les dessine opaques (alpha blend à 0) ; le client les repasse opaques (ligne `OPAQUES <id> materiaux=n`). Les vitres (alpha blend à 1) restent hors de la regex.

### Visuel et maillages physiques

Par défaut, le GLB visuel écarte les maillages au nom physique (`1ROAD`, `1GRASS`, `1KERB`, `1WALL`… : toute clé de `surfaces.ini` ou de la table). Ils servent au contact seulement ; le décor visible est censé être porté par d'autres maillages.

Certains mods n'ont pas ce décor : le sol d'herbe, les bordures ou la voie des stands n'existent qu'en nom physique, et l'herbe manque alors au départ. Passez à `-VisualKeepPhysical` un regex qui désigne ces maillages. L'importeur les garde dans le GLB visuel s'ils sont visibles et si leur matériau n'est pas `NULL` (surface de collision sans rendu). Le contact et les `1WALL` ne changent pas ; sans l'option, la sortie est strictement identique.

- **Daytona** : la recette livrée vaut `^(1ROAD|1GRASS|1KERB|1OUT|1SAND|1PITLANE)`. Gardés : le sol d'herbe du départ (`1GRASS-01`, `1GRASS-01_SUB1`, `shldr_dayt_grasslush`), `1GRASS-02` à `-14`, `1KERB_beton1/2`, les `1OUT-*`, `1SAND`, `1PITLANE`.
- **Sebring et Imola** n'utilisent pas l'option : leur décor visible couvre déjà le sol.
- **Risque de doublon** : n'élargissez pas le regex à tout nom physique, et à `1ROAD` seulement si la route visible a des manques. `ROAD_PATCH_WET` se superpose à la route : s'il est gardé au visuel, il double la route déjà visible. Le regex de Daytona ne le capte pas (il est ancré sur le préfixe `1`) ; vérifiez-le pour tout autre regex, puis comptez les maillages gardés dans `import.log` (`dont N physiques gardés`).

### Recettes

`tools/content/assetto_corsa/recipes/<id>.json` fixe les options d'un circuit ; c'est la référence pour le réimporter. Champs : `id`, `track` (relatif à `<magasin>/ac_tracks`), `layout`, `name`, `mode`, `exclude`, `surfaceMap` (relatif à `tools/content/assetto_corsa/`), `visualKeepPhysical`, `followSlope`, `maxTexture`, `vegetation` (configuration des arbres), `waivers` (dérogations de la validation, avec raison). `inventory_ac_track.py <mod> --id <id> --recipe <fichier>` en propose une à partir du mod.

```powershell
./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe daytona -Force -ImportGodot
```

## 3. Choisir un layout et lire le rapport

Un mod peut contenir plusieurs layouts. Listez-les sans rien écrire :

```powershell
python -I tools/content/assetto_corsa/import_ac_track.py <dossier_du_mod> --list-layouts
```

Puis passez le nom retenu à `-Layout`. Le résumé final affiche les avertissements ; le détail est dans le rapport JSON du dossier `artifacts/ac-import/<id>/` :

- `mode` : `loop` (circuit) ou `point-to-point` (spéciale) ;
- `warnings` : chaque avertissement demande un contrôle en jeu ;
- `unknownSurfaceKeys` : clés de surface AC inconnues, avec leur frottement ;
- `droppedMeshKeys` : maillages physiques écartés ;
- `routeLengthMeters`, `timing` : longueur de route, stations de départ, passages et arrivée ;
- `visualBytes`, `terrainBytes`, `seconds` : tailles et durées.

## 4. Cas particuliers

- **Pas de `fast_lane.ai`** : fournissez l'axe avec `-Axis` (CSV `x,y,z` en coordonnées AC, sens de course). Les `side_l.csv` et `side_r.csv` d'AC ne servent pas de bords de piste.
- **Clé de surface inconnue** : elle est classée d'après son frottement (route si ≥ 0,85, herbe sinon) et signalée. Corrigez-la avec `-SurfaceMap`, un JSON de la forme `{"CLE": ["Asphalt", 1]}`. Le premier élément est le matériau du jeu, le second la priorité : la plus petite gagne.
- **Maillage physique écarté** : sa clé est absente de `surfaces.ini` et de la table de correspondance. Il n'entre pas dans le contact, et le rapport le liste dans `droppedMeshKeys`. Ajoutez sa clé à `-SurfaceMap` pour le conserver. Une clé qui commence par `WALL` sans être déclarée (`1wallbarr…`, `1WALLmp…`) est un mur.
- **Spéciale point à point** : le départ est sur `AC_TIME_0`, l'arrivée sur le `AC_TIME_n` le plus éloigné. Sans porte `AC_TIME_n` d'arrivée, l'arrivée est placée à la fin de l'axe et deux passages sont répartis à parts égales ; les deux cas donnent un avertissement.
- **KN5 animés ou illisibles** : ignorés avec un avertissement. Le décor de ces fichiers manque dans le GLB.
- **`ROTATION` d'un objet** : non appliquée, seule `POSITION` l'est. Un avertissement le signale.
- **Arbres en cartes** : les cartes d'arbres du GLB ne restent pas à plat. `tools/content/assetto_corsa/extract_card_trees.py --stage <dossier du circuit> --config <config.json>` écrit `vegetation.json`, lu par le client pour les arbres 3D (format : [Arbres 3D](../content/stages/README.md#arbres-3d)). La configuration de Sebring est `tools/content/assetto_corsa/vegetation/sebring.json`. Le script refuse un repère route/visuel incohérent (médiane d'asphalte à 8 m ou plus) ; `--report` et `--sheet` donnent le bilan et une planche.
- **`ext_config.ini` (CSP)** : ignoré. Les effets de ce fichier n'apparaissent pas dans le package.
- **Carte de gomme en échec** : la commande s'arrête à l'étape 4 et propose `-SkipMaps`. Relancez avec `-SkipMaps` pour importer sans carte de gomme, ou corrigez la cause d'abord. Le journal est donné dans le message d'échec.

## 5. Rangement des ressources

- Les fichiers suivis par git restent dans le dépôt : `stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, `attribution.json`, `rubber.bin`, `water.bin`, `far_height.bin`, `materials.json`, `road_materials.json`, `materials_look.json`, `vegetation.json`, les `.import` de Godot.
- Le GLB (`*.glb`) et les textures de la spéciale et de `materials/` (`*.png`, `*.jpg`) ne sont pas suivis. Ils sont déplacés dans le magasin de ressources, `<dossier parent du dépôt>/<nom du dépôt>-ressources`, au même chemin relatif, puis reliés par `tools/content/sync-assets.ps1`.
- Dans un worktree, la commande range un circuit nouveau dans le magasin (commun à tous les arbres) : plusieurs circuits peuvent s'importer en parallèle, chacun dans son worktree. Réimporter un circuit déjà rangé (fichiers différents) est refusé : le faire depuis le dépôt principal.
- `./tools/content/store-stage.ps1 -Stage <id>` range un circuit importé avec `-NoStore`, une fois au point et après l'import Godot (qui extrait des textures à la racine du circuit) ; mêmes règles dans un worktree.
- Après fusion, les hooks git rejouent `tools/content/sync-assets.ps1` ; `-AllWorktrees -Check` contrôle tous les arbres.

## 6. Contrôles en jeu avant livraison

La commande ne prouve pas le rendu ni le comportement de conduite. Avant de livrer un circuit :

- le sélecteur de circuit le liste, et le départ est au bon endroit ;
- la ligne de départ, le chrono et les passages se déclenchent ;
- la route suit la piste, sans décalage visible ;
- les sols multicouches (`materials.json`) ont un relief et des teintes correctes ;
- les roues accrochent les bonnes surfaces (gravier, herbe, bordures) ;
- chaque avertissement du rapport a été examiné.

Droits : le mod reste la propriété de son auteur. `attribution.json` garde le nom et l'auteur ; vérifiez les droits de redistribution avant de publier le package.

## 7. Tests et mini-mod

Tests de l'outil (depuis la racine) :

```powershell
python -I -m unittest discover -s tools/content/assetto_corsa -p "test_*.py"
```

Le mini-mod synthétique est construit par `ac_track_fixture.py` pendant les tests. Il couvre les circuits, les layouts, les spéciales, les clés inconnues, les instances, l'audit, l'inventaire et l'inscription. Il n'a pas besoin de fichiers AC réels.

Chargement d'un package par le chargeur du jeu :

```powershell
dotnet run --project src/RacingGame.DevTools -c Release -- --stages content/stages --road-frames sebring artifacts/sebring-frames.json
```

## 8. Import autonome et validation

Le skill [`/import-circuit`](../.claude/skills/import-circuit/SKILL.md) importe un mod déposé dans `<magasin>/ac_tracks` sans question : plan de huit prompts, sous-agents, branche `feature/import-<id>`, portes automatiques, juge des captures, capitalisation, puis un essai en jeu avant fusion. Défauts connus et leur détection : [retours.md](../tools/content/assetto_corsa/retours.md) ; chantiers d'amélioration : [ameliorations.md](../tools/content/assetto_corsa/ameliorations.md).

Les mêmes outils servent à la main :

```powershell
python -I tools/content/assetto_corsa/inventory_ac_track.py <dossier_du_mod> --id <id>
python -I tools/content/assetto_corsa/register_stage.py <id>
./tools/content/assetto_corsa/validate-ac-track.ps1 -Stage <id> -Godot -Capture -Recipes
python -I tools/content/assetto_corsa/audit_stage.py <id> --locate=<x>,<y>
python -I tools/content/assetto_corsa/check_recipes.py [<id> ...] [--visual]
```

`register_stage.py` inscrit un circuit neuf dans les listes du dépôt (porte C14) : référence des spéciales de `FrontiereRejeuScenarios`, empreinte de `JsonContextScenarios` (`tests/RacingGame.Frontend.Tests/Donnees/`) (relevée en lançant le scénario « json », ou lue dans `--log <sortie>`), section dans `content/stages/README.md`. Il ajoute seulement.

`validate-ac-track.ps1` enchaîne V1 audit des données (`audit_stage.py` : route, contact, obstacles, décor sous le contact, fichiers de livraison), V2 chrono et rejeu, V3 tours d'IA des trois voitures, V4 à V6 import Godot, rejeu d'un tour dans le client et arbres 3D, V7 captures du tour et planche, V8 non-régression de l'importeur sur les recettes. Rapport dans `artifacts/ac-validation/<id>/`. Seuils et limites : [portes.md](../.claude/skills/import-circuit/portes.md). V3 échoue sur Sebring (préexistant : [retours R21](../tools/content/assetto_corsa/retours.md#roulage-automatique)).
