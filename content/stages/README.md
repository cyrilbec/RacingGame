# Circuits et parcours

Chaque dossier immédiat de `stages/` qui contient un `stage.json` valide peut apparaître dans le menu. Son nom sert d’identifiant. Utilisez uniquement des minuscules ASCII, des chiffres, des tirets et des tirets bas. Le jeu charge la scène visuelle et les données de contact. Le headless charge les mêmes données de contact et de chronométrage.

Pour intégrer un circuit à partir d’un GLB, suivez le [toolkit d’intégration de circuit](../../docs/integration-circuit-toolkit.md).

## Architecture et comportement en jeu

Les spéciales sont des packages de données importées. La géométrie, les poses du décor et les volumes solides existent avant le lancement. Le chargeur indexe les triangles et les obstacles pour les interroger pendant la simulation. Le jeu livre une seule spéciale, [Imola 2024](imola_2024/stage.json), un circuit complet à tour chronométré.

### Données d’une spéciale

Les noms ci-dessous sont ceux des packages fournis. Le manifeste référence chaque fichier par un chemin relatif au dossier du package.

| Fichier | Rôle |
|---|---|
| `stage.json` | Version du schéma, actuellement `1`, nom affiché, chemins vers les autres données et règles de chronométrage. Le nom du dossier donne l’identifiant. |
| `route.json` | Axe échantillonné de la route. Chaque repère contient une distance horizontale cumulée en mètres, un centre 3D et une direction avant horizontale. Le repère à une distance donnée sert à placer le véhicule ou une porte. La projection XY sur l’axe sert à estimer la progression. |
| `terrain.bin` | Maillage de contact. Chaque triangle porte un identifiant de matériau physique. Le solveur interroge cette géométrie pour obtenir la hauteur, la normale et le profil de surface sous les roues. |
| `obstacles.json` | Fichier facultatif de boîtes orientées importées pour les contacts de caisse. |
| `vegetation.json` | Fichier facultatif des arbres 3D qui remplacent des cartes d’arbres : essence, position, échelle et rotation par arbre, surfaces de carte retirées. Voir [Végétation 3D](../../src/clients/RacingGame.Client.Godot/Track/README.md#végétation-3d). |
| `visual.glb` ou scène Godot | Terrain et décor affichés. Le chargeur Godot instancie la scène référencée par `visual`. |

Le rendu, le contact et le chrono s’appuient sur trois données distinctes qui doivent partager le même repère. Le maillage de contact pilote l’adhérence même lorsque le matériau visible a un nom ou une apparence différente. Par exemple, `grass` utilise le profil physique `Mud`. Le bloc facultatif `surfaceBlends` adoucit une transition d’adhérence à un écart donné de l’axe, avec les deux matériaux et la demi-largeur de mélange déclarés dans le manifeste. Le dévers du repère de route participe à l’orientation du véhicule au départ. Le relief que les roues rencontrent vient des triangles de contact. [RoadAlignment.cs](../../src/RacingGame.Physics/Track/RoadAlignment.cs) · [ImportedTrack.cs](../../src/RacingGame.Physics/Track/ImportedTrack.cs) · [FlatBvhTrackQuery.cs](../../src/RacingGame.Physics/Track/FlatBvhTrackQuery.cs) · [CoordinateConverter.cs](../../src/clients/RacingGame.Client.Godot/CoordinateConverter.cs)

### De la découverte au départ

1. Au démarrage, `StageCatalog.Discover` parcourt les sous-dossiers immédiats de `res://stages`. Il lit les manifestes, vérifie la présence des fichiers référencés et trie les entrées par nom affiché, puis par identifiant. Un manifeste ou une référence invalide est signalé dans le journal et écarté du menu. [StageCatalog.cs](../../src/clients/RacingGame.Client.Godot/Track/StageCatalog.cs)
2. Au lancement, `StagePackage.Load` lit l’axe, les triangles et les volumes avec le même lecteur .NET dans Godot et dans le headless. Il valide notamment l’ordre des portes, la géométrie de contact près du spawn et des portes, les indices du maillage et les axes des boîtes. Le client charge aussi la scène visuelle et vérifie que sa racine est un `Node3D`. Ses matériaux standard filtrés avec mipmaps passent en filtrage anisotrope (`StageMaterials.ApplyAnisotropicFiltering`), car l'import glTF n'en pose pas et la route s'estompait en angle rasant. Une erreur détectée à ce stade laisse le joueur sur l'écran de départ avec un message. [StagePackage.cs](../../src/RacingGame.Session/StagePackage.cs) · [SessionSetup.cs](../../src/clients/RacingGame.Client.Godot/Assembly/SessionSetup.cs)
3. `RacingGameRoot` utilise `StageSetup` pour calculer la pose initiale à partir du tracé, du sol et de l’enfoncement statique du véhicule. Il transmet `ImportedTrack` au solveur pour les surfaces et les collisions, transmet `StageCourse` à la session pour le chrono et ajoute la scène visuelle à l’arbre Godot. [RacingGameRoot.cs](../../src/clients/RacingGame.Client.Godot/RacingGameRoot.cs) · [StageSetup.cs](../../src/RacingGame.Session/StageSetup.cs)

### Chrono et tentatives

`PhysicsSession` avance à **400 Hz**. À chaque tick, `StageTiming` compare les deux positions successives du véhicule. Une porte est un plan perpendiculaire à l’axe horizontal de la route, centré sur le repère à l’abscisse déclarée. Le passage compte de l’arrière vers l’avant, si le point d’intersection respecte la demi-largeur et la demi-hauteur communes aux portes du package. L’instant de passage est interpolé à l’intérieur du tick. Les arches et balises sont des repères visuels dont les poses doivent correspondre aux portes déclarées. [PhysicsSession.cs](../../src/RacingGame.Session/PhysicsSession.cs) · [StageTiming.cs](../../src/RacingGame.Session/StageTiming.cs)

Le spawn précède la porte de départ, qui déclenche le chrono. Les passages obligatoires se valident dans l’ordre, puis la porte d’arrivée fige le temps. La progression affichée repose sur la projection sur l’axe, bornée par le dernier passage validé et le suivant. Le HUD lit le statut publié par la simulation. Réinitialiser le véhicule relance une tentative et conserve le meilleur temps de la session en mémoire. [StageTiming.cs](../../src/RacingGame.Session/StageTiming.cs) · [RacingGameRoot.cs](../../src/clients/RacingGame.Client.Godot/RacingGameRoot.cs)

### Export et limites du format

Dans Godot, `DirAccess` découvre les dossiers, `FileAccess` lit les données et `ResourceLoader` charge les scènes importées. Le preset Windows inclut les JSON et les binaires des spéciales dans le PCK. L’ajout d’un dossier au projet est pris en compte au prochain lancement après import des ressources. Une version distribuée doit être réexportée pour embarquer le nouveau dossier. Le headless lit les données sur disque et peut vérifier le chrono par rejeu depuis le même manifeste. La vérification du rendu et de l’alignement des décors se fait dans le client. [export_presets.cfg](../../src/clients/RacingGame.Client.Godot/export_presets.cfg) · [Point d’entrée headless](../../src/RacingGame.Physics.Headless/Program.cs)

Le manifeste peut fixer `pitLimitKph` (km/h, facultatif) : cette consigne remplace celle du limiteur de stand du véhicule (`physics.pitLimiter.speedLimitKph`, 60 par défaut). Les stages existants ne la définissent pas.

Le terrain est interrogé par position XY, pour une seule surface praticable à un endroit donné. Avec `preferEarlierTerrainTriangles: true` dans le manifeste, le premier triangle dans le fichier de terrain gagne à chaque recouvrement en plan. Ce réglage permet de donner priorité aux surfaces roulables et de réserver le paysage aux zones non couvertes. Les obstacles utilisent des boîtes orientées. Leurs formes et leur emplacement sont fournis dans le package. [FlatBvhTrackQuery.cs](../../src/RacingGame.Physics/Track/FlatBvhTrackQuery.cs) · [StageCollisionQuery.cs](../../src/RacingGame.Physics/Track/StageCollisionQuery.cs)

## Imola 2024

Le tour chronométré suit la boucle principale dans le sens antihoraire et repasse sur la bande transversale près du portique. Le spawn se trouve 30 m avant cette ligne. Quatre portes réparties le long de la boucle empêchent de valider un tour en coupant le tracé.

Le package utilise `asphalt` pour la piste, la voie et le sol des stands, les accotements verts revêtus, les grilles et le passage latéral. Les vibreurs, l’herbe et les bacs utilisent respectivement `curb`, `grass` et `sand`. Le maillage de contact donne la priorité aux surfaces proches de la piste aux recouvrements, notamment sous les ponts. Les ponts et portiques au-dessus du circuit restent franchissables par-dessous. Les boîtes suivent les faces verticales des murs, des protections de pneus, des glissières et des appuis accessibles.

Le GLB original de Dave Love (Sketchfab) est sous licence CC BY 4.0. Le jeu charge ses textures intégrées et ses couches de marquage. Les données physiques et la route ont été dérivées du modèle. [Attribution et source](imola_2024/attribution.json)

## Importer un circuit Assetto Corsa

[tools/content/assetto_corsa/import_ac_track.py](../../tools/content/assetto_corsa/import_ac_track.py) convertit le dossier d’un mod AC, circuit fermé ou spéciale point à point, en package ci-dessus (Python 3, NumPy et Pillow ; [README de l’outil](../../tools/content/assetto_corsa/README.md)). Placez le mod **hors** de `src/clients/RacingGame.Client.Godot/` (Godot importerait les textures et les `.kn5`) ou ajoutez un fichier `.gdignore` dans son dossier. Procédure pas à pas : [guide d’import](../../docs/import-circuit-assetto-corsa.md).

```powershell
python tools/content/assetto_corsa/import_ac_track.py D:/ac_mods/sebring --layout trackday --id sebring
```

| Option | Rôle |
|---|---|
| `--list-layouts` | Liste les layouts du mod. Sans `--layout`, un layout unique est choisi automatiquement. |
| `--mode` | `auto` (défaut), `loop` ou `point-to-point`. En `auto`, une piste dont le début et la fin de l’axe sont à moins de 25 m (5 pas d’échantillonnage) est un circuit ; sinon c’est une spéciale. |
| `--axis` | CSV `x,y,z` (coordonnées AC, sens de course) de l’axe, pour un mod sans `fast_lane.ai`. |
| `--layout` | Sous-dossier du layout (`trackday`, `gp`…). Vide pour un circuit à layout unique. Sélectionne `models_<layout>.ini` et `<layout>/data`, `<layout>/ai`. |
| `--id`, `--name`, `--output` | Identifiant du package (défaut : nom du dossier), nom affiché (défaut : ui_track.json), dossier de sortie (défaut : `stages/<id>`). |
| `--surface-map` | JSON `{"CLE": ["Asphalt", priorité]}` pour surcharger la correspondance clé AC → matériau du jeu. Une clé inconnue est classée d’après son frottement et signalée. |
| `--visual-glb` | GLB visuel déjà exporté (repère Godot) : remplace l’export automatique du décor. |
| `--no-textures` | N’exporte pas le décor KN5 : le visuel est le maillage physique coloré par surface (léger, sans décor). |
| `--max-texture` | Côté maximal des textures exportées, en pixels (défaut 0 : taille d’origine, qualité maximale). Une valeur comme 1024 réduit fortement le poids du GLB. Les textures sont encodées en JPEG qualité 100 sans sous-échantillonnage des couleurs, ou en PNG sans perte si elles ont de la transparence. |

Correspondances utilisées :

| Source AC | Résultat |
|---|---|
| Maillages `1ROAD`, `1PITLANE`, `1EDGE`, `1LINES`, `1CUT` | contact `Asphalt` |
| `1KERB` · `1SAND` · `1GRASS` · `1GRAVEL`, `1DIRT`, `1SNOW`, `1ICE` | `Curb` · `Sand` · `Grass` · `Gravel`, `Dirt`, `Snow`, `Ice` |
| `1WALL` | `obstacles.json` (boîtes orientées, une par panneau). Ces parois AC sont invisibles et hautes (≈ 20 m) : elles ne sont pas dessinées dans le visuel par défaut. |
| `ai/fast_lane.ai` (sinon `data/ideal_line.ai`) | axe de `route.json`, rééchantillonné tous les 2 m, hauteur prise sur le contact |
| `AC_TIME_0_L/R` | porte de départ. Circuit : aussi l’arrivée, `AC_TIME_n` (n ≥ 1) donne les passages intermédiaires. Spéciale : `AC_TIME_n` le plus éloigné = arrivée, les autres = passages. |
| `ui/<layout>/ui_track.json` | nom et auteur (`attribution.json`) |

Le décor visuel est exporté automatiquement ([ac_visual.py](../../tools/content/assetto_corsa/ac_visual.py), lecteur [kn5.py](../../tools/content/assetto_corsa/kn5.py)) : tous les maillages visibles des `.kn5` du layout (hors maillages physiques et marqueurs `AC_*`) deviennent un GLB texturé nommé `<id>.glb`, un nœud par maillage KN5. Les textures DDS sont décodées avec Pillow

- la texture diffuse de chaque matériau est reprise, avec détourage (`MASK`) pour les shaders `AT`/arbres/herbe et transparence (`BLEND`) pour les vitres et shaders alpha. Une texture de base vide (`_blank.dds`) avec une `txDetail` (`ksPerPixelMultiMap`) prend la texture de détail, répétée. Les sols multicouches (`ksMultilayer*`) reçoivent en plus un shader Godot (voir ci-dessous)
- le matériau PBR du GLB (texture de détail dominante répétée tous les 6 m via `KHR_texture_transform`) reste le repli si materials.json manque.
- Les spéculaires et reflets des autres shaders AC ne sont pas reproduits.
- Sebring (layout `raceday`, textures d’origine) donne un GLB de 803 Mio et un `terrain.bin` de 16 Mio ; `--max-texture` réduit le poids du GLB au prix de la qualité des textures.
- Il affiche un audit : orientation des faces, nombre de faces par matériau, clés inconnues, repères de route sans contact, ligne de départ éloignée de l’axe.
- Chaque avertissement demande un contrôle avant de jouer.
- Limites connues : le départ est lancé à 35 m de la ligne (sur une spéciale, l’axe est prolongé en ligne droite si la route avant la ligne manque), la route suit la ligne idéale de l’IA et non le milieu de la piste, les matériaux AC sont réduits à une couleur de base.
- Une piste sans `fast_lane.ai` demande `--axis` (les `side_l.csv` / `side_r.csv` d’AC ne sont pas des bords de piste exploitables).
- Les clés de surface rallye (`GRAVEL`, `DIRT`, `MUD`, `SNOW`, `ICE`, `ROCK`) sont reconnues
- une clé inconnue est classée d’après son frottement. Un maillage physique dont la clé est absente de `surfaces.ini` et de la table est écarté (`droppedMeshKeys` du rapport, avec avertissement) ; `--surface-map` le réintègre. Un `.kn5` illisible (maillages animés notamment) est ignoré avec un avertissement. Les droits du mod restent à vérifier avant toute distribution : `attribution.json` le rappelle.

#### Couche de traces de pneus (Imola)

Le GLB d'Imola contient une couche transparente de traces de pneus (matériau `tyres_add2`, 27 353 sommets sur tout le circuit) posée 0,40 à 0,51 m (médiane 0,45 m) au-dessus de l'asphalte : les traces flottaient dans l'air et projetaient leurs ombres sur la voiture (les calques `groove` et `marbles`, eux, sont à plat). `StageMaterials.LowerTyreMarkLayer` (appelé par `StageCatalog.Load`) abaisse les maillages de ce matériau de `TyreMarkLayerLowerMeters` = 0,43 m, selon la verticale du circuit, et désactive leur projection d'ombres. Après correction, l'écart à l'asphalte est de −1 à +6 cm (médiane +2 cm). Sans effet sur un circuit sans matériau `tyres_add2`. À contrôler en jeu à Tosa et dans les autres virages.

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

Vérification : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --stages <dossier> --stage <id>` charge le package avec le chargeur du jeu (route, terrain, chrono, boîtes). L’alignement du visuel, la caméra et le chrono en jeu se contrôlent dans Godot après import des ressources.

## Compléter le manifeste

Ajoutez `stage.json` dans le dossier. Vous pouvez partir du [manifeste d’Imola](imola_2024/stage.json). Ajustez les abscisses pour obtenir `spawn < départ < passages < arrivée`. `checkpointsMeters` peut être vide. Les demi-largeur et demi-hauteur des portes sont exprimées en mètres. Le chrono utilise le temps simulé et valide les portes dans l’ordre, en avançant.

Les chemins de données sont relatifs au dossier de la spéciale. Le champ `visual` accepte une scène `.glb`, .tscn ou `.scn`. Une scène peut référencer plusieurs modèles et matériaux, y compris des ressources communes. Le préfixe `shared:` résout un chemin de scène sous `res://assets/`. Gardez la casse exacte de chaque chemin pour l’export. Les fichiers éditables peuvent rester dans un sous-dossier protégé par `.gdignore`.

L’import Godot et l’export Windows utilisent les mêmes fichiers. Un dossier déposé dans le projet sera découvert au prochain lancement, après l’import de ses ressources. Dans une copie distribuée, les spéciales sont embarquées au moment de l’export.

### Gomme optionnelle

Dans `stage.json`, le bloc `rubber` définit `halfWidthMeters` (demi-largeur couverte en mètres, route, vibreurs et 3 m de dégagement compris), `map` (chemin relatif facultatif vers un `.bin` RRB1), `asphalt` et `curb` (coefficients `dryGain`, `wetLoss`, `marblesLoss`), ainsi que `depositPerJoule` et `marblesPerJoule` (défaut 0). Sans bloc, aucune carte n'est chargée ; sans fichier de carte, une grille vide est créée. Les coefficients et autres réglages sont décrits dans le [README physique](../../src/RacingGame.Physics/README.md#gomme-sur-la-piste).

### Eau et drainage optionnels

Dans `stage.json`, le bloc `water` définit `halfWidthMeters` (demi-largeur de la grille d'eau en mètres, 12 par défaut des circuits livrés) et `map` (chemin relatif facultatif vers un `.bin` RWB1 produit par `--build-drainage-map`, voir [le toolkit](../../docs/integration-circuit-toolkit.md)). La carte donne par cellule (0,5 m le long de la route, 0,25 m en travers) la profondeur de cuvette (0 à 50 mm), les pentes de la surface remplie et le matériau. Sans bloc, ou sans fichier de carte, `StageSetup.Drainage` est un dévers uniforme de 2 % sans cuvette ; les dimensions de la carte doivent correspondre à la route et à `halfWidthMeters`.

## Vérifier un package

```powershell
dotnet run --project src/RacingGame.Physics.Headless -- --stages content/stages --stage ma_speciale
```

Cette commande valide les données physiques, puis vérifie un rejeu de franchissement des portes. Lancez ensuite la spéciale dans le jeu pour vérifier la circulation, le rendu et le dégagement des collisions.

## Format physique v1

Le terrain binaire utilise l’ordre little-endian. Il débute par les octets `04 52 53 54 31` (`RST1` avec sa longueur), suivis du nombre de sommets et du nombre de triangles en `int32`. Chaque sommet contient six `float32`, soit la position XYZ en coordonnées physiques puis trois valeurs réservées. Chaque triangle contient trois indices `int32` à partir de zéro et un octet de matériau. Les valeurs sont numérotées de 0 à 7 dans l’ordre des noms de matériaux ci-dessus. Le fichier `obstacles.json` stocke les centres, axes unitaires et demi-dimensions des boîtes dans ce même repère physique.

