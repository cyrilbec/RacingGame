# Portage vers un autre moteur

Guide pour un client Unreal ou Unity qui reprend la frontière `GameHost` (`RacingGame.Host`). Le cœur, la logique pure (`RacingGame.Frontend`) et la façade (`RacingGame.Host`) ne référencent pas Godot. Ce qui suit décrit ce qui se réutilise, le contrat de rendu des shaders Godot à réécrire, les dégâts visuels, puis les cibles prévues et les points ouverts.

Sources : `docs/ARCHITECTURE.md` (points d'extension, autre client), `src/RacingGame.Host/FrameView.cs`, `src/RacingGame.Client/` (shaders et scripts qui les alimentent).

## 1. Ce qui se réutilise tel quel

- **Cœur** : simulation, solveur, session, contrôles et audio hors Godot (projets `RacingGame.*`, à l'exception du client Godot `src/RacingGame.Client`).
- **`RacingGame.Frontend`** : calculs purs (repères `EngineCoordinates`, caméras `CameraRig`, météo `WeatherLookModel`, géométrie de gomme `RubberOverlayGeometry`, réglages JSON, catalogues).
- **`RacingGame.Host`** : `GameHost` (création, composition, `Start`, `Tick`, `SendAction`, `Dispose`), `HostOptions`, `FrameView`, `HostBuffers`.
- **Données** : `vehicle.json`, `stage.json`, `terrain.bin`, `rubber.bin`, `water.bin`, rejeux (`.rgreplay`), profils et réglages JSON.

Le moteur fournit seulement : fenêtre, rendu, entrée native (périphériques, retour de force), audio (backend FMOD ou équivalent) et l'affichage de `FrameView`.

## 2. Contrat de rendu

Pour chaque uniforme : type, unité, source (champ de `FrameView` ou `HostBuffers`, donnée de package, constante ou calcul client) et rôle. Une source inconnue est notée « à identifier ». Les lignes sont celles des déclarations `uniform` (`global` et `instance` inclus) du fichier.

### 2.1 `src/RacingGame.Client/Track/AcMultilayer.gdshader` (23 uniformes)

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `base_tex` | sampler2D | — | donnée de package (texture de base de la piste, `StageMaterials.cs`) | Base de route, mode « modulate » |
| `mask_tex` | sampler2D | — | donnée de package (masque RGBA) | Dosage des quatre couches par UV |
| `layer_r` | sampler2D | — | donnée de package (couche R) | Détail répété |
| `layer_g` | sampler2D | — | donnée de package (couche G) | Détail répété |
| `layer_b` | sampler2D | — | donnée de package (couche B) | Détail répété |
| `layer_a` | sampler2D | — | donnée de package (couche A) | Détail répété |
| `detail_normal` | sampler2D | — | donnée de package (`normal`, `StageMaterials.cs:111`) | Relief de détail |
| `use_base` | bool | — | donnée de package (`hasBase`, `StageMaterials.cs:109`) | Active la texture de base |
| `replace_base` | bool | — | donnée de package (`replaceBase`, vrai par défaut) | Le détail remplace la base (sols teintés) |
| `use_normal` | bool | — | donnée de package (texture normale présente, `StageMaterials.cs:111`) | Active le relief |
| `layer_enabled` | vec4 | 0 / 1 par couche | donnée de package (`layerEnabled`, `StageMaterials.cs:106`) | Couche présente ou absente |
| `layer_tile` | vec4 | répétitions par UV | donnée de package (`layerTile`, `StageMaterials.cs:107`) | Échelle de chaque couche |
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
| `rg_offroad_wetness` (global) | float | 0 à 1 | météo : `WeatherLook.cs:57` (`WeatherLookModel.OffRoadWetness`) | Humidité hors piste |

### 2.2 `src/RacingGame.Client/Track/RubberOverlay.gdshader` (16 uniformes)

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `rubber_map` | sampler2D | quantités par cellule (R gomme, G marbles, B débris) | état de gomme (`TrackRubberState`, `RubberOverlay.cs:160`), révision `FrameView.RubberRevision` | Dépôts de gomme par station et latérale |
| `water_map` | sampler2D | octet = 255 × √(h / 5 mm) | état d'eau (`WaterSnapshot`, `RubberOverlay.cs:180`), révision `FrameView.WaterRevision` | Profondeur d'eau |
| `has_rubber` | bool | — | calcul client (`RubberOverlay.cs:165`, faux sans état) | Active la gomme |
| `has_water` | bool | — | calcul client (`RubberOverlay.cs:186`, faux sans état) | Active l'eau |
| `station_cells` | int | cellules par longueur de route | disposition de la texture de gomme (`RubberOverlay.cs:161`) | Cellules en station |
| `lateral_cells` | int | cellules latérales | disposition (`RubberOverlay.cs:162`) | Cellules en latérale |
| `texture_width` | int | texels | disposition (`RubberOverlay.cs:163`) | Largeur de la texture |
| `road_length` | float | m | `stage.Course.Road.Length` (`RubberOverlay.cs:144`) | Longueur de route (bouclage des stations) |
| `half_width` | float | m | disposition de gomme (`RubberOverlay.cs:164`) | Demi-largeur de la surcouche |
| `water_station_cells` | int | cellules | disposition de l'eau (`RubberOverlay.cs:181`) | Cellules en station (eau) |
| `water_lateral_cells` | int | cellules | disposition de l'eau (`RubberOverlay.cs:182`) | Cellules latérales (eau) |
| `water_texture_width` | int | texels | disposition de l'eau (`RubberOverlay.cs:183`) | Largeur de la texture d'eau |
| `water_half_width` | float | m | disposition de l'eau (`RubberOverlay.cs:184`) | Demi-largeur de la nappe |
| `wetness` | float | 0 à 1 | propriété `RubberOverlay.Wetness` (`RubberOverlay.cs:23`) ; à identifier : aucune affectation trouvée dans le client | Humidité de la gomme (rugosité) |
| `wetness_reference` | float | m (H0) | `WaterSettings.WetnessReferenceMeters` (`RubberOverlay.cs:185`) | w = 1 − exp(−h / H0) |
| `rain_density` | float | 0 à 1 | intensité d'eau `WaterSnapshot.Intensity / 100` (`RubberOverlay.cs:62`, `:77`) | Densité des ondulations |

### 2.3 `src/RacingGame.Client/Track/SkidMark.gdshader` (0 uniforme)

Aucun uniforme. Le shader ne reçoit que les sommets (`UV`, `COLOR`) et la distance caméra calculée dans `vertex()`. Les traces sont des maillages produits par `SkidMarkRenderer.cs`.

### 2.4 `src/RacingGame.Client/Track/TerrainSurface.gdshader` (12 uniformes)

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
| `rg_offroad_wetness` (global) | float | 0 à 1 | météo : `WeatherLook.cs:57` | Humidité hors piste |

### 2.5 `src/RacingGame.Client/Vehicle/TireDeformation.gdshader` (18 uniformes)

Les uniformes `instance` sont posés par `VehicleTireDeformation.cs` par roue, ceux de matériau une fois par pneu. La forme vient de `VehiclePresentation.TireDeformations` (calculée par `TireDeformationVisualizer`, `src/RacingGame.Physics/Presentation`), pas de `FrameView` : un moteur sans ce visualiseur doit reproduire ce calcul ou porter la forme dans `FrameView`.

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `tire_center` (instance) | vec3 | m (repère du maillage) | repère de roue : `inverse * wheel.Origin` (`VehicleTireDeformation.cs:281`) | Centre de roue |
| `tire_axle` (instance) | vec3 | unitaire | repère de roue (`VehicleTireDeformation.cs:282`) | Axe de roue, vers la gauche du véhicule |
| `tire_forward` (instance) | vec3 | unitaire | repère de roue (`VehicleTireDeformation.cs:283`) | Avant de la roue |
| `tire_down` (instance) | vec3 | unitaire | repère de roue (`VehicleTireDeformation.cs:284`) | Vers le sol |
| `tire_shape` (instance) | vec4 | m, m, m, rad | `TireDeformationVisualizer.Update` sur `VehiclePresentation.TireDeformations` (`VehicleTireDeformation.cs:105`, `:285`) | Écrasement radial, décalage latéral, longitudinal, inclinaison |
| `tire_geometry` (instance) | vec4 | m, m, m, sans dimension | géométrie mesurée sur le maillage (`VehicleTireDeformation.cs:287`) | R, Rb, W, kb |
| `tire_control` (instance) | vec4 | 0 / 1, sans dimension | activation et `cosInfluence` (`VehicleTireDeformation.cs:289`) | Active la déformation, cInf |
| `albedo_color` | vec4 | — | matériau d'origine du GLB (`VehicleTireDeformation.cs:211`) | Couleur de base |
| `albedo_texture` | sampler2D | — | matériau d'origine du GLB (`:212`) | Texture de base |
| `roughness` | float | 0 à 1 | matériau d'origine (`:213`) | Rugosité |
| `roughness_texture` | sampler2D | — | matériau d'origine (`:214`) | Texture de rugosité |
| `roughness_texture_channel` | vec4 | — | matériau d'origine (`:215`) | Canal de la texture de rugosité |
| `metallic` | float | 0 à 1 | matériau d'origine (`:223`) | Métallique |
| `use_normal` | bool | — | présence de la texture normale (`:225`) | Active la normale |
| `normal_texture` | sampler2D | — | matériau d'origine (`:228`) | Texture normale |
| `normal_scale` | float | sans dimension (−16 à 16) | matériau d'origine (`:229`) | Intensité de la normale |
| `uv1_scale` | vec3 | sans dimension | matériau d'origine (`:231`) | Échelle UV |
| `uv1_offset` | vec3 | sans dimension | matériau d'origine (`:232`) | Décalage UV |

### 2.6 `src/RacingGame.Client/Vehicle/WindscreenRain.gdshader` (14 uniformes)

L'exécution se trouve dans `WindscreenRain.cs` (`WindscreenWater`, présentation).

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `screen_tex` | sampler2D (`hint_screen_texture`) | — | image écran du moteur | Réfraction et flou de la vitre |
| `model_from_mesh` | mat4 | m | repère du maillage de vitre (`WindscreenRain.cs:71`) | Passage au repère modèle |
| `blade_rows[8]` | vec4 (2 par balai) | m, sans dimension | pivot du balai (`VehicleWiper.PivotInModel`, `WindscreenRain.cs:93`) | Repère de chaque balai |
| `blade_radius[4]` | float | m | `VehicleWiper.RadiusMeters` (`WindscreenRain.cs:94`) | Rayon de balayage |
| `blade_count` | int | — | `VehicleWiper.BladeCount`, borné à 4 (`WindscreenRain.cs:95`) | Nombre de balais |
| `sectors` | int | — | `WindscreenWaterSpecs.SectorsPerBlade` (`WindscreenRain.cs:73`) | Secteurs par balai |
| `coverage[128]` | float | 0 à 1 | `WindscreenWater.Coverage(b)` (`WindscreenRain.cs:144`, `:165`) | Eau par secteur et par balai |
| `sweep_min` | float | rad | `VehicleWiper.SweepRangeRad` (`WindscreenRain.cs:161`, `:167`) | Début de balayage |
| `sweep_max` | float | rad | `VehicleWiper.SweepRangeRad` (`WindscreenRain.cs:161`, `:168`) | Fin de balayage |
| `unswept` | float | 0 à 1 | `WindscreenWater.UnsweptCoverage` (`WindscreenRain.cs:137`, `:166`) | Eau hors balayage |
| `flow` | float | sans dimension | `WindscreenWater.FlowDirectionGlass.Y` (`WindscreenRain.cs:162`, `:169`) | Sens d'écoulement des gouttes |
| `time_s` | float | s | temps de présentation cumulé (`WindscreenRain.cs:131`, `:170`) | Animation des gouttes |
| `slope_dir` | vec3 | unitaire | pente de la vitre, calculée depuis les bornes du maillage (`WindscreenRain.cs:65-66`) | Direction de ruissellement |
| `film_blur` | float | sans dimension | constante du shader (2,5) | Flou du film d'eau |

### 2.7 Shaders en ligne

Shaders écrits dans le code C# (`Code = """…"""`), à réécrire avec le même contrat.

**`VehicleMirrors.cs`, `MirrorShader` (2 uniformes)**

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `mirror_texture` | sampler2D | — | `SubViewport` du rétroviseur (`VehicleMirrors.cs:152`) | Image du rétroviseur |
| `mirror_view_projection` | mat4 | m | calcul client à partir de la caméra du rétroviseur (`VehicleMirrors.cs:329`) | Projection de la scène vers l'image |

**`VehicleMirrors.cs`, `ScreenShader` (4 uniformes)**

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `screen_texture` | sampler2D | — | `SubViewport` de la caméra intérieure (`VehicleMirrors.cs:152`) | Image de la caméra arrière |
| `screen_center` | vec3 | m | calcul client (`VehicleMirrors.cs:226`) | Centre de l'écran |
| `axis_u` | vec3 | unitaire, mis à l'échelle de la demi-largeur | calcul client (`VehicleMirrors.cs:227`) | Axe horizontal de l'écran |
| `axis_v` | vec3 | unitaire, mis à l'échelle de la demi-hauteur | calcul client (`VehicleMirrors.cs:228`) | Axe vertical de l'écran |

**`VehicleHarness.cs`, `HarnessShader` (7 uniformes)**

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `albedo_texture` | sampler2D | — | matériau d'origine du modèle (`VehicleHarness.cs:57`) | Texture de base |
| `albedo` | vec4 | — | matériau d'origine (`VehicleHarness.cs:56`) | Couleur de base |
| `roughness` | float | 0 à 1 | matériau d'origine (`VehicleHarness.cs:58`) | Rugosité |
| `metallic` | float | 0 à 1 | matériau d'origine (`VehicleHarness.cs:59`) | Métallique |
| `torso_offset` | vec3 | m | `modelToMesh * torsoOffset` (`VehicleHarness.cs:75`) | Suivi du torse |
| `height_min` | float | m | boîte du maillage (`VehicleHarness.cs:62`) | Bas du modèle |
| `height_range` | float | m | boîte du maillage, au moins 0,01 m (`VehicleHarness.cs:63`) | Hauteur du modèle |

**`VehicleDashboardDisplay.cs`, `ScreenShader` (4 uniformes)**

| Uniforme | Type | Unité | Source | Rôle |
|---|---|---|---|---|
| `screen_texture` | sampler2D | — | `SubViewport` du tableau de bord (`VehicleDashboardDisplay.cs:75`) | Image des pages |
| `uv_origin` | vec2 | UV | donnée de package, `configuration.UvOrigin` (`VehicleDashboardDisplay.cs:76`) | Origine de l'écran dans l'UV |
| `uv_size` | vec2 | UV | donnée de package, `configuration.UvSize` (`VehicleDashboardDisplay.cs:77`) | Taille de l'écran dans l'UV |
| `uv_transposed` | bool | — | donnée de package, `configuration.UvTransposed` (`VehicleDashboardDisplay.cs:78`) | Inversion des axes UV |

## 2 bis. Dégâts visuels

Les pièces et formes sont nommées dans le GLB ; un moteur doit retrouver ces noms à l'import (détail dans `docs/degats.md`, section « Modèle 3D » et « Rendu, audio, tableau de bord, réglage »).

- **Formes de déformation** : `dmg_<zone>` pour les dix zones de `DamageZone`, nom = zone avec la première lettre en minuscule : `dmg_front`, `dmg_frontLeft`, `dmg_frontRight`, `dmg_left`, `dmg_right`, `dmg_rearLeft`, `dmg_rearRight`, `dmg_rear`, `dmg_floor`, `dmg_roof` (`DamageSpecs.ZoneName`). Poids = `CrushMeters / maxCrushMeters` de la zone, source `FrameView.Damage.CrushMeters` (indexé par `DamageZone`).
- **Pièces détachables** : `dmg_splitter` (avant) et `dmg_wing` (arrière), masquées quand `FrameView.Damage.SplitterDetached` ou `WingDetached` vaut 1. Le Mercedes-AMG GT3 n'a pas de `dmg_splitter` (lèvre intégrée au pare-chocs) : un moteur doit tolérer l'absence d'une pièce.
- **Remise à zéro** : tous les poids à 0 et pièces visibles quand `FrameView.Damage` est intact.
- **Autres signaux** : `FrameView.Damage.EngineDamage01`, `CoolantFraction01`, `RackOffsetRad`, `BrokenWheelMask`, `EngineSeized`, `DamageWarning` ; le son d'impact se calcule à partir de l'énergie publiée (`docs/degats.md`).

## 3. Intégration Unreal (cible prévue)

- `RacingGame.Host` compilé en NativeAOT (`PublishAot`, `NativeLib=Shared`).
- API C exportée par `[UnmanagedCallersOnly]` : `rg_host_create(options)`, `rg_host_start`, `rg_host_tick(dt, FrameView*)`, `rg_host_send_action`, `rg_host_stop`.
- Appel par un `UGameInstanceSubsystem` C++.
- La DLL garde ses threads (simulation, FFB, DirectInput).
- Le HWND vient de `GameViewport->GetWindow()->GetNativeWindow()->GetOSWindowHandle()`.
- Préréglage `EngineAxes.Unreal` (centimètres).
- Données variables en pointeur et longueur, valables jusqu'au tick suivant.
- Shaders en Materials (déformation des pneus par World Position Offset), HUD en UMG.
- Audio : plugin FMOD Unreal piloté par les paramètres, ou FMOD .NET de la DLL (une seule instance FMOD par processus).

## 4. Unity

Même DLL, appelée par P/Invoke, avec le préréglage `EngineAxes.Unity`.

## 5. Points ouverts

- Publication NativeAOT et règle « aucun paquet NuGet » : le compilateur ILCompiler est un pack du SDK.
- DirectInput hébergé dans une DLL : à essayer.
- Processus séparé avec mémoire partagée, `FrameView` comme format.
- Formes de pneu : `TireDeformation` n'a pas de champ dans `FrameView` (source `VehiclePresentation.TireDeformations`) ; à porter dans `FrameView` ou à reproduire côté moteur.
- Sources à identifier : `TerrainSurface.gdshader` (shader non chargé par le client) et `RubberOverlay.wetness` (aucune affectation trouvée).
