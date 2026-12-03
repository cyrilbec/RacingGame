# Chantier « rendu de la piste » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-03)

- **Symptôme** : la piste a l'aspect des shaders Assetto Corsa d'origine (`AcMultilayer`) : grain répétitif, scintillement des grillages, ciel HDRI fixe sans lien avec la météo, gomme et eau dessinées par une surcouche transparente que le SSR ne reflète pas.
- **Réussi si** :
  - chaque étape est validée par l'utilisateur sur une planche avant/après (Imola et Sebring, points fixes) ;
  - au préréglage Haut, le temps GPU de la vue `depart` reste ≤ 7,0 ms en 1080p, soit environ 8,3 ms en 1440p à 120 Hz ;
  - essai en jeu final sur Imola et Sebring, au sec puis sous la pluie, avec des tours rapides.
- **Matériel** : GPU haut de gamme, un écran. Un effet trop coûteux reste disponible, mais seulement au préréglage Ultra (priorité de l'utilisateur : la qualité, en option).
- **Validation** : planches seules à chaque étape ; essais en jeu groupés en finalisation.
- **Hors périmètre** :
  - température de surface de la piste (seule la température de l'air est publiée) ;
  - GI précalculée par lightmaps ;
  - foules et drapeaux ;
  - remplacement de la géométrie des circuits ;
  - rendu des voitures (plan 36).

## Faits établis

- Le plan 36 (fusionné dans `main` en `5e13511`, base de ce plan) a posé :
  - FSR2 natif à l'échelle 1,0 et MSAA à 0 ;
  - AgX avec une exposition de 1,3 ;
  - le limiteur de rugosité (0,25 / 0,18) ;
  - la soleil `LightAngularDistance` 0,5 ;
  - les calques 11 (joueur) et 12 (adversaires) ;
  - l'outil `tools/capture-car-render.ps1`, modèle de l'outil de capture de piste.
- `anisotropic_filtering_level=4` dans `project.godot` vaut déjà 16x (énumération Godot de 0 à 4) : rien à changer.
- La gomme et l'eau sont dessinées par `RubberOverlay` : un maillage d'asphalte et de vibreurs construit par `Frontend/Track/RubberOverlayGeometry.cs`, en UV (abscisse, décalage), avec des textures repliées par blocs de 16 384 stations (cellules de 0,5 m × 0,125 m). Surface transparente, donc pas de SSR.
- `RoadAlignment.Project` (Physics, lignes ~62-107) : segment le plus proche dans le plan ISO XY. Décalage positif à gauche du sens de la route.
- Aucune API hôte ne projette une position monde sur la route. `StageInfo.RoadFrameAt` donne seulement abscisse → repère.
- `FrameView.Weather` ne contient ni la couverture nuageuse ni la température de l'air. Ces deux valeurs n'existent que dans `WeatherSample` (Physics) et `WeatherKeyInfo` (SessionInfo).
- Il n'existe aucun réglage graphique persistant côté client.
- Godot n'a pas de masque projeté (« cookie ») sur `DirectionalLight3D`. Les ombres de nuages passent donc par un effet de compositeur.
- Les GLB de circuit sont hors de git (`tools/sync-assets.ps1`), Imola compris. Le ciel `.hdr` aussi.

## Options

| Option | Verdict |
|---|---|
| Améliorer la surcouche transparente | Écartée : pas de SSR sur l'eau, piste dessinée deux fois |
| Projection au chargement par une API hôte | Proposée, non retenue par l'utilisateur |
| **Coordonnées de route écrites dans le GLB (`TEXCOORD_1`) par un outil hors ligne, appelé par l'import AC et lancé sur Imola** | **Retenue (choix de l'utilisateur)** : aucun coût au chargement, aucune extension de la frontière pour cela |
| Lightmaps | Écartée : dépliage UV2 irréaliste sur 800 Mio, météo dynamique ; SDFGI à la place |

## Décisions

- 2026-12-03 : base `main` après la fusion du plan 36 (`5e13511`), qui porte FSR2, AgX et l'outil de capture.
- 2026-12-03 :
  - l'outil Python reproduit exactement `RoadAlignment.Project` à partir des repères exportés par C# (`--road-frames`) ;
  - 200 points de contrôle calculés par C# garantissent l'accord à 1 mm près ;
  - le prompt de cuisson relance l'import AC complet de Sebring et traite Imola (demande de l'utilisateur).
- 2026-12-03 :
  - les textures d'asphalte CC0 sont versionnées dans git sous `assets/textures/asphalt/`, comme l'utilisateur l'a demandé ;
  - le ciel `.hdr` est en réalité hors de git (`sync-assets`) : à signaler à l'utilisateur.
- 2026-12-03 : `RubberOverlay` reste en repli, pour un circuit sans `road_materials.json`.
- 2026-12-03 : la couverture nuageuse et la température de l'air sont ajoutées à `FrameView.Weather` (frontière, plan 22) pour le ciel, les ombres de nuages et le mirage.

## Pré-mortem

| Cause d'échec plausible | Parade |
|---|---|
| Classement route faux (tablier de pont, murets, voie des stands) | Critères de hauteur et de normale ; vue de diagnostic `-Debug coordonnees` sur la planche du prompt 06 ; rapport par matériau |
| Écart entre la projection Python et `RoadAlignment` | Points de contrôle C# + unittest |
| Compression des UV de Godot | Précision ≤ 0,1 m tolérée ; sinon désactiver la compression dans le `.import` |
| Couture à l'abscisse 0 | Duplication des sommets des triangles qui la traversent |
| Grain qui scintille au loin | Vues `rasant` et `ligne` ; anti-crénelage spéculaire ; fondu du détail selon les dérivées |
| Coût GPU | `gpu.txt` par préréglage à chaque planche ; l'effet passe en Ultra s'il dépasse le budget |
| Fantômes FSR2 avec le flou ou l'alpha haché | Invisible sur une image fixe : essai en jeu de la finalisation |
| SDFGI qui fuit ou assombrit sous les arbres | Planche ; désactivé en Haut si le défaut est visible |
| Sebring indisponible sur la branche | Captures sur Imola seul, signalées |
| Plan 34 non fusionné | Le prompt 05 s'arrête et le demande |
