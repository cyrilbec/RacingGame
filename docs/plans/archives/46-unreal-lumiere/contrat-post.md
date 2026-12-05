# Contrat — post-traitement

Lu par les prompts 11 et 12. Cible : `ARacingEnvironment::Post` (`FPostProcessSettings`, en-tête `Engine/Source/Runtime/Engine/Classes/Engine/Scene.h` du moteur). Chaque propriété posée a son drapeau `bOverride_<Nom>` à vrai. Valeurs initiales, réglables sur planche.

## Réglages fixes (prompt 11)

| Propriété | Valeur | Origine côté Godot |
|---|---|---|
| `BloomIntensity` | 0,35 | `GlowIntensity` 0,35 |
| `AutoExposureBias` | 0,0, puis calé (voir critère) | `TonemapExposure` 1,3 |
| `LocalExposureHighlightContrastScale` | 0,8 | sans équivalent |
| `LocalExposureShadowContrastScale` | 0,8 | sans équivalent |
| `LocalExposureDetailStrength` | 1,0 | sans équivalent |
| `ColorContrast` | (1,06 ; 1,06 ; 1,06 ; 1) | `ColorGrade.Retained.Contrast` |
| `ColorSaturation` | (k ; k ; k ; 1), k = « Saturation » de contrat-environnement.md (1,04 avant le prompt 10) | `ColorGrade.Retained.Saturation` |
| `ColorGainShadows` | (0,98 ; 1,00 ; 1,03 ; 1) | `ColorGrade.Retained.Shadows` |
| `ColorGainHighlights` | (1,03 ; 1,00 ; 0,97 ; 1) | `ColorGrade.Retained.Highlights` |
| `MotionBlurMax` | 1,7 (% de la largeur) | segment limité à 32 px sur 1920 |
| `MotionBlurTargetFPS` | 0 (suit le temps d'image) | obturateur à 180° |
| `SceneFringeIntensity`, `LensFlareIntensity` | 0 | absents |

`MotionBlurAmount`, `VignetteIntensity` et `FilmGrainIntensity` dépendent de la qualité : [contrat-qualite.md](contrat-qualite.md).

Critère de calage de `AutoExposureBias` (planche `imola_2024`, `sec`, Haut) : luma de la vue `depart` entre 0,36 et 0,50 dans `stats.txt`, et `brule` ≤ 0,02 sur toutes les vues. Pas de 0,25 EV, 4 planches au plus.

## Mirage (prompt 12)

`M_RgHeatHaze` : matériau de domaine post-traitement, généré par `tools/unreal/build_materials.py`, logique dans `P/Shaders/RgHeatHaze.ush`, portée de `src/clients/RacingGame.Client.Godot/Gameplay/Post/HeatHaze.glsl` (constantes en tête de fichier, paramètres `haze` et `limits`).

- Zone : pixels à plus de 40 m de la caméra, à moins de 1,5 m au-dessus de la route, direction de vue presque horizontale.
- Effet : couleur de scène relue avec un décalage vertical de bruit (ondulation), mélangée à 60 % avec la couleur lue 4 px plus haut près de l'horizon.
- Hauteur de la route : l'API C ne la publie pas sous la caméra. Prendre `RoadZ` = `rg_frame_view.body.position.z` moins `rg_vehicle_info.wheel_radius_m` · 100 (route sous la voiture).
- Paramètres scalaires : `Heat` (0..1), `RoadZ` (cm). Emplacement : avant le tonemapping.
- `ARacingEnvironment` tient une instance dynamique dans `Post->Settings.WeightedBlendables`, poids 1 si `Heat > 0,001` et si la qualité l'admet, 0 sinon.
- `Heat` vient de contrat-environnement.md (forçage `heat` de la capture compris).
