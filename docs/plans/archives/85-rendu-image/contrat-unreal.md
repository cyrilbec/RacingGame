# Contrat — application Unreal du plan 85

Lu par les prompts 03, 04, 05, 07, 08. `v` = valeur effective (choix, ou préréglage si `Auto`). Fichiers dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/` ; première inclusion `RacingGameStrict.h` (garde-fou G6). Post-traitement : `Env->Post->Settings` (`ARacingEnvironment`), `bOverride_*` à vrai ; `Env` nul : variables console seulement.

| Réglage | Fichier (prompt) | Application |
|---|---|---|
| `UnrealRayReconstruction` | `RacingLookLight.cpp` (03) | variable de S1 = valeur d'activation si `v` = 1 et DLSS actif, sinon 0 |
| `UnrealReflectionLighting` | `RacingLookLight.cpp` (03) | `S.LumenRayLightingMode` = [`SurfaceCache`, `HitLightingForReflections`, nom S4][v] ; ligne Bas (`GQuality` 0, reflets d'écran) : sans effet, journalisé |
| `UnrealReflectionBounces` | `RacingLookLight.cpp` (03) | `S.LumenMaxReflectionBounces = v` |
| `UnrealTranslucentReflections` | `RacingLookLight.cpp` (03) | `r.Lumen.TranslucencyReflections.FrontLayer.Enable = v` |
| `ColorLut` | `RacingLookGrade.cpp` (04) | 0 : `bOverride_ColorGradingLUT` faux ; 1, 2 : `S.ColorGradingLUT` = `/Game/Generated/Look/T_RgLut_Diffusion` ou `_Film`, `S.ColorGradingIntensity = 1` |
| `LensEffects` | `RacingLookOptics.cpp` (05) | `SceneFringeIntensity` [0, 0.6, 1.5] ; `LensFlareIntensity` [0, 0.25, 0.6] ; `LensFlareBokehSize` 3 ; `LensFlareThreshold` 8 |
| `UnrealBloomMethod` | `RacingLookOptics.cpp` (05) | 0 `BM_SOG` ; 1 `BM_FFT`, `BloomConvolutionTexture` = noyau de S3, `BloomConvolutionScatterDispersion` 1, `BloomIntensity` inchangé |
| `DepthOfField` | `RacingLookOptics.cpp` (05) | ralenti actif (`RacingReplayCameras`) et `v` ≥ 1 : `DepthOfFieldFocalDistance` = distance caméra → voiture suivie (cm), `DepthOfFieldFstop` 2.8 ; vue intérieure et `v` = 2 : focale 3000 cm, `Fstop` 4 ; sinon `DepthOfFieldFstop` 32 et `bOverride` faux |
| `VolumetricFogQuality` | `RacingLookOptics.cpp` (05) | `r.VolumetricFog.GridPixelSize` [16, 8, 8, 4][v] ; `r.VolumetricFog.GridSizeZ` [64, 64, 128, 128][v] |
| `LightShafts` | `RacingLookOptics.cpp` (05) | 1 : `Sun->bEnableLightShaftBloom` vrai, `BloomScale` 0.2, `BloomThreshold` 8, `Sun->VolumetricScatteringIntensity` 1.5 ; 0 : faux, 1.0 |
| `ExhaustHaze` | `RacingExhaustHaze.cpp` (07) | voir prompt 07 |
| `UnrealVolumetricParticles` | `RacingVolumetricSmoke.cpp` (08) | voir prompt 08 |

`DepthOfField` est réévalué à chaque changement de caméra (ralenti ↔ conduite) par la fonction du fichier, appelée depuis l'endroit où `RacingReplayCameras` change de caméra ; les autres réglages s'appliquent une fois au démarrage.

## Tests d'automatisation

Un fichier par prompt dans `Tests/`, nom `RacingGame.Render.<Sujet>` (gabarit `CaptureTest.cpp`, `FScopedHostSettings` de `HostTestSettings.h`). Chaque test : `SetSetting` du réglage à chaque choix, `ApplyQuality(2, nullptr)` puis relecture des variables console ; pour les propriétés de post-traitement, un `ARacingEnvironment` créé dans un monde de test si le gabarit le permet, sinon la fonction d'application appelée sur un `FPostProcessSettings` local.
