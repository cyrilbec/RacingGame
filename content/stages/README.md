# Circuits et parcours

Chaque dossier immédiat de `stages/` qui contient un `stage.json` valide peut apparaître dans le menu. Son nom sert d’identifiant. Utilisez uniquement des minuscules ASCII, des chiffres, des tirets et des tirets bas. Le jeu charge la scène visuelle et les données de contact. Le headless charge les mêmes données de contact et de chronométrage.

Pour intégrer un circuit à partir d’un GLB, suivez le [toolkit d’intégration de circuit](../../docs/integration-circuit-toolkit.md).

## Architecture et comportement en jeu

Les spéciales sont des packages de données importées. La géométrie, les poses du décor et les volumes solides existent avant le lancement. Le chargeur indexe les triangles et les obstacles pour les interroger pendant la simulation. Le jeu livre quatre spéciales, des circuits complets à tour chronométré : [Sebring International Raceway](sebring/stage.json), [Daytona](daytona/stage.json), [Long Beach](long_beach/stage.json) et [Road Atlanta](road_atlanta/stage.json).

### Données d’une spéciale

Les noms ci-dessous sont ceux des packages fournis. Le manifeste référence par un chemin relatif au dossier du package les fichiers `route`, `terrain`, `visual`, `obstacles`, `scenery`, `rubber.map` et `water.map`. Les autres fichiers sont cherchés par leur nom fixe dans ce dossier ; chacun est facultatif.

| Fichier | Rôle |
|---|---|
| `stage.json` | Version du schéma, actuellement `1`, nom affiché, chemins vers les autres données et règles de chronométrage. Le nom du dossier donne l’identifiant. |
| `route.json` | Axe échantillonné de la route. Chaque repère (`frames`) contient une distance horizontale cumulée en mètres (`station`), un centre 3D (`center`) et une direction avant horizontale (`forward`). Le repère à une distance donnée sert à placer le véhicule ou une porte. La projection XY sur l’axe sert à estimer la progression. |
| `terrain.bin` | Maillage de contact. Chaque triangle porte un identifiant de matériau physique. Le solveur interroge cette géométrie pour obtenir la hauteur, la normale et le profil de surface sous les roues. Format : [Format physique v1](#format-physique-v1). |
| `obstacles.json` | Boîtes orientées importées pour les contacts de caisse : `center`, axes unitaires `right`, `up` et `front`, `halfSize`, dans le repère physique. |
| `scenery` | Chemin d’un fichier JSON de props (poses, tailles et volumes solides) ajoutés au contact comme des obstacles. Les packages fournis n’en ont pas. |
| `visual.glb` ou scène Godot | Terrain et décor affichés. Le chargeur Godot instancie la scène référencée par `visual`. |
| `rubber.bin`, `water.bin` | Cartes de gomme (RRB1) et de drainage (RWB1), référencées par `rubber.map` et `water.map`. Voir [Gomme optionnelle](#gomme-optionnelle) et [Eau et drainage optionnels](#eau-et-drainage-optionnels). |
| `far_height.bin` | Champ de hauteur des ombres lointaines, cuit par `tools/godot/bake-far-height.ps1`. Voir [Ombres lointaines](../../src/clients/RacingGame.Client.Godot/Track/README.md#ombres-lointaines). |
| `road_materials.json` | Matériaux de route (`road`) et de vibreur (`kerb`) du GLB, avec leurs `TEXCOORD_1` cuits par [bake_road_uv.py](../../tools/content/road_uv/bake_road_uv.py). Lu par `StageMaterials.ApplyRoad`. Voir [État de route dans les matériaux](../../src/clients/RacingGame.Client.Godot/Track/README.md#état-de-route-dans-les-matériaux). |
| `materials_look.json` | Écrit à la main, `"version": 2` : familles de matériaux par regex et aspect dans le vocabulaire générique. Voir [materials_look.json](#materials_lookjson-version-2). |
| `materials.json`, `materials/` | Paramètres et textures des sols multicouches d’un circuit Assetto Corsa. Voir [Shaders Assetto Corsa](#shaders-assetto-corsa-sols-multicouches). |
| `vegetation.json` | Arbres 3D qui remplacent des cartes d’arbres. Voir [Arbres 3D](#arbres-3d). |
| `site.json` | Lieu réel (latitude, longitude, altitude, fuseau) et orientation du tracé (`northBearingOfXDeg`), pour l’heure et le ciel. Écrit par `tools/content/site_orientation.py --stage <id> --write` et contrôlé par `tools/content/check_site.py`. Sans lui, le rendu reste « Actuel ». |
| `climate`, `phenology` | Climat du site et phénologie de la végétation de la spéciale (`grassGreen01` : herbe en dormance l'hiver) ; contrôlés par `tools/content/check_phenology.py`. |
| `road_profile.json` | Relief fin de chaussée (facultatif, absent : aucun effet, résultat identique au bit près) : amplitudes par tronçon de station et par bande de longueur d'onde, pour les longueurs d'onde que le maillage de contact ne contient pas, modulation lente d'intensité (`variation`) et raccords ou rapiéçages (`patches`). Lu par la physique (`RoadProfileField`) ; écrit par `tools/content/road_spectrum.py --emit-profile`. Voir [Relief fin de chaussée](#relief-fin-de-chaussée-road_profilejson). |
| `slabs.json` | Relevé des joints de dalles béton (facultatif, Sebring : 625 joints sur 4 matériaux). Lu par la physique (`SlabJointField`, `RacingGame.Physics`) ; écrit par `build_slabs.py`. |
| `ribbons.json` | Rubans de surface posés sur la route (joints, réparations `patch`, taches `stain`, traces `skid`) : écrits par `build_slabs.py` puis `build_patches.py`, lus par le client. Sans fichier, aucune marque. |
| `dressing.json` | Habillage de bord et de paddock (camping, panneaux, postes, écrans, public) à partir de `dressing/<id>.json`, écrit par `place_dressing.py` ; chargé par `TracksideField`. |
| `horizon.json` | Silhouettes d'immeubles lointaines (facultatif, schéma de `dressing.json`), écrit par `place_horizon.py` à partir de `dressing/<id>_horizon.json` ; chargé par `TracksideField`. |
| `acoustics.json`, `acoustics.bin` | Champ acoustique précalculé (couches d'ouverture, distance moyenne, hauteur, couvert, matière) ; écrit par `tools/content/acoustics/bake_acoustics.py`, lancé par l'import. Facultatif. |
| `kerbs.json` | Bandes de vibreurs à dents (facultatif). Chaque bande donne son axe (`points`, repère physique), sa demi-largeur, son pas (`pitchMeters`) et sa hauteur (`heightMeters`) ; les dents sont moyennées sur l’empreinte du pneu. Contrat : [profil des dents](../../docs/plans/archives/58-details-bord-piste/contrat-profil.md). |
| `trackside.json` | Objets de bord de piste placés (pneus, glissières, poteaux) à partir de la bibliothèque `content/trackside/`, généré par l’étape `bord` du réimport. Voir [trackside](../../tools/content/trackside/README.md). |

Le rendu, le contact et le chrono s’appuient sur trois données distinctes qui doivent partager le même repère. Le maillage de contact pilote l’adhérence même lorsque le matériau visible a un nom ou une apparence différente. Le bloc facultatif `surfaceBlends` du manifeste adoucit une transition d’adhérence à un écart donné de l’axe. Chaque entrée déclare `offsetMeters` (distance à l’axe en mètres, strictement positive), `halfWidthMeters` (demi-largeur du mélange, en mètres) et les deux matériaux `inside` et `outside` (noms de la liste de [Format physique v1](#format-physique-v1), en minuscules, `inside` différent d’`outside`). Les packages fournis n’en déclarent pas. Le dévers (`bank`, en radians, 0 par défaut) d’un repère de route participe à l’orientation du véhicule au départ. Le relief que les roues rencontrent vient des triangles de contact. [RoadAlignment.cs](../../src/RacingGame.Physics/Track/RoadAlignment.cs) · [ImportedTrack.cs](../../src/RacingGame.Physics/Track/ImportedTrack.cs) · [FlatBvhTrackQuery.cs](../../src/RacingGame.Physics/Track/FlatBvhTrackQuery.cs) · [CoordinateConverter.cs](../../src/clients/RacingGame.Client.Godot/CoordinateConverter.cs)

### Relief fin de chaussée (`road_profile.json`)

Le maillage de contact ne contient que les longueurs d'onde supérieures à environ deux fois sa maille. `tools/content/road_spectrum.py <spéciale>` lit la hauteur de l'asphalte le long de l'axe et des deux traces de roues (±0,8 m autour du milieu de l'asphalte, ou de l'axe sur une chaussée de plus de 24 m), retire la pente lente (filtre gaussien, σ = 15 m), calcule la densité spectrale de hauteur par fenêtres de 128 m (Hann) et l'intègre par bande de longueur d'onde. L'équivalent ISO 8608 est G_d(n0 = 0,1 cycle/m) moyenné sur 3-30 m (classes : A < 32, B < 128, C < 512, D < 2 048, en 10⁻⁶ m³). Une bande est « contenue » si sa longueur d'onde basse vaut au moins 4 fois l'arête médiane du maillage, « absente » si sa longueur d'onde haute n'atteint pas 2 fois cette arête, « partielle » entre les deux. Relevé sur les circuits livrés (milieu des trois lignes, RMS en mm) :

| Spéciale | Triangles d'asphalte | Arête médiane | 0,2-1 m | 1-3 m | 3-10 m | 10-30 m | Classe ISO équivalente |
|---|---|---|---|---|---|---|---|
| Sebring | 437 419 | 1,02 m | 0,40 (absente) | 1,22 (partielle) | 2,00 (partielle) | 4,21 (contenue) | B (G0 60·10⁻⁶) |
| Long Beach | 98 775 | 2,66 m | 0,16 (absente) | 0,20 (absente) | 0,96 (partielle) | 4,45 (partielle) | A (24·10⁻⁶) |
| Daytona | 283 488 | 1,01 m | 0,15 (absente) | 0,71 (partielle) | 3,26 (partielle) | 23,4 (contenue) | 10-30 m dominé par le dévers des virages ; hors dévers, A-B |
| Road Atlanta | 99 074 | 1,25 m | 0,04 (absente) | 0,19 (partielle) | 0,84 (partielle) | 3,85 (contenue) | A (19·10⁻⁶) |

Aucune maille ne contient 0,2-1 m (le RMS lu dans cette bande est de l'artefact de triangulation) ; Long Beach, au maillage le plus grossier, n'a pas non plus 1-3 m. Les valeurs du fichier sont donc des **estimations** : l'amplitude efficace complémentaire par bande est `sqrt(max(0, cible² − maillage²))` pour une bande absente ou partielle, 0 pour une bande contenue, avec une cible ISO choisie d'après le caractère connu de la chaussée (sans mesure) : Sebring 128·10⁻⁶ (limite haute de B, béton très bosselé), Long Beach 64·10⁻⁶ (B, rue), Daytona 16·10⁻⁶ (A, lisse), Road Atlanta 24·10⁻⁶ (A, lisse). Commande : `python -I tools/content/road_spectrum.py <id> --section-m 500 --target-g0 <G0> --emit-profile content/stages/<id>/road_profile.json`.

Format (schéma 1) : `estimation` (booléen), `source` (texte), `seed` (entier, phases des ondes), `fadeMeters` (0,05 à 5 m, fondu au bord de la bande, 1 m par défaut), `transitionMeters` (1 à 500 m, fondu entre tronçons, 60 m par défaut), `halfWidthMeters` (±, 6 m par défaut, sans `lateral`), `lateral` (`stationsMeters`, `minOffsetMeters`, `maxOffsetMeters` : bande où le relief s'applique, décalage positif à gauche de l'axe, interpolée linéairement) et `sections` : tronçons contigus `fromStationMeters`, `toStationMeters` (au moins `transitionMeters`) et `amplitudesMeters` (quatre amplitudes efficaces en m, bandes 0,2-1, 1-3, 3-10 et 10-30 m, 0 à 20 mm). Sur une piste fermée les tronçons couvrent toute la longueur. Deux blocs facultatifs, absents des anciens fichiers (qui restent lisibles) : `variation` et `patches`, décrits plus bas. L'import Assetto Corsa écrit ce fichier d'après `SIN_HEIGHT` et `SIN_LENGTH` de la surface d'asphalte dominante de `surfaces.ini` (hauteur lue comme amplitude de crête), sur un seul tronçon. 
`variation` (`wavelengthMeters` 20 à 2 000 m : un nœud d'intensité tous les ~`wavelengthMeters` ; `depth` 0 à 1,2 : écart-type du logarithme du multiplicateur de variance) module lentement l'amplitude de chaque bande le long de la piste, pour des passages lisses et d'autres bosselés. La moyenne des variances est conservée sur le tour : le RMS par bande du fichier reste vrai en moyenne. Valeurs de `variation` : estimations d'après le caractère connu de la chaussée (Sebring 90 m / 0,9 ; Long Beach 60 m / 1,0 ; Daytona 250 m / 0,6 ; Road Atlanta 150 m / 0,7), sans mesure.

`patches` : raccords et rapiéçages, plaques rectangulaires de hauteur signée. Chaque plaque : `stationMeters` et `lengthMeters` (0,04 à 200 m ; sur piste fermée elle ne franchit pas la ligne), `minOffsetMeters` et `maxOffsetMeters` (décalages latéraux, gauche positif, à ±50 m), `heightMillimeters` (signée, ±20 mm), `rampMeters` (0,01 à 2 m ; marche lissée prise dans la plaque, longueur et largeur d'au moins deux rampes) et `placement` (`ribbons` ou `estimation`). Un raccord transversal est une plaque courte sur toute la largeur. La hauteur est continue et dérivable, moyennée exactement sur l'empreinte du pneu, et ajoutée à celle des ondes ; les plaques sont triées par station au chargement (recherche binaire). Toute erreur de borne est refusée au chargement avec le numéro de la plaque (`patch 3 : …`). `placement: "ribbons"` : la position et l'emprise viennent d'un ruban `patch` ou `manhole` de `ribbons.json`, donc là où l'image les montre ; `"estimation"` : position tirée d'une graine (aucun ruban de réparation). **Dans tous les cas la hauteur est une estimation sans mesure** (module en u² entre deux bornes par circuit, signe tiré ; tampons de regard plus souvent en creux). Les rubans `joint` ne sont jamais lus : `slabs.json` porte déjà les joints de dalles de Sebring, ils ne sont pas comptés deux fois.

Génération : `python -I tools/content/road_spectrum.py <id> --augment-profile` ajoute `variation` et `patches` au `road_profile.json` existant sans toucher aux amplitudes par tronçon (`--emit-profile` les écrit aussi avec un profil neuf). Livrés : Sebring 69 plaques (rubans `patch`), Long Beach 219 (`patch` et `manhole`), Daytona 98, Road Atlanta 55, toutes en `ribbons` ; les rubans écartés franchissent la ligne ou sortent de la bande de relief.

Comportement physique : [PHYSICS.md](../../docs/PHYSICS.md#relief-fin-de-chaussée).

Joints de dalles : seul Sebring en a un relevé (`slabs.json`, textures de dalles). Long Beach (textures `road_lb_concret_*`, matériau `road_seams`) et Daytona (textures d'asphalte seules) n'en reçoivent pas : le relevé exige les textures et le GLB, absents de cette branche, et rien ne prouve des dalles sur la chaussée sans eux. À relever avec `build_slabs.py` dans le dépôt principal si les textures le montrent.

### Arbres 3D

`vegetation.json` liste les arbres 3D qui remplacent les arbres en cartes du visuel. Le rendu (niveaux de détail, distances, échelle) est décrit dans [Végétation 3D](../../src/clients/RacingGame.Client.Godot/Track/README.md#végétation-3d). Champs :

- `schemaVersion` : version du schéma, `1`.
- `clearanceM` (facultatif) : demi-largeur en mètres du couloir de l’axe laissé libre ; absent, celle de `rubber` s’applique.
- `replacesMaterials` : noms des matériaux de carte retirés du décor.
- `trees` : un objet par arbre, avec `species` (identifiant de [content/vegetation/species.json](../vegetation/README.md) ; le modèle est `content/vegetation/<species>/<species>_v<variant>.glb`), `variant` (0 à 2), `x`, `y`, `z` (pied de l’arbre en mètres, repère Godot, `y` vertical), `yawDeg` (rotation autour de la verticale, en degrés), `heightM` (hauteur voulue, en mètres) et `rMaxM` (rayon de couronne maximal, en mètres).

[extract_card_trees.py](../../tools/content/assetto_corsa/extract_card_trees.py) écrit ce fichier à partir des cartes d’un circuit Assetto Corsa : il retire les arbres plus proches de l’axe que la demi-largeur de `rubber`, fixe `rMaxM` à la distance à l’axe moins cette demi-largeur et 1,5 m (1 m au moins), remplace un chêne de `rMaxM` inférieur à 2,5 m par un `slender_oak`, et tire `variant` et `yawDeg` au hasard avec une graine fixe. Quatre clés facultatives de sa configuration ajustent ce traitement : `weldCards` soude les sommets de même position (cartes en étoile), une valeur `null` dans `cardSpecies` fait classer le matériau par la forme de ses cartes (`thresholds`), `clearanceM` remplace la demi-largeur de `rubber` dans le dégagement, et `snapToGroundM` (mètres) descend sur le sol visible un pied qui le surplombe de plus que cette valeur (cartes posées au-dessus du terrain ; le rapport donne `snappedToGround` et `maxDropM`).

### De la découverte au départ

1. Au démarrage, `StageCatalog.Discover` (`RacingGame.Frontend`) parcourt les sous-dossiers immédiats de `stages` dans la racine de contenu de l’hôte. Il lit les manifestes, vérifie la présence des fichiers référencés et, par le client, celle de la scène visuelle, et trie les entrées par nom affiché, puis par identifiant. Un manifeste ou une référence invalide est signalé dans le journal et écarté du menu. [StageCatalog.cs](../../src/RacingGame.Frontend/Content/StageCatalog.cs) · [StageVisualLoader.cs du client](../../src/clients/RacingGame.Client.Godot/Track/StageVisualLoader.cs)
2. Au lancement, `GameHost.Create` (`RacingGame.Host`) lit le manifeste puis appelle `StagePackage.Load`, qui lit l’axe, les triangles et les volumes avec le même lecteur .NET pour Godot et pour le headless. Il valide notamment l’ordre des portes, la géométrie de contact près du spawn et des portes, les indices du maillage et les axes des boîtes. Le client charge ensuite la scène visuelle (`StageVisualLoader.Load`) et vérifie que sa racine est un `Node3D`. Ses matériaux standard filtrés avec mipmaps passent en filtrage anisotrope (`StageMaterials.ApplyAnisotropicFiltering`), car l’import glTF n’en pose pas et la route s’estompe en angle rasant sans lui. Une erreur détectée à ce stade laisse le joueur sur l’écran de départ avec un message. [StagePackage.cs](../../src/RacingGame.Session/StagePackage.cs) · [GameHost.cs](../../src/RacingGame.Host/GameHost.cs)
3. `StageSetup` calcule la pose initiale à partir du tracé, du sol et de l’enfoncement statique du véhicule (`GetSpawn`). L’hôte transmet `ImportedTrack` au solveur pour les surfaces et les collisions et `StageCourse` à la session pour le chrono ; `RacingGameRoot` ajoute la scène visuelle à l’arbre Godot. [RacingGameRoot.cs](../../src/clients/RacingGame.Client.Godot/RacingGameRoot.cs) · [StageSetup.cs](../../src/RacingGame.Session/StageSetup.cs)

### Chrono et tentatives

`PhysicsSession` avance à la fréquence de simulation (1 000 Hz par défaut ; 400, 800 ou 2 000 Hz selon le réglage). À chaque pas, `StageTiming` compare les deux positions successives du véhicule. Une porte est un plan perpendiculaire à l’axe horizontal de la route, centré sur le repère à l’abscisse déclarée. Le passage compte de l’arrière vers l’avant, si le point d’intersection respecte la demi-largeur et la demi-hauteur communes aux portes du package. L’instant de passage est interpolé à l’intérieur du pas. Les arches et balises sont des repères visuels dont les poses doivent correspondre aux portes déclarées. [PhysicsSession.cs](../../src/RacingGame.Session/PhysicsSession.cs) · [StageTiming.cs](../../src/RacingGame.Session/StageTiming.cs)

Le spawn précède la porte de départ, qui déclenche le chrono. Les passages obligatoires se valident dans l’ordre, puis la porte d’arrivée fige le temps. La progression affichée repose sur la projection sur l’axe, bornée par le dernier passage validé et le suivant. Le HUD lit le statut publié par la simulation. Réinitialiser le véhicule relance une tentative et conserve le meilleur temps de la session en mémoire. [StageTiming.cs](../../src/RacingGame.Session/StageTiming.cs) · [RacingGameRoot.cs](../../src/clients/RacingGame.Client.Godot/RacingGameRoot.cs)

### Export et limites du format

Les données de `content/` (`vehicles`, `stages`, `surfaces`, `vegetation`) sont lues sur disque par l’hôte, et `ResourceLoader` charge les scènes visuelles importées. Dans le dépôt, `tools/content/link-content.ps1` relie `content/vehicles`, `content/stages`, `content/surfaces` et `content/vegetation` au projet Godot par des jonctions (`src/clients/RacingGame.Client.Godot/{vehicles,stages,surfaces,vegetation}`) : les chemins `res://stages/...` restent valides et les fichiers `.import` s’écrivent dans `content/`.

`./tools/godot/export-godot.ps1 [-Output <dossier>] [-GodotPath <console Godot>]` exporte le preset Windows (sortie par défaut : `artifacts/export/godot`) puis copie les fichiers JSON et `.bin` de `content/`, et l’audio des véhicules, dans `<sortie>/content/` à côté de l’exécutable ; l’hôte lit ce dossier `content` (ou celui que désigne `RACINGGAME_CONTENT`). L’ajout d’un dossier dans `content/stages` est pris en compte au prochain lancement après import des ressources. Une version distribuée doit être réexportée pour embarquer le nouveau dossier. Le headless lit les données sur disque et peut vérifier le chrono par rejeu depuis le même manifeste. La vérification du rendu et de l’alignement des décors se fait dans le client. [export-godot.ps1](../../tools/godot/export-godot.ps1) · [HostPaths.cs](../../src/RacingGame.Host/Session/HostPaths.cs) · [export_presets.cfg](../../src/clients/RacingGame.Client.Godot/export_presets.cfg) · [Outils](../../src/RacingGame.DevTools/Program.cs)

Le manifeste peut fixer `pitLimitKph` (km/h, facultatif) : cette consigne remplace celle du limiteur de stand du véhicule (`physics.pitLimiter.speedLimitKph`, 60 par défaut). Les stages existants ne la définissent pas.

Le terrain est interrogé par position XY, pour une seule surface praticable à un endroit donné. Avec `preferEarlierTerrainTriangles: true` dans le manifeste, le premier triangle dans le fichier de terrain gagne à chaque recouvrement en plan. Ce réglage permet de donner priorité aux surfaces roulables et de réserver le paysage aux zones non couvertes. Avec `tirePatchFollowsSlope: true`, le patch de contact d’un pneu suit la pente du plan tangent sous le centre de roue (dévers compris) ; sans la clé, la hauteur reste calculée point par point. Seul Daytona l’active. Les obstacles utilisent des boîtes orientées. Leurs formes et leur emplacement sont fournis dans le package. [FlatBvhTrackQuery.cs](../../src/RacingGame.Physics/Track/FlatBvhTrackQuery.cs) · [StageCollisionQuery.cs](../../src/RacingGame.Physics/Track/StageCollisionQuery.cs)

## Oiseaux (`wildlife.json`)

Fichier optionnel de chaque circuit (plan 64) : groupes d'oiseaux posés, en vol et rapaces en survol, générés par `tools/content/wildlife/place_birds.py --stage <id> --recipe <json>` (graine déterministe, recettes dans `tools/content/wildlife/recipes/`). Sans fichier, aucun oiseau. Lu par `RacingGame.Frontend/Wildlife/` seul ; espèces et modèles dans `content/wildlife/`.

## Sebring International Raceway

Essences (contrôle `check_flore.py`) : chênes de Virginie, laurier et élancé, pin des marais, sabal, sabal nain (`saw_palmetto`), broussailles (`scrub`).

Réimport : `./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe sebring -ImportGodot` ([sebring.json](../../tools/content/assetto_corsa/recipes/sebring.json)).

Circuit fermé importé d’un mod Assetto Corsa (auteur : Reboot Team) par [import_ac_track.py](../../tools/content/assetto_corsa/import_ac_track.py), voir [Importer un circuit Assetto Corsa](#importer-un-circuit-assetto-corsa). La route fait 5 843 m. Le spawn est à 5 m, la porte de départ à 35 m, deux passages intermédiaires à 2 197 m et 4 386 m et l’arrivée à 5 843 m ; la demi-largeur des portes est de 24 m. Le package contient `materials.json` et `materials/` (sols multicouches), `road_materials.json`, `materials_look.json`, `vegetation.json` (3 099 arbres 3D) et `far_height.bin`. Les droits de redistribution du mod restent à vérifier : [attribution.json](sebring/attribution.json) le rappelle.

Bord de piste : le lot [sebring.json](../../tools/content/trackside/lots/sebring.json) (stations 980 à 1220 m) ajoute `kerbs.json` (vibreurs) et `trackside.json` (pneus, glissières, poteaux) ; l'étape `bord` du réimport les refait, voir [trackside](../../tools/content/trackside/README.md).

## Daytona International Speedway

Essences (contrôle `check_flore.py`) : chênes de Virginie, laurier et élancé, pin des marais, sabal, sabal nain (`saw_palmetto`), broussailles (`scrub`).

Circuit fermé (layout `sportscar`, mode `loop`) importé d’un mod Assetto Corsa (auteur : Reboot Team, droits de redistribution à vérifier : [attribution.json](daytona/attribution.json)). La route fait 5 736 m (5 736,3 m mesurés). Le spawn est à 5 m, la porte de départ à 35 m, deux passages intermédiaires à 1 780 m et 3 823 m, l’arrivée à 5 736 m ; la demi-largeur des portes est de 39 m. Le package contient `stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, `rubber.bin`, `water.bin`, `road_materials.json`, `far_height.bin`, `materials.json` (sols multicouches) et `vegetation.json` (711 arbres 3D). Le GLB visuel (≈ 500 Mio) et ses textures ne sont pas versionnés (ignorés par git).

Commande (depuis la racine du dépôt ; options dans la recette [daytona.json](../../tools/content/assetto_corsa/recipes/daytona.json)) :

```powershell
./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe daytona -ImportGodot
```

Le champ `followSlope` (`-FollowSlope`) écrit `tirePatchFollowsSlope: true` dans `stage.json` ; un réimport avec `-Force` doit le conserver. `visualKeepPhysical` garde au visuel les maillages physiques de route (`1ROAD`, quatre nœuds du GLB livré), d’herbe, de bordure, de hors-piste, de sable et de voie des stands (nom physique sans équivalent visuel dans le mod) ; voir [Visuel et maillages physiques](../../docs/import-circuit-assetto-corsa.md#visuel-et-maillages-physiques).

Finition graphique (plan 65, [lots et outils](../../tools/content/trackside/README.md)) : `kerbs.json` porte 23 bandes de vibreurs à dents (628 m, `kerbs.teethV` par matériau, `kerbs.nodes` `^1KERB_`) ; `trackside.json` place 6 266 instances (3 824 pneus, 1 675 poteaux de grillage, 767 pièces de glissière) et retire 494 620 triangles du GLB ; `ribbons.json` porte 99 réparations et 70 taches (`dressing/daytona_patches.json`) ; `dressing.json` place 4 189 instances (tribunes, public, infield, paddock, commissaires) ; `vegetation.json` ajoute 3 349 plantes de sous-bois, clôtures, lisière et anneau (`dressing/daytona_horizon.json`, 819 arbres d’origine inchangés). `materials_look.json` ajoute `hiddenNodes` (`^(SKIDS|BBgrass)-`), `grass`, `soil`, `walls`, `road`, `roadLook`, `multilayer`, `flagNodes`, `vegetation.alphaFloor` et les familles `grillage`, `tole`, `crepi`, `toile`, `metal`, `vehicule`, `vitrage` (`familiesMinQuality` « Haut »). Aucun ouvrage ne couvre la piste : pas de `underpasses`.

Avertissements retenus : un seul, `heli_yellow_idling.kn5 : ROTATION=120,0,0 ignorée`. Ce fichier est écarté par `exclude` et ne fait pas partie de la piste ; l’avertissement est émis avant le filtre, il est donc sans effet sur le package. Aucune clé de surface inconnue et aucun maillage abandonné.

## Long Beach

Essences (contrôle `check_flore.py`) : palmiers washingtonia et des Canaries, ficus, jacaranda, eucalyptus, chêne de Virginie, broussailles (`scrub`). Aucune essence de Floride.

Circuit en ville fermé (layout `long_beach_imsa`, mode `loop`) importé du mod `long_beach_2024` (auteur : turtle, droits de redistribution à vérifier : [attribution.json](long_beach/attribution.json)). La route fait 3 192 m (3 191,6 m mesurés). Le spawn est à 5 m, la porte de départ à 35 m, deux passages intermédiaires à 1 656 m et 2 737 m, l’arrivée à 3 192 m ; la demi-largeur des portes est de 16 m. `obstacles.json` compte 21 979 panneaux de mur (barrières en béton modélisées en détail). Le package contient `stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, `rubber.bin`, `water.bin`, `road_materials.json`, `far_height.bin` et `materials.json` (sols multicouches). Le GLB visuel (≈ 950 Mio) et ses textures ne sont pas versionnés (ignorés par git).

Commande (depuis la racine du dépôt ; options dans la recette [long_beach.json](../../tools/content/assetto_corsa/recipes/long_beach.json)) :

```powershell
./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe long_beach -ImportGodot
```

[surface-maps/long_beach.json](../../tools/content/assetto_corsa/surface-maps/long_beach.json) classe `CARPET`, `PITS` et `OFFTRACK`. `OFFTRACK` est le sol hors piste, absent de `surfaces.ini` : il est en `Asphalt` avec une priorité basse (comme `CUT`).

Exclusions : `audio.kn5` et les commissaires animés `official_talking`, `official_walking`, `official_sitting` (sans rôle dans le package) ; `physics_road_surface.kn5`, dont les triangles tombent, après sa `POSITION`, à 578 m sous la route (écart vertical médian). `bridge_lights.kn5` et `brake-markers.kn5`, cités par le mod, en sont absents.

Avertissements retenus : aucun. Aucune clé de surface inconnue et aucun maillage abandonné.

## Road Atlanta

Essences (contrôle `check_flore.py`) : pins à encens, chêne laurier, chêne élancé, tulipiers, liquidambars, caryers, broussailles (`scrub`).

Circuit fermé (layout `full`, mode `loop`) importé du mod `jr_road_atlanta_2022` (auteur : JohnR, licence à vérifier : [attribution.json](road_atlanta/attribution.json)). La boucle fait 4 086 m (fiche du mod : 4 088 m). Le spawn est à 5 m, la porte de départ à 35 m, deux passages intermédiaires à 1 357 m et 3 272 m, l’arrivée à 4 086 m ; la demi-largeur des portes est de 21 m. Le package contient `stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, `rubber.bin`, `water.bin`, `road_materials.json` et `materials.json` (sols multicouches). Le GLB visuel et ses textures ne sont pas versionnés (ignorés par git).

Commande (depuis la racine du dépôt ; options dans la recette [road_atlanta.json](../../tools/content/assetto_corsa/recipes/road_atlanta.json)) :

```powershell
./tools/content/assetto_corsa/import-ac-track.ps1 -Recipe road_atlanta -ImportGodot
```

Exclusions : deux fichiers de commissaires du mod, absents du package. Cinq clés de surface sont confirmées par la recette.

Finition graphique (plan 62, [lots et outils](../../tools/content/trackside/README.md)) : `kerbs.json` porte 16 bandes de vibreurs à dents sur `RATL_KERB` (928 m, stations 86 à 3931 ; `RATL_KERB2` exclu) ; `ribbons.json` et `tools/content/trackside/dressing/road_atlanta_patches.json` portent 56 réparations et 70 taches, avec la clé `roadLook` (`materials_look.json`) ; `dressing.json` place 28 093 pneus instanciés (`objects.tyreMaxCell` [0,30 ; 0,95]), 2 803 buissons (4 479 arbres au total, 222 conifères en `slash_pine`), 1 691 instances de public, camping, paddock et mobilier, et la fenêtre de sol `groundWindow` par zone ; `tools/content/trackside/dressing/road_atlanta_horizon.json` porte la clé `rural` lue par `place_undergrowth.py` (anneau de sous-bois hors ville). Les grillages `RATL_FENCE` et `RATL_FENCE2` sont en famille `grillage`. Les GLB de végétation `slash_pine`, `scrub` et `saw_palmetto` sont générés hors git. Défauts non traités : mouchetis et palmiers sombres, `support_objects` (tentes) classé en toile à trancher. Les dents au volant restent à valider en jeu.

## Éclairage de nuit (`night_lights.json`)

Fichier facultatif `content/stages/<id>/night_lights.json` (`schemaVersion` 1) : `lights` (sources réelles, regroupées, ≤ 128 Unreal, ≤ 48 visibles Godot à moins de 150 m, `castsShadows` ≤ 4 par circuit), `fixtures` (appareils visibles, émissif seul), `emissiveMaterials` (`match` sur les noms de matériaux du GLB, `luminanceNits`, `litFraction`). Repère ISO de la spéciale, en mètres ; `group` ∈ `pit`, `paddock`, `street`, `oval`, `building`, `sign`. Généré par `tools/content/build_night_lights.py` (rejouable sans réseau) ; contrôle par `python -I tools/content/check_night_lights.py` (code de retour 1 sinon). Les clients ne lisent pas le fichier : la description de circuit (`rg_content_describe_stage`, bloc `nightLights`) porte les `assets` résolus par l'hôte. Sans fichier, le circuit reste sombre hors phares. Contrat : `docs/plans/archives/89-nuit-lune/contrat-eclairage-circuits.md`.

## materials_look.json (version 2)

Réglage à l'œil, dans le vrai rendu : [atelier image](../../tools/godot/README-atelier-image.md) (double-clic sur `tools/atelier-image.cmd`), qui écrit ce fichier.

Lu par l'hôte seul ; une autre version est refusée (conversion : `python -I tools/content/migrate_materials_look.py [fichier]`). Toutes les clés hors `version` sont facultatives. Les rubriques par circuit ci-dessus gardent les noms de la version 1 : la dernière colonne donne la correspondance.

`match` et `nodes` : une expression appliquée aux noms du GLB de la spéciale, ou une liste de noms exacts. Positions en repère Godot (l'hôte les convertit). Les valeurs de `kind`, `alphaMode`, `shadows`, `style` et `minQuality` sont celles des énumérations du contrat (`RacingGame.Host.Contract/StageLook.cs`) : **un nouvel effet = un nouveau type du contrat**, traité par les deux clients, jamais une clé propre à une spéciale.

| Clé | Contenu | Version 1 |
|---|---|---|
| `families` | `family`, `match` : familles de matériaux, première règle gagnante ([familles](../../src/clients/RacingGame.Client.Godot/Track/README.md#familles-de-matériaux-et-feuillage)) | inchangée |
| `road`, `soil.match`, `hiddenNodes` | surfaces en dur, sols meubles, nœuds masqués | inchangées |
| `multilayer`, `look` (dont `render`, [ci-dessous](#lookrender--réglages-dimage-par-moteur)), `underpasses`, `vegetation.haut` | réglages multicouches, environnement, passages couverts, arbres en Haut | inchangées |
| `materials` | `match` et `alphaMode`, `alphaCutoff`, `roughnessFactor`, `specularFactor`, `doubleSided`, `shadows`, `anisotropic`, `albedo` (0,3 à 1,5) et `tint` `[r, v, b]` (0,5 à 1,5) : facteur sur la couleur du matériau ; les entrées d'un même matériau se multiplient | `opaque`, `grass.matte` (`roughnessFactor` 1 et `specularFactor` 0), `walls.posters`, `underpassCasters` |
| `layers` | `kind`, `match`, `minQuality` et : `Streaks` (`strength`), `SlabTint` (`tint`, `cells`), `WallBlocks` (`albedoMax`, `jointSpacing`, `top`, `wear`), `SoilDetail` (`tile`, `relief`, `pebble`, `tintScale`), `RoadTone` (`albedo`, `saturation`, `tint`, `roughness`) | `streaks`, `slabs`, `walls`, `soil.overrides`, `roadLook` ; `familiesMinQuality` devient le `minQuality` des calques `Streaks` et `WallBlocks` |
| `ground` | `style` (`Classic`, `Varied`), `tint`, `maxLuma`, `backlight`, `names` (regex de matériaux d'herbe sans « grass » dans le nom) | `grass` |
| `vegetation.alphaCutoffFloor` | alpha sous lequel le feuillage est effacé (0 à 0,45) | `vegetation.alphaFloor` |
| `vegetation.grass`, `vegetation.foliage` | `gain` (0,3 à 1,5), `saturation` (0 à 1,5), `tint` `[r, v, b]` (chaque terme 0,5 à 1,5) : herbe (sol herbeux et brins) et feuillage ; défauts 1, 1, `[1, 1, 1]` | nouveau |

Couleur (plan 124) : `albedo` de `RoadTone` sert de gain ; `saturation` et `tint` s'ajoutent. Les multiplicateurs sont perceptuels (0,78 assombrit l'image d'environ 22 %) ; le cœur calcule la matrice linéaire `G × T_i × (s × δ + (1 − s) × w)` (`G = gain^2,2`) et la publie en neuf nombres (`color`, `grass`, `foliage` du JSON de scène), `null` si tout est au défaut. `tintScale` de `SoilDetail` est publié en facteur linéaire (`tintScale^2,2`). Valeur hors bornes : ramenée à la borne. Un `match` de `RoadTone` peut désigner un matériau multicouche (`ac_ml_*`) : la matrice s'applique après `SlabTint`, dans les deux clients, sans toucher à la rugosité.
| `water` | `kind` (`Sea`, `Pool`, `Fountain`), `match` | `water` |
| `nodes` | `kind`, `nodes` : `WindSway` (nœuds, `amplitude`, `frequency`), `KeepFullDetail` (noms de matériaux) | `flagNodes`, `fullDetail` |
| `emitters` | `kind` `WaterJet`, `at`, `height`, `lean` | `fountainJets` |
| `lights` | `kind` `Point`, `position`, `color`, `range`, `energy`, `castsShadows` | `lights` |

### `look.render` : réglages d'image par moteur

`look.render` porte un bloc par moteur (`"godot"`, `"unreal"`), avec les mêmes clés facultatives (les six dernières du tableau sont lues par Godot seul). **Les valeurs de chaque bloc sont dans l'unité du moteur concerné** : chaque client lit seulement son bloc, par le contrat (`StageSceneInfo.RenderLooks`, objet `look.render` du JSON de description). Clé ou bloc absent : le client garde sa valeur par défaut. Valeur hors bornes : ramenée aux bornes par le cœur (`RenderLookSettings`).

| Clé | Bornes | Godot (défaut) | Unreal (défaut) |
|---|---|---|---|
| `exposureEv` | -3 à 3 | EV multipliant `TonemapExposure` par 2^EV, après `look.exposure` (0) | `AutoExposureBias` de base, le mode photo s'y ajoute (0) |
| `skyLuminance` | 0,1 à 10 | facteur de l'éclat du ciel (`BackgroundEnergyMultiplier`) (1) | `SkyAndAerialPerspectiveLuminanceFactor` (2,5) |
| `toneSlope` | 0,3 à 1,5 | multiplie le contraste de l'étalonnage (1) | `FilmSlope` (0,80) |
| `toneToe` | 0 à 1 | assombrit les tons les plus sombres de la LUT (0) | `FilmToe` (0,40) |
| `contrast` | 0,5 à 2 | contraste de la LUT d'étalonnage (1,06) | `ColorContrast`, étalonnage actif seulement (1) |
| `shadowContrast` | 0,3 à 1,5 | contraste sous le pivot de la LUT, inférieur à 1 relève les ombres (1) | `LocalExposureShadowContrastScale` (0,65) |
| `vignette` | 0 à 1 | intensité du vignettage de la finition (0,15) | `VignetteIntensity`, réglage et finition actifs seulement (0,12) |
| `saturation` | 0 à 2 | multiplie la saturation de l'étalonnage (1) | non lu |
| `warmth` | -1 à 1 | négatif : froid, positif : chaud ; ±12 % sur le rouge et le bleu (0) | non lu |
| `sunIntensity` | 0 à 4 | facteur du soleil (1) | non lu |
| `ambientIntensity` | 0 à 4 | facteur de la lumière ambiante (1) | non lu |
| `fogDensity` | 0 à 10 | facteur de la densité de la brume (1) | non lu |
| `glow` | 0 à 4 | facteur du halo des hautes lumières (1) | non lu |

Godot : `toneSlope`, `toneToe`, `contrast`, `shadowContrast`, `saturation` et `warmth` s'appliquent avant la LUT commune (`content/look/grading.json`), dans une LUT composée (`Look/LookGrade.cs`). Aux valeurs par défaut, la LUT commune est posée telle quelle ; option « sans table » : ces clés n'ont pas d'effet.

Les quatre circuits portent les valeurs par défaut ci-dessus : l'image ne change pas tant qu'un circuit ne s'en écarte pas.

Les familles sont actives dès Haut quand un calque `Streaks` ou `WallBlocks` a un `minQuality` inférieur à `Ultra` ; sinon en Ultra seul.

`WindSway` prend chaque nœud pour un seul drapeau. Un nœud du GLB qui en regroupe plusieurs se découpe avec `tools/content/split_flag_nodes.py` (à refaire après un réimport du circuit).

## Importer un circuit Assetto Corsa

[tools/content/assetto_corsa/import_ac_track.py](../../tools/content/assetto_corsa/import_ac_track.py) convertit le dossier d’un mod AC, circuit fermé ou spéciale point à point, en package ci-dessus (Python 3, NumPy et Pillow ; [README de l’outil](../../tools/content/assetto_corsa/README.md)). Placez le mod **hors** de `src/clients/RacingGame.Client.Godot/` (Godot importerait les textures et les `.kn5`) ou ajoutez un fichier `.gdignore` dans son dossier. Procédure pas à pas : [guide d’import](../../docs/import-circuit-assetto-corsa.md).

```powershell
python tools/content/assetto_corsa/import_ac_track.py D:/ac_mods/sebring --layout trackday --id sebring
```

| Option | Rôle |
|---|---|
| `--list-layouts` | Liste les layouts du mod. Sans `--layout`, un layout unique est choisi automatiquement. |
| `--mode` | `auto` (défaut), `loop` ou `point-to-point`. En `auto`, une piste dont le début et la fin de l’axe sont à moins de 25 m ou de 5 pas d’échantillonnage (le plus grand des deux) est un circuit ; sinon c’est une spéciale. |
| `--axis` | CSV `x,y,z` (coordonnées AC, sens de course) de l’axe, pour un mod sans `fast_lane.ai`. |
| `--layout` | Sous-dossier du layout (`trackday`, `gp`…). Vide pour un circuit à layout unique. Sélectionne `models_<layout>.ini` et `<layout>/data`, `<layout>/ai`. |
| `--id`, `--name`, `--output` | Identifiant du package (défaut : nom du dossier), nom affiché (défaut : ui_track.json), dossier de sortie (défaut : `content/stages/<id>`). |
| `--report` | Écrit un rapport JSON (mode, avertissements, comptes, durées) après un import réussi. Les champs sont listés dans le [guide d’import](../../docs/import-circuit-assetto-corsa.md#3-choisir-un-layout-et-lire-le-rapport). |
| `--surface-map` | JSON `{"CLE": ["Asphalt", priorité]}` pour surcharger la correspondance clé AC → matériau du jeu. Une clé inconnue est classée d’après son frottement et signalée. |
| `--visual-glb` | GLB visuel déjà exporté (repère Godot) : remplace l’export automatique du décor. |
| `--no-textures` | N’exporte pas le décor KN5 : le visuel est le maillage physique coloré par surface (léger, sans décor). |
| `--max-texture` | Côté maximal des textures exportées, en pixels (défaut 0 : taille d’origine, qualité maximale). Une valeur comme 1024 réduit fortement le poids du GLB. Les textures sont encodées en JPEG qualité 100 sans sous-échantillonnage des couleurs, ou en PNG sans perte si elles ont de la transparence. |

Correspondances utilisées :

| Source AC | Résultat |
|---|---|
| Maillages `1ROAD`, `1PITLANE`, `1EDGE`, `1LINES`, `1CUT` | contact `Asphalt` |
| `1KERB` · `1SAND` · `1GRASS` · `1GRAVEL` | `Curb` · `Sand` · `Grass` · `Gravel` |
| `1DIRT`, `1MUD`, `1SNOW`, `1ICE` | `Dirt` (neige et glace deviennent `Dirt`, avec un avertissement) |
| `1ROCK` | `Gravel` |
| `1WALL` (suffixe collé compris, `1wallbarr…`, sauf clé déclarée) | `obstacles.json` (boîtes orientées, une par panneau). Ces parois AC sont invisibles et hautes (≈ 20 m) : elles ne sont pas dessinées dans le visuel par défaut. |
| `ai/fast_lane.ai` (sinon `data/ideal_line.ai`) | axe de `route.json`, rééchantillonné tous les 2 m, hauteur prise sur le contact |
| `AC_TIME_0_L/R` | porte de départ. Circuit : aussi l’arrivée, `AC_TIME_n` (n ≥ 1) donne les passages intermédiaires. Spéciale : `AC_TIME_n` le plus éloigné = arrivée, les autres = passages. |
| `ui/<layout>/ui_track.json` | nom et auteur (`attribution.json`) |

Le décor visuel est exporté automatiquement ([ac_visual.py](../../tools/content/assetto_corsa/ac_visual.py), lecteur [kn5.py](../../tools/content/assetto_corsa/kn5.py)) : tous les maillages visibles des `.kn5` du layout (hors maillages physiques et marqueurs `AC_*`) deviennent un GLB texturé nommé `<id>.glb`, un nœud par maillage KN5. Les textures DDS sont décodées avec Pillow.

- La texture diffuse de chaque matériau est reprise, avec détourage (`MASK`) pour les shaders `AT`, arbres et herbe et transparence (`BLEND`) pour les vitres et shaders alpha. Une texture de base vide (`_blank.dds`) avec une `txDetail` (`ksPerPixelMultiMap`) prend la texture de détail, répétée.
- Les sols multicouches (`ksMultilayer*`) reçoivent en plus un shader Godot, voir [Shaders Assetto Corsa](#shaders-assetto-corsa-sols-multicouches). Sans `materials.json`, le matériau PBR du GLB (texture de détail dominante répétée tous les 6 m par `KHR_texture_transform`) sert de repli.
- Les spéculaires et reflets des autres shaders AC ne sont pas reproduits.
- Sebring (layout `raceday`, textures d’origine) donne un GLB de 803 Mio et un `terrain.bin` de 16 Mio ; `--max-texture` réduit le poids du GLB au prix de la qualité des textures.

#### Audit et limites

L’import affiche un audit : orientation des faces, nombre de faces par matériau, clés inconnues, repères de route sans contact, ligne de départ éloignée de l’axe. Chaque avertissement demande un contrôle avant de jouer.

- Le spawn est à 5 m et la porte de départ à 35 m du début de l’axe, soit 30 m d’élan. Sur une spéciale, l’axe est prolongé en ligne droite si la route avant la ligne manque.
- La demi-largeur des portes est la moitié de la largeur médiane des lignes `AC_TIME_*` (7,5 m au moins).
- La route suit la ligne idéale de l’IA et non le milieu de la piste.
- Les clés de surface rallye (`GRAVEL`, `DIRT`, `MUD`, `SNOW`, `ICE`, `ROCK`) sont reconnues ; `ASPHALT`, `TARMAC` et `CONCRETE` donnent du `Asphalt`.
- Pas de `fast_lane.ai`, clé de surface inconnue, maillage physique écarté, `.kn5` illisible : voir les [cas particuliers](../../docs/import-circuit-assetto-corsa.md#4-cas-particuliers) du guide d’import. Les droits du mod restent à vérifier avant toute distribution : `attribution.json` le rappelle.

#### Couche de traces de pneus

Un GLB (par exemple un ancien circuit retiré du jeu) peut contenir une couche transparente de traces de pneus (matériau `tyres_add2`) posée 0,40 à 0,51 m au-dessus de l’asphalte. `StageMaterials.LowerTyreMarkLayer` (appelé par `StageVisualLoader.Load`) abaisse les maillages de ce matériau de `TyreMarkLayerLowerMeters` = 0,43 m, selon la verticale du circuit, et désactive leur projection d’ombres : sans cela les traces flottent et projettent leur ombre sur la voiture. L’écart à l’asphalte devient −1 à +6 cm. Les calques `groove` et `marbles` sont déjà à plat. Sans effet sur un circuit sans matériau `tyres_add2`. À contrôler en jeu à Tosa et dans les autres virages.

#### Shaders Assetto Corsa (sols multicouches)

Pour chaque matériau `ksMultilayer*`, l’import écrit materials.json à côté du GLB et les textures utiles dans `materials/` (masques et normales en PNG sans perte, couleurs en JPEG qualité 95, réduites par `--max-texture`) ; le matériau du GLB est renommé `ac_ml_<n>`. Au chargement, [StageMaterials.cs](../../src/clients/RacingGame.Client.Godot/Track/StageMaterials.cs) remplace ces matériaux par un `ShaderMaterial` [AcMultilayer.gdshader](../../src/clients/RacingGame.Client.Godot/Track/AcMultilayer.gdshader). Un circuit sans materials.json garde les matériaux du GLB.

| Paramètre du JSON → uniform | Rôle, unité, défaut |
|---|---|
| `mask` → `mask_tex` | masque RGBA lu avec les UV du maillage ; chaque canal dose une couche de détail |
| `layers` (4 chemins) → `layer_r/g/b/a` | textures de détail ; un canal sans texture reprend la première |
| `layerEnabled` → `layer_enabled` | 1 si le `mult*` AC de la couche est > 0 (0 sinon). Défaut : tout activé si tous les `mult*` valent 0 |
| `layerTile` → `layer_tile` | répétitions par UV : taille réelle de la surface / 6 m, modulée de ×0,5 à ×2 selon le `mult*` relatif |
| `base` → `base_tex`, `replaceBase` → `replace_base` | `replaceBase` vrai (base vide ou désaturée : herbe, terre) : le détail remplace la base ; faux (routes) : la base est conservée et la luminance du détail ajoute du grain |
| `detailMean`, `detailStrength` | luminance moyenne des couches (linéaire) ; intensité du grain des routes (`magicMult` × 0,8, max 1,2 ; défaut 0,8) |
| `normal` → `detail_normal` | `txDetailNM`, appliquée sans tangentes (repère déduit des dérivées d’écran, convention DirectX d’AC) à `normal_tile` = 8 répétitions et `normal_strength` = 0,6 |
| `roughness`, `fresnelC`, `fresnelExp` | rugosité de base (`0,95 − 4 × ksSpecular`, min 0,55) ; la rugosité baisse en rasant de `fresnelC × (1 − N·V)^fresnelExp` |

Ajouts par rapport à AC : brouillage de la répétition (chaque couche est lue deux fois, à échelle et angle différents, mélangées par un bruit large). Le contrôle de rendu (sens de la normale, intensité du relief, teintes) reste à faire en jeu.

Vérification : `dotnet run --project src/RacingGame.DevTools -c Release -- --stages <dossier> --road-frames <id> <sortie.json>` charge le package avec le chargeur du jeu (route, terrain, chrono, boîtes). L’alignement du visuel, la caméra et le chrono en jeu se contrôlent dans Godot après import des ressources.

## Compléter le manifeste

Ajoutez `stage.json` dans le dossier. Vous pouvez partir du [manifeste de Sebring](sebring/stage.json). Le bloc `timing` contient `spawnStationMeters`, `startStationMeters`, `checkpointsMeters` (liste), `finishStationMeters`, `gateHalfWidthMeters` et `gateHalfHeightMeters`, tous en mètres. Ajustez les abscisses pour obtenir `spawn < départ < passages < arrivée`, l’arrivée ne dépassant pas la longueur de la route. `checkpointsMeters` peut être vide. Les demi-largeur et demi-hauteur des portes sont strictement positives. Le chrono utilise le temps simulé et valide les portes dans l’ordre, en avançant.

Les chemins de données sont relatifs au dossier de la spéciale. Le champ `visual` accepte une scène `.glb`, .tscn ou `.scn`. Une scène peut référencer plusieurs modèles et matériaux, y compris des ressources communes. Le préfixe `shared:` résout un chemin de scène sous `res://assets/`. Gardez la casse exacte de chaque chemin pour l’export. Les fichiers éditables peuvent rester dans un sous-dossier protégé par `.gdignore`.

Un dossier déposé dans `content/stages` est découvert au prochain lancement, après l’import de ses ressources ; une copie distribuée reçoit les spéciales au moment de l’export (voir [Export et limites du format](#export-et-limites-du-format)).

### Gomme optionnelle

Dans `stage.json`, le bloc `rubber` définit `halfWidthMeters` (demi-largeur couverte en mètres, route, vibreurs et 3 m de dégagement compris), `map` (chemin relatif facultatif vers un `.bin` RRB1), `asphalt` et `curb` (coefficients `dryGain`, `wetLoss`, `marblesLoss` et `debrisLoss`, avec les valeurs par défaut du [README physique](../../src/RacingGame.Physics/README.md#gomme-sur-la-piste)), ainsi que `depositPerJoule` et `marblesPerJoule` (défaut 0). Sans bloc, aucune carte n'est chargée ; sans fichier de carte, une grille vide est créée. Les coefficients et autres réglages sont décrits dans le [README physique](../../src/RacingGame.Physics/README.md#gomme-sur-la-piste).

### Eau et drainage optionnels

Dans `stage.json`, le bloc `water` définit `halfWidthMeters` (demi-largeur de la grille d'eau en mètres, strictement positive ; 12 pour les circuits livrés) et `map` (chemin relatif facultatif vers un `.bin` RWB1 produit par `--build-drainage-map`, voir [le toolkit](../../docs/integration-circuit-toolkit.md)). La carte donne par cellule (0,5 m le long de la route, 0,25 m en travers) la profondeur de cuvette (0 à 50 mm), les pentes de la surface remplie et le matériau. Sans bloc, ou sans fichier de carte, `StageSetup.Drainage` est un dévers uniforme de 2 % sans cuvette ; les dimensions de la carte doivent correspondre à la route et à `halfWidthMeters`.

## Vérifier un package

```powershell
dotnet run --project src/RacingGame.DevTools -c Release -- --stages content/stages --road-frames ma_speciale artifacts/ma_speciale-frames.json
```

Cette commande valide les données physiques, puis vérifie un rejeu de franchissement des portes. Lancez ensuite la spéciale dans le jeu pour vérifier la circulation, le rendu et le dégagement des collisions.

## Format physique v1

Le terrain binaire utilise l’ordre little-endian. Il débute par les octets `04 52 53 54 31` (`RST1` avec sa longueur), suivis du nombre de sommets et du nombre de triangles en `int32`. Chaque sommet contient six `float32`, soit la position XYZ en coordonnées physiques puis trois valeurs réservées. Chaque triangle contient trois indices `int32` à partir de zéro et un octet de matériau. Les valeurs sont numérotées de 0 à 7 dans l’ordre `asphalt`, `curb`, `grass`, `gravel`, `sand`, `snow`, `ice`, `dirt`. Le fichier `obstacles.json` stocke les centres, axes unitaires et demi-dimensions des boîtes dans ce même repère physique.

