# Mercedes-AMG GT3 Evo — Spécifications

> Squelette M0 : la physique est une copie **provisoire** de la Porsche 992 GT3 R, remplacée par M3/M6. Chaque lot remplit sa section.

## Références constructeur

_À remplir (M3)._

## Modèle GLB et nœuds

Source : export Sketchfab brut (179 nœuds anonymes, 57 maillages par matériau). `tools/blender/prepare_amg_gt3.py` (Blender 5.3, `blender --background --python ... -- <source.glb> <sortie.glb> [<sortie.blend>]`, utilise `tools/blender/islands.py`) supprime la chaîne de matrices Sketchfab, oriente le véhicule (avant `-Z`, haut `+Y`, `+X` à droite, conduite à gauche), sépare par îlots de triangles (sommets de même position regroupés, attributs conservés), regroupe et nomme les pièces, recopie l'attribution dans `asset.extras`. Le `.blend` de travail est hors Git (`artifacts/mercedes-amg-gt3/`). Textures intégrées (`gltf/embedded_image_handling=3` dans le `.glb.import`, comme la Porsche).

**Dimensions** (modèle avant normalisation, m) : largeur 2,0516 (pneus), hauteur 1,2421, longueur 4,6454. Cibles de `model.tscn` : **2,049 × 1,238** (Haupt Racing Team, fiche Mercedes-AMG GT3 : 4 746 × 2 049 × 1 238 mm, non spécifiée « Evo ») et longueur **4,645 = mesure du modèle** (estimation : le modèle est 2 % plus court que 4 746 mm, alors que largeur et hauteur concordent à 0,3 % ; facteur de normalisation ≈ 1, aucun avertissement `VehicleModelNormalizer`).

**Mesures après normalisation** (pour M3/M6) : empattement **2,630 m** (essieu avant z = −1,3506, arrière z = +1,2791) ; voie avant **1,719 m**, arrière **1,730 m** ; moyeux avant y = 0,340, arrière y = 0,356 ; rayon de pneu **0,340 m (avant) et 0,355 m (arrière)**, d'où `visual.importedWheelRadiusMeters` = 0,3475 (moyenne). Pneu : largeur 0,292 (avant) / 0,304 m (arrière), matériau opaque `StandardMaterial3D`.

| Nœud (sous `Asset`) | Contenu |
|---|---|
| `WheelFrontLeft/Right`, `WheelRearLeft/Right` | groupes de roue, origine au moyeu, axe de rotation parallèle à X ; chacun contient `Rim<Roue>` (jante, disque, écrous, logo de bouchon), `Tire<Roue>` (tore de 1 848 triangles, pneu seul) et `<Roue>Caliper` (étriers) |
| `Cockpit/SteeringWheel` | volant (24 968 triangles : couronne, boutons, étiquettes) ; couronne verticale (normale mesurée +Z Godot, sans inclinaison), `steering_wheel_group_path` |
| `Cockpit/Display` | écran du tableau de bord (138 triangles) |
| `Cockpit/Led_00…Led_09` | 10 LED de 22 triangles, de gauche à droite (X croissant) |
| `Cockpit/CenterMirror` | glace du rétroviseur central (44 triangles, matériau propre `MirrorGlass`) ; `Cockpit/CenterMirrorHousing` : boîtier (938 triangles, non déclaré comme miroir) |
| `Body/MirrorLeft`, `Body/MirrorRight` | glaces des rétroviseurs de portière (63 triangles, `MirrorGlass`, ex-`WorldGridMaterial`) ; les boîtiers restent dans la carrosserie |
| `Body/Windshield` | pare-brise (630 triangles) ; l'autocollant de pare-brise reste dans `Windows_Stickers` |
| `Body/WiperLeft`, `Body/WiperRight` | bras + balai (1 500 / 1 420 triangles), origine au pivot : gauche (−0,675 ; 0,734 ; −0,671), droite (0,236 ; 0,762 ; −0,706) en repère Godot normalisé |
| `Body/BrakeLamps` | feux stop (matériau `BrakeLamps` rouge émissif, 1 704 triangles : barres LED des feux arrière et troisième feu central) |
| `Cabin/Harness`, `Cabin/WindowNet` | sangles/filets côté milieu (1 662 triangles) et côté portière (1 774 triangles), voir réserves |
| `Body/Object_N` | le reste de la carrosserie et de l'habitacle, tel que livré |

Marqueurs de `model.tscn` (repère normalisé, estimés d'après la géométrie) : `DriverEye` (−0,40 ; 0,93 ; 0,55, d'après la tête d'appui), `SteeringWheel` (−0,398 ; 0,710 ; 0,206, centre de la couronne), `HeadlightLeft/Right` (±0,724 ; 0,575 ; −1,862), `BrakeLightLeft/Right` (−0,587 / 0,577 ; 0,70 ; 2,087, centre des barres LED), `Exhaust` (0 ; 0,28 ; 2,26, **estimation**, sorties sous le diffuseur). Les marqueurs d'habitacle (`WiperPivot*`, `WiperMotor`, `Keychain`) sont ajoutés par M4.

Réserves : (1) Godot rend uniques les noms de nœuds de tout le GLB, d'où `Tire<Roue>` et `Rim<Roue>` au lieu de `Tire` ; chemins pour `visual.tireDeformation.tireMeshes` : `TireFrontLeft`, `TireFrontRight`, `TireRearLeft`, `TireRearRight` (relatifs au groupe de roue). (2) Le modèle ne contient pas de harnais distinct : `Cabin/Harness` regroupe les filets/sangles côté milieu (X > −0,5) et `Cabin/WindowNet` ceux côté portière (X < −0,5), tous deux faits de sangles croisées ; à confirmer visuellement en jeu par M4. (3) L'étrier arrière gauche est plus petit (2 962 triangles contre 3 652) dans le modèle source. (4) Feux de recul et clignotants : non distingués dans le modèle, laissés sur leurs matériaux d'origine. (5) Second écran (chrono) non identifié : M5 ajoute un quad dans `model.tscn` s'il le faut.

## Modèle et réglages RacingGame

_À remplir (M3)._

## Aérodynamique

_À remplir (M6)._

## Écran du tableau de bord et réglages du cockpit

_À remplir (M3 : cockpit ; M5 : écran)._

## LED du tableau de bord

_À remplir (M5)._

## Masses non suspendues et pneus

_À remplir (M3)._

## Ralenti

_À remplir (M3)._

## Audio

**Provenance.** Banque `audio/rss_gtm_mercer_v8.bank` (170 Mo, FMOD Studio, même format 80/70 que la Porsche), versionnée via Git LFS (`.gitattributes`, décision D2). Les dossiers `sound/Mercedes AMG GT3/` ne sont pas suivis par Git ; seul le `.bank` du paquet est utilisé. Les `Master.bank` (43,8 Mo) et `Master.strings.bank` (128 Ko) sont des copies identiques (octet à octet) de celles de la Porsche, dont les 29 GUID de bus, VCA et instantanés sont communs (d'après le plan, non relus ici).

**Inventaire** (`tools/fmod_bank_inspect --instances`, sortie dans `artifacts/mercedes-amg-gt3/bank_inventory.json`) : 19 événements, les 11 rôles de `studioEvents` se chargent et créent une instance (0 erreur). Bornes relevées : `rpms` 0–20000 (`engineExt`), `rpms` 0–15000 (`engineInt`), `drivetrain_speed` 0–350 (`transmission`), `speed` 0–500 (`wind`), identiques aux défauts. Aucun `studioParameters` n'est donc déclaré ; les noms de paramètres sont ceux par défaut.

**Bloc `audio`.** `bank`, `studioMasterBanks` (strings puis Master), `studioEvents` (GUID de `GUIDs.txt`, table de M2). `studioCabinVibrationGain` 6 et `cabinVibration` sont repris de la Porsche, **estimation non mesurée sur la Mercedes, à régler en jeu** (le V8 et la masse diffèrent). Le réglage du crissement (`slipStart01`, `gripStart01`, `minTireSpeedMps`, `minTireLoadNewtons`, `smoothingSeconds`, `minDistanceMeters`, `maxDistanceMeters`) n'est pas déclaré : ce sont les défauts documentés, comme pour la Porsche. Le bloc `audio.wipers` est ajouté par M4.

**Pas de turbo.** Le V8 atmosphérique n'a pas d'événement `turbo` ni de `physics.engine.turbo` ; les événements `tractioncontrol_*`, `gear_grind`, `horn`, `door`, `wheel` et `bodywork` ne sont pas branchés, comme pour la Porsche.

**Vérification.** `RacingGame.Physics.Headless` : le scénario `StudioAudioScenarios` vérifie désormais, pour chaque package qui déclare une banque, les deux Master banks, les 11 rôles et un fichier réel (pas un pointeur Git LFS non tiré). Essais restants en jeu : niveau du moteur et des vibrations, crissement, et vérification de la lecture réelle dans Godot (`tools/verify_*` non exécutés ici).

## Attribution du modèle

« Mercedes AMG GT3 Evo 2020 | www.vecarz.com » par **vecarz** (https://sketchfab.com/heynic), licence **CC BY 4.0** (http://creativecommons.org/licenses/by/4.0/), source : https://sketchfab.com/3d-models/mercedes-amg-gt3-evo-2020-wwwvecarzcom-39e77243109f4e5cb7134b6f31c8f619. Modifications : réorientation, séparation et renommage des pièces, matériaux `BrakeLamps` et `MirrorGlass`, par `tools/blender/prepare_amg_gt3.py`. L'attribution est aussi dans `asset.extras` du GLB.
