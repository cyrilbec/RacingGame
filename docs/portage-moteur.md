# Portage vers un autre moteur

Guide pour un client Unreal ou Unity qui reprend la frontière `GameHost` (`RacingGame.Host`). Le cœur, la logique pure (`RacingGame.Frontend`) et la façade (`RacingGame.Host`) ne référencent pas Godot. Ce qui suit décrit ce qui se réutilise, le contrat de rendu des shaders Godot à réécrire, les dégâts visuels, puis les cibles prévues et les points ouverts.

Sources : `docs/ARCHITECTURE.md` (points d'extension, autre client), `src/RacingGame.Host/FrameView.cs`, `src/clients/RacingGame.Client.Godot/` (shaders et scripts qui les alimentent).

## 1. Ce qui se réutilise tel quel

- **Tout sauf l'image et la transmission des entrées** : simulation, solveur, session, commandes et retour de force (`HostControls`), pause, options, audio FMOD, dossier utilisateur (projets `RacingGame.*`, à l'exception du client Godot `src/clients/RacingGame.Client.Godot`). Le launcher (`RacingGame.Launcher`) règle la partie pour tous les moteurs.
- **`RacingGame.Frontend`** : calculs purs (repères `EngineCoordinates`, caméras `CameraRig`, météo `WeatherLookModel`, géométrie de gomme `RubberOverlayGeometry`, réglages JSON, catalogues).
- **`RacingGame.Host`** : `GameHost` (création, composition, `Start`, `Tick`, `SendAction`, `Dispose`), `HostOptions`, `FrameView`, `HostBuffers`, `SessionInfo`, `HostCommands`, `HostEvents`, `HostSettings`, `HostControls`, `NotifyKeyPress`, `SetFocused`, `NotifyPointer` (surfaces décrites dans [src/RacingGame.Host/README.md](../src/RacingGame.Host/README.md)).
- **Données** : `vehicle.json`, `stage.json`, `terrain.bin`, `rubber.bin`, `water.bin`, rejeux (`.rgreplay`), profils et réglages JSON.

Le moteur fournit seulement : fenêtre, rendu, l'affichage de `FrameView` et la transmission des touches, du focus et de la souris. Aucune décision sur une touche, aucun menu, aucun réglage, aucun audio côté moteur.

Adversaires : `FrameView.Opponents` (31 au plus) et `SessionInfo.Opponents` portent la pose interpolée au même retard que le joueur et la rotation des roues calculée par l'hôte. Le client les affiche sans lire le solveur ; une cible Unreal ou Unity les affiche de la même façon.

**Pause liée au launcher** : le moteur obtient le launcher en passant le nom du tube à `HostOptions.LinkName` (Godot : `--link <nom>` ; Unreal : `-link=<nom>` ; le launcher le passe par `{link}` dans les arguments du moteur). Sans nom, ou si le launcher ne répond pas, la pause reste autonome. Rien d'autre à écrire : connexion, messages et premier plan sont dans `Host` ([lien](../src/RacingGame.Host/README.md#lien-avec-le-launcher)).

## 2. Contrat de rendu

Pour chaque uniforme : type, unité, source (champ de `FrameView` ou `HostBuffers`, donnée de package, constante ou calcul client) et rôle. Une source inconnue est notée « à identifier ». Les lignes sont celles des déclarations `uniform` (`global` et `instance` inclus) du fichier. Quand un titre annonce un nombre d'uniformes différent de celui du fichier, le nombre exact est donné sous le titre. Ce contrat ne couvre que les shaders ci-dessous : les autres shaders du client (route, sol, végétation, ciel, carrosserie, filet de vitre, finition filmique) n'y sont pas décrits.

### 2.1 `src/clients/RacingGame.Client.Godot/Track/AcMultilayer.gdshader`

Le fichier déclare 25 uniformes, dont `road_state` et `road_kind`.

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `base_tex` | sampler2D | — | donnée de package (texture de base de la piste, `StageMaterials.cs`) | Base de route, mode « modulate » |
| `mask_tex` | sampler2D | — | donnée de package (masque RGBA) | Dosage des quatre couches par UV |
| `layer_r` | sampler2D | — | donnée de package (couche R) | Détail répété |
| `layer_g` | sampler2D | — | donnée de package (couche G) | Détail répété |
| `layer_b` | sampler2D | — | donnée de package (couche B) | Détail répété |
| `layer_a` | sampler2D | — | donnée de package (couche A) | Détail répété |
| `detail_normal` | sampler2D | — | donnée de package (`normal`, `StageMaterials.cs`, `Multilayer`) | Relief de détail |
| `use_base` | bool | — | donnée de package (`hasBase`, `StageMaterials.cs`, `Multilayer`) | Active la texture de base |
| `replace_base` | bool | — | donnée de package (`replaceBase`, vrai par défaut) | Le détail remplace la base (sols teintés) |
| `use_normal` | bool | — | donnée de package (texture normale présente, `StageMaterials.cs`, `Multilayer`) | Active le relief |
| `layer_enabled` | vec4 | 0 / 1 par couche | donnée de package (`layerEnabled`, `StageMaterials.cs`, `Multilayer`) | Couche présente ou absente |
| `layer_tile` | vec4 | répétitions par UV | donnée de package (`layerTile`, `StageMaterials.cs`, `Multilayer`) | Échelle de chaque couche |
| `detail_mean` | float | 0 à 1 (luminance) | donnée de package (`detailMean`, défaut 0,5) | Luminance moyenne des couches actives |
| `detail_strength` | float | 0 à 2 | donnée de package (`detailStrength`, défaut 0,8) | Intensité du grain (magicMult) |
| `normal_tile` | float | répétitions par UV | constante du shader (8,0) | Échelle du relief |
| `normal_strength` | float | 0 à 2 | constante du shader (0,6) | Intensité du relief |
| `normal_flip_green` | bool | — | constante du shader (faux) | Inversion du canal vert |
| `roughness_base` | float | 0 à 1 | donnée de package (`roughness`, défaut 0,9) | Rugosité de base |
| `fresnel_c` | float | 0 à 1 | donnée de package (`fresnelC`, défaut 0) | Intensité du reflet de bord |
| `fresnel_exp` | float | 0,5 à 16 | donnée de package (`fresnelExp`, défaut 6) | Exposant du reflet de bord |
| `specular_level` | float | 0 à 1 | constante du shader (0,3) | Niveau spéculaire |
| `anti_tiling` | float | 0 à 1 | constante du shader (1,0) | Brouillage de la répétition |
| `rg_offroad_wetness` (global) | float | 0 à 1 | `FrameView.Weather.Look.OffRoadWetness` (calculé par `HostWeatherLook`) | Humidité hors piste |
| `road_state` | bool | — | donnée de package : vrai pour un matériau de route ou de vibreur listé dans `road_materials.json` qui garde sa base (`replace_base` faux ; `StageMaterials.Road.cs`, `ApplyRoad`) | Applique l'état de route (gomme, eau) lu dans les uniformes globaux `rg_road_*` (section 2.2) |
| `road_kind` | float | 0 route, 1 vibreur | donnée de package, `road_materials.json` (`StageMaterials.Road.cs`, `ApplyRoad`) | Nature de la surface : détail d'asphalte ou de vibreur, eau stagnante réduite à 30 % sur la peinture du vibreur |

### 2.2 `src/clients/RacingGame.Client.Godot/Track/RubberOverlay.gdshader`

Le shader ne déclare aucun uniforme propre : il lit les six uniformes globaux `rg_road_*` publiés par `RoadStateTextures.cs` et décrits dans `RoadState.gdshaderinc`, que lisent aussi `RoadSurface.gdshader`, `RoadDecal.gdshader` et `AcMultilayer.gdshader` (`road_state`). C'est la surcouche de repli de la route : elle n'est installée que si aucun matériau de route n'applique déjà l'état. Les cartes sont relues dans les tampons de l'hôte quand leur révision change, au plus toutes les 0,25 s.

| Uniforme global | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `rg_road_rubber` | sampler2D (RGBA8 sous Godot, élargi hors du fil de scène depuis le RGB8 de l'hôte ; A inutilisé) | quantités par cellule (R gomme, G marbles, B débris) | `HostBuffers.RubberTexture` (état de gomme, `TrackRubberState` côté hôte), révision `FrameView.Ground.RubberRevision` | Dépôts de gomme par station et latérale |
| `rg_road_water` | sampler2D (R8) | octet = 255 × √(h / 5 mm) | `HostBuffers.WaterTexture` (état d'eau, `WaterSnapshot`), révision `FrameView.Ground.WaterRevision` | Profondeur d'eau |
| `rg_road_grid` | vec4 | cellules, cellules, texels, m | `SessionInfo.Stage.Rubber` (`RubberGridInfo.StationCells`, `LateralCells`), `SessionInfo.Stage.RubberTexture` (`Width`), `SessionInfo.Stage.RoadLengthMeters` | Cellules en station, cellules latérales, largeur de la texture de gomme, longueur de route (bouclage des stations) |
| `rg_road_grid_b` | vec4 | m, cellules, cellules, texels | `RubberGridInfo.HalfWidthMeters`, `SessionInfo.Stage.Water` (`WaterGridInfo.StationCells`, `LateralCells`), `SessionInfo.Stage.WaterTexture` (`Width`) | Demi-largeur de la surcouche de gomme, cellules en station et latérales de l'eau, largeur de la texture d'eau |
| `rg_road_water_look` | vec4 | m, 0 à 1, m, 0 à 1 | `WaterGridInfo.HalfWidthMeters` ; `wetness` : propriété `RubberOverlay.Wetness` (à identifier : aucune affectation trouvée dans le client) ; `WaterGridInfo.WetnessReferenceMeters` ; intensité d'eau `FrameView.Weather.HudIntensityPercent / 100` (`RacingGameRoot.cs`) | Demi-largeur de la nappe d'eau, humidité de la gomme (rugosité), H0 de w = 1 − exp(−h / H0), densité des ondulations |
| `rg_road_flags` | vec4 | — | présence des grilles (faux sans grille de gomme ou d'eau) ; mode de diagnostic `RoadStateTextures.SetDebugMode` | `has_rubber`, `has_water`, `debug_mode` (0 aucun, 1 coordonnées, 2 classement), réservé |

### 2.3 `src/clients/RacingGame.Client.Godot/Track/SkidMark.gdshader`

Aucun uniforme. Le shader ne reçoit que les sommets (`UV`, `COLOR`) et la distance caméra calculée dans `vertex()`. Les traces sont des maillages produits par `SkidMarkRenderer.cs`.

### 2.4 `src/clients/RacingGame.Client.Godot/Track/TerrainSurface.gdshader`

Le shader n'est chargé par aucun script du client (`GD.Load` absent, seule mention : `Track/README.md`). Les sources des paramètres de géométrie sont donc à identifier.

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `road_half_width` | float | m | à identifier | Demi-largeur de la route |
| `shoulder_edge` | float | m | à identifier | Bord de l'accotement |
| `stage_length` | float | m | à identifier | Longueur de la spéciale |
| `village` | vec2 | m (abscisses début, fin) | à identifier | Intervalle sans marquage au centre |
| `asphalt_color` | vec3 (sRGB) | — | constante du shader (0,200 ; 0,216 ; 0,239) | Couleur de l'asphalte |
| `wear_color` | vec3 (sRGB) | — | constante du shader | Couleur de l'usure |
| `paint_color` | vec3 (sRGB) | — | constante du shader | Couleur de la peinture |
| `shoulder_color` | vec3 (sRGB) | — | constante du shader | Couleur de l'accotement |
| `alpine_color` | vec3 (sRGB) | — | constante du shader | Couleur de la végétation |
| `rock_color` | vec3 (sRGB) | — | constante du shader | Couleur de la roche |
| `curb_red` | vec3 (sRGB) | — | constante du shader | Couleur des bordures |
| `rg_offroad_wetness` (global) | float | 0 à 1 | `FrameView.Weather.Look.OffRoadWetness` | Humidité hors piste |

### 2.5 `src/clients/RacingGame.Client.Godot/Vehicle/TireDeformation.gdshader`

Le fichier déclare 20 uniformes, dont `tyre_wear01` et `tyre_temp_c`. Les uniformes `instance` sont posés par `VehicleTireDeformation.cs` par roue, ceux de matériau une fois par pneu. La forme vient de `FrameView.Tyres.Shapes` (calculée par l'hôte avec `TireDeformationVisualizer`, `src/RacingGame.Physics/Presentation`) : le moteur la reçoit publiée, sans reproduire ce calcul.

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `tire_center` (instance) | vec3 | m (repère du maillage) | repère de roue : `inverse * wheel.Origin` (`VehicleTireDeformation.cs`, `Apply`) | Centre de roue |
| `tire_axle` (instance) | vec3 | unitaire | repère de roue (`VehicleTireDeformation.cs`, `Apply`) | Axe de roue, vers la gauche du véhicule |
| `tire_forward` (instance) | vec3 | unitaire | repère de roue (`VehicleTireDeformation.cs`, `Apply`) | Avant de la roue |
| `tire_down` (instance) | vec3 | unitaire | repère de roue (`VehicleTireDeformation.cs`, `Apply`) | Vers le sol |
| `tire_shape` (instance) | vec4 | m, m, m, rad | `FrameView.Tyres.Shapes` (calculé par l'hôte, `TireDeformationVisualizer`) ; pose dans `VehicleTireDeformation.cs` | Écrasement radial, décalage latéral, longitudinal, inclinaison |
| `tire_geometry` (instance) | vec4 | m, m, m, sans dimension | géométrie mesurée sur le maillage (`VehicleTireDeformation.cs`, `Apply`) | R, Rb, W, kb |
| `tire_control` (instance) | vec4 | 0 / 1, sans dimension | activation et `cosInfluence` (`VehicleTireDeformation.cs`, `Apply`) | Active la déformation, cInf |
| `tyre_wear01` (instance) | float | 0 neuf à 1 usé | `FrameView.Tyres.Wear01` par roue, 0 si l'usure n'est pas publiée (`VehicleTireDeformation.cs`) | Assombrit l'albédo (jusqu'à −15 %) |
| `tyre_temp_c` (instance) | float | °C (0 = inconnue) | `FrameView.Tyres.TemperatureC` par roue (`VehicleTireDeformation.cs`) | Gomme chaude plus brillante (rugosité × 0,8 entre 60 et 100 °C) |
| `albedo_color` | vec4 | — | matériau d'origine du GLB (`VehicleTireDeformation.cs`, `Convert`) | Couleur de base |
| `albedo_texture` | sampler2D | — | matériau d'origine du GLB (`Convert`) | Texture de base |
| `roughness` | float | 0 à 1 | matériau d'origine (`Convert`) | Rugosité |
| `roughness_texture` | sampler2D | — | matériau d'origine (`Convert`) | Texture de rugosité |
| `roughness_texture_channel` | vec4 | — | matériau d'origine (`Convert`) | Canal de la texture de rugosité |
| `metallic` | float | 0 à 1 | matériau d'origine (`Convert`) | Métallique |
| `use_normal` | bool | — | présence de la texture normale (`Convert`) | Active la normale |
| `normal_texture` | sampler2D | — | matériau d'origine (`Convert`) | Texture normale |
| `normal_scale` | float | sans dimension (−16 à 16) | matériau d'origine (`Convert`) | Intensité de la normale |
| `uv1_scale` | vec3 | sans dimension | matériau d'origine (`Convert`) | Échelle UV |
| `uv1_offset` | vec3 | sans dimension | matériau d'origine (`Convert`) | Décalage UV |

### 2.6 `src/clients/RacingGame.Client.Godot/Vehicle/WindscreenGlass.gdshader` et `WindscreenDrops.gdshader`

L'hôte simule l'eau (`WindscreenBuffer`, décrit par `SetWindscreen`) ; `WindscreenRain.cs` et `WindscreenDropRaster.cs` lisent `IHostBuffers.Windscreen`. Les gouttes sont rastérisées dans un `SubViewport` (`WindscreenDrops.gdshader`, un quad par goutte, R hauteur en mm, G masque) que `WindscreenGlass.gdshader` lit comme calque de la vitre.

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `screen_tex` | sampler2D (`hint_screen_texture`) | — | image écran du moteur | Réfraction et flou de la vitre |
| `model_from_mesh` | mat4 | m | repère du maillage de vitre (`WindscreenRain.Create`) | Passage au repère modèle |
| `glass_origin` | vec3 | m | coin bas-gauche des bornes de la vitre (repère modèle) | Origine de la vitre |
| `glass_x`, `glass_y` | vec3 | unitaire | `(1, 0, 0)` et pente de la vitre (`normalize(0, Size.Y, Size.Z)`) | Axes de la vitre |
| `glass_size` | vec2 | m | largeur et longueur de pente des bornes | Taille de la vitre |
| `drop_tex` | sampler2D | mm (R), masque (G) | `SubViewport` des gouttes, `TexW` = 2048 | Carte de hauteur |
| `film_tex` | sampler2D (R32F) | µm | `WindscreenFilm.Thickness`, lignes inversées | Épaisseur du film |
| `drop_texel` | vec2 | — | 1/TexW, 1/TexH | Pas de la carte |
| `drop_texel_mm` | vec2 | mm | 1000·W/TexW, 1000·H/TexH | Taille d'un texel, pour la pente |
| `refraction` | float | sans dimension | constante du shader (0,015) | Intensité de la réfraction |
| `film_full_um` | float | µm | constante du shader (40) | Épaisseur du film opaque |
| `film_blur` | float | sans dimension | constante du shader (2,5) | Flou du film d'eau |

`WindscreenDrops.gdshader` : `inv_sin_contact` (1/sin 60°) et `cot_contact` (cot 60°), constantes de l'angle de contact ; rayon de chaque goutte en mm par donnée personnalisée d'instance.

### 2.7 Shaders en ligne

Shaders écrits dans le code C# (`Code = """…"""`), à réécrire avec le même contrat.

**`VehicleMirrors.cs`, `MirrorShader` (2 uniformes)**

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `mirror_texture` | sampler2D | — | `SubViewport` du rétroviseur (`VehicleMirrors.cs`, `Create`) | Image du rétroviseur |
| `mirror_view_projection_0` à `_3` | vec4 × 4 | m | calcul client à partir de la caméra du rétroviseur (`VehicleMirrors.cs`, `UpdateParallelFrustum`) | Colonnes de la matrice de projection de la scène vers l'image (le shader les assemble en mat4 ; un mat4 en Variant alloue au fil principal) |

**`VehicleMirrors.cs`, `ScreenShader` (4 uniformes)**

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `screen_texture` | sampler2D | — | `SubViewport` de la caméra intérieure (`VehicleMirrors.cs`, `Create`) | Image de la caméra arrière |
| `screen_center` | vec3 | m | calcul client (`VehicleMirrors.cs`, `UpdateScreen`) | Centre de l'écran |
| `axis_u` | vec3 | unitaire, mis à l'échelle de la demi-largeur | calcul client (`VehicleMirrors.cs`, `UpdateScreen`) | Axe horizontal de l'écran |
| `axis_v` | vec3 | unitaire, mis à l'échelle de la demi-hauteur | calcul client (`VehicleMirrors.cs`, `UpdateScreen`) | Axe vertical de l'écran |

**`VehicleHarness.cs`, `HarnessShader` (7 uniformes)**

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `albedo_texture` | sampler2D | — | matériau d'origine du modèle (`VehicleHarness.cs`, `Create`) | Texture de base |
| `albedo` | vec4 | — | matériau d'origine (`VehicleHarness.cs`, `Create`) | Couleur de base |
| `roughness` | float | 0 à 1 | matériau d'origine (`VehicleHarness.cs`, `Create`) | Rugosité |
| `metallic` | float | 0 à 1 | matériau d'origine (`VehicleHarness.cs`, `Create`) | Métallique |
| `torso_offset` | vec3 | m | `modelToMesh * torsoOffset` (`VehicleHarness.cs`, `Present`) | Suivi du torse |
| `height_min` | float | m | boîte du maillage (`VehicleHarness.cs`, `Create`) | Bas du modèle |
| `height_range` | float | m | boîte du maillage, au moins 0,01 m (`VehicleHarness.cs`, `Create`) | Hauteur du modèle |

**`VehicleDashboardDisplay.cs`, `ScreenShader` (4 uniformes)**

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `screen_texture` | sampler2D | — | `SubViewport` du tableau de bord (`VehicleDashboardDisplay.cs`, `Create`) | Image des pages |
| `uv_origin` | vec2 | UV | donnée de package, `configuration.UvOrigin` (`VehicleDashboardDisplay.cs`, `Create`) | Origine de l'écran dans l'UV |
| `uv_size` | vec2 | UV | donnée de package, `configuration.UvSize` (`VehicleDashboardDisplay.cs`, `Create`) | Taille de l'écran dans l'UV |
| `uv_transposed` | bool | — | donnée de package, `configuration.UvTransposed` (`VehicleDashboardDisplay.cs`, `Create`) | Inversion des axes UV |

## 2 bis. Dégâts visuels

Les pièces et formes sont nommées dans le GLB ; un moteur doit retrouver ces noms à l'import (détail dans `docs/degats.md`, section « Modèle 3D » et « Rendu, audio, tableau de bord, réglage »).

- **Formes de déformation** : `dmg_<zone>` pour les dix zones de `DamageZone`, nom = zone avec la première lettre en minuscule : `dmg_front`, `dmg_frontLeft`, `dmg_frontRight`, `dmg_left`, `dmg_right`, `dmg_rearLeft`, `dmg_rearRight`, `dmg_rear`, `dmg_floor`, `dmg_roof` (`DamageSpecs.ZoneName`). Poids = `CrushMeters / maxCrushMeters` de la zone, source `FrameView.Damage.CrushMeters` (indexé par `DamageZone`).
- **Pièces détachables** : `dmg_splitter` (avant) et `dmg_wing` (arrière), masquées quand `FrameView.Damage.SplitterDetached` ou `WingDetached` vaut 1. Le Mercedes-AMG GT3 n'a pas de `dmg_splitter` (lèvre intégrée au pare-chocs) : un moteur doit tolérer l'absence d'une pièce.
- **Remise à zéro** : tous les poids à 0 et pièces visibles quand `FrameView.Damage` est intact.
- **Autres signaux** : `FrameView.Damage.EngineDamage01`, `CoolantFraction01`, `RackOffsetRad`, `BrokenWheelMask`, `EngineSeized`, `DamageWarning` ; le son d'impact se calcule à partir de l'énergie publiée (`docs/degats.md`).

## Faune (oiseaux)

La faune se porte comme le reste : espèces, modèles et `rig.json` arrivent par la description de scène (`birds`), la position et l'état de chaque oiseau par `rg_host_birds` (`rg_bird`, repère du moteur) et `view.bird_count`. Le moteur n'a qu'à instancier les modèles par espèce, animer les ailes et la tête avec les paramètres par instance, et ne rien créer sans espèce. Aucun fichier de contenu n'est à lire.

## 3. Intégration Unreal (état réel)

Contrat de l'API C commun à tout moteur : [contrat-client.md](contrat-client.md).

### API C

- Adaptateur `RacingGame.Host.Native` (`src/RacingGame.Host.Native/`, ne référence que le contrat) et racine de composition `RacingGame.Composition.Native`, publiée en DLL NativeAOT (`PublishAot`, `NativeLib=Shared`) par `tools/native/publish-host.ps1` ; construction, banc C++ et empreinte AOT : [tools/native/README.md](../tools/native/README.md). `NativeHost.Create` ne fait que traduire les options C en `HostOptions`.
- API C version 28 (`RG_API_VERSION`, `rg_api_version`), exportée par `[UnmanagedCallersOnly]` : 60 exports (dont commandes de caméra et de rejeu : `rg_host_set_free_camera`, `rg_host_free_camera_dragging`, `rg_host_set_viewer`, `rg_host_replay_command` ; vérifications : fixtures de gomme et d'eau, forme de pneu, pluie imposée, sol, caméra libre, cockpit, siège, profil, et périphériques simulés `rg_host_set_simulated_*` avec l'option `simulated_controls` ; `rg_host_settle_soft_parts`, `rg_host_rehearse_dashboard`, `rg_host_rehearse_wipers` ; `rg_host_grass_chunk(h, pavé x, pavé z, sortie, capacité)` : tirages d'un pavé d'herbe, nombre de points rendu ; `rg_host_set_keychain_contacts(h, boîte min, boîte max, point de vitre, normale, boucle-centre)` : volumes de contact de la peluche mesurés par le client, sans appel pas d écrasement ;  `rg_host_set_tire_points(h, roue, sommets, nombre, sortie)` : sommets bruts du pneu dans le repère de la roue, mesurés par l'hôte (pneu non mesurable : sortie à zéro, roue au repos), `view.tyres.shapes[i].enabled` reste à 0 sans appel, `rim_radius_meters` publié après ; `rg_ffb_sample` de 56 octets : six flottants, `measured_torque_nm` (NaN sans mesure), `age_seconds`, `attempt`, `missed_samples`, `saturated`, `status` ; `keychain.length_meters` ; `FrameView` 15 (14 : dégâts des adversaires dans `opponent_extras`, bloc `scatter`, kind 6 de `rg_host_copy_road_texture`) ;  `rg_content_describe_stage`, `rg_content_describe_vehicle`, `rg_content_free` : description de scène en JSON, sans hôte) ; le JSON de piste porte aussi `roles` (listes de noms de matériaux et de nœuds : `opaque`, `road`, `fullDetail`, `soilLook`, `matte`, `water`, `walls`, `posters`, `streaks`, `underpassCasters`, `hiddenNodes`, `flagNodes`) et `values` (`grass`, `soilOverrides`, `walls`, `streakStrength`, `familiesMinQuality`, `roadLook`, `multilayer`, `slabs`, `fountainJets`, `lights`, `vegetationAlphaFloor`), champs ajoutés à la version 1 du JSON, API C inchangée `rg_*`. En-têtes dans `src/RacingGame.Host.Native/include/` : `rg_host.h` (fonctions et options), `rg_frame_view.h` (image, version de disposition `RG_FRAME_VIEW_VERSION`, régénéré par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`), `rg_keys.h` (codes clavier, ceux de `HostKeys`).
- Cycle de vie : `rg_host_create(options)`, `rg_host_start`, `rg_host_tick(dt, FrameView*)`, `rg_host_destroy`.
- Entrées : `rg_host_notify_key`, `rg_host_set_focused`, `rg_host_notify_pointer`, `rg_host_send_action`, `rg_host_set_anchors` (ancrages de caméra ISO, `HostCommands.SetAnchors` ; sans eux, pas de vue intérieure), `rg_host_set_wiper_geometry` (géométrie des balais ISO lue sur le modèle, `HostOptions.WiperGeometryProvider`, entre `rg_host_create` et `rg_host_start` ; sans elle, aucun balai), `rg_host_set_windscreen` (pare-brise lu sur le modèle, `HostCommands.SetWindscreen` ; l'hôte fait alors tourner l'eau de la vitre, lue après chaque tick par `rg_host_windscreen_water` : gouttes et film, `HostBuffers.Windscreen`).
- Sorties : `rg_host_next_event` (file d'événements), `rg_host_session_info` (informations de session à plat), `rg_host_render_quality`, `rg_host_display_mode`, `rg_host_road_frame` (repère de route à une station), `rg_host_road_overlay` (maillage de la superposition, grilles et textures de gomme et d'eau ; `ready` = 0 tant que le maillage se construit, pointeurs ensuite fixes jusqu'à `rg_host_destroy`), `rg_host_copy_road_texture` (texture de gomme ou d'eau de la dernière image), `rg_host_skid_points` (points de traces du dernier `rg_host_tick`, à lire après chaque tick), `rg_host_vehicle_visual` (visuel d'un véhicule, 0 = joueur puis adversaires : rayons de roue importés, nœuds du modèle, rétroviseur central, zones de dégâts, essuie-glaces, écrans, feu de pluie, ambiance de l'habitacle `cabin_*` ajoutée en fin de structure, à lire si `struct_size` la couvre ; même pointeur jusqu'à `rg_host_destroy`), `rg_frame_view_size`.
- Session et diagnostic : `rg_session_resolve`, `rg_diag_solver_hash` (empreinte du solveur), erreurs par `rg_last_error`.
- `rg_frame_view` est une structure plate à tableaux de taille fixe, remplie par `rg_host_tick` ; `rg_session_info` porte des pointeurs valables jusqu'à `rg_host_destroy`.
- Tous les appels d'une poignée viennent du même thread (celui du moteur) ; la DLL garde ses threads (simulation, FFB, DirectInput).

### Options, erreurs et constantes

- `rg_host_options` fait 112 octets ; un `struct_size` différent donne `RG_E_ARGUMENT`. Champs : `content_root`, `user_data_dir` (NULL = dossier du moteur, `HostPaths.UserDataDirectory`), `vehicle_id` et `stage_id` (les deux NULL = requête de session), `replay_path`, `session_path`, `link_name`, `owns_user_data`, `engine` (0 Godot, 1 Unreal, 2 Unity), `audio` (0 aucun, 1 FMOD), `focused`, `window_handle` (HWND), les rappels `is_key_down` et `log`, et `offline_step` (1 = [rejeu à pas fixe](replay.md#pas-fixe-hors-ligne) ; sans rejeu : `RG_E_ARGUMENT`).
- Requête de session : `session_path` lit une requête écrite par le launcher ; sans chemin et sans identifiants, la dernière partie ; un seul identifiant est refusé. Ordre de `NativeHost.Choose` : `session_path`, puis dernière partie, puis identifiants. `rg_session_resolve` (`NativeHost.Resolve`) rend les mêmes identifiants sans créer d'hôte, sans prendre de verrou.
- Dossier par moteur et verrou : `user_data_dir` NULL = dossier du moteur ; `owns_user_data` prend le verrou du dossier (déjà tenu : `RG_E_STATE`). Lien launcher : `link_name`.
- Erreurs : `RG_E_ARGUMENT` (-1), `RG_E_STATE` (-2), `RG_E_DATA` (-3), `RG_E_INTERNAL` (-4) ; le texte est lu par `rg_last_error`.
- Constantes : `RG_EVENT_*`, `RG_PAUSE_*`, `RG_POINTER_*`, `RG_QUALITY_*` et `RG_DISPLAY_*` ont les valeurs des énumérations de `Host` (scénario « natif : constantes »).
- Touches : `RG_KEY_*` désigne une position de touche ; `tools/native/bench/rg_win_keys.h` associe chaque touche à son code de balayage et la traduit en code virtuel par la disposition active.
- Préréglage de repère `EngineAxes.Unreal` (centimètres), choisi par `engine` = 1.

### Client Unreal

Client Unreal 5 dans `src/clients/RacingGame.Client.Unreal/` ([README](../src/clients/RacingGame.Client.Unreal/README.md)) : projet texte seul, contenu importé par `tools/unreal/import-content.ps1`, construction et tests par `tools/unreal/build.ps1` et `tools/unreal/test.ps1`. Le launcher le lance (moteur « Unreal ») ; en ligne de commande : `-session=<chemin>` et `-link=<nom>`.

- Appel par un `UGameInstanceSubsystem` C++ (`RacingHostSubsystem`), qui possède l'hôte natif. ARacingGameMode le crée au StartPlay ; `ARacingCarPawn::Tick` appelle `rg_host_tick` puis présente l'image.
- Carte choisie d'après le circuit de la requête : `/Game/Maps/<Circuit>` (premier mot de l'identifiant, initiale en capitale).
- Le HWND vient de `GameViewport->GetWindow()->GetNativeWindow()->GetOSWindowHandle()` (repli : fenêtre de premier niveau) ; sans fenêtre (`-nullrhi`), ni verrou du dossier ni clavier.
- Clavier : lu par positions physiques (`RacingKeyboard`, `rg_win_keys.h`). Les touches tenues passent par le rappel `is_key_down` ; les pressions, détectées image par image, par `rg_host_notify_key`. Rien n'est transmis sans le focus.
- Focus : l'activation de l'application (OnApplicationActivationStateChanged) appelle `rg_host_set_focused`.
- Souris : déplacement, molette et boutons secondaire et milieu, en valeurs brutes, par `rg_host_notify_pointer` ; le sens est décidé par l'hôte.
- HUD : `ARacingHud` (AHUD sur canvas) redessine celui de Godot à partir de l'image ; le motif d'un refus de rapport y arrive entier (`gear_diagnostic`, 128 octets).
- Vues publiées par l'hôte (plan 70) : HUD, écrans de bord, surface, film d'eau, météo, émissions, gerbes, caméras de rejeu, capot et arrière. Le client applique ces champs sans les recalculer ; une donnée manquante s'ajoute au contrat, pas au client.
- Adversaires et dégâts : redessinés par le client (`ARacingOpponentPawn` d'après `rg_frame_view.opponents`, `URacingCarDamage` d'après le bloc de dégâts du joueur) ; les dégâts des adversaires ne sont pas publiés.
- Pause : décidée par l'hôte. Le client affiche le bandeau d'après `pause_state` et `resume_countdown` de l'image et quitte sur `RG_EVENT_QUIT_REQUESTED`. Les réglages passent par le launcher.
- Affichage : `rg_host_display_mode` et `rg_host_render_quality` pilotent UGameUserSettings (plein écran fenêtré, jamais exclusif ; échelle de qualité).
- Audio : le FMOD de la DLL (`audio` = 1 dès que le rendu est possible) ; une seule instance FMOD par processus.
- Éclairage : porté par `ARacingEnvironment` (préréglages de qualité appliqués par `ApplyQuality`, dans `RacingRenderQuality.cpp`).
- Matériaux : générés par script (`tools/unreal/build-materials.ps1`), non édités à la main.
- Écrans de bord : redessinés par le client, pas rendus par l'hôte. `URacingDashboard` porte les mises en page Godot `gt3` et `lapTimer` (pas `amg` ni `generic`) à partir des valeurs de l'hôte et des limites du véhicule (`rg_vehicle_visual_info`, API v8) ; un autre moteur refait ce dessin.
- Maillages invisibles : une primitive glTF `MASK` dont l'alpha de `baseColorFactor` est sous `alphaCutoff` est invisible (repères `PHISICS_DASH*`) ; l'import Unreal ne pose pas ces maillages, un autre moteur doit faire de même.
- `Weather.Look` : dans l'hôte natif, les champs sont nuls, sauf `fog_density`, `off_road_wetness` et `adjustment_saturation`, seuls lus.

## Contrat d'adaptateur

Ce qu'un troisième moteur applique et instancie ; ce qu'il ne fait jamais : calculer une règle de présentation ou ouvrir un fichier de contenu (contrôles « frontière : client Unreal sans règle » et « champs consommés (Unreal) » : mêmes jetons interdits). API C, version 28 ; `FrameView` 25 ; contrat complet dans [contrat-client.md](contrat-client.md).

- **Vues à appliquer** (par image, `rg_host_tick` puis lecture) : caisse et roues (`body`, `wheels`), pneus (`tyres` : températures, formes, émissions), tableau de bord (`dashboard`, `dash_screen`), dégâts et balais (`damage`, `wipers`), caméra (`camera`, `view`), météo (`weather`, `weather_fx`, aspect du ciel), surface et film d'eau (`surface`), effets (`effects` : apparitions, styles de sol), HUD et rejeu (`hud`, `replay`), adversaires (`opponents`, `opponent_extras`, `spray_cars`), billes et débris (`scatter`). Chaque champ feuille est lu par chemin ; un champ sans emploi visuel est relevé (`rg.ViewReadout` côté Unreal).
- **Descriptions à instancier** (une fois, sans hôte) : spéciale par `rg_content_describe_stage` (familles, sol, herbe, son placement et l'ordre de ses points, plantes, bord de piste, rubans, passages couverts, rôles et valeurs, multicouches, matériaux de route, feuillage par essence) ; véhicule par `rg_content_describe_vehicle` (œil, volant, roues, rôles de peinture, nœuds placés, peluche, pneus déformés) ; `rg_session_info` et `rg_vehicle_visual_info` après le démarrage (dont `ffb_status_labels`).
- **Textures de `HostBuffers`** (`rg_host_copy_road_texture`) : gomme (0), eau (1), herbe écrasée (2), ornières (3), carte des bas-côtés (4 et 5), billes et débris (6) ; traces de pneus (`rg_host_skid_points`), superposition de route (`rg_host_road_overlay`), eau du pare-brise.
- **Shaders à porter** : ceux du chapitre 2 (multicouche, gomme, traces, sol, déformation des pneus, vitre) ; l'herbe et le sol d'Unreal sont ceux de `GrassGround` et `SoilGround`.
- **Interrupteurs d'effets** : `rg_host_render_effects` (un bit par effet coûteux, actif par défaut), `rg_host_render_quality`, `rg_host_display_mode`.
- **Liste de contrôle** : 1. comparer `rg_api_version` et `rg_frame_view_size` à l'en-tête ; 2. créer l'hôte, déclarer géométrie des pneus, balais, pare-brise, ancrages, volumes de la peluche, avant `rg_host_start` ; 3. instancier les deux descriptions ; 4. appliquer les vues par image, vider la file d'événements ; 5. relire les tampons dont la révision change ; 6. ne rien calculer qu'une vue publie déjà ; 7. passer les deux contrôles de frontière et le client de référence (`tools/reference_client/run.ps1`).

## 4. Unity

Même DLL, appelée par P/Invoke, avec le préréglage `EngineAxes.Unity`. Même API C version 28 et mêmes options que pour Unreal (section 3).

## 5. Points ouverts

- Processus séparé avec mémoire partagée, `FrameView` comme format.
- Le client Unreal ne reprend pas encore la déformation des pneus du contrat de rendu (cible prévue : World Position Offset en Material).
- Sources à identifier : `TerrainSurface.gdshader` (shader non chargé par le client) et `RubberOverlay.wetness` (aucune affectation trouvée).

## Champs au sol et bord de piste pour les moteurs externes

`rg_host_copy_road_texture` : kinds 2 (herbe écrasée), 3 (ornières), 4 (carte des bas-côtés R8 512², fenêtre de 128 m, 5 m sur 255, circuits de style d'herbe 2) et 5 (12 octets : origine X, origine Z en mètres du plan du sol du moteur, révision uint32), ajoutés sans changer `RG_API_VERSION` ; kind 6 (billes et débris posés par l'hôte : en-tête de 32 octets, table de pavés de 48 octets, billes puis débris ; à relire quand `view.scatter.revision` change ; Godot et Unreal n'instancient que), `FrameView` 14 (taille 24 464 octets : `scatter` en fin de structure, `opponent_extras[i]` de 64 octets avec poids de zone, roues cassées, aileron et splitter arrachés). Shaders portés côté Unreal : `TireDeformation`, `GrassGround` et `SoilGround` (champs de l'hôte), `Verge` (bande de terre, usure, macro-variations), rubans de route. La description du véhicule porte `keychain` et `tireDeformation`, celle de la spéciale `meshWidth` et `lift` des rubans.
