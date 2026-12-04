# Toolkit d’intégration d’un circuit GLB dans RacingGame

Ce guide couvre les circuits dont le rendu et le sol proviennent d’un GLB. Il prend **Imola 2024** comme exemple reproductible. Un agent peut avancer par étapes en conservant dans `artifacts/<id>/` un relevé court des nœuds retenus, des coordonnées de contrôle et des résultats. Le [format des stages](../content/stages/README.md) reste la référence pour les fichiers du package.

> Circuit issu d’un mod Assetto Corsa : n’utilisez pas ce toolkit. [tools/content/assetto_corsa/import_ac_track.py](../tools/content/assetto_corsa/import_ac_track.py) fait la conversion complète, voir le [guide d’import](import-circuit-assetto-corsa.md) et [Importer un circuit Assetto Corsa](../content/stages/README.md#importer-un-circuit-assetto-corsa).

## 1. Établir l’état de départ

Travaillez depuis la racine du dépôt.

1. Lisez [AGENTS.md](../AGENTS.md). Indiquez le résultat attendu et les comportements touchés. Pour un circuit, pensez au sélecteur, au spawn, au chrono, au contact des roues et aux collisions de caisse.
2. Relevez `git status --short --untracked-files=normal` et les différences pertinentes. Vérifiez la présence réelle du GLB, du manifeste et des sorties sur disque : un fichier supprimé du répertoire de travail passe inaperçu tant qu’on ne le cherche pas.
3. Exécutez la validation de départ avant toute modification du jeu. Conservez la commande, le code de sortie et le premier échec. Pour un correctif, isolez un test qui échoue sur l’état de départ.

La console Godot .NET 4.7.2 est cherchée par défaut dans `Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`. `RACINGGAME_GODOT` ou `-GodotPath` ne servent que pour un autre emplacement.

```powershell
./tools/verify-quick.ps1
# Si Godot .NET 4.7.2 est indisponible
./tools/verify-quick.ps1 -HeadlessOnly
```

Laissez les modifications de l’utilisateur en place. Un import Godot peut réécrire des caches et des métadonnées d’éditeur. Relevez leur état avant l’import si le dépôt suit ces fichiers. Comparez le diff final à celui du départ.

## 2. Inventorier la géométrie dans le repère du jeu

Lisez le GLB avec le [lecteur partagé](../tools/content/glb_geometry.py) (Python 3 et NumPy), qui applique les transformations des parents et travaille en mètres dans le repère physique ISO. Utilisez les noms de nœuds et de matériaux du fichier pour identifier chaque source, relevez les bornes pour recadrer une vue de dessus, isolez les éléments disjoints d’un même nœud (ligne, pont, muret), comptez les arêtes communes entre deux maillages pour savoir s’ils se raccordent, puis vérifiez par des coupes en travers les hauteurs, y compris les faces inférieures et les couches décoratives. Une absence de résultat ne signifie un trou que si les nœuds sélectionnés couvrent la zone attendue.

Le repère physique ISO est `(-Z, -X, Y)` à partir des coordonnées monde du GLB et de Godot. Après import dans Blender, convertissez `(X, Y, Z)` en `(Y, -X, Z)`. Appliquez les matrices des parents avant la conversion. Comparez une même position mesurée à un point visible dans le client. Interpréter la hauteur ou le sens directement dans les coordonnées locales du maillage inverse certains constats.

### Décisions prises à Imola

| Source GLB | Décision physique et preuve |
| --- | --- |
| `Object_49` `asphalt.001` et `Object_48` `asphalt_dark.001` | Boucle principale en `asphalt`. Le second comble une coupure du premier. 21 arêtes communes et coupe continue au raccord. |
| `Object_47` `asph_old.001`, `Object_44` `green.001`, `Object_4` `grilles.001` et `Object_56` `outwalk.001` | Profil dur `asphalt`. Contrôler les raccords avec la piste et les abords. |
| `Object_45` `pit_conc.001` et `Object_74` `imola_paint.001` | Sol dur des stands. La peinture appartient ici au sol. 28 arêtes communes avec le béton. |
| `Object_8` `curbs.001`, `Object_53` `grass.001` et `Object_9` `sand.001` | Profils `curb`, `grass` et `sand`. Une coupe puis un roulage passent de la piste au vibreur, à l’herbe et au bac. |
| `Object_46`, `Object_50`, `Object_51`, `Object_52` et `Object_31` | Paysage en `grass`, après les surfaces roulables. Contact au bord intérieur du terrain lointain et raccord avec le terrain local. |
| `Object_35`, `Object_33`, `Object_34`, `Object_78`, `Object_79`, marquages et traces | Rendu. Par exemple, `Object_35` recouvre l’accotement vert `Object_44` d’environ 1 cm. |
| `Object_67` `whiteconc.001` | Le plus grand groupe donne la bande transversale près du portique. Sa position fixe le plan de départ et d’arrivée. |

Pour un autre circuit, préparez une table courte `nœud / matériau / rôle / preuve / coordonnées`. Conservez quelques coupes en travers et une vue de dessus annotée. En cas de doute entre peinture et surface dure, regardez les hauteurs, l’étendue et les arêtes avant de classer le nœud.

## 3. Construire le contact et les obstacles

Pour un circuit Assetto Corsa, l’importeur de [tools/content/assetto_corsa/](../tools/content/assetto_corsa/README.md) produit le package. Pour un GLB qui sépare déjà les surfaces par nœud, le [lecteur partagé](../tools/content/glb_geometry.py) suffit pour vérifier les matériaux ; le format terrain `RST1` est décrit dans le README des stages. Renseignez le contact et les obstacles d’après l’inventaire, et remplacez les repères de la ligne de chrono et les paramètres du chrono par les mesures du nouveau circuit.

La gomme visible est produite automatiquement à partir des triangles physiques d’asphalte et de vibreur lorsqu’un état de gomme est actif : aucun matériau ni maillage supplémentaire n’est nécessaire par circuit.

1. Sélectionnez explicitement les nœuds de contact et vérifiez leur matériau à l’extraction. Conservez les faces orientées vers le haut et les pentes roulables. Contrôlez les normales et la couverture avant de retenir le seuil utilisé par un autre circuit.
2. Soudez les sommets coïncidents avec une tolérance adaptée. Imola regroupe au millimètre, réutilise la position du premier sommet de chaque groupe et retire les faces dégénérées. Pour un vrai trou dans une trajectoire roulable, raccordez localement les bords mesurés, puis vérifiez le raccord sur plusieurs coupes.
3. Écrivez un matériau physique par triangle. L’ordre des identifiants binaires est `asphalt`, `curb`, `grass`, `gravel`, `sand`, `snow`, `ice`, `dirt`. Le matériau physique du triangle décide de l’adhérence, quel que soit le nom du matériau visible.
4. Interrogez le terrain aux entrées et sorties des stands, dans les dégagements, aux raccords de matériaux et sous les ponts. Échantillonnez le milieu et les bords de la trajectoire au pas de l’ordre de la petite géométrie à détecter. Pour un test de caisse, interrogez aussi un volume à la hauteur et à la largeur de la voiture.

La requête de terrain travaille en XY et renvoie une surface praticable. Un manifeste avec `preferEarlierTerrainTriangles: true` donne la priorité aux premiers triangles du fichier à chaque recouvrement. Utilisez cette option quand l’ordre des couches est établi. À Imola, le vibreur et la chaussée précèdent les surfaces de secours du paysage. En ISO `(410, 291)`, la chaussée mesure environ `-11,97 m` et le paysage `-18,18 m`. Sans cette option, la requête peut renvoyer la seconde hauteur. Si deux tabliers sont roulables au même XY, l’ordre fixe des faces ne suffit pas à les distinguer pendant le roulage. Il faut choisir le niveau couvert par le stage ou traiter le contact à plusieurs hauteurs comme une évolution du moteur.

Construisez les obstacles séparément. Pour une glissière ou un mur importé, suivez les panneaux réels avec des boîtes orientées dans `obstacles.json`. Les demi-tailles `X/Y/Z` suivent dans l’ordre les axes unitaires `right/up/front`. Conservez les ouvertures et donnez aux boîtes la hauteur des éléments qu’elles représentent. Pour Imola, le générateur regroupe les faces verticales par arête projetée et hauteur, puis ne conserve que les éléments à portée de caisse. Un muret dans un intervalle entre deux sols peut n’avoir aucun contact à l’aplomb de son axe. Sondez les deux côtés avant de l’écarter. Sous un portique, vérifiez que les appuis arrêtent la voiture et que le passage conserve son gabarit.

## 4. Déduire la route et poser le chrono

Si un axe fiable existe dans la scène, échantillonnez-le et mesurez la hauteur sur le terrain de contact. Pour dériver un axe d’un maillage comme à Imola, procédez dans cet ordre.

1. Prenez uniquement les maillages de la chaussée principale. Rasterisez leur emprise XY à une résolution compatible avec la largeur de piste et les chicanes. Imola utilise 2 m par cellule.
2. Amincissez le masque, construisez un graphe des cellules voisines et extrayez la boucle compatible avec le tracé visé. À Imola, la plus courte boucle complète issue de la zone de départ évite le détour d’une variante du tracé présente dans le modèle. Vérifiez le chemin trouvé sur la carte du modèle. Pour une spéciale ouverte, utilisez deux repères d’extrémité et tracez un chemin entre eux.
3. Lissez l’axe en conservant les virages, puis confirmez que chaque échantillon reste sur le bon sol. Mesurez la hauteur à chaque point par interpolation barycentrique sur la chaussée. Contrôlez la longueur, le sens de circulation et les branches à proximité des stands. Des portes ordonnées sur le tracé principal évitent de valider une boucle raccourcie.
4. Cherchez la ligne avec un repère indépendant dans le GLB. Croisez une bande transversale, la grille, le portique et la largeur réelle de la route. À Imola, le centre de la bande `Object_67` fixe la ligne, car l’axe dérivé seul est attiré vers une bifurcation. Calculez le plan d’après l’orientation de la bande et raccordez progressivement l’axe de part et d’autre.
5. Placez le spawn avant la ligne. Pour une boucle, exportez le segment d’élan, puis un tour complet avec deux stations distinctes partageant la pose de la ligne. Placez des points intermédiaires sur la route principale. Vérifiez que la demi-largeur du plan couvre la ligne et que sa hauteur correspond au sol local.

`route.json` contient des stations horizontales strictement croissantes, des centres XYZ et des directions avant XY unitaires. Le manifeste doit respecter `spawn < départ < portes < arrivée`. Le chrono doit attendre le premier franchissement, progresser dans l’ordre et s’arrêter au franchissement final dans le bon sens. À Imola, la ligne se trouve vers `(386,373 ; -222,302 ; -14,298)` en ISO. Les 30 m entre la pose de départ et la ligne font partie de l’élan. Le tour mesuré est de 4 905,4 m environ.

## 5. Assembler et reproduire le package

Créez `content/stages/<id>/`. L’identifiant est le nom du dossier, en minuscules ASCII avec chiffres, tirets ou tirets bas. Fournissez `stage.json`, `route.json`, `terrain.bin`, le visuel référencé et, si nécessaire, `obstacles.json`. Référencez le GLB directement si aucun habillage de scène n’est nécessaire. Conservez la source, l’auteur, la licence et les modifications apportées aux données dérivées. Pour Imola, `attribution.json` reprend les métadonnées `asset.extras` et le README indique la dérivation.

Le [sélecteur](../src/RacingGame.Frontend/Content/StageCatalog.cs) découvre les dossiers à partir des manifestes valides et des ressources disponibles. Si un modèle texturé est autonome, utilisez l’option Godot d’intégration des images adaptée au projet et vérifiez le rendu importé. Imola garde ses textures dans le GLB avec `gltf/embedded_image_handling=3` dans le fichier `.glb.import` livré avec le stage.

Les fichiers de rendu facultatifs (`road_materials.json` cuit par `tools/content/bake-road-uv.ps1`, `far_height.bin` cuit par `tools/godot/bake-far-height.ps1`, `materials_look.json` écrit à la main) et le rangement des GLB lourds hors de git se font comme pour un circuit Assetto Corsa : [guide d’import](import-circuit-assetto-corsa.md#cuissons-et-fichier-écrit-à-la-main) et [rangement](import-circuit-assetto-corsa.md#5-rangement-des-ressources). `bake-far-height.ps1` n’accepte que `imola_2024` et `sebring` pour `-Stage` : ajoutez l’identifiant au `ValidateSet` du script pour un nouveau circuit.

### Carte de gomme de référence

Après avoir assemblé la route et le terrain, générez la carte de fin de week-end avec `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --build-rubber-map --stages content/stages --stage <id>`. L'outil simule un tour IA, accumule les dépôts avant saturation, puis répète la grille sur `--car-laps` tours (600 par défaut) avec une marche aléatoire latérale corrélée sur 50 m (`--spread`, 0,35 par défaut ; `--seed`, 1 par défaut). Il crée `rubber.bin` et renseigne les coefficients dans `stage.json`.

La carte normalise le 95e centile des cellules non nulles à 1 pour la gomme fine et à 0,6 pour les billes. Une courbe en racine carrée représente la saturation progressive de la couverture de gomme. Livrez `rubber.bin` avec le manifeste pour activer le choix de l'état de piste dans le menu.

### Carte de drainage

Après la carte de gomme, générez la carte de drainage avec `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --build-drainage-map --stages content/stages --stage <id>`. L'outil échantillonne le contact du circuit au centre de chaque cellule de la grille route (0,5 m le long de la route, 0,25 m en travers, ±12 m), remplit les cuvettes par inondation prioritaire et calcule les pentes de la surface remplie. Il crée `water.bin` (RWB1 : capacité de cuvette, pentes longitudinale et latérale, matériau) et le bloc `water` de `stage.json`, sans aucune retouche manuelle. Il affiche la taille, la durée, le nombre de cuvettes de plus de 2 mm, les capacités p50/p95/max et le dévers médian (asphalte et vibreurs). Sans bloc `water`, le jeu retombe sur un dévers uniforme de 2 % sans cuvette.

## 6. Valider du sol au client graphique

### Scénarios ciblés

Réutilisez [ImolaScenarios.cs](../src/RacingGame.Physics.Headless/ImolaScenarios.cs) comme exemple de scénario à pas fixe et [StageReplayScenarios.cs](../src/RacingGame.Physics.Headless/StageReplayScenarios.cs) pour les assertions communes du chrono. Conservez les tests existants. Pour un nouveau stage, ajoutez les contrôles que le rejeu générique ne couvre pas.

| Test | Assertion attendue |
| --- | --- |
| Deux côtés d’une couture | Contact continu sur plusieurs points, avec hauteur et matériau compatibles avec le raccord. |
| Piste, vibreur et dégagement | Les profils attendus apparaissent dans l’ordre sur une coupe, puis sous une roue pendant le roulage. Sur un flanc raide, vérifiez aussi un passage rapide avec appui du pneu et dégagement de la caisse, puis une réception qui atteint le vibreur. |
| Stands, ponts et barrières | Un trajet complet passe par l’entrée et la sortie, la caisse franchit les passages libres et la collision répond sur un obstacle connu. |
| Chrono | Spawn en amont, ouverture au premier passage, portes dans l’ordre, arrivée et meilleur temps. Testez les passages inverses ou les portes sautées dans le rejeu de chrono. |
| Roulage complet | Trajectoire proche de l’axe avec le vrai solveur à la fréquence de référence des scénarios (400 Hz), quatre portes et arrivée pour Imola. |

```powershell
dotnet run --project src/RacingGame.Physics.Headless -- --vehicles content/vehicles --stage imola_2024
```

À Imola, `CabinVibrationScenarios.ImolaCurb` fait franchir les vibreurs à la Porsche 992. [Scénario de régression](../src/RacingGame.Physics.Headless/CabinVibrationScenarios.cs) · [Règle de contact de caisse](../src/RacingGame.Physics/README.md#contacts-de-caisse)

Pour un correctif de recouvrement, reproduisez le défaut sur une copie des données dans `artifacts/` et utilisez `--stages` pour pointer le headless vers ce dossier. Désactiver la priorité dans la copie doit faire échouer le scénario à l’endroit où la requête renvoie le paysage sous la chaussée.

### Sélecteur, rendu et chrono en jeu

Adaptez [verify_imola_stage.gd](../tools/godot/verify_imola_stage.gd) au nom affiché, à l’identifiant, à un maillage texturé attendu et aux coordonnées de spawn du nouveau stage. Ce test ouvre le vrai sélecteur, lance le stage, vérifie le véhicule et fait franchir la ligne avec une commande d’accélération. Utilisez un répertoire utilisateur Godot isolé.

Pour préparer cet essai seul, compilez avec `dotnet build src/clients/RacingGame.Client.Godot -c Debug`, puis importez si nécessaire avec `& $env:RACINGGAME_GODOT --headless --path src/clients/RacingGame.Client.Godot --import` (`RACINGGAME_GODOT` : chemin de la console Godot). Pour reproduire l’essai rendu d’Imola après compilation et import, exécutez depuis la racine.

```powershell
$previousAppData = $env:APPDATA
$previousUserData = $env:RACINGGAME_USERDATA
$run = (New-Item -ItemType Directory -Force "artifacts/toolkit/$([guid]::NewGuid())/imola-stage-test").FullName
try {
    $env:APPDATA = $run
    $env:RACINGGAME_USERDATA = "$run/RacingGame"
    & $env:RACINGGAME_GODOT --path src/clients/RacingGame.Client.Godot --resolution 960x540 --max-fps 60 --quit-after 1800 --log-file "$run/render.log" --script (Resolve-Path tools/godot/verify_imola_stage.gd).Path -- --imola "$run/RacingGame/godot" "$run/spawn.png"
    if ($LASTEXITCODE -ne 0 -or -not (Select-String -LiteralPath "$run/render.log" -Pattern '^PASS  ' -Quiet)) {
        throw "Le test rendu a échoué. Voir $run/render.log"
    }
}
finally {
    $env:APPDATA = $previousAppData
    $env:RACINGGAME_USERDATA = $previousUserData
}
```

Pour les essais complets, conduisez en jeu ou rejouez les trajectoires avec le solveur natif dans une exécution de test. `--ai-lap <véhicule> --stage <id> --record <fichier.rgreplay>` du headless fait conduire un tour par l’IA et écrit le replay (voir [replay.md](replay.md)). Le chrono de référence est celui du test au pas fixe. Dans le client, contrôlez l’affichage de l’arrivée, la progression, l’alignement voiture–sol et la liberté des passages. Ajoutez deux trajets courts indépendants pour le dégagement et les stands.

### Validation de fin

```powershell
./tools/verify-quick.ps1 -ImportAssets
```

Gardez `-ImportAssets` si le projet ou les ressources modifiées restent à importer. Avec Godot indisponible, lancez `./tools/verify-quick.ps1 -HeadlessOnly` et indiquez les essais client restant à effectuer. Si un échec préexistant interrompt la suite, faites les contrôles stage et les autres scripts pertinents séparément, en headless et en mode rendu. Reportez leurs résultats et le blocage de la suite complète.

## Symptômes fréquents

| Symptôme | Diagnostic à essayer |
| --- | --- |
| Stage absent du sélecteur | Vérifier le nom du dossier, la validité du manifeste, ses chemins relatifs et le fichier importé que Godot doit charger. Lire les avertissements de `StageCatalog` (`Ignoring stage ...` dans le journal). |
| La carrosserie semble flotter ou traverser le sol | Comparer la même position dans le GLB, le terrain et le client. Vérifier l’échelle, les matrices parentes et le repère. Relever toutes les hauteurs au point XY. |
| Une plaque de gazon remplace la piste sous un pont | Chercher la chaussée et le paysage à la même position. Vérifier l’ordre des triangles et le réglage de recouvrement du manifeste. |
| La voiture traverse le muret des stands | Inspecter ses faces latérales. Souvent, le mur occupe l’intervalle entre deux surfaces. Mesurer le sol de chaque côté et tester un contact de caisse au niveau du mur. |
| Le chrono part au mauvais endroit | Vérifier la bande dans le modèle, le centre et la normale du plan, le sens de circulation et l’écart entre la pose de départ et la ligne. |
| Le test accélère en headless et reste immobile avec rendu | Vérifier le focus du client isolé. Attendre le premier rendu avant la remise au spawn, puis injecter les commandes dans le test. |
| Godot signale `Assemblies not found` | Vérifier la version .NET de l’exécutable et le dossier `GodotSharp` qui l’accompagne. Une copie locale de la distribution complète permet de distinguer ce problème d’environnement d’un échec du test de commandes. |

## Fiche de travail courte pour un agent

À chaque étape, reportez seulement les observations nécessaires à la suivante. Utilisez les sorties ciblées du script pour éviter de transmettre un inventaire complet ou des milliers de triangles.

```text
Stage / modèle / source et licence
État initial / comportement attendu / commande et résultat de départ
Nœuds de contact et obstacles / matériaux / preuves géométriques
Repères ISO / coutures / coupes / chevauchements résolus
Ligne / sens / spawn / stations / distance chronométrée
Sorties générées / commande / comparaison des empreintes
Carte de gomme / car-laps / spread / seed
Tests headless / client / rendu / écarts encore ouverts
Fichiers livrés / état des modifications préexistantes
```
