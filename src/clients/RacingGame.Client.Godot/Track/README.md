# Piste côté client

## Gomme visible

Lorsque la session possède un état de gomme, une surcouche transparente est construite en arrière-plan à partir des triangles physiques d'asphalte et de vibreur. Elle utilise les coordonnées de route et ne modifie pas les matériaux importés. Une texture RGB est actualisée au plus quatre fois par seconde depuis les instantanés publiés par la simulation : gomme, billes, puis débris. Ni l'hôte ni le client ne la traitent sur le fil de scène : l'hôte replie l'instantané sur un fil de fond (`RoadMapFolder`), le client l'élargit en RGBA8 sur un autre puis l'envoie (`RoadStateTextures`), soit une ou deux images de retard. La gomme s'assombrit et devient plus lisse quand elle est humide ; les billes apparaissent en grains clairs, tandis que les débris forment un dépôt granuleux brun-gris, opaque à 70 % de leur niveau et très rugueux. Essai en jeu restant : sortie dans l'herbe puis retour en piste, pour vérifier la trace de dépôt.

## Piste mouillée

`RubberOverlay` accepte aussi l'état d'eau (`HostBuffers`) : sans état de gomme, la surcouche existe quand même. Une texture R8 (mêmes blocs de 16 384 stations que la gomme) suit la révision `FrameView.Ground.WaterRevision`.

### Eau sur la bande de route

- Le shader décode `h = 5 mm · (v/255)²`, interpole `h` entre les quatre cellules, calcule `w = 1 − exp(−h/H0)` puis assombrit (`1 − 0,35 w`), baisse la rugosité (0,05) et, au-delà de 1 mm, trace une eau stagnante (rugosité 0,02, ondulations dont la densité suit l'intensité). La gomme devient plus brillante avec `w`.
- Sans état d'eau, rien n'est écrit. `tests/godot/verify_wet_track.gd` (banc `WetTrackVerifier`) produit les captures `artifacts/pluie/`. Carrosserie : aucun paramètre de vernis n'existe, rien n'est appliqué.

### Sols hors piste et surfaces en dur

- Hors bande, l'uniforme `rg_offroad_wetness` (`project.godot`, `[shader_globals]`) assombrit `TerrainSurface`, les sols teintés d'`AcMultilayer`, l'herbe (sol et brins) et la terre par `wet_ground` (`WetGround.gdshaderinc` : teinte × `(1 − 0,5 w)`, saturation × `(1 + 0,25 w)`).
- Les surfaces en dur que la carte ne couvre pas (`AcMultilayer` en mode modulate, `RoadSurface` : dégagements, bas-côtés bétonnés, route au-delà de la demi-largeur de la carte, ±12 m à Sebring) reçoivent un film `w = rg_offroad_wetness` (`paved_wet_film`, fondu sur 1,5 m au bord de la bande).
- Un multicouche en mode replace (herbe, terre) n'est jamais traité comme route, même listé (`ac_ml_26`, herbe des bas-côtés de Sebring) : pas de flaques sur l'herbe.

### Décalques de route

Les décalques de route transparents (`road_materials.json`, alpha à prépasse de profondeur : bords, dégagements, joints, lignes de Sebring) passent à `RoadDecal.gdshader` : eau et film, sans gomme ni détail d'asphalte.

### Aspect de la scène

`WeatherLook` (Assembly) applique `FrameView.Weather.Look`, calculé côté hôte (`WeatherLookModel`, `WeatherPublisher`) : soleil × `(1 − 0,8 · nuages)`, ambiance plus froide, ciel gris par le brouillard, visibilité de 2 km à 300 m, lissage sur 2 s.

Essais en jeu restants : scintillement, alignement des flaques, reflets (les surfaces blendées ne reçoivent pas le SSR), aspect du ciel gris.

## Pluie et pare-brise

`Gameplay/RainParticles.cs` : particules GPU en traînées (shader inclus) dans une boîte de 30 m centrée sur la caméra, `Amount` = 20 000 (`MaxParticles`) et `AmountRatio` = intensité lissée de `FrameView.Weather.Rain01` ; émetteur en repère local, vitesse = chute de 9 m/s moins la vitesse de la caméra, donc les traînées s'inclinent avec l'air relatif ; aucune particule ne se dessine dans la boîte de la carrosserie (`VehicleView.RainRejectBox`). Sans pluie, l'émetteur est arrêté et masqué.

`Vehicle/WindscreenRain.cs` : mesure la vitre et les zones essuyées sur le modèle (`WindscreenFrame`, envoyée une fois par `SetWindscreen`), puis dessine les gouttes et le film que l'hôte simule et publie (`IHostBuffers.Windscreen`) ; vent nul. Les répétitions des outils de vérification passent par `RehearseWipers`.

- `Vehicle/WindscreenDropRaster.cs` dessine dans un `SubViewport` une carte de hauteur des gouttes, un quad par goutte en `MultiMesh` (`WindscreenDrops.gdshader` : calotte sphérique d'angle de contact 60°, canal R = hauteur en mm, canal G = masque), et publie le film d'eau en texture d'épaisseur (µm).
- `WindscreenGlass.gdshader` est la surcouche matérielle du maillage `visual.nodes.windshield` (un nœud avec plusieurs maillages est accepté). La pente de la carte de hauteur réfracte l'écran (`refraction`), un assombrissement marque le bord des gouttes et le film flouté la scène (`film_full_um` = 40 µm, `film_blur`).
- La surcouche est retirée et la carte de hauteur n'est plus dessinée quand la vitre est sèche. Pas de gouttes sur l'objectif en vue extérieure.

Contrôle : `tests/godot/verify_rain_render.gd` (affichage requis, inscrit dans `tools/verify.ps1`) : vue intérieure sous I 60, nombre de particules proportionnel, aucune sans pluie, gouttes de la carte de hauteur égales aux gouttes simulées, secteurs balayés du modèle plus secs que la vitre hors zone une fois les balais rapides, surcoût GPU du calque d'au plus 1,0 ms ; captures dans `artifacts/pluie/`. Essais en jeu : lisibilité de la piste à travers la vitre, synchronisation du balai et de l'effacement, aspect des traînées, absence de gouttes dans l'habitacle en vue chase.

## Traces de glisse

Les échantillons de session alimentent des rubans par roue, conservés dans 16 maillages recyclés de 2 048 segments. Le script `tests/godot/verify_skidmarks.gd` contrôle les rubans synthétiques sur Sebring et produit une capture. Essais en jeu restants : freinage roues bloquées, ABS, dérive et passage sur vibreur.

## Sols meubles (sable, gravier, herbe)

- `StageMaterials.ApplySoil` remplace les matériaux opaques dont le nom contient `sand`, `sabbia`, `gravel`, `ghiaia` ou `kies` par `SoilGround.gdshader` : relief procédural en parallax occlusion (bosses, ondulations, cailloux, paillettes), projection monde XZ, texture d'origine conservée. La teinte moyenne de chaque sol alimente `SoilPalette` (couleur des projections).
- Ornières : champ calculé par l'hôte (`EffectsPublisher`, `HostBuffers.SoilRuts`), relu par `GroundFieldTextures` quand la révision change et publié par les uniformes globaux `rg_soil_ruts` et `rg_soil_ruts_window` (fenêtre de 41 m). Purement visuel.
- Projections de sol (`VehicleTireEmissions`) : voile de grains fins (`Vehicle/SoilGrain.gdshader`, couverture conservée sous le pixel), nappes, mottes, poussière éclairée, bouffées à l'impact. Les grains retombent sur un champ de hauteur qui suit la voiture et ne lit que le calque `StageMaterials.GroundLayer`.
- Godot 4.7 : la couleur passée à `EmitParticle` est écrasée par celle du `ParticleProcessMaterial`, et `EmitParticle` n'alimente pas un shader `particles` écrit à la main. La teinte se règle donc sur les matériaux de process de chaque roue.

### Herbe

- `StageMaterials.ApplyGrass` (après `ApplySoil`) reconnaît les matériaux dont le nom contient `grass`, ou `erba` en début de mot (`TRUCK_TRAILERBACK` n'est pas de l'herbe), ainsi que les multicouches AC dont la première couche active est une texture d'herbe (`ac_ml_8` de Sebring : `Grass_Bermuda.jpg`). Un matériau dont le nom contient `board`, `banner` ou `sponsor` n'est jamais de l'herbe (`grass_ad_boards` de Road Atlanta ; contrôle `verify_stage_materials.gd`). Les matériaux opaques passent à `GrassGround.gdshader` : texture d'origine aux UV du maillage, zones sèches ou vertes, touffes, normales fibreuses, assombrissement mouillé. Ceux d'`AcMultilayer.gdshader` gardent leur shader. La teinte moyenne alimente `SoilPalette` (`Grass`). Clé facultative `grass.tint` de `materials_look.json` (0 à 0,5 ; Sebring 0,3) : plages de teinte de plusieurs centaines de mètres dans `grass_variation` (global `rg_ground_tint`, remis à 0 à chaque circuit sans clé), lisibles vues d'avion. Clé facultative `grass.names` (regex de noms de matériaux d'herbe sans « grass » dans leur nom) : ces matériaux passent aussi à `GrassGround` avant `ApplyRoad`, qui saute un matériau déjà `ShaderMaterial` ; absente, rien ne change.
- `GrassBlades` : touffes de 8 brins générées par le shader à partir de zones (grille de 12,5 cm, environ 510 brins/m²), aucune touffe stockée ni placée par le processeur. Une zone est un pavé de 6 m couvert d'herbe : 13 × 13 points de sol (pas de 50 cm), calculés par l'hôte (`StageInfo.GrassZones`, `GrassZonesInfo`) et posés tels quels par `GrassBlades.Zones.cs`, qui portent la hauteur et les UV du triangle d'herbe le plus haut, le matériau de brins et la distance signée au bord de l'herbe et au vibreur le plus proche (exactes jusqu'à 75 cm), rangés dans deux textures (atlas `zone_ground` RGBA32F et `zone_edges` RG32F, une tuile par zone), plus sa variante (`GrassInfo.ZoneVariants` : quart de tour du motif, lacet et décalage de tirage des touffes). Le motif des touffes est le pavé (0, 0) de l'hôte (`IGameSession.GrassChunk`, lu une fois), rangé par rang (`GrassInfo.PointOrder`) en 11 paliers de maillage (toutes les touffes, puis 2^(-b/2) jusqu'à 1/32). Chaque zone à moins de 80 m est un `MeshInstance3D` (réserve recyclée) par matériau, au palier qui couvre la densité de la zone ; le shader pose chaque touffe sur le sol interpolé et la cache hors de l'herbe, à moins de 10 cm d'un vibreur de `road_materials.json` (contrôle `verify_stage_materials.gd`) ou si le matériau du point le plus proche n'est pas celui du nœud. Éclaircies au-delà de 9 m (25 % des touffes à 40 m, 10 % à 70 m) et fondues entre 72 % du rayon (58 m) et 80 m, ombres des zones à moins de 5 m, vent dans `GrassBlades.gdshader`. Une bande d'herbe ou un vibreur de moins de 50 cm de large peut être mal rendu (interpolation des distances entre deux points). Calque `GrassBlades.RenderLayer`, exclu des rétroviseurs et du champ de hauteur des projections. Motif, ordre des points, variantes des zones et carte des bas-côtés (`VergeField`, fenêtre centrée sur le véhicule) viennent de l'hôte.
- Herbe écrasée : champ calculé par l'hôte (`HostBuffers.GrassDamage`, herbe couchée ou arrachée), relu par `GroundFieldTextures` et publié par les uniformes globaux `rg_grass_damage` et `rg_grass_damage_window` (fenêtre de 41 m), lus par le sol et les brins (`GrassCommon.gdshaderinc`). Purement visuel.
- Projections (`VehicleTireEmissions.Grass.cs`, `Vehicle/GrassDebris.gdshader`) : miettes de terre, mottes coiffées de gazon qui rebondissent, lambeaux de brins qui tournoient et retombent lentement, peu de poussière au sec ; au-delà de 0,35 d'humidité hors piste, gerbes de boue, sans poussière et avec peu de rebond.
- À contrôler en jeu : rendu du sol et des brins sur Sebring, cadence en vue cockpit (60 i/s), brins qui perceraient un vibreur ou l'asphalte, sillages couchés et arrachés, projections au sec et sous la pluie.

## Familles de matériaux et feuillage

- Vocabulaire : Godot lit `StageSceneInfo.Look` (objet `look` du JSON de description, API 20) et traite chaque valeur par `case Enum.Valeur`, sans clé propre à Godot. Le pont `Roles`/`Values` ne sert plus qu'à `road`, `soilLook`, `hiddenNodes`, `multilayer` et `vegetation.haut`.
- `StageMaterials.ApplyFamilies` (après `ApplyRoad`, Ultra seul : `RenderFeature.SurfaceFamilies`) remplace les matériaux opaques classés par `stages/<id>/materials_look.json` (regex, première famille gagnante ; `SurfaceFamilies.cs` définit béton, métal, pneus) par `TrackSurface.gdshader` (`TrackSurfaceTwoSided.gdshader` si le GLB est double face) : projection biplanaire de `SurfaceDetail.gdshaderinc`, pluie (`rg_offroad_wetness`). Textures CC0 dans `assets/textures/beton/` et `metal/` (mipmaps et compression VRAM réglés dans leurs `.import`). Journal : `FAMILLES <id> beton=n metal=n pneus=n`.
- Matrices de couleur (plan 124) : `color_tone` (mat3, identité par défaut) reçoit la matrice `RoadTone` publiée par le cœur sur la chaussée (`RoadSurface.gdshader`, `AcMultilayer.gdshader` pour les multicouches `ac_ml_*`) et la matrice de `vegetation.foliage` (`Foliage.gdshaderinc`) ; `grass_tone` et `color_tone` de `GrassCommon.gdshaderinc` reçoivent `vegetation.grass` (`GrassGround`, `GrassBlades`). `StageMaterials.ToneBasis` construit ces uniformes à partir de la matrice publiée ; aucune couleur n'est écrite en dur dans le client.
- `StageMaterials.ApplyOverrides` (avant les autres passes, tous préréglages) pose en place les réglages glTF des entrées `materials` de `materials_look.json` (`MaterialOverride` : `alphaMode`, `alphaCutoff`, rugosité, spéculaire). `alphaMode` `Opaque` ne vise que les matériaux à alpha mélangé : objets en `ksPerPixelReflection` sans alpha blend dans AC, que l'import met à alpha 0,5 (véhicules de Daytona). Aucune entrée : rien ne change. Journal : `OPAQUES <id> materiaux=n`.
- `StageMaterials.ApplyRoad` traite aussi les matériaux dont le nom correspond à la clé facultative `road` de `materials_look.json` : surfaces en dur que la cuisson ne classe pas parce que la plupart de leurs sommets sont hors de la route (`RATL_CONC_PITS` de Road Atlanta, béton des stands et d'une dalle sur la trajectoire).
- `StageMaterials.ApplyFlags` (après `ApplyFoliage`, tous préréglages) anime les drapeaux du GLB, statiques à l'import, dont le nœud est visé par une entrée `nodes` de type `WindSway` de `materials_look.json` (Sebring : `flags_waving`, drapeaux des ponts et des abords) : `TracksideFlag.Animate` ramène chaque maillage dans le repère du drapeau (x horizontal de la hampe, côté u = 0, au bord libre ; y vertical ; z normal au tissu), le subdivise jusqu'à des arêtes de 0,25 m et lui donne le shader des mâts de l'habillage (`TracksideFlag`) avec la texture d'origine ; amplitudes et longueurs d'onde suivent la longueur du tissu (`flag_length`, référence 1,5 m). Sans clé, rien ne change. Journal : `DRAPEAUX <id> noeuds=n`.

Feuillage : `StageMaterials.Foliage.cs` applique `Foliage.gdshader` (`FoliageTwoSided.gdshader` pour les faces doubles) ; le vent et l'absence de fantôme FSR2 se contrôlent en jeu.

## État de route dans les matériaux

- `RoadState.gdshaderinc` (`road_state_apply`) applique gomme, billes, débris, eau et eau stagnante directement aux matériaux opaques de `RoadSurface.gdshader`, pour que le SSR s'applique ; `RubberOverlay.gdshader` garde le mélange alpha en repli.
- Les uniformes `rg_road_*` (`project.godot`, `[shader_globals]`) sont valeur nulle par défaut : sans données, rien ne change.
- `RoadStateTextures.cs` publie les textures et valeurs, au plus toutes les 0,25 s, quand la révision gomme ou eau change.
- `RoadState.gdshaderinc` : `debug_mode = 1` donne les coordonnées (bandes de 5 m, lignes de 1 m), `2` le classement (route vert, vibreur bleu). `tools/godot/capture-track-render.ps1 -Debug coordonnees|classement` les active pour une capture.

## Réglages d'ambiance du circuit (clé `look`)

`StageLook.Load` lit la clé facultative `look` de `materials_look.json` (`exposure` 0,5 à 3, `ssaoIntensity` 0 à 4, `contactShadows` 0 à 1, `shadowAtlasHaut` 4096 à 8192 : atlas des ombres du soleil en Haut seul, Long Beach 4096) ; `StageLook.Apply` l'applique à l'environnement après `RenderQualitySettings.Apply`. Godot 4 n'a pas d'ombres de contact natives : `contactShadows` est simulé par les réglages SSAO. Le bloc `render.godot` (sept réglages dans l'unité de Godot : `exposureEv`, `skyLuminance`, `toneSlope`, `toneToe`, `contrast`, `shadowContrast`, `vignette`, voir [`content/stages/README.md`](../../../../content/stages/README.md#lookrender--réglages-dimage-par-moteur)) vient de `StageSceneInfo.RenderLooks["godot"]` : `StageLook.Apply` multiplie `TonemapExposure` par 2^EV, `WeatherLook` multiplie la base sèche du ciel par `skyLuminance`, `ColorGrade.Lut` se reconstruit seulement si les paramètres de `StageLook.Grade` changent, et `FilmFinish` reçoit le vignettage. Valeurs par défaut du contenu : sortie identique (journal `GRADE ecartRetenu=0`). Absente : rien ne change. Sebring : exposition 0,95, SSAO 1,2 (pixels à 255 du ciel 7,59 % → 4,46 %, sec, 3440×1440). Essai en jeu restant : exposition à l'œil, ombres sous véhicules et pneus.

## Clés de circuit en ville (Long Beach)

Les noms de clés de cette page sont ceux de la version 1 ; leur forme actuelle dans `stages/<id>/materials_look.json` est dans [`content/stages/README.md`](../../../../content/stages/README.md#materials_lookjson-version-2). Toutes sont facultatives ; absentes, rien ne change. Depuis le plan 74, Godot ne lit plus ce fichier : chaque fonction `Apply*` reçoit le vocabulaire générique (`StageSceneInfo.Look`, plan 80 ; `StageMaterials.Look.cs` : `ApplyOverrides`, `ReadLayers`) de `view.StageScene`, et les rôles `road`, `soilLook`, `hiddenNodes` et valeurs `multilayer` ; seule `vegetation.haut` (niveaux de détail et ombres des arbres) est encore lue par `VegetationField.Look.cs`.

- `familiesMinQuality` (`"Haut"`) : familles actives dès Haut. Famille `coque` (bateaux) : réglage en place du matériau, comme `vehicule`.
- `walls` (`match`, `posters`, `albedoMax`, `jointSpacing`, `top`, `wear` ; `StageMaterials.Walls.cs`) : blocs, joints et traces des murs béton, actifs dès Haut ; `posters` filtrés en anisotropie.
- `multilayer` (par matériau : `replaceBase`, `layerTile`, `detailStrength`, `roughness`) : priment sur `materials.json`.
- `vegetation.alphaFloor` (0 à 0,45 ; `VegetationField`) : alpha sous lequel feuillage et imposteurs sont effacés.
- `vegetation.haut` (`VegetationField.Look.cs`, préréglage Haut seul) : `lodMeters` (fin des niveaux LOD0, LOD1, LOD2 en m) et `shadowLod` (dernier niveau à ombre, 0 à 2). Long Beach : 25, 70, 180 et 1, pour le budget de 16,7 ms.
- `water` (`match`, `kind` `sea`, `pool` ou `fountain`) et `fountainJets` (`at`, `height`, `lean`) : `StageMaterials.Water.cs`, `UrbanWater.gdshader`. Journal : `EAU <id> surfaces=n`.
- `underpasses` (`station`, `center`, `forward`, `length`, `width`, `ceiling`, `skew`, `ambient`), `lights` (`position`, `color`, `range`, `energy`) et `underpassCasters` (expression de matériaux) : sondes intérieures dès Moyen, lampes sans ombre, ombres double face, aucune goutte sous les ouvrages (16 au plus). Journal : `PASSAGES <id> passages=n`.
- Road Atlanta : `roadLook` (par matériau opaque de route : `albedo`, facteur 0,3 à 1,5 ; `roughness`, rugosité minimale ; `StageMaterials.Road.cs`, absente : rien ne change) ; `grass` (`style` 2 = `GrassGround`, `tint`, `maxLuma`, `backlight`, `matte` : regex de matériaux mats) et `soil` (`match`, `overrides` par matériau : `tile`, `relief`, `pebble`, `tintScale` ; `SoilGround`) ; familles `grillage` (avec `fullDetail`), `crepi`, `vehicule`, `vitrage`, `toile` ; murs `walls` sans clé nouvelle ; `groundWindow` par zone de `dressing/<id>.json`.
- Rubans de chaussée `manhole` (plaque ronde ou grille) et `crosswalk` (peinture usée), en plus de `joint`, `patch`, `stain` et `skid` (`RoadRibbons`).
- Essais en jeu restants : sondes et fuites sous les ponts, rendu de l'eau, des murs et des sols ; les ondes de pluie restent visibles sur la chaussée abritée.

## Asphalte et vibreurs

- Textures Poly Haven CC0 (`asphalt_02`, 2k : diffuse, normale, rugosité) dans `assets/textures/asphalt/`, avec `ATTRIBUTION.md`.
- `AsphaltDetail.gdshaderinc` ajoute le détail d'asphalte aux surfaces de route, vibreurs compris, sans modifier les textures importées.
- Essai en jeu restant : lecture de l'asphalte sous la pluie et sur les vibreurs à vitesse de course.

## Billes et débris

- `Track/RoadScatter.cs` instancie de vrais grains (`MultiMeshInstance3D`, un par pavé de 8 m et par sorte, recyclés) : billes (canal G de la gomme) et débris (canal B) sont posés par l'hôte (`ScatterPublisher` : tirages, index des triangles, pavés autour du véhicule dans un rayon selon le préréglage), publiés par `FrameView.Scatter` et `IHostBuffers.ScatterBlob` ; le client n'applique que, et ne recharge un pavé que si son empreinte change.

### Construction des pavés en roulant

- Zones d'herbe du circuit : l'hôte les calcule une fois en tâche de fond dès la création de la session (`GrassZoneGrid`, la moitié des cœurs), pendant que Godot précharge sa scène ; `RacingGameRoot.Prepare` attend ensuite le résultat par tranches de 25 ms derrière l'écran de chargement (étape « Herbe du circuit… »), ou d'un bloc sans écran, puis `GrassBlades` pose les deux atlas publiés (sans copie côté client) et les 11 maillages du motif, et remet `StageInfo.GrassZones` à null pour que l'hôte rende les atlas. En course, seuls des nœuds de la réserve changent de zone, de palier et d'ombre. Le temps de chargement et la mémoire GPU (24 octets par point, environ 4 Ko par zone) croissent avec la surface d'herbe ; la ligne `Herbe : N zones, atlas L x H (~X Mo), motif de 2304 touffes en 11 paliers, attendues T ms, posées en P ms` du journal les donne (attente : part du calcul de l'hôte non recouverte par le préchargement).
- En course, `_Process` ne remplit rien : il donne un nœud de la réserve (créé seulement si elle est vide) à chaque zone qui entre dans le rayon et rend ceux des zones qui en sortent (marge comprise), puis `Refresh` n'ajuste que le palier du motif (densité) et `CastShadow`. Un saut de caméra ou un plan du rejeu ne coûte que des changements de transformation et d'uniformes d'instance. Un chargeur qui ne décrit pas les zones (outils de vérification) déclenche une description complète unique au premier `_Process`.
- Coût d'une zone d'herbe : calcul de l'hôte, compté par `GrassZoneGrid.WorstWork` (paires point × triangle de la zone la plus coûteuse). `GrassBlades.TuftsForVerification` rend les pieds des touffes qu'une zone montre, selon le critère du shader, relus dans les atlas posés. Mesure sur la machine : `tools/godot/hitch-lap.ps1`.
- Billes et débris (`RoadScatter`) : les nœuds ne se créent plus en roulant. Le constructeur, appelé à l'assemblage derrière l'écran de chargement, prépare la pile (`WarmSlotCount` : pavés de la bande `2 × ScatterRadius + 8 m` plus 2, fois 1,5, au plus 64 ; Haut 30 m : 23 pavés, soit 46 `MultiMesh`). Pendant 3 images, chaque nœud préparé dessine un grain dégénéré (matrice nulle) : les pipelines des deux matériaux se compilent pendant le chargement, puis les nœuds sont cachés. En course, un pavé prend un nœud de la pile et recopie ses grains. Un virage serré qui demande plus de pavés que la pile en crée encore quelques-uns en roulant. Aucun point d'accroche dans `LoadingScreen` : le coût (quelques ms) tient dans l'assemblage déjà masqué.
- Le dépôt visuel de la surcouche reste dans `RoadState.gdshaderinc` ; les grains ne s'ajoutent qu'à proximité.
- Essai en jeu restant : billes hors trajectoire après quelques tours.

## Effets de compositeur

- Les effets écrits en C# (`CloudShadowEffect`, `HeatHazeEffect`, `MotionBlurEffect`) reçoivent leur rappel de rendu par `Gameplay/Post/RenderCallbackRelay.gd`. Les objets natifs `RenderDataRD` et `RenderSceneDataRD` sont neufs à chaque image : le relais les lit côté GDScript et ne passe à C# que les tampons de scène persistants et des valeurs, sans enveloppe gérée par image.

## Sondes de reflet

- `Track/RoadReflectionProbes.cs` pose une sonde de boîte tous les `RenderQualitySettings.ReflectionProbeSpacing` m le long de la route, toutes créées à l'assemblage, derrière l'écran de chargement (Haut 100 m, Ultra 60 m ; aucune sonde en Bas et Moyen).
- Une sonde est rafraîchie par image, la plus proche de la caméra d'abord, quand la couverture nuageuse ou la pluie varie : la route mouillée et les vitres reflètent le décor lointain, pas seulement le ciel.
- Essais en jeu restants : reflets dans l'eau stagnante, absence de voiture figée dans les reflets de la route.

## Végétation 3D

### Données et nœuds

- Données : `stages/<id>/vegetation.json` (facultatif) liste les arbres en cartes remplacés par des maillages 3D ; `replacesMaterials` nomme les surfaces de carte retirées du décor (un maillage dont toutes les surfaces sont remplacées est caché). Format : [Arbres 3D](../../../../content/stages/README.md#arbres-3d).
- Échelle d'un arbre : `min(heightM / hauteur du modèle, rMaxM / rayon de couronne du modèle)`, bornée de 0,5 à 1,5. Si la couronne dépasse encore `rMaxM`, l'échelle est réduite jusqu'à 0,3 au minimum ; en dessous, l'arbre reste caché.
- `VegetationField` (C#) crée un `MultiMeshInstance3D` par essence, par variante et par niveau (LOD0, LOD1, LOD2 et un quad imposteur à 8 vues, `VegetationImpostor.gdshader`). Les modèles sont `<library>/<essence>/<essence>_v<variante>.glb` avec leur atlas d'imposteur.
- Shader des maillages : `Vegetation.gdshader`. Calque de rendu partagé avec `GrassBlades` : exclu des rétroviseurs.
- Réglages par essence lus dans [species.json](../../../../content/vegetation/README.md) : `foliageNormal`, `fixedCardNormals` (normales de touffe et de couronne gardées au revers des cartes, rétro-éclairage de la mousse abaissé) et `alphaMipScale`. Le chêne de Virginie les utilise : avec le gonflement d'alpha par défaut, ses cartes vues en rasant deviennent des triangles pleins sombres.

### Niveaux de détail

- Le niveau est choisi par le CPU à 10 Hz, ou dès que la caméra s'est déplacée de plus de 4 m, avec 5 % d'hystérésis. Fondu tramé de 0,3 s entre deux niveaux, dont le niveau 3D et l'imposteur.
- Seuils par réglage graphique (`RenderQualitySettings.VegetationLodDistances`), en mètres, LOD0 / LOD1 / LOD2 : Bas 0 / 60 / 150, Moyen 25 / 90 / 200, Haut 40 / 110 / 250, Ultra 60 / 160 / 350. L'imposteur sert au-delà, sans limite de distance (un arbre qui apparaît à l'horizon scintille).
- Ombres jusqu'à LOD1 (LOD2 en Ultra) ; un arbre en LOD0 projette l'ombre de son LOD1 (nœud `_SHADOW`, ombre seule) ; imposteurs sans ombre.

### Stabilité au loin

- Un arbre garde son emplacement dans le tampon MultiMesh de son niveau (`VegetationField.Upload`) : les vecteurs de mouvement de Godot sont calculés par emplacement, et un arbre déplacé papilloterait sous FSR2.
- Textures de `vegetation/` (jonction vers `content/vegetation`, feuilles, écorce, atlas d'imposteurs) : importées avec mipmaps (`mipmaps/generate=true`, posé par `build-vegetation.ps1` et vérifié par `verify_vegetation.gd`), sans quoi les arbres lointains scintillent. Les mipmaps moyennent l'alpha des feuilles : `Vegetation.gdshader` le regonfle selon le niveau de mipmap (`alpha_mip_scale`, 0,25 par niveau) et resserre sa transition autour du seuil, pour un feuillage plein à toute distance.
- Le contrôle `verify_vegetation.gd` échoue si une essence manque à `species.json`, si une texture d'essence est sans mipmaps, si les arbres posés ne sont pas ceux de `vegetation.json`, si une surface remplacée reste visible ou si une couronne coupe le couloir de l'axe.

Génération : [tools/content/blender/vegetation](../../../../tools/content/blender/vegetation/README.md). Extraction des cartes : [extract_card_trees.py](../../../../tools/content/assetto_corsa/extract_card_trees.py).

## Finesse et distance du décor

`StageMaterials.ApplyScenery` (`StageMaterials.Scenery.cs`) agit sur le décor du GLB du circuit dès son chargement, avant tout remplacement de matériau, selon deux réglages propres à Godot (groupe « Monde » du launcher) :

- `GodotSceneryDetail` (« Décor : finesse des modèles », 12 à 100 %) : biais de niveau de détail des maillages (`LodBias` = valeur / 100). Les niveaux de détail et maillages d'ombre générés à l'import du GLB arrivent plus tôt, dans la vue, les ombres et les rétroviseurs.
- `GodotSceneryDistance` (« Décor : distance des petits objets », illimitée ou 100 à 800 m) : fin d'affichage, ombre comprise, des maillages dont la plus grande dimension ne dépasse pas `SceneConstants.SmallSceneryMeters` (10 m, publié par l'hôte).
- `TracksideDistance` (« Petits objets de bord de piste : distance », 30 à 150 m, commun avec Unreal) : `TracksideField` multiplie ses distances de détail (paliers 30 et 90 m, distances propres des modèles, piles de pneus) par valeur / `SceneConstants.TracksideFarLodMeters` ; les `wf_*` s'arrêtent donc à la valeur. Auto : facteur 1.
- `TracksideScatter` (« Cailloux et débris en bord de piste », 0 à 150 %, commun avec Unreal) : part des `wf_*` gardés à la pose, par un tirage fixe sur leur rang ; 150 % vaut 100 %.
- `TracksideShadows` (« Ombres du bord de piste », commun avec Unreal) : 0 coupées, 1 seul le palier de détail proche (LOD0, environ 30 m) porte une ombre, 2 toutes (Auto : LOD0 et LOD1 des objets isolés, LOD0, LOD1 et colonnes des piles de pneus). Unreal n'ayant pas d'ombre par distance sur un composant, 1 y vaut 2.
- `TracksideFarLimit` (« Objets de bord de piste : limite d'affichage », commun avec Unreal, décidé par l'hôte : 400 m, sans limite en Ultra) : fin du LOD2 des objets isolés et des colonnes de piles ; 0 sans limite. Sebring en survol, Haut : 250 m retire environ un quart des appels de dessin (1 761 → 1 318 en moyenne), médiane 8,35 → 7,05 ms.
- Niveau du décor (`SceneryLevel`, réglage hôte) : quand aucun choix fin n'existe, il fixe `VegetationDistance`, `GrassDensity`, `GodotSceneryDetail`, `GodotSceneryDistance`, `TracksideScatter`, `TracksideDistance`, `TracksideShadows` et `TracksideFarLimit`. Le client lit les valeurs publiées par l'hôte (`RenderSettingsApply.Published`, `EffectiveRenderSetting`), jamais le niveau ; `Auto` (hôte sans décision) garde le préréglage de qualité.

Préréglage : 100 % et illimitée à toutes les qualités, donc rien ne change par défaut. Restent intacts les maillages d'un matériau de route ou de vibreur publié, du rôle `road`, de sol, d'herbe ou multicouche, et ceux qui ont déjà une portée de visibilité ou un biais ; `KeepFullDetail` passe ensuite et prime. Le bord de piste, les arbres et l'herbe en brins, ajoutés après, ne sont pas concernés. Journal : `DECOR id finesse=… distance=… simplifies=n masques=n`. Mesure du coût : `tools/godot/perf-ablation.ps1 -ShadowCasters`.

`StageMaterials.MarkSmallScenery` pose en plus le calque 13 (`SmallSceneryLayer`) sur les maillages de moins de `SmallSceneryMeters` (hors matériaux de sol), indépendamment des deux réglages ci-dessus ; avec `MirrorContent` = 1, `VehicleMirrors` retire ce calque du masque de visée de ses caméras (calculé une fois à la création). Journal : `DECOR id calque_petits=n`. Les adversaires sont sur leur propre calque (`OpponentRenderLayer`, bit 14) et restent visibles dans les rétroviseurs.

## Ombres lointaines

- `Track/FarHeightField.cs` lit `stages/<id>/far_height.bin` (cuit par `tools/godot/bake-far-height.ps1 -Stage <id>`, voir [Importer un circuit Assetto Corsa](../../../../docs/import-circuit-assetto-corsa.md#2-commande-unique)) ; sans fichier, aucun effet.
- Le terme est ajouté dans `CloudShadowEffect` par une marche de `RenderQualitySettings.FarShadowSteps` pas (24 en Haut, 48 en Ultra) vers le soleil, fondue entre 0,8 et 1 fois `DirectionalShadowMaxDistance`.
- `tools/godot/capture-track-render.ps1 -Debug lointain` affiche l'occlusion seule (gris, ciel noir) ; le raccord se règle sur la vue `ligne`.
- Essai en jeu restant : raccord des ombres vers 325 m (150 m en Bas, 200 m en Moyen, 500 m en Ultra).

## Oiseaux

- `Birds/` : `BirdField` (MultiMesh par espèce, ombre du seul groupe au sol en lod0) est créé seulement si `StageSceneInfo.Birds` n'est pas vide ; `Bird.gdshader` déforme ailes et tête par instance ; `BirdFieldProbe` est le jeu d'essai.
- Les positions viennent de `rg_host_birds` (`view.bird_count` d'abord) ; aucun fichier `wildlife.json` n'est ouvert côté client.
