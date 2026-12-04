# Créer un véhicule à partir d’un modèle GLB

## Ajouter une voiture

Liste de contrôle. Le détail de chaque étape suit dans ce document ; le schéma [`vehicle.schema.json`](vehicle.schema.json) décrit tous les champs du manifeste (unités, bornes, défauts). Aucun code C# propre à la voiture n'est à écrire, et le dossier `vehicles/` ne contient aucun modèle à copier : tout sous-dossier avec un `vehicle.json` est découvert comme véhicule.

1. **Dossier et identifiant** : créer `vehicles/<id>/` (`id` court, stable, identique au champ `id` du manifeste, par exemple `2024_mercedes_amg_gt3`).
2. **Export GLB** : un seul véhicule, `-Z` vers l'avant, `+Y` vers le haut, dans `<id>/` (section 1). Quatre groupes `WheelFrontLeft`, `WheelFrontRight`, `WheelRearLeft`, `WheelRearRight` sous la racine importée. Laisser Godot générer le `.import` et le versionner.
3. **`model.tscn`** : racine `Node3D` avec `VehicleModelNormalizer.gd`, enfant `Asset` (le GLB), quatre pivots de roue homonymes, puis les marqueurs facultatifs (section 2) : `DriverEye`, `HoodCamera`, `SteeringWheel`, `WiperPivot` (et `WiperPivot2`…, `WiperMotor`), `Keychain`, `BrakeLightLeft` / `BrakeLightRight`, `HeadlightLeft` / `HeadlightRight`, `Exhaust`.
4. **`vehicle.json` minimal** : `"$schema": "../vehicle.schema.json"` (complétion et validation dans l'éditeur), `schemaVersion` (1), `id`, `displayName`, `visual` (`scene`, `importedWheelRadiusMeters`) et `physics` avec au minimum `massComponents` (dont un `driver`), `chassisCollisionSpheres`, `wheelbaseMeters`, `frontTrackMeters`, `rearTrackMeters`, `wheelRadiusMeters`, `steeringRatio`, `engine` (`idleRpm`, `redlineRpm`, `torqueCurve`), `gearbox` (`forwardRatios`, `reverseRatio`, `finalDriveRatio`), `tires` (`radiusMeters`, `longitudinalGrip`, `lateralGrip`). Copier la Porsche et ajuster est le plus sûr (section 3).
5. **Sections facultatives**, chacune active une fonction et, absente, la désactive sans erreur :

   | Section | Fonction activée |
   |---|---|
   | `visual.nodes` | harnais, filet de vitre, rétroviseurs plans (un champ par fonction) |
   | `visual.rainLight` | feu de pluie arrière : `node`, `mode` (`steady` ou `blink`), `frequencyHz` |
   | `visual.wipers` | essuie-glaces : moteur, tringlerie, 1 à 4 balais, frottement ; son : `audio.wipers` |
   | `visual.centerMirrorMode` | rétroviseur central : reflet (`"mirror"`, défaut) ou écran de caméra arrière (`"camera"`) |
   | `visual.keychain` | peluche suspendue au rétroviseur intérieur |
   | `physics.fuel` | consommation, masse de carburant variable, alerte de réserve (avec une masse `fuel`) |
   | `physics.engineThermal`, `physics.pitLimiter`, `physics.upshift` | températures eau et huile, limiteur de pit, indicateur de passage |
   | `physics.driverAids`, `physics.cockpit` | ABS et antipatinage fixes ; réglages ABS, TC, répartition de freinage, cartographies depuis le cockpit |
   | `physics.engine.turbo`, `physics.aerodynamics`, `physics.gearbox.clutch/converter/shiftSchedule` | turbo et anti-lag ; aérodynamique, carte aéro, éléments actifs ; embrayage, convertisseur, boîte automatique |
   | `physics.steering`, `physics.suspension.front/rear`, `physics.tires.frontModel/rearModel`, `physics.surfaces` | géométrie et indices de retour de force ; réglages par essieu ; pneus thermiques et usure ; adhérence par sol |
   | `audio` | `bank` + `studioMasterBanks` + `studioEvents` + `studioParameters` : moteur et ambiances Studio ; `cabinVibration` : vibreurs ; `wipers` : son des essuie-glaces ; absent : silence |
   | `dashboardLights`, `dashboardDisplay`, `lapTimerDisplay` | LED du tableau de bord ; écran (gabarits `generic`, `gt3`, `amg`) ; chronomètre de spéciale (`lapTimer`) |

6. **Banque Studio** (si la voiture a du son) : placer les `.bank` dans `<id>/audio/`, renseigner `audio` (section « Audio véhicule ») et, si les paramètres du projet Studio diffèrent de ceux de la Porsche, `audio.studioParameters`.
7. **Contrôle** : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --check-vehicle <id>` charge et valide le paquet, puis liste les marqueurs et fonctions présents ou absents. Avec le paquet Python `jsonschema` : `python -I tools/content/validate_vehicle_schema.py` vérifie les clés et les bornes d'après le schéma. Validation complète : `./tools/verify.ps1` (section 4).
8. **`SPECIFICATIONS.md`** : mesures, sources et hypothèses du véhicule (modèle en bas de la section 3).

### Valider le nouveau package

1. Terminer l’import dans le projet qui sera lancé, puis appuyer sur **F5** et vérifier que le nouveau nom apparaît dans le menu et que la spéciale démarre avec ce véhicule. Les manifestes invalides ou les scènes introuvables sont signalés dans la sortie Godot. Pour ouvrir directement la spéciale avec le nouveau véhicule, créer la scène preview.tscn ci-dessous et la lancer avec **F6**. Vérifier qu’aucun avertissement `VehicleModelNormalizer` n’indique une différence de proportions supérieure à 5 %.
2. **Valider le braquage avec le véhicule en jeu.** À l’arrêt, braquer à gauche puis à droite. Les pneus et jantes des deux roues avant doivent suivre le braquage autour de leurs moyeux et revenir au centre quand la commande est relâchée. Les roues arrière restent droites. En roulant, vérifier que les quatre roues tournent autour de X, que les pneus restent dans les passages de roue et qu’aucune copie fixe ne reste visible derrière eux. Sans interface, simuler les entrées de braquage et vérifier à la fois les angles des nœuds `Steering` et la présence des maillages visibles sous chaque `Spin`. Un lancement sans erreur ne suffit pas à vérifier l’animation.
3. Contrôler l’assiette, la taille et les textures. En roulant, appuyer sur **↓** et vérifier une par une que les optiques prévues s’intensifient, puis relâcher la touche et vérifier que chacune revient à sa faible intensité. Confirmer que les autres surfaces gardent leur apparence. En mode headless, vérifier que les surfaces de chaque optique prévue sont couvertes par `BrakeLamps`, même si plusieurs optiques partagent une surface. Vérifier aussi le passage de `EmissionEnergyMultiplier` de `0.12` à `2.8`, puis à `0.12`. Essayer la marche arrière, le débattement sur le gravier et dans l’herbe et les autres effets présents. Retirer la scène temporaire après les essais.
4. Depuis la racine du dépôt, lancer `dotnet run --project src/RacingGame.Physics.Headless/RacingGame.Physics.Headless.csproj` pour valider les profils de référence et les scénarios reproductibles. Noter dans `SPECIFICATIONS.md` comment les roues ont été séparées et quels contrôles ont été effectués sur le **nouveau** package.
5. Pour distribuer le jeu, utiliser le préréglage **Windows Desktop** et les modèles d’export **Godot .NET** de la version du projet. Le préréglage inclut `vehicles/*/vehicle.json` avec les ressources des scènes. Reprendre ce filtre dans les autres préréglages d’export et vérifier que le nouveau véhicule apparaît et se lance depuis le menu exporté.

```text
[gd_scene load_steps=2 format=3]

[ext_resource type="PackedScene" path="res://Main.tscn" id="1_main"]

[node name="VehiclePreview" instance=ExtResource("1_main")]
VehiclePackagePath = "res://vehicles/mon_vehicule/vehicle.json"
```

Pour un contrôle de chargement sans interface sur Windows, renseigner le chemin de l’exécutable console de **Godot .NET**. Lire la sortie de Godot pour repérer les erreurs d’import, de manifeste, de normalisation d’échelle ou de pivots. [Options de ligne de commande Godot](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)

```powershell
$Godot = 'C:/chemin/vers/Godot_mono_console.exe'
$project = (Resolve-Path 'src/clients/RacingGame.Client.Godot').Path
& $Godot --headless --path $project --editor --import
if ($LASTEXITCODE -ne 0) { throw "Échec de l’import Godot." }
dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj
if ($LASTEXITCODE -ne 0) { throw "Échec de la compilation du client." }
& $Godot --headless --path $project --quit-after 120 res://vehicles/mon_vehicule/preview.tscn
if ($LASTEXITCODE -ne 0) { throw "Échec du lancement de la scène." }
```

Avant de livrer, vérifier `git status --short`. Le package comprend les sources, les réglages d’import et la fiche de mesures. Retirer la scène de prévisualisation temporaire et garder `.godot/imported/` hors de Git. Si la validation a eu lieu dans une copie, refaire l’import dans le projet de jeu avant de le lancer.

### Fiche de spécifications à copier

Ajouter au dossier une fiche `SPECIFICATIONS.md` avec la variante exacte et la provenance des valeurs. Indiquer les estimations et les réglages de jouabilité dans la colonne de droite.

| Mesure ou réglage | Valeur et unité | Source, estimation ou méthode de mesure |
|---|---|---|
| Fichier GLB, auteur et licence si connus | | |
| Modèle, année, variante, transmission | | |
| Dimensions extérieures GLB (largeur, hauteur, longueur) et source | | |
| Masse, empattement, voies | | |
| Masse, position et inertie propre des composants | | |
| Véhicule vide (sans essence ni pilote) : masse et source | | |
| Pilote : 80 kg, position du centre de gravité (depuis `DriverEye` ou estimée) | | |
| Carburant : capacité (L et kg), demi-plein par défaut, position du réservoir | | |
| Carburant : consommation spécifique (g/kWh), débit au ralenti (g/s), densité, seuil de réserve | | |
| Répartition avant/arrière, hauteur du centre de masse et inerties totales | | |
| Rayon de roue physique et rayon du modèle importé | | |
| Ralenti, régime maximal et points de la courbe de couple | | |
| Rapports, pont, convertisseur et passages de vitesse | | |
| Débattement, raideur, amortissement et antiroulis par essieu | | |
| Masse non suspendue par roue, raideur et amortissement radiaux | | |
| Volumes de collision et garde au sol | | |
| Glissement au pic de freinage, adhérence à roue bloquée, adhérence statique et empreinte | | |
| Direction et retour de force : géométrie (chasse, inclinaison de pivot, déport, Ackermann, rapport) et mécanique de direction (inertie, frottement, amortissement, butée ramenés au volant) | | |
| Suspension et cinématique : points d’ancrage (triangles, biellette, combiné, barre), course de crémaillère par radian, rapports de levier, centres de roulis, anti-plongée et anti-cabrage résultants | | |
| Essais en jeu et écarts observés | | |

## Préparation Blender et GLB

### Résultat attendu

L’entrée est un modèle **glTF binaire `.glb`**, avec ses matériaux et textures intégrés ou conservés dans le package. Le GLB doit contenir uniquement le véhicule, être orienté dans le repère Godot (**`-Z` vers l’avant, `+Y` vers le haut, `+X` vers la droite**) et présenter la longueur du véhicule sur l’axe Z. Son unité et son échelle d’origine peuvent varier : le package normalise automatiquement l’asset à partir de dimensions de référence.

Donner au véhicule un identifiant court et stable, par exemple `mon_vehicule`. Garder le GLB et les ressources externes référencées dans son dossier. Consigner les mesures, leurs sources et les hypothèses dans `SPECIFICATIONS.md`.

Pour un GLB Sketchfab de GT3, l’outil `tools/content/blender/prepare_amg_gt3.py` fait l’import, la suppression de la chaîne de matrices Sketchfab, l’orientation, la séparation des roues, du volant, de l’écran, des LED, des rétroviseurs, des essuie-glaces et des feux stop, puis l’export et la recopie de l’attribution : `blender --background --python tools/content/blender/prepare_amg_gt3.py -- <source.glb> <sortie.glb> [<sortie.blend>]`. Le modèle de la Mercedes-AMG GT3 (`mercedes_amg_gt3`) a été produit ainsi ; le script est spécifique à ce modèle, à adapter pour un autre.

```text
vehicles/
└── mon_vehicule/
    ├── vehicle.json
    ├── model.tscn
    ├── SPECIFICATIONS.md
    └── assets/
        ├── model.glb
        ├── model.glb.import   # réglages générés par Godot, à versionner
        └── textures/       # seulement si elles ne sont pas intégrées au GLB
```

Après une copie ou un déplacement, vérifier que les références de texture et de scène restent dans le package. Godot importe les scènes GLB directement. [Formats 3D pris en charge par Godot](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html)

### Importer et contrôler le GLB

1. Copier le fichier fourni dans `content/vehicles/<id>/assets/model.glb`.
2. Vérifier l’orientation du véhicule : avant vers `-Z`, haut vers `+Y`, droite vers `+X`. Retirer les socles, décors, caméras et objets de présentation, car leurs maillages fausseraient la mesure automatique.
3. Vérifier les matériaux et textures. Les textures externes doivent rester dans `assets/` avec leurs noms et chemins relatifs.
4. Relever les dimensions extérieures de référence en mètres : largeur, hauteur et longueur. Utiliser une source constructeur ou inscrire clairement l’estimation dans `SPECIFICATIONS.md`.
5. Depuis la racine du dépôt, importer le GLB avec Godot .NET avant le premier lancement. Refaire l’import après l’ajout, le remplacement ou le déplacement du GLB, ainsi qu’après une nouvelle copie du projet ou une suppression du cache. Le chemin `--path` doit désigner le dossier `src/clients/RacingGame.Client.Godot` qui sera réellement lancé.

```powershell
$Godot = 'C:/chemin/vers/Godot_mono_console.exe'
$project = (Resolve-Path 'src/clients/RacingGame.Client.Godot').Path
& $Godot --headless --path $project --editor --import
if ($LASTEXITCODE -ne 0) { throw "Échec de l’import Godot." }
```

Godot crée un fichier `.glb.import` à côté du modèle et génère la scène binaire dans `.godot/imported/`. Versionner le GLB, son fichier `.import` et les éventuelles textures externes. Régénérer le cache dans chaque copie du projet. Dans l’éditeur, attendre la fin de l’analyse et de l’import avant **F5** ou **F6**. [Fonctionnement de l’import Godot](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/import_process.html)

#### Réparer une scène importée manquante

Si le journal commence par `Cannot open file 'res://.godot/imported/…glb-….scn'`, vérifier que le GLB est présent au chemin `[ext_resource]` de `model.tscn`, puis relancer la commande d’import ci-dessus dans le projet concerné. Dans l’éditeur, la même opération se fait en sélectionnant le GLB dans **Système de fichiers**, puis **Importer → Réimporter**. Le chemin exact de la scène à vérifier se trouve dans `[remap]` du fichier `.glb.import`.

Dans ce cas, les messages `[ext_resource] referenced non-existent resource`, `Node './Asset' … has vanished` et `WheelFrontLeft` peuvent tous découler de la même scène importée manquante. Vérifier les pivots si leur erreur persiste après un import réussi et un nouveau lancement.

### Créer la scène et normaliser automatiquement l’échelle

Chaque `model.tscn` doit avoir une racine `Node3D`, un enfant direct `Asset` qui instancie le GLB, et les quatre pivots de roue requis. Attacher [`VehicleModelNormalizer.gd`](../../src/clients/RacingGame.Client.Godot/Vehicle/VehicleModelNormalizer.gd) à la racine. Le normaliseur mesure les maillages du GLB à l’exécution, calcule un facteur uniforme à partir de la longueur de référence, centre l’asset en X/Z et place son point le plus bas sur `Y = 0`. La scène se met donc à l’échelle automatiquement à chaque nouvelle intégration, sans recopier un facteur manuel.

Dans `model.tscn`, renseigner `target_dimensions_meters` en **mètres et dans l’ordre largeur (X), hauteur (Y), longueur (Z)**. Le calcul est `facteur = longueur cible / longueur mesurée`; l’échelle reste uniforme pour préserver les proportions. Le normaliseur applique ensuite `position.x = -centre.x × facteur`, `position.y = -minimum.y × facteur` et `position.z = -centre.z × facteur`, pour centrer la carrosserie et poser sa base au sol. Si la largeur ou la hauteur obtenue s’écarte de plus de 5 % des valeurs indiquées, Godot émet un avertissement : vérifier l’orientation, retirer les objets étrangers au véhicule et confirmer les dimensions de référence. Ne pas ajouter de transformation manuelle au nœud `Asset` : le normaliseur la remet à l’identité avant de calculer.

Exemple à adapter avec les dimensions du véhicule et les positions mesurées des moyeux :

```text
[gd_scene load_steps=3 format=3]

[ext_resource type="PackedScene" path="res://vehicles/mon_vehicule/assets/model.glb" id="1_asset"]
[ext_resource type="Script" path="res://Vehicle/VehicleModelNormalizer.gd" id="2_normalizer"]

[node name="VehicleModel" type="Node3D"]
script = ExtResource("2_normalizer")
target_dimensions_meters = Vector3(1.91, 1.12, 4.29)
attach_imported_wheels = true

[node name="Asset" parent="." instance=ExtResource("1_asset")]

[node name="WheelFrontLeft" type="Node3D" parent="."]
position = Vector3(-0.78, 0.33, -1.225)

[node name="WheelFrontRight" type="Node3D" parent="."]
position = Vector3(0.78, 0.33, -1.225)

[node name="WheelRearLeft" type="Node3D" parent="."]
position = Vector3(-0.78, 0.33, 1.225)

[node name="WheelRearRight" type="Node3D" parent="."]
position = Vector3(0.78, 0.33, 1.225)
```

#### Préparer le braquage et le roulement des roues

1. **Inspecter la géométrie du GLB et l’arbre importé dans Godot.** Identifier les quatre pneus et jantes d’après leur position et leur forme, même s’ils partagent un maillage avec la carrosserie. Dans ce cas, repérer les îlots de triangles connectés. Pour traverser les coutures UV ou les ruptures de normales, regrouper les sommets de même position pour l’analyse, puis conserver les attributs d’origine à l’export. Déplacer les triangles des pneus et des jantes dans leurs groupes respectifs, avec leurs matériaux, et retirer ces triangles du maillage de la carrosserie. Confirmer qu’aucune roue fixe ne subsiste sous la carrosserie et que les ailes et les passages de roue restent intacts.
2. **Préparer les groupes dans le GLB.** Sous la racine importée (le futur nœud `Asset`), créer quatre enfants directs nommés exactement `WheelFrontLeft`, `WheelFrontRight`, `WheelRearLeft` et `WheelRearRight`. Placer l’origine de chaque groupe au centre du moyeu, avec l’axe de rotation du pneu parallèle à X. Garder la position des maillages par rapport à leur moyeu lorsque leur parent change. Dans le repère Godot, le X gauche est inférieur au X droit et le Z moyen de l’essieu avant est inférieur à celui de l’arrière.
3. **Relier les groupes au rendu.** Avec `attach_imported_wheels = true`, garder les quatre pivots homonymes comme enfants directs de `VehicleModel`, à côté de `Asset`. Renseigner leur position initiale en mètres d’après les centres de moyeux après mise à l’échelle. Le chargeur vérifie leurs voies et leur empattement dès l’instanciation, avant que le normaliseur les recale sur les groupes du GLB et déplace ces groupes sous leurs pivots. Le rendu utilise ensuite `Steering` pour braquer les roues avant autour de Y et `Spin` pour faire tourner les quatre roues autour de X.
4. **Mesurer et décider avant la livraison.** Mesurer le rayon visuel du pneu après normalisation et le reporter dans `visual.importedWheelRadiusMeters`. Comparer l’empattement et les voies mesurés aux valeurs physiques du manifeste. Si les pneus et les jantes ne peuvent pas être séparés proprement, indiquer que le braquage visuel reste bloqué et demander un GLB avec roues séparées. La présence de quatre pivots vides ne valide pas l’intégration.

Dans un groupe de roue importé, un enfant direct facultatif peut regrouper les maillages de l’étrier. Ajouter le suffixe `Caliper` au nom de la roue, par exemple `WheelFrontLeftCaliper`. Ce nom reste unique à l’import. La vue déplace l’étrier sous `Steering` pour qu’il suive le braquage et la suspension tandis que la jante, le pneu et le disque roulent sous `Spin`.

Pour la déformation visuelle des pneus (`visual.tireDeformation`), séparer le pneu de la jante dans un nœud dédié sous le groupe de roue (par exemple `GEO_TIRE_LF_12`) et lui donner un matériau `StandardMaterial3D` opaque ; renseigner `tireMeshes` avec le chemin de ce nœud **relatif au groupe de roue importé**. Le composant s’attache dans `BuildWheel`, après le `Reparent` des groupes sous `Spin`, et mesure R, Rb et la demi-largeur sur les sommets : le pneu doit donc être un tore net, jante exclue. Les nœuds de pneu portent parfois une rotation de 180° autour de Y : le rendu passe par `GlobalTransform`, ne pas supposer que le repère du maillage est celui du moyeu.

#### Préparer la vue intérieure et le volant

Deux enfants directs facultatifs de la racine de `model.tscn` activent l’habitacle :

##### Œil du pilote et rétroviseurs

- **`DriverEye`** (`Marker3D`) : position des yeux du pilote, en mètres, dans le repère normalisé. Sans lui, la vue intérieure est absente du cycle de caméra.
- **`HoodCamera`** (`Marker3D`, enfant direct de la racine de `model.tscn`, comme `DriverEye`) : position de l'œil de la caméra capot. Son orientation est ignorée (l'inclinaison vient de `visual.hoodCamera.pitchDownDegrees`). Absent : position heuristique actuelle.
- **Rétroviseurs** (facultatifs, `visual.nodes.centerMirror` et `visual.nodes.sideMirrors`, voir plus bas) : chaque nœud déclaré (le nœud lui-même ou un `MeshInstance3D` en dessous ; la Porsche en a trois : `MIRROR_L_160`, `MIRROR_R_179`, `MIRROR_C_327`) devient un miroir en vue intérieure.
  - Le rôle (central ou portière) et le rendu (reflet ou écran) sont indépendants.
  - Les rétroviseurs de portière et, par défaut, le central sont des reflets : un `SubViewport` par miroir est rendu depuis l’œil réfléchi par le plan du miroir (plan ajusté sur les sommets du maillage) puis projeté sur la face.
  - Le central garde l’orientation de son maillage (aucun réglage).
  - Chaque miroir (central et portières) a une caméra qui regarde le long de la normale avec un frustum décentré dont le plan proche est la vitre : le boîtier, fondu dans les maillages de l’habitacle ou de la carrosserie, est ainsi coupé (sans cela, la coque d’un rétroviseur de portière remplit l’image).
  - Il montre ce que le modèle laisse voir derrière le pilote (habitacle arrière, arceau ; la lunette arrière de la Porsche est obstruée dans le modèle, la piste n’y apparaît donc pas)
  - la peluche et le pilote restent sur la couche visuelle 1 et peuvent donc s’y voir. Avec `visual.centerMirrorMode: "camera"`, le nœud `centerMirror` est au contraire un écran de caméra : il affiche le flux d’une caméra arrière (même position que « Regarder derrière », image non inversée gauche/droite, 768×128 px). Le côté (gauche si X < 0 dans le repère du véhicule) est déduit de la position, pas du nom. « Regarder à gauche / à droite » vise le centre de ces deux miroirs. Les faces sont sur la couche visuelle 2 pour ne pas se voir elles-mêmes
  - hors vue intérieure, le matériau d’origine est conservé. La caméra arrière de « Regarder derrière » est placée derrière le point le plus reculé de la carrosserie, à hauteur de toit.

##### Réglage des rétroviseurs

- **Réglage des rétroviseurs** (portière gauche, portière droite, central en mode reflet) : chaque rétroviseur a un mode. « Par défaut » (mode initial de tout véhicule et de tout ancien fichier) : la vitre est orientée pour renvoyer le rayon de l’œil de repos du pilote (marqueur `DriverEye` + siège, sans mouvement de tête) droit vers l’arrière du véhicule, recalculé à chaque changement de siège
  - pour le central, on y ajoute le décalage fixe du véhicule `visual.centerMirrorYawDegrees` / `centerMirrorPitchDegrees` (degrés de vitre, ±15, défaut 0 ; yaw positif = voit plus à droite, pitch positif = voit plus haut ; Porsche : 2,5 / 0,5, estimés sur une capture). « Réglé » : l’utilisateur ajoute un décalage (`mirrorLeft` / `mirrorRight` / `mirrorCenter` dans les réglages du véhicule : `yawDegrees` positif = voit plus à droite, `pitchDegrees` positif = voit plus haut ; degrés de vitre, ±15°, pas 0,5°, défaut 0) à cette visée
  - le mode est `mirrorLeftCustom` / `mirrorRightCustom` / `mirrorCenterCustom` (booléens, défaut faux). Repasser en « Par défaut » conserve les valeurs, qui sont réappliquées au retour en « Réglé ». Un ancien fichier sans ces champs se charge en « Par défaut », sauf si `mirrorLeft` / `mirrorRight` sont non nuls : ils sont alors lus en « Réglé ». Le réglage se fait dans l’écran des commandes (une ligne par rétroviseur : case « Réglé », champs lacet / hauteur grisés en « Par défaut », bouton « Réinitialiser les rétroviseurs » qui remet les trois en « Par défaut » à zéro)
  - la ligne du central n’apparaît que si le véhicule a un rétroviseur central en mode reflet. L’image bouge du double de l’angle de la vitre. Le central, lui, prend sa vue depuis le milieu de la voiture : l’œil (de repos pour la visée, réel pour l’image, donc avec la parallaxe des mouvements de tête) est ramené latéralement sur l’axe du miroir, et la vitre est orientée pour que le rayon central reparte droit vers l’arrière, parallèle aux flancs de la voiture
  - le siège du pilote, décalé sur le côté, ne masque plus la vue. `visual.centerMirrorYawDegrees` / `centerMirrorPitchDegrees` (±15°, défaut 0 ; yaw positif = voit plus à droite, pitch positif = voit plus haut) corrigent ensuite fixement cette visée
  - en mode caméra, l’écran garde l’orientation du maillage et n’est pas réglable. Scénario de vérification : `VehicleSettingsScenarios` (`RacingGame.Physics.Headless`).

##### Volant et balais

- **`SteeringWheel`** (`Node3D`) : pivot du volant. Orientez-le pour que son **+Z local pointe du moyeu vers le pilote** le long de la colonne. Renseignez `steering_wheel_group_path` sur le normaliseur (par exemple `Asset/COCKPIT_HR_185/STEER_HR_190`). Le script déplace le groupe sous le pivot et recentre le pivot sur le moyeu dans le plan perpendiculaire à l’axe. Le volant est facultatif : sans pivot, il n’est pas animé.

- **`WiperPivot`** (`Marker3D`, facultatif ; un par balai : `WiperPivot`, `WiperPivot2`… selon `visual.wipers.blades[].pivotMarker`) : place l’essuie-glace. Placez-le **dans le même parent que le nœud du balai** (pour la Porsche : enfant de `Asset`). Sa position est le pivot du bras ; sa base est le repère de la vitre : **+Y normal à la vitre** (vers l’extérieur), **+Z le long du bras au repos** (vers le haut de la vitre), +X à droite. Un marqueur facultatif nommé par `visual.wipers.motor.marker` (Porsche : `WiperMotor`, sous la baie au pied du pivot) place le moteur pour le son ; sans lui, le moteur est au pivot du premier balai. Sans `visual.wipers`, ou si un balai ne trouve pas son nœud ou son marqueur, les balais restent fixes et silencieux (ligne « Fonctions désactivées »).

- **`Axis`** (`Marker3D`, facultatif, **enfant du marqueur de pivot**) : son **+Y est l’axe de rotation du bras**. À poser quand le pivot est sur une partie bombée de la vitre, où l’axe du bras s’écarte de la normale du repère de vitre (balais latéraux d’un pare-brise enveloppant) : sans lui, le balai tourne autour de +Y du marqueur de pivot, et décolle de la vitre ou la traverse en bout de course. Seul +Y compte ; le repère du marqueur de pivot reste celui de la physique (vent, gravité).
  - La pose du bras à l’angle 0 (pose du modèle) est lue sur le maillage du balai (direction du barycentre de ses sommets autour de l’axe) : la zone essuyée sous la pluie et la charnière du soulèvement la suivent, même quand +Z du marqueur n’est pas le long du bras.
  - Contrôle : `tools/godot/verify_wiper.gd` (écart du balai à la vitre sur le balayage, zone essuyée alignée sur le balai).

Le mouvement n’est plus calculé par le client : la session physique fait tourner un `WiperSystem` (`RacingGame.Physics/Presentation`) et publie les angles dans `FrameView.Wipers` ; `VehicleWiper` (client) les lit, interpolés, et tourne chaque balai autour de son pivot (angle commandé + lacet passif autour de l’axe du bras, soulèvement autour de la charnière, perpendiculaire au bras dans la vitre). Le soulèvement conditionne le contact : **un seul modèle**, `WiperDynamics` (une instance par balai, dans la session) fournit la portance, le lacet et le buffeting ET la fraction de précharge qui presse encore le balai (`ContactLoadFraction`), donc la force normale, le frottement et la charge du moteur. Le détail (moteur, tringlerie, frottement) est dans [Physics](../../src/RacingGame.Physics/README.md#essuie-glaces--moteur-tringlerie-et-frottement).

- **Soulèvement** (charnière du bras, jamais négatif) : la portance aérodynamique (`LiftGain` × pression dynamique) lutte contre la précharge du ressort (`SpringPreloadRadPerSec2`). Avec les valeurs par défaut le bras **reste plaqué sur la vitre** jusqu’à 340 km/h, freinage, vibreurs et saut compris : la portance ne fait qu’alléger le contact (donc le frottement et la charge du moteur).
- **Lacet passif** (±0,17 rad, jeu de l’engrenage) : le vent le ramène dans l’axe de l’écoulement (girouette), donc un dérapage le dévie du côté d’où vient l’air. Tant que le moteur entraîne le balai, il est réduit à `visual.wipers.drivenYawFactor` (0,2 par défaut, retour en 0,1 s à l’arrêt).
- **Buffeting** : une excitation déterministe proportionnelle à la pression dynamique fait vibrer le bras à haute vitesse.

Paramètres passifs de `WiperSettings` (valeurs par défaut dans le code) : longueur effective 0,6 m ; fréquence/amortissement du lacet 3,5 Hz / 0,3 ; du soulèvement 5 Hz / 0,2 ; précharge 220 rad/s² ; portance 0,015 rad/s² par Pa ; alignement 0,0125 rad/s² par Pa ; buffeting 2 rad/s² à 3 000 Pa. Contrôles : scénarios `Headless` « essuie-glace » (passif) et « essuie-glaces » (système, frottement, son, manifeste), `tools/godot/verify_wiper.gd`.

#### Essuie-glaces (`visual.wipers`)

Section facultative, **absente = balais fixes et silencieux**. Elle **remplace `visual.nodes.wiper`**, qui n’existe plus : l’ancienne forme est rejetée au chargement (champ inconnu). Un seul chemin pour un balai : son nœud est `blades[].node`. Valeur hors plage ou champ inconnu : `InvalidDataException` / `JsonException` nommant le champ.

| Champ | Rôle | Unité / bornes | Défaut |
|---|---|---|---|
| `motor.cyclesPerMinuteLow` / `cyclesPerMinuteHigh` | Cadences **nominales** (vitre sèche, voiture à l’arrêt, sans soulèvement) ; un cycle = un aller-retour = un tour de manivelle | cycles/min, [5, 120] / [5, 150], haut ≥ bas | requis (Porsche : 45 / 65) |
| `motor.intermittentPauseSeconds` | Pause au repos entre deux cycles intermittents | s, [0, 30] | 4 |
| `motor.noLoadRotorRpmHigh` | Vitesse du rotor à vide en `High` : fixe le rapport de réducteur | tr/min, [500, 12 000] | 3 000 |
| `motor.stallTorqueRatio` | Couple de calage / plus grand couple de la charge nominale | [1,2, 10] | 2,5 |
| `motor.stallCurrentAmps` / `noLoadCurrentAmps` | Courant au calage / à vide (le courant est proportionnel au couple résistant) | A, [1, 100] / [0, 10] | 18 / 1 |
| `motor.brakeSeconds` | Freinage en court-circuit sur le contact de parking | s, [0,01, 0,3] | 0,05 |
| `motor.spinUpSeconds` | Montée en vitesse depuis l’arrêt | s, [0,01, 0,5] | 0,08 |
| `motor.marker` | Marqueur du modèle qui place le moteur pour le son | nom de nœud | premier pivot |
| `friction.staticCoefficient` / `dynamicCoefficient` | Caoutchouc sur verre sec (statique ≥ dynamique) | [0,1, 3] | 1,0 / 0,7 |
| `friction.stickSlipSpeedMps` | Vitesse de glissement sous laquelle le balai adhère et glisse | m/s, [0,01, 1] | 0,12 |
| `drivenYawFactor` | Part du lacet passif conservée quand le moteur entraîne | [0, 1] | 0,2 |
| `blades[]` | 1 à 4 balais, chacun : | | requis |
| `blades[].node` | Nœud du bras et du balai (chemin depuis la racine du modèle, sans `..`) | chemin | requis |
| `blades[].pivotMarker` | Marqueur de pivot et de repère de vitre | nom | `WiperPivot` |
| `blades[].sweepAngleDeg` | Amplitude **signée** : positive = vers +X de la vitre (la droite du véhicule) | °, 10 à 170 en valeur absolue | requis, réglable par voiture dans son `vehicle.json` (Porsche : −160) |
| `blades[].restAngleDeg` | Angle du balai au parking par rapport à la pose du modèle ; le balai balaie de `restAngleDeg` à `restAngleDeg + sweepAngleDeg`, ce qui permet un balayage centré ou de part et d’autre de la pose (un seul balai passager + conducteur : rest 80, sweep −160 ⇒ −80° à +80°) | °, −170 à 170, `restAngle + sweep` ≤ 170 en valeur absolue | 0 (Porsche : 80) |
| `blades[].phaseDeg` | Phase sur la manivelle : 0 tandem, 180 opposition | °, [−180, 180] | 0 |
| `blades[].radiusMeters` | Rayon effectif du contact sur la vitre | m, [0,1, 1,5] | requis (Porsche : 0,57) |
| `blades[].preloadNewtons` | Précharge du ressort du balai sur la vitre | N, [1, 40] | requis (Porsche : 10) |

Les paramètres physiques (précharge, rayon, coefficients, couple, courant) ne sont déclarés qu’ici ; `audio.wipers` ne règle que le timbre. Les coefficients de frottement sont donc dans `visual.wipers.friction` et non dans `audio` (ils chargent le moteur).

##### Tringlerie

Loi de la tringlerie : θ_balai(φ) = ½·A·(1 − cos(φ + p)), φ = 0 étant le parking de la manivelle

- le balai est à θ(0) = 0 au repos pour une phase nulle. La Porsche : un balai central balayant de −80° à +80° (côtés conducteur et passager) : `restAngleDeg` 80, `sweepAngleDeg` −160, `phaseDeg` 90 : la phase de 90° place la manivelle à mi-course au parking, donc le balai est garé au **centre** (θ(0) = A/2 ⇒ 80 − 80 = 0°) et va d’abord vers −80°, puis +80°, avant de revenir au centre. Pour garer un balai à mi-course, utiliser `phaseDeg` ±90 avec `restAngleDeg = −sweepAngleDeg / 2`
- le décalage est purement visuel (la dynamique passive et le moteur ne le voient pas). La géométrie du GLB ne garde le rubber dans le pare-brise que jusqu’à ≈ 30° : au-delà, le balai sort de la vitre (choix de rendu assumé).

##### Harnais et filet de vitre

- **Harnais** (`visual.nodes.harness`, pas de marqueur) : active le harnais dynamique.
  - Le chemin, depuis la racine, du nœud qui contient le ou les maillages des sangles (le filet de vitre ne doit pas en faire partie ; Porsche : `Asset/CINTURE_ON_106/porsche_992_gt3_r_belt_on_109`).
  - Le maillage reçoit un shader qui déplace ses sommets du déplacement du buste, pondéré par la hauteur : le tiers inférieur (ceinture ventrale, boucle, ancrages) reste fixe, les sangles d’épaule suivent.
  - La couleur, la texture, la rugosité et le métal du matériau d’origine sont repris.
  - Le déplacement vient de `DriverBodyDynamics` (`RacingGame.Physics/Presentation`), le même modèle que la tête du pilote en vue intérieure : ressort amorti par axe (latéral 2 Hz, longitudinal 2,5 Hz, vertical 3,5 Hz, amortissement 0,45), 60 % du déplacement libre (`Compliance`), borné à 12 cm, tangage 1,2 rad/m et roulis 1 rad/m, buste = 60 % de la tête.
  - L’intensité réglée par l’utilisateur (0–200 %, `VehicleUserSettings.ViewMotionPercent`) multiplie la tête et le buste.
  - Contrôles : scénario Headless « mouvements de la tête du pilote » et `tools/godot/verify_wiper.gd`.
- **Filet de vitre** (`visual.nodes.windowNet`, pas de marqueur) : active le filet de vitre dynamique. Le chemin, depuis la racine, du nœud qui contient le maillage du filet (Porsche : `Asset/CINTURE_ON_106/porsche_992_gt3_r_net_107`). Le shader de `VehicleWindowNet` garde les bords du maillage fixes (pondération en cloche sur la longueur et la hauteur) et déplace le centre du déplacement de `WindowNetDynamics` (`RacingGame.Physics/Presentation`) : ressort libre par axe sur la force spécifique privée de la gravité (filet tendu : latéral 4 Hz, longitudinal 5 Hz, vertical 6 Hz, amortissement 0,25 donc frémissement bref après un virage, 50 % du déplacement libre, borné à 2 cm), plus une ondulation de 12 Hz qui parcourt le filet, excitée par la variation d’accélération (chocs, vibreurs), bornée à 6 mm. Non modulé par `ViewMotionPercent`. Contrôles : scénario Headless « filet de vitre ».

##### Peluche

- **`Keychain`** (`Marker3D`, facultatif) : peluche suspendue au rétroviseur intérieur, purement visuelle (aucun effet sur la physique, le retour de force ni l'audio). Le marqueur est le point d'attache, placé à partir des bornes du maillage du rétroviseur central (Porsche : milieu en X, dessous et face avant de `MIRROR_C_327`). Données du manifeste : `visual.keychain.model` (GLB de la peluche, relatif au package, origine à sa boucle ; Porsche : `props/capybara_plush.glb`), `visual.nodes.centerMirror` (maillage dont la boîte englobante devient un volume interdit) et `visual.nodes.windshield` (maillage dont la diagonale basse-avant / haute-arrière donne le plan du pare-brise). `VehicleKeychain` dessine un fil fin (courbé quand il est détendu) et la peluche orientée selon le fil, avec la vrille et l'écrasement de contact
  - `KeychainPendulumDynamics` la fait bouger (pendule sphérique à fil unilatéral, voir `RacingGame.Physics/README.md`). Elle reste sur la couche visuelle 1 (la couche 2 est réservée aux faces de miroir) et n'est pas modulée par `ViewMotionPercent`, comme le filet de vitre : c'est un objet physique de l'habitacle, pas le mouvement de la tête du pilote. Toute surface de la peluche qui porte des couleurs de sommet utilise ces couleurs comme albédo (copie du matériau, `VertexColorUseAsAlbedo`). Pelage : poils géométriques courts (≈ 27 000 triangles, maillage séparé coloré par sommet : racines sombres, pointes rousses, dessous plus clair, museau sombre) sur un corps brun foncé.

Le jeu fait tourner le pivot autour de son +Z selon l’angle volant (positif à gauche).

#### Feu de pluie (`visual.rainLight`)

Section facultative : `node` (chemin relatif à la racine du modèle, sans `..`) désigne le nœud dont les maillages s'allument quand le pilote bascule le feu de pluie (action « Feu de pluie · basculer », signal `rainLight`) ; `mode` vaut `steady` (défaut) ou `blink` ; `frequencyHz` (0,5 à 10, défaut 2) ne sert qu'en `blink`. La vue duplique les matériaux du nœud et en règle l'émission rouge. Section ou nœud absent : aucun feu, sans erreur. Valeurs hors plage rejetées au chargement (`visual.rainLight.…`). Contrôlé par `tools/godot/verify_dashboard_display.gd` et le scénario « signal rainLight ».

#### Configurer les feux arrière

Pour chaque nouveau véhicule ou modèle de remplacement, repérer toutes les optiques qui doivent s’allumer au freinage en jeu et relever leur nombre et leur position.

Dans le GLB, attribuer à toutes les surfaces visibles correspondantes un matériau rouge émissif nommé exactement `BrakeLamps`. Si ces surfaces partagent un matériau avec d’autres pièces, isoler les triangles concernés dans leur propre surface. Garder les optiques dédiées au recul ou aux clignotants sur leurs matériaux propres. Réimporter le GLB puis vérifier que chaque optique prévue utilise bien le matériau `BrakeLamps` importé comme `StandardMaterial3D`.

La vue détecte ce matériau sur les maillages du modèle, y compris à l’intérieur d’`Asset`. Dans une scène Godot, le matériau peut aussi être affecté directement à une surface ou à un maillage composé uniquement de feux stop. La vue utilise une copie du matériau pour chaque affectation. Les feux émettent faiblement au repos et s’intensifient pendant le freinage principal.

Pour ajouter un éclairage rouge autour des feux au freinage, placer les attaches facultatives `BrakeLightLeft` et `BrakeLightRight` directement sous la racine de `model.tscn`, au centre de chaque feu et dans le repère normalisé. Les autres attaches facultatives `HeadlightLeft`, `HeadlightRight` et `Exhaust` se placent aussi directement sous la racine.

#### Matériaux, peinture et occlusion (`visual.materials`, `visual.paint`)

`visual.materials` associe à chaque rôle visuel les noms exacts des matériaux glTF : `paint` (carrosserie), `carbon`, `metal`, `rim` (jantes), `brakeDisc` (disques, qui rougissent avec la température), `glass`, `lampLens` (verres émissifs) et `trim` (habitacle, plastiques, cuir). Un matériau non listé reste inchangé ; un nom absent du GLB est sans effet. Le rôle n'agit que sur le rendu, jamais sur la physique ou l'audio.

`visual.paint` règle le rôle `paint` : `flakeAmount` (0 à 1, défaut 0,6, paillettes), `flipColor` (couleur en incidence rasante, défaut blanc), `flipAmount` (0 à 1, effet nacré, défaut 0) et `clearcoat` (0 à 1, défaut 1). Bloc absent : valeurs par défaut.

L'occlusion ambiante de la carrosserie est cuite dans `vehicles/<id>/ao.res` par `tools/godot/bake_vehicle_ao.gd` (`godot --path src/clients/RacingGame.Client.Godot --script tools/godot/bake_vehicle_ao.gd -- --vehicle <id>`). Sans ce fichier, la voiture reste rendue sans occlusion cuite. Relancer la cuisson pour toute nouvelle voiture, et après un changement de GLB ou de `visual.materials`.

## Référence des champs

Le schéma [`vehicle.schema.json`](vehicle.schema.json) liste chaque champ avec son type, son unité, ses bornes et son défaut ; les tableaux ci-dessous donnent le rôle des champs et les règles qui les relient. Partir du manifeste de la [Porsche](2024_porsche_992_gt3_r/vehicle.json) dont la transmission et la boîte ressemblent le plus au véhicule à intégrer. Remplacer `id`, `displayName`, `visual.scene` et `visual.importedWheelRadiusMeters`, remplir `physics` avec les mesures disponibles et consigner dans `SPECIFICATIONS.md` les valeurs héritées ou estimées (masse, centre de gravité, inertie, courbe de couple, suspension). Clés en camelCase ; une clé inconnue est refusée au chargement, hors la clé `$schema`, ignorée.

#### Identité et modèle

- **`$schema`** : Chemin du schéma pour l’éditeur (`../vehicle.schema.json`) ; ignoré au chargement.
- **`schemaVersion`** : `1`.
- **`id`** : Identifiant stable et distinct. Utiliser le nom du dossier pour le retrouver facilement.
- **`displayName`** : Nom lisible du véhicule.
- **`visual.scene`** : Chemin relatif au dossier du package, avec `/` comme séparateur. Godot accepte les scènes .tscn et .scn, comme `model.tscn` ou `assets/model.tscn`.
- **`visual.importedWheelRadiusMeters`** : Rayon visuel du pneu après normalisation de l’échelle, en mètres. Le lecteur commun exige une valeur positive et finie. La vue utilise le rapport entre le rayon physique et ce rayon pour ajuster le maillage.
- **`visual.importedFrontWheelRadiusMeters`** : Facultatif : rayon visuel des pneus avant dans la GLB (m, > 0) quand il diffère de l'arrière ; absent = `importedWheelRadiusMeters`. Avec `physics.frontWheelRadiusMeters`, la roue avant est mise à l'échelle par le rapport des deux.

#### Rétroviseurs et habitacle

- **`visual.centerMirrorMode`** : Facultatif, chaîne : nature du rétroviseur central (`visual.nodes.centerMirror`). `"mirror"` (défaut) : vrai reflet plan calculé depuis l’œil, comme les rétroviseurs de portière, réglable par l’utilisateur (mode « Par défaut » / « Réglé », écran des commandes) en plus du décalage fixe `centerMirrorYawDegrees` / `centerMirrorPitchDegrees` ; `"camera"` : écran affichant une caméra arrière. Toute autre valeur est rejetée au chargement (`visual.centerMirrorMode must be "mirror" or "camera"`). Sans effet si `centerMirror` est absent. La Porsche déclare `"mirror"`.
- **`visual.nodes`** : Section facultative : quel nœud du GLB joue quel rôle. Chemins relatifs à la racine du modèle (`model.tscn`, ex. `Asset/COCKPIT_HR_185/MIRROR_C_327`), sans `..` ; tous les champs sont facultatifs et un champ absent désactive sa fonction. Le balai n’est plus ici : voir `visual.wipers`. `harness` (nœud des sangles), `windowNet` (nœud du filet), `centerMirror` (rétroviseur central, reflet ou écran de caméra arrière selon `visual.centerMirrorMode` ; aussi volume de contact de la peluche), `windshield` (vitre ; plan de contact de la peluche), `sideMirrors` (liste des rétroviseurs de portière), `cabin` (liste des nœuds des pièces de l'habitacle : planche de bord, sièges, arceau, garnitures de portière, pivot `SteeringWheel` ; eux seuls et leurs descendants reçoivent la sonde de `visual.cabinLighting` ; absent = toute pièce de la voiture dans la boîte). Un champ inconnu est rejeté. Au chargement, une ligne `Fonctions désactivées (données absentes) : …` du journal Godot liste les fonctions non fournies (données ou marqueurs manquants).
- **`visual.keychain`** : Section facultative. La peluche n'existe que si la section est présente, `enabled` (booléen, défaut `true`) n'est pas `false`, `model` (chemin du GLB de la peluche relatif au package, ex. `props/capybara_plush.glb`) est renseigné **et** le modèle déclare le marqueur `Keychain` ; section ou `model` absents = pas de peluche ; `false` = aucun nœud, aucun GLB chargé, aucune dynamique. Surcharges facultatives des défauts de `KeychainPendulumSettings` (validées au chargement, message `visual.keychain: …`) : `lengthMeters` (m, > 0, 0,09), `massKg` (kg, > 0, 0,02), `dampingNsPerM` (N·s/m, ≥ 0, 0,018), `stringRestitution` (0 à 1, 0,1), `twistPeriodSeconds` (s, > 0, 4,5), `twistDampingRatio` (≥ 0, 0,04), `contactStiffnessNPerM` (N/m, ≥ 0, 50), `contactDampingNsPerM` (N·s/m, ≥ 0, 2).
- **`visual.cabinLighting`**
  - Section facultative : assombrit la lumière ambiante et les reflets du ciel dans l'habitacle (le monde est éclairé par le ciel, ce qui rend l'intérieur plat et clair). Une `ReflectionProbe` enfant du véhicule (donc elle le suit), `BoxProjection`, ambiance en couleur fixe, capture prise à hauteur d'œil au centre de la boîte (le ciel n'y figure que par les vitres : l'habitacle reflète ses ouvertures, pas le ciel entier), `UpdateMode` Once (une seule capture, l'habitacle étant fixe dans le repère voiture : aucun coût par image ; les reflets capturés ne tournent pas avec la voiture et ne suivent pas la météo, ils sont faibles, l'ambiance, elle, est uniforme et sans défaut). Fondu de 0,1 m au bord de la boîte (`BlendDistance` ; le défaut de Godot, 1 m, dépasse la demi-boîte et laisserait les reflets du ciel de la sonde de carrosserie remplir l'habitacle). **Absente, `enabled: false` ou modèle sans marqueur `DriverEye` = pas de sonde** (habitacle éclairé comme l'extérieur). La boîte est placée par rapport à l'œil du pilote, repère véhicule (X droite, Y haut, Z arrière, m)
  - avec `visual.nodes.cabin`, seules les pièces déclarées sont touchées : la boîte englobe alors tout l'habitacle, carrosserie et vitres gardent les reflets de l'environnement ; sans cette liste, elle ne doit contenir que l'habitacle, pas la carrosserie (sinon toit et vitres s'assombrissent en vue extérieure). Champs (tous facultatifs, validés au chargement, message `visual.cabinLighting.… `) : `enabled` (booléen, `true`), `centerFromEyeMeters` ([x, y, z] m, chacun dans ±3, `[0, 0, -0.2]`), `sizeMeters` ([largeur, hauteur, longueur] m, chacun 0,3 à 4, `[1.4, 1.1, 1.8]`), `ambientColor` (`#RRGGBB`, `#303236`), `ambientEnergy` (0 à 4, 0,45), `reflectionIntensity` (0 à 2, 0,35). Porsche : centre `[0.29, -0.26, -0.07]`, taille `[1.96, 1.35, 3.0]`, `#8A8E96`, énergie 0,6, reflets 0,35 (réglés sur capture `tools/godot/capture-car-render.ps1`, vue cockpit). Contrôlé par le scénario `habitacle sombre` de `RacingGame.Physics.Headless`.

#### Pneus et physique

- **`visual.hoodCamera`** : Section facultative : vue capot (cadrage et support de la caméra). Présentation seule, jamais le solveur ; la physique est identique au bit sans `mount`. Absente = pose actuelle, aucune vibration. Champs (validés au chargement, `InvalidDataException`, message `visual.hoodCamera.<champ> must be within [a, b].`) :

  | Champ | Rôle | Bornes | Défaut |
  |---|---|---|---|
  | `pitchDownDegrees` | Inclinaison vers le bas de la vue capot (°) | [-10, 20] | 6 |
  | `fovDegrees` | FOV vertical par défaut de la vue capot (°) | [10, 100] | 72 |
  | `mount.pitchHz` | Fréquence propre du support en tangage (Hz) | [5, 100] | 18 |
  | `mount.rollHz` | Fréquence propre en roulis (Hz) | [5, 100] | 22 |
  | `mount.heaveHz` | Fréquence propre verticale (Hz) | [5, 100] | 30 |
  | `mount.damping` | Taux d'amortissement des trois axes | [0,01, 1] | 0,08 |
  | `mount.armMeters` | Longueur de bras équivalente (m) | [0,02, 0,5] | 0,12 |
  | `mount.maxAngleDegrees` | Butée de tangage et de roulis (°) | [0,1, 10] | 2 |
  | `mount.maxHeaveMeters` | Butée verticale (m) | [0,001, 0,1] | 0,02 |

  `mount` absent : cadrage du bloc appliqué, aucune vibration. Le marqueur `HoodCamera` (section 2) donne la position de l'œil. Le bloc est déclaré dans `HoodMountSettings` (`RacingGame.Physics.Presentation`) et `VehicleHoodCameraConfiguration`.
- **`visual.tireDeformation`** : Section facultative : déformation visuelle des pneus (écrasement, gonflement du flanc, décalage de l’empreinte). Absente, ou `enabled: false`, les pneus restent inchangés. `tireMeshes` est requis quand elle est active. Détail des clés dans [Déformation des pneus](#déformation-des-pneus-visualtiredeformation).
- **`physics`** : Ensemble des caractéristiques ci-dessous.

Le lecteur commun accepte un chemin tel que `models/car.glb`. Il rejette les chemins absolus, les segments vides, `.` et `..`, ainsi que les caractères `\`, `:`, `?` et `#`. Pour utiliser un GLB dans Godot, référencez-le depuis une scène de véhicule et indiquez le chemin de cette scène dans `visual.scene`. La même règle d’extension s’applique dans le catalogue et au chargement du modèle. [Lecteur commun](../../src/RacingGame.Physics/Configuration/VehiclePackageDefinition.cs) · [Chargeur Godot](../../src/clients/RacingGame.Client.Godot/Vehicle/VehiclePackageLoader.cs)

### Déformation des pneus (`visual.tireDeformation`)

Purement visuelle : le solveur publie la déformation (contrat `TireDeformation`, voir [Modèle de pneus](../../docs/tire-model.md#déformation-visuelle)) et le rendu l’applique au maillage du pneu avec `TireDeformation.gdshader`. Aucun effort physique ne change. Une clé inconnue est refusée au chargement ; le schéma et `VehicleTireDeformationConfiguration` doivent rester cohérents.

| Clé | Rôle | Unité | Défaut | Bornes |
|---|---|---|---|---|
| `enabled` | Active la déformation. | — | `true` | — |
| `tireMeshes` | Objet `{frontLeft, frontRight, rearLeft, rearRight}` : chemin du nœud du pneu relatif au groupe de roue importé (ex. `GEO_TIRE_LF_12`). Tous les `MeshInstance3D` sous ce nœud sont déformés. | chemin | requis si `enabled` | chemin relatif valide |
| `radialGain` | Multiplie l’écrasement publié. | — | 1,0 | 0–5 |
| `lateralGain` | Multiplie le déport latéral publié. | — | 1,0 | 0–5 |
| `longitudinalGain` | Multiplie le déport longitudinal publié. | — | 1,0 | 0–5 |
| `bulgeFactor` | Gonflement axial du flanc par mètre d’écrasement. | — | 0,6 | 0–3 |
| `influenceAngleDegrees` | Demi-angle autour du contact où la carcasse se déforme. | ° | 70 | 10–120 |
| `maxDeflectionFraction` | Borne de chaque déplacement, en fraction de la hauteur de flanc (R − Rb). | — | 0,45 | 0–0,9 |
| `smoothingSeconds` | Constante du lissage exponentiel d’affichage (0 = aucun). | s | 0,015 | 0–0,2 |

Limites du shader : les normales ne sont pas recalculées, et seuls l’albédo, la rugosité, le métal, la normal map et `uv1` du matériau d’origine sont reproduits. Un pneu qui dépend de l’émission, d’une texture de métal ou de couleurs de sommet n’est pas adapté.

### Caractéristiques physiques

Les dimensions utilisent le mètre, la masse le kilogramme et les couples le newton-mètre.

#### Masse et géométrie

- **`massComponents`** : **Obligatoire.** Liste des composants avec `name`, `massKg`, `positionMeters` dans l’ordre `[x, y, z]` et, si connus, `inertiaKgM2` dans l’ordre `[roulis, tangage, lacet]` au centre propre du composant. Repère : X vers l’avant depuis le milieu des essieux, Y vers la gauche, Z hauteur au-dessus du sol. Le chargeur calcule la masse, le centre de gravité et le tenseur complet. Convention des noms (sans tenir compte de la casse) : voir [Convention de masse](#convention-de-masse).
- **`wheelbaseMeters`, `frontTrackMeters`, `rearTrackMeters`** : Empattement et voies, mesurés entre les centres des roues.
- **`wheelRadiusMeters`, `tires.radiusMeters`** : Rayon physique du pneu. Renseigner la même valeur dans les deux champs.

#### Direction

- **`steeringRatio`, `steeringRateRadPerSecond`** : Rapport entre angle du volant et braquage des roues. La vitesse de braquage aux commandes vaut 2,5 rad/s par défaut ; au clavier, elle est en plus bornée pour atteindre le braquage permis à la vitesse courante en 0,3 s au plus vite, et le retour vers le centre est 1,76 fois plus rapide.
- **`steering`** : Bloc facultatif de géométrie de direction (voir la [documentation physique](../../src/RacingGame.Physics/README.md#direction-et-retour-de-force)). Le couple publié est un **couple d’alignement pur** : le poids, l’amortissement, l’inertie et le frottement se règlent dans les réglages du retour de force ([force-feedback.md](../../docs/force-feedback.md)). Le sous-bloc `system` décrit la mécanique de direction vue du volant (`inertiaKgM2` kg·m² sans la jante de la base, `frictionNm` N·m, `dampingNmsPerRad` N·m·s/rad, tous à 0 par défaut ; `rackStopRampRadians` 0,06 rad et `rackStopDampingNmsPerRad` 2 N·m·s/rad pour la butée de crémaillère) : valeurs à sourcer ou à marquer « estimation » dans `SPECIFICATIONS.md`. Le sous-bloc `cues` est refusé au chargement.
- **`maximumRoadWheelAngleRadians`** : Angle maximal de braquage central des roues avant, en radians. La butée de l’axe de volant est mappée sur cette limite pour chaque voiture. Défaut : 0,52 rad. La validation accepte les valeurs strictement positives jusqu’à 0,75 rad.

#### Aérodynamique et freinage

- **`aerodynamics`, `aerodynamicDragKgPerMeter`** : Le bloc v1 facultatif configure le corps, les éléments, la carte et l’aéro active. Sans bloc, `aerodynamicDragKgPerMeter` règle la traînée. [Référence et méthodes de calibration](../../docs/aerodynamics.md)
- **`frontBrakeTorqueNm`, `rearBrakeTorqueNm`** : Couples maximaux de freinage facultatifs **par roue**, à l’avant et à l’arrière.

#### Aides à la conduite

- **`driverAids`**
  - Voir aussi la [méthode de calibrage](../../docs/vehicle-calibration.md).
  - Bloc facultatif des aides électroniques.
  - `abs` module la pression de chaque roue : `targetSlipRatio` (glissement au freinage toléré), `releaseRatePerSecond` et `applyRatePerSecond` (fractions de pression par seconde), `minimumSpeedMps`.
  - Sans `cycle`, le modèle est un intégrateur continu.
  - `cycle` (facultatif) active le modulateur à cycles relâche / maintien / réappui, par roue, réglé par le niveau d’ABS du cockpit : `holdSeconds` (s, 0 à 0,1, défaut 0,012), `reapplyStepFraction` (fraction de pression par marche, 0,01 à 1, défaut 0,12), `reapplyStepSeconds` (s, 0,002 à 0,1, défaut 0,010, divisé par l’échelle de vitesse du niveau), `recoverySlipFraction` (fraction de la cible où la relâche s’arrête, 0,1 à 1, défaut 0,6), `minimumPressure` (plancher de pression, 0 à 0,9, défaut 0,05), `minimumPressureAtHighestLevel` (plancher au niveau maximal, 0 à 0,9, défaut = `minimumPressure`, interpolé linéairement depuis le niveau 1), `floorRelaxSeconds` (s, 0,005 à 0,5, défaut 0,025).
  - Le chargement refuse les valeurs hors bornes (message citant `abs.cycle`).
  - Le [schéma `vehicle.schema.json`](vehicle.schema.json) ne déclare pas encore `cycle` (`additionalProperties: false` sur `abs`) : à compléter.
  - `tractionControl` réduit la demande de couple moteur selon le glissement des roues motrices : `targetSlipRatio`, `cutRatePerSecond`, `recoveryRatePerSecond` et `minimumTorqueFraction`.
  - Sans bloc, le freinage et le couple ne sont pas modulés.

#### Moteur et transmission

- **`engine`** : `idleRpm`, `redlineRpm` (lus aussi par l’audio et le tableau de bord : plus de `audio.idleRpm` ni `audio.redlineRpm`) et `torqueCurve`. Les points `[tr/min, N·m]` suivent un régime strictement croissant. Les blocs `dynamics`, `limiter` et `turbo` détaillent la réponse du moteur.
- **`drivetrain`** : `"fwd"` pour la traction (avant), `"rwd"` pour la propulsion (arrière), `"awd"` pour quatre roues motrices. Défaut : `"awd"`.
- **`gearbox`** : `forwardRatios` dans l’ordre des rapports, `reverseRatio` et `finalDriveRatio`, tous positifs. Le rapport final peut inclure la réduction fixe de la boîte de transfert. `inputInertiaKgM2` règle l’inertie ramenée à l’arbre d’entrée de boîte et `efficiency` le rendement compris entre 0 exclu et 1 inclus.
- **`gearbox.shiftSchedule`** : Une entrée facultative par paire de rapports successifs. Les seuils de montée `lightUpshiftKph`, `fullUpshiftKph` et de descente `coastDownshiftKph`, `fullDownshiftKph` sont en km/h. Un intervalle entre montée et descente stabilise la loi à charge constante.

#### Suspension

- **`suspension`**
  - `travelMeters` pour le débattement, `springRateNPerMeter` pour la raideur par roue et `dampingNsPerMeter` pour l’amortissement. `hydraulicDampers` règle la compression lente et rapide, la détente et les butées. Les blocs `front` et `rear` peuvent redéfinir ces réglages et ajouter `antiRollRateNPerMeter`. Un bloc hydraulique d’essieu remplace tout le bloc commun. Un bloc `kinematics` d’essieu (`doubleWishbone` : points d’ancrage du côté gauche, `upperInner` et `lowerInner` à deux pivots, `wheelCenter` à moins de 5 cm de la demi-voie, `wheelAxis` facultatif pour le carrossage et le pincement statiques) fait suivre à la roue la cinématique calculée
  - les raideurs et amortissements de l’essieu sont alors ceux du combiné et de la barre. Il exige `unsprungWheel`. À l’avant avec `physics.steering`, la crémaillère pilote la direction : `rackTravelPerSteeringRadian` et `rackTravelLimitMeters` (> 0) sont requis, la géométrie de pivot et `ackermannFraction` restent à leur défaut
  - le couple au volant est le travail virtuel sur la course de crémaillère. La Porsche 992 GT3 R et la Mercedes-AMG GT3 portent un bloc `kinematics` sur les deux essieux (points dans leur `SPECIFICATIONS.md`). [Cinématique](../../src/RacingGame.Physics/README.md#cinématique-de-suspension)
- **`suspension.unsprungWheel`** : Bloc facultatif commun aux deux essieux, redéfinissable dans `suspension.front` et `suspension.rear`. Il renseigne la masse non suspendue **par roue** `massKg`, la raideur radiale `tireRateNPerMeter` et l’amortissement radial `tireDampingNsPerMeter`. Renseigner les deux essieux pour activer le déplacement indépendant des roues.

#### Pneus

- **`tires`** : `longitudinalGrip`, `lateralGrip` et `rollingResistance` définissent la réponse de base. `widthMeters` est la largeur totale de section générique ; lorsqu’un bloc par essieu existe, `tires.frontModel.widthMeters` ou `tires.rearModel.widthMeters` détermine la largeur géométrique de cet essieu. Si la largeur est omise, le repli prend 0,64 fois le rayon. `contactPatchHalfLengthMeters` et `contactPatchHalfWidthMeters` règlent les sondes autour du point d’appui. Chaque demi-dimension doit être inférieure au rayon de roue. Deux zéros donnent un contact ponctuel. Quatre réglages facultatifs, strictement positifs et finis, remplacent des constantes du solveur (défaut entre parenthèses) : `wheelInertiaKgM2` (1,35 kg·m², inertie de roue du solveur : différentiels, arbre de boîte, régularisation du glissement, adhérence statique), `staticStiffness` (95, raideur de l’empreinte à l’arrêt par unité de charge), `staticVelocityDamping` (0,85, amortissement de cette empreinte) et `longitudinalSlipStiffness` (5,2, raideur longitudinale des profils de surface sans valeur propre). Détail dans [PHYSICS.md](../../docs/PHYSICS.md#constantes-de-pneu-du-manifeste).
- **`tires.frontModel`, `tires.rearModel`**
  - Réglages estimés par essieu : charge nominale facultative `nominalLoadNewtons` (référence de la sensibilité à la charge
  - absente, un quart du poids du véhicule), plat de pneu facultatif `flatSpotDepthMmPerMJ` (mm/MJ, 0 à 50, défaut 0 : profondeur creusée par mégajoule de glissement sur une même portion de bande) et `flatSpotMaxDepthMm` (mm, 0 ou 0,2 à 8, défaut 0
  - obligatoire si le taux est > 0
  - le solveur creuse le plat sur la roue qui glisse, et le plat réduit la déflexion une fois par tour, voir [Plats](../../docs/tire-model.md#plats)), carrossage facultatif, tous à 0 par défaut (sans effet) : `staticCamberRadians` (rad, −0,2 à 0,2, positif = haut vers l’extérieur
  - roue sans carrossage de direction, c’est-à-dire l’arrière), `camberThrustPerRad` (rad⁻¹, 0 à 6 : poussée latérale par charge et radian d’inclinaison vers l’intérieur), `camberGripOptimumRadians` (rad, 0 à 0,15) et `camberGripLossPerRad2` (rad⁻², 0 à 400 : μ latéral `1 + s(2γoγ − γ²)`, borné à 0,5-1,5), `camberLoadShiftPerRad` (rad⁻¹, 0 à 15 : charge déplacée vers la bande intérieure pour l’échauffement et l’usure), carcasse transitoire facultative, à 0 par défaut (sans effet) : `longitudinalRelaxationLengthMeters` (m, 0 à 1 : longueur de relaxation longitudinale, réel 0,05 à 0,3) et `carcassLateralDampingRatio` (ζ, 0 ou 0,2 à 3 : carcasse latérale en ressort-amortisseur à la place du filtre du 1er ordre), largeur et masse de pneu, inertie `inertiaKgM2`, raideur de carcasse, capacité thermique, constante de réponse carcasse, pression de référence, fenêtres de température, plancher de grip à froid, perte à chaud, sensibilité à la pression et paramètres d’usure.
  - Les champs sont des valeurs de simulation, jamais des spécifications constructeur.
  - Voir le [modèle de pneus et ses sources](../../docs/tire-model.md).

Chaque modèle de pneu peut aussi définir `offTrackGrip` : `grass`, `gravel`, `sand`, `dirt`, `curb` multiplient le coefficient de la surface (sans unité, 0,5 à 1,5 ; valeur omise 1). La Mercedes peut conserver le défaut jusqu'à son calibrage.

#### Surfaces et adhérence

- **`surfaces`**
  - Les profils `tarmacDry` et `tarmacWet` règlent l’adhérence sur l’asphalte
  - les sols hors piste utilisent le catalogue global [surfaces.json](../surfaces/surfaces.json). `loadSensitivity` (de 0 inclus à 1 exclu) contrôle la variation du coefficient d’adhérence avec la charge. `lateralRelaxationLengthMeters` (m) contrôle le retard d’établissement de la force latérale à charge nominale. Ces deux paramètres valent zéro par défaut. Les efforts suivent un modèle à brosses : `longitudinalGrip` et `lateralGrip` sont les coefficients de frottement de pic. `peakSlipAngleDegrees` (°) est l’angle où toute l’empreinte glisse. `brakeSlip.peakSlipRatio` et `tractionSlip.peakSlipRatio` sont les glissements longitudinaux équivalents, et `lockedGripFraction` / `spinningGripFraction` les fractions conservées à roue bloquée ou en patinage. `lateralSlidingGripFraction` (0 à 1, 0,7 par défaut) est la fraction latérale conservée en glisse rapide. `slidingVelocityScaleMps` (m/s, 4 par défaut) règle la baisse du frottement avec la vitesse de glissement excédentaire. `pneumaticTrail` prend `nominalMeters` (m), `loadExponent` (0 par défaut), `decayExponent` (1 par défaut) et `slidingTrailFraction` (0 par défaut). [Modèle](../../src/RacingGame.Physics/README.md#forces-des-pneus)
- **`physics.tires.compound`** : Bloc facultatif, par essieu : `front` (obligatoire) et `rear` (par défaut le même). Porte le caoutchouc : `longitudinalGrip`, `lateralGrip`, `peakSlipAngleDegrees` (obligatoires, > 0), `peakSlipAngleLoadExponent`, `loadSensitivity`, `lateralRelaxationLengthMeters`, `longitudinalSlipStiffness`, `staticGripMultiplier`, `lateralSlidingGripFraction`, `slidingVelocityScaleMps`, `rollingResistance` (traînée), `brakeSlip`, `tractionSlip`, `pneumaticTrail` (mêmes unités et défauts que sous `surfaces`). Un profil de surface qui renseigne `longitudinalGripMultiplier` ou `lateralGripMultiplier` (> 0, sans `longitudinalGrip` ni `lateralGrip` absolus) hérite du composé de chaque essieu : grip = composé × multiplicateur, `rollingResistanceMultiplier` (1 par défaut) mettant la traînée à l’échelle ; tout autre champ de la surface (valeur 0 explicite comprise) prime sur le composé (gravier, eau, glisse propre). Sans `compound`, ou pour une surface sans multiplicateur, les coefficients absolus de la surface s’appliquent comme avant.
- **`physics.tires.compounds`** : Bloc facultatif : plusieurs composés par voiture. `default` (nom, défaut le premier) et `list` d'entrées `{ name, label, compound, surfaces, treadDepthMm, evacuationMm, modelOverrides, squeal }`. `compound` et `surfaces` ont la forme de `physics.tires.compound` et `physics.surfaces`, qu'ils remplacent : avec `compounds`, ces deux clés de premier niveau sont refusées. `treadDepthMm` (mm, 0 pour un slick) et `evacuationMm` (mm, de 0 à `treadDepthMm`) règlent l'aquaplanage. `modelOverrides` ne remplace que les champs cités de `frontModel` et `rearModel` (fenêtre `optimalMinC`/`optimalMaxC`, `hotGripLoss`, `wearRate`, `heatCapacityJPerC`…) pour les deux essieux ; un champ inconnu est refusé. `squeal` (facultatif) fixe les seuils de crissement de la gomme, décrits dans [Crissement des pneus](../../src/RacingGame.Audio/README.md#crissement-des-pneus). Le composé se choisit à la création (`ToVehicleSpecs(tireCompound:)`, `StageSetup.TireCompound`) ; un nom inconnu est une erreur. Sans bloc, `compound` et `surfaces` forment un composé unique `slick`. Porsche et AMG : `slick` et `wet` (estimations, voir [tire-model](../../docs/tire-model.md#composés--slick-et-pneu-pluie)).
- **`surfaces.<profil>.brakeSlip`** : Bloc facultatif. `peakSlipRatio` règle le glissement au pic et `lockedGripFraction` la part d’adhérence longitudinale à roue bloquée. Les deux valeurs sont strictement positives et au plus égales à 1. Sans bloc, la courbe longitudinale de base du solveur s’applique.
- **`surfaces.<profil>.tractionSlip`, `longitudinalSlipStiffness`** : `tractionSlip` (facultatif) donne le glissement de motricité au pic `peakSlipRatio` et la part d’adhérence en patinage `spinningGripFraction`. `longitudinalSlipStiffness` est la raideur longitudinale, en force par unité de charge et de glissement (0 à 60). Absente ou nulle, elle vaut 5,2 (pneus de route) ; un slick se situe vers 20–30.
- **`surfaces.<profil>.staticGripMultiplier`** : Coefficient de 1 à 2 qui multiplie la limite d’adhérence à très basse vitesse. Une valeur absente ou égale à 0 désactive la contribution statique sur cette surface.

#### Carrosserie et contact

- **`chassisCollisionSpheres`** : **Obligatoire** : de 1 à 12 sphères de caisse. Chaque volume définit `centerMeters` dans l’ordre `[x, y, z]` et `radiusMeters`. Les valeurs par défaut de `friction` et `restitution` sont respectivement 0,45 et 0,04. Caler les volumes sur le soubassement, les pare-chocs, les flancs et les bords du toit. Vérifier la garde au sol après affaissement statique et la hauteur d’appui sur le toit. Avec `chassisGroundProbes`, les sphères ne servent plus qu’aux obstacles.
- **`chassisGroundProbes`** : Facultatif. Points de carrosserie qui remplacent les sphères pour le contact avec le sol : `pointsMeters` (1 à 128 points `[x, y, z]`, même repère que les sphères), `friction` (0,45 par défaut) et `restitution` (0,04 par défaut). Un point touche lorsqu’il passe sous la hauteur locale du terrain. Les points se déduisent de la géométrie du GLB, voir [Sondes de carrosserie](#sondes-de-carrosserie).

#### Différentiels

- **`differentials`** : Réglages facultatifs pour `front`, `rear` et `center`. Pour un différentiel d’essieu, `preloadNm` limite le couple de verrouillage disponible même au point mort. Les pourcentages de verrouillage ajoutent un effet quand le couple transmis augmente. Le différentiel central actif applique aussi une précharge. Le couplage visqueux est activé par `viscousCouplingNmPerRadPerSec`.

#### Repère et frein à main

Les positions des masses et des sphères partagent le même repère. L’origine au sol se situe à mi-distance des deux essieux. **+X** va vers l’avant, **+Y** vers la gauche et **+Z** vers le haut. Un moteur en porte-à-faux arrière a un `x` inférieur à `-wheelbaseMeters / 2`. La somme des masses et les inerties du manifeste couvrent toute la voiture au départ, roues, pilote et essence compris. Le solveur retire automatiquement les masses non suspendues et leur contribution inertielle du châssis intégré. Si le moteur et la boîte sont séparés, le composant `chassis` représente le reste du véhicule vide. [Calcul du centre de gravité et des inerties](../../src/RacingGame.Physics/README.md#châssis-et-répartition-des-masses)

Le frein à main agit sur les roues arrière. En `"awd"`, une commande supérieure à `differentials.center.handbrakeDisengageThreshold` désaccouple l’essieu arrière et transmet tout le couple à l’avant. Le seuil va de `0` à `1` et vaut `0` par défaut. Une valeur de `1` garde les deux essieux moteurs même à la commande maximale. En `"fwd"` et `"rwd"`, l’essieu moteur reste le même au frein à main.

La garde au sol physique dépend des sphères de caisse, ou des sondes de carrosserie lorsqu’elles existent, et de la compression des ressorts.

### Moteur, embrayage et boîte

La courbe `torqueCurve` décrit le couple **net au vilebrequin** à pleine charge, avec suralimentation nominale pour un moteur turbo. Le modèle en déduit le couple de combustion en compensant les pertes internes au point de pleine charge. Pour un point de régime donné, calculer la puissance de la carte avec `P [kW] = C [N·m] × régime [tr/min] × π / 30 000`. La puissance effectivement disponible suit la charge, la pression, les restrictions et l’état du rupteur.

| Bloc facultatif | Paramètres |
|---|---|
| `engine.dynamics` | `inertiaKgM2` est l’inertie du moteur avec son volant ou sa pompe de convertisseur. `idleControlTorqueNm` limite la correction de ralenti. `stallRpm` fixe le seuil de calage sous le ralenti. `engineBrakeNmAtIdle` et `engineBrakeNmAtRedline` donnent le frein moteur de référence. `throttleExponent` donne la réponse à mi-pédale, avec `1` pour une réponse linéaire. |
| `engine.limiter` | `softRpm`, `cutRpm` et `resumeRpm` indiquent le début de réduction, la coupure de combustion et le seuil de réarmement. Garder `idleRpm < resumeRpm < softRpm < cutRpm`. `minimumCutSeconds` et `recoverySeconds` règlent la coupure minimale et la reprise du couple. |
| `engine.turbo` | Pression absolue maximale en bar (`maximumBoostAbsoluteBar`), plage de montée en pression (`boostStartRpm`, `fullBoostRpm`), constantes de montée et de chute en secondes (`turboSpoolTimeSeconds`, `boostFallTimeSeconds`) et plafond de puissance en kW (`maximumPowerKw`). Pour une voiture bridée, `restrictorDiameterMm` décrit la bride, `restrictorStartRpm` et `restrictorLossAtRedline` calibrent sa restriction à haut régime. `antiLagEnabled`, `antiLagBoostRetentionPercent` et `antiLagEngineBrakingScale` règlent la disponibilité de l’anti-lag, la fraction de surpression retenue et le facteur de frein moteur à la levée. |
| `gearbox.clutch` | `bitePedalPosition` est la valeur du début de prise avec `0` pour une pédale relâchée et `1` pour une pédale enfoncée. `engagementExponent` règle la progressivité après ce point. `staticCapacityNm` est le couple de verrouillage à froid et à pédale relâchée. `dynamicCapacityRatio` est la fraction disponible en patinage. `heatCapacityJPerC` et `coolingTimeSeconds` définissent l’échauffement par joule dissipé et le refroidissement. `fadeStartC` et `fadeFullC` bornent la baisse de capacité jusqu’à `minimumCapacityScale`. Les aides au départ utilisent les constantes `assistEngageSeconds`, `assistReleaseSeconds`, la marge `assistIdleMarginRpm` et la cible de départ `assistLaunchRpm`. |
| `gearbox.converter` | `torqueConverterStallRpm` sur le bloc parent active le convertisseur et fixe son régime de calage hydraulique de référence. `stallTorqueRatio` donne la multiplication à turbine immobile. `couplingSpeedRatio` fixe la transition vers un rapport de couple unitaire. `overrunCouplingNmPerRadPerSec` règle l’entraînement du moteur par la turbine. `lockupGear`, `lockupEnterKph`, `lockupExitKph`, `lockupThrottle` et `unlockThrottle` bornent le verrouillage par rapport, vitesse et charge. `lockupSeconds`, `unlockSeconds` et `lockupCapacityNm` donnent ses constantes et sa capacité de couple. |
| `gearbox.shiftDynamics` | `kind` choisit une boîte `synchronized` (H synchronisée), `dog` (séquentielle à crabots) ou `planetary` (automatique à trains épicycloïdaux). `torqueReductionSeconds`, `synchronizationSeconds`, `engagementSeconds` et `torqueRecoverySeconds` règlent les phases en secondes. `manualMatchToleranceRpm` donne la tolérance du contrôle d’accord de régime. `blipThrottle` règle le coup de gaz, avec `0` pour le désactiver. |

Ces blocs sont facultatifs : absents, le solveur applique ses réglages de repli, dont la famille de boîte déduite du convertisseur (planétaire) ou de `engine.turbo.shiftIgnitionCutSeconds` (à crabots si elle est positive, sinon synchronisée). Voir les contrats pour les valeurs par défaut et le chargeur pour les contrôles de cohérence. [Paramètres moteur et transmission](../../src/RacingGame.Physics/Contracts) · [Chargeur](../../src/RacingGame.Physics/Configuration/VehicleConfigLoader.cs)

### Systèmes optionnels de la voiture (`physics`)

Chaque section est facultative. Sans elle, le système est absent : le signal et la fonction sont absents et les signaux correspondants du tableau de bord sont indisponibles.

- **`pitLimiter`**
  - *Champ (unité, défaut)* : `speedLimitKph` (km/h, 60), `fadeBandMps` (m/s, 2), `releaseSeconds` (s, 0,6)
  - *Rôle* : Limiteur de vitesse de stand, actionné par l’action bindable **Limiteur de vitesse de stand · basculer**. Le plafond de papillon passe linéairement de 1 à 0 sur la bande `fadeBandMps` sous la consigne, tombe en 80 ms et revient à 1 en `releaseSeconds` à la désactivation : la vitesse se stabilise légèrement sous la consigne, sans oscillation ni pic de couple. Une spéciale peut remplacer la consigne avec `pitLimitKph` dans son `stage.json`.
- **`fuel`**
  - *Champ (unité, défaut)* : `specificConsumptionGPerKwh` (g/kWh, 275), `idleFlowGramsPerSecond` (g/s, 0,4), `overrunCut` (booléen, vrai), `lowFuelKg` (kg, 6) ou `lowFuelLiters` (L), `densityKgPerLiter` (0,745)
  - *Rôle* : Débit = consommation spécifique × puissance de combustion, avec un plancher au ralenti
    - nul moteur arrêté et en coupure d’injection en décélération (papillon fermé au-dessus de 1,25 fois le ralenti). **Charge de départ** : la masse du composant `fuel` de `massComponents` (demi-plein par défaut), ou la charge choisie au menu. **Panne sèche** : à 0 kg le moteur s’arrête (cause de coupure `FuelStarvation`) et ne redémarre ni au démarreur ni entraîné par les roues. **Masse variable** : la masse, le centre de gravité et l’inertie suivent le niveau par paliers de 0,25 kg, sans à-coup (le milieu des essieux reste fixe dans le monde)
    - le modèle visuel suit le centre de masse courant. Le reset remet la charge de départ. Le niveau est publié (`fuelKg`, `fuelFraction`, `lowFuel`) et affiché en litres sur le HUD. Sans section `fuel`, l’essence n’est pas simulée et un composant `fuel` éventuel est une masse fixe.
- **`engineThermal`**
  - *Champ (unité, défaut)* : `ambientC` (°C, 20 : `EnvironmentConfig`), `initialWaterC` (85), `initialOilC` (85), `thermostatC` (88), `thermostatRangeC` (6), `closedThermostatFlow` (0,12), `waterCapacityJPerC` (60 000), `waterHeatFraction` (0,34), `baseHeatWatts` (5 000), `waterCoolingBaseWPerC` (450), `waterCoolingAirWPerCPerMps` (42), `oilCapacityJPerC` (18 000), `oilHeatFraction` (0,05), `oilWaterCouplingWPerC` (250), `oilCoolingBaseWPerC` (35), `oilCoolingAirWPerCPerMps` (7), `waterAlarmC` (112), `oilAlarmC` (145)
  - *Rôle* : Modèle de premier ordre : l’eau chauffe selon la puissance, se refroidit selon l’écart à l’ambiante, la vitesse de l’air et le thermostat ; l’huile suit l’eau et chauffe selon la puissance. Alimente `waterTempC`, `oilTempC` et `engineAlarm`. Sans effet sur la puissance (surchauffe : suite possible).
- **`upshift`**
  - *Champ (unité, défaut)* : `enabled` (vrai), `marginRpm` (tr/min, 0), `overrides` (`{ "1": 8800 }`, tr/min par rapport)
  - *Rôle* : Point de passage publié par `upshiftRpm`. Calculé par rapport : régime où la poussée à la roue du rapport N devient inférieure à celle du rapport N+1 au même régime de roue, limité au début de limitation (`softRpm`) ; le dernier rapport reçoit cette limite. `AutomaticShiftPolicy` n’est pas modifiée.

### LED du tableau de bord (`dashboardLights`)

Section optionnelle **à la racine** de `vehicle.json` (à côté de `audio`). Elle décrit des éléments typés qui lisent des signaux nommés et allument les matériaux émissifs de nœuds du modèle. Sans elle, le modèle n’est pas touché, sans erreur ni avertissement. Un signal inconnu, un type d’élément inconnu, un champ inconnu, un nombre de seuils différent du nombre de nœuds ou une couleur illisible refusent le chargement avec un message qui nomme l’élément (`dashboardLights.elements[2] ('indicator') : unknown signal 'x'…`). Un nœud absent du modèle ne produit qu’un avertissement Godot.

**Réglages globaux**

| Champ | Défaut | Rôle |
|---|---|---|
| `masterSignal` | `engineRunning` | Tout est éteint tant que ce signal est faux ou indisponible. Son front montant lance le test des voyants. |
| `onIntensity` | 1,5 | Multiplicateur d’émission d’une LED allumée (≈ 1 à 1,5 reste lisible de jour sans saturer en blanc). |
| `offIntensity` | 0 | Niveau d’une LED éteinte (0 : la teinte sombre de la lentille reste). |
| `elements` | `[]` | Liste d’éléments. Plusieurs éléments peuvent piloter le même nœud : la plus haute `priority` allumée l’emporte. |

**Éléments** (`nodes` : chemins relatifs à la racine de `model.tscn`, par exemple `Asset/COCKPIT/LED_1` ; les maillages du nœud ou de ses descendants sont utilisés, avec un matériau dupliqué par LED)

| `type` | Champs (défaut) |
|---|---|
| `segmentBar` | `nodes` (ordre de remplissage), `signal`, `thresholds` (un par nœud, unité du signal), `relativeTo` (signal de référence : seuil = référence + valeur), `gearThresholds` (`{ "1": [...] }` remplace `thresholds` pour un rapport), `hysteresis` (75), `colors` (`#RRGGBB`, un par nœud, dernier répété ; défaut vert → ambre → rouge), `fillOrder` (`inOrder` ou `reverse`), `blinkSignal` (booléen), `blinkOffset` (clignote dès référence + décalage), `frequencyHz` (8) |
| `centerBar` | `signal`, `gainNodes` et `lossNodes` (du centre vers l’extérieur), `scale` (1, valeur du dernier segment), `deadband` (0,02), `gainColor` (vert), `lossColor` (rouge). Valeur positive = perte. |
| `indicator` | `nodes`, `signal`, `compare` (`true`, `above`, `below`, `equal`), `threshold` (0), `mode` (`steady` ou `blink`), `frequencyHz` (8), `minHoldSeconds` (0), `priority` (0), `color` (blanc), `fastSignal` + `fastFrequencyHz` (6) : clignote plus vite tant qu’un booléen est vrai |
| `startupTest` | `durationSeconds` (0,8) : tout s’allume pendant la première moitié, puis les LED s’éteignent l’une après l’autre dans l’ordre des nœuds |

Les clignotements suivent le temps réel (`Time.GetTicksUsec`), pas le nombre d’images ni le pas de simulation. Les interventions ABS, TC et limiteur sont mémorisées 0,12 s par le solveur pour qu’une image entre deux pas ne les manque pas ; `minHoldSeconds` prolonge ensuite le voyant.

**Registre des signaux** (booléens : 0 ou 1 ; un signal non fourni est indisponible, donc LED éteinte)

| Signal | Source | Disponible si |
|---|---|---|
| `engineRunning`, `rpm`, `gear`, `speedKph`, `tireTempMaxC`, `tirePressureMaxBar`, `brakeTempMaxC` | solveur | toujours |
| `revLimiter` | limiteur de régime | toujours |
| `absActive` / `tcActive` | `driverAids.abs` / `driverAids.tractionControl` | l’aide est configurée |
| `pitLimiter`, `pitSpeeding` (vitesse au-dessus de la consigne) | `pitLimiter` | section présente |
| `upshiftRpm` | `upshift` | courbe de couple et rapports présents (rapport avant engagé, sinon dernier rapport) |
| `fuelFraction`, `fuelKg`, `lowFuel` | `fuel` | section présente |
| `waterTempC`, `oilTempC`, `engineAlarm` | `engineThermal` | section présente |
| `engineDamage01` | `physics.damage` | mode de dégâts autre que `Off` (0 intact, 1 moteur cassé) |
| `lapDeltaSeconds` | spéciale | une meilleure course existe dans la session |
| `stageState` | spéciale | toujours (0 attente, 1 chrono en cours, 2 terminée) |

**Ajouter les LED d’une nouvelle voiture** : repérer les nœuds LED dans le GLB, relever leur rôle probable (géométrie, texture), puis ajouter la section, sans code.

```json
"dashboardLights": {
  "elements": [
    { "type": "startupTest" },
    { "type": "segmentBar", "signal": "rpm", "nodes": ["Asset/Dash/RPM_0", "Asset/Dash/RPM_1", "Asset/Dash/RPM_2"],
      "thresholds": [6000, 6800, 7500], "blinkOffset": 8000 },
    { "type": "indicator", "signal": "absActive", "nodes": ["Asset/Dash/ABS"], "minHoldSeconds": 0.2, "color": "#FFB000" }
  ]
}
```

La configuration fictive du scénario `tableau de bord : logique des LED…` (barre linéaire de 10 LED, pas de barre de delta) prouve qu’aucun code propre à un modèle n’est nécessaire.

### Réglages du cockpit (`physics.cockpit`)

Section optionnelle de `physics`. Chaque sous-section rend réglable un système existant ; une sous-section absente le laisse fixe (les signaux `absLevel`, `tcLevel`, `brakeBiasFrontPercent` et `engineMap` sont alors indisponibles et le choix du pilote est ignoré). Au niveau, à la répartition et à la cartographie par défaut, la voiture se comporte exactement comme sans section.

| Champ | Rôle, unité, défaut |
|---|---|
| `abs`, `tractionControl` : `levels` | Nombre de niveaux, 1 à 32 ; 12. Le niveau 0 coupe l’aide. Requiert `driverAids.abs` ou `driverAids.tractionControl`. |
| `…` : `defaultLevel` | Niveau initial, 0 à `levels` ; 6. À ce niveau, les échelles valent 1. |
| `…` : `slipScaleAtLowest`, `slipScaleAtHighest` | Multiplicateur du glissement cible au niveau 1 et au niveau maximal ; 1,8 et 0,6. Interpolation linéaire de part et d’autre du niveau par défaut. |
| `…` : `rateScaleAtLowest`, `rateScaleAtHighest` | Multiplicateur de la vitesse de relâchement (ABS) ou de coupure (TC) au niveau 1 et au niveau maximal ; 0,5 et 1,5. |
| `throttleShape` : `levels`, `defaultLevel` | Niveaux de cartographie de pédale, 1 à 32 ; 10. Le niveau 0 est la pédale linéaire (comportement d’une voiture sans la section) ; plus haut, la course de pédale est mélangée à une courbe en S (`3t² − 2t³`), proportionnellement au niveau. Niveau initial `defaultLevel` ; 0. |
| `brakeBias` : `minimumOffsetPercent`, `maximumOffsetPercent`, `stepPercent` | Décalage de la part avant du couple de freinage, en points, autour de `frontBrakeTorqueNm / (front + rear)` ; −6, +6 et pas de 0,5. Le couple total est conservé. |
| `engineMaps[]` : `name`, `torqueScale`, `throttleExponentScale`, `fuelFlowScale` | Nom (12 caractères), multiplicateurs du couple net (0,2 à 1,5), de l’exposant d’ouverture du papillon (au-dessus de 1, pédale adoucie) et du débit de carburant ; 1 chacun. 1 à 8 cartographies. Une seule cartographie est fixe : les actions de changement la signalent comme non réglable, et le signal `engineMap` publie son numéro (1). |
| `defaultEngineMap` | Index (à partir de 0) de la cartographie de départ ; 0. |

```json
"cockpit": {
  "abs": { "levels": 12, "defaultLevel": 8 },
  "tractionControl": { "levels": 12, "defaultLevel": 6 },
  "brakeBias": { "minimumOffsetPercent": -6, "maximumOffsetPercent": 6, "stepPercent": 0.5 },
  "throttleShape": { "levels": 10, "defaultLevel": 0 },
  "engineMaps": [ { "name": "RACE" }, { "name": "WET", "torqueScale": 0.8, "throttleExponentScale": 1.4, "fuelFlowScale": 0.85 } ]
}
```

### Écran du tableau de bord (`dashboardDisplay`)

Section optionnelle **à la racine** de `vehicle.json`. Le jeu dessine l’écran dans un `SubViewport` et l’applique, avec un matériau sans éclairage, aux maillages situés sous `node`. Sans elle, la texture du modèle est conservée. Rien n’y est propre à un modèle.

- **`node`** : Chemin du nœud d’écran dans le modèle (obligatoire). Un nœud introuvable produit un avertissement et laisse le modèle intact.
- **`layout`**
  - Gabarit qui dessine l’écran
  - `generic` par défaut. `generic` convient à toute voiture (pages `race`, `tyres`, `engine`, `timing`, `setup`, construites des seuls signaux). `gt3` reproduit l’écran de la 911 GT3 R (992) (pages `race1`, `race2`, `qual`, surcouches de limiteur, de valeur modifiée et de carburant bas). `amg` imite l’écran Bosch de la Mercedes-AMG GT3 Evo (`AmgDashboardScreen`) : bandeau ABS, TC, MAP et BB (ABS et TC passent à l’orange pendant leur action), rapport très grand avec la vitesse, temps du tour et écart, eau/huile et carburant
  - page `drive` (conduite), `tyres` (température et pression des quatre pneus), `timing` (tour, meilleur temps, écart)
  - surcouches du limiteur de stand (vert, rouge au dépassement), alarme moteur, réserve de carburant et valeur modifiée. Comme la voiture n’a pas de LED de voyants, ABS, TC, réserve et alarme se montrent sur l’écran
  - la barre de régime est la rangée de 10 LED de `dashboardLights`. Imitation : le contenu exact des pages de l’unité réelle n’est pas publié. Scénario Headless « tableau de bord : écran amg, chrono et LED de la Mercedes-AMG GT3 ». Un autre gabarit s’ajoute en dérivant `DashboardScreen` côté client et en déclarant son nom et ses pages dans `DashboardLayout`.
- **`widthPixels`, `heightPixels`** : Taille de l’image, 128 à 4096 ; 1024 × 512. Reprendre le rapport de l’écran.
- **`uvOrigin`, `uvSize`** : Coin haut gauche et étendue, en UV du maillage, de la zone qui reçoit l’image ; `[0, 0]` et `[1, 1]`. Une taille négative retourne l’axe.
- **`pages`** : Pages offertes, dans l’ordre, parmi celles du gabarit ; toutes par défaut. Gabarit `generic` : `race` (rapport, vitesse, régime, ABS, TC, BB, MAP, carburant, températures, chrono), `tyres` (température, pression, usure et frein de chaque roue ; marqueur rouge sur la barre d’usure au-delà de 0,3 mm de plat), `engine` (eau, huile, carburant, débit, autonomie), `timing` (chrono, meilleur, écart, progression) et `setup` (réglages du cockpit et limiteur). Gabarit `gt3` : `race1`, `race2`, `qual`. Gabarit `amg` : `drive`, `tyres`, `timing`.
- **`firstPage`** : Page affichée au départ ; la première de `pages` par défaut.

Les seuils d’alarme (eau, huile), le régime maximal, la réserve et la consigne du limiteur viennent des sections `physics` de la voiture. Réglages de la Porsche (gabarit `gt3`, nœud `DISPLAY_243`, UV) : [SPECIFICATIONS.md](2024_porsche_992_gt3_r/SPECIFICATIONS.md).

**Afficheur de chrono (`lapTimerDisplay`)** (facultatif) : second écran, même schéma que `dashboardDisplay` (nœud, `widthPixels`, `heightPixels`, `uvOrigin`, `uvSize`, `layout`) avec le gabarit `lapTimer` (page `timer` : chrono en direct de la spéciale, écart au meilleur temps ; texte blanc, chiffres sept segments italiques façon LCD Racelogic, segments éteints en filigrane, dessinés en polygones sans fichier de police). Option `uvTransposed` (défaut `false`) : l’axe horizontal de l’image suit le V du maillage et l’axe vertical son U, pour un quad dont les UV sont tournés d’un quart de tour ; `uvOrigin` et `uvSize` sont alors donnés en (V, U).

### Audio véhicule (optionnel)

Le son d'une voiture vient de deux sources : sa **banque FMOD Studio** (moteur, passages, retours de flamme, crissements, vent) et les **vibrations des roues** des vibreurs (`cabinVibration`). Une voiture sans `bank` n'a pas de son moteur (une ligne dans le journal, aucune erreur), sans `cabinVibration` pas de vibration, et sans bloc `audio` elle est muette. Les champs présents remplacent uniquement leur valeur générique ; un champ absent ou `null` conserve la valeur par défaut, un champ inconnu est refusé au chargement. Le lecteur rejette les chemins absolus, les antislashs et les segments `.`/`..` pour `bank`, et les identifiants événement qui ne sont pas des chemins `event:/`.

#### Banque FMOD Studio (`bank`, `studioEvents`)

| Champ | Rôle | Unité / bornes | Défaut |
|---|---|---|---|
| `bank` | Banque Studio 2.04 du véhicule, relative au dossier du package (sans `..`). Absent : pas de son moteur. Chargement non bloquant ; échec ou DLL absente : message au journal, vibrations seules. | chemin | absent |
| `studioMasterBanks` | `Master.strings.bank` puis `Master.bank` (2.04), chargées avant `bank`. Sans Master bank, les événements restent muets. | liste de chemins | absent |
| `studioEvents` | Événement Studio par rôle : `engineExt`, `engineInt`, `limiter`, `gearExt`, `gearInt`, `backfireExt`, `backfireInt`, `transmission`, `skidExt`, `skidInt`, `wind`. Valeur `{guid}` (sans strings bank) ou `event:/chemin`. Un rôle absent reste muet. | objet | absent |
| `studioParameters` | Noms et bornes des paramètres Studio : `rpm` ("rpms"), `throttle` ("throttle"), `state` ("state"), `windSpeed` ("speed"), `drivetrainSpeed` ("drivetrain_speed"), `airPressure` ("air_pressure"), `decay` ("decay") ; `engineExtMaxRpm` (tr/min, 20000), `engineIntMaxRpm` (tr/min, 15000), `transmissionMaxKmh` (km/h, 350), `windMaxKmh` (km/h, 500). Chaque champ absent garde la valeur entre parenthèses (banque Porsche). | objet ; noms non vides, bornes > 0 | absent |
| `studioCabinVibrationGain` | Gain linéaire de la vibration des roues en vue intérieure quand la banque est active. | [1, 8] | 1 |

Les `.bank` se placent dans `<id>/audio/` ; le filtre d'export doit inclure `*.bank` (`vehicles/*/audio/*`). Sans `bank`, ou si la banque ne se charge pas, la voiture n'a pas de son moteur (vibrations seules). Banque de la Porsche : [SPECIFICATIONS.md](2024_porsche_992_gt3_r/SPECIFICATIONS.md#audio). Détails des rôles, paramètres et événements non branchés : [architecture audio](../../src/RacingGame.Audio/README.md#fmod-studio-et-manifeste-véhicule).

#### Son des essuie-glaces (`audio.wipers`)

Bloc optionnel **`audio.wipers`**. **Absent : balais silencieux** (la file d’excitation n’est pas alimentée) ; `"enabled": false` le coupe aussi. Champ inconnu ou valeur hors plage : `WiperAudioSpec.Parse` lève `InvalidDataException` (« audio.wipers... ») au chargement. Seul le timbre est déclaré ; les valeurs physiques sont dans `visual.wipers`. Chaîne du signal et paramètres : [Audio](../../src/RacingGame.Audio/README.md#essuie-glaces--moteur-et-frottement).

#### Vibrations de roues en vue intérieure (`cabinVibration`)

Bloc optionnel `audio.cabinVibration` de `vehicle.json`. **Absent : fonction désactivée**, aucun changement pour la voiture ; `"enabled": false` la coupe aussi. Valeur hors plage : `CabinVibrationSpec.Parse` lève `InvalidDataException` (« audio.cabinVibration ... ») au chargement du package. Le son est calculé depuis les forces de suspension des quatre roues (voir [Audio](../../src/RacingGame.Audio/README.md#vibrations-des-roues-dans-lhabitacle-vue-intérieure)), audible en vue Intérieure, et dans les vues Chase et Hood si `exteriorGain` > 0.

| Champ | Rôle | Unité / bornes | Défaut |
|---|---|---|---|
| `enabled` | Active la fonction | booléen | `true` |
| `gainPerNewton` | Amplitude par newton de force rapide | [0, 0,001] | 1,2e-4 |
| `highPassHz` | Coupure du passe-haut d'ordre 2 côté physique | Hz, [2, 100] | 18 |
| `resonances` | 1 à 3 résonances de caisse `{hz, q, level}` | Hz [10, 400] · Q [0,5, 30] · niveau [0, 4] | 45/2,5/1 ; 110/3/0,8 ; 260/4/0,45 |
| `lowPassHz` | Passe-bas final d'ordre 2 (son plus sourd), 0 = aucun | Hz, 0 ou [40, 1000] | 0 |
| `exteriorGain` | Niveau dans les vues Chase et Hood (0 = muet), avant atténuation de distance ; les roues sont alors spatialisées (panoramique et distance) | [0, 4] | 0 |
| `limiterCeiling` | Plafond du limiteur doux `c·tanh(x/c)` de la couche (le mélange final est écrêté à 1) | [0,1, 1,5] | 0,6 |
| `stereoWidth` | Séparation gauche/droite en vue intérieure | [0, 1] | 0,6 |
| `latencyMs` | Tampon de latence du rééchantillonneur (s'ajoute à la durée du bloc audio) | ms, [1, 50] | 6 |
| `fadeSeconds` | Fondu du gain de vue | s, [0,01, 2] | 0,15 |

Au-dessus de la moitié de la fréquence de simulation (200 Hz à 400 Hz), la source ne contient rien : un bourdonnement de 200 à 400 Hz demande 800 Hz ou plus. `limiterCeiling` doit rester sous 1 : la sortie est bornée à ±1 et écrête au-delà. Un `highPassHz` élevé retire le mouvement de caisse (sous 40 Hz) et ne garde que les chocs. Mesures et justification des valeurs de la Porsche : [SPECIFICATIONS.md](2024_porsche_992_gt3_r/SPECIFICATIONS.md#audio).

Exemple de forme (valeurs de la Porsche) :

```json
"audio": {
  "bank": "audio/lm_911_992_gt3r.bank",
  "studioMasterBanks": ["audio/Master.strings.bank", "audio/Master.bank"],
  "studioCabinVibrationGain": 6.0,
  "studioEvents": { "engineExt": "{44740bb3-e599-40be-999b-1094cb6e7c23}", "engineInt": "{1ed9e177-3132-431a-a018-a49d0dcc0e3e}" },
  "cabinVibration": {
    "gainPerNewton": 4.5e-4,
    "highPassHz": 70.0,
    "resonances": [{ "hz": 85.0, "q": 2.0, "level": 1.0 }, { "hz": 150.0, "q": 2.5, "level": 1.0 }, { "hz": 230.0, "q": 3.0, "level": 0.9 }],
    "lowPassHz": 380.0, "stereoWidth": 0.6, "latencyMs": 6.0, "fadeSeconds": 0.15, "exteriorGain": 3.0, "limiterCeiling": 0.9
  },
  "minTireLoadNewtons": 150,
  "smoothingSeconds": 0.06,
  "minDistanceMeters": 2,
  "maxDistanceMeters": 90
}
```

Réglages communs (tous optionnels ; défauts 150 · 0,06 · 2 · 80) : `minTireLoadNewtons` [0–2000 N] (charge de roue sous laquelle le crissement se tait ; les seuils du crissement sont dans le bloc `squeal` du composé), `smoothingSeconds` [5 ms–1 s] (lissage de la charge moteur), `minDistanceMeters` et `maxDistanceMeters` (atténuation de distance des vibrations en vue extérieure, max > min > 0). Ils sont validés au chargement. Les identifiants `engineEvent`, `turboEvent`, `tireEvent`, `shiftEvent` et `backfireEvent` (chemins `event:/…`) sont validés mais aucun code ne les lit : les événements joués sont ceux de `studioEvents`.

## Réglage physique

Convention de masse, sondes de carrosserie, loi de montée, mesures de validation et ralenti. La méthode de calibrage complète est dans [vehicle-calibration.md](../../docs/vehicle-calibration.md).

### Sondes de carrosserie

Les points de `chassisGroundProbes` reprennent la garde de la carrosserie du GLB (hors nœuds de roue et leurs abords) : une grille sous la caisse donne le fond plat, le splitter et le diffuseur, le contour ajoute les extrémités des pare-chocs et les bas de caisse, une grille sur le toit donne les appuis en cas de tonneau. Garder 128 points au plus (en pratique moins de 100). Vérifier en jeu qu’aucun point ne touche à l’arrêt après affaissement statique.

### Convention de masse

`massComponents` décrit **véhicule vide + pilote + essence + lest** :

- **Composants mécaniques** (tout nom autre que ceux ci-dessous : `chassis`, `engine`, `gearbox`, `gearbox_and_transfer`…) : le véhicule vide, avec ses fluides (huile, eau) mais **sans essence ni pilote**, masses non suspendues comprises.
- **`driver`** (réservé, obligatoire, exactement un) : le pilote équipé. `massKg` vaut 80 kg pour toutes les voitures livrées, `inertiaKgM2` vaut [6, 6, 3] kg·m² et `positionMeters` est le centre de gravité du pilote assis. Quand le modèle a un repère `DriverEye`, cette position vaut l’œil (converti en ISO depuis le milieu des essieux du modèle normalisé) + (−0,15 ; 0 ; −0,50) m ; sinon elle est estimée. Le poids du pilote se choisit au menu, de 40 à 150 kg (80 kg par défaut) : l’inertie propre est alors mise à l’échelle (`inertie × masse / masse du manifeste`), la position ne change pas. Ce poids reste constant en roulant.
- **`fuel`** (réservé, au plus un) : l’essence à la charge par défaut, qui est le **demi-plein** (`fuel.capacityKg / 2`) pour toutes les voitures livrées. `positionMeters` est le centre du réservoir ; `inertiaKgM2` est l’inertie propre à cette charge, mise à l’échelle linéairement (`inertie × charge / charge par défaut`) pour une autre charge. Quand `physics.fuel` est présent, il faut **exactement un** composant `fuel`, `fuel.capacityKg > 0` (capacité du réservoir en kg, sans valeur par défaut) et une masse de `fuel` ne dépassant pas `fuel.capacityKg`. Au menu, un curseur règle la charge de 1 L à la capacité et un champ règle le poids du pilote ; ces deux choix fixent la masse, le centre de gravité et l’inertie au départ, et sont remis par le reset de la spéciale. Le poids du pilote ne varie pas en roulant.
- **`ballast`** (facultatif, autant que nécessaire) : lest fixe. Aucune voiture livrée n’en a.

Un manifeste sans `driver`, avec deux `driver`, avec un `driver` hors de [40, 150] kg ou avec deux `fuel` est refusé.

### Loi de montée de rapports

Pour établir une loi de montée, comparer le couple aux roues dans les deux rapports à la même vitesse. Calculer le régime synchronisé avec le rayon physique et le rapport total. Garder de la marge avant la coupure pour la durée du passage. Valider en simulation sur le sol visé, car le régime moteur et la vitesse de la voiture divergent pendant le patinage. Les régimes calculés à partir de la vitesse et du rapport ne sont valables qu’avec la chaîne cinématique verrouillée et des pneus sans glissement longitudinal.

### Mesures de validation

Les mesures proviennent des scénarios à entrées fixes du programme headless. Le rupteur est mesuré à plein accélérateur au point mort. Le passage est mesuré de la demande à l’engagement en automatique. Le pic aux roues correspond à la somme des couples pendant ce passage et sa reprise. Le scénario de montée maintient 75 % d’accélérateur sur une pente de 7,5 % pendant quatre secondes. La mesure d’échauffement utilise cinq prises partielles successives avec les roues retenues au frein. [Scénarios et protocole](../../src/RacingGame.Physics.Headless/README.md#pneus-freinage-et-suspension)

### Fluctuations estimées du ralenti

Le bloc optionnel `engine.idleCombustionFluctuation` règle la combustion physique près du ralenti. Exemple: `"idleCombustionFluctuation": { "eventsPerRevolution": 2.0, "periodicAmplitudeFraction": 0.03, "cycleVariabilityFraction": 0.01 }`. `eventsPerRevolution` est en événements par tour de vilebrequin [événements/tr] (borne 0,25–8); les deux fractions sont sans unité, bornées respectivement à 0–0,15 et 0–0,05. Avec un bloc mais champ omis: 1 événement/tr, amplitude 0,025, variabilité 0,005. Sans bloc, le ralenti n’est pas modulé.

Les valeurs sont des estimations (la Porsche : [SPECIFICATIONS.md](2024_porsche_992_gt3_r/SPECIFICATIONS.md#ralenti)). Pour les affiner, enregistrer le régime instantané et le couple au ralenti moteur chaud, transmission découplée, puis extraire la fréquence dominante et les écarts cycle par cycle. Régler la cadence et l’amplitude sur ces mesures, conserver une moyenne proche de `engine.idleRpm`, et comparer une trace à 400 et 800 Hz.
