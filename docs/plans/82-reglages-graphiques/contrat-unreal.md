# Contrat — application des réglages par Unreal

Lu par le prompt 05. Valeurs lues une fois au démarrage dans `RacingHostSubsystem.cpp` (~441, à côté de `rg_host_render_effects`) par `Api.RenderSetting(Host, RG_HOST_RENDER_SETTING_*)` pour chaque rang ; `RG_RENDER_AUTO` (-1) ou erreur (-2) = ne rien changer au préréglage.

## Forme exigée par le garde-fou

- Nouveau fichier `RacingRenderSettings.cpp`/`.h` (namespace `RacingRender`) : `void SetSetting(int32 Setting, int32 Value)`, `int32 Setting(int32 Setting)` (renvoie -1 si absent), `int32 Percent(int32 Setting)` (100 si `Auto`), `void ApplySettings(ARacingEnvironment* Env)` : un `switch` avec un `case RG_HOST_RENDER_SETTING_<NOM>:` par réglage commun ou préfixé `UNREAL` appliqué par les clients (aucun `case` pour un réglage `GODOT_*` ni pour `PARTICLE_DENSITY`, `SPRAY_RANGE`, `EMITTER_CAPACITY`, `PARTICLE_LIGHTING`, appliqués par l'hôte).
- `ApplySettings` est appelé à la fin de `RacingRender::ApplyQuality` (les deux appels, `Env` nul compris) : les surcharges passent après la table `Rows` et la scalabilité.
- `RacingRenderQuality.h` : l'énumération `EEffect` écrite à la main est supprimée ; `EffectActive` reçoit `RG_HOST_RENDER_EFFECT_<NOM>` (généré) ; chaque effet non réservé à Godot apparaît ainsi dans le code.
- Journal : `UE_LOG(LogRacingRender, Log, TEXT("RG_RENDER_SETTINGS %s"), …)` : `<Nom>=<valeur|auto>` pour chaque réglage Unreal.

## Correspondances (`SetCVar`, `SetCVarOptional` de `RacingRender.h`)

| Réglage | Application (valeur `v`) |
|---|---|
| `ResolutionScale` | `r.ScreenPercentage = v` |
| `ShadowQuality` | `sg.ShadowQuality = v` |
| `GlobalIllumination` | `sg.GlobalIlluminationQuality = v` (0 coupe Lumen GI) |
| `ReflectionQuality` | `sg.ReflectionQuality = v` |
| `VegetationDistance` | `foliage.LODDistanceScale = v / 100` |
| `GrassDensity` | `RacingRender::GrassDensity()` × `Percent(...) / 100` |
| `ParticleCollision` | collision profondeur de scène des émetteurs `E_Grain`, `E_Sheet`, `E_Clod` de `NS_RgParticles` (plan 81) : 0 coupée, 1 et 2 active (paramètre utilisateur du système, nom dans les acquis du plan 81 ; à défaut, ajouté au générateur Niagara du plan 81) |
| `ParticleSoftFade` | paramètre scalaire `ParticleSoftFade` d'une collection de paramètres lu par le `DepthFade` des matériaux de particules (`tools/unreal/rg_particles.py`) : 0 sans fondu, 1 fondu |
| `FrameRateLimit` | `t.MaxFPS = v` (0 = aucune) |
| `VerticalSync` | `r.VSync = v` |
| `UnrealAntiAliasing` | `r.AntiAliasingMethod = v` |
| `UnrealDlss` | `SetCVarOptional("r.NGX.DLSS.Enable", v)` |
| `UnrealFrameGeneration` | dans `ApplyQuality`, source de `FrameGen` : `-rgfg=` > réglage (si ≠ `Auto`) > `URacingHostSettings::FrameGeneration` |
| `UnrealHardwareRayTracing` | `r.Lumen.HardwareRayTracing = v` |
| `UnrealVirtualShadowMaps` | `r.Shadow.Virtual.Enable = v` |
| `UnrealTextureQuality` | `sg.TextureQuality = v` |
| `UnrealPostProcessQuality` | `sg.PostProcessQuality = v` |

## Plafonds hérités

`RacingRenderQuality.cpp` : supprimer `TireEmissions` et `SprayParticles` de `FQualityRow` et `MaxTireEmissions`, `MaxSprayParticles` du `.h`/`.cpp` (plus lus après le plan 81 ; vérifier par recherche, un lecteur restant = `Bloqué`). `MaxRainDrops` et `MaxMistPuffs` restent (pluie et brume hors du chemin commun des particules).

## Test d'automatisation

`Tests/RenderSettingsTest.cpp`, `RacingGame.Render.Settings` : `SetSetting` de `ResolutionScale` 77, `UnrealAntiAliasing` 2, `ShadowQuality` 1, puis `ApplyQuality(2, nullptr)` ; relit `r.ScreenPercentage` 77, `r.AntiAliasingMethod` 2, `sg.ShadowQuality` 1 ; puis tout à -1 et `ApplyQuality(2, nullptr)` : `r.ScreenPercentage` 100 (ligne Haut de `Rows`).
