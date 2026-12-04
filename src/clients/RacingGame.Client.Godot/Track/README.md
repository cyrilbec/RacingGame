# Piste côté client

## Gomme visible

Lorsque la session possède un état de gomme, une surcouche transparente est construite en arrière-plan à partir des triangles physiques d'asphalte et de vibreur. Elle utilise les coordonnées de route et ne modifie pas les matériaux importés. Une texture RGB est actualisée au plus quatre fois par seconde depuis les instantanés publiés par la simulation : gomme, billes, puis débris. La gomme s'assombrit et devient plus lisse quand elle est humide ; les billes apparaissent en grains clairs, tandis que les débris forment un dépôt granuleux brun-gris, opaque à 70 % de leur niveau et très rugueux. L'instantané conserve le canal RG8 gomme/billes existant et publie les débris dans un tableau parallèle, absent des anciens lecteurs étant traité comme nul. Essai en jeu restant : sortie dans l'herbe puis retour en piste, pour vérifier la trace de dépôt.

## Piste mouillée

`RubberOverlay` accepte aussi l'état d'eau (`HostBuffers`) : sans état de gomme, la surcouche existe quand même. Une texture R8 (mêmes blocs de 16 384 stations que la gomme) suit la révision `FrameView.Ground.WaterRevision`

- le shader décode `h = 5 mm · (v/255)²`, interpole `h` entre les quatre cellules, calcule `w = 1 − exp(−h/H0)` puis assombrit (`1 − 0,35 w`), baisse la rugosité (0,05) et, au-delà de 1 mm, trace une eau stagnante (rugosité 0,02, ondulations dont la densité suit l'intensité). La gomme devient plus brillante avec `w`. Hors bande, l'uniforme global `rg_offroad_wetness` (`project.godot`, `[shader_globals]`) assombrit `TerrainSurface`, les sols teintés d'`AcMultilayer`, l'herbe (sol et brins) et la terre par `wet_ground` (`WetGround.gdshaderinc` : teinte × `(1 − 0,5 w)`, saturation × `(1 + 0,25 w)`) ; les surfaces en dur que la carte ne couvre pas (`AcMultilayer` en mode modulate, `RoadSurface` : dégagements, bas-côtés bétonnés, route au-delà de la demi-largeur de la carte, ±12 m à Sebring) reçoivent un film `w = rg_offroad_wetness` (`paved_wet_film`, fondu sur 1,5 m au bord de la bande). Les décalques de route transparents (`road_materials.json`, alpha à prépasse de profondeur : bords, dégagements, joints, lignes de Sebring) passent à `RoadDecal.gdshader` : eau et film, sans gomme ni détail d'asphalte. Un multicouche en mode replace (herbe, terre) n'est jamais traité comme route, même listé (`ac_ml_26`, herbe des bas-côtés de Sebring) : pas de flaques sur l'herbe. `WeatherLook` (Assembly) applique `FrameView.Weather.Look`, calculé par `HostWeatherLook` côté hôte : soleil × `(1 − 0,8 · nuages)`, ambiance plus froide, ciel gris par le brouillard, visibilité de 2 km à 300 m, lissage sur 2 s
- sans état d'eau, rien n'est écrit. `tools/godot/verify_wet_track.gd` (banc `WetTrackVerifier`) produit les captures `artifacts/pluie/`. Carrosserie : aucun paramètre de vernis n'existe, rien n'est appliqué. Essais en jeu restants : scintillement, alignement des flaques, reflets (les surfaces blendées ne reçoivent pas le SSR), aspect du ciel gris.

## Pluie et pare-brise

`Gameplay/RainParticles.cs` : particules GPU en traînées (shader inclus) dans une boîte de 30 m centrée sur la caméra, `Amount` = 20 000 (`MaxParticles`) et `AmountRatio` = intensité lissée de `FrameView.Weather.Rain01` ; émetteur en repère local, vitesse = chute de 9 m/s moins la vitesse de la caméra, donc les traînées s'inclinent avec l'air relatif ; aucune particule ne se dessine dans la boîte de la carrosserie (`VehicleView.RainRejectBox`). Sans pluie, l'émetteur est arrêté et masqué.

`Vehicle/WindscreenRain.cs` + `WindscreenDrops.gdshader` : `WindscreenWater` avancé à l'heure de présentation (angles des balais de `VehicleWiper.DisplayAnglesRad`, air relatif de la caisse, taux de pluie de la météo) ; le shader est la surcouche matérielle du maillage `visual.nodes.windshield` (un nœud avec plusieurs maillages est accepté). Il lit la couverture par secteur de balai (`coverage[128]`, géométrie `blade_rows`) et `unswept` hors zone, dessine des gouttes procédurales qui réfractent l'écran et glissent selon `FlowDirectionGlass`, et un film flouté. La surcouche est retirée quand la vitre est sèche. Pas de gouttes sur l'objectif en vue extérieure.

Uniformes poussés par `WindscreenRain.Push` (plan pluie-pare-brise, prompt 03) : `big_offset`, `small_offset`, `big_velocity`, `small_velocity` (cellules par unité de temps), `renew_phase`, `blade_*` (charge et sens des lames), `edge_water` (bord net) et `since_wipe` (temps depuis le passage) ; `time_s` et `flow` sont supprimés. `WindscreenRain.Step(dt, air, specificForce)` avance `WindscreenWater` ; `VehicleView.SetWind(Vector3)` transmet le vent. `WindscreenRain.WindWorldMps` reste à zéro : il n'existe pas encore de source de vent. Le shader (prompt 04) calcule en un seul passage sur les balais : bord net de la lame, bourrelet d'eau poussée devant elle, dépôt en fin de course, traces derrière, et coupe la zone balayée ; deux lectures de `screen_tex`, aucun `discard`. Les gouttes glissent par taille (grosses et petites) selon leurs vitesses.

Contrôle : `tools/godot/verify_rain_render.gd` (affichage requis, inscrit dans `tools/verify.ps1`) : vue intérieure sous I 60, nombre de particules proportionnel, couverture lue dans les uniformes égale à celle de `WindscreenWater`, balais arrêtés puis rapides ; captures dans `artifacts/pluie/`. Essais en jeu : lisibilité de la piste à travers la vitre, synchronisation du balai et de l'effacement, aspect des traînées, absence de gouttes dans l'habitacle en vue chase.

## Traces de glisse

Les échantillons de session alimentent des rubans par roue, conservés dans 16 maillages recyclés de 2 048 segments. Le script `tools/godot/verify_skidmarks.gd` contrôle les rubans synthétiques sur Imola et produit une capture. Essais en jeu restants : freinage roues bloquées, ABS, dérive et passage sur vibreur.

## Sols meubles (sable, gravier, herbe)

- `StageMaterials.ApplySoil` remplace les matériaux opaques dont le nom contient `sand`, `sabbia`, `gravel`, `ghiaia` ou `kies` par `SoilGround.gdshader` : relief procédural en parallax occlusion (bosses, ondulations, cailloux, paillettes), projection monde XZ, texture d'origine conservée. La teinte moyenne de chaque sol alimente `SoilPalette` (couleur des projections).
- `SoilRutField` : ornières creusées par les roues (`VehicleTireEmissions`), tuiles de 5,12 m conservées pendant la tentative, fenêtre de 41 m publiée par les uniformes globaux `rg_soil_ruts` et `rg_soil_ruts_window`. Purement visuel.
- Projections de sol (`VehicleTireEmissions`) : voile de grains fins (`Vehicle/SoilGrain.gdshader`, couverture conservée sous le pixel), nappes, mottes, poussière éclairée, bouffées à l'impact. Les grains retombent sur un champ de hauteur qui suit la voiture et ne lit que le calque `StageMaterials.GroundLayer`.
- Godot 4.7 : la couleur passée à `EmitParticle` est écrasée par celle du `ParticleProcessMaterial`, et `EmitParticle` n'alimente pas un shader `particles` écrit à la main. La teinte se règle donc sur les matériaux de process de chaque roue.

### Herbe

- `StageMaterials.ApplyGrass` (après `ApplySoil`) reconnaît les matériaux dont le nom contient `grass`, ou `erba` en début de mot (`TRUCK_TRAILERBACK` n'est pas de l'herbe), ainsi que les multicouches AC dont la première couche active est une texture d'herbe (`ac_ml_8` de Sebring : `Grass_Bermuda.jpg`). Les matériaux opaques passent à `GrassGround.gdshader` : texture d'origine aux UV du maillage, zones sèches ou vertes, touffes, normales fibreuses, assombrissement mouillé. Ceux d'`AcMultilayer.gdshader` gardent leur shader. La teinte moyenne alimente `SoilPalette` (`Grass`).
- `GrassBlades` : touffes de 8 brins en `MultiMeshInstance3D` sur les triangles d'herbe (grille de 12,5 cm, environ 510 brins/m²), pavés de 6 m recyclés dans un rayon de 28 m, éclaircies au-delà de 9 m (25 % des touffes à 24 m), ombres à moins de 5 m, vent dans `GrassBlades.gdshader`. Calque `GrassBlades.RenderLayer`, exclu des rétroviseurs et du champ de hauteur des projections.
- `GrassDamageField` : herbe couchée dans le sens du passage, arrachée (terre à nu) quand la roue glisse ; fenêtre de 41 m publiée par les uniformes globaux `rg_grass_damage` et `rg_grass_damage_window`, lus par le sol et les brins (`GrassCommon.gdshaderinc`). Purement visuel.
- Projections (`VehicleTireEmissions.Grass.cs`, `Vehicle/GrassDebris.gdshader`) : miettes de terre, mottes coiffées de gazon qui rebondissent, lambeaux de brins qui tournoient et retombent lentement, peu de poussière au sec ; au-delà de 0,35 d'humidité hors piste, gerbes de boue, sans poussière et avec peu de rebond.
- À contrôler en jeu : rendu du sol et des brins sur Imola et Sebring, cadence en vue cockpit (60 i/s), brins qui perceraient un vibreur ou l'asphalte, sillages couchés et arrachés, projections au sec et sous la pluie.

## Familles de matériaux et feuillage

- `StageMaterials.ApplyFamilies` (après `ApplyRoad`, Ultra seul : `RenderFeature.SurfaceFamilies`) remplace les matériaux opaques classés par `stages/<id>/materials_look.json` (regex, première famille gagnante ; `SurfaceFamilies.cs` définit béton, métal, pneus) par `TrackSurface.gdshader` (`TrackSurfaceTwoSided.gdshader` si le GLB est double face) : projection biplanaire de `SurfaceDetail.gdshaderinc`, pluie (`rg_offroad_wetness`). Textures CC0 dans `assets/textures/beton/` et `metal/` (mipmaps et compression VRAM réglés dans leurs `.import`). Journal : `FAMILLES <id> beton=n metal=n pneus=n`.

Feuillage : `StageMaterials.Foliage.cs` applique `Foliage.gdshader` (`FoliageTwoSided.gdshader` pour les faces doubles) ; le vent et l'absence de fantôme FSR2 se contrôlent en jeu.

## État de route dans les matériaux

- `RoadState.gdshaderinc` (`road_state_apply`) applique gomme, billes, débris, eau et eau stagnante directement aux matériaux opaques de `RoadSurface.gdshader`, pour que le SSR s'applique ; `RubberOverlay.gdshader` garde le mélange alpha en repli.
- Les uniformes `rg_road_*` (`project.godot`, `[shader_globals]`) sont valeur nulle par défaut : sans données, rien ne change.
- `RoadStateTextures.cs` publie les textures et valeurs, au plus toutes les 0,25 s, quand la révision gomme ou eau change.
- `RoadState.gdshaderinc` : `debug_mode = 1` donne les coordonnées (bandes de 5 m, lignes de 1 m), `2` le classement (route vert, vibreur bleu).

## Asphalte et vibreurs

- Textures Poly Haven CC0 (`asphalt_02` ou premier `asphalt_*` disponible, 2k) dans `assets/textures/asphalt/`, avec `ATTRIBUTION.md`.
- `AsphaltDetail.gdshaderinc` ajoute le détail d'asphalte aux surfaces de route, vibreurs compris, sans modifier les textures importées.
- Essai en jeu restant : lecture de l'asphalte sous la pluie et sur les vibreurs à vitesse de course.

## Billes et débris

- `Track/RoadScatter.cs` instancie de vrais grains (`MultiMeshInstance3D`) là où la simulation publie des billes (canal G de la gomme) et des débris (canal B), en pavés de 8 m autour de la caméra.
- Le dépôt visuel de la surcouche reste dans `RoadState.gdshaderinc` ; les grains ne s'ajoutent qu'à proximité.
- Essai en jeu restant : billes hors trajectoire après quelques tours.

## Sondes de reflet

- `Track/RoadReflectionProbes.cs` pose une sonde de boîte tous les `RenderQualitySettings.ReflectionProbeSpacing` m le long de la route, créées 4 par image après le chargement.
- Une sonde est rafraîchie par image, la plus proche de la caméra d'abord, quand la couverture nuageuse ou la pluie varie : la route mouillée et les vitres reflètent le décor lointain, pas seulement le ciel.
- Essais en jeu restants : reflets dans l'eau stagnante, absence de voiture figée dans les reflets de la route.

## Végétation 3D

- Données : `stages/<id>/vegetation.json` (facultatif) liste les arbres en cartes remplacés par des maillages 3D : essence, position, échelle et rotation ; `replacesMaterials` nomme les surfaces de carte retirées du décor.
- `VegetationField` (C#) crée un `MultiMeshInstance3D` par variante et par niveau (3 variantes × LOD0, LOD1, LOD2) et, au-delà de `D[IMP]`, un quad imposteur (`VegetationImpostor.gdshader`).
- Shader des maillages : `Vegetation.gdshader`. Fondu CPU de 0,3 s entre le niveau 3D et l'imposteur.
- Un arbre garde son emplacement dans le tampon MultiMesh de son niveau (`VegetationField.Upload`) : les vecteurs de mouvement de Godot sont calculés par emplacement, et un arbre déplacé papilloterait sous FSR2.
- Textures de `vegetation/` (feuilles, écorce, atlas d'imposteurs) : importées avec mipmaps (`mipmaps/generate=true`), sans quoi les arbres lointains scintillent. Les mipmaps moyennent l'alpha des feuilles : `Vegetation.gdshader` le regonfle selon le niveau de mipmap (`alpha_mip_scale`, 0,25 par niveau) et resserre sa transition autour du seuil, pour un feuillage plein à toute distance.
- Seuils par réglage graphique (`RenderQualitySettings.VegetationLodDistances`, Bas, Moyen, Haut, Ultra) ; Haut : LOD0 40 m, LOD1 110 m, LOD2 250 m, imposteur au-delà, sans limite (un arbre qui apparaît à l'horizon scintille). Ombres jusqu'à LOD2 (LOD1 en Bas).
- Imposteurs sans ombre. Le contrôle `verify_vegetation.gd` échoue si une couronne coupe le couloir de l'axe.
- Génération : [tools/content/blender/vegetation](../../../../tools/content/blender/vegetation/README.md). Extraction des cartes : [extract_card_trees.py](../../../../tools/content/assetto_corsa/extract_card_trees.py).

## Ombres lointaines

- `Track/FarHeightField.cs` lit `stages/<id>/far_height.bin` (cuit par `tools/godot/bake-far-height.ps1`, voir `docs/import-circuit-assetto-corsa.md`) ; sans fichier, aucun effet.
- Le terme est ajouté dans `CloudShadowEffect` par une marche de `RenderQualitySettings.FarShadowSteps` pas (24 en Haut, 48 en Ultra) vers le soleil, fondue entre 0,8 et 1 fois `DirectionalShadowMaxDistance`.
- `-Debug lointain` affiche l'occlusion seule (gris, ciel noir) ; le raccord se règle sur la vue `ligne`.
- Essai en jeu restant : raccord des ombres vers 325 m (500 m en Ultra).
