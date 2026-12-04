# Contrat — préréglages de qualité

Lu par les prompts 07, 11, 12, 14 et 15. Fichiers : `P/Source/RacingGame/RacingRenderQuality.h` et `.cpp` (`P` = `src/clients/RacingGame.Client.Unreal`). Valeurs initiales ; le prompt 14 cale la ligne « Résolution interne ».

## API

```cpp
namespace RacingRender
{
	/** Quality = RG_QUALITY_* (0 Bas, 1 Moyen, 2 Haut, 3 Ultra). Applique la table ; Env nul = variables console seules. */
	void ApplyQuality(int32 Quality, ARacingEnvironment* Env);
	int32 CurrentQuality();
}
```

Appels : `URacingHostSubsystem::ApplyDisplaySettings`, après `User->ApplySettings(false)` ; `ARacingCaptureDirector` avec `quality` de la tâche ; `ARacingEnvironment::BeginPlay` avec `CurrentQuality()`. Journal : `RG_RENDER qualite=<n>` puis `RacingRender::LogState()`.

## Table

`SetOverallScalabilityLevel(Quality)` reste posé par `ApplyDisplaySettings` (groupes `sg.*` du moteur) ; la table ne règle que ce qui suit. PP = propriété de `ARacingEnvironment::Post` (son drapeau `bOverride_…` à vrai).

| Ligne | Bas | Moyen | Haut | Ultra |
|---|---|---|---|---|
| Cible en 3440×1440 (i/s) | 180 | 120 | 60 | aucune |
| `r.Lumen.HardwareRayTracing` | 0 | 0 | 1 | 1 |
| PP `LumenRayLightingMode` | Default | Default | SurfaceCache | HitLightingForReflections |
| PP `LumenMaxReflectionBounces` | 1 | 1 | 1 | 2 |
| PP `LumenSceneDetail` | 1 | 1 | 1 | 2 |
| PP `LumenFinalGatherQuality` | 1 | 1 | 1 | 2 |
| PP `LumenReflectionQuality` | 1 | 1 | 1 | 2 |
| `r.Lumen.TranslucencyReflections.FrontLayer.Enable` | 0 | 0 | 0 | 1 |
| Nuages `ViewSampleCountScale` (prompt 09) | 0,5 | 0,75 | 1 | 2 |
| Nuages `ShadowViewSampleCountScale` (prompt 09) | 0,5 | 0,75 | 1 | 1 |
| PP `MotionBlurAmount` (prompt 11) | 0 | 0 | 0,5 | 0,5 |
| PP `VignetteIntensity` (prompt 11) | 0 | 0 | 0,25 | 0,25 |
| PP `FilmGrainIntensity` (prompt 11) | 0 | 0 | 0,12 | 0,12 |
| Mirage (prompt 12) | non | non | oui | oui |
| Résolution interne `r.ScreenPercentage` (TSR) | 67 | 67 | 67 | 100 |
| Mode DLSS (prompt 15) | Qualité | Qualité | Qualité | DLAA |
| Reconstruction de rayons (prompt 15) | non | non | non | oui si la documentation du plugin l'admet avec Lumen |
| Génération d'images (prompt 15) | réglage `FrameGeneration`, 0 par défaut | idem | idem | idem |

Sans Lumen (niveau `sg` 0), le moteur retombe sur l'occlusion par champs de distance et les reflets en espace écran : rien à écrire.

## Échelle de calage (prompt 14)

`r.ScreenPercentage` descend dans l'ordre 100, 77, 67, 58, 50. Modes DLSS équivalents : DLAA, —, Qualité, Équilibré, Performance. Jamais sous 50.
