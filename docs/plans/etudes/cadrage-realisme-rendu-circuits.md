# Cadrage : réalisme du rendu des circuits

**Statut** : décidé (B, quatre tranches, avec le garde-fou d'albédo de C)
**Date** : 2026-12-14

## Symptôme

Face à une photo de Long Beach par beau temps, le rendu se reconnaît comme une image de jeu. La lumière a été calée le 2026-12-14 (moyenne 0,464 contre 0,449 pour la photo, écart clair/sombre 3,6 EV contre 3,4). Sept écarts restent, relevés sur les planches `lb-final` et `sebring-final` :

1. Couleur des revêtements : chaussée de Long Beach crème avec bandes violettes et jaunes (0,45 à 0,66 selon la vue) ; asphalte de la photo gris neutre, 0,50 à 0,56.
2. Végétation : jaune-vert saturé et uniforme ; feuillage de la photo sombre (0,19) et peu saturé ; herbe de Sebring en aplat jaune pâle.
3. Optique : franges colorées visibles à l'arrêt sur grillages et panneaux.
4. Usure : chaussée propre et homogène, sans gomme hors trajectoire, reprises, fissures ni taches.
5. Nuages : flous et en boules (rapport nuage/ciel correct depuis le calage, 3 à Sebring).
6. Lointains : pas de brume de distance réglée par circuit ; horizon construit pour Long Beach seul.
7. Modèles : arbres en plans croisés, tribunes et public simplifiés, sols flous de près.

Mesuré : la lumière et les tons de Long Beach. Non mesuré : les six autres écarts sur Sebring, Daytona et Road Atlanta, et tout Godot. Si on ne fait rien : aucune conséquence fonctionnelle, l'image reste datée.

## Réussi si

- Mesure, par circuit et par client (Godot et Unreal), sur des vues cadrées comme les photos de référence : écart de luminance par famille (asphalte, béton, herbe, feuillage, ciel) ≤ 0,05 ; écart de saturation par famille ≤ 0,08 ; centiles p2, p50 et p98 de l'image à 0,04 près ; aucun pixel noir (< 0,02) ni brûlé (> 0,98) au-delà de 0,5 %. Coût GPU : au plus +1,0 ms en Haut à Sebring sur l'ensemble du chantier (seuil repris du plan 122).
- Essai en jeu : pour chaque circuit, l'utilisateur compare la photo et le jeu au même point de vue, par beau temps, dans les deux clients, et ne relève plus les écarts 1 à 6 ; l'écart 7 est jugé sur les arbres et les sols de près.

## Priorité et hors périmètre

Décisions de l'utilisateur (2026-12-14) :

- Les deux clients sont calés sur les photos, étape par étape.
- Photos de référence : recherche web, validées par l'utilisateur avant mesure ; elles ne sont pas ajoutées au dépôt.
- Le plan 122 est absorbé : relief des sols et des murs repris ici, branche vibreurs abandonnée, plan 122 clos sans être lancé.
- Modèles : ressources libres déjà admises (Poly Haven) et outils du dépôt ; pas de modélisation sur mesure.

Priorité en cas de conflit : fidélité à la photo, puis coût GPU, puis durée. Hors périmètre : physique et fichiers de contenu qu'elle lit (`trackside_physics.json`, `kerbs.json`, `obstacles.json`, géométrie de la route), Imola, voitures, nuit et pluie (contrôlées en non-régression seulement), nouveaux circuits.

## Contraintes dures

- Frontière client : toute valeur passe par le cœur et le contrat ; une règle utile aux deux clients se calcule dans le cœur ; contrôles « aucun client ne cite l'autre », « formules en double », « client Unreal sans règle », « client Godot sans fichier de contenu », « réglages traités par les deux clients ».
- Contenu partagé : un changement de `content/` change l'image des deux clients ; il se mesure dans les deux.
- Trois contrôles de frontière échouent déjà sur `main` depuis le 2026-12-13 (« formules en double », « client Unreal sans règle », « constantes de présentation » : 38 au lieu de 31) : à réparer ou à faire trancher avant de s'appuyer dessus.
- Dépendance : les réglages par circuit et par moteur (`look.render`) ne sont pas encore commités ; le plan ne s'écrit qu'après leur fusion.

## État existant (fichiers et symboles, sans numéros de ligne ; repris par /write-plan)

- **Réglages d'image par circuit et par moteur** : `look.render.<moteur>` de `content/stages/<circuit>/materials_look.json` (sept clés : `exposureEv`, `skyLuminance`, `toneSlope`, `toneToe`, `contrast`, `shadowContrast`, `vignette`) ; `RenderLookSettings.Read`, `StageLookSettings.RenderByEngine`, `StageSceneInfo.RenderLooks` (`RenderLookInfo`), `RenderLookJson` ; Godot `StageLook.Grade`, `ColorGrade.Parameters`, `FilmFinish` ; Unreal `RacingStageScene::ParseRenderLook`, `ARacingEnvironment::ApplyRenderLook`. Scénario « frontière : réglages d'image par moteur ».
- **Revêtements et sols** : `materials_look.json` v2, clés `layers` (`Streaks`, `SlabTint`, `WallBlocks`, `SoilDetail`, `RoadTone` avec `albedo` et `roughness`, `minQuality`), `ground` (`style`, `tint` 0 à 0,5, `maxLuma`, `backlight`), `multilayer`. Contrat : `SurfaceLayerKind`, `SurfaceLayer`, `GroundLook`. Unreal : `tools/unreal/rg_layer_materials.py` (`M_RgSurfaceLayers`, `MF_RgStreaks`, `MF_RgWallBlocks`, `MF_RgSlabTint`, `MF_RgRoadTone`), `rg_ground_materials.py` (`M_RgMultilayer`, `M_RgGroundSimple`, `MF_RgSoilDetail`, `MF_RgWetGround`), `rg_ground_scan.py` (jumeaux scannés Poly Haven). Godot : `Track/StageMaterials.cs`, `Track/AcMultilayer.gdshader`, `Track/TrackSurface.gdshaderinc`. `road_materials.json` ne porte pas de couleur. `SoilDetail.relief` est déjà publié.
- **Gomme et eau** : textures `RubberTexture` et `WaterTexture` de l'hôte ; Unreal `RacingRoadTextures.cpp`, `ARacingSkidMarks`, `RacingRoadComposite.cpp` ; Godot `Track/RubberOverlay*`.
- **Végétation** : `vegetation.json` (liste `trees` seule, sans teinte) ; `content/vegetation/README.md` (essences, GLB LOD0 à LOD2, imposteurs, palettes d'automne) ; contrat `GrassInfo`, `PlantInfo`, `SpeciesLookInfo`, `VegetationLook(AlphaCutoffFloor)`, `StageValuesInfo.VegetationHigh`. Unreal : `ARacingGrass` (`PlainColor`, `GroundTexture`, `Tint`, `GrassVariation`), `ARacingVegetation` (`ApplySeason`, `ApplyFar`), `tools/unreal/rg_grass.py`, `rg_vegetation_import.py` (`M_RgFoliage`). Aucune clé de teinte ni de saturation par circuit ou par essence.
- **Optique** : `RacingLookOptics.cpp` (`ApplyOpticsTo`, `OpticsPreset`) ; réglage `RG_HOST_RENDER_SETTING_LENS_EFFECTS` (frange 0 / 0,6 / 1,5 ; reflet 0 / 0,25 / 0,6) ; catalogue `RenderSettingTable.cs` ; règle « chaque réglage appliqué par les deux clients ». Godot : `Look/LensEffects.cs`.
- **Nuages et ciel** : `ARacingEnvironment` (composant `Clouds`, `CloudMaterial`, `ExtinctionScale`), `FRacingCloudField` (bruit de Perlin, 1024, période 12 000 m), `M_RgCloud` par `tools/unreal/build_materials.py` (`build_cloud`, `RgCloud.ush`), constantes `RG_CLOUD_*` ; `RacingSky::Evaluate` ; brume `ExponentialHeightFog` et perspective aérienne de `SkyAtmosphere`. Godot : `Assembly/SkyShader.gdshader`, `WeatherLook`, `SkyDriver`.
- **Lointains et décor** : `horizon.json` (Long Beach seul, `tools/content/trackside/place_horizon.py`), `dressing.json` (`place_dressing.py`, `rows` pour le public), `trackside.json` ; contrat `TracksideInfo`, `TracksideModelInfo` ; Poly Haven : `tools/unreal/fetch-polyhaven.ps1`, `rg_polyhaven_import.py`, `rg_scatter_import.py`. Import : `tools/unreal/import-content.ps1`, `prepare.ps1`.
- **Mesure** : `tools/unreal/capture-track-render.ps1` (`stats.txt` : `luma`, `noir`, `brule` sur 192×108 ; `-Compare` assemble une planche, ne mesure pas) ; `tools/godot/capture-track-render.ps1` (aucune statistique) ; vues `tools/godot/capture_track_views.json`. Aucun outil ne compare une capture à une photo.

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Calage par mesure, contenu seul : tons et couleurs par les clés existantes, frange baissée, `look.render` calé pour Godot | Écarts 1 et 3 traités, 2 en partie ; 4 à 7 inchangés | 1 plan, environ 8 prompts, 3 Sonnet | Faible ; clés de végétation à ajouter | Non |
| B. La demande telle quelle : les sept écarts, en quatre tranches mesurées (tons et couleurs ; matière de la piste et relief ; ciel et lointains ; végétation et modèles) | Tous les écarts, le 7 dans la limite des ressources libres | 4 plans, environ 32 prompts, 14 Sonnet | Moyen : budget GPU, nuages et modèles incertains | Non |
| C. Référence du domaine : calage physique des matériaux (plages d'albédo par famille, textures scannées), la photo ne servant que de contrôle final | Tons justes sous toute lumière, pas seulement par beau temps | Comme A, plus un contrôle d'albédo sur les textures | Faible ; plages à sourcer | Non, se combine |

Référence pour C : flux de matériaux physiques de Frostbite (Lagarde et de Rousiers, « Moving Frostbite to Physically Based Rendering », SIGGRAPH 2014) et documentation d'Unreal sur les matériaux physiques ; plages d'albédo à confirmer par recherche dans le prompt de mesure.

## Option retenue et pourquoi

Décision de l'utilisateur (2026-12-14) : B, les sept écarts en quatre tranches, avec le garde-fou d'albédo de C. La photo seule ne suffit pas (elle porte le traitement de son appareil) ; le contrôle d'albédo garde les matériaux justes sous toute lumière.

Chaque tranche est un plan, écrit juste avant d'être lancé ; la suivante ne s'écrit qu'après la fusion de la précédente.

1. **Tons et couleurs** (écarts 1, 2 en partie, 3) : outil de comparaison capture/photo et contrôle d'albédo, témoins des quatre circuits dans les deux clients, teinte et clarté des revêtements et des sols, couleur de l'herbe et du feuillage (clés à ajouter au contrat), frange, calage de `look.render` pour Godot. Se juge seule.
2. **Matière de la piste et relief** (écart 4, relief repris du plan 122) : usure hors trajectoire, reprises, fissures et taches par les calques existants ou de nouveaux ; relief des sols et des murs ; netteté des sols de près.
3. **Ciel et lointains** (écarts 5 et 6) : forme et netteté des nuages, brume de distance par circuit, horizon de Sebring, Daytona et Road Atlanta. Précédée d'un essai borné sur un circuit.
4. **Végétation et modèles** (écarts 2 et 7) : arbres 3D, public des tribunes, ressources Poly Haven. Précédée d'un essai borné sur un circuit.

## Mesures préalables (premier prompt du plan si le problème n'est pas mesuré)

- Photos de référence par circuit, validées par l'utilisateur (hors plan, avant `/write-plan`).
- Outil de comparaison capture/photo rangé dans `tools/` : mêmes centiles et mêmes zones nommées pour Unreal et Godot (prototypes dans la session du 2026-12-14).
- Planche témoin des quatre circuits dans les deux clients, sur l'arbre courant.

## Pré-mortem : causes et contre-mesures

- La photo porte le traitement de son appareil : on cale sur un artefact. Contre-mesure : deux photos par circuit et contrôle d'albédo (C).
- Un réglage juste par beau temps casse la nuit ou la pluie. Contre-mesure : planches pluie et nuit en non-régression à chaque tranche.
- Godot et Unreal divergent malgré le contenu commun. Contre-mesure : chaque prompt de calage mesure les deux clients ; valeurs propres à un moteur seulement dans `look.render`.
- Le budget GPU est mangé par la première tranche coûteuse. Contre-mesure : relevé `gpu.txt` à chaque prompt, seuil cumulé.
- Les nuages et les modèles déçoivent malgré le travail. Contre-mesure : tranches 3 et 4 précédées d'un essai borné sur un circuit, `— essai en jeu`.
- Les contrôles de frontière déjà en échec masquent une régression. Contre-mesure : les réparer d'abord.

## Questions ouvertes

- Clôture du plan 122 (absorbé) : à faire selon `docs/plans/README.md` avant d'écrire la tranche 1.
- Seuil GPU : +1,0 ms repris du plan 122, à confirmer pour un chantier plus large.
- Qui répare les trois contrôles de frontière en échec sur `main`, et quand.
