# Créer un véhicule à partir d’un modèle GLB

## Ajouter une voiture

Liste de contrôle. Le détail de chaque étape suit dans ce document ; le schéma [`vehicle.schema.json`](vehicle.schema.json) décrit tous les champs du manifeste (unités, bornes, défauts). Aucun code C# propre à la voiture n'est à écrire, et le dossier `vehicles/` ne contient aucun modèle à copier : tout sous-dossier avec un `vehicle.json` est découvert comme véhicule.

1. **Dossier et identifiant** : créer `vehicles/<id>/` (`id` court, stable, identique au champ `id` du manifeste, par exemple `2024_mercedes_amg_gt3`).
2. **Export GLB** : un seul véhicule, `-Z` vers l'avant, `+Y` vers le haut, dans `<id>/` (« Préparation Blender et GLB »). Quatre groupes `WheelFrontLeft`, `WheelFrontRight`, `WheelRearLeft`, `WheelRearRight` sous la racine importée. Laisser Godot générer le `.import` et le versionner.
3. **`model.tscn`** : racine `Node3D` avec `VehicleModelNormalizer.gd`, enfant `Asset` (le GLB), quatre pivots de roue homonymes, puis les marqueurs facultatifs (« Préparer la vue intérieure et le volant », « Configurer les feux arrière ») : `DriverEye`, `HoodCamera`, `SteeringWheel`, `WiperPivot` (et `WiperPivot2`…, `WiperMotor`), `Keychain`, `BrakeLightLeft` / `BrakeLightRight`, `HeadlightLeft` / `HeadlightRight`, `Exhaust`.
4. **`vehicle.json` minimal** : `"$schema": "../vehicle.schema.json"` (complétion et validation dans l'éditeur), `schemaVersion` (1), `id`, `displayName`, `visual` (`scene`, `importedWheelRadiusMeters`) et `physics` avec au minimum `massComponents` (dont un `driver`), `chassisCollisionSpheres`, `wheelbaseMeters`, `frontTrackMeters`, `rearTrackMeters`, `wheelRadiusMeters`, `steeringRatio`, `engine` (`idleRpm`, `redlineRpm`, `torqueCurve`), `gearbox` (`forwardRatios`, `reverseRatio`, `finalDriveRatio`), `tires` (`radiusMeters`, `longitudinalGrip`, `lateralGrip`). Copier la Porsche et ajuster est le plus sûr (« Référence des champs »).
5. **Sections facultatives**, chacune active une fonction et, absente, la désactive sans erreur : `visual.nodes`, `visual.rainLight`, `visual.wipers`, `visual.centerMirrorMode`, `visual.keychain`, `physics.fuel`, `physics.engineThermal`, `physics.pitLimiter`, `physics.upshift`, `physics.driverAids`, `physics.cockpit`, `physics.engine.turbo`, `physics.aerodynamics`, `physics.gearbox.clutch/converter/shiftSchedule`, `physics.steering`, `physics.suspension.front/rear`, `physics.tires.frontModel/rearModel`, `physics.surfaces`, `audio` (absent : silence), `dashboardLights`, `dashboardDisplay` et `lapTimerDisplay`. Leur rôle est décrit dans « Référence des champs » et « Audio véhicule ».

6. **Banque Studio** (si la voiture a du son) : placer les `.bank` dans `<id>/audio/`, renseigner `audio` (section « Audio véhicule ») et, si les paramètres du projet Studio diffèrent de ceux de la Porsche, `audio.studioParameters`.
7. **Contrôle** : `dotnet run --project src/RacingGame.DevTools -c Release -- --check-vehicle <id>` charge et valide le paquet, puis liste les marqueurs et fonctions présents ou absents. Avec le paquet Python `jsonschema` : `python -I tools/content/validate_vehicle_schema.py` vérifie les clés et les bornes d'après le schéma. Validation complète : `./tools/verify.ps1` (voir « Valider le nouveau package »).
8. **`SPECIFICATIONS.md`** : mesures, sources et hypothèses du véhicule (modèle : « Fiche de spécifications à copier »).

### Valider le nouveau package

1. Terminer l’import dans le projet qui sera lancé, puis appuyer sur **F5** et vérifier que le nouveau nom apparaît dans le menu et que la spéciale démarre avec ce véhicule. Les manifestes invalides ou les scènes introuvables sont signalés dans la sortie Godot. Pour ouvrir directement la spéciale avec le nouveau véhicule, créer la scène preview.tscn ci-dessous et la lancer avec **F6**. Vérifier qu’aucun avertissement `VehicleModelNormalizer` n’indique une différence de proportions supérieure à 5 %.
2. **Valider le braquage avec le véhicule en jeu.** À l’arrêt, braquer à gauche puis à droite. Les pneus et jantes des deux roues avant doivent suivre le braquage autour de leurs moyeux et revenir au centre à la relâche ; les roues arrière restent droites. En roulant, vérifier que les quatre roues tournent autour de X, que les pneus restent dans les passages de roue et qu’aucune copie fixe ne reste visible derrière eux. Sans interface, simuler les entrées de braquage et vérifier les angles des nœuds `Steering` et la présence des maillages visibles sous chaque `Spin` : un lancement sans erreur ne vérifie pas l’animation.
3. Contrôler l’assiette, la taille et les textures. En roulant, appuyer sur **↓** et vérifier une par une que les optiques prévues s’intensifient, puis reviennent à leur faible intensité à la relâche, sans changer les autres surfaces. En mode headless, vérifier que les surfaces de chaque optique prévue sont couvertes par `BrakeLamps`, même partagées, et le passage de `EmissionEnergyMultiplier` de `0.12` à `2.8`, puis à `0.12`. Essayer la marche arrière, le débattement sur le gravier et dans l’herbe et les autres effets présents. Retirer la scène temporaire après les essais.
4. Depuis la racine du dépôt, lancer `./tools/test.ps1 -Palier unit,architecture,reference` pour valider les profils de référence et les scénarios reproductibles. Noter dans `SPECIFICATIONS.md` comment les roues ont été séparées et quels contrôles ont été effectués sur le **nouveau** package.
5. Pour distribuer le jeu, lancer `./tools/godot/export-godot.ps1` : il exporte le préréglage **Windows Desktop** (modèles d’export **Godot .NET** de la version du projet) puis copie les `*.json`, les `*.bin` et `vehicles/*/audio/*` de `content/` dans `<sortie>/content/` (par défaut `artifacts/export/godot`). Vérifier que le nouveau véhicule apparaît et se lance depuis le menu exporté.

```text
[gd_scene load_steps=2 format=3]

[ext_resource type="PackedScene" path="res://Main.tscn" id="1_main"]

[node name="VehiclePreview" instance=ExtResource("1_main")]
VehiclePackagePath = "res://vehicles/mon_vehicule/vehicle.json"
```

Pour un contrôle de chargement sans interface sur Windows, utiliser la console de **Godot .NET** (`$Godot`, voir « Importer et contrôler le GLB », import compris). Lire la sortie de Godot pour repérer les erreurs d’import, de manifeste, de normalisation d’échelle ou de pivots. [Options de ligne de commande Godot](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html)

```powershell
$Godot = 'C:/chemin/vers/Godot_mono_console.exe'
$project = (Resolve-Path 'src/clients/RacingGame.Client.Godot').Path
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

Pour un GLB Sketchfab de GT3, l’outil `tools/content/blender/prepare_amg_gt3.py` fait l’import, la suppression de la chaîne de matrices Sketchfab, l’orientation, la séparation des roues, du volant, de l’écran, des LED, des rétroviseurs, des essuie-glaces et des feux stop, puis l’export et la recopie de l’attribution : `blender --background --python tools/content/blender/prepare_amg_gt3.py -- <source.glb> <sortie.glb> [<sortie.blend>]`. Le modèle de `mercedes_amg_gt3` en est issu ; ses règles de sélection lui sont propres, mais le module `islands.py` (séparation par îlots de triangles) se réutilise ([`tools/README.md`](../../tools/README.md)). Les pièces et formes de dégâts visuels du modèle (`damage_morphs.py`) sont décrites dans [Dégâts](../../docs/degats.md#modèle-3d).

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
5. Depuis la racine du dépôt, importer le GLB avec Godot .NET avant le premier lancement. Refaire l’import après l’ajout, le remplacement ou le déplacement du GLB, ainsi qu’après une nouvelle copie du projet ou une suppression du cache. Le chemin `--path` doit désigner le dossier `src/clients/RacingGame.Client.Godot` qui sera réellement lancé. `$Godot` est l’exécutable console de **Godot .NET** (par défaut `Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe` à la racine du dépôt ; `RACINGGAME_GODOT` pour un autre emplacement dans les scripts de `tools/`).

```powershell
$Godot = 'C:/chemin/vers/Godot_mono_console.exe'
$project = (Resolve-Path 'src/clients/RacingGame.Client.Godot').Path
& $Godot --headless --path $project --editor --import
if ($LASTEXITCODE -ne 0) { throw "Échec de l’import Godot." }
```

Godot crée un fichier `.glb.import` à côté du modèle et génère la scène binaire dans `.godot/imported/`. Versionner le GLB, son fichier `.import` et les éventuelles textures externes. Régénérer le cache dans chaque copie du projet. Dans l’éditeur, attendre la fin de l’analyse et de l’import avant **F5** ou **F6**. [Fonctionnement de l’import Godot](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/import_process.html)

#### Réparer une scène importée manquante

Si le journal commence par `Cannot open file 'res://.godot/imported/…glb-….scn'`, vérifier que le GLB est présent au chemin `[ext_resource]` de `model.tscn`, puis relancer la commande d’import ci-dessus dans le projet concerné. Dans l’éditeur, la même opération se fait en sélectionnant le GLB dans **Système de fichiers**, puis **Importer → Réimporter**. Le chemin exact de la scène à vérifier se trouve dans `[remap]` du fichier `.glb.import`.

Les messages `[ext_resource] referenced non-existent resource`, `Node './Asset' … has vanished` et `WheelFrontLeft` découlent alors de la même scène manquante ; ne vérifier les pivots que si leur erreur persiste après l’import.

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

1. **Inspecter la géométrie du GLB et l’arbre importé dans Godot.** Identifier les quatre pneus et jantes d’après leur position et leur forme, même s’ils partagent un maillage avec la carrosserie : repérer alors les îlots de triangles connectés (en regroupant les sommets de même position pour traverser les coutures UV et les ruptures de normales, puis en conservant les attributs d’origine à l’export). Déplacer les triangles des pneus et des jantes dans leurs groupes, avec leurs matériaux, et les retirer de la carrosserie. Confirmer qu’aucune roue fixe ne subsiste et que les ailes et les passages de roue restent intacts.
2. **Préparer les groupes dans le GLB.** Sous la racine importée (le futur nœud `Asset`), créer quatre enfants directs nommés exactement `WheelFrontLeft`, `WheelFrontRight`, `WheelRearLeft` et `WheelRearRight`. Placer l’origine de chaque groupe au centre du moyeu, avec l’axe de rotation du pneu parallèle à X. Garder la position des maillages par rapport à leur moyeu lorsque leur parent change. Dans le repère Godot, le X gauche est inférieur au X droit et le Z moyen de l’essieu avant est inférieur à celui de l’arrière.
3. **Relier les groupes au rendu.** Avec `attach_imported_wheels = true`, garder les quatre pivots homonymes comme enfants directs de `VehicleModel`, à côté de `Asset`. Renseigner leur position initiale en mètres d’après les centres de moyeux après mise à l’échelle. Le chargeur vérifie leurs voies et leur empattement dès l’instanciation, avant que le normaliseur les recale sur les groupes du GLB et déplace ces groupes sous leurs pivots. Le rendu utilise ensuite `Steering` pour braquer les roues avant autour de Y et `Spin` pour faire tourner les quatre roues autour de X.
4. **Mesurer et décider avant la livraison.** Mesurer le rayon visuel du pneu après normalisation et le reporter dans `visual.importedWheelRadiusMeters`. Comparer l’empattement et les voies mesurés aux valeurs physiques du manifeste. Si les pneus et les jantes ne peuvent pas être séparés proprement, indiquer que le braquage visuel reste bloqué et demander un GLB avec roues séparées. La présence de quatre pivots vides ne valide pas l’intégration.

Dans un groupe de roue importé, un enfant direct facultatif peut regrouper les maillages de l’étrier. Ajouter le suffixe `Caliper` au nom de la roue, par exemple `WheelFrontLeftCaliper`. Ce nom reste unique à l’import. La vue déplace l’étrier sous `Steering` pour qu’il suive le braquage et la suspension tandis que la jante, le pneu et le disque roulent sous `Spin`.

Pour la déformation visuelle des pneus (`visual.tireDeformation`), séparer le pneu de la jante dans un nœud dédié sous le groupe de roue (par exemple `GEO_TIRE_LF_12`) et lui donner un matériau `StandardMaterial3D` opaque ; renseigner `tireMeshes` avec le chemin de ce nœud **relatif au groupe de roue importé**. Le composant mesure R, Rb et la demi-largeur sur les sommets : le pneu doit donc être un tore net, jante exclue. Un nœud de pneu peut porter une rotation de 180° autour de Y : le rendu passe par `GlobalTransform`.

#### Préparer la vue intérieure et le volant

Deux enfants directs facultatifs de la racine de `model.tscn` activent l’habitacle :

##### Œil du pilote et rétroviseurs

- **`DriverEye`** (`Marker3D`) : position des yeux du pilote, en mètres, dans le repère normalisé. Sans lui, la vue intérieure est absente du cycle de caméra.
- **`HoodCamera`** (`Marker3D`, enfant direct de la racine de `model.tscn`, comme `DriverEye`) : position de l'œil de la caméra capot. Son orientation est ignorée (l'inclinaison vient de `visual.hoodCamera.pitchDownDegrees`). Absent : position heuristique calculée par le client.
- **Rétroviseurs** (facultatifs, `visual.nodes.centerMirror` et `visual.nodes.sideMirrors`, voir « Rétroviseurs et habitacle ») : chaque nœud déclaré (le nœud lui-même ou un `MeshInstance3D` en dessous ; la Porsche en a trois : `MIRROR_L_160`, `MIRROR_R_179`, `MIRROR_C_327`) devient un miroir en vue intérieure. Hors vue intérieure, le matériau d’origine est conservé. Le côté (gauche si X < 0 dans le repère du véhicule) est déduit de la position, pas du nom ; « Regarder à gauche / à droite » vise le centre des deux rétroviseurs de portière.
  - Le rôle (central ou portière) et le rendu (reflet ou écran) sont indépendants.
  - **Reflet** (portières, et central par défaut) : un `SubViewport` par miroir est rendu depuis l’œil réfléchi par le plan du miroir (plan ajusté sur les sommets du maillage) puis projeté sur la face. La caméra regarde le long de la normale avec un frustum décentré dont le plan proche est la vitre : le boîtier, fondu dans les maillages de l’habitacle ou de la carrosserie, est ainsi coupé.
  - Le reflet montre ce que le modèle laisse voir derrière le pilote (habitacle arrière, arceau). La peluche et le pilote restent sur la couche visuelle 1 et peuvent s’y voir ; les faces des miroirs sont sur la couche visuelle 2 pour ne pas se voir elles-mêmes.
  - **Écran de caméra** (`visual.centerMirrorMode: "camera"` pour le central, ou le nœud `visual.nodes.rearCameraScreen`) : le nœud affiche le flux d’une caméra arrière (même position que « Regarder derrière », image non inversée gauche/droite, 768×128 px). Cette caméra est placée derrière le point le plus reculé de la carrosserie, à hauteur de toit. `rearCameraScreen` désigne un écran indépendant du rétroviseur central, dont le rendu reste celui de `centerMirrorMode`.

##### Réglage des rétroviseurs

- **Réglage des rétroviseurs** (portière gauche, portière droite, central en mode reflet) : chaque rétroviseur a un mode, mémorisé par véhicule dans les réglages utilisateur (`VehicleUserSettings`).
  - **« Par défaut »** (mode initial) : la vitre renvoie le rayon de l’œil de repos du pilote (marqueur `DriverEye` + siège, sans mouvement de tête) droit vers l’arrière du véhicule ; la visée est recalculée à chaque changement de siège. Pour le central, l’œil est ramené latéralement sur l’axe du miroir (de repos pour la visée, réel pour l’image, donc avec la parallaxe de la tête) et le rayon central repart parallèle aux flancs. Le décalage fixe `visual.centerMirrorYawDegrees` / `centerMirrorPitchDegrees` (degrés de vitre, ±15, défaut 0 ; yaw positif = voit plus à droite, pitch positif = voit plus haut) corrige ensuite cette visée ; aucune voiture livrée ne le renseigne.
  - **« Réglé »** : l’utilisateur ajoute un décalage (`mirrorLeft` / `mirrorRight` / `mirrorCenter` : `yawDegrees` positif = voit plus à droite, `pitchDegrees` positif = voit plus haut ; degrés de vitre, ±15°, pas 0,5°, défaut 0) à cette visée. L’image bouge du double de l’angle de la vitre.
  - Le mode est `mirrorLeftCustom` / `mirrorRightCustom` / `mirrorCenterCustom` (booléens, défaut faux). Repasser en « Par défaut » conserve les valeurs, réappliquées au retour en « Réglé ». Un fichier de réglages sans ces champs se charge en « Par défaut », sauf si `mirrorLeft` / `mirrorRight` sont non nuls : ils sont alors lus en « Réglé ».
  - Menu des options, groupe « view » : lacet et tangage de chaque rétroviseur (`view.mirror.<left|right|center>.yaw` / `.pitch`), bascule « réglé » des deux rétroviseurs de portière (`view.mirror.<left|right>.custom`) et commande « Rétroviseurs par défaut » (les trois à zéro, en « Par défaut »). En mode caméra, l’écran garde l’orientation du maillage et n’est pas réglable. Contrôle : `tests/RacingGame.Controls.Tests/Pilotage/VehicleSettingsScenarios.cs`.

##### Volant et balais

- **`SteeringWheel`** (`Node3D`) : pivot du volant. Orientez-le pour que son **+Z local pointe du moyeu vers le pilote** le long de la colonne. Renseignez `steering_wheel_group_path` sur le normaliseur (par exemple `Asset/COCKPIT_HR_185/STEER_HR_190`). Le script déplace le groupe sous le pivot et recentre le pivot sur le moyeu dans le plan perpendiculaire à l’axe. Le volant est facultatif : sans pivot, il n’est pas animé. Le jeu fait tourner le pivot autour de son +Z selon l’angle volant (positif à gauche).

- **`WiperPivot`** (`Marker3D`, facultatif ; un par balai : `WiperPivot`, `WiperPivot2`… selon `visual.wipers.blades[].pivotMarker`) : place l’essuie-glace. Placez-le **dans le même parent que le nœud du balai** (pour la Porsche : enfant de `Asset`). Sa position est le pivot du bras ; sa base est le repère de la vitre : **+Y normal à la vitre** (vers l’extérieur), **+Z le long du bras au repos** (vers le haut de la vitre), +X à droite. Un marqueur facultatif nommé par `visual.wipers.motor.marker` (Porsche : `WiperMotor`, sous la baie au pied du pivot) place le moteur pour le son ; sans lui, le moteur est au pivot du premier balai. Sans `visual.wipers`, ou si un balai ne trouve pas son nœud ou son marqueur, les balais restent fixes et silencieux (ligne « Fonctions désactivées »).

- **`Axis`** (`Marker3D`, facultatif, **enfant du marqueur de pivot**) : son **+Y est l’axe de rotation du bras**. À poser quand le pivot est sur une partie bombée de la vitre, où l’axe du bras s’écarte de la normale du repère de vitre (balais latéraux d’un pare-brise enveloppant) : sans lui, le balai tourne autour de +Y du marqueur de pivot, et décolle de la vitre ou la traverse en bout de course. Seul +Y compte ; le repère du marqueur de pivot reste celui de la physique (vent, gravité).
  - La pose du bras à l’angle 0 (pose du modèle) est lue sur le maillage du balai (direction du barycentre de ses sommets autour de l’axe) : la zone essuyée sous la pluie et la charnière du soulèvement la suivent, même quand +Z du marqueur n’est pas le long du bras.
  - Contrôle : `tests/godot/verify_wiper.gd` (écart du balai à la vitre sur le balayage, zone essuyée alignée sur le balai).

La session physique fait tourner un `WiperSystem` (`RacingGame.Physics/Presentation`) et publie les angles dans `FrameView.Wipers` ; `VehicleWiper` (client) les lit, interpolés, et tourne chaque balai autour de son pivot (angle commandé + lacet passif autour de l’axe du bras, soulèvement autour de la charnière, perpendiculaire au bras dans la vitre). Un seul modèle, `WiperDynamics` (une instance par balai), fournit la portance, le lacet, le buffeting et la fraction de précharge qui presse encore le balai (`ContactLoadFraction`). Le détail (moteur, tringlerie, frottement) est dans [Physics](../../src/RacingGame.Physics/README.md#essuie-glaces--moteur-tringlerie-et-frottement).

- **Soulèvement** (charnière du bras, jamais négatif) : la portance aérodynamique (`LiftGain` × pression dynamique) lutte contre la précharge du ressort (`SpringPreloadRadPerSec2`). Avec les valeurs par défaut le bras **reste plaqué sur la vitre** jusqu’à 340 km/h, freinage, vibreurs et saut compris : la portance ne fait qu’alléger le contact (donc le frottement et la charge du moteur).
- **Lacet passif** (±0,17 rad, jeu de l’engrenage) : le vent le ramène dans l’axe de l’écoulement (girouette), donc un dérapage le dévie du côté d’où vient l’air. Tant que le moteur entraîne le balai, il est réduit à `visual.wipers.drivenYawFactor` (0,2 par défaut, retour en 0,1 s à l’arrêt).
- **Buffeting** : une excitation déterministe proportionnelle à la pression dynamique fait vibrer le bras à haute vitesse.

Paramètres passifs de `WiperSettings` (valeurs par défaut dans le code) : longueur effective 0,6 m ; fréquence/amortissement du lacet 3,5 Hz / 0,3 ; du soulèvement 5 Hz / 0,2 ; précharge 220 rad/s² ; portance 0,015 rad/s² par Pa ; alignement 0,0125 rad/s² par Pa ; buffeting 2 rad/s² à 3 000 Pa. Contrôles : scénarios `Headless` « essuie-glace » (passif) et « essuie-glaces » (système, frottement, son, manifeste), `tests/godot/verify_wiper.gd`.

#### Essuie-glaces (`visual.wipers`)

Section facultative, **absente = balais fixes et silencieux**. Un seul chemin pour un balai : son nœud est `blades[].node` (`visual.nodes` n’a pas de champ de balai). Valeur hors plage ou champ inconnu : `InvalidDataException` / `JsonException` nommant le champ.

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
| `friction.wetStaticCoefficient` / `wetDynamicCoefficient` | Caoutchouc sur vitre mouillée (statique ≥ dynamique), appliqué selon l’humidité sous le balai | [0,05, 3] | 0,25 / 0,15 |
| `drivenYawFactor` | Part du lacet passif conservée quand le moteur entraîne | [0, 1] | 0,2 |
| `blades[]` | 1 à 4 balais, chacun : | | requis |
| `blades[].node` | Nœud du bras et du balai (chemin depuis la racine du modèle, sans `..`) | chemin | requis |
| `blades[].pivotMarker` | Marqueur de pivot et de repère de vitre | nom | `WiperPivot` |
| `blades[].sweepAngleDeg` | Amplitude **signée** : positive = vers +X de la vitre (la droite du véhicule) | °, 10 à 170 en valeur absolue | requis, réglable par voiture dans son `vehicle.json` (Porsche : −160) |
| `blades[].restAngleDeg` | Angle du balai au parking par rapport à la pose du modèle ; le balai balaie de `restAngleDeg` à `restAngleDeg + sweepAngleDeg`, ce qui permet un balayage centré ou de part et d’autre de la pose | °, −170 à 170, `restAngle + sweep` ≤ 170 en valeur absolue | 0 (Porsche : 80) |
| `blades[].phaseDeg` | Phase sur la manivelle : 0 tandem, 180 opposition | °, [−180, 180] | 0 |
| `blades[].radiusMeters` | Rayon effectif du contact sur la vitre | m, [0,1, 1,5] | requis (Porsche : 0,57) |
| `blades[].preloadNewtons` | Précharge du ressort du balai sur la vitre | N, [1, 40] | requis (Porsche : 10) |

Les paramètres physiques (précharge, rayon, coefficients, couple, courant) ne sont déclarés qu’ici ; `audio.wipers` ne règle que le timbre. Les coefficients de frottement sont donc dans `visual.wipers.friction` et non dans `audio` (ils chargent le moteur).

##### Tringlerie

Loi de la tringlerie (A : `sweepAngleDeg`, p : `phaseDeg`, détail dans [Physics](../../src/RacingGame.Physics/README.md#essuie-glaces--moteur-tringlerie-et-frottement)) : θ_balai(φ) = ½·A·(1 − cos(φ + p)), φ = 0 étant le parking de la manivelle

- Le balai est à θ(0) = 0 au repos pour une phase nulle. Pour garer un balai à mi-course, utiliser `phaseDeg` ±90 avec `restAngleDeg = −sweepAngleDeg / 2`. La Porsche a un balai central balayant de −80° à +80° : `restAngleDeg` 80, `sweepAngleDeg` −160, `phaseDeg` 90 (θ(0) = A/2 ⇒ 80 − 80 = 0°, garé au **centre**).
- Le décalage de `restAngleDeg` est purement visuel (la dynamique passive et le moteur ne le voient pas).

##### Harnais et filet de vitre

- **Harnais** (`visual.nodes.harness`, pas de marqueur) : active le harnais dynamique.
  - Le chemin, depuis la racine, du nœud qui contient le ou les maillages des sangles (le filet de vitre ne doit pas en faire partie ; Porsche : `Asset/CINTURE_ON_106/porsche_992_gt3_r_belt_on_109`).
  - Le maillage reçoit un shader qui déplace ses sommets du déplacement du buste, pondéré par la hauteur : le tiers inférieur (ceinture ventrale, boucle, ancrages) reste fixe, les sangles d’épaule suivent.
  - La couleur, la texture, la rugosité et le métal du matériau d’origine sont repris.
  - Le déplacement vient de `DriverBodyDynamics` (`RacingGame.Host/Presentation`), le même modèle que la tête du pilote en vue intérieure : ressort amorti par axe (latéral 2 Hz, longitudinal 2,5 Hz, vertical 3,5 Hz, amortissement 0,45), 60 % du déplacement libre (`Compliance`), borné à 12 cm, tangage 1,2 rad/m et roulis 1 rad/m, buste = 60 % de la tête.
  - L’intensité réglée par l’utilisateur (0–200 %, `VehicleUserSettings.ViewMotionPercent`) multiplie la tête et le buste.
  - Contrôles : scénario Headless « mouvements de la tête du pilote » et `tests/godot/verify_wiper.gd`.
- **Filet de vitre** (`visual.nodes.windowNet`, pas de marqueur) : active le filet de vitre dynamique. Le chemin, depuis la racine, du nœud qui contient le maillage du filet (Porsche : `Asset/CINTURE_ON_106/porsche_992_gt3_r_net_107`). Le shader de `VehicleWindowNet` garde les bords du maillage fixes (pondération en cloche sur la longueur et la hauteur) et déplace le centre du déplacement de `WindowNetDynamics` (`RacingGame.Host/Presentation`) : ressort libre par axe sur la force spécifique privée de la gravité (filet tendu : 4 / 5 / 6 Hz, amortissement 0,25, 30 % du déplacement libre, borné à 2 cm), plus une ondulation de 12 Hz excitée par la variation d’accélération (bornée à 6 mm). Réglages détaillés dans [Physics](../../src/RacingGame.Physics/README.md#essuie-glace-passif). Non modulé par `ViewMotionPercent`. Contrôles : scénario Headless « filet de vitre ».

##### Peluche

- **`Keychain`** (`Marker3D`, facultatif) : peluche suspendue au rétroviseur intérieur, purement visuelle (aucun effet sur la physique, le retour de force ni l'audio). Le marqueur est le point d'attache, placé à partir des bornes du maillage du rétroviseur central (Porsche : milieu en X, dessous et face avant de `MIRROR_C_327`). Elle exige `visual.keychain.model` (GLB de la peluche, relatif au package, origine à sa boucle ; Porsche : `props/capybara_plush.glb`), `visual.nodes.centerMirror` (maillage dont la boîte englobante devient un volume interdit) et `visual.nodes.windshield` (maillage dont la diagonale basse-avant / haute-arrière donne le plan du pare-brise). `VehicleKeychain` dessine un fil fin (courbé quand il est détendu) et la peluche orientée selon le fil, avec la vrille et l'écrasement de contact.
  - `KeychainPendulumDynamics` la fait bouger (pendule sphérique à fil unilatéral, voir [Physics](../../src/RacingGame.Physics/README.md#essuie-glace-passif)). Elle reste sur la couche visuelle 1 (la couche 2 est réservée aux faces de miroir) et n'est pas modulée par `ViewMotionPercent`, comme le filet de vitre : c'est un objet physique de l'habitacle, pas le mouvement de la tête du pilote. Toute surface qui porte des couleurs de sommet les utilise comme albédo (copie du matériau, `VertexColorUseAsAlbedo`).

#### Feu de pluie (`visual.rainLight`)

Section facultative : `node` (chemin relatif à la racine du modèle, sans `..`) désigne le nœud dont les maillages s'allument quand le pilote bascule le feu de pluie (action « Feu de pluie · basculer », signal `rainLight`) ; `mode` vaut `steady` (défaut) ou `blink` ; `frequencyHz` (0,5 à 10, défaut 2) ne sert qu'en `blink`. La vue duplique les matériaux du nœud et en règle l'émission rouge. Section ou nœud absent : aucun feu, sans erreur. Valeurs hors plage rejetées au chargement (`visual.rainLight.…`). Contrôlé par `tests/godot/verify_dashboard_display.gd` et le scénario « tableau de bord : signal rainLight ».

#### Configurer les feux arrière

Pour chaque nouveau véhicule ou modèle de remplacement, repérer toutes les optiques qui doivent s’allumer au freinage en jeu et relever leur nombre et leur position.

Dans le GLB, attribuer à toutes les surfaces visibles correspondantes un matériau rouge émissif nommé exactement `BrakeLamps`. Si ces surfaces partagent un matériau avec d’autres pièces, isoler les triangles concernés dans leur propre surface. Garder les optiques dédiées au recul ou aux clignotants sur leurs matériaux propres. Réimporter le GLB puis vérifier que chaque optique prévue utilise bien le matériau `BrakeLamps` importé comme `StandardMaterial3D`.

La vue détecte ce matériau sur les maillages du modèle, y compris à l’intérieur d’`Asset`. Dans une scène Godot, le matériau peut aussi être affecté directement à une surface ou à un maillage composé uniquement de feux stop. La vue utilise une copie du matériau pour chaque affectation. Les feux émettent faiblement au repos et s’intensifient pendant le freinage principal.

Pour ajouter un éclairage rouge autour des feux au freinage, placer les attaches facultatives `BrakeLightLeft` et `BrakeLightRight` directement sous la racine de `model.tscn`, au centre de chaque feu et dans le repère normalisé. Les autres attaches facultatives `HeadlightLeft`, `HeadlightRight` et `Exhaust` se placent aussi directement sous la racine.

#### Livrées (`visual.liveries`)

`visual.liveries` liste les livrées que le launcher propose (option **Livrée** de la page Partie, enregistrée par véhicule) : `material` (nom exact du matériau glTF dont la texture de base est remplacée), `default` (identifiant de la livrée du modèle, utilisée sans choix valide) et `items` (`id` en `a-z0-9_`, `displayName` du launcher, `texture` JPEG ou PNG relative au dossier du véhicule, de même découpage UV que la texture du modèle). Présentation seule : le solveur ne la lit pas. Le matériau ne doit pas figurer dans un rôle de `visual.materials` (le matériau converti ignorerait la livrée). La livrée par défaut est celle du GLB : rien n'est chargé pour elle. Le cœur publie le catalogue et la livrée choisie dans la description de scène du véhicule (`VehicleSceneInfo.Liveries`) ; les clients ne lisent pas le manifeste. Les adversaires de la même voiture portent chacun une autre livrée que celle du joueur, prise dans l'ordre du manifeste (`VehicleLiveriesConfiguration.OpponentLivery`, la même pour tous les clients) ; une voiture adverse sans livrées garde la sienne. Un rejeu porte la livrée enregistrée dans son en-tête (format 6, [replay.md](../../docs/replay.md)) et non celle du launcher ; un rejeu d'avant la version 6 prend la livrée par défaut.

Import depuis un mod Assetto Corsa : `python tools/content/assetto_corsa/import_ac_liveries.py --mod <mod> --vehicle content/vehicles/<id> --default "<dossier de skin du GLB>" --write` (JPEG 2048 px, qualité 88, environ 1 Mo chacun), puis l'import Godot ; les fichiers `.import` des textures se versionnent avec elles. L'IndyCar 2026 Road en livre 79.

#### Matériaux, peinture et occlusion (`visual.materials`, `visual.paint`)

`visual.materials` associe à chaque rôle visuel les noms exacts des matériaux glTF : `paint` (carrosserie), `carbon`, `metal`, `rim` (jantes), `brakeDisc` (disques, qui rougissent avec la température), `glass`, `lampLens` (verres émissifs) et `trim` (habitacle, plastiques, cuir). Un matériau non listé reste inchangé ; un nom absent du GLB est sans effet. Le rôle n'agit que sur le rendu, jamais sur la physique ou l'audio.

`visual.paint` règle le rôle `paint` : `flakeAmount` (0 à 1, défaut 0,6, paillettes), `flipColor` (couleur en incidence rasante, défaut blanc), `flipAmount` (0 à 1, effet nacré, défaut 0) et `clearcoat` (0 à 1, défaut 1). Bloc absent : valeurs par défaut.

L'occlusion ambiante de la carrosserie est cuite dans `vehicles/<id>/ao.res` par `tools/godot/bake_vehicle_ao.gd`, avec affichage (pas en `--headless`) : `godot --path src/clients/RacingGame.Client.Godot --script <racine>/tools/godot/bake_vehicle_ao.gd -- --vehicle <id>`. Sans ce fichier, la voiture reste rendue avec une occlusion neutre. Relancer la cuisson pour toute nouvelle voiture, et après un changement de GLB ou de `visual.materials`.

## Référence des champs

Le schéma [`vehicle.schema.json`](vehicle.schema.json) liste chaque champ avec son type, son unité, ses bornes et son défaut ; les tableaux ci-dessous donnent le rôle des champs et les règles qui les relient. Partir du manifeste de la [Porsche](2024_porsche_992_gt3_r/vehicle.json) dont la transmission et la boîte ressemblent le plus au véhicule à intégrer. Remplacer `id`, `displayName`, `visual.scene` et `visual.importedWheelRadiusMeters`, remplir `physics` avec les mesures disponibles et consigner dans `SPECIFICATIONS.md` les valeurs héritées ou estimées (masse, centre de gravité, inertie, courbe de couple, suspension). Clés en camelCase (casse ignorée au chargement, commentaires JSON refusés). Une clé inconnue est refusée au chargement, hors la clé `$schema`, ignorée, et hors les objets `physics`, `physics.engine`, `physics.gearbox`, `physics.suspension` et `physics.tires`, où le chargeur la conserve sans effet ; le schéma la refuse partout (`python -I tools/content/validate_vehicle_schema.py`). Quatre champs de masse retirés (`massKg`, `inertiaTensorKgM2`, `frontWeightDistribution`, `centerOfMassHeightMeters`) sont refusés sous `physics` : décrire les masses avec `massComponents`.

#### Identité et modèle

- **`$schema`** : Chemin du schéma pour l’éditeur (`../vehicle.schema.json`) ; ignoré au chargement.
- **`schemaVersion`** : `1` ; toute autre valeur est refusée.
- **`id`** : Identifiant stable et distinct. Utiliser le nom du dossier pour le retrouver facilement.
- **`displayName`** : Nom lisible du véhicule.
- **`visual.scene`** : Chemin relatif au dossier du package, avec `/` comme séparateur. Godot accepte les scènes .tscn et .scn, comme `model.tscn` ou `assets/model.tscn`.
- **`visual.importedWheelRadiusMeters`** : Rayon visuel du pneu après normalisation de l’échelle, en mètres. Le lecteur commun exige une valeur positive et finie. La vue utilise le rapport entre le rayon physique et ce rayon pour ajuster le maillage.
- **`visual.importedFrontWheelRadiusMeters`** : Facultatif : rayon visuel des pneus avant dans la GLB (m, > 0) quand il diffère de l'arrière ; absent = `importedWheelRadiusMeters`. Avec `physics.frontWheelRadiusMeters`, la roue avant est mise à l'échelle par le rapport des deux.

#### Rétroviseurs et habitacle

- **`visual.centerMirrorMode`** : Facultatif, chaîne : nature du rétroviseur central (`visual.nodes.centerMirror`). `"mirror"` (défaut) : vrai reflet plan calculé depuis l’œil, comme les rétroviseurs de portière, réglable par l’utilisateur (mode « Par défaut » / « Réglé », voir « Réglage des rétroviseurs ») en plus du décalage fixe `centerMirrorYawDegrees` / `centerMirrorPitchDegrees` ; `"camera"` : écran affichant une caméra arrière. Toute autre valeur est rejetée au chargement (`visual.centerMirrorMode must be "mirror" or "camera"`). Sans effet si `centerMirror` est absent. La Porsche déclare `"mirror"`.
- **`visual.nodes`** : Section facultative : quel nœud du GLB joue quel rôle. Chemins relatifs à la racine du modèle (`model.tscn`, ex. `Asset/COCKPIT_HR_185/MIRROR_C_327`), sans `..` ; tous les champs sont facultatifs et un champ absent désactive sa fonction. Un champ inconnu est rejeté (les balais se déclarent dans `visual.wipers`). Au chargement, une ligne `Fonctions désactivées (données absentes) : …` du journal Godot liste les fonctions non fournies (données ou marqueurs manquants). Champs :
  - `harness` : nœud des sangles du harnais.
  - `windowNet` : nœud du filet de vitre.
  - `centerMirror` : rétroviseur central, reflet ou écran de caméra arrière selon `visual.centerMirrorMode` ; aussi volume de contact de la peluche.
  - `windshield` : vitre ; plan de contact de la peluche et support de l’eau sur le pare-brise.
  - `sideMirrors` : liste des rétroviseurs de portière.
  - `rearCameraScreen` : écran affichant la caméra arrière, indépendant du rétroviseur central.
  - `cabin` : liste des nœuds des pièces de l'habitacle (planche de bord, sièges, arceau, garnitures de portière, pivot `SteeringWheel`) ; eux seuls et leurs descendants reçoivent la sonde de `visual.cabinLighting` ; absent = toute pièce de la voiture dans la boîte.
- **`visual.keychain`** : Section facultative. La peluche n'existe que si la section est présente, `enabled` (booléen, défaut `true`) n'est pas `false`, `model` (chemin du GLB de la peluche relatif au package, ex. `props/capybara_plush.glb`) est renseigné **et** le modèle déclare le marqueur `Keychain` ; section ou `model` absents = pas de peluche ; `false` = aucun nœud, aucun GLB chargé, aucune dynamique. Surcharges facultatives des défauts de `KeychainPendulumSettings` (validées au chargement, message `visual.keychain: …`) : `lengthMeters` (m, > 0, 0,09), `massKg` (kg, > 0, 0,02), `dampingNsPerM` (N·s/m, ≥ 0, 0,018), `stringRestitution` (0 à 1, 0,1), `twistPeriodSeconds` (s, > 0, 4,5), `twistDampingRatio` (≥ 0, 0,04), `contactStiffnessNPerM` (N/m, ≥ 0, 50), `contactDampingNsPerM` (N·s/m, ≥ 0, 2).
- **`visual.cabinLighting`** : Section facultative : assombrit la lumière ambiante et les reflets du ciel dans l'habitacle (le monde est éclairé par le ciel, ce qui rend l'intérieur plat et clair). **Absente, `enabled: false` ou modèle sans marqueur `DriverEye` = pas de sonde** (habitacle éclairé comme l'extérieur).
  - Rendu : une `ReflectionProbe` enfant du véhicule (donc elle le suit), `BoxProjection`, ambiance en couleur fixe, capture prise une seule fois (`UpdateMode` Once) à hauteur d’œil au centre de la boîte : le ciel n’y figure que par les vitres. Les reflets capturés ne tournent pas avec la voiture et ne suivent pas la météo ; ils sont faibles, l’ambiance est uniforme. Fondu de 0,1 m au bord de la boîte (`BlendDistance` ; le défaut de Godot, 1 m, dépasse la demi-boîte).
  - Boîte : placée par rapport à l’œil du pilote, repère véhicule (X droite, Y haut, Z arrière, m). Avec `visual.nodes.cabin`, seules les pièces déclarées sont touchées : la boîte englobe alors tout l’habitacle et la carrosserie et les vitres gardent les reflets de l’environnement. Sans cette liste, elle ne doit contenir que l’habitacle (sinon toit et vitres s’assombrissent en vue extérieure).
  - Champs (tous facultatifs, validés au chargement, message `visual.cabinLighting.…`) : `enabled` (booléen, `true`), `centerFromEyeMeters` ([x, y, z] m, chacun dans ±3, `[0, 0, -0.2]`), `sizeMeters` ([largeur, hauteur, longueur] m, chacun 0,3 à 4, `[1.4, 1.1, 1.8]`), `ambientColor` (`#RRGGBB`, `#303236`), `ambientEnergy` (0 à 4, 0,45), `reflectionIntensity` (0 à 2, 0,35).
  - Porsche : centre `[0.29, -0.26, -0.07]`, taille `[1.96, 1.35, 3.0]`, `#8A8E96`, énergie 0,6, reflets 0,35 (réglés sur capture `tools/godot/capture-car-render.ps1`, vue cockpit). Contrôlé par le test `habitacle sombre` (`tests/`).

#### Pneus et physique

- **`visual.hoodCamera`** : Section facultative : vue capot (cadrage et support de la caméra). Présentation seule, jamais le solveur ; la physique est identique au bit sans `mount`. Absente = pose par défaut du client, aucune vibration. Champs (validés au chargement, `InvalidDataException`, message `visual.hoodCamera.<champ> must be within [a, b].`) :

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

  `mount` absent : cadrage du bloc appliqué, aucune vibration. Le marqueur `HoodCamera` (voir « Œil du pilote et rétroviseurs ») donne la position de l'œil. Le bloc est déclaré dans `HoodMountSettings` (`RacingGame.Physics.Presentation`) et `VehicleHoodCameraConfiguration`.
- **`visual.tireDeformation`** : Section facultative : déformation visuelle des pneus (écrasement, gonflement du flanc, décalage de l’empreinte). Absente, ou `enabled: false`, les pneus restent inchangés. `tireMeshes` est requis quand elle est active. Détail des clés dans [Déformation des pneus](#déformation-des-pneus-visualtiredeformation).
- **`physics`** : Ensemble des caractéristiques ci-dessous.

Le lecteur commun accepte un chemin tel que `models/car.glb`. Il rejette les chemins absolus, les segments vides, `.` et `..`, ainsi que les caractères `\`, `:`, `?` et `#`. Pour utiliser un GLB dans Godot, référencez-le depuis une scène de véhicule et indiquez le chemin de cette scène dans `visual.scene`. Le catalogue (`RacingGame.Frontend/Content/VehicleCatalog`) n’accepte que les scènes `*.tscn` et `*.scn`. [Lecteur commun](../../src/RacingGame.Physics/Configuration/VehiclePackageDefinition.cs) · [Chargeur Godot](../../src/clients/RacingGame.Client.Godot/Vehicle/VehiclePackageLoader.cs)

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

#### Mode de calcul nouveau (`physicsModel`, premier niveau du manifeste)

Bloc optionnel (plan 108) qui bascule la voiture sur le nouveau couple suspension–pneu. **Bloc absent : mode historique**, mêmes opérations et mêmes bits ; pour revenir en arrière, retirer le bloc (ou le renommer) : l'effet est à la composition suivante. Le choix se fait à la composition, par voiture, et ne change pas pendant une session. Le schéma (`vehicle.schema.json`), le chargeur et `tools/content/validate_vehicle_schema.py` portent les mêmes règles ; le chargeur refuse, avec le chemin JSON dans le message : une `revision` inconnue (cette version du jeu connaît la révision 1), un bloc incomplet (premier paramètre manquant nommé), une valeur hors plage, un paramètre hors de la liste fermée (un seul essai d'identification chacun, voir le contrat de calibrage) et tout **paramètre dérivé** (`peakSlipAngleDegrees`, `peakSlipAngleLoadExponent`, `longitudinalRelaxationLengthMeters`, `lateralRelaxationLengthMeters`, `staticGripMultiplier`, `longitudinalSlipStiffness`, `carcassLateralDampingRatio`, `roadTorqueRetention`).

- **`revision`** : entier, obligatoire, `PhysicsModelRevision.Current` (1).
- **`front`, `rear`** : paramètres d'essieu, obligatoires, unités SI (raideur radiale, amortissement et masse non suspendue : `physics.suspension.<front|rear>.unsprungWheel`, clés retirées) : `brushStiffnessLongitudinalNPerM2`, `brushStiffnessLateralNPerM2`, `carcassLongitudinalStiffnessNPerM`, `carcassLateralStiffnessNPerM`, `carcassTorsionalStiffnessNmPerRad` (tous obligatoires) ; `radialNonlinearityPerM`, `camberThrustPerRad`, `camberAligningMomentArmMeters` (m, 0 à 0,1 : couple d'alignement de carrossage `Mz = ∓ k γ Fz (1 − saturation)`, symétrique entre les deux côtés ; absent = aucun couple), `camberOptimumRad`, `camberCurvaturePerRad2`, `brakeMount` (`inboard` ou `outboard`) facultatifs ; pression (MF-Tyre 6.1, `dp = (p − p0) / p0`, `p0` = `tires.<essieu>Model.nominalPressureBar`, 0 si absentes) : `pressureRadialStiffnessFactor` [0, 1], `pressureCarcassLongitudinalFactor` et `pressureCarcassLateralFactor` [−1, 2], `pressureGripLongitudinalLinear|Quadratic` et `pressureGripLateralLinear|Quadratic` [−1, 1] (μ × `1 + p3 dp + p4 dp²` ; sur les trois GT3 : latéral 0,06 et −1,0, longitudinal 0,05 et −0,8, optimum vers 2,0 bar, estimations) ; compliance des silentblocs, tous facultatifs (0 = rigide) : `mountToeLateralRadPerN` (ouverture du pincement par newton d'effort latéral vers l'intérieur, `C_t`), `mountToeLongitudinalRadPerN`, `mountCamberLateralRadPerN` (haut vers l'extérieur), `mountSetbackLongitudinalMPerN` (recul du moyeu au freinage) et `mountTimeConstantSeconds` (`τ_c`, 0,02 s) ; l'état `δ` suit l'effort de contact du pas précédent (mise à jour exacte, bornes 0,05 rad, 0,03 rad, 0,02 m) ; ceinture du pneu, facultative (anneau rigide, `docs/tire-model.md`, « Ceinture du pneu ») : `belt` = `{ massShare` [0,01 ; 0,4] (part de la masse non suspendue), `inertiaShare` [0,05 ; 0,8] (part de l'inertie de roue), puis un mode facultatif `{ frequencyHz` [20 ; 200], `dampingRatio` [0,01 ; 0,9] `}` parmi `rotation`, `vertical`, `longitudinal`, `lateral`, `yaw` (au moins un) `}` ; la rotation doit dépasser `√(c_x r² / J_e) / 2π` (environ 65 Hz sur les GT3), sinon refus au chargement ; absente des adversaires ; sur les trois GT3 : valeurs estimées (masse 0,12, inertie 0,35, rotation 80 Hz, vertical 85 Hz, longitudinal 85 Hz, latéral 70 Hz, lacet 60 Hz).
- **`physics.chassis.torsion`** (facultatif) : torsion du châssis, un degré de liberté de roulis relatif entre l'avant et l'arrière de la caisse. `stiffnessNmPerDegree` (N·m/°, 1 000 à 1 000 000, obligatoire), `dampingNmsPerDegree` (N·m·s/°, 0 à 20 000, défaut 0) et `frontInertiaShare` (part de l'inertie de roulis portée par l'avant, 0,05 à 0,95, défaut 0,5). Absent : caisse infiniment rigide, mêmes bits. Livré (estimations, ordre de grandeur public d'une GT3 à arceau 25 000 à 50 000 N·m/°) : 38 000 / 16 / 0,45 (992 GT3 R), 35 000 / 15 / 0,55 (AMG GT3), 32 000 / 14 / 0,45 (992 Cup).
- **`front`, `rear`** : paramètres d'essieu, obligatoires, unités SI (raideur radiale, amortissement et masse non suspendue : `physics.suspension.<front|rear>.unsprungWheel`, clés retirées) : `brushStiffnessLongitudinalNPerM2`, `brushStiffnessLateralNPerM2`, `carcassLongitudinalStiffnessNPerM`, `carcassLateralStiffnessNPerM`, `carcassTorsionalStiffnessNmPerRad` (tous obligatoires) ; `radialNonlinearityPerM`, `camberThrustPerRad`, `camberAligningMomentArmMeters` (m, 0 à 0,1 : couple d'alignement de carrossage `Mz = ∓ k γ Fz (1 − saturation)`, symétrique entre les deux côtés ; absent = aucun couple), `camberOptimumRad`, `camberCurvaturePerRad2`, `brakeMount` (`inboard` ou `outboard`) facultatifs ; pression (MF-Tyre 6.1, `dp = (p − p0) / p0`, `p0` = `tires.<essieu>Model.nominalPressureBar`, 0 si absentes) : `pressureRadialStiffnessFactor` [0, 1], `pressureCarcassLongitudinalFactor` et `pressureCarcassLateralFactor` [−1, 2], `pressureGripLongitudinalLinear|Quadratic` et `pressureGripLateralLinear|Quadratic` [−1, 1] (μ × `1 + p3 dp + p4 dp²` ; sur les trois GT3 : latéral 0,06 et −1,0, longitudinal 0,05 et −0,8, optimum vers 2,0 bar, estimations) ; compliance des silentblocs, tous facultatifs (0 = rigide) : `mountToeLateralRadPerN` (ouverture du pincement par newton d'effort latéral vers l'intérieur, `C_t`), `mountToeLongitudinalRadPerN`, `mountCamberLateralRadPerN` (haut vers l'extérieur), `mountSetbackLongitudinalMPerN` (recul du moyeu au freinage) et `mountTimeConstantSeconds` (`τ_c`, 0,02 s) ; l'état `δ` suit l'effort de contact du pas précédent (mise à jour exacte, bornes 0,05 rad, 0,03 rad, 0,02 m). Empreinte en largeur et adhérence locale (deuxième vague, facultatives, joueur seulement ; clé absente = ancien calcul au bit près) : `contactPatch` (`ribs` impair 1 à 7, `pressureCrownPerDp` −3 à 3 (0,5), `bandLoadSensitivity` 0 à 0,5 (0,15), `camberThrustEmergentShare` et `camberMomentEmergentShare` 0 à 1 (0 : part de la poussée et du moment de carrossage empiriques que les bandes produisent déjà, retirée du terme empirique), `spinSlipScale` et `camberSpinScale` 0 à 2 (1), `groundHeightPerRib` booléen (faux ; 3 bandes au moins : vibreurs par bande)) et `localFriction` (`wlfC1` 8,86, `wlfC2Kelvin` 101,6, `referenceSlipSpeedMps` 2, `maxShiftKelvin` 25, `flashScale` 1, `maxFlashKelvin` 120 : μ par élément selon sa vitesse de glissement locale et sa température de contact ; remplace la chute commune et le facteur de température global). Sur les trois GT3 : 5 bandes, parts émergentes à 1, `camberSpinScale` 0,09 à 0,11 (calé pour garder la poussée de carrossage empirique de 0,3 ; la brosse pure en donne dix fois plus), toutes des estimations. Détail, règle de double compte et neutralité : `docs/tire-model.md`, « Empreinte en largeur et adhérence locale ». Vibreurs par bande (troisième vague, `contactPatch.groundHeightPerRib`, sur les deux essieux des trois GT3, ni adversaires ni IndyCar ; clé absente ou sol plan : résultat identique au bit près) : près d'un vibreur ou d'une marche latérale, le sol est lu au centre de chaque bande, la charge verticale est la somme des appuis des bandes qui touchent (raideur totale inchangée sur sol plan), la brosse prend charge, demi-longueur et adhérence selon la surface sous chaque bande, et le décalage du centre de poussée donne le moment de renversement de la roue et, par la géométrie de direction existante, le couple au volant ; estimations, pas des mesures ; détail et chiffres : `docs/PHYSICS.md`, « Vibreurs par bande ».
- **`suspension`** : facultatif, historique si absent. `producer: "tables"` exige les tables de cinématique des deux essieux (`physics.suspension.front|rear.kinematics`) ; `linkage` (trains liés) n'est pas disponible en révision 1.

Dans ce mode, le solveur calcule l'effort de pneu par `TangentDynamics` (carcasse à états `e` et `ψ`, brosse combinée sur l'ellipse, raideurs de glissement dérivées de l'empreinte `a = √(2 r ρ)`, `ρ = Fz / unsprungWheel.tireRateNPerMeter`, chasse `a/3`, amortissement de carcasse nul, retour de `e` et `ψ` vers 0 en 20 ms sur une roue déchargée) et le couple colonne par `SteeringDynamics` (travail virtuel des efforts de contact sur la crémaillère ; sans courbe d'assistance au manifeste, `T_bt = T_col`). Les effets de sol, d'eau, de température, d'usure et de charge restent ceux du chemin historique et multiplient `μ` avant l'étape. Les anciens états de relaxation et de statique (relaxation en distance, torsion de bande) ne servent plus ; `staticGripMultiplier` ne sert que de drapeau (> 0 : la surface compte dans la fusion statique). Les clés de composé `peakSlipAngleLoadExponent` et `longitudinalSlipStiffness` n'ont aucun effet et sont refusées au chargement.

Les adversaires du nouveau mode avancent à `min(550, fréquence du joueur)` Hz ; les adversaires historiques avancent à chaque pas de la session. L'identité du mode (`PhysicsModelSignature`) accompagne le rejeu (refus si elle diffère de celle de la session) et les fichiers de trajectoire optimale (ignorés avec `AVERT` si elle diffère).

#### Masse et géométrie

- **`massComponents`** : **Obligatoire.** Liste des composants avec `name`, `massKg`, `positionMeters` dans l’ordre `[x, y, z]` et, si connus, `inertiaKgM2` dans l’ordre `[roulis, tangage, lacet]` au centre propre du composant. Repère : X vers l’avant depuis le milieu des essieux, Y vers la gauche, Z hauteur au-dessus du sol. Le chargeur calcule la masse, le centre de gravité et le tenseur complet. Convention des noms (sans tenir compte de la casse) : voir [Convention de masse](#convention-de-masse).
- **`wheelbaseMeters`, `frontTrackMeters`, `rearTrackMeters`** : Empattement et voies, mesurés entre les centres des roues.
- **`wheelRadiusMeters`, `tires.radiusMeters`** : Rayon physique du pneu. Renseigner la même valeur dans les deux champs.
- **`frontWheelRadiusMeters`** : Facultatif : rayon physique des roues avant (m, 0,1 à 1,5) quand il diffère de l'arrière ; absent = `wheelRadiusMeters`, qui reste le rayon arrière et la référence de l'essieu moteur.

#### Direction

- **`steeringRatio`, `steeringRateRadPerSecond`** : Rapport entre angle du volant et braquage des roues. La vitesse de braquage aux commandes vaut 2,5 rad/s par défaut ; au clavier, elle est en plus bornée pour atteindre le braquage permis à la vitesse courante en 0,3 s au plus vite, et le retour vers le centre est 1,76 fois plus rapide. `assistLateralAccelerationMps2` (m/s², défaut 8, bornée à 4–40 par le pilote) est l'accélération latérale supposée par l'assistance de direction numérique sur asphalte pour limiter l'angle des roues.
- **`steering`** : Bloc facultatif de géométrie de direction (voir la [documentation physique](../../src/RacingGame.Physics/README.md#direction-et-retour-de-force)). Le couple publié est un **couple d’alignement pur** : le poids, l’amortissement, l’inertie et le frottement se règlent dans les réglages du retour de force ([force-feedback.md](../../docs/force-feedback.md)). Les sous-blocs `cues` et les clés `roadTorqueRetention` et `columnFrictionNm` sont refusés au chargement. Le sous-bloc facultatif `assist` (`kneeNm` 0 à 100 N·m, `lowSlope` et `highSlope` sans dimension, 0 à 20) décrit la courbe d’assistance vue de la barre de torsion : `T_colonne = T_barre + A(T_barre)`, `A` impaire de pente `lowSlope` jusqu’au genou puis `highSlope` ; le couple publié est alors `T_barre`. Absent, la direction est sans assistance (`T_barre = T_colonne`). Assistance hydraulique ou électrique **linéaire à saturation** : `highSlope` 0, part de l’effort de crémaillère fournie par l’assistance `s = lowSlope / (1 + lowSlope)`, assistance maximale `lowSlope × kneeNm` (N·m au volant) ; le couple publié et ses trois composantes sont après assistance, leur somme reste exacte. Elle ne dépend d’aucun indicateur d’état, seulement de l’effort. Renseignée sur la 992 GT3 R (`kneeNm` 40, `lowSlope` 0,35 : 26 %, 14 N·m maximum) et l’AMG GT3 (`kneeNm` 35, `lowSlope` 0,4 : 29 %, 14 N·m maximum), en estimation ; la Cup et l’IndyCar n’en ont pas.
  - Sous-bloc `system` : mécanique de direction vue du volant, à sourcer ou à marquer « estimation » dans `SPECIFICATIONS.md`. `inertiaKgM2` (kg·m² sans la jante de la base, 0 à 1), `frictionNm` (N·m, 0 à 5) et `dampingNmsPerRad` (N·m·s/rad, 0 à 20) valent 0 par défaut. Butée de crémaillère : `rackStopRampRadians` (0,06 rad, 0 à 1) et `rackStopDampingNmsPerRad` (2 N·m·s/rad, 0 à 20).
  - `staticTwistStiffnessNmPerRad` (N·m/rad, 0 à 5 000) et `staticTwistFrictionRadiusMeters` (m, au plus le rayon de roue avant) règlent la torsion statique du pneu (0 par défaut).
  - `ackermannFraction` (0 à 1, défaut 1) et la géométrie de pivot de `front`, `frontLeft`, `frontRight` : documentation physique.
- **`maximumRoadWheelAngleRadians`** : Angle maximal de braquage central des roues avant, en radians. La butée de l’axe de volant est mappée sur cette limite pour chaque voiture. Défaut : 0,52 rad. La validation accepte les valeurs strictement positives jusqu’à 0,75 rad.

#### Aérodynamique et freinage

- **`aerodynamics`, `aerodynamicDragKgPerMeter`** : Le bloc v1 facultatif configure le corps, les éléments, la carte et l’aéro active. Sans bloc, `aerodynamicDragKgPerMeter` règle la traînée. [Référence et méthodes de calibration](../../docs/aerodynamics.md)
- **`frontBrakeTorqueNm`, `rearBrakeTorqueNm`** : Couples maximaux de freinage facultatifs **par roue**, à l’avant et à l’arrière.

#### Aides à la conduite

- **`driverAids`**
  - Voir aussi la [méthode de calibrage](../../docs/vehicle-calibration.md).
  - Bloc facultatif des aides électroniques.
  - `abs` module la pression de chaque roue : `targetSlipRatio` (glissement au freinage toléré, ]0, 1[), `releaseRatePerSecond` et `applyRatePerSecond` (fractions de pression par seconde, ]0, 1000]), `minimumSpeedMps` (m/s, 0 à 30).
  - Sans `cycle`, le modèle est un intégrateur continu.
  - `cycle` (facultatif) active le modulateur à cycles relâche / maintien / réappui, par roue, réglé par le niveau d’ABS du cockpit : `holdSeconds` (s, 0 à 0,1, défaut 0,012), `reapplyStepFraction` (fraction de pression par marche, 0,01 à 1, défaut 0,12), `reapplyStepSeconds` (s, 0,002 à 0,1, défaut 0,010, divisé par l’échelle de vitesse du niveau), `recoverySlipFraction` (fraction de la cible où la relâche s’arrête, 0,1 à 1, défaut 0,6), `minimumPressure` (plancher de pression, 0 à 0,9, défaut 0,05), `minimumPressureAtHighestLevel` (plancher au niveau maximal, 0 à 0,9, défaut = `minimumPressure`, interpolé linéairement depuis le niveau 1), `floorRelaxSeconds` (s, 0,005 à 0,5, défaut 0,025).
  - Le chargement refuse les valeurs hors bornes (message citant `abs.cycle`).
  - `tractionControl` réduit la demande de couple moteur selon le glissement des roues motrices : `targetSlipRatio` (]0, 1[), `cutRatePerSecond` et `recoveryRatePerSecond` (]0, 1000] par seconde) et `minimumTorqueFraction` ([0, 1[).
  - Sans bloc, le freinage et le couple ne sont pas modulés.

#### Moteur et transmission

- **`engine`** : `idleRpm`, `redlineRpm` (lus aussi par l’audio et le tableau de bord : `audio` n’a pas de champ de régime) et `torqueCurve`. Les points `[tr/min, N·m]` suivent un régime strictement croissant, avec un couple positif ou nul. Les blocs `dynamics`, `limiter`, `turbo` et `cylinders` détaillent la réponse du moteur (voir « Moteur, embrayage et boîte » et « Cylindres du moteur »).
- **`drivetrain`** : `"fwd"` pour la traction (avant), `"rwd"` pour la propulsion (arrière), `"awd"` pour quatre roues motrices. Défaut : `"awd"`.
- **`gearbox`** : `forwardRatios` dans l’ordre des rapports, `reverseRatio` et `finalDriveRatio`, tous positifs. Le rapport final peut inclure la réduction fixe de la boîte de transfert. `inputInertiaKgM2` règle l’inertie ramenée à l’arbre d’entrée de boîte (kg·m², ]0, 2]) et `efficiency` le rendement (0,5 à 1). Les blocs `clutch`, `converter`, `shiftDynamics` et le champ `torqueConverterStallRpm` sont décrits dans « Moteur, embrayage et boîte », `driveshafts` dans « Arbres de transmission ».
- **`gearbox.shiftSchedule`** : Tableau facultatif de la boîte automatique : s’il est présent, une entrée exactement par paire de rapports successifs. Les seuils de montée `lightUpshiftKph`, `fullUpshiftKph` et de descente `coastDownshiftKph`, `fullDownshiftKph` sont en km/h, avec `0 < coastDownshiftKph < lightUpshiftKph ≤ fullUpshiftKph` et `coastDownshiftKph ≤ fullDownshiftKph < fullUpshiftKph`. Un intervalle entre montée et descente stabilise la loi à charge constante.

#### Suspension

- **`suspension`**
  - `travelMeters` pour le débattement, `springRateNPerMeter` pour la raideur par roue et `dampingNsPerMeter` pour l’amortissement. `hydraulicDampers` règle la compression lente et rapide, la détente et les butées. Les blocs `front` et `rear` peuvent redéfinir ces réglages et ajouter `antiRollRateNPerMeter`. Un bloc hydraulique d’essieu remplace tout le bloc commun. Clés de `hydraulicDampers` : `slowCompressionNsPerMeter`, `fastCompressionNsPerMeter`, `reboundNsPerMeter` (tous > 0 pour remplacer `dampingNsPerMeter`), `reboundFastNsPerMeter` et `kneeSpeedMetersPerSecond` (loi à quatre pentes : pentes lentes sous la vitesse de genou, rapides au-delà, effort continu ; absentes, loi historique), `bumpStopEngagementTravelFraction`, `bumpStopForceN` et `bumpStopExponent` (butée de compression progressive sur la course totale ; avec `kinematics`, ces valeurs et la vitesse sont celles du combiné). Les quatre voitures livrées portent la loi à quatre pentes sur chaque essieu (genou 0,05 m/s, compression rapide 40 % de la lente, détente 1,4 fois la compression, détente rapide 45 % de la détente lente) et une butée engagée à 90 % de la course, exposant 3 ; le calcul est dans leur `SPECIFICATIONS.md` (estimations).
  - `heaveSpring` (par essieu, facultatif, exige `kinematics`) : troisième ressort sur la moyenne des deux débattements, nul en roulis. `rateNPerMeter` (N/m, total d’essieu par mètre de débattement moyen, à la roue), `dampingNsPerMeter` (≥ 0) et `gapMeters` (0 à 0,5 m, débattement moyen depuis la détente complète sous lequel il est libre ; 0 = toujours engagé). Refusé sans `kinematics`. Aucune voiture livrée ne l’utilise : à raideurs de pompage et de roulis conservées, il n’apporte rien de linéaire ; il sert aux réglages.
  - `damperFriction` (par essieu, facultatif) : frottement sec des amortisseurs et articulations, loi de Dahl à un état par roue, intégration exacte. `forceN` (N, 0 exclu à 5 000, effort de glissement à l'amortisseur, à la roue sans `kinematics`) et `preSlidingMeters` (m, 0,00001 à 0,01 : déplacement de l'amortisseur sur lequel l'effort monte à environ 63 %). Absent : aucun frottement, mêmes bits. Estimations : 80 / 70 N (GT3 R, AMG GT3), 90 / 80 N (Cup), 0,3 mm.
  - `kinematics` (par essieu, `type` `doubleWishbone` par défaut) fait suivre à la roue la cinématique calculée à partir des points d’ancrage du côté gauche, en mètres, dans le repère géométrique du véhicule (ISO 8855, origine au milieu des essieux, au sol) à la hauteur de caisse statique. Points : `upperInner` et `lowerInner` (deux pivots chacun, `[[x, y, z], [x, y, z]]`), `upperOuter`, `lowerOuter`, `tieRodInner`, `tieRodOuter`, `wheelCenter` (à moins de 5 cm de la demi-voie), `springInner`, `springOuter`, `antiRollOuter`, et `wheelAxis` facultatif (axe de roue vers l’extérieur, qui porte le carrossage et le pincement statiques ; défaut `[0, 1, 0]`).
  - Avec `kinematics`, les raideurs et amortissements de l’essieu sont ceux du combiné et de la barre, et le bloc exige `unsprungWheel`. À l’avant avec `physics.steering`, la crémaillère pilote la direction : `rackTravelPerSteeringRadian` et `rackTravelLimitMeters` (> 0, au plus 0,3 m) sont requis, la géométrie de pivot et `ackermannFraction` restent à leur défaut. Le couple au volant est le travail virtuel sur la course de crémaillère.
  - Les trois véhicules livrés portent un bloc `kinematics` sur les deux essieux (points dans leur `SPECIFICATIONS.md`). [Cinématique](../../src/RacingGame.Physics/README.md#cinématique-de-suspension)
- **`suspension.unsprungWheel`** : Bloc facultatif commun aux deux essieux, redéfinissable dans `suspension.front` et `suspension.rear`. Il renseigne la masse non suspendue **par roue** `massKg`, la raideur radiale `tireRateNPerMeter` et l’amortissement radial `tireDampingNsPerMeter`. Renseigner les deux essieux pour activer le déplacement indépendant des roues.

#### Pneus

- **`tires`** : `longitudinalGrip`, `lateralGrip` et `rollingResistance` définissent la réponse de base. `contactPatchHalfLengthMeters` et `contactPatchHalfWidthMeters` règlent les sondes autour du point d’appui : chaque demi-dimension doit être inférieure au rayon de roue, et deux zéros donnent un contact ponctuel. `widthMeters` est la largeur totale de section générique ; quand `tires.frontModel` ou `tires.rearModel` existe, sa propre `widthMeters` détermine la largeur géométrique de l’essieu. Sans largeur, le repli est 0,64 fois le rayon.
- **Constantes du solveur** : quatre réglages facultatifs de `tires`, strictement positifs et finis, remplacent des constantes du solveur. Détail dans [PHYSICS.md](../../docs/PHYSICS.md#constantes-de-pneu-du-manifeste).
  - `wheelInertiaKgM2` (kg·m², 1,35) : inertie de roue du solveur (différentiels, arbre de boîte, régularisation du glissement, adhérence statique).
  - `staticStiffness` (95) : raideur de l’empreinte à l’arrêt par unité de charge.
  - `staticVelocityDamping` (0,85) : amortissement de cette empreinte.
  - `longitudinalSlipStiffness` (5,2) : raideur longitudinale des profils de surface sans valeur propre.
- **`tires.frontModel`, `tires.rearModel`** : réglages estimés par essieu, des valeurs de simulation et jamais des spécifications constructeur ([modèle de pneus et ses sources](../../docs/tire-model.md)).
  - Champs généraux : `widthMeters`, `massKg`, `inertiaKgM2`, `carcassStiffnessNPerM`, `heatCapacityJPerC`, `carcassTimeSeconds`, `nominalPressureBar`, `optimalMinC` et `optimalMaxC` (fenêtre de température), `coldGripFloor` (plancher de grip à froid ; 0,83 avant et 0,85 arrière sur les trois GT3, estimations) et `coldGripCurveExponent` (0 ou 1 = montée linéaire entre 20 °C et `optimalMinC`, 1 à 4 = courbe lisse à pente nulle à l'entrée de la fenêtre ; 0 par défaut, 1,5 sur les GT3), `hotGripLoss`, `wearRate` et `wearGripLoss`.
  - `nominalLoadNewtons` (N, 500 à 15 000, facultatif) : référence de la sensibilité à la charge ; absent, un quart du poids du véhicule.
  - Plat de pneu, facultatif, à 0 par défaut : `flatSpotDepthMmPerMJ` (mm/MJ, 0 à 50) est la profondeur creusée par mégajoule de glissement sur une même portion de bande. `flatSpotMaxDepthMm` (mm, 0 ou 0,2 à 8) est obligatoire si le taux est > 0. Le solveur creuse le plat sur la roue qui glisse et le plat réduit la déflexion une fois par tour : [Plats](../../docs/tire-model.md#plats).
  - Carrossage, facultatif, tous à 0 par défaut (sans effet) :
    - `staticCamberRadians` (rad, −0,2 à 0,2, positif = haut vers l’extérieur) : carrossage d’une roue sans carrossage de direction, c’est-à-dire l’arrière.
    - `camberThrustPerRad`, `camberGripOptimumRadians` et `camberGripLossPerRad2` sont retirés (plan 120) : la poussée, l'optimum et la courbure de μ se saisissent dans `physicsModel.front|rear` (`camberThrustPerRad`, `camberOptimumRad`, `camberCurvaturePerRad2`), μ(γ) = μ (1 − k (γ − γopt)²). Les anciennes clés sont refusées au chargement.
    - `camberLoadShiftPerRad` (rad⁻¹, 0 à 15) : charge déplacée vers la bande intérieure pour l’échauffement et l’usure.
  - Carcasse transitoire, facultative, à 0 par défaut (sans effet) :
    - `longitudinalRelaxationLengthMeters` (m, 0 à 1) : longueur de relaxation longitudinale (valeurs réelles de 0,05 à 0,3).
    - `carcassLateralDampingRatio` (ζ, 0 ou 0,2 à 3) : carcasse latérale en ressort-amortisseur à la place du filtre du 1er ordre.
  - `offTrackGrip` : `grass`, `gravel`, `sand`, `dirt`, `curb` multiplient le coefficient de la surface (sans unité, 0,5 à 1,5 ; omis, 1). La Mercedes reprend les valeurs de la GT3 R (estimations).
  - `thermal` : modèle thermique à trois nœuds (surface, masse, air intérieur), facultatif ; absent, la chauffe reste à un nœud. Ses 12 champs sont obligatoires : `surfaceHeatCapacityJPerC` (J/°C, 300 à 4 000, 24 cellules), `gasHeatCapacityJPerC` (10 à 200), `hysteresisLossFraction` (0 à 0,6), `surfaceToBulkWPerC` (W/°C, 20 à 2 000), `bulkToGasWPerC` (1 à 200), `gasToAirWPerC` (0 à 100), `surfaceAirWPerC` (0 à 200) et `surfaceAirWPerCPerMps` (0 à 10), `bulkAirWPerC` (0 à 100) et `bulkAirWPerCPerMps` (0 à 5), `roadWPerC` (0 à 2 000), `coldPressureBar` (bar, 0,8 à 3). La capacité de la masse, `heatCapacityJPerC` − `surfaceHeatCapacityJPerC`, doit valoir au moins 1 000 J/°C. Quatre clés facultatives, lues par le mode de calcul nouveau seulement (jante, G_j du contrat C5 ; absentes, estimations de simulation) : `rimHeatCapacityJPerC` (J/°C, 500 à 30 000, défaut 6 000), `carcassToRimWPerC` (W/°C, 0,1 à 200, défaut 6), `rimAirWPerC` (0 à 200, défaut 5) et `rimAirWPerCPerMps` (0 à 10, défaut 0,4). Dans ce mode, le gaz n'échange qu'avec la carcasse : `gasToAirWPerC` n'y est pas lue, la voie vers l'air passe par la jante.

#### Surfaces et adhérence

- **`surfaces`**
  - Les profils `tarmacDry` et `tarmacWet` règlent l’adhérence sur l’asphalte ; les sols hors piste utilisent le catalogue global [surfaces.json](../surfaces/surfaces.json). Les efforts suivent un modèle à brosses : [Modèle](../../src/RacingGame.Physics/README.md#forces-des-pneus).
  - `longitudinalGrip` et `lateralGrip` : coefficients de frottement de pic. `peakSlipAngleDegrees` (°) : angle où toute l’empreinte glisse.
  - `loadSensitivity` (de 0 inclus à 1 exclu) : variation du coefficient d’adhérence avec la charge. `lateralRelaxationLengthMeters` (m) : retard d’établissement de la force latérale à charge nominale. Ces deux paramètres valent zéro par défaut.
  - `brakeSlip.peakSlipRatio` et `tractionSlip.peakSlipRatio` : glissements longitudinaux équivalents ; `lockedGripFraction` et `spinningGripFraction` : fractions conservées à roue bloquée ou en patinage.
  - `lateralSlidingGripFraction` (0 à 1, 0,7 par défaut) : fraction latérale conservée en glisse rapide. `slidingVelocityScaleMps` (m/s, 4 par défaut) : baisse du frottement avec la vitesse de glissement excédentaire.
  - La chasse pneumatique n'est plus une donnée : elle émerge de la brosse discrétisée ; `pneumaticTrail` est refusé au chargement.
- **`physics.tires.compound`** : Bloc facultatif, par essieu : `front` (obligatoire) et `rear` (par défaut le même). Porte le caoutchouc : `longitudinalGrip`, `lateralGrip`, `peakSlipAngleDegrees` (obligatoires, > 0), `loadSensitivity`, `lateralRelaxationLengthMeters`, `staticGripMultiplier`, `lateralSlidingGripFraction`, `slidingVelocityScaleMps`, `rollingResistance` (traînée), `brakeSlip`, `tractionSlip` (mêmes unités et défauts que sous `surfaces`). Un profil de surface qui renseigne `longitudinalGripMultiplier` ou `lateralGripMultiplier` (> 0, sans `longitudinalGrip` ni `lateralGrip` absolus) hérite du composé de chaque essieu : grip = composé × multiplicateur, `rollingResistanceMultiplier` (1 par défaut) mettant la traînée à l’échelle ; tout autre champ de la surface (valeur 0 explicite comprise) prime sur le composé (gravier, eau, glisse propre). Sans `compound`, ou pour une surface sans multiplicateur, les coefficients absolus de la surface s’appliquent.
- **`physics.tires.compounds`** : Bloc facultatif pour déclarer plusieurs composés par voiture. Sans bloc, `compound` et `surfaces` forment un composé unique `slick`. Les GT3 et la Cup déclarent `slick` et `wet`. L’IndyCar Road ajoute `alternate` à ces deux montes. [Paramètres des GT3 et de la Cup](../../docs/tire-model.md#composés--slick-et-pneu-pluie) · [Paramètres Firestone de l’IndyCar](indycar_2026_road/SPECIFICATIONS.md#montes-firestone-firehawk)
  - `default` : nom du composé de départ (le premier de la liste par défaut). `list` : entrées `{ name, label, compound, surfaces, treadDepthMm, evacuationMm, modelOverrides, frontModelOverrides, rearModelOverrides, squeal }`.
  - `compound` et `surfaces` ont la forme de `physics.tires.compound` et `physics.surfaces`, qu’ils remplacent : avec `compounds`, ces deux clés de premier niveau sont refusées.
  - `treadDepthMm` (mm, 0 pour un slick) et `evacuationMm` (mm, de 0 à `treadDepthMm`) règlent l’aquaplanage.
  - `modelOverrides` ne remplace que les champs cités de `frontModel` et `rearModel` (fenêtre `optimalMinC`/`optimalMaxC`, `hotGripLoss`, `wearRate`, `heatCapacityJPerC`…), pour les deux essieux ; un champ inconnu est refusé. `frontModelOverrides` et `rearModelOverrides` font de même pour un seul essieu, après lui. Dans les trois, `thermal` ne remplace que les champs cités du bloc.
  - `squeal` (facultatif) : seuils de crissement de la gomme, décrits dans [Crissement des pneus](../../src/RacingGame.Audio/README.md#crissement-des-pneus). `onsetSaturation` (0,2 à 5) et `fullSaturation` (au-dessus, 10 au plus) ; `onsetSlideSpeedMps` (m/s, 0 à 20) et `fullSlideSpeedMps` (au-dessus, 60 au plus). Un champ absent garde son défaut.
  - Le composé se choisit à la création (`ToVehicleSpecs(tireCompound:)`, `StageSetup.TireCompound`) ; un nom inconnu est une erreur.
- **`surfaces.<profil>.brakeSlip`** : Bloc facultatif. `peakSlipRatio` règle le glissement au pic et `lockedGripFraction` la part d’adhérence longitudinale à roue bloquée. Les deux valeurs sont strictement positives et au plus égales à 1. Sans bloc, la courbe longitudinale de base du solveur s’applique.
- **`surfaces.<profil>.tractionSlip`** : `tractionSlip` (facultatif) donne le glissement de motricité au pic `peakSlipRatio` et la part d’adhérence en patinage `spinningGripFraction`.
- **`surfaces.<profil>.staticGripMultiplier`** : Coefficient de 1 à 2 qui multiplie la limite d’adhérence à très basse vitesse. Une valeur absente ou égale à 0 désactive la contribution statique sur cette surface.

#### Carrosserie et contact

- **`chassisCollisionSpheres`** : **Obligatoire** : de 1 à 12 sphères de caisse. Chaque volume définit `centerMeters` dans l’ordre `[x, y, z]` et `radiusMeters`, et peut porter `damageZone` (zone de carrosserie du modèle de dégâts ; absente, elle se déduit du centre : [Zones](../../docs/degats.md#zones)). La section `physics.damage` est décrite dans [dégâts](../../docs/degats.md#section-physicsdamage-du-manifeste). Les valeurs par défaut de `friction` et `restitution` sont respectivement 0,45 et 0,04. Caler les volumes sur le soubassement, les pare-chocs, les flancs et les bords du toit. Vérifier la garde au sol après affaissement statique et la hauteur d’appui sur le toit. Avec `chassisGroundProbes`, les sphères ne servent plus qu’aux obstacles.
- **`chassisGroundProbes`** : Facultatif. Points de carrosserie qui remplacent les sphères pour le contact avec le sol : `pointsMeters` (1 à 128 points `[x, y, z]`, même repère que les sphères), `friction` (0,45 par défaut) et `restitution` (0,04 par défaut). Un point touche lorsqu’il passe sous la hauteur locale du terrain. Les points se déduisent de la géométrie du GLB, voir [Sondes de carrosserie](#sondes-de-carrosserie).

#### Différentiels

- **`differentials`** : Réglages facultatifs pour `front`, `rear` et `center`. Modèle : [Transmission](../../src/RacingGame.Physics/README.md#transmission).
  - `preloadNm` (N·m) : pour un différentiel d’essieu, limite le couple de verrouillage disponible même au point mort ; le différentiel central actif applique aussi une précharge.
  - `accelerationLockPercent` et `decelerationLockPercent` : pourcentages de verrouillage qui ajoutent un effet quand le couple transmis augmente.
  - `throttleSensitivity`, `brakeSensitivity`, `steeringSensitivity` et `axleSpeedDifferenceSensitivity` : sensibilités du verrouillage actif.
  - `viscousCouplingNmPerRadPerSec` : active le couplage visqueux du différentiel central : il transmet `c·Δω` quel que soit le couple d’entrée (sans plafond), seule la limite anti-inversion du pas le borne.
  - Constantes de verrouillage, facultatives, défauts égaux aux valeurs historiques : `clutchRampLockFraction` (0 à 1, défaut 0,3) fraction du couple d’essieu verrouillée par la rampe de l’embrayage sans `rampLsd` ; le couple de blocage (gauche moins droite) vaut la précharge plus ce terme, à raison de la moitié par côté, comme pour `rampLsd` ; `centerLockFraction` (0 à 1, défaut 0,25), `centerSpeedGain` (par rad/s, 0 à 1, défaut 0,03) et `centerSpeedCorrectionMax` (0 à 1, défaut 0,2) pour le différentiel central.
  - `handbrakeDisengageThreshold` (centre) : voir « Repère et frein à main ».
  - `rampLsd` (`front` et `rear` seulement, refusé au centre) : autobloquant à rampes, exclusif de `preloadNm`, des deux pourcentages de verrouillage et de `axleSpeedDifferenceSensitivity` sur le même essieu. Champs : `preloadNm` (N·m, ≥ 0), `powerRampDeg` et `coastRampDeg` (°, 10 à 89), `frictionFaces` (1 à 20), `frictionCoefficient` (0,01 à 0,3), `frictionRadiusMeters` et `rampRadiusMeters` (m, 0,01 à 0,2). Les trois voitures livrées en déclarent un.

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
| `engine.turbo` | `displacementLiters` est la cylindrée (L, 0 à 15). Pression absolue maximale en bar (`maximumBoostAbsoluteBar`, 0 ou 1 à 6), plage de montée en pression (`boostStartRpm` < `fullBoostRpm` ≤ rupteur, ou deux zéros), constantes de montée et de chute en secondes (`turboSpoolTimeSeconds`, `boostFallTimeSeconds`, 0 à 10) et plafond de puissance en kW (`maximumPowerKw`, 0 à 2 500). Pour une voiture bridée, `restrictorDiameterMm` (0 à 120) décrit la bride, `restrictorStartRpm` et `restrictorLossAtRedline` (< 0,65) calibrent sa restriction à haut régime. Le sous-bloc facultatif `tuning` règle `restrictorReferenceDiameterMm` (mm, défaut 34, diamètre pour lequel la perte est donnée), `restrictorLossCeiling` (0 à 1, défaut 0,65), `restrictorOnsetFullBoostRatio` (défaut 1,35, début de la restriction en multiple du régime de pleine pression sans `restrictorStartRpm`) et `boostLoadExponent` (défaut 0,75, exposant de la charge dans la demande de pression). `antiLagEnabled`, `antiLagBoostRetentionPercent` et `antiLagEngineBrakingScale` règlent la disponibilité de l’anti-lag, la fraction de surpression retenue et le facteur de frein moteur à la levée (fractions de 0 à 1, malgré le mot « Percent »). `shiftIgnitionCutSeconds` (s, 0 à 1) est la coupure d’allumage au passage de rapport. |
| `gearbox.clutch` | `bitePedalPosition` est la valeur du début de prise avec `0` pour une pédale relâchée et `1` pour une pédale enfoncée. `engagementExponent` règle la progressivité après ce point. `staticCapacityNm` est le couple de verrouillage à froid et à pédale relâchée. `dynamicCapacityRatio` est la fraction disponible en patinage. `heatCapacityJPerC` et `coolingTimeSeconds` définissent l’échauffement par joule dissipé et le refroidissement. `fadeStartC` et `fadeFullC` bornent la baisse de capacité jusqu’à `minimumCapacityScale`. Les aides au départ utilisent les constantes `assistEngageSeconds`, `assistReleaseSeconds`, la marge `assistIdleMarginRpm` et la cible de départ `assistLaunchRpm`. |
| `gearbox.converter` | Le champ `torqueConverterStallRpm` du bloc `gearbox` active le convertisseur (calage de référence, strictement entre le ralenti et le rupteur ; le bloc `converter` exige une valeur positive). `stallTorqueRatio` donne la multiplication à turbine immobile. `couplingSpeedRatio` fixe la transition vers un rapport de couple unitaire. `overrunCouplingNmPerRadPerSec` règle l’entraînement du moteur par la turbine. `lockupGear` (au plus le nombre de rapports avant), `lockupEnterKph`, `lockupExitKph`, `lockupThrottle` et `unlockThrottle` bornent le verrouillage par rapport, vitesse et charge. `lockupSeconds`, `unlockSeconds` et `lockupCapacityNm` donnent ses constantes et sa capacité de couple. |
| `gearbox.shiftDynamics` | `kind` choisit une boîte `synchronized` (H synchronisée), `dog` (séquentielle à crabots) ou `planetary` (automatique à trains épicycloïdaux ; `planetary` si et seulement si `torqueConverterStallRpm` est positif). `torqueReductionSeconds`, `synchronizationSeconds`, `engagementSeconds` et `torqueRecoverySeconds` règlent les phases en secondes. `manualMatchToleranceRpm` donne la tolérance du contrôle d’accord de régime. `blipThrottle` règle le coup de gaz, avec `0` pour le désactiver. Le sous-bloc facultatif `tuning` porte les constantes de pilotage, défauts égaux aux valeurs historiques : `recoveryExcessOnsetRpm` (tr/min, 0 à 5 000, défaut 180), `recoveryExcessSpanRpm` (tr/min, défaut 720) et `recoveryExcessReduction` (0 à 1, défaut 0,84) pour la limitation de la remontée du couple quand le régime dépasse celui de l’arbre ; `recoveryExcessTimeoutSeconds` (s, 0 à 2, défaut 0,33) ; `blipSettleSeconds` (s, 0 à 2, défaut 0,10), `blipTargetMarginRpm` (défaut 80) et `blipSpanRpm` (défaut 600) pour le coup de gaz ; `matchToleranceBaseRpm` (défaut 200) et `matchToleranceFraction` (défaut 0,13) pour la tolérance d’accord ; `synchronizerTorqueLimitNm` (N·m, défaut 70). |

Ces blocs sont facultatifs : absents, le solveur applique ses réglages de repli, dont la famille de boîte déduite de `torqueConverterStallRpm` (planétaire s’il est positif) ou de `engine.turbo.shiftIgnitionCutSeconds` (à crabots si elle est positive, sinon synchronisée). Voir les contrats pour les valeurs par défaut et le chargeur pour les contrôles de cohérence. [Paramètres moteur et transmission](../../src/RacingGame.Physics/Contracts) · [Chargeur](../../src/RacingGame.Physics/Configuration/VehicleConfigLoader.cs)

### Systèmes optionnels de la voiture (`physics`)

Chaque section est facultative. Sans elle, le système est absent : le signal et la fonction sont absents et les signaux correspondants du tableau de bord sont indisponibles.

- **`pitLimiter`**
  - *Champ (unité, défaut)* : `speedLimitKph` (km/h, 60, de plus de 5 à 400), `fadeBandMps` (m/s, 2, 0,2 à 20), `releaseSeconds` (s, 0,6, 0,05 à 5)
  - *Rôle* : Limiteur de vitesse de stand, actionné par l’action bindable **Limiteur de vitesse de stand · basculer**. Le plafond de papillon passe linéairement de 1 à 0 sur la bande `fadeBandMps` sous la consigne, tombe en 80 ms et revient à 1 en `releaseSeconds` à la désactivation : la vitesse se stabilise légèrement sous la consigne, sans oscillation ni pic de couple. Une spéciale peut remplacer la consigne avec `pitLimitKph` dans son `stage.json`.
- **`fuel`**
  - *Champ (unité, défaut)* : `capacityKg` (kg, obligatoire, > 0), `specificConsumptionGPerKwh` (g/kWh, 275, de plus de 50 à 2 000), `idleFlowGramsPerSecond` (g/s, 0,4, 0 à 50), `overrunCut` (booléen, vrai), `lowFuelKg` (kg, 6, 0 à 1 000) ou `lowFuelLiters` (L, 0 à 1 000), `densityKgPerLiter` (0,745, de plus de 0,3 à 2)
  - *Rôle* : Débit = consommation spécifique × puissance de combustion, avec un plancher au ralenti ; nul moteur arrêté et en coupure d’injection en décélération (papillon fermé au-dessus de 1,25 fois le ralenti).
    - **Charge de départ** : la masse du composant `fuel` de `massComponents` (demi-plein par défaut), ou la charge choisie au menu. Le reset la remet.
    - **Panne sèche** : à 0 kg le moteur s’arrête (cause de coupure `FuelStarvation`) et ne redémarre ni au démarreur ni entraîné par les roues.
    - **Masse variable** : la masse, le centre de gravité et l’inertie suivent le niveau par paliers de 0,25 kg, sans à-coup (le milieu des essieux reste fixe dans le monde). Le modèle visuel suit le centre de masse courant.
    - Le niveau est publié (`fuelKg`, `fuelFraction`, `lowFuel`) et affiché en litres sur le HUD. Sans section `fuel`, l’essence n’est pas simulée et un composant `fuel` éventuel est une masse fixe.
- **`engineThermal`**
  - *Champ (unité, défaut)* : `ambientC` (°C, −50 à 60 ; absent, le défaut de `EnvironmentConfig`, 20), `initialWaterC` (85), `initialOilC` (85), `thermostatC` (88, de plus de 40 à 130), `thermostatRangeC` (6, de plus de 0 à 40), `closedThermostatFlow` (0,12, 0 à 1), `waterCapacityJPerC` (60 000), `waterHeatFraction` (0,34, 0 à 1), `baseHeatWatts` (5 000), `waterCoolingBaseWPerC` (450), `waterCoolingAirWPerCPerMps` (42), `oilCapacityJPerC` (18 000), `oilHeatFraction` (0,05, 0 à 1), `oilWaterCouplingWPerC` (250), `oilCoolingBaseWPerC` (35), `oilCoolingAirWPerCPerMps` (7), `waterAlarmC` (112, au-dessus de `thermostatC`), `oilAlarmC` (145, au-dessus de 60). Les capacités doivent dépasser 1 000 J/°C et les autres puissances sont positives ou nulles.
  - *Rôle* : Modèle de premier ordre : l’eau chauffe selon la puissance, se refroidit selon l’écart à l’ambiante, la vitesse de l’air et le thermostat ; l’huile suit l’eau et chauffe selon la puissance. Alimente `waterTempC`, `oilTempC` et `engineAlarm`. Sans effet sur la puissance.
- **`upshift`**
  - *Champ (unité, défaut)* : `enabled` (vrai), `marginRpm` (tr/min, 0, 0 à 3 000), `overrides` (`{ "1": 8800 }`, tr/min par rapport, clés de 1 au nombre de rapports, valeurs de plus de 500 à 30 000)
  - *Rôle* : Point de passage publié par `upshiftRpm`. Calculé par rapport : régime où la poussée à la roue du rapport N devient inférieure à celle du rapport N+1 au même régime de roue, limité au début de limitation (`softRpm`) ; le dernier rapport reçoit cette limite. `marginRpm` est retranché de chaque point calculé.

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

Bornes : `frequencyHz` et `fastFrequencyHz` dans ]0, 30] Hz, `minHoldSeconds` de 0 à 10 s, `durationSeconds` de plus de 0 à 10 s. Les clignotements suivent le temps réel (`Time.GetTicksUsec`), pas le nombre d’images ni le pas de simulation. Les interventions ABS, TC et limiteur sont mémorisées 0,12 s par le solveur pour qu’une image entre deux pas ne les manque pas ; `minHoldSeconds` prolonge ensuite le voyant.

**Registre des signaux** (booléens : 0 ou 1 ; un signal non fourni est indisponible, donc LED éteinte)

| Signal | Source | Disponible si |
|---|---|---|
| `engineRunning`, `rpm`, `gear`, `speedKph`, `tireTempMaxC`, `tirePressureMaxBar`, `brakeTempMaxC` | solveur | toujours |
| `revLimiter` | limiteur de régime | toujours |
| `rainLight` | commande du feu de pluie | toujours (suit la commande, y compris sans `visual.rainLight`) |
| `absActive` / `tcActive` | `driverAids.abs` / `driverAids.tractionControl` | l’aide est configurée |
| `pitLimiter`, `pitSpeeding` (vitesse au-dessus de la consigne) | `pitLimiter` | section présente |
| `upshiftRpm` | `upshift` | courbe de couple et rapports présents (rapport avant engagé, sinon dernier rapport) |
| `fuelFraction`, `fuelKg`, `lowFuel` | `fuel` | section présente |
| `waterTempC`, `oilTempC`, `engineAlarm` | `engineThermal` | section présente |
| `absLevel`, `tcLevel`, `brakeBiasFrontPercent`, `throttleShape`, `engineMap` | `physics.cockpit` (niveau d’ABS ou de TC, 0 si coupé ; part avant du freinage en % ; niveau de cartographie de pédale, 0 = linéaire ; numéro de cartographie moteur à partir de 1) | la sous-section correspondante est présente |
| `engineDamage01`, `damageWarning` | `physics.damage` | mode de dégâts autre que `Off` (`engineDamage01` : 0 intact, 1 moteur cassé ; `damageWarning` : 1 si une pièce est détachée, une roue cassée, un pneu qui fuit ou `engineDamage01` > 0,2) |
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

Le scénario `tableau de bord : logique des LED…` valide aussi une configuration fictive (barre linéaire de 10 LED, pas de barre de delta) : aucun code propre à un modèle n’est nécessaire.

### Réglages du cockpit (`physics.cockpit`)

Section optionnelle de `physics`. Chaque sous-section rend réglable un système existant ; une sous-section absente le laisse fixe (les signaux `absLevel`, `tcLevel`, `brakeBiasFrontPercent` et `engineMap` sont alors indisponibles et le choix du pilote est ignoré). Au niveau, à la répartition et à la cartographie par défaut, la voiture se comporte exactement comme sans section.

| Champ | Rôle, unité, défaut |
|---|---|
| `abs`, `tractionControl` : `levels` | Nombre de niveaux, 1 à 32 ; 12. Le niveau 0 coupe l’aide. Requiert `driverAids.abs` ou `driverAids.tractionControl`. |
| `…` : `defaultLevel` | Niveau initial, 0 à `levels` ; 6. À ce niveau, les échelles valent 1. |
| `…` : `slipScaleAtLowest`, `slipScaleAtHighest` | Multiplicateur du glissement cible au niveau 1 et au niveau maximal ; 1,8 et 0,6. Interpolation linéaire de part et d’autre du niveau par défaut. |
| `…` : `rateScaleAtLowest`, `rateScaleAtHighest` | Multiplicateur de la vitesse de relâchement (ABS) ou de coupure (TC) au niveau 1 et au niveau maximal ; 0,5 et 1,5. |
| `throttleShape` : `levels`, `defaultLevel` | Niveaux de cartographie de pédale, 1 à 32 ; 10. Le niveau 0 est la pédale linéaire (comportement d’une voiture sans la section) ; plus haut, la course de pédale est mélangée à une courbe en S (`3t² − 2t³`), proportionnellement au niveau. Niveau initial `defaultLevel` ; 0. |
| `steeringWeight` | Défaut du poids de la direction du retour de force (0 à 1) ; le joueur le règle par voiture. Absent : `NominalGain` du profil de commandes. |
| `brakeBias` : `minimumOffsetPercent`, `maximumOffsetPercent`, `stepPercent` | Décalage de la part avant du couple de freinage, en points, autour de `frontBrakeTorqueNm / (front + rear)` ; −6 (de −30 à 0), +6 (de 0 à 30) et pas de 0,5. Le couple total est conservé. |
| `engineMaps[]` : `name`, `torqueScale`, `throttleExponentScale`, `fuelFlowScale` | Nom (12 caractères), multiplicateurs du couple net (de plus de 0,2 à 1,5), de l’exposant d’ouverture du papillon (au-dessus de 1, pédale adoucie) et du débit de carburant ; 1 chacun. 1 à 8 cartographies. Une seule cartographie est fixe : les actions de changement la signalent comme non réglable, et le signal `engineMap` publie son numéro (1). |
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

### Écran du tableau de bord (`dashboardDisplay`, `lapTimerDisplay`)

Sections optionnelles **à la racine** de `vehicle.json`, même schéma (`$defs/dashboardScreen`) : `dashboardDisplay` est l’écran principal (pages défilées par le pilote, notifications), `lapTimerDisplay` un second écran (par exemple l’afficheur de chrono). Le jeu dessine l’écran dans un `SubViewport` et l’applique, avec un matériau sans éclairage, aux maillages situés sous `node`. Sans section, la texture du modèle est conservée.

**Tout l’écran est décrit ici** : aucune mise en page n’est codée, aucun code n’est propre à une voiture. L’hôte évalue textes, couleurs, fractions et visibilité ; chaque client dessine les primitives telles quelles. Schéma complet, catalogue des sources et spécification des primitives : [docs/ARCHITECTURE.md, « Écrans de bord »](../../docs/ARCHITECTURE.md#écrans-de-bord).

- **`node`** (obligatoire), **`widthPixels`**, **`heightPixels`** (128 à 4096, 64 à 4096 ; 1024 × 512 par défaut), **`uvOrigin`**, **`uvSize`**, **`uvTransposed`** : maillage et rectangle UV qui reçoivent l’image, comme avant. Un nœud introuvable produit un avertissement et laisse le modèle intact.
- **`background`** : couleur du fond ; **`colors`** : palette nommée (`"label": "#9EABBD"`), utilisable partout où une couleur est attendue (`#RRGGBB`, `#RRGGBBAA` ou nom).
- **`fontFile`** : police TrueType de l’écran, relative au paquet ; la police commune est `../../fonts/dashboard.ttf` (`content/fonts/`). Absente ou introuvable : police par défaut du client.
- **`pages`** (obligatoire) : `[{ "id": …, "elements": [ … ] }]`, ids distincts, dans l’ordre de défilement ; **`firstPage`** : page affichée au départ.
- **`layers`** : groupes d’éléments dessinés sur toutes les pages, après la page, tant que `when` est vrai ; `hidesPage` masque la page et les calques précédents (limiteur de stand, moteur coupé).
- **`notice`** : cadre de la notification d’une valeur changée (boîte, couleurs, taille, ligne de base `textY`, `maxLines`, `fade`) ; absent : cadre centré qui s’estompe.
- **Éléments** : `rect`, `text`, `bar`, `arc`, `led`, `image`, `segments` (rangée allumée jusqu’à une fraction, zones de couleur), `pageDots` (un point par page). Position et taille en pixels de l’image (`x`, `y`, `w`, `h`), condition d’affichage `when`, cas `cases` (texte, couleurs ou fraction remplacés quand une condition est vraie).
- **Textes** : modèle avec champs `{source}`, `{source:format}`, `{source*k+o:format}` (format numérique .NET, `int`, `time`, `minutes`, `gear`) ; une source absente remplace le texte, ou son groupe `[ … ]`, par `missing` (« — »).
- **Conditions** : source vraie, disponible, comparée à une valeur ou à une autre source, changée depuis moins de N s, clignotant (`blinkHz`), page affichée, et `all`, `any`, `not`.
- **Animations** : `values` (expressions nommées : `+ - * /`, `min`, `max`, `clamp`, `abs`, `floor`, `lerp`, `step`) et `animations` (valeur qui rejoint sa cible en `durationSeconds` selon `easing`) deviennent des sources de l’écran ; tout élément accepte `transform` (décalage, échelle, rotation, opacité, en expressions), `colorTo` + `colorMix` ; une image accepte une séquence `images` choisie par `frame` (par exemple `clockSeconds * 12`). Plafonds : 64 valeurs, 32 interpolations, 256 caractères par expression (évaluées à chaque image).

Procédure pas à pas pour un nouvel écran : [docs/dashboards-guide.md](../../docs/dashboards-guide.md).

Le chargement refuse un type, une source, une couleur, un modèle de texte ou une page inconnus, en nommant le chemin JSON ; les deux écrans ensemble ont au plus 160 éléments (calques plus la plus grande page). Écrans migrés : gabarit GT3 des deux Porsche (pages `race1`, `race2`, `qual`, calques carburant bas et limiteur), Bosch de la Mercedes-AMG GT3 (`drive`, `tyres`, `timing`, bandeau ABS/TC/MAP/BB), chrono sept segments des GT3 R et AMG (`timer`), écran de la monoplace (`race`, `tyres`, `timing`). Réglages de la Porsche (nœud `DISPLAY_243`, UV) : [SPECIFICATIONS.md](2024_porsche_992_gt3_r/SPECIFICATIONS.md).

### Réglages du garage (`setup`)

Bloc facultatif **à la racine** du manifeste (frère de `physics`) : il déclare les réglages que le joueur peut changer dans la page **Réglages** du launcher. Une clé par réglage, `{ "min", "max", "step" }` dans l'unité du réglage. Un réglage non déclaré, ou dont la voiture n'a pas la donnée physique (colonne « Donnée d'origine »), n'est pas proposé ; une valeur d'origine hors des bornes les élargit (diagnostic). Aucun code propre à une voiture : la table des réglages est `SetupCatalog` (`RacingGame.Physics.Setup`).

Les valeurs choisies ne sont jamais écrites dans le manifeste : réglages nommés par voiture et par circuit dans `vehicle-setups.json` (dossier utilisateur, écriture atomique, versionné), « Origine » étant la voiture du manifeste, non modifiable. Au lancement d'une partie, l'hôte applique le réglage choisi au bloc `physics` **avant** le calcul des `VehicleSpecs` (`VehicleConfigLoader.LoadPackage(flux, réglage)`), comme l'essence, la masse du pilote et le composé. Réglage vide ou égal à l'origine : résultat identique au bit près. Valeur hors bornes : ramenée à la borne, avec un message du journal. L'IA, un rejeu et une course en ligne gardent toujours le réglage d'origine (le serveur ne reçoit ni empreinte ni description du réglage).

| Identifiant (suffixé par l'unité ; `Front` ou `Rear`) | Unité | Donnée d'origine (dans `physics`) |
|---|---|---|
| `tirePressure{Front,Rear}Kpa` | kPa | `tires.{front,rear}Model.thermal.coldPressureBar` (× 100) |
| `spring{Front,Rear}NPerMm` | N/mm | `suspension.{front,rear}.springRateNPerMeter` (÷ 1000) |
| `heaveSpring{Front,Rear}NPerMm` | N/mm | `suspension.{front,rear}.heaveSpring.rateNPerMeter` (bloc posé par le chantier d'amortisseurs) |
| `antiRoll{Front,Rear}NPerMm` | N/mm | `suspension.{front,rear}.antiRollRateNPerMeter` |
| `damperSlowCompression…`, `damperFastCompression…`, `damperSlowRebound…`, `damperFastRebound…` (`{Front,Rear}NsPerMeter`) | N·s/m | `suspension.{front,rear}.hydraulicDampers.{slowCompression,fastCompression,rebound,reboundFast}NsPerMeter` (l'essieu copie le bloc commun avant d'en changer une pente) |
| `camber{Front,Rear}Deg` | ° | axe de roue `suspension.{front,rear}.kinematics.wheelAxis` : carrossage = −asin(z), négatif = haut vers l'intérieur |
| `toe{Front,Rear}Deg` | ° | même axe : pincement = atan2(x, y), positif = convergent ; l'axe est reconstruit à partir du carrossage et du pincement |
| `rideHeight{Front,Rear}Mm` | mm | `aerodynamics.{front,rear}ReferenceHeightMeters` : décale la hauteur lue par la carte aéro (appui et équilibre) ; la géométrie de suspension et le centre de gravité ne bougent pas, la suspension n'ayant pas de réglage de hauteur |
| `rearWingPercent` | % | `aerodynamics.aeroMap.rearDownforceScale` (× 100, 100 par défaut) ; `dragScale` suit de 0,12 par unité d'écart (estimation) |
| `diffPreloadNm` | N·m | `differentials.rear.rampLsd.preloadNm`, sinon `differentials.rear.preloadNm` |
| `brakeBiasFrontPercent` | % | `frontBrakeTorqueNm` et `rearBrakeTorqueNm` : part avant, couple total conservé ; la répartition en roulant (`physics.cockpit.brakeBias`) s'y ajoute |
| `finalDriveRatio` | | `gearbox.finalDriveRatio` |

Les plages des quatre voitures sont des **estimations** (voir leur `SPECIFICATIONS.md`), sans source publique vérifiée. Contrôle : `python -I tools/content/validate_vehicle_schema.py` (schéma) ; le chargeur refuse un identifiant inconnu, `min` ≥ `max` ou un `step` nul ou plus grand que la plage.

### Audio véhicule (optionnel)

Une voiture avec `pipeEngine` est entièrement synthétisée : aucune banque n'est chargée. Sinon, ou si l'option « Sons de la voiture synthétisés » est désactivée, le son vient de sa **banque FMOD Studio** (moteur, passages, retours de flamme, crissements, vent). Les **vibrations des roues** des vibreurs (`cabinVibration`) s'ajoutent dans les deux cas. Une voiture non synthétisée et sans `bank` n'a pas de son moteur (une ligne dans le journal, aucune erreur), sans `cabinVibration` pas de vibration, et sans bloc `audio` elle est muette. Les champs présents remplacent uniquement leur valeur générique ; un champ absent ou `null` conserve la valeur par défaut, un champ inconnu de `audio` est refusé au chargement (les blocs `cabinVibration` et `wipers` sont lus par leur propre lecteur : `wipers` refuse un champ inconnu, `cabinVibration` l’ignore). Le lecteur rejette les chemins absolus (`:`), les antislashs et les segments vides, `.` ou `..` pour `bank` et `studioMasterBanks`, et les identifiants événement qui ne sont pas des chemins `event:/`.

#### Moteur à tubes (`audio.pipeEngine`)

Bloc optionnel. Présent, la voiture est synthétisée et ce bloc décrit son moteur ; ses conduits se règlent à l'écoute avec [`tools/engine_sound`](../../tools/engine_sound/README.md). Le modèle est le même pour toutes les voitures. Régime, charge, allumages, coupures, transmission et suralimentation viennent de la physique ; ralenti, régime maximal, rapports, pont et couple maximal viennent de `physics`. Le bloc ne décrit que le reste. Champ inconnu : refusé au chargement. Liste et bornes : clé `pipeEngine` de [`vehicle.schema.json`](vehicle.schema.json). Fonctionnement : [Audio](../../src/RacingGame.Audio/README.md#moteur-à-tubes-pipeengine).

| Pour régler | Champs (défaut) | Effet |
|---|---|---|
| Ordre des allumages | `firing` (obligatoire : `angle`, `bank`), `banks` (2) | Autant d'allumages que `physics.engine.cylinders.count`, aux mêmes angles. Le banc choisit l'échappement. |
| Hauteur et grain | `headerMeters` (0,6), `collectorMeters` (1), `tailMeters` (1,2), `chamberMeters` (0,42), `intakeMeters` (0,35) | Longueurs en m : un tube plus long sonne plus grave. |
| Silencieux | `muffler` (0,5), `chamberGain` (0,5), `valve` (`open`), `valveRpm` (3500) | `muffler` 0 : ligne ouverte. `valve` `auto` : clapet ouvert au-dessus de `valveRpm`, et pendant `valveColdSeconds` (0) après le démarrage. |
| Détonations | `pops` (0,5), `popRate`, `popThump`, `popBang` (0) | `pops` règle leur fréquence, `popBang` ajoute les grosses. |
| Turbo ou compresseur | `induction` (`none`), `boost` (0,8 bar), `whine`, `blowOff` (`vent`), `blowOffLevel` | La pression entendue est celle de la physique ; `boost` est la pleine échelle, plafonnée à 1,2 fois. |
| Pompage du turbo (`blowOff` `flutter`) | `flutterHz` (14), `flutterPitchHz` (650), `flutterPitchEndHz` (130), `flutterHiss` (0,6) | Battements par seconde, leur hauteur, celle du coup sourd et la part d'air. |
| Came haute | `highCamRpm` (0 : aucune) | Régime où le timbre bascule, gaz ouverts. |
| Boîte | `gearWhine` (0), `finalTeeth` (11), `gearWhineInput` (0,3), `inputTeeth` | Au-dessus de 0, `gearWhine` remplace le chant de `carSynth`, en vue intérieure seulement. Une valeur de `inputTeeth` par rapport. |
| Sifflement de la boîte | `gearWhineFinal` (1), `gearWhineSecond` (0,25), `gearWhineBreath` (1), `gearWhineOutside` (0,5) | Niveaux : note du pont, sa seconde note, souffle des dents, part entendue dehors. La hauteur est le régime de l'arbre fois ses dents : `finalTeeth` pour le pont (suit la vitesse), `inputTeeth` pour l'entrée (suit le régime). |
| … selon la vitesse et le couple | `gearWhineFullRps` (68 tr/s de l'arbre de sortie), `gearWhineRise` (3), `gearWhineCeiling` (1,4), `gearWhineFree` (0,03), `gearWhineOverrun` (0,45) | Le niveau monte à la puissance `gearWhineRise` jusqu'à `gearWhineFullRps` (0 : constant), puis jusqu'au plafond. `gearWhineFree` : niveau sans couple, 0,39 à plein couple. `gearWhineOverrun` : effet du couple au lâcher. |
| … timbre | `gearWhineHarmonics` (1), `gearWhineWobble` (1), `gearWhineCase` (1) | Harmoniques (0 : note pure), tremblement (0 : note fixe), résonances du carter. |
| Prise de son (vue intérieure) | `mic` (0,3), `cabin` (0,5), `room` (0,4) | `mic` : 0 près des sorties, 1 près du moteur. `cabin` : résonances de l'habitacle fermé. |
| Couleur d'ensemble | `body` (2,5), `clip` (0,15), `master` (1) | Grave, écrêtage, saturation de la prise de son. Le niveau final est recalé automatiquement : `master` ne règle pas le volume. |
| Dessin du moteur | `bankAngleDeg` (90) | Angle entre les deux bancs, de 0 à 180° (180 : à plat), pour la vue du moteur ; sans effet sur le son. |

Régler d'abord les longueurs et `muffler`, puis la prise de son.

Les valeurs de la Porsche 911 GT3 Cup viennent du préréglage « Porsche 911 GT3 Cup (992) » du site keir.is/revving de @probabletrain. Celles de la GT3 R, de la Mercedes et de l'IndyCar sont des **estimations**. La voix n'a été écoutée en jeu sur aucune voiture.

#### Banque FMOD Studio (`bank`, `studioEvents`)

| Champ | Rôle | Unité / bornes | Défaut |
|---|---|---|---|
| `bank` | Banque Studio 2.04 du véhicule, relative au dossier du package (sans `..`). Absent : pas de son moteur. Chargement non bloquant ; échec ou DLL absente : message au journal, vibrations seules. | chemin | absent |
| `studioMasterBanks` | `Master.strings.bank` puis `Master.bank` (2.04), chargées avant `bank`. Sans Master bank, les événements restent muets. | liste de chemins | absent |
| `studioEvents` | Événement Studio par rôle : `engineExt`, `engineInt`, `limiter`, `gearExt`, `gearInt`, `backfireExt`, `backfireInt`, `transmission`, `skidExt`, `skidInt`, `wind`, `turbo` (voiture suralimentée), `wheel`, `bodywork`, `tractionControlExt`, `tractionControlInt`. Valeur `{guid}` (sans strings bank) ou `event:/chemin`. Un rôle absent reste muet. | objet | absent |
| `studioParameters` | Noms et bornes des paramètres Studio : `rpm` ("rpms"), `throttle` ("throttle"), `state` ("state"), `windSpeed` ("speed"), `drivetrainSpeed` ("drivetrain_speed"), `airPressure` ("air_pressure"), `decay` ("decay"), `rainIntensity` ("rain_intensity") et `tireSpray` ("tire_spray") (0 à 1, réservés à une banque dotée de ces événements : la couche de pluie synthétisée ne les lit pas) ; `engineExtMaxRpm` (tr/min, 20000), `engineIntMaxRpm` (tr/min, 15000), `transmissionMaxKmh` (km/h, 350), `windMaxKmh` (km/h, 500) ; `engineRpmScale` (1) multiplie le régime simulé avant ces bornes, pour caler la plage de régime de la voiture sur celle de l’enregistrement ; `turboFullBoostBar` (bar, 1), `suspensionFullSpeedMps` (m/s, 0,5), `gearUpState` (1) et `gearDownState` (0). Chaque champ absent garde la valeur entre parenthèses (banque Porsche). | objet ; noms non vides, bornes > 0, `engineRpmScale` dans ]0, 2] | absent |
| `studioCabinVibrationGain` | Gain linéaire de la vibration des roues en vue intérieure quand la banque est active. | [1, 8] | 1 |

Les `.bank` se placent dans `<id>/audio/` ; `export-godot.ps1` copie tout `vehicles/*/audio/*` à côté de l’exécutable. Sans `bank`, ou si la banque ne se charge pas, la voiture n'a pas de son moteur (vibrations seules). Banque de la Porsche : [SPECIFICATIONS.md](2024_porsche_992_gt3_r/SPECIFICATIONS.md#audio). Détails des rôles, paramètres et événements non branchés : [architecture audio](../../src/RacingGame.Audio/README.md#fmod-studio-et-manifeste-véhicule).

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

Au-dessus de la moitié de la fréquence de simulation (500 Hz par défaut à 1 000 Hz ; fréquences admises 400, 800, 1 000 et 2 000 Hz, soit 200 Hz à 1 kHz), la source ne contient rien : un bourdonnement de 200 à 400 Hz demande 800 Hz ou plus. `limiterCeiling` doit rester sous 1 : la sortie est bornée à ±1 et écrête au-delà. Un `highPassHz` élevé retire le mouvement de caisse (sous 40 Hz) et ne garde que les chocs. Mesures et justification des valeurs de la Porsche : [SPECIFICATIONS.md](2024_porsche_992_gt3_r/SPECIFICATIONS.md#audio).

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
  "smoothingSeconds": 0.02,
  "minDistanceMeters": 2,
  "maxDistanceMeters": 90
}
```

**`audio.backfire`** (optionnel, `{}` = défauts) : pétarades ajoutées par la couche audio. `minRpmFraction` (part du rupteur, 0,6), `minThrottle` (pédale avant le lever ou pendant le passage, 0,6), `pops` (1 à 12, 3), `intervalSeconds` (0,02 à 0,5 s, 0,09).

Réglages communs (tous optionnels ; défauts 150 · 0,02 · 2 · 80) : `minTireLoadNewtons` [0–2000 N] (charge de roue sous laquelle le crissement se tait ; les seuils du crissement sont dans le bloc `squeal` du composé), `smoothingSeconds` [5 ms–1 s, 20 ms par défaut] (lissage de la charge moteur), `minDistanceMeters` et `maxDistanceMeters` (atténuation de distance des vibrations en vue extérieure, max > min > 0). Ils sont validés au chargement. Les identifiants `engineEvent`, `turboEvent`, `tireEvent`, `shiftEvent` et `backfireEvent` (chemins `event:/…`) sont validés mais aucun code ne les lit : les événements joués sont ceux de `studioEvents`.

## Réglage physique

Convention de masse, sondes de carrosserie, loi de montée, mesures de validation et ralenti. La méthode de calibrage complète est dans [vehicle-calibration.md](../../docs/vehicle-calibration.md).

### Sondes de carrosserie

Les points de `chassisGroundProbes` reprennent la garde de la carrosserie du GLB (hors nœuds de roue et leurs abords) : une grille sous la caisse donne le fond plat, le splitter et le diffuseur, le contour ajoute les extrémités des pare-chocs et les bas de caisse, une grille sur le toit donne les appuis en cas de tonneau. Garder 128 points au plus (en pratique moins de 100). Le GLB montre la voiture posée, alors que le solveur ajoute l’affaissement statique des ressorts et des pneus (40 à 55 mm sur les GT) : relever les points du dessous de cet affaissement quand la garde du modèle est faible, sinon le plancher frotte en virage et au freinage. Vérifier en jeu qu’aucun point ne touche à l’arrêt après affaissement statique.

### Convention de masse

`massComponents` décrit **véhicule vide + pilote + essence + lest** :

- **Composants mécaniques** (tout nom autre que ceux ci-dessous : `chassis`, `engine`, `gearbox`, `gearbox_and_transfer`…) : le véhicule vide, avec ses fluides (huile, eau) mais **sans essence ni pilote**, masses non suspendues comprises.
- **`driver`** (réservé, obligatoire, exactement un) : le pilote équipé. `massKg` vaut 80 kg pour toutes les voitures livrées, `inertiaKgM2` vaut [6, 6, 3] kg·m² et `positionMeters` est le centre de gravité du pilote assis. Quand le modèle a un repère `DriverEye`, cette position vaut l’œil (converti en ISO depuis le milieu des essieux du modèle normalisé) + (−0,15 ; 0 ; −0,50) m ; sinon elle est estimée. Le poids du pilote se choisit au menu, de 40 à 150 kg (80 kg par défaut) : l’inertie propre est alors mise à l’échelle (`inertie × masse / masse du manifeste`), la position ne change pas. Il reste constant en roulant.
- **`fuel`** (réservé, au plus un) : l’essence à la charge par défaut, qui est le **demi-plein** (`fuel.capacityKg / 2`) pour toutes les voitures livrées. `positionMeters` est le centre du réservoir ; `inertiaKgM2` est l’inertie propre à cette charge, mise à l’échelle linéairement (`inertie × charge / charge par défaut`) pour une autre charge. Quand `physics.fuel` est présent, il faut **exactement un** composant `fuel`, `fuel.capacityKg > 0` (capacité du réservoir en kg, sans valeur par défaut) et une masse de `fuel` ne dépassant pas `fuel.capacityKg`. Au menu, un curseur règle la charge de 1 L à la capacité ; avec le poids du pilote, elle fixe la masse, le centre de gravité et l’inertie au départ, et le reset de la spéciale la remet.
- **`ballast`** (facultatif, autant que nécessaire) : lest fixe. Aucune voiture livrée n’en a.

Un manifeste sans `driver`, avec deux `driver`, avec un `driver` hors de [40, 150] kg ou avec deux `fuel` est refusé.

### Loi de montée de rapports

Pour établir une loi de montée, comparer le couple aux roues dans les deux rapports à la même vitesse. Calculer le régime synchronisé avec le rayon physique et le rapport total. Garder de la marge avant la coupure pour la durée du passage. Valider en simulation sur le sol visé, car le régime moteur et la vitesse de la voiture divergent pendant le patinage. Les régimes calculés à partir de la vitesse et du rapport ne sont valables qu’avec la chaîne cinématique verrouillée et des pneus sans glissement longitudinal.

### Mesures de validation

Les mesures proviennent des scénarios à entrées fixes du programme headless : rupteur à plein accélérateur au point mort, passage mesuré de la demande à l’engagement en automatique (pic aux roues = somme des couples pendant ce passage et sa reprise), montée à 75 % d’accélérateur sur une pente de 7,5 % pendant quatre secondes, échauffement par cinq prises partielles successives avec les roues retenues au frein. [Scénarios et protocole](../../tests/README.md)

### Cylindres du moteur

Le bloc optionnel `engine.cylinders` rend le couple moyen des cartes allumage par allumage, compression des gaz comprise. Il demande `engine.displacementLiters`. Exemple : `"cylinders": { "count": 6, "compressionRatio": 13.3 }`.

| Champ | Unité, bornes | Défaut |
|---|---|---|
| `count` | cylindres, 1 à 16 | 6 |
| `firingAnglesDeg` | angles de vilebrequin des allumages, dans l’ordre d’allumage, premier à 0, croissants, sous 720 | allumages réguliers |
| `compressionRatio` | sans unité, 6 à 20 | 12 |
| `cylinderSpreadFraction` | plus grand écart fixe d’un cylindre au couple moyen, 0 à 0,3 | 0,02 |
| `idleVariabilityFraction` | écart type du couple d’un allumage d’un cycle à l’autre au ralenti, 0 à 0,3 | 0,08 |
| `fullLoadVariabilityFraction` | même grandeur à pleine charge, 0 à 0,3 | 0,015 |

Sans bloc, le moteur ne rend que son couple moyen. Dispersion et variabilité des quatre voitures sont des estimations. Pour les affiner : régime instantané au ralenti, moteur chaud, transmission découplée.

### Arbres de transmission

Le bloc optionnel `gearbox.driveshafts` décrit l’élasticité et le jeu entre la boîte et les roues motrices, toutes roues motrices réunies, vus aux roues. Exemple : `"driveshafts": { "stiffnessNmPerRad": 18000, "dampingNmsPerRad": 12, "lashDeg": 2.5 }`. Raideur de 1 000 à 1 000 000 N·m/rad, amortissement de 0 à 10 000 N·m·s/rad, jeu total de 0 à 15°. Sans bloc, la transmission est rigide. Les valeurs des quatre voitures sont des estimations (pour la Cup, le jeu reprend le préréglage keir.is). Pour les affiner : la fréquence d’oscillation du régime après un lâcher des gaz en prise donne la raideur, la vitesse à laquelle elle s’éteint donne l’amortissement total : celui de l’arbre (acier : 1 à 2 % du critique) et, surtout, le glissement longitudinal des pneus.

## Feux de nuit (bloc `lamps`)

Bloc facultatif de premier niveau dans `vehicle.json` (schéma `vehicle.schema.json`) : phares (`headlights`, `candela`, cônes, `colorK`), feux arrière (`tail`, `luminanceNits`, `brakeLuminanceNits`), feu de pluie (`rain`) et tableau de bord (`dashboard.nightDim`). Les ancres (`HeadlightLeft/Right`, `BrakeLightLeft/Right`, ancre du feu de pluie) sont des nœuds de `model.tscn` côté Godot et des sockets du maillage côté Unreal ; une ancre absente bloque l'import. Sans bloc, la voiture n'a aucun feu de nuit. Unités et conversions par moteur : `docs/plans/archives/89-nuit-lune/contrat-feux-voitures.md` (plan archivé dans `docs/plans/archives/`).
